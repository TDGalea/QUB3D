using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Small helpers for UI built in code (the scenes are old binary files we don't edit), in the
// UiIcons style: white outlines, dark fills, the game's font. Sizes are in canvas units.
public static class UiKit
{
    public static RectTransform Rect (Transform parent, string name, Vector2 pos, Vector2 size) {
        var go = new GameObject (name, typeof (RectTransform));
        go.transform.SetParent (parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2 (0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static Text Label (Transform parent, string name, string text, Font font, int size, Vector2 pos, Vector2 box,
                              TextAnchor align = TextAnchor.MiddleCenter) {
        var t = Rect (parent, name, pos, box).gameObject.AddComponent<Text> ();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public static Image Picture (Transform parent, string name, Sprite sprite, Color colour, Vector2 pos, Vector2 size) {
        var img = Rect (parent, name, pos, size).gameObject.AddComponent<Image> ();
        img.sprite = sprite;
        img.color = colour;
        img.raycastTarget = false;
        return img;
    }

    // An icon button (glyph from UiIcons) or, with glyph "" and a label, a text button.
    public static Button Button (Transform parent, string name, string glyph, Vector2 pos, float size, UnityAction onClick,
                                 string label = null, Font font = null, int labelSize = 0) {
        var img = Picture (parent, name, UiIcons.Button (glyph, UiSkin.Ink), Color.white, pos, new Vector2 (size, size));
        img.raycastTarget = true;
        img.preserveAspect = true;
        var b = img.gameObject.AddComponent<Button> ();
        b.targetGraphic = img;
        b.onClick.AddListener (onClick);
        if (label != null) Label (img.transform, "Label", label, font, labelSize, Vector2.zero, new Vector2 (size, size));
        return b;
    }

    // Full-screen dimmed layer that swallows taps behind it; add content to the returned transform.
    public static RectTransform Overlay (Canvas canvas, string name, float dim = 0.75f) {
        var rt = Rect (canvas.transform, name, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        var img = rt.gameObject.AddComponent<Image> ();
        img.color = new Color (0, 0, 0, dim);
        rt.SetAsLastSibling ();
        return rt;
    }

    // A yes/no question on its own overlay. The overlay closes itself before calling back.
    // The question showing, if any. Back should close it (CancelAsk) rather than reach the menu behind.
    public static bool Asking { get { return asking != null; } }
    static GameObject asking, askedFrom;

    // Closes the question without answering it; the highlight goes back to the button that asked.
    public static void CancelAsk () {
        if (asking == null) return;
        GameAudio.Click ();
        Object.Destroy (asking);
        asking = null;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && askedFrom != null && askedFrom.activeInHierarchy) es.SetSelectedGameObject (askedFrom);
    }

    public static void Ask (Canvas canvas, Font font, string question, UnityAction yes, UnityAction no) {
        RectTransform o = Overlay (canvas, "Question");
        asking = o.gameObject;
        var current = UnityEngine.EventSystems.EventSystem.current;
        askedFrom = current != null ? current.currentSelectedGameObject : null;
        var box = Picture (o, "Box", UiIcons.Bar (false, UiSkin.Ink), Color.white, Vector2.zero, new Vector2 (400, 260));
        box.type = Image.Type.Sliced;
        box.raycastTarget = true;
        var q = Label (box.transform, "Question", question, font, 30, new Vector2 (0, 50), new Vector2 (360, 120));
        q.horizontalOverflow = HorizontalWrapMode.Wrap;
        Button (box.transform, "Yes", "", new Vector2 (-80, -60), 110, () => { GameAudio.Click (); Object.Destroy (o.gameObject); asking = null; yes (); }, "YES", font, 28);
        Button (box.transform, "No", "", new Vector2 (80, -60), 110, () => { GameAudio.Click (); Object.Destroy (o.gameObject); asking = null; no (); }, "NO", font, 28);
    }

    // A horizontal 0..1 slider. onRelease fires when the finger lifts (e.g. to play a sample sound).
    public static Slider Slider (Transform parent, string name, Vector2 pos, Vector2 size, float value,
                                 UnityAction<float> onChange, UnityAction onRelease = null) {
        RectTransform root = Rect (parent, name, pos, size);
        var track = Picture (root, "Track", UiIcons.Bar (false, UiSkin.Ink), Color.white, Vector2.zero, Vector2.zero);
        Stretch (track.rectTransform, 0, size.y * 0.25f);
        track.type = Image.Type.Sliced;
        track.raycastTarget = true;

        RectTransform fillArea = Rect (root, "Fill Area", Vector2.zero, Vector2.zero);
        Stretch (fillArea, size.y * 0.25f, size.y * 0.35f);
        var fill = Picture (fillArea, "Fill", UiIcons.Bar (true, UiSkin.Ink), new Color (1, 1, 1, 0.85f), Vector2.zero, Vector2.zero);
        fill.type = Image.Type.Sliced;
        Stretch (fill.rectTransform, 0, 0);

        RectTransform handleArea = Rect (root, "Handle Area", Vector2.zero, Vector2.zero);
        Stretch (handleArea, size.y * 0.5f, 0);
        var handle = Picture (handleArea, "Handle", UiIcons.Button ("", UiSkin.Ink), Color.white, Vector2.zero, new Vector2 (size.y, 0));
        handle.rectTransform.anchorMin = new Vector2 (0, 0);
        handle.rectTransform.anchorMax = new Vector2 (0, 1);
        handle.preserveAspect = true;
        handle.raycastTarget = true;

        var s = root.gameObject.AddComponent<Slider> ();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0;
        s.maxValue = 1;
        s.value = value;
        s.onValueChanged.AddListener (onChange);
        if (onRelease != null) {
            var trigger = root.gameObject.AddComponent<EventTrigger> ();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            e.callback.AddListener (_ => onRelease ());
            trigger.triggers.Add (e);
        }
        return s;
    }

    static void Stretch (RectTransform rt, float padX, float padY) {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2 (padX, padY);
        rt.offsetMax = new Vector2 (-padX, -padY);
    }
}
