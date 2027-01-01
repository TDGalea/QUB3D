using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// Power bar and specials.
//
// POWER is three blocks of four sections, one block per special that can be held. Each 2x2 square
// cleared fills one section; a full block is a held special (it glows) until spent. With all three
// full, further 2x2s add nothing. Any held special can be spent on any of the first four abilities:
//   Red    - clear the bottom 3 rows
//   Green  - clear the middle columns
//   Blue   - tap a cube to remove every cube of that colour
//   Yellow - stop automatic dropping for the current piece and the next 3
// and all three together on the fifth:
//   Pink   - clear the whole board (the falling piece stays)
// Cubes removed by a special score nothing, but anything that clears after the stack settles scores as usual.
public partial class Game
{
    public enum Special { Rows, Columns, Colour, Freeze, Wipe }

    public const int PowerSegments = 4, MaxSpecials = 3;
    public const int RowsCleared = 3;                    // red
    public const int ColumnsCleared = 3;                 // green: the middle 3 of 7 (the original's 6-wide board used 2)
    public const int FreezePieces = 4;                   // yellow: current piece + 3 more

    [HideInInspector] public int powerSegments = 0;      // 0..3: sections filled in the block after the full ones
    [HideInInspector] public int specialsHeld = 0;       // 0..MaxSpecials
    [HideInInspector] public int freezeRemaining = 0;    // pieces left with automatic drop stopped
    [HideInInspector] public bool pickingColour = false; // blue special waiting for a tap

    bool specialRunning = false;
    SpecialsHud hud;

    // ---------------------------------------------------------------- power

    void AddPower (int squares) {
        for (int i = 0; i < squares; i++) {
            if (specialsHeld >= MaxSpecials) { powerSegments = 0; break; }   // all blocks full: nothing more to earn
            powerSegments++;
            if (powerSegments >= PowerSegments) {
                powerSegments = 0;
                specialsHeld++;
                GameAudio.GainPowerup ();
                if (hud != null) hud.Flash (specialsHeld - 1);
            }
        }
        RefreshHud ();
    }

    void RefreshHud () { if (hud != null) hud.Refresh (); }

    // The stack has reached the top three rows: the HUD pulses the usable specials as a reminder.
    public const int DangerRows = 3;
    public bool StackHigh {
        get {
            for (int r = Mathf.Max (0, (int)mapSize.y - DangerRows); r < (int)mapSize.y; r++)
                for (int c = 0; c < (int)mapSize.x; c++) if (cellData [r, c] != 0) return true;
            return false;
        }
    }

    public Color ColourOf (int data) { return CubeColour (data); }

    // Screen-space y of the board's lowest visible edge (front edge of the bottom row).
    public float BoardBottomScreenY () {
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera> ();
        if (cam == null) return Screen.height * 0.25f;
        float lowest = float.MaxValue;
        for (int c = 0; c < (int)mapSize.x; c += Mathf.Max (1, (int)mapSize.x - 1)) {
            Vector3 p = TilePosition (0, c) + new Vector3 (0, 0, -0.5f);
            lowest = Mathf.Min (lowest, cam.WorldToScreenPoint (p).y);
        }
        return lowest;
    }

