using UnityEngine;

// Top-7 score tables, one per mode, kept in PlayerPrefs.
// Arcade keeps the original keys (Highscore1..7) so existing scores carry over.
public static class Leaderboard
{
    public const int Size = 7;

    static string Key (bool practice, int rank) { return (practice ? "PracticeHighscore" : "Highscore") + rank; }

    public static int Score (bool practice, int rank) { return PlayerPrefs.GetInt (Key (practice, rank)); }
    public static string Detail (bool practice, int rank) { return PlayerPrefs.GetString (Key (practice, rank) + "Detail", ""); }

    // Inserts the score if it makes the table. Returns its rank (1 = top), or 0 if it didn't place.
    // detail: a short note shown beside it, e.g. "LV 12" or "S5 C4".
    public static int Submit (bool practice, int score, string detail) {
        if (score <= 0) return 0;
        int rank = 0;
        for (int i = 1; i <= Size; i++)
            if (score > Score (practice, i)) { rank = i; break; }
        if (rank == 0) return 0;
        for (int i = Size; i > rank; i--) {
            PlayerPrefs.SetInt (Key (practice, i), Score (practice, i - 1));
            PlayerPrefs.SetString (Key (practice, i) + "Detail", Detail (practice, i - 1));
        }
        PlayerPrefs.SetInt (Key (practice, rank), score);
        PlayerPrefs.SetString (Key (practice, rank) + "Detail", detail);
        PlayerPrefs.Save ();
        return rank;
    }
}
