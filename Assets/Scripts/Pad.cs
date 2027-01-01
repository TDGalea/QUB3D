using System.Runtime.InteropServices;
using UnityEngine;

// Game controllers on the desktop, presented as the keys the same pad gives on Android: A, B, X, Y ...
// as JoystickButton0, 1, 2, 3 ..., L2 / R2 as 6 / 7, L3 / R3 as 8 / 9, Menu (START) as 10, Options /
// View as 11, and the d-pad and left stick as the arrow keys. Controls reads keys through here, so
// bindings, menus and play work as on Android. On Android (and in the editor) it's idle.
//
// Mac: Unity's input can't see Bluetooth LE pads there (the Xbox Wireless Controller among them), so
// the QubMac plugin reads them through Apple's GameController framework.
// Windows / Linux: Unity sees the pads, but numbers their buttons its own way per platform (and on
// Windows per kind of pad) and gives the d-pad and sticks only as axes (read through the axes
// InputAxes adds to the project), so each pad is translated here; Controls then ignores Unity's own
// JoystickButtonN keys. On Windows, Xbox pads are read through XInput instead.
// Web: the browser's Gamepad API, through the QubWeb plugin (Plugins/WebGL); as on Windows / Linux,
// Unity's own JoystickButtonN keys are ignored.
public static class Pad
{
    const int Buttons = 12, Up = 16, Down = 17, Left = 18, Right = 19;
    const int Arrows = (1 << Up) | (1 << Down) | (1 << Left) | (1 << Right);
    const float StickOn = 0.5f, StickOff = 0.33f;   // as QubActivity: a little hysteresis
    // The input axes InputAxes adds for Windows / Linux: Unity's joystick axes 1-20 of pads 1-4.
    public const int Pads = 4, AxisCount = 20;
    public static string AxisName (int pad, int axis) { return "QubJoy" + (pad + 1) + "_" + axis; }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    // Unity sees none of these pads: nothing reaches its EventSystem either.
    public const bool Native = true, Translates = false;
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_WEBGL) && !UNITY_EDITOR
    public const bool Native = false, Translates = true;
#else
    public const bool Native = false, Translates = false;
#endif

    static int frame = -1, now, before, stick, dpad;
    static bool broken;

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    [DllImport ("QubMac")] static extern int QubPad_State (out float x, out float y);
#endif
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport ("__Internal")] static extern int QubWeb_PadState (out float x, out float y);
#endif

#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
#if UNITY_STANDALONE_WIN
    // Other pads (the Stadia controller among them) as Unity numbers them: A B X Y L1 R1 L3 R3
    // Options Menu, -, R2 L2; the d-pad is axes 5 and 6, up positive. Xbox pads come through XInput.
    static readonly int[] RawButtons = { 0, 1, 2, 3, 4, 5, 8, 9, 11, 10, -1, 7, 6 };
#else
    // The kernel's gamepad order: A B X Y L1 R1 Select Start Guide L3 R3, then (on pads that send
    // them, the Stadia controller among them) the triggers as buttons too, R2 then L2.
    static readonly int[] RawButtons = { 0, 1, 2, 3, 4, 5, 11, 10, -1, 8, 9, -1, -1, 7, 6 };
#endif
    const int RawButtonCount = 20;                  // Unity's JoystickNButton0 ... 19
    static string[,] axisNames;
    static readonly int[] padStick = new int[Pads], padDpad = new int[Pads];

    static float RawAxis (int pad, int i) { return Input.GetAxisRaw (axisNames [pad, i]); }
    static bool RawButton (int pad, int r) { return Input.GetKey (KeyCode.Joystick1Button0 + pad * RawButtonCount + r); }

    // One pad, as Android's keys (the bits); its stick and d-pad also into stick / dpad.
    static int ReadPad (int p) {
#if UNITY_STANDALONE_WIN
        if (IsXInput (p)) return 0;                     // read through XInput instead
#endif
        int bits = 0;
        for (int r = 0; r < RawButtons.Length; r++)
            if (RawButtons [r] >= 0 && RawButton (p, r)) bits |= 1 << RawButtons [r];
        // Unity's Y axes point down, as the kernel's do; Windows' d-pad Y points up.
        int st = padStick [p], dp = padDpad [p];
        st = Axis (st, RawAxis (p, 0), Left, Right);
        st = Axis (st, -RawAxis (p, 1), Down, Up);
#if UNITY_STANDALONE_WIN
        dp = Axis (dp, RawAxis (p, 4), Left, Right);
        dp = Axis (dp, RawAxis (p, 5), Down, Up);
#else
        dp = Axis (dp, RawAxis (p, 6), Left, Right);
        dp = Axis (dp, -RawAxis (p, 7), Down, Up);
#endif
        padStick [p] = st; padDpad [p] = dp;
        stick |= st; dpad |= dp;
        return bits | st | dp;
    }

