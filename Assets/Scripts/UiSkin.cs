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
        { "Replay Button", "restart" },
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
            string glyph;
            if (!Glyphs.TryGetValue (b.name, out glyph)) {
                if (b.GetComponentInChildren<Text> (true) == null) { Debug.Log ("[UiSkin] no icon for " + b.name); continue; }
                glyph = "";
            }
            SetButton (b, img, glyph);
        }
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
