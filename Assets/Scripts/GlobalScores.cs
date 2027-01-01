using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// The global arcade leaderboard on qub3d.tdgalea.co.uk (server: Web/scores/qub3d_scores.py).
// Arcade scores that make the local table are sent too; each waits in a queue (kept in PlayerPrefs)
// until the server has answered, so a game finished offline is sent next time the game is online.
// The board shows each name's best score; the last one fetched is kept for when there's no network.
//
// Submissions are signed with a key the official builds carry (Resources/ScoreKey, written by
// QubBuild from ~/Keys/qub3d-scores.key and never committed). Builds without it can still show the
// board but don't submit.
public static class GlobalScores
{
    const string Url = "https://qub3d.tdgalea.co.uk/api/scores";
    public const int Size = 10;
    const int Timeout = 10;

    [Serializable] public class Entry { public string name; public int score; public int level; public string platform; public string date; }
    [Serializable] class EntryList { public List<Entry> items = new List<Entry> (); }

    [Serializable] class Submission {
        public string id, name, platform, version, sig;
        public int score, level, duration, pieces;
    }
    [Serializable] class Queue { public List<Submission> items = new List<Submission> (); }

    public enum State { Idle, Loading, Ready, Offline }
    public static State Status { get; private set; }
    public static List<Entry> Entries { get; private set; }

    const string QueueKey = "GlobalQueue", CacheKey = "GlobalBoard";

    // ---------------------------------------------------------------- submitting

    public static void Submit (string name, int score, int level, float seconds, int pieces) {
        string key = Key;
        if (key == null || score <= 0 || !NameFilter.Allowed (name) || name.Trim ('-', ' ').Length == 0) return;
        var s = new Submission {
            id = Guid.NewGuid ().ToString (), name = name.ToUpperInvariant (), score = score, level = level,
            duration = Mathf.Max (0, Mathf.RoundToInt (seconds)), pieces = pieces,
            platform = Platform, version = Application.version,
        };
        s.sig = Sign (key, s);
        Queue q = LoadQueue ();
        q.items.Add (s);
        while (q.items.Count > 50) q.items.RemoveAt (0);
        SaveQueue (q);
        Flush ();
    }

    // Sends whatever is waiting. Called after a submission and when the menu opens.
    public static void Flush () {
        if (flushing || Key == null || LoadQueue ().items.Count == 0) return;
        Run (FlushQueue ());
    }
    static bool flushing;

    static IEnumerator FlushQueue () {
        flushing = true;
        try {
            while (true) {
                Queue q = LoadQueue ();
                if (q.items.Count == 0) yield break;
                Submission s = q.items [0];
                using (var req = new UnityWebRequest (Url, "POST")) {
                    req.uploadHandler = new UploadHandlerRaw (Encoding.UTF8.GetBytes (JsonUtility.ToJson (s)));
                    req.downloadHandler = new DownloadHandlerBuffer ();
                    req.SetRequestHeader ("Content-Type", "application/json");
                    req.timeout = Timeout;
                    yield return req.SendWebRequest ();
                    long code = req.responseCode;
                    // No network, a server fault or too many at once: keep it for later.
                    if (req.result == UnityWebRequest.Result.ConnectionError || code == 0 || code >= 500 || code == 429) {
                        Debug.Log ("[GlobalScores] not sent yet (" + (code == 0 ? req.error : code.ToString ()) + ")");
                        yield break;
                    }
                    // Taken (200) or refused for good (4xx): either way it's done with.
                    Debug.Log ("[GlobalScores] " + s.name + " " + s.score + ": " + code + " " + req.downloadHandler.text);
                    q = LoadQueue ();
                    q.items.RemoveAll (x => x.id == s.id);
                    SaveQueue (q);
                    if (code == 200) Status = State.Idle;          // the board is out of date now
                }
            }
        } finally {
            flushing = false;
        }
    }

