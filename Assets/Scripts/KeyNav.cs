using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menus without a touch screen (keyboard, TV remote, gamepad): the arrow keys / D-pad move a
// highlight between the buttons of whichever panel is on top, Select / Enter presses (through the
// EventSystem), and a horizontal slider takes left / right itself. The highlight only shows once a
// key has been used, and hides again on a touch or click. Nothing happens during play.
public class KeyNav : MonoBehaviour
{
    public static bool Using;          // keys are being used for the menus
    public static object Modal;        // a screen handling the keys itself (name entry, key listening)

    // A modal screen is done. A direction still held from it (say the arrow just bound to an action)
    // mustn't then move the highlight: directions wait until every arrow is let go.
    public static void EndModal (object owner) {
        if (Modal != owner) return;
        Modal = null;
        waitForRelease = true;
    }
    static bool waitForRelease;

    static KeyNav instance;
    Game game;
    RectTransform ring;
    Image ringImage;
    readonly HashSet<Selectable> unhooked = new HashSet<Selectable> ();
    readonly List<Selectable> candidates = new List<Selectable> ();

    static readonly Color RingColour = new Color (1f, 0.92f, 0.65f);
    const float FirstRepeat = 0.4f, NextRepeat = 0.15f;
    Vector2Int heldDir;
    float nextMove;
    bool sliderMoved;

