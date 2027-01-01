using UnityEngine;
using UnityEngine.UI;

// The POWER blocks (one per special that can be held, four sections each) and the five special
// buttons: along the bottom of the screen in portrait; in widescreen the power bar sits in the column
// left of the board and the specials stack in the column to its right.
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
    Image[] iconGlows;            // behind each special, pulsing in its colour when the stack is high
    float reminder;               // 0..1, fades the reminder glow in and out
    float flashStart = -1f;
    int flashBlock = -1;
    static Sprite glowSprite;
    static readonly Color GlowTint = new Color (1f, 0.92f, 0.65f);   // warm white, like the original 2x2 glow

    static readonly Game.Special[] Order = { Game.Special.Rows, Game.Special.Columns, Game.Special.Colour, Game.Special.Freeze, Game.Special.Wipe };
    static readonly int[] IconColour = { 3, 2, 1, 4, 6 };   // red, green, blue, yellow, pink cube colours
    const int RedColour = 3, GreenColour = 2;
    static float Mid { get { return (Order.Length - 1) * 0.5f; } }   // the middle button's place in the row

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
        // Sizes scale with W, the screen width in portrait. Widescreen scales the canvas to 800 high,
        // and each side column is a little narrower than a portrait screen.
        float W = builtW = ScreenShape.Wide ? WideWidth : PortraitWidth (canvasRect);
        iconStep = W * 0.19f;

        float icon = W * 0.155f, step = iconStep;   // five across the narrowest portrait screen
        int fontSize = Mathf.Max (12, Mathf.RoundToInt (style.fontSize * 0.5f));

        barRow = Row ("Power Row");
        iconRow = Row ("Icon Row");

        // POWER  [||||]  [||||]  [||||]
        powerLabel = (RectTransform)MakeText ("Power Label", "POWER", style, fontSize, new Vector2 (-W * 0.36f, 0), new Vector2 (W * 0.22f, W * 0.08f), TextAnchor.MiddleCenter).transform;
        labelPortrait = powerLabel.anchoredPosition;
        labelWide = new Vector2 (0, W * 0.075f);
        int nb = Game.MaxSpecials, ns = Game.PowerSegments;
        float blockW = W * 0.19f, blockH = W * 0.04f, blockGap = W * 0.055f, secGap = W * 0.008f;
        float firstX = W * 0.1f - (nb - 1) * (blockW + blockGap) * 0.5f;
        blockShift = W * 0.1f;   // portrait: blocks sit right of the label; widescreen: centred under it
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

        // The special buttons, each with a glow behind it (made first so it draws underneath)
        buttons = new Button[Order.Length];
        icons = new Image[Order.Length];
        iconGlows = new Image[Order.Length];
        for (int i = 0; i < Order.Length; i++) {
            var g = new GameObject (Order [i] + " Reminder", typeof (RectTransform), typeof (Image));
            g.transform.SetParent (iconRow, false);
            ((RectTransform)g.transform).sizeDelta = new Vector2 (icon + W * 0.085f, icon + W * 0.085f);
            iconGlows [i] = g.GetComponent<Image> ();
            iconGlows [i].sprite = GlowSprite ();
            iconGlows [i].type = Image.Type.Sliced;
            iconGlows [i].pixelsPerUnitMultiplier = 26f / (W * 0.05f);
            iconGlows [i].raycastTarget = false;
            iconGlows [i].enabled = false;
        }
        for (int i = 0; i < Order.Length; i++) {
            var b = new GameObject (Order [i] + " Special", typeof (RectTransform), typeof (Image), typeof (Button));
            b.transform.SetParent (iconRow, false);
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2 (icon, icon);
            rt.anchoredPosition = new Vector2 ((i - Mid) * step, 0);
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
        for (int i = 0; i < icons.Length; i++) {
            bool active = (Order [i] == Game.Special.Freeze && game.freezeRemaining > 0) || (Order [i] == Game.Special.Colour && game.pickingColour);
            icons [i].color = new Color (1f, 1f, 1f, game.Affordable (Order [i]) || active ? 1f : 0.3f);
        }
        freezeText.text = game.freezeRemaining > 0 ? game.freezeRemaining.ToString () : "";
    }

    float iconStep;
    float builtW;                  // the W the rows were built for; they're scaled to the W of the moment
    const float WideWidth = 448f;
    RectTransform powerLabel;
    Vector2 labelPortrait, labelWide;
    float blockShift;
    bool blocksCentred;
    int laidOutW, laidOutH;
    bool laidOutWide;

    // Portrait: rows sit in the gap under the board, power bar a quarter of the way down, icons at
    // about 62%. Widescreen: power bar low in the left column, specials stacked in the right one.
    // Done a couple of frames in, once CameraFit has settled the camera, and again if the screen turns.
    void LateUpdate () {
        if (Screen.width != laidOutW || Screen.height != laidOutH || ScreenShape.Wide != laidOutWide) {
            laidOutW = Screen.width; laidOutH = Screen.height; laidOutWide = ScreenShape.Wide; layoutFrames = 0;
        }
        if (layoutFrames < 0) return;
        if (++layoutFrames < 3) return;
        layoutFrames = -1;
        game.LayoutSides ();
        Canvas canvas = canvasRT.GetComponent<Canvas> ();
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        bool wide = ScreenShape.Wide;
        // The rows were built for the shape the game started in; scale them for this one (a tablet
        // turned, a window resized).
        float scale = (wide ? WideWidth : PortraitWidth (canvasRT)) / builtW;
        barRow.localScale = iconRow.localScale = new Vector3 (scale, scale, 1f);
        // Widescreen: POWER above the blocks, so the row is no wider than the blocks (narrow side columns clipped it)
        powerLabel.anchoredPosition = wide ? labelWide : labelPortrait;
        if (wide != blocksCentred) {
            float dx = wide ? -blockShift : blockShift;
            foreach (var b in blocks) b.anchoredPosition += new Vector2 (dx, 0);
            blocksCentred = wide;
        }
        for (int i = 0; i < buttons.Length; i++)
            ((RectTransform)buttons [i].transform).anchoredPosition = wide ? new Vector2 (0, -(i - Mid) * iconStep * 1.15f) : new Vector2 ((i - Mid) * iconStep, 0);
        if (wide) {
            game.SideColumns (out float left, out float right);
            barRow.position = new Vector3 (left, Screen.height * 0.3f, 0);         // overlay canvas: pixels
            iconRow.position = new Vector3 (right, Screen.height * 0.47f, 0);
            hintText.transform.SetParent (iconRow, false);
            ((RectTransform)hintText.transform).anchoredPosition = new Vector2 (0, iconStep * 1.15f * (Mid + 0.9f));
        } else {
            float boardBottom = game.BoardBottomScreenY ();
            float gap = Mathf.Max (boardBottom, Screen.height * 0.12f);
            barRow.anchoredPosition = ScreenToCanvas (gap * 0.78f, uiCam);
            iconRow.anchoredPosition = ScreenToCanvas (gap * 0.40f, uiCam);
            hintText.transform.SetParent (barRow, false);
            ((RectTransform)hintText.transform).anchoredPosition = new Vector2 (0, builtW * 0.1f);
        }
    }

    // Portrait sizes go with the screen's width, but no more than a portrait screen's: a desktop window
    // that's portrait only because it's too narrow for widescreen would otherwise get giant buttons.
    public const float PortraitMaxAspect = 0.75f;
    static float PortraitWidth (RectTransform canvas) {
        return Mathf.Min (canvas.rect.width, canvas.rect.height * PortraitMaxAspect);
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
        // Stack in the top rows: usable specials glow their colour in a slow pulse, as a reminder.
        bool remind = game.StackHigh && game.CanUseSpecial;
        reminder = Mathf.MoveTowards (reminder, remind ? 1f : 0f, Time.unscaledDeltaTime * 2f);
        float wave = 0.5f + 0.5f * Mathf.Sin (Time.unscaledTime * 3f);
        for (int i = 0; i < iconGlows.Length; i++) {
            float a = game.Affordable (Order [i]) ? reminder * (0.15f + 0.3f * wave) : 0f;
            iconGlows [i].enabled = a > 0.01f;
            if (!iconGlows [i].enabled) continue;
            Color c = game.ColourOf (IconColour [i]); c.a = a;
            iconGlows [i].color = c;
            ((RectTransform)iconGlows [i].transform).anchoredPosition = ((RectTransform)buttons [i].transform).anchoredPosition;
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
    // Drawn with the shared UiIcons art (rounded box, bright outline, dark fill) in the cube colour.

    Sprite IconSprite (Game.Special s, Color colour) {
        System.Func<Vector2, Color> glyphColour = null;
        if (s == Game.Special.Colour) glyphColour = PaletteAt;
        else if (s == Game.Special.Wipe) glyphColour = CrossColour;
        return UiIcons.Draw (p => Glyph (s, p), colour, glyphColour, true);
    }

    static float Box (Vector2 p, float x0, float y0, float x1, float y1) { return UiIcons.Box (p, x0, y0, x1, y1); }
    static float RoundedBox (Vector2 p, Vector2 centre, Vector2 half, float r) { return UiIcons.RoundedBox (p, centre, half, r); }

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
        case Game.Special.Wipe:      // red's three rows across green's three columns
            return Mathf.Max (WipeRows (p), WipeColumns (p));
        }
        return 0;
    }

    static readonly float[] WipeBars = { 36f, 64f, 92f };   // bar centres; thinner than red's and green's, so the crossings read
    const float WipeHalf = 5f;
    static float WipeRows (Vector2 p) {
        float a = 0;
        foreach (float c in WipeBars) a = Mathf.Max (a, Box (p, 26, c - WipeHalf, 102, c + WipeHalf));
        return a;
    }
    static float WipeColumns (Vector2 p) {
        float a = 0;
        foreach (float c in WipeBars) a = Mathf.Max (a, Box (p, c - WipeHalf, 26, c + WipeHalf, 102));
        return a;
    }

    // Rows in the red special's red, columns in the green's green, and where they cross, the two
    // added together as light: yellow.
    Color CrossColour (Vector2 p) {
        Color red = game.ColourOf (RedColour), green = game.ColourOf (GreenColour);
        float r = WipeRows (p), c = WipeColumns (p);
        if (r > 0.5f && c > 0.5f)
            return new Color (Mathf.Min (1f, red.r + green.r), Mathf.Min (1f, red.g + green.g), Mathf.Min (1f, red.b + green.b), 1f);
        return c >= r ? green : red;
    }

    Color PaletteAt (Vector2 p) {
        float a = Mathf.Atan2 (p.y - 64, p.x - 64) - Mathf.PI / 2f;
        int i = Mathf.RoundToInt (a / (Mathf.PI / 3f));
        i = ((i % 6) + 6) % 6;
        return game.ColourOf (GameMode.ColourAt (i));
    }
}
