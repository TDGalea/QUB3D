using System;
using UnityEngine;

// The game's rebindable keys. Each action has two slots (e.g. a keyboard key and a remote button),
// saved in PlayerPrefs. A binding is a KeyCode, or RemoteBase + n for the remote media keys that
// only QubActivity (Android) can see.
public enum GameAction { Left, Right, Down, Pause, Rows, Columns, Colour, Freeze, Wipe }

public static class Controls
{
    public const int Slots = 2;
    public const float RepeatTime = 0.25f;          // held move keys step again this often
    public const int None = 0;

    // Remote media keys, in QubActivity.Codes order.
    public const int RemoteBase = 10000;
    public const int Rewind = RemoteBase, PlayPause = RemoteBase + 1, FastForward = RemoteBase + 2,
                     Previous = RemoteBase + 3, Next = RemoteBase + 4;
    static readonly string[] RemoteNames = { "REWIND", "PLAY", "FAST FWD", "PREVIOUS", "NEXT" };
    const int RemoteCount = 5;

    public static readonly GameAction[] All = (GameAction[])Enum.GetValues (typeof (GameAction));
    public static readonly string[] ActionNames =
        { "MOVE LEFT", "MOVE RIGHT", "MOVE DOWN", "PAUSE", "RED SPECIAL", "GREEN SPECIAL", "BLUE SPECIAL", "YELLOW SPECIAL", "PINK SPECIAL" };

    static readonly int[,] Defaults = {
        { (int)KeyCode.LeftArrow,  (int)KeyCode.A },
        { (int)KeyCode.RightArrow, (int)KeyCode.D },
        { (int)KeyCode.DownArrow,  (int)KeyCode.S },
        { (int)KeyCode.P,          (int)KeyCode.Menu },
        { (int)KeyCode.Alpha1,     Rewind },
        { (int)KeyCode.Alpha2,     PlayPause },
        { (int)KeyCode.Alpha3,     FastForward },
        { (int)KeyCode.Alpha4,     (int)KeyCode.UpArrow },
        { (int)KeyCode.Alpha5,     None },
    };

    // ---------------------------------------------------------------- bindings

    static int[,] binds;

    static string Key (GameAction a, int slot) { return "Bind" + a + slot; }

    static void Load () {
        if (binds != null) return;
        binds = new int[All.Length, Slots];
        foreach (GameAction a in All)
            for (int s = 0; s < Slots; s++)
                binds [(int)a, s] = PlayerPrefs.GetInt (Key (a, s), Defaults [(int)a, s]);
    }

    public static int Get (GameAction a, int slot) { Load (); return binds [(int)a, slot]; }

    // Binds a key to one slot; the key is taken off anything else it was bound to.
    public static void Set (GameAction a, int slot, int code) {
        Load ();
        if (code != None)
            foreach (GameAction o in All)
                for (int s = 0; s < Slots; s++)
                    if (binds [(int)o, s] == code) Store (o, s, None);
        Store (a, slot, code);
        PlayerPrefs.Save ();
    }

    static void Store (GameAction a, int slot, int code) {
        binds [(int)a, slot] = code;
        PlayerPrefs.SetInt (Key (a, slot), code);
    }

    public static void ResetAll () {
        Load ();
        foreach (GameAction a in All)
            for (int s = 0; s < Slots; s++) Store (a, s, Defaults [(int)a, s]);
        PlayerPrefs.Save ();
    }

    // ---------------------------------------------------------------- per-frame state

    static int polledFrame = -1;
    static readonly bool[] down = new bool[All.Length], held = new bool[All.Length], repeat = new bool[All.Length];
    static readonly float[] nextRepeat = new float[All.Length];

    static void Poll () {
        if (polledFrame == Time.frameCount) return;
        polledFrame = Time.frameCount;
        Load ();
        PollRemote ();
        float now = Time.unscaledTime;
        foreach (GameAction a in All) {
            int i = (int)a;
            bool d = false, h = false;
            for (int s = 0; s < Slots; s++) {
                int code = binds [i, s];
                if (code == None) continue;
                d |= KeyDown (code);
                h |= KeyHeld (code);
            }
            down [i] = d;
            held [i] = h || d;
            repeat [i] = false;
            if (d) { repeat [i] = true; nextRepeat [i] = now + RepeatTime; }
            else if (held [i] && now >= nextRepeat [i]) { repeat [i] = true; nextRepeat [i] += RepeatTime; if (nextRepeat [i] < now) nextRepeat [i] = now + RepeatTime; }
        }
    }

    public static bool Pressed (GameAction a) { Poll (); return down [(int)a]; }
    public static bool Held (GameAction a) { Poll (); return held [(int)a]; }
    // On the press, then every RepeatTime while held.
    public static bool Repeat (GameAction a) { Poll (); return repeat [(int)a]; }

    // Fixed keys, not rebindable: Back (Escape is also Android's back button) and Select. A controller's
    // B is always Back in menus; in play it's Back (pause) and START pauses, unless bound to an action.
    public static bool BackPressed () { return EscapePressed () || PadFallback (KeyCode.JoystickButton1); }
    public static bool MenuBackPressed () { return EscapePressed () || Down (KeyCode.JoystickButton1); }
    public static bool EscapePressed () { return Input.GetKeyDown (KeyCode.Escape); }
    // START, or the button beside it (Options / View / Select): pads differ on which one says "menu".
    public static bool StartPressed () { return PadFallback (KeyCode.JoystickButton10) || PadFallback (KeyCode.JoystickButton11); }

    static bool PadFallback (KeyCode k) { return Down (k) && !IsBound ((int)k); }

