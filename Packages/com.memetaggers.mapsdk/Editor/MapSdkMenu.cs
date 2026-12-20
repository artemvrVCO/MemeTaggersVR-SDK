using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MemeTaggers.Maps.Editor
{
    public static class MapSdkMenu
    {
        public const string PackageName = "com.memetaggers.mapsdk";
        const string PackageResources = "Packages/" + PackageName + "/Runtime/Resources";
        const string FallbackResources = "Assets/MemeTaggersMapSDK/Resources";

        [MenuItem("MemeTaggers Map SDK/Create Map in Current Scene", priority = 20)]
        public static void CreateMapTemplate()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (MapBuilder.FindDescriptor(scene) != null)
            {
                EditorUtility.DisplayDialog("Map SDK", "This scene already has a Map Descriptor.", "OK");
                return;
            }

            var root = new GameObject("Map");
            Undo.RegisterCreatedObjectUndo(root, "Create Map");
            var d = root.AddComponent<MapDescriptor>();
            d.mapName = string.IsNullOrEmpty(scene.name) || scene.name == "SampleScene" ? "My Map" : scene.name;

            var spawn = new GameObject("Spawn Point");
            spawn.transform.SetParent(root.transform, false);
            spawn.AddComponent<MapSpawnPoint>();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(root.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Climbing Wall";
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = new Vector3(0f, 2f, 5f);
            wall.transform.localScale = new Vector3(6f, 4f, 0.5f);

            if (Object.FindObjectOfType<Light>() == null)
            {
                var sun = new GameObject("Sun");
                sun.transform.SetParent(root.transform, false);
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                var light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.Soft;
            }

            // Map cameras are turned off in the game anyway; drop the default one to avoid warnings.
            foreach (var cam in Object.FindObjectsOfType<Camera>())
                if (cam.gameObject.scene == scene && cam.GetComponents<Component>().Length <= 4 && cam.name == "Main Camera")
                    Undo.DestroyObjectImmediate(cam.gameObject);

            Selection.activeObject = root;
            EditorSceneManager.MarkSceneDirty(scene);
            MapBuilderWindow.Open();
        }

        [MenuItem("MemeTaggers Map SDK/Add Spawn Point", priority = 21)]
        static void AddSpawnPoint() => AddChild<MapSpawnPoint>("Spawn Point");

        [MenuItem("MemeTaggers Map SDK/Add Teleporter", priority = 22)]
        static void AddTeleporter()
        {
            var go = AddChild<MapTeleporter>("Teleporter");
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.5f, 2.5f, 1.5f);
            box.center = new Vector3(0f, 1.25f, 0f);
            var target = new GameObject("Teleporter Destination");
            target.transform.SetParent(go.transform.parent, false);
            target.transform.position = go.transform.position + Vector3.forward * 5f;
            Undo.RegisterCreatedObjectUndo(target, "Add Teleporter");
            go.GetComponent<MapTeleporter>().destination = target.transform;
        }

        [MenuItem("MemeTaggers Map SDK/Read Me", priority = 40)]
        static void ReadMe()
        {
            var readme = AssetDatabase.LoadAssetAtPath<TextAsset>($"Packages/{PackageName}/README.md");
            if (readme != null) { Selection.activeObject = readme; AssetDatabase.OpenAsset(readme); }
        }

        static GameObject AddChild<T>(string name) where T : Component
        {
            var scene = EditorSceneManager.GetActiveScene();
            var d = MapBuilder.FindDescriptor(scene);
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Add " + name);
            if (d != null) go.transform.SetParent(d.transform, false);
            var view = SceneView.lastActiveSceneView;
            if (view != null) go.transform.position = view.pivot;
            go.AddComponent<T>();
            Selection.activeObject = go;
            return go;
        }

        // ------------------------------------------------------------ settings

        public static ModioSettings FindSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(ModioSettings)))
            {
                var s = AssetDatabase.LoadAssetAtPath<ModioSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null) return s;
            }
            return null;
        }

        /// <summary>The settings live in the SDK package's Resources folder so they ship with the SDK.</summary>
        public static ModioSettings GetOrCreateSettings()
        {
            var s = FindSettings();
            if (s != null) return s;
            string folder = Directory.Exists(Path.Combine(MapBuilder.ProjectRoot, PackageResources.Replace('/', Path.DirectorySeparatorChar)))
                ? PackageResources : FallbackResources;
            if (folder == FallbackResources) Directory.CreateDirectory(Path.Combine(MapBuilder.ProjectRoot, FallbackResources));
            AssetDatabase.Refresh();
            s = ScriptableObject.CreateInstance<ModioSettings>();
            AssetDatabase.CreateAsset(s, $"{folder}/{ModioSettings.ResourceName}.asset");
            AssetDatabase.SaveAssets();
            return s;
        }
    }
}
