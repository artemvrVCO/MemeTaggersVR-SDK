using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// What a map .zip contains (shared by the builder and the game):
    ///   map.json             MapManifest
    ///   android/map.bundle   scene AssetBundle for Quest
    ///   windows/map.bundle   scene AssetBundle for PC / the Unity editor
    ///   preview.png          thumbnail
    /// </summary>
    public static class MapFormat
    {
        public const int FormatVersion = 1;
        public const string SdkVersion = "1.0.0";
        /// <summary>Maps must be built with the same Unity version as the game.</summary>
        public const string GameUnityVersion = "2022.3.55f1";

        public const string ManifestFile = "map.json";
        public const string BundleFile = "map.bundle";
        public const string PreviewFile = "preview.png";
        public const string Android = "android";
        public const string Windows = "windows";

        /// <summary>Folder in the zip with the bundle for the platform we're running on.</summary>
        public static string CurrentPlatformFolder =>
            Application.platform == RuntimePlatform.Android ? Android : Windows;

        /// <summary>Layer the game uses for players; map objects must not be on it.</summary>
        public const int PlayerLayer = 8;
    }

    [Serializable]
    public class MapManifest
    {
        public int formatVersion = MapFormat.FormatVersion;
        public string sdkVersion = MapFormat.SdkVersion;
        public string unityVersion;
        public string mapName;
        public string author;
        public string description;
        public string version;
        /// <summary>Scene inside the bundle, e.g. "MTMap_mymap_1a2b3c".</summary>
        public string sceneName;
        public string[] platforms;
    }

    /// <summary>Zip helpers with path checks (a map zip can't write outside its folder).</summary>
    public static class MapZip
    {
        public static void Extract(string zipPath, string targetDir, long maxTotalBytes)
        {
            string root = Path.GetFullPath(targetDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(root);
            long total = 0;
            using (var zip = new ZipArchive(File.OpenRead(zipPath), ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries)
                {
                    string dest = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new IOException($"Bad path in map zip: {entry.FullName}");
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(dest); continue; }
                    total += entry.Length;
                    if (total > maxTotalBytes) throw new IOException("Map is too big once unzipped.");
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var src = entry.Open())
                    using (var dst = File.Create(dest))
                        src.CopyTo(dst);
                }
            }
        }

        public static void Create(string sourceDir, string zipPath)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            string root = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            using (var zip = new ZipArchive(File.Create(zipPath), ZipArchiveMode.Create))
            {
                foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    string rel = file.Substring(root.Length + 1).Replace('\\', '/');
                    var entry = zip.CreateEntry(rel, System.IO.Compression.CompressionLevel.Optimal);
                    using (var dst = entry.Open())
                    using (var src = File.OpenRead(file))
                        src.CopyTo(dst);
                }
            }
        }
    }
}
