using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// One per map scene. Holds the map's name and settings. Put every object of your map
    /// in the same scene as this component, then build and upload it with
    /// MemeTaggers Map SDK > Map Builder.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MemeTaggers Map SDK/Map Descriptor")]
    public class MapDescriptor : MonoBehaviour
    {
        [Header("About")]
        public string mapName = "My Map";
        public string author = "";
        [TextArea(2, 6)] public string description = "";
        [Tooltip("Version of this map, e.g. 1.0.0. Raise it every time you upload an update.")]
        public string version = "1.0.0";

        [Header("Gameplay")]
        [Tooltip("If a player falls below this height (world Y), they respawn at a spawn point.")]
        public float respawnHeight = -30f;

        [Header("mod.io")]
        [Tooltip("Optional picture for mod.io (16:9, at least 512x288). Leave empty to take a screenshot from the first spawn point.")]
        public Texture2D thumbnail;
        [Tooltip("Filled in automatically after the first upload. Clear it to upload as a brand-new map.")]
        public long modioModId;

        void OnDrawGizmosSelected()
        {
            // Respawn plane
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.25f);
            Vector3 c = transform.position;
            c.y = respawnHeight;
            Gizmos.DrawCube(c, new Vector3(60f, 0.02f, 60f));
        }
    }
}
