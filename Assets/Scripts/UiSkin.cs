using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Re-skins the scenes' buttons at runtime with the UiIcons art (the scenes themselves are old binary
// files we don't edit). Buttons are matched by name; any other image button that carries its own
// text (ON / OFF / 3D / GO) gets the plain box and keeps its text.
public static class UiSkin
{
    public static readonly Color Ink = Color.white;

    static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string> {
        // main menu
        { "Start Game Button", "play" }, { "HighScore Button", "leaderboard" },
        { "Settings Button", "settings" }, { "Exit Button", "exit" },
        { "Back Button", "back" }, { "Increase Button", "up" }, { "Decrease Button", "down" },
        // game: pause button, pause menu and game over
        { "Pause Button", "pause" }, { "Resume Button", "play" }, { "Main Menu Btn", "menu" },
        { "Replay Button", "restart" }, { "Controls Button", "controls" },
        { "Music Off Btn", "music" }, { "Music On Btn", "music-off" },          // named after what they do
        { "Mute Btn", "sound" }, { "UnMute Btn", "sound-off" },
        // (the original names are swapped: "Enabler" is shown while vibration is on, and turns it off)
        { "Vibration Enabler Btn", "vibrate" }, { "Vibration Disabler Btn", "vibrate-off" },
    };

    // Old on-screen controls, replaced by swipes and kept hidden.
    static readonly HashSet<string> Skip = new HashSet<string> { "Left Button", "Right Button", "Down Button", "Rotate Button" };

    public static void Apply (Transform root) {
        foreach (Button b in root.GetComponentsInChildren<Button> (true)) {
            if (Skip.Contains (b.name) || b.name.EndsWith (" Special")) continue;
            Image img = b.GetComponent<Image> ();
            if (img == null) continue;                                       // text-only buttons (highscore tabs)
            if (img.type == Image.Type.Sliced) continue;                     // outlined text buttons (key slots, RESET) keep their shape
            string glyph;
            if (!Glyphs.TryGetValue (b.name, out glyph)) {
                if (b.GetComponentInChildren<Text> (true) == null) { Debug.Log ("[UiSkin] no icon for " + b.name); continue; }
                glyph = "";
            }
            SetButton (b, img, glyph);
        }
        foreach (Text t in root.GetComponentsInChildren<Text> (true)) FitWords (t);
    }

    // Shrinks a text until its longest word fits its box, so a wider font can't push words past
    // their box (a word too wide wraps letter by letter and then gets cut off). Best-fit texts just
    // get room to shrink further.
    public static void FitWords (Text t) {
        if (t == null || string.IsNullOrEmpty (t.text) || t.font == null) return;
        if (t.resizeTextForBestFit) {
            t.resizeTextMinSize = Mathf.Min (t.resizeTextMinSize, Mathf.Max (1, t.resizeTextMaxSize / 3));
            return;
        }
        t.verticalOverflow = VerticalWrapMode.Overflow;   // a taller line than the box: spill, don't vanish
        float width = ((RectTransform)t.transform).rect.width;
        if (width <= 1f) return;
        TextGenerator gen = t.cachedTextGeneratorForLayout;
        int size = t.fontSize, min = Mathf.Max (8, size / 2);
        while (size > min && WidestWord (t, gen, size) > width) size--;
        t.fontSize = size;
    }

    static float WidestWord (Text t, TextGenerator gen, int size) {
        TextGenerationSettings s = t.GetGenerationSettings (Vector2.zero);
        s.fontSize = size;
        s.resizeTextForBestFit = false;
        float widest = 0f;
        foreach (string w in t.text.Split (new[] { ' ', '\n' }, System.StringSplitOptions.RemoveEmptyEntries))
            widest = Mathf.Max (widest, gen.GetPreferredWidth (w, s) / t.pixelsPerUnit);
        return widest;
    }

    static void SetButton (Button b, Image img, string glyph) {
        img.sprite = UiIcons.Button (glyph, Ink);
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.color = Color.white;
        foreach (Image child in b.GetComponentsInChildren<Image> (true))      // the old separate icon images
            if (child != img) child.enabled = false;
        b.transform.localRotation = Quaternion.identity;                      // arrows were rotated triangles
        Still (b.gameObject);
    }

    // Moves a button sideways so its left edge sits a small margin inside the screen.
    public static void InsetLeft (RectTransform rt, float margin) {
        RectTransform canvas = (RectTransform)rt.GetComponentInParent<Canvas> ().rootCanvas.transform;
        Vector3[] c = new Vector3[4];
        rt.GetWorldCorners (c);
        float left = canvas.InverseTransformPoint (c [0]).x;
        float want = canvas.rect.xMin + margin;
        Vector3 shift = canvas.TransformVector (new Vector3 (want - left, 0, 0));
        rt.position += shift;
    }

    // A panel's header icon: the glyph alone.
    public static void Header (Image img, string glyph) {
        if (img == null) return;
        img.sprite = UiIcons.Glyph (glyph, Ink);
        img.preserveAspect = true;
        img.color = Color.white;
    }

    // Stops a scene animation (button bounce, title colour pulse) and leaves it at rest.
    public static void Still (GameObject go) {
        Animator a = go.GetComponent<Animator> ();
        if (a == null) return;
        a.enabled = false;
        go.transform.localScale = Vector3.one;
    }
}
