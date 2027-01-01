using System.Collections;
using UnityEngine;

// Save state: leaving a game for the menu (or the app going to the background) saves it, one save
// per mode; starting that mode again offers to continue it. Game over deletes it.
public partial class Game
{
    [System.Serializable]
    class SaveData {
        public int version = 1;
        public int speed, colours;          // practice settings the game was started with
        public int level, score;
        public int rows, cols;
        public int[] cells;
        public int[] piece;                 // the piece to put back at the top
        public int[] next;                  // the next-piece preview (empty: pick a new one)
        public int power, specials, freeze;
        public float playTime;              // (version 2 on) for the global leaderboard
        public int pieces;
    }

    public static bool ResumeRequested;     // set by the menu's "Continue previous game?"
    [HideInInspector] public int practiceSpeed, practiceColours;
    SaveData resume;

    static string SaveKey (bool practice) { return practice ? "SavePractice" : "SaveArcade"; }
    public static bool HasSave (bool practice) { return PlayerPrefs.HasKey (SaveKey (practice)); }
    public static void DeleteSave (bool practice) { PlayerPrefs.DeleteKey (SaveKey (practice)); PlayerPrefs.Save (); }

    public void SaveState () {
        if (gameOver || cell == null || cell.Count == 0) return;
        int rows = (int)mapSize.y, cols = (int)mapSize.x;
        var d = new SaveData {
            version = 2, playTime = playTime, pieces = piecesPlaced,
            speed = practiceSpeed, colours = practiceColours, level = level, score = score,
            rows = rows, cols = cols, cells = new int[rows * cols],
            power = powerSegments, specials = specialsHeld, freeze = freezeRemaining,
        };
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++) d.cells [r * cols + c] = cellData [r, c];
        if (pieceActive && pieceColours != null) {             // put the falling piece back at the top
            d.piece = (int[])pieceColours.Clone ();
            d.next = new[] { nextCellData1, nextCellData2 };
        } else {                                                // between pieces: the next one comes next
            d.piece = new[] { nextCellData1, nextCellData2 };
            d.next = new int[0];
        }
        PlayerPrefs.SetString (SaveKey (GameMode.Practice), JsonUtility.ToJson (d));
        PlayerPrefs.Save ();
    }

    void OnApplicationPause (bool paused) { if (paused) SaveState (); }

    // From Awake: picks up the save if the player chose to continue. Returns false for a fresh game.
    bool LoadResume () {
        if (!ResumeRequested) return false;
        ResumeRequested = false;
        string json = PlayerPrefs.GetString (SaveKey (GameMode.Practice), "");
        if (json == "") return false;
        var d = JsonUtility.FromJson<SaveData> (json);
        if (d == null || d.cells == null || d.rows != (int)mapSize.y || d.cols != (int)mapSize.x) return false;
        resume = d;
        if (GameMode.Practice) {
            practiceSpeed = d.speed;
            practiceColours = d.colours;
            colours = d.colours;
            fallTimeDelay = GameMode.SpeedToDelay (d.speed);
        } else {
            level = Mathf.Clamp (d.level, 1, GameMode.MaxLevel);
            colours = GameMode.LevelColours (level);
            fallTimeDelay = GameMode.LevelDelay (level);
        }
        return true;
    }

    // From Start, after the board exists: restores the board, score and power.
    void ApplyResumeBoard () {
        if (resume == null) return;
        for (int r = 0; r < resume.rows; r++)
            for (int c = 0; c < resume.cols; c++) cellData [r, c] = resume.cells [r * resume.cols + c];
        score = resume.score;
        scoreText.text = score.ToString ();
        // Saves from before version 2 didn't keep these: allow the slowest plausible pace for the score so far.
        playTime = resume.version >= 2 ? resume.playTime : score / 20f;
        piecesPlaced = resume.version >= 2 ? resume.pieces : score / 100;
        powerSegments = resume.power;
        specialsHeld = resume.specials;
        freezeRemaining = resume.freeze;
        RefreshHud ();
    }

    // Instead of the first fresh piece: settle anything left mid-clear, then bring the saved piece in.
    IEnumerator ResumePlay () {
        yield return StartCoroutine (ResolveBoard (Vector2.zero));
        StartWave (true);
    }

    // StartWave hooks: the saved piece instead of a random first one, and the saved preview.
    int[] TakeResumePiece () {
        if (resume == null || resume.piece == null || resume.piece.Length == 0) return null;
        return resume.piece;
    }

    void ApplyResumeNext () {
        if (resume == null) return;
        if (resume.next != null && resume.next.Length >= 2) {
            nextCellData1 = resume.next [0];
            nextCellData2 = resume.next [1];
            CellDataDisplayer (nextTile1, nextCellData1);
            CellDataDisplayer (nextTile2, nextCellData2);
        }
        resume = null;
    }
}
