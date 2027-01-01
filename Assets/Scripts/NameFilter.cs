using System.Collections.Generic;
using UnityEngine;

// Keeps the leaderboards family friendly: names on Resources/BlockedNames.txt are refused at entry.
// The score server reads the same list and applies the same rules (Web/scores/qub3d_scores.py).
public static class NameFilter
{
    static List<string> part;
    static HashSet<string> whole;

    static void Load () {
        part = new List<string> ();
        whole = new HashSet<string> ();
        var list = Resources.Load<TextAsset> ("BlockedNames");
        if (list == null) return;
        foreach (string line in list.text.Split ('\n')) {
            string[] bits = line.Trim ().Split (new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (bits.Length != 2) continue;
            if (bits [0] == "part") part.Add (bits [1].ToUpperInvariant ());
            else if (bits [0] == "whole") whole.Add (bits [1].ToUpperInvariant ());
        }
    }

    public static bool Allowed (string name) {
        if (part == null) Load ();
        string squashed = (name ?? "").ToUpperInvariant ().Replace (" ", "");
        // Digits read as letters (SH1T), and digits left out (F4CK -> FCK).
        var lookalike = new System.Text.StringBuilder ();
        var lettersOnly = new System.Text.StringBuilder ();
        foreach (char c in squashed) {
            int d = "0134578".IndexOf (c);
            lookalike.Append (d >= 0 ? "OIEASTB" [d] : c);
            if (c < '0' || c > '9') lettersOnly.Append (c);
        }
        foreach (string plain in new[] { lookalike.ToString (), lettersOnly.ToString () }) {
            if (whole.Contains (plain)) return false;
            foreach (string w in part) if (plain.Contains (w)) return false;
        }
        return true;
    }
}
