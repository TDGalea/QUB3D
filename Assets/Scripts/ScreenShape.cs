using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Portrait or widescreen, and what kind of device this is.
//  - Wide (landscape) screens scale the UI by height instead of the portrait mix of width and height,
//    so menus made for a 480x800 portrait screen fit; the game HUD moves to the board's sides.
//  - Phones stay portrait; tablets may turn; TVs are landscape (see QubActivity on Android).
public class ScreenShape : MonoBehaviour
{
    public enum Kind { Phone, Tablet, Tv, Desktop }

    public static bool Wide { get { return Screen.width > Screen.height * 1.05f; } }
    public static event System.Action Changed;       // portrait <-> wide while running (a tablet turned)

    static Kind? kind;
    public static Kind Device {
        get {
            if (kind == null) {
#if UNITY_ANDROID && !UNITY_EDITOR
                try {
                    using (var a = new AndroidJavaClass ("uk.co.tdgalea.qub3d.QubActivity"))
                        kind = (Kind)a.CallStatic<int> ("deviceKind");
                } catch (System.Exception e) {
                    Debug.LogWarning ("[ScreenShape] device kind unavailable: " + e.Message);
                    kind = Kind.Phone;
                }
#else
                kind = Application.isMobilePlatform ? Kind.Phone : Kind.Desktop;
#endif
            }
            return kind.Value;
        }
    }

    // Which ways the screen may turn, by device.
    public static void ApplyOrientation () {
        Kind k = Device;
        bool portrait = k != Kind.Tv, landscape = k != Kind.Phone;
        Screen.autorotateToPortrait = portrait;
        Screen.autorotateToPortraitUpsideDown = portrait;
        Screen.autorotateToLandscapeLeft = landscape;
        Screen.autorotateToLandscapeRight = landscape;
        Screen.orientation = ScreenOrientation.AutoRotation;
    }

    static ScreenShape instance;
    bool wasWide;

    [RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create () {
        ApplyOrientation ();
        var go = new GameObject ("Screen Shape");
        DontDestroyOnLoad (go);
        instance = go.AddComponent<ScreenShape> ();
        instance.wasWide = Wide;
        SceneManager.sceneLoaded += (s, m) => FitCanvases ();   // before the scene's Start: layouts read the canvas size
    }

    static void FitCanvases () {
        float match = Wide ? 1f : 0.5f;
        foreach (CanvasScaler cs in FindObjectsByType<CanvasScaler> (FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) cs.matchWidthOrHeight = match;
        Canvas.ForceUpdateCanvases ();
    }

    void Update () {
        if (Wide == wasWide) return;
        wasWide = Wide;
        FitCanvases ();
        if (Changed != null) Changed ();
    }
}
