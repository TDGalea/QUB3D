using UnityEngine;

// Top-10 score tables with 5-letter names, one per mode, kept in PlayerPrefs.
// (The earlier top-7 tables without names, keys Highscore1..7 / PracticeHighscore1..7, are cleared once.)
public static class Leaderboard
{
    public const int Size = 10;
    public const int NameLength = 5;

    static string Key (bool practice, int rank, string field) { return (practice ? "Practice" : "Arcade") + "Board" + rank + field; }

    public static int Score (bool practice, int rank) { return PlayerPrefs.GetInt (Key (practice, rank, "Score")); }
    public static string Name (bool practice, int rank) { return PlayerPrefs.GetString (Key (practice, rank, "Name"), ""); }
    public static string Detail (bool practice, int rank) { return PlayerPrefs.GetString (Key (practice, rank, "Detail"), ""); }

    // The rank a score would take (1 = top), or 0 if it doesn't make the table.
    public static int RankFor (bool practice, int score) {
        if (score <= 0) return 0;
        for (int i = 1; i <= Size; i++)
            if (score > Score (practice, i)) return i;
        return 0;
    }

    // Inserts the score if it makes the table and returns its rank, or 0 if it didn't place.
    // detail: a short note shown beside it, e.g. "LV 12" or "S5 C4".
    public static int Submit (bool practice, int score, string name, string detail) {
        int rank = RankFor (practice, score);
        if (rank == 0) return 0;
        for (int i = Size; i > rank; i--) {
            PlayerPrefs.SetInt (Key (practice, i, "Score"), Score (practice, i - 1));
            PlayerPrefs.SetString (Key (practice, i, "Name"), Name (practice, i - 1));
            PlayerPrefs.SetString (Key (practice, i, "Detail"), Detail (practice, i - 1));
        }
        PlayerPrefs.SetInt (Key (practice, rank, "Score"), score);
        PlayerPrefs.SetString (Key (practice, rank, "Name"), name);
        PlayerPrefs.SetString (Key (practice, rank, "Detail"), detail);
        PlayerPrefs.Save ();
        return rank;
    }

    // The name typed last time, offered as the starting point for the next entry.
    public static string LastName {
        get { return PlayerPrefs.GetString ("LastName", "AAAAA"); }
        set { PlayerPrefs.SetString ("LastName", value); }
    }

    // One-off clear: the old nameless top-7 tables, and (version 3) the entries left by testing the
    // name entry before release, so the tables start empty.
    const int BoardVersion = 3;

    public static void ClearOldTables () {
        if (PlayerPrefs.GetInt ("BoardVersion") >= BoardVersion) return;
        for (int i = 1; i <= 7; i++)
            foreach (string k in new[] { "Highscore" + i, "PracticeHighscore" + i }) {
                PlayerPrefs.DeleteKey (k);
                PlayerPrefs.DeleteKey (k + "Detail");
            }
        foreach (bool practice in new[] { false, true })
            for (int i = 1; i <= Size; i++)
                foreach (string f in new[] { "Score", "Name", "Detail" }) PlayerPrefs.DeleteKey (Key (practice, i, f));
        PlayerPrefs.DeleteKey ("LastName");
        PlayerPrefs.SetInt ("BoardVersion", BoardVersion);
        PlayerPrefs.Save ();
    }
}
