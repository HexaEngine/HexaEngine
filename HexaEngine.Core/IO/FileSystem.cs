namespace HexaEngine.Core.IO
{
    using Hexa.NET.Logging;
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.IO.Hashing;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Provides utility methods for interacting with the file system.
    /// </summary>
    public static class FileSystem
    {
        private static readonly LooseFileSystemLayer looseFiles = new();
        private static readonly ArchiveFileSystemLayer archives = new();

        // asked in this order.
        private static readonly FileSystemLayer[] layers = [looseFiles, archives];

        private static readonly ManualResetEventSlim initLock = new(false);

        /// <summary>
        /// Event raised when the file system has been initialized.
        /// </summary>
        public static event Action? Initialized;

        /// <summary>
        /// Event raised when the file system has been refreshed.
        /// </summary>
        public static event Action? Refreshed;

        /// <summary>
        /// Event raised when any file or directory in the monitored paths has changed.
        /// </summary>
        public static event Action<FileSystemEventArgs>? Changed;

        /// <summary>
        /// Event raised when a file is created in the monitored paths.
        /// </summary>
        public static event Action<FileSystemEventArgs>? FileCreated;

        /// <summary>
        /// Event raised when the content of a file is changed in the monitored paths.
        /// </summary>
        public static event Action<FileSystemEventArgs>? FileChanged;

        /// <summary>
        /// Event raised when a file is deleted from the monitored paths.
        /// </summary>
        public static event Action<FileSystemEventArgs>? FileDeleted;

        /// <summary>
        /// Event raised when a file is renamed in the monitored paths.
        /// </summary>
        public static event Action<RenamedEventArgs>? FileRenamed;

        /// <summary>
        /// Event raised when a new source is added.
        /// </summary>
        public static event Action<string>? SourceAdded;

        /// <summary>
        /// Event raised when a source is removed.
        /// </summary>
        public static event Action<string>? SourceRemoved;

        /// <summary>
        /// Initializes the file system by loading asset bundles and creating file indices.
        /// </summary>
        public static void Initialize()
        {
            looseFiles.FileChanged += FileSystemLayerChanged;

            for (int i = 0; i < layers.Length; i++)
            {
                layers[i].Initialize();
            }

            Initialized?.Invoke();

            initLock.Set();
        }

        /// <summary>
        /// Refreshes the file system by recreating the file indices.
        /// </summary>
        /// <remarks>Normally you don't need to manually refresh, the file system automatically does that for you.</remarks>
        public static void Refresh()
        {
            initLock.Reset();
            looseFiles.Refresh();

            Refreshed?.Invoke();
            initLock.Set();
        }

        private static void FileSystemLayerChanged(FileSystemLayer layer, System.IO.FileSystemEventArgs e)
        {
            // we don't care about directories.
            if (Path.EndsInDirectorySeparator(e.FullPath))
            {
                return;
            }

            // if the file has no relative path that means the file is not monitored.
            if (!TryGetRelativePath(e.FullPath, out var relativePath))
            {
                return;
            }

            initLock.Reset();

            FileSystemEventArgs? args = null;

            switch (e.ChangeType)
            {
                case WatcherChangeTypes.Created:
                    {
                        args = new(relativePath, FileSystemChangeTypes.Created);
                        FileCreated?.Invoke(args);
                    }
                    break;

                case WatcherChangeTypes.Deleted:
                    {
                        args = new(relativePath, FileSystemChangeTypes.Deleted);
                        FileDeleted?.Invoke(args);
                    }
                    break;

                case WatcherChangeTypes.Changed:
                    {
                        args = new(relativePath, FileSystemChangeTypes.Changed);
                        FileChanged?.Invoke(args);
                    }
                    break;

                case WatcherChangeTypes.Renamed:
                    if (e is System.IO.RenamedEventArgs eventArgs)
                    {
                        if (!TryGetRelativePath(eventArgs.OldFullPath, out var relativePathOld))
                        {
                            initLock.Set();
                            return;
                        }

                        RenamedEventArgs renamed = new(relativePathOld, relativePath);
                        args = renamed;
                        FileRenamed?.Invoke(renamed);
                    }
                    break;

                default:
                    return;
            }

            if (args == null)
            {
                return;
            }

            Changed?.Invoke(args);
            initLock.Set();
        }

        /// <summary>
        /// Adds an additional source directory to the file system.
        /// </summary>
        /// <param name="source">The path to the additional source directory.</param>
        public static void AddSource(string? source)
        {
            if (source == null || !Directory.Exists(source))
            {
                return;
            }

            initLock.Reset();
            looseFiles.AddSource(source);
            initLock.Set();

            SourceAdded?.Invoke(source);
        }

        /// <summary>
        /// Removes an additional source directory from the file system.
        /// </summary>
        /// <param name="source">The path to the additional source directory to remove.</param>
        public static bool RemoveSource(string? source)
        {
            if (source == null)
            {
                return false;
            }

            if (looseFiles.RemoveSource(source))
            {
                Refresh();
                SourceRemoved?.Invoke(source);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks if a file or directory exists at the specified path.
        /// </summary>
        /// <param name="path">The path to check.</param>
        /// <returns><see langword="true"/> if the file or directory exists, otherwise <see langword="false"/>.</returns>
        public static bool Exists(string? path)
        {
            initLock.Wait();
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            AssetPath assetPath = new(path);
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].Exists(assetPath))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Calculates the CRC32 hash of the file located at the specified path.
        /// </summary>
        /// <param name="path">The path of the file for which to calculate the CRC32 hash.</param>
        /// <returns>The CRC32 hash of the file.</returns>
        [Obsolete("Use AssetPath overload instead.")]
        public static uint GetCrc32Hash(string path)
        {
            initLock.Wait();
            var stream = OpenRead(path);
            Crc32 crc = new();
            crc.Append(stream);
            Span<byte> buffer = stackalloc byte[4];
            crc.GetCurrentHash(buffer);
            stream.Close();

            return BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        }

        /// <summary>
        /// Calculates the CRC32 hash of the file located at the specified path.
        /// </summary>
        /// <param name="path">The path of the file for which to calculate the CRC32 hash.</param>
        /// <returns>The CRC32 hash of the file.</returns>
        public static uint GetCrc32HashExtern(string path)
        {
            if (!File.Exists(path))
            {
                return 0;
            }
            var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Crc32 crc = new();
            crc.Append(stream);
            Span<byte> buffer = stackalloc byte[4];
            crc.GetCurrentHash(buffer);
            stream.Close();

            return BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        }

        /// <summary>
        /// Calculates the CRC32 hash of the text.
        /// </summary>
        /// <param name="text">The text for which to calculate the CRC32 hash.</param>
        /// <returns>The CRC32 hash of the text.</returns>
        public static uint GetCrc32HashFromText(string text)
        {
            Crc32 crc = new();
            crc.Append(MemoryMarshal.AsBytes(text.AsSpan()));
            Span<byte> buffer = stackalloc byte[4];
            crc.GetCurrentHash(buffer);

            return BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        }

        /// <summary>
        /// Gets the relative path of the specified path within the file system.
        /// </summary>
        /// <param name="path">The path to get the relative path for.</param>
        /// <returns>The relative path of the specified path.</returns>
        public static string GetRelativePath(string path)
        {
            return TryGetRelativePath(path, out var relativePath) ? relativePath : path;
        }

        /// <summary>
        /// Tries to get the relative path of the specified path relative to the registered sources.
        /// </summary>
        /// <param name="path">The path for which to calculate the relative path.</param>
        /// <param name="relativePath">When this method returns, contains the relative path, if the operation succeeded; otherwise, <c>null</c>.</param>
        /// <returns><c>true</c> if the relative path was successfully calculated; otherwise, <c>false</c>.</returns>
        public static bool TryGetRelativePath(string path, [NotNullWhen(true)] out string? relativePath)
        {
            initLock.Wait();
            return looseFiles.TryGetRelativePath(path, out relativePath);
        }

        /// <summary>
        /// Opens a virtual stream for reading the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to open.</param>
        /// <returns>A <see cref="VirtualStream"/> for reading the file.</returns>
        public static VirtualStream OpenRead(AssetPath path)
        {
            if (TryOpenRead(path, out var stream))
            {
                return stream;
            }

            LoggerFactory.GetLogger(nameof(FileSystem)).Error($"File not found exception: {path.Path}");
            throw new FileNotFoundException(path.Raw);
        }

        /// <summary>
        /// Tries to open a virtual stream for reading the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to open.</param>
        /// <param name="stream">When this method returns, contains the <see cref="VirtualStream"/> for reading the file, if the file exists; otherwise, the default _value.</param>
        /// <returns><see langword="true"/> if the file was successfully opened; otherwise, <see langword="false"/>.</returns>
        public static bool TryOpenRead(AssetPath path, [NotNullWhen(true)] out VirtualStream? stream)
        {
            initLock.Wait();
            for (int i = 0; i < layers.Length; i++)
            {
                stream = layers[i].OpenRead(path);
                if (stream is not null)
                {
                    return true;
                }
            }

            stream = default;
            return false;
        }

        /// <summary>
        /// Gets the files at the specified path.
        /// </summary>
        /// <param name="path">The path to get the files for.</param>
        /// <returns>An array of file paths.</returns>
        public static IEnumerable<string> GetFiles(AssetPath path)
        {
            initLock.Wait();
            for (int i = 0; i < layers.Length; i++)
            {
                foreach (var file in layers[i].GetFiles(path))
                {
                    yield return file;
                }
            }
        }

        /// <summary>
        /// Gets the files at the specified path.
        /// </summary>
        /// <param name="path">The path to get the files for.</param>
        /// <param name="pattern"></param>
        /// <returns>An array of file paths.</returns>
        public static IEnumerable<string> GetFiles(AssetPath path, string pattern)
        {
            initLock.Wait();
            for (int i = 0; i < layers.Length; i++)
            {
                foreach (var file in layers[i].GetFiles(path, pattern))
                {
                    yield return file;
                }
            }
        }

        /// <summary>
        /// Reads all lines of the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <returns>An bundles of lines read from the file.</returns>
        public static string[] ReadAllLines(in AssetPath path)
        {
            var fs = OpenRead(path);
            var reader = new StreamReader(fs);
            var result = reader.ReadToEnd().Split(Environment.NewLine);
            reader.Close();
            fs.Close();
            return result;
        }

        /// <summary>
        /// Reads all bytes of the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <returns>An bundles of bytes read from the file.</returns>
        public static byte[] ReadAllBytes(in AssetPath path)
        {
            var fs = OpenRead(path);
            var buffer = new byte[fs.Length];
            fs.ReadExactly(buffer, 0, buffer.Length);
            fs.Close();
            return buffer;
        }

        /// <summary>
        /// Reads the file at the specified path into a <see cref="FileBlob"/>.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <returns>A <see cref="FileBlob"/> containing the file data.</returns>
        public static unsafe FileBlob ReadBlob(in AssetPath path)
        {
            var fs = OpenRead(path);
            var blob = new FileBlob((nint)fs.Length);
            fs.ReadExactly(blob.AsSpan());
            fs.Close();
            return blob;
        }

        /// <summary>
        /// Tries to read all lines of the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <param name="lines">When this method returns, contains an bundles of lines read from the file if the file exists; otherwise, the default _value.</param>
        /// <returns><see langword="true"/> if the file was successfully read; otherwise, <see langword="false"/>.</returns>
        public static bool TryReadAllLines(in AssetPath path, [NotNullWhen(true)] out string[]? lines)
        {
            if (TryOpenRead(path, out var fs))
            {
                var reader = new StreamReader(fs);
                lines = reader.ReadToEnd().Split(Environment.NewLine);
                reader.Dispose();
                return true;
            }

            lines = null;
            return false;
        }

        /// <summary>
        /// Reads all text from the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <returns>The content of the file as a string.</returns>
        public static string ReadAllText(AssetPath path)
        {
            var fs = OpenRead(path);
            var reader = new StreamReader(fs);
            var result = reader.ReadToEnd();
            reader.Close();
            fs.Close();
            return result;
        }

        /// <summary>
        /// Tries to read all text from the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to read.</param>
        /// <param name="text">When this method returns, contains the content of the file as a string if the file exists; otherwise, the default _value.</param>
        /// <returns><see langword="true"/> if the file was successfully read; otherwise, <see langword="false"/>.</returns>
        public static bool TryReadAllText(in AssetPath path, [NotNullWhen(true)] out string? text)
        {
            if (TryOpenRead(path, out var fs))
            {
                var reader = new StreamReader(fs);
                text = reader.ReadToEnd();
                return true;
            }
            text = null;
            return false;
        }

        /// <summary>
        /// Opens a <see cref="StreamReader"/> for reading the file at the specified path.
        /// </summary>
        /// <param name="path">The path of the file to open.</param>
        /// <returns>A <see cref="StreamReader"/> for reading the file.</returns>
        public static StreamReader OpenText(in AssetPath path)
        {
            var fs = OpenRead(path);
            var reader = new StreamReader(fs);
            return reader;
        }
    }
}