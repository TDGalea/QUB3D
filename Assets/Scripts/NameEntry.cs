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
    Text rankText;                                  // "RANK n", or "TRY ANOTHER NAME" for a refused name
    string rankLine;
    static readonly Color RankColour = new Color (1, 1, 1, 0.7f), RefusedColour = new Color (1f, 0.55f, 0.5f);
    Action<string> done;

    public static void Show (Canvas canvas, Font font, int rank, string start, Action<string> onDone) {
        RectTransform o = UiKit.Overlay (canvas, "Name Entry", 0.6f);
        var entry = o.gameObject.AddComponent<NameEntry> ();
        entry.done = onDone;
        entry.Build (o, font, rank, start);
        KeyNav.Modal = entry;                       // the keys work the letters, not the buttons
        if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject (null);
    }

    void OnDestroy () { KeyNav.EndModal (this); }

    // Keys: left / right pick the letter, up / down change it (repeating while held), Select confirms.
    int cursor;
    int heldDir;
    float nextRepeat;
    static readonly Color CursorColour = new Color (1f, 0.92f, 0.65f);

    void Update () {
        if (Controls.Down (KeyCode.LeftArrow)) { KeyNav.Using = true; cursor = (cursor + slots.Length - 1) % slots.Length; GameAudio.Click (); }
        if (Controls.Down (KeyCode.RightArrow)) { KeyNav.Using = true; cursor = (cursor + 1) % slots.Length; GameAudio.Click (); }
        int dir = Controls.Hold (KeyCode.UpArrow) ? 1 : Controls.Hold (KeyCode.DownArrow) ? -1 : 0;
        float now = Time.unscaledTime;
        if (dir == 0) heldDir = 0;
        else if (dir != heldDir) { heldDir = dir; nextRepeat = now + 0.4f; KeyNav.Using = true; Step (cursor, dir); }
        else if (now >= nextRepeat) { nextRepeat = now + 0.12f; Step (cursor, dir); }
        if (Controls.ConfirmPressed ()) { Confirm (); return; }
        for (int i = 0; i < slots.Length; i++)
            slots [i].color = KeyNav.Using && i == cursor ? CursorColour : Color.white;
    }

    void Build (RectTransform o, Font font, int rank, string start) {
        var box = UiKit.Picture (o, "Box", UiIcons.Bar (false, UiSkin.Ink), Color.white, new Vector2 (0, 20), new Vector2 (440, 470));
        box.type = Image.Type.Sliced;
        box.raycastTarget = true;
        UiKit.Label (box.transform, "Title", "NEW HIGHSCORE", font, 34, new Vector2 (0, 185), new Vector2 (420, 50));
        rankLine = "RANK " + rank;
        rankText = UiKit.Label (box.transform, "Rank", rankLine, font, 26, new Vector2 (0, 145), new Vector2 (420, 40));
        rankText.color = RankColour;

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
        if (rankText != null) { rankText.text = rankLine; rankText.color = RankColour; }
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
        if (!NameFilter.Allowed (name)) { rankText.text = "TRY ANOTHER NAME"; rankText.color = RefusedColour; return; }
        if (name.Length == 0) name = "-----";
        Leaderboard.LastName = sb.ToString ();
        Destroy (gameObject);
        done (name);
    }
}
