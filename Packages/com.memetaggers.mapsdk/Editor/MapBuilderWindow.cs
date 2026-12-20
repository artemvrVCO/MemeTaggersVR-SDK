using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MemeTaggers.Maps.Editor
{
    /// <summary>MemeTaggers Map SDK > Map Builder: check, build and upload the map in the open scene.</summary>
    public class MapBuilderWindow : EditorWindow
    {
        const string TokenPref = "MemeTaggers.Maps.ModioToken";

        [MenuItem("MemeTaggers Map SDK/Map Builder", priority = 0)]
        public static void Open() => GetWindow<MapBuilderWindow>("Map Builder").minSize = new Vector2(380, 520);

        Vector2 _scroll;
        List<MapIssue> _issues = new List<MapIssue>();
        MapBuildResult _build;
        string _status = "";
        float _progress = -1f;
        bool _busy, _showGameSettings, _showToken;
        string _changelog = "";
        bool _public = true, _updateLogo = true;
        string _profileUrl;

        static string Token
        {
            get => EditorPrefs.GetString(TokenPref, "");
            set => EditorPrefs.SetString(TokenPref, value ?? "");
        }

        void OnEnable()
        {
            Revalidate();
            EditorApplication.hierarchyChanged += Revalidate;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
        }

        void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Revalidate;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
        }

        void OnSceneChanged(Scene a, Scene b) { _build = null; _profileUrl = null; Revalidate(); }

        void Revalidate()
        {
            if (_busy || EditorApplication.isPlayingOrWillChangePlaymode) return;
            _issues = MapBuilder.Validate(SceneManager.GetActiveScene());
            Repaint();
        }

        void OnGUI()
        {
            var scene = SceneManager.GetActiveScene();
            var descriptor = MapBuilder.FindDescriptor(scene);
            var settings = MapSdkMenu.FindSettings();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("MemeTaggers Map Builder", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"SDK {MapFormat.SdkVersion}  ·  scene: {(string.IsNullOrEmpty(scene.path) ? "(unsaved)" : scene.name)}", EditorStyles.miniLabel);
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(_busy))
            {
                DrawMapSection(descriptor);
                EditorGUILayout.Space();
                DrawChecks();
                EditorGUILayout.Space();
                DrawBuild(scene, descriptor);
                EditorGUILayout.Space();
                DrawUpload(scene, descriptor, settings);
                EditorGUILayout.Space();
                DrawGameSettings(settings);
            }

            if (!string.IsNullOrEmpty(_status))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(_status, MessageType.None);
            }
            if (_progress >= 0f)
            {
                var r = GUILayoutUtility.GetRect(18, 18, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(r, _progress, $"{_progress * 100f:F0}%");
            }
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------ sections

        void DrawMapSection(MapDescriptor d)
        {
            EditorGUILayout.LabelField("1. Map", EditorStyles.boldLabel);
            if (d == null)
            {
                EditorGUILayout.HelpBox("This scene has no Map Descriptor yet.", MessageType.Info);
                if (GUILayout.Button("Create Map in Current Scene")) MapSdkMenu.CreateMapTemplate();
                return;
            }
            var so = new SerializedObject(d);
            EditorGUILayout.PropertyField(so.FindProperty(nameof(MapDescriptor.mapName)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(MapDescriptor.author)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(MapDescriptor.version)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(MapDescriptor.description)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(MapDescriptor.thumbnail)));
            if (so.ApplyModifiedProperties()) _build = null;
            if (GUILayout.Button("Select Map Descriptor")) Selection.activeObject = d;
        }

        void DrawChecks()
        {
            int errors = _issues.Count(i => i.level == IssueLevel.Error);
            int warnings = _issues.Count(i => i.level == IssueLevel.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"2. Checks  ({errors} errors, {warnings} warnings)", EditorStyles.boldLabel);
                if (GUILayout.Button("Recheck", GUILayout.Width(70))) Revalidate();
            }
            if (_issues.Count == 0) EditorGUILayout.HelpBox("Everything looks good.", MessageType.Info);
            foreach (var issue in _issues)
            {
                var type = issue.level == IssueLevel.Error ? MessageType.Error
                         : issue.level == IssueLevel.Warning ? MessageType.Warning : MessageType.Info;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(issue.message, type);
                    if (issue.target != null && GUILayout.Button("Show", GUILayout.Width(44), GUILayout.Height(38)))
                    {
                        Selection.activeObject = issue.target;
                        EditorGUIUtility.PingObject(issue.target);
                    }
                }
            }
        }

        void DrawBuild(Scene scene, MapDescriptor d)
        {
            EditorGUILayout.LabelField("3. Build", EditorStyles.boldLabel);
            bool hasErrors = _issues.Any(i => i.level == IssueLevel.Error);
            using (new EditorGUI.DisabledScope(d == null || hasErrors))
                if (GUILayout.Button(hasErrors ? "Fix the errors above to build" : "Build Map", GUILayout.Height(30)))
                    BuildNow(scene);

            if (_build != null)
            {
                EditorGUILayout.HelpBox($"Built {Path.GetFileName(_build.zipPath)}  ({_build.zipBytes / 1048576f:F1} MB, {string.Join(" + ", _build.manifest.platforms)})", MessageType.Info);
                if (GUILayout.Button("Show in Explorer")) EditorUtility.RevealInFinder(_build.zipPath);
            }
        }

        void DrawUpload(Scene scene, MapDescriptor d, ModioSettings settings)
        {
            EditorGUILayout.LabelField("4. Upload to mod.io", EditorStyles.boldLabel);
            if (settings == null || !settings.IsConfigured)
            {
                EditorGUILayout.HelpBox("The game's mod.io settings aren't filled in (see 'Game settings' below). If you're a mapper, get the latest Map SDK from the game's developer.", MessageType.Warning);
                return;
            }

            // Personal token: kept in this PC's EditorPrefs, never in the project or the map.
            EditorGUILayout.HelpBox($"Uploading needs your own mod.io access token. On {settings.Website}/me/access, create an OAuth 2 token with read + write access and paste it here. It stays on this PC only; don't share it.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                string t = _showToken ? EditorGUILayout.TextField("Access token", Token) : EditorGUILayout.PasswordField("Access token", Token);
                if (t != Token) Token = t.Trim();
                _showToken = GUILayout.Toggle(_showToken, "Show", "Button", GUILayout.Width(48));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Get a token")) Application.OpenURL($"{settings.Website}/me/access");
                if (GUILayout.Button("Forget token")) Token = "";
            }

            if (d != null)
            {
                EditorGUILayout.LabelField(d.modioModId == 0 ? "Will create a new map on mod.io." : $"Will update mod.io map #{d.modioModId}.", EditorStyles.miniLabel);
                _public = EditorGUILayout.Toggle(new GUIContent("Public", "Hidden maps are only visible to you."), _public);
                if (d.modioModId != 0) _updateLogo = EditorGUILayout.Toggle("Update thumbnail", _updateLogo);
                EditorGUILayout.LabelField("What's new in this version (optional)");
                _changelog = EditorGUILayout.TextArea(_changelog, GUILayout.MinHeight(36));
            }

            bool canUpload = d != null && !string.IsNullOrEmpty(Token) && !_issues.Any(i => i.level == IssueLevel.Error);
            using (new EditorGUI.DisabledScope(!canUpload))
                if (GUILayout.Button(_build == null ? "Build + Upload" : "Upload", GUILayout.Height(30)))
                    Upload(scene, settings);

            if (!string.IsNullOrEmpty(_profileUrl) && GUILayout.Button("Open map page on mod.io"))
                Application.OpenURL(_profileUrl);
        }

        void DrawGameSettings(ModioSettings settings)
        {
            _showGameSettings = EditorGUILayout.Foldout(_showGameSettings, "Game settings (set by the game developer)", true);
            if (!_showGameSettings) return;
            if (settings == null)
            {
                EditorGUILayout.HelpBox("No mod.io settings asset yet.", MessageType.Info);
                if (GUILayout.Button("Create mod.io settings")) Selection.activeObject = MapSdkMenu.GetOrCreateSettings();
                return;
            }
            var so = new SerializedObject(settings);
            EditorGUILayout.PropertyField(so.FindProperty(nameof(ModioSettings.gameId)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(ModioSettings.apiKey)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(ModioSettings.useTestEnvironment)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(ModioSettings.mapTag)));
            EditorGUILayout.PropertyField(so.FindProperty(nameof(ModioSettings.maxMapSizeMB)));
            so.ApplyModifiedProperties();
        }

        // ------------------------------------------------------------ actions

        bool BuildNow(Scene scene)
        {
            _busy = true;
            _profileUrl = null;
            try
            {
                _build = MapBuilder.Build(scene, (msg, p) =>
                {
                    _status = msg;
                    EditorUtility.DisplayProgressBar("Building map", msg, p);
                });
                _status = $"Map built: {_build.zipPath}";
                if (_build.zipBytes > MapBuilder.MaxUpload)
                {
                    _status += "\nIt's over 100 MB, which is too big to upload. Shrink textures and meshes.";
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                _build = null;
                _status = "Build failed: " + e.Message;
                Debug.LogException(e);
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                _busy = false;
                Revalidate();
            }
        }

        async void Upload(Scene scene, ModioSettings settings)
        {
            if (MapBuilder.FindDescriptor(scene) == null) return;
            if (_build == null && !BuildNow(scene)) return;
            if (_build.zipBytes > MapBuilder.MaxUpload) return;
            // Building reloads the scene, so look everything up again afterwards.
            scene = SceneManager.GetActiveScene();
            var d = MapBuilder.FindDescriptor(scene);
            if (d == null) { SetStatus("Couldn't find the Map Descriptor after building."); return; }

            _busy = true;
            _progress = 0f;
            var api = new ModioApi(settings);
            string token = Token;
            try
            {
                byte[] logo = File.ReadAllBytes(_build.previewPath);
                string meta = JsonUtility.ToJson(new MapManifest
                {
                    unityVersion = _build.manifest.unityVersion, sceneName = _build.manifest.sceneName,
                    version = _build.manifest.version, platforms = _build.manifest.platforms,
                });
                string summary = string.IsNullOrWhiteSpace(d.description) ? null : d.description;
                string body = string.IsNullOrWhiteSpace(d.author) ? d.description : $"{d.description}\n\nMade by {d.author}.";

                long modId = d.modioModId;
                if (modId != 0)
                {
                    SetStatus("Updating the map page...");
                    try
                    {
                        await api.EditMod(token, modId, d.mapName, summary, body, _public, meta);
                        if (_updateLogo) { SetStatus("Uploading thumbnail..."); await api.SetLogo(token, modId, logo); }
                    }
                    catch (ModioException e) when (e.Status == 404 || e.Status == 403)
                    {
                        if (!EditorUtility.DisplayDialog("Map not found",
                                $"mod.io map #{modId} wasn't found or isn't yours ({e.Message}).\nUpload as a brand-new map instead?", "New map", "Cancel"))
                            throw;
                        modId = 0;
                    }
                }
                if (modId == 0)
                {
                    SetStatus("Creating the map on mod.io...");
                    var created = await api.AddMod(token, d.mapName, summary, body, logo, _public, meta);
                    modId = created.id;
                    Undo.RecordObject(d, "Save mod.io ID");
                    d.modioModId = modId;
                    EditorUtility.SetDirty(d);
                    EditorSceneManager.MarkSceneDirty(d.gameObject.scene);
                    EditorSceneManager.SaveScene(d.gameObject.scene);
                }

                SetStatus($"Uploading {_build.zipBytes / 1048576f:F1} MB...");
                var file = await api.AddModfile(token, modId, _build.zipPath, _build.manifest.version, _changelog, _build.md5,
                                                p => { _progress = p; Repaint(); });

                var mod = await api.GetMod(modId, token);
                _profileUrl = mod?.profile_url;
                SetStatus($"Uploaded version {file.version} (file #{file.id}) of '{d.mapName}'.\n" +
                          "mod.io scans new files before they can be downloaded, which can take a few minutes" +
                          (_public ? "." : ". The map is hidden: only you can see it."));
                _changelog = "";
            }
            catch (Exception e)
            {
                SetStatus("Upload failed: " + e.Message);
                Debug.LogException(e);
            }
            finally
            {
                _busy = false;
                _progress = -1f;
                Repaint();
            }
        }

        void SetStatus(string s) { _status = s; Repaint(); }
    }
}