#if UNITY_STANDALONE_WIN
    // ---- Xbox pads, through XInput: always the same layout, where Unity's numbering of them (and
    // of everything else) varies. Unity sees them too, so each Unity pad is matched to XInput by
    // what it does first (face buttons or left stick, which read the same either way) and then left out.

    [StructLayout (LayoutKind.Sequential)]
    struct XState { public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
    [DllImport ("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int XGet14 (int user, out XState s);
    [DllImport ("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int XGet910 (int user, out XState s);
    static int xinputDll;                               // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
    const int XPads = 4;
    static readonly XState[] xs = new XState[XPads];
    static readonly bool[] xon = new bool[XPads];
    static readonly int[] xStick = new int[XPads];
    static readonly int[] kind = new int[Pads];       // per Unity pad: 0 unknown, 1 XInput, 2 other
    static readonly int[] unmatched = new int[Pads];  // frames it's been active with no XInput pad alike
    const int OtherAfter = 4;                         // Unity and XInput may see a press a frame apart
    static int kindFrame = -1;
    static string padList;

    static bool XGet (int user, out XState st) {
        st = default (XState);
        if (xinputDll == 0) {
            try { XGet14 (0, out st); xinputDll = 1; }
            catch (System.Exception) {
                try { XGet910 (0, out st); xinputDll = 2; } catch (System.Exception) { xinputDll = -1; }
            }
        }
        if (xinputDll < 0) return false;
        return (xinputDll == 1 ? XGet14 (user, out st) : XGet910 (user, out st)) == 0;
    }

    static readonly ushort[] XButtons = { 0x1000, 0x2000, 0x4000, 0x8000, 0x100, 0x200, 0, 0, 0x40, 0x80, 0x10, 0x20 };

    static int ReadXInput () {
        int all = 0;
        for (int u = 0; u < XPads; u++) {
            xon [u] = XGet (u, out xs [u]);
            if (!xon [u]) { xStick [u] = 0; continue; }
            XState st = xs [u];
            int bits = 0;
            for (int b = 0; b < XButtons.Length; b++) if ((st.buttons & XButtons [b]) != 0) bits |= 1 << b;
            if (st.lt > 128) bits |= 1 << 6;
            if (st.rt > 128) bits |= 1 << 7;
            int dp = 0;
            if ((st.buttons & 1) != 0) dp |= 1 << Up;
            if ((st.buttons & 2) != 0) dp |= 1 << Down;
            if ((st.buttons & 4) != 0) dp |= 1 << Left;
            if ((st.buttons & 8) != 0) dp |= 1 << Right;
            int sk = xStick [u];
            sk = Axis (sk, st.lx / 32767f, Left, Right);
            sk = Axis (sk, st.ly / 32767f, Down, Up);
            xStick [u] = sk;
            stick |= sk; dpad |= dp;
            all |= bits | sk | dp;
        }
        return all;
    }

    // What a pad is doing that reads the same through Unity and XInput: A B X Y, and the left stick
    // pushed well over. 0 when it's doing none of it.
    static int Signature (bool a, bool b, bool x, bool y, float sx, float sy) {
        int sig = (a ? 1 : 0) | (b ? 2 : 0) | (x ? 4 : 0) | (y ? 8 : 0);
        if (sx < -0.7f) sig |= 16; else if (sx > 0.7f) sig |= 32;
        if (sy < -0.7f) sig |= 64; else if (sy > 0.7f) sig |= 128;   // down (Unity's Y points down)
        return sig;
    }

    static bool IsXInput (int p) {
        if (kindFrame != frame) { kindFrame = frame; Classify (); }
        return kind [p] == 1;
    }

    static void Classify () {
        if (frame % 30 == 0) {                          // pads plugged in or out: match them again
            string list = string.Join ("|", Input.GetJoystickNames ());
            if (list != padList) {
                padList = list;
                for (int p = 0; p < Pads; p++) { kind [p] = 0; unmatched [p] = 0; }
            }
        }
        for (int p = 0; p < Pads; p++) {
            if (kind [p] != 0) continue;
            int sig = Signature (RawButton (p, 0), RawButton (p, 1), RawButton (p, 2), RawButton (p, 3),
                                 RawAxis (p, 0), RawAxis (p, 1));
            if (sig == 0) continue;
            if (++unmatched [p] >= OtherAfter) kind [p] = 2;
            for (int u = 0; u < XPads; u++) {
                if (!xon [u]) continue;
                XState st = xs [u];
                int xsig = Signature ((st.buttons & 0x1000) != 0, (st.buttons & 0x2000) != 0, (st.buttons & 0x4000) != 0,
                                      (st.buttons & 0x8000) != 0, st.lx / 32767f, -st.ly / 32767f);
                if (xsig == sig) { kind [p] = 1; break; }
            }
            if (logging && kind [p] != 0) Debug.Log ("[Pad] " + (p + 1) + (kind [p] == 1 ? " is an XInput pad" : " is another pad"));
        }
    }
#endif

    // -qubPadLog: each pad Unity sees, and every change to its axes or buttons, in the player log.
    static readonly bool logging = System.Array.IndexOf (System.Environment.GetCommandLineArgs (), "-qubPadLog") >= 0;
    static readonly string[] lastLog = new string[Pads];
    static void Log (int p, string[] names) {
        string name = p < names.Length ? names [p] : "";
        var sb = new System.Text.StringBuilder ("[Pad] ").Append (p + 1).Append (" \"");
        foreach (char c in name) sb.Append (c >= ' ' && c < 127 ? c.ToString () : "\\u" + ((int)c).ToString ("x4"));
        sb.Append ("\" axes");
        for (int i = 0; i < AxisCount; i++) { float v = RawAxis (p, i); sb.Append (' ').Append (v == 0f ? "0" : v.ToString ("0.0")); }
        sb.Append (" buttons");
        for (int r = 0; r < RawButtonCount; r++) if (RawButton (p, r)) sb.Append (' ').Append (r);
        string line = sb.ToString ();
        if (line != lastLog [p]) { lastLog [p] = line; Debug.Log (line); }
    }
#endif

    static void Poll () {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        before = now;
        if (broken) return;
        try {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            float x, y;
            int bits = QubPad_State (out x, out y);
            stick = Axis (stick, x, Left, Right);
            stick = Axis (stick, y, Down, Up);
            now = bits | stick;
#elif UNITY_WEBGL && !UNITY_EDITOR
            float x, y;
            int bits = QubWeb_PadState (out x, out y);
            dpad = bits & Arrows;
            stick = Axis (stick, x, Left, Right);
            stick = Axis (stick, y, Down, Up);
            now = bits | stick;
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
            if (axisNames == null) {
                axisNames = new string[Pads, AxisCount];
                for (int p = 0; p < Pads; p++)
                    for (int i = 0; i < AxisCount; i++) axisNames [p, i] = AxisName (p, i);
            }
            string[] names = logging ? Input.GetJoystickNames () : null;
            int all = 0;
            stick = dpad = 0;
#if UNITY_STANDALONE_WIN
            all |= ReadXInput ();
#endif
            for (int p = 0; p < Pads; p++) {
                all |= ReadPad (p);
                if (logging) Log (p, names);
            }
            now = all;
#endif
        } catch (System.Exception e) {
            Debug.LogWarning ("[Pad] controllers unavailable: " + e.Message);
            broken = true;
            now = 0;
        }
    }

    // One axis as two direction bits, kept on until it's mostly back.
    static int Axis (int bits, float v, int neg, int pos) {
        int both = (1 << neg) | (1 << pos);
        int was = bits & both;
        int on = was;
        if (v <= -StickOn) on = 1 << neg;
        else if (v >= StickOn) on = 1 << pos;
        else if (Mathf.Abs (v) < StickOff) on = 0;
        return (bits & ~both) | on;
    }

    static int Bit (KeyCode k) {
        if (k >= KeyCode.JoystickButton0 && k < KeyCode.JoystickButton0 + Buttons) return k - KeyCode.JoystickButton0;
        switch (k) {
        case KeyCode.UpArrow: return Up;
        case KeyCode.DownArrow: return Down;
        case KeyCode.LeftArrow: return Left;
        case KeyCode.RightArrow: return Right;
        }
        return -1;
    }

    public static bool Held (KeyCode k) {
        int b = Bit (k);
        if (b < 0) return false;
        Poll ();
        return (now & (1 << b)) != 0;
    }

    public static bool Pressed (KeyCode k) {
        int b = Bit (k);
        if (b < 0) return false;
        Poll ();
        return (now & ~before & (1 << b)) != 0;
    }

    // An arrow held that Unity's EventSystem doesn't see itself (so it won't step a slider for it):
    // any pad on the Mac; the d-pad on Windows / Linux, where Unity's Horizontal axis reads the stick.
    public static bool HeldUnseen (KeyCode k) {
        int b = Bit (k);
        if (b < 0) return false;
        Poll ();
        int unseen = Native ? now : dpad & ~stick;
        return (unseen & (1 << b) & Arrows) != 0;
    }

    // The first pad key pressed this frame, as its KeyCode, or None.
    public static KeyCode AnyPressed () {
        Poll ();
        int fresh = now & ~before;
        if (fresh == 0) return KeyCode.None;
        for (int b = 0; b < Buttons; b++) if ((fresh & (1 << b)) != 0) return KeyCode.JoystickButton0 + b;
        if ((fresh & (1 << Up)) != 0) return KeyCode.UpArrow;
        if ((fresh & (1 << Down)) != 0) return KeyCode.DownArrow;
        if ((fresh & (1 << Left)) != 0) return KeyCode.LeftArrow;
        if ((fresh & (1 << Right)) != 0) return KeyCode.RightArrow;
        return KeyCode.None;
    }
}
