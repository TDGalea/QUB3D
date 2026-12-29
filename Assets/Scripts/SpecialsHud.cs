using UnityEngine;
using UnityEngine.UI;

// The POWER blocks (one per special that can be held, four sections each) and the four special
// buttons, along the bottom of the game screen.
// Built in code (icons are drawn procedurally) so the scenes don't need editing.
public class SpecialsHud : MonoBehaviour
{
    Game game;
    RectTransform canvasRT;
    RectTransform barRow, iconRow;
    int layoutFrames = 0;
    Image[,] sections;            // [block, section]
    Image[] glows;                // behind each block, lit while that block is a held special
    RectTransform[] blocks;
    Text hintText, freezeText;
    Button[] buttons;
    Image[] icons;
    float flashStart = -1f;
    int flashBlock = -1;
    static Sprite glowSprite;
    static readonly Color GlowTint = new Color (1f, 0.92f, 0.65f);   // warm white, like the original 2x2 glow

    static readonly Game.Special[] Order = { Game.Special.Rows, Game.Special.Columns, Game.Special.Colour, Game.Special.Freeze };
    static readonly int[] IconColour = { 3, 2, 1, 4 };   // red, green, blue, yellow cube colours

    public static SpecialsHud Create (Game game, Text style) {
        Canvas canvas = style.canvas.rootCanvas;
        var go = new GameObject ("Specials HUD", typeof (RectTransform));
        go.transform.SetParent (canvas.transform, false);
        Transform pause = canvas.transform.Find ("Pause Panel");           // stay underneath the pause / game over panels
        if (pause != null) go.transform.SetSiblingIndex (pause.GetSiblingIndex ());
        var hud = go.AddComponent<SpecialsHud> ();
        hud.game = game;
        hud.Build ((RectTransform)canvas.transform, style);
        hud.Refresh ();
        return hud;
    }

