using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MemeTaggers.Maps.Editor
{
    public enum IssueLevel { Error, Warning, Info }

    public struct MapIssue
    {
        public IssueLevel level;
        public string message;
        public UnityEngine.Object target;
        public MapIssue(IssueLevel level, string message, UnityEngine.Object target = null)
        { this.level = level; this.message = message; this.target = target; }
    }

    public class MapBuildResult
    {
        public string zipPath;
        public string previewPath;
        public long zipBytes;
        public string md5;
        public MapManifest manifest;
    }

    /// <summary>Checks a map scene and turns it into a map .zip (scene AssetBundles for Quest and PC).</summary>
    public static class MapBuilder
    {
        const string TempAssetFolder = "Assets/__MemeTaggersMapBuild";
        const long MaxUploadBytes = 100L * 1024 * 1024;

        static readonly HashSet<string> AllowedScriptAssemblies = new HashSet<string>
        {
            "MemeTaggers.Maps", "UnityEngine.UI", "Unity.TextMeshPro",
        };

        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        public static bool AndroidSupported => BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
        public static bool WindowsSupported => BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

        public static MapDescriptor FindDescriptor(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var d = root.GetComponentInChildren<MapDescriptor>(true);
                if (d != null) return d;
            }
            return null;
        }

        // ------------------------------------------------------------ validation

        public static List<MapIssue> Validate(Scene scene)
        {
            var issues = new List<MapIssue>();
            void Err(string m, UnityEngine.Object o = null) => issues.Add(new MapIssue(IssueLevel.Error, m, o));
            void Warn(string m, UnityEngine.Object o = null) => issues.Add(new MapIssue(IssueLevel.Warning, m, o));
            void Info(string m, UnityEngine.Object o = null) => issues.Add(new MapIssue(IssueLevel.Info, m, o));

            // Unity version: bundles only load in the same Unity version family.
            string ver = Application.unityVersion;
            string family = string.Join(".", MapFormat.GameUnityVersion.Split('.').Take(2));
            if (!ver.StartsWith(family + "."))
                Err($"This project uses Unity {ver}. Maps must be built with Unity {MapFormat.GameUnityVersion} (install it from Unity Hub).");
            else if (ver != MapFormat.GameUnityVersion)
                Warn($"This project uses Unity {ver}; the game uses {MapFormat.GameUnityVersion}. Use the same version to be safe.");

            if (!AndroidSupported)
                Warn("Android Build Support isn't installed (Unity Hub > Installs > Add modules). Without it, Quest players can't play your map.");
            if (!WindowsSupported)
                Warn("Windows Build Support isn't installed, so PC players and editor testing won't work.");
            if (!AndroidSupported && !WindowsSupported)
                Err("No build platforms are installed.");

            if (!scene.IsValid()) { Err("No scene is open."); return issues; }
            if (string.IsNullOrEmpty(scene.path)) Err("Save your scene first (File > Save As).");

            var roots = scene.GetRootGameObjects();
            var descriptors = roots.SelectMany(r => r.GetComponentsInChildren<MapDescriptor>(true)).ToList();
            if (descriptors.Count == 0)
            {
                Err("No Map Descriptor in this scene. Use MemeTaggers Map SDK > Create Map in Current Scene, or add the component to an object.");
                return issues;
            }
            if (descriptors.Count > 1) Err("Only one Map Descriptor is allowed per map scene.", descriptors[1]);
            var d = descriptors[0];
            if (string.IsNullOrWhiteSpace(d.mapName)) Err("Give your map a name (Map Descriptor > Map Name).", d);
            if (string.IsNullOrWhiteSpace(d.author)) Info("Map Descriptor > Author is empty.", d);

            var spawns = roots.SelectMany(r => r.GetComponentsInChildren<MapSpawnPoint>(true)).ToList();
            if (spawns.Count == 0) Err("Add at least one Spawn Point (Add Component > MemeTaggers Map SDK > Spawn Point).", d);
            foreach (var s in spawns)
                if (s.transform.position.y < d.respawnHeight)
                    Err("This spawn point is below the respawn height, so players would respawn forever.", s);

            // Scripts: only SDK and Unity components survive in an AssetBundle.
            int missing = 0;
            foreach (var go in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
            {
                foreach (var c in go.GetComponents<Component>())
                {
                    if (c == null) { if (missing++ < 5) Err($"'{go.name}' has a missing script. Remove it.", go); continue; }
                    if (!(c is MonoBehaviour)) continue;
                    string asm = c.GetType().Assembly.GetName().Name;
                    if (!AllowedScriptAssemblies.Contains(asm) && !asm.StartsWith("UnityEngine"))
                        Err($"'{go.name}' uses your own script '{c.GetType().Name}'. Custom scripts don't run in maps; use Map SDK components instead.", go);
                }
                if (go.layer == MapFormat.PlayerLayer)
                    Warn($"'{go.name}' is on layer {MapFormat.PlayerLayer}, which the game uses for players. The game will move it to Default.", go);
                if (go.GetComponent<Camera>() != null)
                    Warn($"'{go.name}' has a Camera. The game turns map cameras off (the player's headset is the camera).", go);
                if (go.GetComponent<AudioListener>() != null)
                    Warn($"'{go.name}' has an Audio Listener. The game removes it.", go);
            }

            // Physics
            var colliders = roots.SelectMany(r => r.GetComponentsInChildren<Collider>(true)).Where(c => !c.isTrigger).ToList();
            if (colliders.Count == 0) Warn("Your map has no colliders, so players will fall through it. Add colliders (e.g. Mesh Collider) to floors and walls.", d);
            foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<MapTeleporter>(true)))
                if (t.destination == null) Warn("Teleporter has no destination.", t);

            // Performance (Quest 2/3)
            long tris = 0;
            foreach (var mf in roots.SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true)))
                if (mf.sharedMesh != null) tris += TriangleCount(mf.sharedMesh);
            foreach (var sm in roots.SelectMany(r => r.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
                if (sm.sharedMesh != null) tris += TriangleCount(sm.sharedMesh);
            if (tris > 300_000) Warn($"{tris:N0} triangles. Keep Quest maps under ~300,000 (ideally under 150,000).");
            else Info($"{tris:N0} triangles.");

            var bigTextures = new HashSet<Texture>();
            foreach (var r in roots.SelectMany(x => x.GetComponentsInChildren<Renderer>(true)))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    foreach (var prop in m.GetTexturePropertyNames())
                    {
                        var tex = m.GetTexture(prop);
                        if (tex != null && Mathf.Max(tex.width, tex.height) > 2048) bigTextures.Add(tex);
                    }
                }
            foreach (var tex in bigTextures.Take(5))
                Warn($"Texture '{tex.name}' is {tex.width}x{tex.height}. Use 2048 or smaller for Quest.", tex);

            var lights = roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)).ToList();
            int realtime = lights.Count(l => l.enabled && l.lightmapBakeType == LightmapBakeType.Realtime);
            if (lights.Count == 0) Warn("No lights. The map will only be lit by the sky; add a Directional Light or bake lighting.");
            if (realtime > 2) Warn($"{realtime} realtime lights. On Quest use 1 realtime light and bake the rest.");

            return issues;
        }

        static long TriangleCount(Mesh mesh)
        {
            long n = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(i) / 3;
            return n;
        }

        // ------------------------------------------------------------ building

        public static MapBuildResult Build(Scene scene, Action<string, float> progress)
        {
            var d = FindDescriptor(scene) ?? throw new Exception("No Map Descriptor in the scene.");
            if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new Exception("Couldn't save the scene.");

            string safe = SafeName(d.mapName);
            string hash = Md5(Encoding.UTF8.GetBytes(AssetDatabase.AssetPathToGUID(scene.path) + d.mapName)).Substring(0, 8);
            string sceneName = $"MTMap_{safe}_{hash}";
            string tempScene = $"{TempAssetFolder}/{sceneName}.unity";
            string work = Path.Combine(ProjectRoot, "Temp", "MemeTaggersMapBuild");
            string staging = Path.Combine(work, "staging");

            try
            {
                if (Directory.Exists(work)) Directory.Delete(work, true);
                Directory.CreateDirectory(staging);
                if (!AssetDatabase.IsValidFolder(TempAssetFolder)) AssetDatabase.CreateFolder("Assets", "__MemeTaggersMapBuild");
                // A uniquely named copy, so the map's scene name never clashes with the game's scenes.
                if (!AssetDatabase.CopyAsset(scene.path, tempScene)) throw new Exception("Couldn't copy the scene for building.");

                var targets = new List<(BuildTarget target, string folder)>();
                if (AndroidSupported) targets.Add((BuildTarget.Android, MapFormat.Android));
                if (WindowsSupported) targets.Add((BuildTarget.StandaloneWindows64, MapFormat.Windows));
                if (targets.Count == 0) throw new Exception("Install Android and/or Windows Build Support in Unity Hub.");

                // Read everything from the scene first: building bundles reloads the open scene,
                // which destroys our references to its objects.
                progress?.Invoke("Taking a thumbnail...", 0.05f);
                byte[] png = CapturePreview(d);
                var info = new MapManifest
                {
                    unityVersion = Application.unityVersion,
                    mapName = d.mapName.Trim(),
                    author = d.author,
                    description = d.description,
                    version = string.IsNullOrWhiteSpace(d.version) ? "1.0.0" : d.version.Trim(),
                    sceneName = sceneName,
                    platforms = targets.Select(t => t.folder).ToArray(),
                };
                d = null;

                var builds = new[] { new AssetBundleBuild { assetBundleName = MapFormat.BundleFile, assetNames = new[] { tempScene } } };
                for (int i = 0; i < targets.Count; i++)
                {
                    var (target, folder) = targets[i];
                    progress?.Invoke($"Building for {folder} (this can take a while the first time)...", 0.1f + 0.7f * i / targets.Count);
                    string outDir = Path.Combine(work, folder);
                    Directory.CreateDirectory(outDir);
                    var manifest = BuildPipeline.BuildAssetBundles(outDir, builds,
                        BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, target);
                    if (manifest == null) throw new Exception($"Building for {folder} failed. See the Console for details.");
                    Directory.CreateDirectory(Path.Combine(staging, folder));
                    File.Copy(Path.Combine(outDir, MapFormat.BundleFile), Path.Combine(staging, folder, MapFormat.BundleFile));
                }

                File.WriteAllBytes(Path.Combine(staging, MapFormat.PreviewFile), png);
                File.WriteAllText(Path.Combine(staging, MapFormat.ManifestFile), JsonUtility.ToJson(info, true));

                progress?.Invoke("Zipping...", 0.95f);
                string outFolder = Path.Combine(ProjectRoot, "MapBuilds", safe);
                Directory.CreateDirectory(outFolder);
                string zip = Path.Combine(outFolder, $"{safe}_{info.version}.zip");
                MapZip.Create(staging, zip);
                string previewOut = Path.Combine(outFolder, "preview.png");
                File.WriteAllBytes(previewOut, png);

                long bytes = new FileInfo(zip).Length;
                if (bytes > MaxUploadBytes)
                    Debug.LogWarning($"[Map SDK] The map is {bytes / 1048576f:F1} MB. Uploads over 100 MB aren't supported; shrink textures/meshes.");
                return new MapBuildResult
                {
                    zipPath = zip, previewPath = previewOut, zipBytes = bytes,
                    md5 = Md5(File.ReadAllBytes(zip)), manifest = info,
                };
            }
            finally
            {
                AssetDatabase.DeleteAsset(TempAssetFolder);
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { /* Temp gets cleaned by Unity anyway */ }
            }
        }

        public static long MaxUpload => MaxUploadBytes;

        // ------------------------------------------------------------ thumbnail

        /// <summary>16:9 PNG for mod.io: the descriptor's thumbnail, or a shot from the first spawn point.</summary>
        public static byte[] CapturePreview(MapDescriptor d)
        {
            const int W = 1280, H = 720;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                // No GPU (e.g. a -nographics batch build): plain placeholder picture.
                var plain = new Texture2D(W, H, TextureFormat.RGB24, false);
                var px = new Color32[W * H];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(20, 20, 30, 255);
                plain.SetPixels32(px);
                byte[] bytes = plain.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(plain);
                return bytes;
            }
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            GameObject camGo = null;
            var prev = RenderTexture.active;
            try
            {
                if (d.thumbnail != null)
                {
                    Graphics.Blit(d.thumbnail, rt);
                }
                else
                {
                    var spawn = d.gameObject.scene.GetRootGameObjects()
                        .SelectMany(r => r.GetComponentsInChildren<MapSpawnPoint>(true)).FirstOrDefault();
                    Vector3 pos; Quaternion rot;
                    if (spawn != null)
                    {
                        Vector3 f = Vector3.ProjectOnPlane(spawn.transform.forward, Vector3.up);
                        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
                        pos = spawn.transform.position + Vector3.up * 1.7f - f.normalized * 0.5f;
                        rot = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
                    }
                    else
                    {
                        pos = d.transform.position + new Vector3(0f, 6f, -10f);
                        rot = Quaternion.Euler(25f, 0f, 0f);
                    }
                    camGo = new GameObject("MapPreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
                    var cam = camGo.AddComponent<Camera>();
                    cam.transform.SetPositionAndRotation(pos, rot);
                    cam.fieldOfView = 75f;
                    cam.nearClipPlane = 0.05f;
                    cam.farClipPlane = 2000f;
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                }
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                return png;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        // ------------------------------------------------------------ helpers

        public static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim().ToLowerInvariant())
                sb.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '_');
            string s = sb.ToString().Trim('_');
            while (s.Contains("__")) s = s.Replace("__", "_");
            if (s.Length > 32) s = s.Substring(0, 32);
            return s.Length == 0 ? "map" : s;
        }

        public static string Md5(byte[] data)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }
    }
}
