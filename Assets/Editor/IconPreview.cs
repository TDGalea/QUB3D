// Dev helper: renders every UiIcons button and header glyph into one PNG for checking.
// Usage: unity run . -- -executeMethod IconPreview.Render -previewOut <file.png>
using System;
using System.IO;
using UnityEngine;

public static class IconPreview {
    static readonly string[] Names = { "play", "pause", "leaderboard", "settings", "exit", "back", "up", "down",
        "menu", "restart", "music", "music-off", "sound", "sound-off", "vibrate", "vibrate-off", "" };

    public static void Render () {
        var args = Environment.GetCommandLineArgs ();
        int ai = Array.IndexOf (args, "-previewOut");
        string outPath = ai >= 0 ? args [ai + 1] : "Logs/icons.png";
        int cell = 192, cols = Names.Length;
        var sheet = new Texture2D (cell * cols, cell * 2, TextureFormat.RGBA32, false);
        var bg = new Color[sheet.width * sheet.height];
        for (int i = 0; i < bg.Length; i++) bg [i] = new Color (0.1f, 0.1f, 0.1f, 1f);
        sheet.SetPixels (bg);
        for (int i = 0; i < cols; i++) {
            Blit (sheet, UiIcons.Button (Names [i], Color.white).texture, i * cell, cell);
            if (Names [i] != "") Blit (sheet, UiIcons.Glyph (Names [i], Color.white).texture, i * cell, 0);
        }
        sheet.Apply ();
        File.WriteAllBytes (outPath, sheet.EncodeToPNG ());
        Debug.Log ("[IconPreview] wrote " + outPath);
    }

    static void Blit (Texture2D dst, Texture2D src, int ox, int oy) {
        for (int y = 0; y < src.height; y++)
            for (int x = 0; x < src.width; x++) {
                Color s = src.GetPixel (x, y), d = dst.GetPixel (ox + x, oy + y);
                dst.SetPixel (ox + x, oy + y, Color.Lerp (d, new Color (s.r, s.g, s.b, 1), s.a));
            }
    }
}