    void Build (RectTransform canvasRect, Text style) {
        RectTransform root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2 (0.5f, 0.5f);
        root.pivot = new Vector2 (0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;
        canvasRT = canvasRect;
        float W = canvasRect.rect.width;

        float icon = W * 0.17f, step = W * 0.215f;
        int fontSize = Mathf.Max (12, Mathf.RoundToInt (style.fontSize * 0.5f));

        barRow = Row ("Power Row");
        iconRow = Row ("Icon Row");

        // POWER  [||||]  [||||]  [||||]
        MakeText ("Power Label", "POWER", style, fontSize, new Vector2 (-W * 0.36f, 0), new Vector2 (W * 0.22f, W * 0.08f), TextAnchor.MiddleCenter);
        int nb = Game.MaxSpecials, ns = Game.PowerSegments;
        float blockW = W * 0.19f, blockH = W * 0.04f, blockGap = W * 0.055f, secGap = W * 0.008f;
        float firstX = W * 0.1f - (nb - 1) * (blockW + blockGap) * 0.5f;
        float secW = (blockW - secGap * (ns - 1)) / ns;
        sections = new Image[nb, ns];
        glows = new Image[nb];
        blocks = new RectTransform[nb];
        for (int b = 0; b < nb; b++) {
            var block = new GameObject ("Power Block " + b, typeof (RectTransform));
            block.transform.SetParent (barRow, false);
            blocks [b] = (RectTransform)block.transform;
            blocks [b].sizeDelta = new Vector2 (blockW, blockH);
            blocks [b].anchoredPosition = new Vector2 (firstX + b * (blockW + blockGap), 0);

            var glow = new GameObject ("Glow", typeof (RectTransform), typeof (Image));
            glow.transform.SetParent (block.transform, false);
            ((RectTransform)glow.transform).sizeDelta = new Vector2 (blockW + W * 0.07f, blockH + W * 0.07f);
            glows [b] = glow.GetComponent<Image> ();
            glows [b].sprite = GlowSprite ();
            glows [b].type = Image.Type.Sliced;
            glows [b].pixelsPerUnitMultiplier = 26f / (W * 0.04f);
            glows [b].raycastTarget = false;

            for (int i = 0; i < ns; i++) {
                var sec = new GameObject ("Section " + i, typeof (RectTransform), typeof (Image));
                sec.transform.SetParent (block.transform, false);
                var rt = (RectTransform)sec.transform;
                rt.sizeDelta = new Vector2 (secW, blockH);
                rt.anchoredPosition = new Vector2 (-blockW * 0.5f + secW * 0.5f + i * (secW + secGap), 0);
                sections [b, i] = sec.GetComponent<Image> ();
                sections [b, i].raycastTarget = false;
            }
        }

        // Four special buttons
        buttons = new Button[Order.Length];
        icons = new Image[Order.Length];
        for (int i = 0; i < Order.Length; i++) {
            var b = new GameObject (Order [i] + " Special", typeof (RectTransform), typeof (Image), typeof (Button));
            b.transform.SetParent (iconRow, false);
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2 (icon, icon);
            rt.anchoredPosition = new Vector2 ((i - 1.5f) * step, 0);
            icons [i] = b.GetComponent<Image> ();
            icons [i].sprite = IconSprite (Order [i], game.ColourOf (IconColour [i]));
            buttons [i] = b.GetComponent<Button> ();
            buttons [i].transition = Selectable.Transition.None;
            Game.Special s = Order [i];
            buttons [i].onClick.AddListener (() => game.UseSpecial (s));
        }
        freezeText = MakeText ("Freeze Count", "", style, fontSize, Vector2.zero, new Vector2 (icon * 0.5f, icon * 0.4f), TextAnchor.LowerRight);
        freezeText.transform.SetParent (buttons [3].transform, false);
        var frt = (RectTransform)freezeText.transform;
        frt.anchoredPosition = new Vector2 (icon * 0.3f, -icon * 0.3f);

        hintText = MakeText ("Special Hint", "", style, Mathf.RoundToInt (fontSize * 1.6f), new Vector2 (0, W * 0.1f), new Vector2 (W, W * 0.12f), TextAnchor.MiddleCenter);
        hintText.transform.SetParent (barRow, false);
    }

    RectTransform Row (string name) {
        var go = new GameObject (name, typeof (RectTransform));
        go.transform.SetParent (transform, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    Text MakeText (string name, string text, Text style, int size, Vector2 pos, Vector2 box, TextAnchor align) {
        var go = new GameObject (name, typeof (RectTransform), typeof (Text));
        go.transform.SetParent (barRow != null ? (Transform)barRow : transform, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = box;
        rt.anchoredPosition = pos;
        var t = go.GetComponent<Text> ();
        t.font = style.font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    public void Refresh () {
        if (sections == null) return;
        for (int b = 0; b < blocks.Length; b++) {
            bool full = b < game.specialsHeld;
            int filled = full ? Game.PowerSegments : (b == game.specialsHeld ? game.powerSegments : 0);
            for (int i = 0; i < Game.PowerSegments; i++)
                sections [b, i].color = i < filled ? new Color (GlowTint.r, GlowTint.g, GlowTint.b, 0.95f) : new Color (1f, 1f, 1f, 0.13f);
            glows [b].enabled = full;
        }
        bool usable = game.specialsHeld > 0;
        for (int i = 0; i < icons.Length; i++) {
            bool active = (Order [i] == Game.Special.Freeze && game.freezeRemaining > 0) || (Order [i] == Game.Special.Colour && game.pickingColour);
            icons [i].color = new Color (1f, 1f, 1f, usable || active ? 1f : 0.3f);
        }
        freezeText.text = game.freezeRemaining > 0 ? game.freezeRemaining.ToString () : "";
    }

    // Rows sit in the gap under the board: power bar a quarter of the way down, icons at about 62%.
    // Done a couple of frames in, once CameraFit has settled the camera.
    void LateUpdate () {
        if (layoutFrames < 0) return;
        if (++layoutFrames < 3) return;
        layoutFrames = -1;
        Canvas canvas = canvasRT.GetComponent<Canvas> ();
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        float boardBottom = game.BoardBottomScreenY ();
        float gap = Mathf.Max (boardBottom, Screen.height * 0.12f);
        barRow.anchoredPosition = ScreenToCanvas (gap * 0.78f, uiCam);
        iconRow.anchoredPosition = ScreenToCanvas (gap * 0.40f, uiCam);
    }

    Vector2 ScreenToCanvas (float screenY, Camera uiCam) {
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle (canvasRT, new Vector2 (Screen.width * 0.5f, screenY), uiCam, out local);
        return new Vector2 (0, local.y);
    }

    public void ShowHint (string text) { hintText.text = text ?? ""; }

    public void Flash (int block) { flashStart = Time.time; flashBlock = block; }

    void Update () {
        if (icons == null) return;
        // Pulse whichever special is in effect, and the count when a new special is gained.
        float pulse = 1f + 0.12f * Mathf.Sin (Time.time * 8f);
        for (int i = 0; i < icons.Length; i++) {
            bool active = (Order [i] == Game.Special.Freeze && game.freezeRemaining > 0) || (Order [i] == Game.Special.Colour && game.pickingColour);
            icons [i].transform.localScale = Vector3.one * (active ? pulse : 1f);
        }
        // Held specials: a slow, subtle breathing glow. A newly filled block pops briefly.
        float breathe = 0.45f + 0.15f * Mathf.Sin (Time.time * 2.5f);
        for (int b = 0; b < glows.Length; b++) {
            Color g = GlowTint; g.a = breathe;
            glows [b].color = g;
            blocks [b].localScale = Vector3.one;
        }
        if (flashStart >= 0 && flashBlock >= 0 && flashBlock < blocks.Length) {
            float t = (Time.time - flashStart) / 0.5f;
            blocks [flashBlock].localScale = Vector3.one * (t >= 1f ? 1f : 1f + 0.35f * Mathf.Sin (t * Mathf.PI));
            if (t >= 1f) flashStart = -1f;
        }
        if (hintText.text != "") hintText.color = new Color (1f, 1f, 1f, 0.6f + 0.4f * Mathf.Sin (Time.time * 5f));
    }

    // Soft rounded glow, 9-sliced so it stretches around a block of any size.
    static Sprite GlowSprite () {
        if (glowSprite != null) return glowSprite;
        const int n = 64, pad = 22;
        var tex = new Texture2D (n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++) {
                float d = RoundedBox (new Vector2 (x + 0.5f, y + 0.5f), new Vector2 (n / 2f, n / 2f), new Vector2 (n / 2f - pad, n / 2f - pad), 4f);
                float a = d <= 0 ? 0.55f : Mathf.Pow (Mathf.Clamp01 (1f - d / pad), 2f);   // dim inside, soft falloff outside
                px [y * n + x] = new Color (1f, 1f, 1f, a);
            }
        tex.SetPixels (px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply ();
        glowSprite = Sprite.Create (tex, new Rect (0, 0, n, n), new Vector2 (0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4 (pad + 4, pad + 4, pad + 4, pad + 4));
        return glowSprite;
    }

    // ---------------------------------------------------------------- icons
    // A rounded square in the cube style (bright outline, dark fill) with a simple glyph.

    const int N = 128;

    Sprite IconSprite (Game.Special s, Color colour) {
        var tex = new Texture2D (N, N, TextureFormat.RGBA32, false);
        var px = new Color[N * N];
        Color fill = new Color (colour.r * 0.22f, colour.g * 0.22f, colour.b * 0.22f, 0.92f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++) {
                Vector2 p = new Vector2 (x + 0.5f, y + 0.5f);
                float d = RoundedBox (p, new Vector2 (64, 64), new Vector2 (60, 60), 20);
                Color c = Color.clear;
                if (d < 0) c = fill;
                float border = Mathf.Clamp01 (1f - Mathf.Abs (d + 4f) / 4.5f);          // ~8px outline
                c = Over (c, colour, border);
                float g = Glyph (s, p);
                if (g > 0) c = Over (c, s == Game.Special.Colour ? PaletteAt (p) : colour, g);
                px [y * N + x] = c;
            }
        tex.SetPixels (px);
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply ();
        return Sprite.Create (tex, new Rect (0, 0, N, N), new Vector2 (0.5f, 0.5f), 100f);
    }

    static float RoundedBox (Vector2 p, Vector2 centre, Vector2 half, float r) {
        Vector2 q = new Vector2 (Mathf.Abs (p.x - centre.x), Mathf.Abs (p.y - centre.y)) - half + new Vector2 (r, r);
        return new Vector2 (Mathf.Max (q.x, 0), Mathf.Max (q.y, 0)).magnitude + Mathf.Min (Mathf.Max (q.x, q.y), 0) - r;
    }

    static Color Over (Color under, Color top, float a) {
        a = Mathf.Clamp01 (a) * top.a;
        Color c = Color.Lerp (under, top, a);
        c.a = Mathf.Max (under.a, a);
        return c;
    }

    static float Box (Vector2 p, float x0, float y0, float x1, float y1) {
        float d = Mathf.Max (Mathf.Max (x0 - p.x, p.x - x1), Mathf.Max (y0 - p.y, p.y - y1));
        return Mathf.Clamp01 (0.5f - d);
    }

    float Glyph (Game.Special s, Vector2 p) {
        switch (s) {
        case Game.Special.Rows:      // three bars along the bottom
            return Mathf.Max (Box (p, 30, 26, 98, 39), Mathf.Max (Box (p, 30, 45, 98, 58), Box (p, 30, 64, 98, 77)));
        case Game.Special.Columns:   // three bars down the middle
            return Mathf.Max (Box (p, 37, 26, 50, 102), Mathf.Max (Box (p, 57.5f, 26, 70.5f, 102), Box (p, 78, 26, 91, 102)));
        case Game.Special.Colour:    // a ring of colour dots
            for (int i = 0; i < 6; i++) {
                float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
                Vector2 c = new Vector2 (64 + 27 * Mathf.Cos (a), 64 + 27 * Mathf.Sin (a));
                float d = Vector2.Distance (p, c) - 10f;
                if (d < 0.5f) return Mathf.Clamp01 (0.5f - d);
            }
            return 0;
        case Game.Special.Freeze:    // hourglass
            float caps = Mathf.Max (Box (p, 34, 98, 94, 105), Box (p, 34, 23, 94, 30));
            float dy = Mathf.Abs (p.y - 64f);
            float half = 4f + dy / 34f * 24f;
            float glass = (dy <= 34f) ? Mathf.Clamp01 (half - Mathf.Abs (p.x - 64f) + 0.5f) : 0f;
            return Mathf.Max (caps, glass);
        }
        return 0;
    }

    Color PaletteAt (Vector2 p) {
        float a = Mathf.Atan2 (p.y - 64, p.x - 64) - Mathf.PI / 2f;
        int i = Mathf.RoundToInt (a / (Mathf.PI / 3f));
        i = ((i % 6) + 6) % 6;
        return game.ColourOf (GameMode.ColourAt (i));
    }
}
