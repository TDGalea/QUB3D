// Draws the app icon (an isometric cube in the in-game cube style: bright outlined faces with a
// see-through fill) in the cubes' own colours, saves it under Assets/Textures/App Icon/ and sets it
// as the app icon: legacy, round and adaptive (separate background and foreground layers).
// Usage: unity run . -- -executeMethod AppIconBuilder.Build
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AppIconBuilder {
    const string Dir = "Assets/Textures/App Icon";
    const int N = 1024;
    static readonly Color BgTop = new Color (0.105f, 0.105f, 0.115f), BgBottom = new Color (0.035f, 0.035f, 0.04f);

    public static void Build () {
        Color green = CubeColour (2), red = CubeColour (3), yellow = CubeColour (4);
        Directory.CreateDirectory (Dir);

        // Legacy / default: rounded square background with the cube filling most of it.
        Save ("icon.png", Render (green, red, yellow, 360f, Background.RoundedSquare));
        Save ("icon_round.png", Render (green, red, yellow, 340f, Background.Circle));
        // Adaptive: the launcher masks a 108-unit layer down to its central 66-72 units.
        Save ("adaptive_background.png", Render (green, red, yellow, 0f, Background.Full));
        Save ("adaptive_foreground.png", Render (green, red, yellow, 255f, Background.None));
        AssetDatabase.Refresh ();

        Texture2D icon = Load ("icon.png"), round = Load ("icon_round.png");
        Texture2D bg = Load ("adaptive_background.png"), fg = Load ("adaptive_foreground.png");
        PlayerSettings.SetIcons (NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        Set (AndroidPlatformIconKind.Legacy, icon);
        Set (AndroidPlatformIconKind.Round, round);
        var adaptive = PlayerSettings.GetPlatformIcons (NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
        foreach (PlatformIcon pi in adaptive) pi.SetTextures (bg, fg);
        PlayerSettings.SetPlatformIcons (NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
        AssetDatabase.SaveAssets ();
        Debug.Log ("[AppIconBuilder] icons written and assigned");
    }

    static void Set (PlatformIconKind kind, Texture2D tex) {
        var icons = PlayerSettings.GetPlatformIcons (NamedBuildTarget.Android, kind);
        foreach (PlatformIcon pi in icons) pi.SetTexture (tex);
        PlayerSettings.SetPlatformIcons (NamedBuildTarget.Android, kind, icons);
    }

    // The bright edge colour of a cube colour index, from the game's tile prefab (as Game.CubeColour).
    static Color CubeColour (int data) {
        EditorSceneManager.OpenScene ("Assets/Scenes/Game_Scene.unity", OpenSceneMode.Single);
        Game game = Object.FindFirstObjectByType<Game> ();
        Transform cube = game.tile.GetChild (data - 1);
        Transform cover = cube.Find ("Cover");
        Renderer r = (cover != null ? cover : cube).GetComponentInChildren<Renderer> (true);
        return r.sharedMaterial.color;
    }

    enum Background { None, Full, RoundedSquare, Circle }

    // s = cube "radius" (centre to a corner of the hexagon outline), 0 = no cube.
    static Texture2D Render (Color top, Color left, Color right, float s, Background bgKind) {
        var tex = new Texture2D (N, N, TextureFormat.RGBA32, false);
        var px = new Color[N * N];
        Vector2 c = new Vector2 (N / 2f, N / 2f - s * 0.02f);
        float h = s * Mathf.Cos (Mathf.PI / 6f);
        Vector2 T = c + new Vector2 (0, s), B = c + new Vector2 (0, -s);
        Vector2 UL = c + new Vector2 (-h, s / 2), UR = c + new Vector2 (h, s / 2);
        Vector2 LL = c + new Vector2 (-h, -s / 2), LR = c + new Vector2 (h, -s / 2);
        Vector2[][] faces = { new[] { c, UR, T, UL }, new[] { c, UL, LL, B }, new[] { c, B, LR, UR } };
        Color[] colours = { top, left, right };
        float gap = s * 0.035f, line = s * 0.085f, radius = s * 0.07f;

        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++) {
                Vector2 p = new Vector2 (x + 0.5f, y + 0.5f);
                Color col = Color.clear;
                float bgCover = 0f;
                switch (bgKind) {
                case Background.Full: bgCover = 1f; break;
                case Background.RoundedSquare: bgCover = Mathf.Clamp01 (0.5f - RoundedBox (p, new Vector2 (N / 2f, N / 2f), N * 0.46f, N * 0.2f)); break;
                case Background.Circle: bgCover = Mathf.Clamp01 (0.5f - (Vector2.Distance (p, new Vector2 (N / 2f, N / 2f)) - N * 0.46f)); break;
                }
                if (bgCover > 0) {
                    col = Color.Lerp (BgBottom, BgTop, (float)y / N);
                    float dither = (Hash (x, y) - 0.5f) * 1.5f / 255f;            // breaks up gradient banding
                    col = new Color (col.r + dither, col.g + dither, col.b + dither, bgCover);
                }
                if (s > 0)
                    for (int f = 0; f < 3; f++) {
                        float d = RoundedPolyDistance (p, faces [f], gap, radius);   // <0 inside the face
                        if (d > 1f) continue;
                        float outer = Mathf.Clamp01 (0.5f - d);
                        float inner = Mathf.Clamp01 (0.5f - (d + line));
                        Color fill = colours [f]; fill.a = 0.32f;                // see-through, like the cubes in game
                        col = Over (col, fill, inner);
                        col = Over (col, colours [f], outer - inner);
                    }
                px [y * N + x] = col;
            }
        tex.SetPixels (px);
        tex.Apply ();
        return tex;
    }

    // Signed distance to a convex polygon shrunk by `inset`, with its corners rounded by `r`.
    static float RoundedPolyDistance (Vector2 p, Vector2[] v, float inset, float r) {
        Vector2 centroid = Vector2.zero;
        foreach (Vector2 q in v) centroid += q;
        centroid /= v.Length;
        int n = v.Length;
        var lines = new (Vector2 n, float d)[n];                      // edges moved inward by inset + r
        for (int i = 0; i < n; i++) {
            Vector2 a = v [i], b = v [(i + 1) % n];
            Vector2 nrm = new Vector2 (b.y - a.y, a.x - b.x).normalized;
            if (Vector2.Dot (centroid - a, nrm) > 0) nrm = -nrm;          // outward
            lines [i] = (nrm, Vector2.Dot (a, nrm) - (inset + r));
        }
        var w = new Vector2[n];                                        // corners of the shrunk polygon
        for (int i = 0; i < n; i++) w [i] = Intersect (lines [(i + n - 1) % n], lines [i]);
        float inside = float.MinValue;
        for (int i = 0; i < n; i++) inside = Mathf.Max (inside, Vector2.Dot (p, lines [i].n) - lines [i].d);
        float dist;
        if (inside <= 0) dist = inside;
        else {
            dist = float.MaxValue;
            for (int i = 0; i < n; i++) dist = Mathf.Min (dist, SegmentDistance (p, w [i], w [(i + 1) % n]));
        }
        return dist - r;
    }

    static Vector2 Intersect ((Vector2 n, float d) l1, (Vector2 n, float d) l2) {
        float det = l1.n.x * l2.n.y - l1.n.y * l2.n.x;
        return new Vector2 ((l1.d * l2.n.y - l2.d * l1.n.y) / det, (l1.n.x * l2.d - l2.n.x * l1.d) / det);
    }

    static float SegmentDistance (Vector2 p, Vector2 a, Vector2 b) {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01 (Vector2.Dot (p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance (p, a + ab * t);
    }

    static float RoundedBox (Vector2 p, Vector2 centre, float half, float r) {
        Vector2 q = new Vector2 (Mathf.Abs (p.x - centre.x), Mathf.Abs (p.y - centre.y)) - new Vector2 (half - r, half - r);
        return new Vector2 (Mathf.Max (q.x, 0), Mathf.Max (q.y, 0)).magnitude + Mathf.Min (Mathf.Max (q.x, q.y), 0) - r;
    }

    static Color Over (Color under, Color top, float a) {
        a = Mathf.Clamp01 (a) * top.a;
        float outA = a + under.a * (1 - a);
        if (outA <= 0) return Color.clear;
        Color c = (top * a + under * under.a * (1 - a)) / outA;
        c.a = outA;
        return c;
    }

    static float Hash (int x, int y) {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
    }

    static void Save (string name, Texture2D tex) { File.WriteAllBytes (Path.Combine (Dir, name), tex.EncodeToPNG ()); }
    static Texture2D Load (string name) { return AssetDatabase.LoadAssetAtPath<Texture2D> (Dir + "/" + name); }
}
