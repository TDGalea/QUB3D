using System;
using System.Collections.Generic;
using UnityEngine;

// Procedural icon art shared by every button: a rounded square in the cube style (bright outline,
// dark fill) with a simple glyph on top, or the glyph on its own for panel headers.
// Glyphs are drawn in a 128 x 128 space (y up) and sampled at the texture's real size.
public static class UiIcons
{
    const int Size = 192;
    const float Unit = 128f / Size;          // texture pixel -> glyph space

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite> ();

    // A button: box + glyph (glyph null or "" = empty box, for buttons that carry their own text).
    public static Sprite Button (string glyph, Color colour) {
        return Cached ("B:" + glyph + ":" + colour, () => Draw (GlyphFn (glyph), colour, null, true));
    }

    // A glyph with no box, for panel headers.
    public static Sprite Glyph (string glyph, Color colour) {
        return Cached ("G:" + glyph + ":" + colour, () => Draw (GlyphFn (glyph), colour, null, false));
    }

    static Sprite Cached (string key, Func<Sprite> make) {
        Sprite s;
        if (!cache.TryGetValue (key, out s) || s == null) cache [key] = s = make ();
        return s;
    }

    // glyph: coverage 0..1 at a point; glyphColour: optional per-point colour (e.g. a palette ring).
    public static Sprite Draw (Func<Vector2, float> glyph, Color colour, Func<Vector2, Color> glyphColour, bool box) {
        var tex = new Texture2D (Size, Size, TextureFormat.RGBA32, false);
        var px = new Color[Size * Size];
        Color fill = new Color (colour.r * 0.22f, colour.g * 0.22f, colour.b * 0.22f, 0.92f);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) {
                Vector2 p = new Vector2 ((x + 0.5f) * Unit, (y + 0.5f) * Unit);
                Color c = Color.clear;
                if (box) {
                    float d = RoundedBox (p, new Vector2 (64, 64), new Vector2 (60, 60), 20) / Unit;   // in texture pixels
                    if (d < 0) c = fill;
                    c = Over (c, colour, Mathf.Clamp01 (1f - Mathf.Abs (d + 6f) / 6.5f));            // outline
                }
                float g = glyph != null ? glyph (p) : 0f;
                if (g > 0) c = Over (c, glyphColour != null ? glyphColour (p) : colour, g);
                px [y * Size + x] = c;
            }
        tex.SetPixels (px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply ();
        return Sprite.Create (tex, new Rect (0, 0, Size, Size), new Vector2 (0.5f, 0.5f), 100f);
    }

