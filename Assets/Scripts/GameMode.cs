using UnityEngine;

// Which mode is being played, and the rules that depend on it.
//
// Arcade: starts slow with 3 colours; the level rises with score, speeding up and adding colours.
// Practice: the player picks a fixed speed (1-8) and colour count (3-7); separate leaderboard.
public static class GameMode
{
    public static bool Practice;

    // ---------------------------------------------------------------- colours
    // Cube colour indices (tile prefab children): 1 blue, 2 green, 3 red, 4 yellow, 5 orange, 6 pink, 7 grey.
    // Order they're introduced in: blue, green, red, then yellow, pink, orange (as in the original), then grey.
    static readonly int[] ColourOrder = { 1, 2, 3, 4, 6, 5, 7 };
    public const int MinColours = 3, MaxColours = 7;

    public static int ColourAt (int i) { return ColourOrder [Mathf.Clamp (i, 0, ColourOrder.Length - 1)]; }

    // Arcade colour schedule: yellow at level 5, pink at 10, orange at 15.
    public static int LevelColours (int level) {
        if (level >= 15) return 6;
        if (level >= 10) return 5;
        if (level >= 5) return 4;
        return 3;
    }

    // ---------------------------------------------------------------- speed
    // "Speed" 1..8 is the menu scale: seconds per step = (9 - speed) / 10, so 1 = 0.8s and 8 = 0.1s.
    public const int MinSpeed = 1, MaxSpeed = 8;
    public const int FastestLevel = 20;          // arcade reaches speed 8 here and stays there

    public static float SpeedToDelay (int speed) { return (9 - Mathf.Clamp (speed, MinSpeed, MaxSpeed)) / 10f; }

    public static float LevelDelay (int level) {
        float slow = SpeedToDelay (MinSpeed), fast = SpeedToDelay (MaxSpeed);
        float t = Mathf.Clamp01 ((level - 1) / (float)(FastestLevel - 1));
        return Mathf.Lerp (slow, fast, t);
    }

    // ---------------------------------------------------------------- levels
    // Points needed to go from level k to k+1: 50k + 135 (185, 235, 285, ...). Fitted to the original's
    // level changes (level 17 at ~8,960, 18 at ~9,945, 19 at ~10,980).
    public static int LevelGap (int level) { return 50 * level + 135; }

    public static int LevelStartScore (int level) {
        int s = 0;
        for (int k = 1; k < level; k++) s += LevelGap (k);
        return s;
    }

    public static int LevelForScore (int score) {
        int level = 1;
        while (score >= LevelStartScore (level + 1)) level++;
        return level;
    }

    // ---------------------------------------------------------------- scoring
    public const int ClearBase = 150;       // 4-cube clear
    public const int ClearPerExtra = 50;    // each cube beyond 4
    public const int LostCube = 25;         // top cube knocked off a standing piece

    // chainStep: 1 for the first clear after a landing, 2 for the clear that follows from it, ...
    public static int ClearScore (int cubes, int chainStep) {
        return (ClearBase + ClearPerExtra * Mathf.Max (0, cubes - 4)) * Mathf.Max (1, chainStep);
    }

    // ---------------------------------------------------------------- practice settings (saved)
    public static int PracticeSpeed {
        get {
            if (!PlayerPrefs.HasKey ("PracticeSpeed"))      // carry over the old menu speed setting
                PlayerPrefs.SetInt ("PracticeSpeed", Mathf.Clamp (Mathf.RoundToInt (9 - PlayerPrefs.GetFloat ("FallTimeDelay", 0.4f) * 10), MinSpeed, MaxSpeed));
            return Mathf.Clamp (PlayerPrefs.GetInt ("PracticeSpeed"), MinSpeed, MaxSpeed);
        }
        set { PlayerPrefs.SetInt ("PracticeSpeed", Mathf.Clamp (value, MinSpeed, MaxSpeed)); }
    }

    public static int PracticeColours {
        get { return Mathf.Clamp (PlayerPrefs.GetInt ("Colors", 4), MinColours, MaxColours); }
        set { PlayerPrefs.SetInt ("Colors", Mathf.Clamp (value, MinColours, MaxColours)); }
    }
}