    // Testing aid: `adb shell am start -n uk.co.tdgalea.qub3d/com.unity3d.player.UnityPlayerActivity --ei debugSpecials 3`
    // starts every game holding that many specials. Normal launches never set it. A web build made
    // with QUB3D_DEBUG=1 reads the same options from the address: index.html?debugSpecials=3&debugFill=6
    void ApplyDebugSpecials () {
        try {
            int n = DebugArg ("debugSpecials");
            if (n > 0) specialsHeld = Mathf.Min (n, MaxSpecials);
            int p = DebugArg ("debugPower");            // part-filled sections, e.g. debugPower 2
            if (p > 0 && specialsHeld < MaxSpecials) powerSegments = Mathf.Min (p, PowerSegments - 1);
            int sc = DebugArg ("debugScore");            // start with points, e.g. to test name entry
            if (sc > 0) AddScore (sc);
            if (HasDebugArg ("debugFx"))                 // star level, see FxQuality.Debug
                FxQuality.Debug (DebugArg ("debugFx"));
            int f = DebugArg ("debugFill");              // pre-filled rows, no same colours touching
            for (int m = 0; m < Mathf.Min (f, (int)mapSize.y - 2); m++)
                for (int c = 0; c < (int)mapSize.x; c++)
                    cellData [m, c] = 1 + (m + c) % 3;
            RefreshHud ();
        } catch (System.Exception) { }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static bool HasDebugArg (string name) {
        using (var player = new AndroidJavaClass ("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject> ("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject> ("getIntent"))
            return intent.Call<bool> ("hasExtra", name);
    }
    static int DebugArg (string name) {
        using (var player = new AndroidJavaClass ("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject> ("currentActivity"))
        using (var intent = activity.Call<AndroidJavaObject> ("getIntent"))
            return intent.Call<int> ("getIntExtra", name, 0);
    }
#elif UNITY_WEBGL && QUB_DEBUG && !UNITY_EDITOR
    static string QueryValue (string name) {
        string url = Application.absoluteURL;
        int q = url.IndexOf ('?');
        if (q < 0) return null;
        foreach (string pair in url.Substring (q + 1).Split ('&', '#')) {
            int e = pair.IndexOf ('=');
            if ((e < 0 ? pair : pair.Substring (0, e)) == name) return e < 0 ? "" : pair.Substring (e + 1);
        }
        return null;
    }
    static bool HasDebugArg (string name) { return QueryValue (name) != null; }
    static int DebugArg (string name) { int v; return int.TryParse (QueryValue (name), out v) ? v : 0; }
#else
    static bool HasDebugArg (string name) { return false; }
    static int DebugArg (string name) { return 0; }
#endif

    // ---------------------------------------------------------------- automatic drop (yellow)

    void ScheduleFall () {
        if (freezeRemaining > 0) return;                 // frozen: only the player moves it down
        Invoke ("FallDown", fallTimeDelay);
    }

    void OnPieceLanded () {
        if (freezeRemaining > 0) { freezeRemaining--; RefreshHud (); }
    }

    // ---------------------------------------------------------------- using specials

    public bool CanUseSpecial {
        get { return specialsHeld > 0 && pieceActive && controlEnabled && !gameOver && !specialRunning && Time.timeScale > 0; }
    }

    // Pink takes every block of power, so it needs all of them full.
    public static int Cost (Special s) { return s == Special.Wipe ? MaxSpecials : 1; }
    public bool Affordable (Special s) { return specialsHeld >= Cost (s); }

    public void UseSpecial (Special s) {
        if (s == Special.Colour && pickingColour) { CancelColourPick (); return; }   // tap blue again to back out
        if (!CanUseSpecial || !Affordable (s)) return;
        switch (s) {
        case Special.Rows:    StartCoroutine (RunClear (RowCells ())); break;
        case Special.Columns: StartCoroutine (RunClear (ColumnCells ())); break;
        case Special.Colour:  BeginColourPick (); break;
        case Special.Wipe:    StartCoroutine (RunClear (BoardCells (), Cost (s))); break;
        case Special.Freeze:
            if (freezeRemaining > 0) return;              // already frozen: keep it for later
            Spend ();
            freezeRemaining = FreezePieces;
            CancelInvoke ("FallDown");
            break;
        }
        RefreshHud ();
    }

    void Spend (int blocks = 1) {
        specialsHeld = Mathf.Max (0, specialsHeld - blocks);   // any part-filled progress moves down into the freed block
        GameAudio.UsePowerup ();
    }

    // Waves of cells, bottom row first.
    List<List<Vector2Int>> RowCells () {
        var waves = new List<List<Vector2Int>> ();
        for (int r = 0; r < RowsCleared && r < (int)mapSize.y; r++) waves.Add (OccupiedInRow (r, 0, (int)mapSize.x - 1));
        return waves;
    }

    List<List<Vector2Int>> ColumnCells () {
        int first = ((int)mapSize.x - ColumnsCleared) / 2;
        var waves = new List<List<Vector2Int>> ();
        for (int r = 0; r < (int)mapSize.y; r++) waves.Add (OccupiedInRow (r, first, first + ColumnsCleared - 1));
        return waves;
    }

    // Pink: every row, bottom first.
    List<List<Vector2Int>> BoardCells () {
        var waves = new List<List<Vector2Int>> ();
        for (int r = 0; r < (int)mapSize.y; r++) waves.Add (OccupiedInRow (r, 0, (int)mapSize.x - 1));
        return waves;
    }

    List<List<Vector2Int>> ColourCells (int colour) {
        var waves = new List<List<Vector2Int>> ();
        for (int r = 0; r < (int)mapSize.y; r++) {
            var row = new List<Vector2Int> ();
            for (int c = 0; c < (int)mapSize.x; c++) if (cellData [r, c] == colour) row.Add (new Vector2Int (r, c));
            waves.Add (row);
        }
        return waves;
    }

    List<Vector2Int> OccupiedInRow (int r, int c0, int c1) {
        var row = new List<Vector2Int> ();
        for (int c = c0; c <= c1; c++) if (cellData [r, c] != 0) row.Add (new Vector2Int (r, c));
        return row;
    }

    // Pauses the piece, blows the cells away a cube at a time, lets the stack settle (clearing any
    // clusters that form, scored as usual), then hands control back.
    IEnumerator RunClear (List<List<Vector2Int>> waves, int cost = 1) {
        Spend (cost);
        specialRunning = true;
        controlEnabled = false;
        CancelInvoke ("FallDown");
        RefreshHud ();
        SyncCellDisplay ();

        // One cube at a time, left to right, bottom to top (waves are rows, each already left to right).
        bool first = true;
        foreach (var wave in waves)
            foreach (Vector2Int cellRC in wave) {
                int colour = cellData [cellRC.x, cellRC.y];
                if (colour <= 0) continue;
                if (!first) yield return new WaitForSeconds (CubeDestroyInterval);
                first = false;
                SpawnExplosion (colour, cell [cellRC.x * (int)mapSize.x + cellRC.y].transform.position);
                GameAudio.CubeDestroyed ();
                Haptics.CubeDestroyed ();
                cellData [cellRC.x, cellRC.y] = 0;
            }
        yield return new WaitForSeconds (ClearEndDelay);
        yield return StartCoroutine (ResolveBoard (Vector2.zero));

        specialRunning = false;
        if (pieceActive && !gameOver) {
            controlEnabled = true;
            ScheduleFall ();
        }
        RefreshHud ();
    }

    // ---------------------------------------------------------------- blue: pick a colour

    // A special from its key. Blue then works without a touch screen: left / right step through the
    // colours on the board (every cube of the chosen one pulses), its key or Select confirms, Back cancels.
    public void UseSpecialFromKey (Special s) {
        if (s == Special.Colour && pickingColour) {
            if (keyPick) ConfirmKeyPick (); else CancelColourPick ();
            return;
        }
        UseSpecial (s);
        if (s == Special.Colour && pickingColour) {
            keyPick = true;
            pickColour = MostCommonColour ();
            if (hud != null) hud.ShowHint ("CHOOSE A COLOUR");
        }
    }

    bool keyPick;                 // the blue pick was started from a key
    int pickColour;               // the colour chosen with the keys
    int backConsumedFrame = -1;
    public bool BackConsumed { get { return backConsumedFrame == Time.frameCount; } }

    // Colours with at least one cube on the board or in the falling piece, in introduction order.
    List<int> ColoursPresent () {
        var present = new List<int> ();
        for (int i = 0; i < GameMode.MaxColours; i++) {
            int c = GameMode.ColourAt (i);
            if (CountColour (c) > 0) present.Add (c);
        }
        return present;
    }

    int CountColour (int colour) {
        int n = 0;
        for (int r = 0; r < (int)mapSize.y; r++)
            for (int c = 0; c < (int)mapSize.x; c++) if (cellData [r, c] == colour) n++;
        if (pieceColours != null)
            for (int i = 0; i < pieceColours.Length && i < pieceCubes.Count; i++) if (pieceCubes [i] != null && pieceColours [i] == colour) n++;
        return n;
    }

    int MostCommonColour () {
        int best = 0, bestN = 0;
        foreach (int c in ColoursPresent ()) { int n = CountColour (c); if (n > bestN) { best = c; bestN = n; } }
        return best;
    }

    void UpdateKeyPick () {
        List<int> present = ColoursPresent ();
        if (present.Count == 0) return;
        int at = Mathf.Max (0, present.IndexOf (pickColour));
        if (Controls.Repeat (GameAction.Left)) at = (at + present.Count - 1) % present.Count;
        if (Controls.Repeat (GameAction.Right)) at = (at + 1) % present.Count;
        if (present [at] != pickColour) { pickColour = present [at]; GameAudio.Click (); }
        if (Controls.ConfirmPressed ()) ConfirmKeyPick ();
    }

    void ConfirmKeyPick () {
        if (pickColour <= 0) { CancelColourPick (); return; }
        EndKeyPick ();
        pickingColour = false;
        if (hud != null) hud.ShowHint (null);
        controlEnabled = true;
        StartCoroutine (RunClear (ColourCells (pickColour)));
    }

    // While choosing with keys, every cube of the chosen colour pulses.
    Vector3[] cubeBaseScale;

    void PulsePickedColour () {
        if (!pickingColour || !keyPick || cell.Count == 0) return;
        if (cubeBaseScale == null) {
            cubeBaseScale = new Vector3[cell [0].transform.childCount];
            for (int i = 0; i < cubeBaseScale.Length; i++) cubeBaseScale [i] = cell [0].transform.GetChild (i).localScale;
        }
        float k = 1f + 0.14f * Mathf.Sin (Time.unscaledTime * 9f);
        for (int r = 0; r < (int)mapSize.y; r++)
            for (int c = 0; c < (int)mapSize.x; c++) {
                int colour = cellData [r, c];
                if (colour <= 0) continue;
                cell [r * (int)mapSize.x + c].transform.GetChild (colour - 1).localScale = cubeBaseScale [colour - 1] * (colour == pickColour ? k : 1f);
            }
    }

    void EndKeyPick () {
        if (!keyPick) return;
        keyPick = false;
        if (cubeBaseScale == null) return;
        foreach (GameObject g in cell)
            for (int i = 0; i < cubeBaseScale.Length && i < g.transform.childCount; i++) g.transform.GetChild (i).localScale = cubeBaseScale [i];
    }

    void BeginColourPick () {
        pickingColour = true;
        controlEnabled = false;                          // swipes do nothing while choosing
        CancelInvoke ("FallDown");
        if (hud != null) hud.ShowHint ("TAP A COLOUR");
    }

    void CancelColourPick () {
        EndKeyPick ();
        pickingColour = false;
        if (hud != null) hud.ShowHint (null);
        if (pieceActive && !gameOver) { controlEnabled = true; ScheduleFall (); }
        RefreshHud ();
    }

    void UpdateColourPick () {
        if (!pickingColour || Time.timeScale == 0) return;
        if (Controls.BackPressed ()) { backConsumedFrame = Time.frameCount; CancelColourPick (); return; }   // back cancels any pick
        if (keyPick) UpdateKeyPick ();
        if (!pickingColour) return;
        Vector2 pos;
        if (Input.touchCount > 0) {
            Touch t = Input.GetTouch (0);
            if (t.phase != TouchPhase.Ended) return;
            pos = t.position;
        } else if (Input.GetMouseButtonUp (0)) {
            pos = Input.mousePosition;
        } else return;
        if (SwipeControls.PointerOverButton (pos)) return;   // the HUD buttons handle themselves

        int colour = ColourAtScreen (pos);
        if (colour <= 0) return;                             // missed: keep waiting
        EndKeyPick ();
        pickingColour = false;
        if (hud != null) hud.ShowHint (null);
        controlEnabled = true;                               // RunClear expects to take control from an active piece
        StartCoroutine (RunClear (ColourCells (colour)));
    }

    // Colour of the board cube (or falling-piece cube) nearest the tap, within about a cube's width.
    int ColourAtScreen (Vector2 screen) {
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera> ();
        if (cam == null) return 0;
        float best = float.MaxValue; int bestColour = 0;
        float cellPx = CellScreenSize (cam);
        for (int r = 0; r < (int)mapSize.y; r++)
            for (int c = 0; c < (int)mapSize.x; c++) {
                if (cellData [r, c] == 0) continue;
                Vector3 p = cam.WorldToScreenPoint (cell [r * (int)mapSize.x + c].transform.position + Vector3.up * 0.5f);
                float d = Vector2.Distance (screen, p);
                if (d < best) { best = d; bestColour = cellData [r, c]; }
            }
        for (int i = 0; i < pieceCubes.Count && i < pieceColours.Length; i++) {
            if (pieceCubes [i] == null) continue;
            Vector3 p = cam.WorldToScreenPoint (pieceCubes [i].transform.position);
            float d = Vector2.Distance (screen, p);
            if (d < best) { best = d; bestColour = pieceColours [i]; }
        }
        return best <= cellPx * 0.75f ? bestColour : 0;
    }

    float CellScreenSize (Camera cam) {
        Vector3 a = cam.WorldToScreenPoint (TilePosition (0, 0));
        Vector3 b = cam.WorldToScreenPoint (TilePosition (0, 1));
        return Mathf.Max (40f, Vector2.Distance (a, b));
    }
}