    // A horizontal bar for sliders, 9-sliced so it stretches: outlined dark track (filled = false)
    // or a solid bar (filled = true).
    public static Sprite Bar (bool filled, Color colour) {
        return Cached ("BAR:" + filled + ":" + colour, () => {
            const int w = 96, h = 48;
            var tex = new Texture2D (w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            Color fill = new Color (colour.r * 0.22f, colour.g * 0.22f, colour.b * 0.22f, 0.92f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) {
                    float d = RoundedBox (new Vector2 (x + 0.5f, y + 0.5f), new Vector2 (w / 2f, h / 2f), new Vector2 (w / 2f - 2, h / 2f - 2), 14);
                    Color c = Color.clear;
                    if (filled) c = Over (c, colour, Mathf.Clamp01 (0.5f - d));
                    else {
                        if (d < 0) c = fill;
                        c = Over (c, colour, Mathf.Clamp01 (1f - Mathf.Abs (d + 3f) / 3.5f));
                    }
                    px [y * w + x] = c;
                }
            tex.SetPixels (px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply ();
            return Sprite.Create (tex, new Rect (0, 0, w, h), new Vector2 (0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4 (20, 20, 20, 20));
        });
    }

    // ---------------------------------------------------------------- glyphs

    static Func<Vector2, float> GlyphFn (string name) {
        switch (name) {
        case "play":        return p => Poly (p, new Vector2 (48, 34), new Vector2 (96, 64), new Vector2 (48, 94));
        case "back":        return p => Poly (p, new Vector2 (80, 34), new Vector2 (80, 94), new Vector2 (32, 64));
        case "up":          return p => Poly (p, new Vector2 (34, 46), new Vector2 (94, 46), new Vector2 (64, 92));
        case "down":        return p => Poly (p, new Vector2 (34, 82), new Vector2 (64, 36), new Vector2 (94, 82));
        case "pause":       return p => Mathf.Max (Box (p, 40, 34, 56, 94), Box (p, 72, 34, 88, 94));
        case "exit":        return p => Mathf.Max (Line (p, 40, 40, 88, 88, 7), Line (p, 40, 88, 88, 40, 7));
        case "menu":        return Menu;
        case "leaderboard": return p => Mathf.Max (Box (p, 52, 32, 76, 88), Mathf.Max (Box (p, 26, 32, 48, 70), Box (p, 80, 32, 102, 58)));
        case "settings":    return Gear;
        case "controls":    return Keyboard;
        case "restart":     return Restart;
        case "music":       return Music;
        case "music-off":   return Off (Music);
        case "sound":       return Sound;
        case "sound-off":   return Off (p => Speaker (p));
        case "vibrate":     return Vibrate;
        case "vibrate-off": return Off (Vibrate);
        default:            return null;
        }
    }

    static float Menu (Vector2 p) {
        float g = 0;
        foreach (float y in new[] { 42f, 64f, 86f })
            g = Mathf.Max (g, Mathf.Max (Circle (p, 36, y, 6), Box (p, 50, y - 5, 94, y + 5)));
        return g;
    }

    static float Gear (Vector2 p) {
        Vector2 d = p - new Vector2 (64, 64);
        float r = d.magnitude;
        float a = Mathf.Atan2 (d.y, d.x) / (2f * Mathf.PI) * 8f;           // 8 teeth
        float t = Mathf.Abs (a - Mathf.Round (a));                          // 0 at a tooth's centre, 0.5 between
        float toothEdge = Mathf.Clamp01 ((0.2f - t) * r * 0.785f + 0.5f);   // ~arc-length antialiasing
        float outer = Mathf.Lerp (31f, 40f, toothEdge);
        return Mathf.Min (Mathf.Clamp01 (outer - r + 0.5f), Mathf.Clamp01 (r - 13f + 0.5f));
    }

    static float Restart (Vector2 p) {
        Vector2 d = p - new Vector2 (64, 62);
        float ang = Mathf.Atan2 (d.y, d.x) * Mathf.Rad2Deg;                  // -180..180, 0 = right
        bool gap = ang > 20f && ang < 75f;                                   // opening at the top right
        float ring = gap ? 0f : Mathf.Clamp01 (5f - Mathf.Abs (d.magnitude - 27f) + 0.5f);
        // arrowhead at the ring's end (angle 20 degrees), pointing round the circle (anticlockwise)
        float head = Poly (p, new Vector2 (79, 66), new Vector2 (105, 66), new Vector2 (92, 84));
        return Mathf.Max (ring, head);
    }

    static float Music (Vector2 p) {
        float heads = Mathf.Max (Ellipse (p, 42, 38, 12, 9), Ellipse (p, 82, 46, 12, 9));
        float stems = Mathf.Max (Box (p, 49, 38, 56, 88), Box (p, 89, 46, 96, 96));
        float beam = Poly (p, new Vector2 (49, 80), new Vector2 (96, 88), new Vector2 (96, 100), new Vector2 (49, 92));
        return Mathf.Max (heads, Mathf.Max (stems, beam));
    }

    static float Speaker (Vector2 p) {
        return Mathf.Max (Box (p, 28, 50, 44, 78), Poly (p, new Vector2 (44, 50), new Vector2 (66, 32), new Vector2 (66, 96), new Vector2 (44, 78)));
    }

    static float Sound (Vector2 p) {
        Vector2 d = p - new Vector2 (66, 64);
        bool inArc = Mathf.Abs (Mathf.Atan2 (d.y, d.x)) < 0.8f;
        float waves = 0;
        if (inArc)
            foreach (float r in new[] { 16f, 30f })
                waves = Mathf.Max (waves, Mathf.Clamp01 (3.5f - Mathf.Abs (d.magnitude - r) + 0.5f));
        return Mathf.Max (Speaker (p), waves);
    }

    static float Vibrate (Vector2 p) {
        float outer = RoundedBox (p, new Vector2 (64, 64), new Vector2 (17, 30), 6);
        float phone = Mathf.Clamp01 (0.5f - outer) * Mathf.Clamp01 (outer + 6f + 0.5f);     // 6-unit outline
        float buzz = Mathf.Max (Mathf.Max (Box (p, 34, 48, 39, 80), Box (p, 89, 48, 94, 80)),
                                Mathf.Max (Box (p, 24, 56, 28, 72), Box (p, 100, 56, 104, 72)));
        return Mathf.Max (Mathf.Max (phone, buzz), Box (p, 60, 40, 68, 44));
    }

    // The same glyph with a diagonal slash through it (with a clear gap either side).
    static Func<Vector2, float> Off (Func<Vector2, float> g) {
        return p => {
            float cut = Line (p, 30, 98, 98, 30, 12);
            float slash = Line (p, 30, 98, 98, 30, 5);
            return Mathf.Max (g (p) * (1f - cut), slash);
        };
    }

    // ---------------------------------------------------------------- shape helpers (128 space)

    // A small keyboard: frame, two rows of keys and a space bar.
    static float Keyboard (Vector2 p) {
        float v = Mathf.Max (Mathf.Max (Box (p, 20, 86, 108, 93), Box (p, 20, 35, 108, 42)),
                             Mathf.Max (Box (p, 20, 35, 27, 93), Box (p, 101, 35, 108, 93)));
        for (int i = 0; i < 5; i++) {
            float x = 33 + i * 13;
            v = Mathf.Max (v, Mathf.Max (Box (p, x, 70, x + 8, 78), Box (p, x, 58, x + 8, 66)));
        }
        return Mathf.Max (v, Box (p, 44, 47, 84, 53));
    }

    public static float RoundedBox (Vector2 p, Vector2 centre, Vector2 half, float r) {
        Vector2 q = new Vector2 (Mathf.Abs (p.x - centre.x), Mathf.Abs (p.y - centre.y)) - half + new Vector2 (r, r);
        return new Vector2 (Mathf.Max (q.x, 0), Mathf.Max (q.y, 0)).magnitude + Mathf.Min (Mathf.Max (q.x, q.y), 0) - r;
    }

    public static Color Over (Color under, Color top, float a) {
        a = Mathf.Clamp01 (a) * top.a;
        Color c = Color.Lerp (under, top, a);
        c.a = Mathf.Max (under.a, a);
        return c;
    }

    public static float Box (Vector2 p, float x0, float y0, float x1, float y1) {
        float d = Mathf.Max (Mathf.Max (x0 - p.x, p.x - x1), Mathf.Max (y0 - p.y, p.y - y1));
        return Mathf.Clamp01 (0.5f - d / Unit * 0.5f);
    }

    public static float Circle (Vector2 p, float cx, float cy, float r) {
        return Mathf.Clamp01 (0.5f - (Vector2.Distance (p, new Vector2 (cx, cy)) - r) / Unit * 0.5f);
    }

    static float Ellipse (Vector2 p, float cx, float cy, float rx, float ry) {
        Vector2 q = new Vector2 ((p.x - cx) / rx, (p.y - cy) / ry);
        float d = (q.magnitude - 1f) * Mathf.Min (rx, ry);
        return Mathf.Clamp01 (0.5f - d / Unit * 0.5f);
    }

    // A thick line segment with round ends; w = half thickness.
    static float Line (Vector2 p, float x0, float y0, float x1, float y1, float w) {
        Vector2 a = new Vector2 (x0, y0), b = new Vector2 (x1, y1);
        Vector2 ab = b - a;
        float t = Mathf.Clamp01 (Vector2.Dot (p - a, ab) / ab.sqrMagnitude);
        float d = Vector2.Distance (p, a + ab * t) - w;
        return Mathf.Clamp01 (0.5f - d / Unit * 0.5f);
    }

    // Convex polygon (either winding).
    static float Poly (Vector2 p, params Vector2[] v) {
        float sign = 0;
        for (int i = 0; i < v.Length; i++) {
            Vector2 a = v [i], b = v [(i + 1) % v.Length];
            sign += (b.x - a.x) * (b.y + a.y);
        }
        float s = sign > 0 ? 1f : -1f;                                      // clockwise vs anticlockwise
        float d = float.MinValue;
        for (int i = 0; i < v.Length; i++) {
            Vector2 a = v [i], b = v [(i + 1) % v.Length];
            Vector2 n = new Vector2 (b.y - a.y, a.x - b.x).normalized * -s;  // outward normal
            d = Mathf.Max (d, Vector2.Dot (p - a, n));
        }
        return Mathf.Clamp01 (0.5f - d / Unit * 0.5f);
    }
}