    [RuntimeInitializeOnLoadMethod (RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create () {
        if (instance != null) return;
        var go = new GameObject ("Key Nav");
        DontDestroyOnLoad (go);
        instance = go.AddComponent<KeyNav> ();
    }

    void Awake () {
        var canvasGo = new GameObject ("Focus Canvas", typeof (Canvas));
        canvasGo.transform.SetParent (transform, false);
        Canvas c = canvasGo.GetComponent<Canvas> ();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 500;
        var r = new GameObject ("Focus Ring", typeof (RectTransform), typeof (Image));
        r.transform.SetParent (canvasGo.transform, false);
        ring = (RectTransform)r.transform;
        ring.anchorMin = ring.anchorMax = Vector2.zero;
        ringImage = r.GetComponent<Image> ();
        ringImage.sprite = RingSprite ();
        ringImage.type = Image.Type.Sliced;
        ringImage.fillCenter = false;
        ringImage.raycastTarget = false;
        ringImage.enabled = false;
        SceneManager.sceneLoaded += (s, m) => { game = null; unhooked.Clear (); };
    }

    bool InPlay {
        get {
            if (game == null) game = FindAnyObjectByType<Game> ();
            return game != null && game.enabled && Time.timeScale > 0f;
        }
    }

    // LateUpdate, after the EventSystem: a key's first press only shows the highlight (Select doesn't
    // also press the button just chosen), however Unity orders the two that frame.
    void LateUpdate () {
        if (Input.GetMouseButtonDown (0) || Input.touchCount > 0) Using = false;
        EventSystem es = EventSystem.current;
        if (es == null) { ringImage.enabled = false; return; }

        if (InPlay) {
            if (es.currentSelectedGameObject != null) es.SetSelectedGameObject (null);   // Select mustn't press the pause button
            ringImage.enabled = false;
            return;
        }

        Vector2Int dir = Direction ();
        bool confirm = Controls.ConfirmPressed ();
        if (Modal == null) {
            Gather ();
            Selectable current = es.currentSelectedGameObject != null ? es.currentSelectedGameObject.GetComponent<Selectable> () : null;
            bool valid = current != null && candidates.Contains (current);
            // The EventSystem presses buttons and steps sliders for keys it reads itself, but not for a
            // Mac controller (Pad), so do that here: Select presses once the highlight is showing.
            bool padPress = Pad.Native && Using && valid && Pad.Pressed (KeyCode.JoystickButton0);

            if (dir != Vector2Int.zero || confirm) {
                if (!Using || !valid) {
                    Using = true;
                    if (!valid) { Select (Default ()); dir = Vector2Int.zero; }
                }
            } else if (Using && !valid && candidates.Count > 0) {
                Select (Default ());                    // the panel changed under us
            }

            current = es.currentSelectedGameObject != null ? es.currentSelectedGameObject.GetComponent<Selectable> () : null;
            if (dir != Vector2Int.zero && current != null) {
                Slider slider = current as Slider;
                bool sliderTakes = slider != null && dir.y == 0 && slider.direction <= Slider.Direction.RightToLeft;
                if (sliderTakes) {
                    sliderMoved = true;                 // the EventSystem steps the slider
                    if (Pad.HeldUnseen (KeyCode.LeftArrow) || Pad.HeldUnseen (KeyCode.RightArrow))
                        ExecuteEvents.Execute (current.gameObject, new AxisEventData (es) { moveDir = dir.x < 0 ? MoveDirection.Left : MoveDirection.Right }, ExecuteEvents.moveHandler);
                }
                else { Selectable next = Find (current, dir); if (next != null) Select (next); }
            }
            if (padPress && current != null) ExecuteEvents.Execute (current.gameObject, new BaseEventData (es), ExecuteEvents.submitHandler);
        }

        // A slider moved with keys: once the key is let go, act as if a finger lifted (sample sound, save).
        if (sliderMoved && !Controls.Hold (KeyCode.LeftArrow) && !Controls.Hold (KeyCode.RightArrow)) {
            sliderMoved = false;
            if (es.currentSelectedGameObject != null)
                ExecuteEvents.Execute (es.currentSelectedGameObject, new PointerEventData (es), ExecuteEvents.pointerUpHandler);
        }

        DrawRing (es);
    }

    // Arrow keys (the D-pad on a remote), repeating while held.
    Vector2Int Direction () {
        Vector2Int d = Vector2Int.zero;
        if (Controls.Hold (KeyCode.UpArrow)) d = Vector2Int.up;
        else if (Controls.Hold (KeyCode.DownArrow)) d = Vector2Int.down;
        else if (Controls.Hold (KeyCode.LeftArrow)) d = Vector2Int.left;
        else if (Controls.Hold (KeyCode.RightArrow)) d = Vector2Int.right;
        if (d == Vector2Int.zero) waitForRelease = false;
        if (d == Vector2Int.zero || waitForRelease) { heldDir = Vector2Int.zero; return Vector2Int.zero; }
        float now = Time.unscaledTime;
        if (d != heldDir) { heldDir = d; nextMove = now + FirstRepeat; return d; }
        if (now >= nextMove) { nextMove = now + NextRepeat; return d; }
        return Vector2Int.zero;
    }

    // The buttons of the top-most panel: the canvas child, of the highest-drawn canvas, that's drawn last.
    void Gather () {
        candidates.Clear ();
        int bestOrder = int.MinValue, bestSibling = int.MinValue;
        foreach (Selectable s in Selectable.allSelectablesArray) {
            if (!s.IsInteractable () || !s.gameObject.activeInHierarchy) continue;
            Canvas canvas = s.GetComponentInParent<Canvas> ();
            if (canvas == null) continue;
            Canvas root = canvas.rootCanvas;
            Transform panel = s.transform;
            while (panel.parent != null && panel.parent != root.transform) panel = panel.parent;
            int order = root.sortingOrder, sibling = panel.GetSiblingIndex ();
            if (order > bestOrder || (order == bestOrder && sibling > bestSibling)) {
                bestOrder = order; bestSibling = sibling; candidates.Clear ();
            }
            if (order == bestOrder && sibling == bestSibling) candidates.Add (s);
        }
        foreach (Selectable s in candidates)          // our navigation replaces Unity's automatic one
            if (unhooked.Add (s)) {
                s.navigation = new Navigation { mode = Navigation.Mode.None };
                ColorBlock cb = s.colors;                 // the ring shows the selection; don't also dim it
                cb.selectedColor = cb.normalColor;
                cb.highlightedColor = cb.normalColor;
                s.colors = cb;
            }
    }

    // Top-most, then left-most, preferring anything but a back button.
    Selectable Default () {
        Selectable best = null;
        bool bestBack = true;
        Vector2 bestPos = Vector2.zero;
        foreach (Selectable s in candidates) {
            Vector2 p = Centre (s);
            bool back = s.name.Contains ("Back");
            bool better = best == null || (bestBack && !back) ||
                          (back == bestBack && (p.y > bestPos.y + 1f || (Mathf.Abs (p.y - bestPos.y) <= 1f && p.x < bestPos.x)));
            if (better) { best = s; bestBack = back; bestPos = p; }
        }
        return best;
    }

    // The next button that way: the nearest row (or column) first, even if a little off to one side,
    // but nothing more than about 60 degrees off the direction pressed.
    Selectable Find (Selectable from, Vector2Int dir) {
        Vector2 c = Centre (from), d = dir;
        Selectable best = null;
        float bestScore = float.MaxValue;
        foreach (Selectable s in candidates) {
            if (s == from) continue;
            Vector2 v = Centre (s) - c;
            float along = Vector2.Dot (v, d);
            if (along <= 1f) continue;
            float across = Mathf.Abs (v.x * d.y - v.y * d.x);
            if (across > along * 2f) continue;
            float score = along + across * 0.3f;
            if (score < bestScore) { bestScore = score; best = s; }
        }
        return best;
    }

    void Select (Selectable s) {
        if (s == null) return;
        EventSystem.current.SetSelectedGameObject (s.gameObject);
        ScrollIntoView ((RectTransform)s.transform);
    }

    static readonly Vector3[] corners = new Vector3[4];

    static Rect ScreenRect (RectTransform rt) {
        rt.GetWorldCorners (corners);
        Canvas canvas = rt.GetComponentInParent<Canvas> ();
        Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        Vector2 a = RectTransformUtility.WorldToScreenPoint (cam, corners [0]);
        Vector2 b = RectTransformUtility.WorldToScreenPoint (cam, corners [2]);
        return Rect.MinMaxRect (Mathf.Min (a.x, b.x), Mathf.Min (a.y, b.y), Mathf.Max (a.x, b.x), Mathf.Max (a.y, b.y));
    }

    static Vector2 Centre (Selectable s) { return ScreenRect ((RectTransform)s.transform).center; }

    // Inside a scroll view, scroll just enough to show the selected button.
    static void ScrollIntoView (RectTransform target) {
        ScrollRect scroll = target.GetComponentInParent<ScrollRect> ();
        if (scroll == null || scroll.content == null) return;
        RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        Rect t = ScreenRect (target), v = ScreenRect (view);
        float margin = t.height * 0.3f, shift = 0f;
        if (t.yMax + margin > v.yMax) shift = t.yMax + margin - v.yMax;        // above: move content down
        else if (t.yMin - margin < v.yMin) shift = t.yMin - margin - v.yMin;   // below: move content up
        if (shift == 0f) return;
        float scale = v.height / Mathf.Max (1f, view.rect.height);
        scroll.StopMovement ();
        scroll.content.anchoredPosition -= new Vector2 (0, shift / scale);
    }

    // A rounded outline with a soft glow outside it; 9-sliced around any button.
    static Sprite RingSprite () {
        const int n = 96, edge = 30;
        const float radius = 16f, line = 3.5f, glow = 12f;
        var tex = new Texture2D (n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        float inner = edge;                               // the outline runs along the slice border
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++) {
                float d = UiIcons.RoundedBox (new Vector2 (x + 0.5f, y + 0.5f), new Vector2 (n / 2f, n / 2f),
                                              new Vector2 (n / 2f - inner, n / 2f - inner), radius);
                float a = Mathf.Abs (d) <= line ? 1f : Mathf.Clamp01 (1f - Mathf.Abs (d) + line);
                if (d > line) a = Mathf.Max (a, 0.45f * Mathf.Pow (Mathf.Clamp01 (1f - (d - line) / glow), 2f));
                px [y * n + x] = new Color (1, 1, 1, a);
            }
        tex.SetPixels (px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply ();
        return Sprite.Create (tex, new Rect (0, 0, n, n), new Vector2 (0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                              new Vector4 (edge + radius, edge + radius, edge + radius, edge + radius));
    }

    void DrawRing (EventSystem es) {
        GameObject sel = es.currentSelectedGameObject;
        bool show = Using && sel != null && sel.activeInHierarchy;
        ringImage.enabled = show;
        if (!show) return;
        Rect r = ScreenRect ((RectTransform)sel.transform);
        float unit = Mathf.Min (Screen.width, Screen.height) / 480f;
        // The sprite's outline sits 30px in from its edge; scale it so the line lands just outside the button.
        float k = 0.9f / unit;                               // sprite pixels per screen pixel
        float edgePx = 30f / k, pad = 5f * unit;
        ring.anchoredPosition = r.center;
        ring.sizeDelta = new Vector2 (r.width + 2 * (edgePx + pad), r.height + 2 * (edgePx + pad));
        ringImage.pixelsPerUnitMultiplier = k;
        Color c = RingColour;
        c.a = 0.75f + 0.25f * Mathf.Sin (Time.unscaledTime * 6f);
        ringImage.color = c;
    }
}
