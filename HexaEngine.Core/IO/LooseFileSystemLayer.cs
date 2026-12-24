namespace HexaEngine.Core.IO
{
    using System.Diagnostics.CodeAnalysis;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The loose files of the "assets" directory and of the additional sources, and plain paths on disk.
    /// </summary>
    public class LooseFileSystemLayer : FileSystemLayer
    {
        private readonly Dictionary<string, string> fileIndices = new(PathComparer.Instance);
        private readonly List<string> sources = [];
        private readonly List<FileSystemWatcher> watchers = [];

        public override void Initialize()
        {
            AddFileSystemWatcher("assets\\");
            IndexSource("assets/");
        }

        public void Refresh()
        {
            // Clear existing file indices
            fileIndices.Clear();

            IndexSource("assets/");

            // Create file indices for the files in additional sources
            for (int i = 0; i < sources.Count; i++)
            {
                IndexSource(sources[i]);
            }
        }

        private void IndexSource(string source)
        {
            string[] directories = Directory.GetDirectories(source, "*", SearchOption.TopDirectoryOnly);
            for (int j = 0; j < directories.Length; j++)
            {
                string dir = directories[j];
                var name = Path.GetFileName(dir);
                string[] files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);
                for (int ii = 0; ii < files.Length; ii++)
                {
                    string file = files[ii];
                    var abs = Path.GetFullPath(file);
                    var rel = Path.GetRelativePath(dir, abs);
                    var path = $"{name}:{rel}";

                    fileIndices.TryAdd(path, abs);
                }
            }
        }

        public void AddSource(string source)
        {
            sources.Add(source);
            IndexSource(source);
            AddFileSystemWatcher(source);
        }

        public bool RemoveSource(string source)
        {
            RemoveFileSystemWatcher(source);
            return sources.Remove(source);
        }

        public bool TryGetRelativePath(string path, [NotNullWhen(true)] out string? relativePath)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                var rel = Path.GetRelativePath(sources[i], path);
                if (rel == path)
                {
                    continue;
                }
                relativePath = rel;
                return true;
            }
            relativePath = null;
            return false;
        }

        private void AddFileSystemWatcher(string path)
        {
            FileSystemWatcher watcher = new(path);
            watcher.EnableRaisingEvents = true;
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Attributes | NotifyFilters.CreationTime | NotifyFilters.Security;
            watcher.IncludeSubdirectories = true;
            watcher.Changed += FileSystemWatcherChanged;
            watchers.Add(watcher);
        }

        private void RemoveFileSystemWatcher(string path)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                var watcher = watchers[i];
                if (watcher.Path == path)
                {
                    watcher.Changed -= FileSystemWatcherChanged;
                    watcher.Dispose();
                    watchers.RemoveAt(i);
                    return;
                }
            }
        }

        private void FileSystemWatcherChanged(object sender, System.IO.FileSystemEventArgs e)
        {
            OnFileChanged(e);
        }

        public override bool Exists(in AssetPath path)
        {
            return fileIndices.ContainsKey(path.Raw) || !path.HasNamespace && File.Exists(path.Raw);
        }

        public override VirtualStream? OpenRead(in AssetPath path)
        {
            if (!fileIndices.TryGetValue(path.Raw, out string? value))
            {
                if (path.HasNamespace || !File.Exists(path.Raw))
                {
                    return null;
                }
                value = path.Raw;
            }

            var fs = File.Open(value, FileMode.Open, FileAccess.Read, FileShare.Read);
            return new(fs, 0, fs.Length);
        }

        public override IEnumerable<string> GetFiles(in AssetPath path)
        {
            return EnumerateFiles(path.Raw, null);
        }

        public override IEnumerable<string> GetFiles(in AssetPath path, string searchPattern)
        {
            return EnumerateFiles(path.Raw, CreateRegexPattern(searchPattern));
        }

        private IEnumerable<string> EnumerateFiles(string prefix, Regex? regex)
        {
            foreach (var file in fileIndices.Keys)
            {
                if (file.StartsWith(prefix) && (regex is null || regex.IsMatch(file)))
                {
                    yield return file;
                }
            }
        }

        private static Regex CreateRegexPattern(string pattern)
        {
            // prepare the pattern to the form appropriate for Regex class
            StringBuilder sb = new(pattern);
            // remove superflous occurences of  "?*" and "*?"
            sb.Replace("?*", "*");
            sb.Replace("*?", "*");

            // remove superflous occurences of asterisk '*'
            sb.Replace("**", "*");

            // if only asterisk '*' is left, the mask is ".*"
            if (sb.Equals("*"))
            {
                pattern = ".*";
            }
            else
            {
                // replace '.' with "\."
                sb.Replace(".", "\\.");
                // replaces all occurrences of '*' with ".*"
                sb.Replace("*", ".*[^\\.]");
                // replaces all occurrences of '?' with '.*'
                sb.Replace("?", ".");
                // add "\b" to the beginning and end of the pattern
                sb.Insert(0, "\\b");
                sb.Append("\\b");
                sb.Append('$');
                pattern = sb.ToString();
            }
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        public override string GetFullPath(in AssetPath path)
        {
            return fileIndices.TryGetValue(path.Raw, out string? value) ? value : Path.GetFullPath(path.Raw);
        }

        protected override void DisposeCore()
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                watchers[i].Dispose();
            }
            watchers.Clear();
            fileIndices.Clear();
        }
    }
}
