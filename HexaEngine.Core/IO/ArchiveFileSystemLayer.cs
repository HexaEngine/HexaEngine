namespace HexaEngine.Core.IO
{
    using HexaEngine.Core.IO.Binary.Archives;
    using System.Diagnostics.CodeAnalysis;

    /// <summary>
    /// The asset archives (*.assets) of the "assets" directory.
    /// </summary>
    public class ArchiveFileSystemLayer : FileSystemLayer
    {
        private readonly List<AssetArchive> bundles = [];

        public override void Initialize()
        {
            string[] bundlePaths = Directory.GetFiles("assets\\", "*.assets", SearchOption.TopDirectoryOnly);

            for (int i = 0; i < bundlePaths.Length; i++)
            {
                string file = bundlePaths[i];
                AssetArchive archive = new(file, AssetArchiveMode.OpenRead);
                bundles.Add(archive);
            }
        }

        private bool TryGetEntry(in AssetPath path, [NotNullWhen(true)] out AssetArchiveEntry? entry)
        {
            for (int i = 0; i < bundles.Count; i++)
            {
                if (bundles[i].TryGetEntry(path, out entry))
                {
                    return true;
                }
            }

            entry = default;
            return false;
        }

        public override bool Exists(in AssetPath path)
        {
            return TryGetEntry(path, out _);
        }

        public override VirtualStream? OpenRead(in AssetPath path)
        {
            return TryGetEntry(path, out var entry) ? entry.GetStream() : null;
        }

        public override IEnumerable<string> GetFiles(in AssetPath path)
        {
            return [];
        }

        public override IEnumerable<string> GetFiles(in AssetPath path, string searchPattern)
        {
            return [];
        }

        public override string GetFullPath(in AssetPath path)
        {
            throw new NotSupportedException("Archive entries have no path on disk.");
        }

        protected override void DisposeCore()
        {
            for (int i = 0; i < bundles.Count; i++)
            {
                bundles[i].Dispose();
            }
            bundles.Clear();
        }
    }
}
