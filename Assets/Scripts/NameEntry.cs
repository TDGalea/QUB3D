using System;
using UnityEngine;
using UnityEngine.UI;

// Arcade-style name entry for a new leaderboard place: five letters, each stepped with its own
// up / down arrows, then OK. Starts from the name typed last time.
public class NameEntry : MonoBehaviour
{
    const string Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";   // a space shows as an empty slot (underlined)

    int[] letters;
    Text[] slots;
    Action<string> done;

    public static void Show (Canvas canvas, Font font, int rank, string start, Action<string> onDone) {
        RectTransform o = UiKit.Overlay (canvas, "Name Entry", 0.6f);
        var entry = o.gameObject.AddComponent<NameEntry> ();
        entry.done = onDone;
        entry.Build (o, font, rank, start);
    }

    void Build (RectTransform o, Font font, int rank, string start) {
        var box = UiKit.Picture (o, "Box", UiIcons.Bar (false, UiSkin.Ink), Color.white, new Vector2 (0, 20), new Vector2 (440, 470));
        box.type = Image.Type.Sliced;
        box.raycastTarget = true;
        UiKit.Label (box.transform, "Title", "NEW HIGHSCORE", font, 34, new Vector2 (0, 185), new Vector2 (420, 50));
        UiKit.Label (box.transform, "Rank", "RANK " + rank, font, 26, new Vector2 (0, 145), new Vector2 (420, 40)).color = new Color (1, 1, 1, 0.7f);

        int n = Leaderboard.NameLength;
        letters = new int[n];
        slots = new Text[n];
        start = (start ?? "").ToUpperInvariant ().PadRight (n).Substring (0, n);
        const float step = 78f;
        for (int i = 0; i < n; i++) {
            int idx = Chars.IndexOf (start [i]);
            letters [i] = idx < 0 ? 0 : idx;
            float x = (i - (n - 1) / 2f) * step;
            int col = i;
            UiKit.Button (box.transform, "Up " + i, "up", new Vector2 (x, 75), 66, () => Step (col, 1));
            slots [i] = UiKit.Label (box.transform, "Letter " + i, "", font, 54, new Vector2 (x, 4), new Vector2 (step, 70));
            UiKit.Picture (box.transform, "Underline " + i, UiIcons.Bar (true, UiSkin.Ink), new Color (1, 1, 1, 0.6f), new Vector2 (x, -28), new Vector2 (52, 6)).type = Image.Type.Sliced;
            UiKit.Button (box.transform, "Down " + i, "down", new Vector2 (x, -75), 66, () => Step (col, -1));
        }
        UiKit.Button (box.transform, "OK", "", new Vector2 (0, -170), 100, Confirm, "OK", font, 30);
        Refresh ();
    }

    void Step (int i, int dir) {
        GameAudio.Click ();
        letters [i] = (letters [i] + dir + Chars.Length) % Chars.Length;
        Refresh ();
    }

    void Refresh () {
        for (int i = 0; i < slots.Length; i++) {
            char c = Chars [letters [i]];
            slots [i].text = c.ToString ();
        }
    }

    void Confirm () {
        GameAudio.Click ();
        var sb = new System.Text.StringBuilder ();
        foreach (int l in letters) sb.Append (Chars [l]);
        string name = sb.ToString ().Trim ();
        if (name.Length == 0) name = "-----";
        Leaderboard.LastName = sb.ToString ();
        Destroy (gameObject);
        done (name);
    }
}