    // Must match signed_text in qub3d_scores.py.
    static string Sign (string key, Submission s) {
        string text = s.id + "|" + s.name + "|" + s.score + "|" + s.level + "|" + s.duration + "|" + s.pieces + "|" + s.platform + "|" + s.version;
        using (var h = new System.Security.Cryptography.HMACSHA256 (Encoding.UTF8.GetBytes (key))) {
            byte[] mac = h.ComputeHash (Encoding.UTF8.GetBytes (text));
            var sb = new StringBuilder (mac.Length * 2);
            foreach (byte b in mac) sb.Append (b.ToString ("x2"));
            return sb.ToString ();
        }
    }

    static Queue LoadQueue () {
        string json = PlayerPrefs.GetString (QueueKey, "");
        Queue q = null;
        if (json != "") try { q = JsonUtility.FromJson<Queue> (json); } catch (Exception) { }
        return q ?? new Queue ();
    }

    static void SaveQueue (Queue q) {
        PlayerPrefs.SetString (QueueKey, JsonUtility.ToJson (q));
        PlayerPrefs.Save ();
    }

    // ---------------------------------------------------------------- the board

    // Fetches the board (if it isn't already fresh) and calls done when there's something to show.
    public static void Fetch (Action done) {
        if (Entries == null) Entries = LoadCache ();
        if (Status == State.Ready && Time.unscaledTime - fetchedAt < 60f) { done (); return; }
        if (Status == State.Loading) { waiting += done; return; }
        Status = State.Loading;
        waiting += done;
        Run (FetchBoard ());
    }
    static Action waiting;
    static float fetchedAt = -999f;

    static IEnumerator FetchBoard () {
        using (var req = UnityWebRequest.Get (Url + "?limit=" + Size)) {
            req.timeout = Timeout;
            yield return req.SendWebRequest ();
            if (req.result == UnityWebRequest.Result.Success) {
                EntryList list = null;
                try { list = JsonUtility.FromJson<EntryList> ("{\"items\":" + req.downloadHandler.text + "}"); } catch (Exception) { }
                if (list != null) {
                    Entries = list.items;
                    Status = State.Ready;
                    fetchedAt = Time.unscaledTime;
                    PlayerPrefs.SetString (CacheKey, JsonUtility.ToJson (list));
                } else Status = State.Offline;
            } else {
                Debug.Log ("[GlobalScores] board unavailable: " + req.error);
                Status = State.Offline;
            }
        }
        Action d = waiting;
        waiting = null;
        if (d != null) d ();
    }

    static List<Entry> LoadCache () {
        string json = PlayerPrefs.GetString (CacheKey, "");
        if (json != "") try { var l = JsonUtility.FromJson<EntryList> (json); if (l != null) return l.items; } catch (Exception) { }
        return new List<Entry> ();
    }

    // ---------------------------------------------------------------- bits

    static string key;
    static bool keyLoaded;
    static string Key {
        get {
            if (!keyLoaded) {
                keyLoaded = true;
                var t = Resources.Load<TextAsset> ("ScoreKey");
                key = t != null && t.text.Trim ().Length > 0 ? t.text.Trim () : null;
            }
            return key;
        }
    }

    public static string Platform {
        get {
            switch (Application.platform) {
            case RuntimePlatform.Android:
                return SystemInfo.deviceModel.ToUpperInvariant ().Contains ("AMAZON AFT") ? "FIRE TV" : "ANDROID";
            case RuntimePlatform.OSXPlayer: return "MAC";
            case RuntimePlatform.WindowsPlayer: return "WINDOWS";
            case RuntimePlatform.LinuxPlayer: return "LINUX";
            case RuntimePlatform.WebGLPlayer: return "WEB";
            default: return "EDITOR";
            }
        }
    }

    static Runner runner;
    static void Run (IEnumerator job) {
        if (runner == null) {
            var go = new GameObject ("GlobalScores");
            UnityEngine.Object.DontDestroyOnLoad (go);
            runner = go.AddComponent<Runner> ();
        }
        runner.StartCoroutine (job);
    }
    class Runner : MonoBehaviour { }
}