    // A key (or a desktop controller's button presented as one: see Pad) pressed this frame, or held.
    // Where Pad translates Unity's own pad buttons, those are left to it.
    public static bool Down (KeyCode k) { return (Unity (k) && Input.GetKeyDown (k)) || Pad.Pressed (k); }
    public static bool Hold (KeyCode k) { return (Unity (k) && Input.GetKey (k)) || Pad.Held (k); }
    static bool Unity (KeyCode k) { return !Pad.Translates || k < KeyCode.JoystickButton0; }

    public static bool IsBound (int code) {
        Load ();
        foreach (GameAction a in All)
            for (int s = 0; s < Slots; s++) if (binds [(int)a, s] == code) return true;
        return false;
    }
    public static bool ConfirmPressed () {
        return Input.GetKeyDown (KeyCode.Return) || Input.GetKeyDown (KeyCode.KeypadEnter) ||
               Input.GetKeyDown (KeyCode.Space) || Down (KeyCode.JoystickButton0);
    }

    // ---------------------------------------------------------------- keys

    public static bool KeyDown (int code) {
        if (code >= RemoteBase) { PollRemote (); int r = code - RemoteBase; return r < RemoteCount && remoteDown [r]; }
        return code > 0 && Down ((KeyCode)code);
    }

    public static bool KeyHeld (int code) {
        if (code >= RemoteBase) { PollRemote (); int r = code - RemoteBase; return r < RemoteCount && remoteHeld [r]; }
        return code > 0 && Hold ((KeyCode)code);
    }

    static KeyCode[] listenable;

    // The first key pressed this frame that can be bound, or None. Mouse buttons, Escape (back) and
    // the numbered-joystick duplicates of JoystickButtonN are left out.
    public static int ListenForKey () {
        if (listenable == null) {
            var list = new System.Collections.Generic.List<KeyCode> ();
            foreach (KeyCode k in Enum.GetValues (typeof (KeyCode))) {
                if (k == KeyCode.None || k == KeyCode.Escape) continue;
                if (k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6) continue;
                if (k >= KeyCode.Joystick1Button0) continue;            // Joystick1Button0 ... Joystick8Button19
                if (!Unity (k)) continue;                               // Pad gives these
                list.Add (k);
            }
            listenable = list.ToArray ();
        }
        for (int r = 0; r < RemoteCount; r++) if (KeyDown (RemoteBase + r)) return RemoteBase + r;
        KeyCode pad = Pad.AnyPressed ();
        if (pad != KeyCode.None) return (int)pad;
        if (!Input.anyKeyDown) return None;
        foreach (KeyCode k in listenable) if (Input.GetKeyDown (k)) return (int)k;
        return None;
    }

    public static string KeyName (int code) {
        if (code == None) return "-";
        if (code >= RemoteBase) return code - RemoteBase < RemoteCount ? RemoteNames [code - RemoteBase] : "?";
        KeyCode k = (KeyCode)code;
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString ();
        if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "NUM " + (int)(k - KeyCode.Keypad0);
        if (k >= KeyCode.JoystickButton0 && k <= KeyCode.JoystickButton19)
            return k == KeyCode.JoystickButton0 ? "SELECT" : "PAD " + (int)(k - KeyCode.JoystickButton0);
        switch (k) {
        case KeyCode.LeftArrow: return "LEFT";
        case KeyCode.RightArrow: return "RIGHT";
        case KeyCode.UpArrow: return "UP";
        case KeyCode.DownArrow: return "DOWN";
        case KeyCode.Return: return "ENTER";
        case KeyCode.KeypadEnter: return "NUM ENTER";
        case KeyCode.Menu: return "MENU";
        case KeyCode.LeftShift: return "L SHIFT";
        case KeyCode.RightShift: return "R SHIFT";
        case KeyCode.LeftControl: return "L CTRL";
        case KeyCode.RightControl: return "R CTRL";
        case KeyCode.LeftAlt: return "L ALT";
        case KeyCode.RightAlt: return "R ALT";
        case KeyCode.Backspace: return "BACKSPACE";
        }
        return k.ToString ().ToUpperInvariant ();
    }

    // ---------------------------------------------------------------- remote media keys (Android)

    static int remoteFrame = -1;
    static readonly bool[] remoteDown = new bool[RemoteCount], remoteHeld = new bool[RemoteCount];
#if UNITY_ANDROID && !UNITY_EDITOR
    static readonly int[] remoteCount = new int[RemoteCount];
    static bool remoteStarted, remoteBroken;
    static AndroidJavaClass activity;
#endif

    static void PollRemote () {
        if (remoteFrame == Time.frameCount) return;
        remoteFrame = Time.frameCount;
        for (int r = 0; r < RemoteCount; r++) remoteDown [r] = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (remoteBroken) return;
        try {
            if (activity == null) activity = new AndroidJavaClass ("uk.co.tdgalea.qub3d.QubActivity");
            int[] s = activity.CallStatic<int[]> ("keyState");
            if (s == null || s.Length < RemoteCount + 1) return;
            for (int r = 0; r < RemoteCount; r++) {
                if (remoteStarted && s [r] != remoteCount [r]) remoteDown [r] = true;
                remoteCount [r] = s [r];
                remoteHeld [r] = (s [RemoteCount] & (1 << r)) != 0;
            }
            remoteStarted = true;
        } catch (Exception e) {
            Debug.LogWarning ("[Controls] remote keys unavailable: " + e.Message);
            remoteBroken = true;                      // stop trying
        }
#endif
    }
}
