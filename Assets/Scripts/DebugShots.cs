using System.IO;
using UnityEngine;

// Testing aid for desktop builds: launched with `-qubShots <folder>`, the game saves a screenshot of
// itself every couple of seconds (shot-01.png, shot-02.png, ...). Normal launches never set it.
public class DebugShots : MonoBehaviour
{
    string dir;
    int n;
    float next;

    [RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create () {
        if (Application.isMobilePlatform || Application.isEditor) return;
        var args = System.Environment.GetCommandLineArgs ();
        int i = System.Array.IndexOf (args, "-qubShots");
        if (i < 0 || i + 1 >= args.Length) return;
        var go = new GameObject ("Debug Shots");
        DontDestroyOnLoad (go);
        var s = go.AddComponent<DebugShots> ();
        s.dir = args [i + 1];
        Directory.CreateDirectory (s.dir);
        s.next = 3f;
    }

    void Update () {
        if (Time.unscaledTime < next || n >= 40) return;
        next = Time.unscaledTime + 2f;
        ScreenCapture.CaptureScreenshot (Path.Combine (dir, "shot-" + (++n).ToString ("00") + ".png"));
    }
}
