using UnityEngine;

namespace MemeTaggers.Maps
{
    /// <summary>
    /// Which mod.io game the maps belong to. Filled in once by the game developer
    /// (MemeTaggers > 7. Set Up Custom Maps) and shipped inside the Map SDK, so mappers
    /// don't need to change it. These values are public: the API key only allows reading.
    /// Never put a personal OAuth token here; the Map Builder keeps that on your own PC.
    /// </summary>
    [CreateAssetMenu(menuName = "MemeTaggers Map SDK/mod.io Settings", fileName = ResourceName)]
    public class ModioSettings : ScriptableObject
    {
        public const string ResourceName = "MemeTaggersModioSettings";

        [Tooltip("Your game's ID on mod.io (game admin page > API Access).")]
        public long gameId;
        [Tooltip("Your game's read-only API key (game admin page > API Access).")]
        public string apiKey = "";
        [Tooltip("Use test.mod.io instead of mod.io (needs a game ID and key from test.mod.io).")]
        public bool useTestEnvironment = false;

        [Tooltip("Optional: a tag your game defines on mod.io for maps. Uploads get it and the game only lists mods with it.")]
        public string mapTag = "";
        [Tooltip("Largest map download the game accepts.")]
        public int maxMapSizeMB = 200;

        public bool IsConfigured => gameId > 0 && !string.IsNullOrWhiteSpace(apiKey);

        public string ApiBase => useTestEnvironment
            ? $"https://g-{gameId}.test.mod.io/v1"
            : $"https://g-{gameId}.modapi.io/v1";

        public string Website => useTestEnvironment ? "https://test.mod.io" : "https://mod.io";

        static ModioSettings _cached;

        /// <summary>The settings asset in a Resources folder, or null if it hasn't been created.</summary>
        public static ModioSettings Load()
        {
            if (_cached == null) _cached = Resources.Load<ModioSettings>(ResourceName);
            return _cached;
        }
    }
}
