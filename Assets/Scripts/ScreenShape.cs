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

    // Wide once the screen is wider than WideAspect (width / height). Widescreen centres the board at
    // full height with the power bar in the column to its left; the board's width on screen and the
    // bar's both go with the screen's height, so the bar fits from the same shape everywhere: 1.58:1,
    // measured on a Mac window and a tablet (with a little margin). Narrower than that goes portrait.
    public const float WideAspect = 1.58f;
    public static bool Wide { get { return Screen.width > Screen.height * WideAspect; } }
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
        SceneManager.sceneLoaded += (s, m) => { FixAmbient (); FitCanvases (); };   // before the scene's Start: layouts read the canvas size
    }

    // The scenes (from Unity 5) carry broken lighting data: the ambient probe is NaN and infinity, and
    // the sky reflection baked from it is no better. GPUs make different things of it: Android's mostly
    // no light, Apple's Metal white (the menu tunnel's walls go blank), others black. Where the probe is
    // broken, use no ambient light and no sky reflection, the same everywhere: the walls then show
    // their own colours, shaded by the scene's lights.
    static bool fixAgain;
    static void FixAmbient () {
        var probe = RenderSettings.ambientProbe;
        bool broken = false;
        for (int c = 0; c < 3; c++)
            for (int k = 0; k < 9; k++)
                if (float.IsNaN (probe [c, k]) || float.IsInfinity (probe [c, k])) broken = true;
        if (!broken) return;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientProbe = new UnityEngine.Rendering.SphericalHarmonicsL2 ();
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        RenderSettings.reflectionIntensity = 0f;
        fixAgain = true;                 // and once more next frame, in case loading re-applies the scene's own
    }

    // The UI is laid out for 480 x 800. On a narrower (taller) screen it scales by a mix of width and
    // height, as it always has on phones; on anything wider it scales by height, so all 800 units of
    // height are there (a desktop window can be portrait and still wider than it's tall). At exactly
    // 480 x 800 the two agree, so nothing jumps.
    const float ReferenceAspect = 480f / 800f;
    static float Match { get { return Wide || Screen.width >= Screen.height * ReferenceAspect ? 1f : 0.5f; } }
    float fittedMatch;

    static void FitCanvases () {
        float match = Match;
        if (instance != null) instance.fittedMatch = match;
        foreach (CanvasScaler cs in FindObjectsByType<CanvasScaler> (FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) cs.matchWidthOrHeight = match;
        Canvas.ForceUpdateCanvases ();
    }

    void Update () {
        if (fixAgain) { FixAmbient (); fixAgain = false; }
        if (Match != fittedMatch) FitCanvases ();
        if (Wide == wasWide) return;
        wasWide = Wide;
        if (Changed != null) Changed ();
    }
}
