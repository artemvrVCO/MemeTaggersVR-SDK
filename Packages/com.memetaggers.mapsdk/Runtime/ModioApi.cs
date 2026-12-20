using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MemeTaggers.Maps
{
    // ------------------------------------------------------------ JSON shapes (mod.io REST API v1)

    [Serializable] public class ModioLogo { public string original; public string thumb_320x180; public string thumb_640x360; public string thumb_1280x720; }
    [Serializable] public class ModioUser { public long id; public string username; public string profile_url; }
    [Serializable] public class ModioFilehash { public string md5; }
    [Serializable] public class ModioDownload { public string binary_url; public long date_expires; }

    [Serializable]
    public class ModioModfile
    {
        public long id;
        public long mod_id;
        public long filesize;
        public string filename;
        public string version;
        public int virus_status;
        public int virus_positive;
        public ModioFilehash filehash;
        public ModioDownload download;
    }

    [Serializable]
    public class ModioMod
    {
        public long id;
        public int status;
        public int visible;
        public string name;
        public string name_id;
        public string summary;
        public string profile_url;
        public ModioLogo logo;
        public ModioUser submitted_by;
        public ModioModfile modfile;
    }

    [Serializable] public class ModioTermsLink { public string text; public string url; public bool required; }
    [Serializable] public class ModioTermsLinks { public ModioTermsLink website; public ModioTermsLink terms; public ModioTermsLink privacy; public ModioTermsLink manage; }
    [Serializable] public class ModioTermsButton { public string text; }
    [Serializable] public class ModioTermsButtons { public ModioTermsButton agree; public ModioTermsButton disagree; }
    /// <summary>What to show players before signing them in (mod.io requires their agreement).</summary>
    [Serializable] public class ModioTerms { public string plaintext; public ModioTermsButtons buttons; public ModioTermsLinks links; }
    [Serializable] public class ModioAccessToken { public int code; public string access_token; public long date_expires; }
    [Serializable] public class ModioMessage { public int code; public string message; }

    [Serializable] public class ModioModList { public ModioMod[] data; public int result_count; public int result_offset; public int result_total; }
#pragma warning disable 0649 // filled in by JsonUtility
    [Serializable] class ModioErrorBody { public int code; public int error_ref; public string message; }
    [Serializable] class ModioErrorEnvelope { public ModioErrorBody error; }
#pragma warning restore 0649

    public class ModioException : Exception
    {
        public readonly long Status;
        public ModioException(long status, string message) : base(message) { Status = status; }
    }

    /// <summary>
    /// Minimal mod.io REST client (https://docs.mod.io/restapi). Reads use the game's API
    /// key; writes (uploading maps) need a user's OAuth 2 access token from
    /// mod.io > your account > Access. Works in play mode and in the editor.
    /// </summary>
    public class ModioApi
    {
        readonly ModioSettings _settings;

        public ModioApi(ModioSettings settings)
        {
            _settings = settings != null ? settings : throw new ArgumentNullException(nameof(settings));
        }

        public static ModioApi FromResources()
        {
            var s = ModioSettings.Load();
            return s != null && s.IsConfigured ? new ModioApi(s) : null;
        }

        string GameUrl => $"{_settings.ApiBase}/games/{_settings.gameId}";
        string Key => "api_key=" + UnityWebRequest.EscapeURL(_settings.apiKey.Trim());

        // ------------------------------------------------------------ reads

        /// <summary>List live maps. sort: "-downloads_total" (popular), "-date_live" (newest), "name".</summary>
        public async Task<ModioModList> GetMods(int offset, int limit, string search = null, string sort = "-downloads_total")
        {
            var url = new StringBuilder($"{GameUrl}/mods?{Key}&_offset={offset}&_limit={limit}");
            if (!string.IsNullOrEmpty(sort)) url.Append("&_sort=").Append(UnityWebRequest.EscapeURL(sort));
            if (!string.IsNullOrWhiteSpace(search)) url.Append("&_q=").Append(UnityWebRequest.EscapeURL(search.Trim()));
            if (!string.IsNullOrWhiteSpace(_settings.mapTag)) url.Append("&tags=").Append(UnityWebRequest.EscapeURL(_settings.mapTag.Trim()));
            return await Get<ModioModList>(url.ToString(), null);
        }

        public Task<ModioMod> GetMod(long modId, string token = null) =>
            Get<ModioMod>(token == null ? $"{GameUrl}/mods/{modId}?{Key}" : $"{GameUrl}/mods/{modId}", token);

        public Task<ModioModfile> GetModfile(long modId, long fileId) =>
            Get<ModioModfile>($"{GameUrl}/mods/{modId}/files/{fileId}?{Key}", null);

        /// <summary>Download a file to disk with progress (0..1).</summary>
        public static async Task DownloadFile(string url, string path, Action<float> progress, string token = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
            {
                req.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
                // A signed-in player's token lets downloads work while the game is still hidden on mod.io.
                if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token.Trim());
                await Send(req, progress, false);
                if (req.result != UnityWebRequest.Result.Success)
                    throw new ModioException(req.responseCode, $"Download failed: {req.error}");
            }
        }

        public static async Task<Texture2D> DownloadTexture(string url)
        {
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                await Send(req, null, false);
                return req.result == UnityWebRequest.Result.Success ? DownloadHandlerTexture.GetContent(req) : null;
            }
        }

        // ------------------------------------------------------------ player sign-in (email code)

        /// <summary>Terms text, buttons and links to show before signing a player in.</summary>
        public Task<ModioTerms> GetTerms() => Get<ModioTerms>($"{_settings.ApiBase}/authenticate/terms?{Key}", null);

        /// <summary>Emails a 5-digit security code to the player.</summary>
        public Task<ModioMessage> RequestEmailCode(string email)
        {
            var form = new WWWForm();
            form.AddField("email", email.Trim());
            return PostForm<ModioMessage>($"{_settings.ApiBase}/oauth/emailrequest?{Key}", form);
        }

        /// <summary>Swaps the emailed code for an access token (valid for up to a year).</summary>
        public Task<ModioAccessToken> ExchangeEmailCode(string email, string securityCode)
        {
            var form = new WWWForm();
            form.AddField("security_code", securityCode.Trim());
            if (!string.IsNullOrWhiteSpace(email)) form.AddField("email", email.Trim());
            return PostForm<ModioAccessToken>($"{_settings.ApiBase}/oauth/emailexchange?{Key}", form);
        }

        /// <summary>The signed-in player's profile.</summary>
        public Task<ModioUser> GetMe(string token) => Get<ModioUser>($"{_settings.ApiBase}/me", token);

        // ------------------------------------------------------------ writes (need a user token)

        /// <summary>Create a new mod. logoPng: PNG/JPG, 16:9, at least 512x288, under 8 MB.</summary>
        public Task<ModioMod> AddMod(string token, string name, string summary, string description, byte[] logoPng, bool visible, string metadata)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormDataSection("name", name),
                new MultipartFormDataSection("summary", Summary(summary, name)),
                new MultipartFormDataSection("visible", visible ? "1" : "0"),
                new MultipartFormFileSection("logo", logoPng, "logo.png", "image/png"),
            };
            if (!string.IsNullOrWhiteSpace(description)) form.Add(new MultipartFormDataSection("description", description));
            if (!string.IsNullOrEmpty(metadata)) form.Add(new MultipartFormDataSection("metadata_blob", metadata));
            if (!string.IsNullOrWhiteSpace(_settings.mapTag)) form.Add(new MultipartFormDataSection("tags[]", _settings.mapTag.Trim()));
            return Post<ModioMod>($"{GameUrl}/mods", token, form, null);
        }

        /// <summary>Update a mod's name/summary/description/visibility.</summary>
        public Task<ModioMod> EditMod(string token, long modId, string name, string summary, string description, bool visible, string metadata)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormDataSection("name", name),
                new MultipartFormDataSection("summary", Summary(summary, name)),
                new MultipartFormDataSection("visible", visible ? "1" : "0"),
            };
            if (!string.IsNullOrWhiteSpace(description)) form.Add(new MultipartFormDataSection("description", description));
            if (!string.IsNullOrEmpty(metadata)) form.Add(new MultipartFormDataSection("metadata_blob", metadata));
            return Post<ModioMod>($"{GameUrl}/mods/{modId}", token, form, null);
        }

        /// <summary>Replace a mod's logo.</summary>
        public async Task SetLogo(string token, long modId, byte[] logoPng)
        {
            var form = new List<IMultipartFormSection> { new MultipartFormFileSection("logo", logoPng, "logo.png", "image/png") };
            await Post<ModioMod>($"{GameUrl}/mods/{modId}/media", token, form, null);
        }

        /// <summary>Upload a new release (.zip, under 100 MB here) and make it the live file.</summary>
        public Task<ModioModfile> AddModfile(string token, long modId, string zipPath, string version, string changelog, string md5, Action<float> progress)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormFileSection("filedata", File.ReadAllBytes(zipPath), Path.GetFileName(zipPath), "application/zip"),
                new MultipartFormDataSection("version", string.IsNullOrWhiteSpace(version) ? "1.0.0" : version.Trim()),
                new MultipartFormDataSection("active", "true"),
                new MultipartFormDataSection("filehash", md5),
            };
            if (!string.IsNullOrWhiteSpace(changelog)) form.Add(new MultipartFormDataSection("changelog", changelog));
            return Post<ModioModfile>($"{GameUrl}/mods/{modId}/files", token, form, progress);
        }

        static string Summary(string summary, string name)
        {
            string s = string.IsNullOrWhiteSpace(summary) ? $"{name} - a custom map for MemeTaggers VR." : summary.Trim();
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > 250 ? s.Substring(0, 247) + "..." : s; // mod.io summary limit
        }

        // ------------------------------------------------------------ plumbing

        static async Task<T> Get<T>(string url, string token)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                Prepare(req, token);
                await Send(req, null, false);
                return Parse<T>(req);
            }
        }

        static async Task<T> Post<T>(string url, string token, List<IMultipartFormSection> form, Action<float> progress)
        {
            using (var req = UnityWebRequest.Post(url, form))
            {
                Prepare(req, token);
                await Send(req, progress, true);
                return Parse<T>(req);
            }
        }

        static async Task<T> PostForm<T>(string url, WWWForm form)
        {
            using (var req = UnityWebRequest.Post(url, form))
            {
                Prepare(req, null);
                await Send(req, null, true);
                return Parse<T>(req);
            }
        }

        static void Prepare(UnityWebRequest req, string token)
        {
            req.SetRequestHeader("Accept", "application/json");
            if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token.Trim());
            req.timeout = 0; // big uploads/downloads; we never block the main thread
        }

        static async Task Send(UnityWebRequest req, Action<float> progress, bool upload)
        {
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                progress?.Invoke(upload ? req.uploadProgress : req.downloadProgress);
                await Task.Delay(50);
            }
            progress?.Invoke(1f);
        }

        static T Parse<T>(UnityWebRequest req)
        {
            string text = req.downloadHandler != null ? req.downloadHandler.text : "";
            if (req.result != UnityWebRequest.Result.Success)
            {
                string msg = req.error;
                if (!string.IsNullOrEmpty(text) && text.TrimStart().StartsWith("{"))
                {
                    try
                    {
                        var err = JsonUtility.FromJson<ModioErrorEnvelope>(text);
                        if (err?.error != null && !string.IsNullOrEmpty(err.error.message))
                            msg = $"{err.error.message} (error {err.error.error_ref})";
                        if (req.responseCode == 422) msg += "\n" + text; // field-by-field validation errors
                    }
                    catch { /* keep the HTTP error */ }
                }
                if (req.responseCode == 401) msg += "\nYour mod.io token is missing, wrong or expired.";
                if (req.responseCode == 429) msg += "\nToo many requests to mod.io; wait a minute and try again.";
                throw new ModioException(req.responseCode, msg);
            }
            return JsonUtility.FromJson<T>(text);
        }
    }
}
