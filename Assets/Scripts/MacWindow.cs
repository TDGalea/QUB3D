using System.Runtime.InteropServices;
using UnityEngine;

// On the Mac, the window can't be resized smaller than MinWidth x MinHeight (points) — below that the
// menus stop being readable. Unity has no setting for it, so the QubMac plugin sets it on the window.
public class MacWindow : MonoBehaviour
{
    const float MinWidth = 400f, MinHeight = 560f;

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    [DllImport ("QubMac")] static extern int QubWindow_MinSize (float w, float h);

    [RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create () {
        var go = new GameObject ("Mac Window");
        DontDestroyOnLoad (go);
        go.AddComponent<MacWindow> ();
    }

    // The window may not be up on the first frames: keep trying for a few seconds.
    void Update () {
        bool done;
        try { done = QubWindow_MinSize (MinWidth, MinHeight) > 0; }
        catch (System.Exception e) { Debug.LogWarning ("[MacWindow] " + e.Message); done = true; }
        if (done || Time.unscaledTime > 10f) Destroy (gameObject);
    }
#endif
}
