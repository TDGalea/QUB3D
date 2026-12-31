using System.Runtime.InteropServices;
using UnityEngine;

// Game controllers on the Mac. Unity's input can't see Bluetooth LE pads there (the Xbox Wireless
// Controller among them), so the QubMac plugin reads them through Apple's GameController framework.
// They're presented as the keys the same pad gives on Android: A, B, X, Y ... as JoystickButton0, 1,
// 2, 3 ..., Menu (START) as JoystickButton10, and the d-pad and left stick as the arrow keys.
// Controls reads keys through here, so bindings, menus and play work as on Android. Elsewhere it's idle.
public static class MacPad
{
    const int Buttons = 12, Up = 16, Down = 17, Left = 18, Right = 19;
    const float StickOn = 0.5f, StickOff = 0.33f;   // as QubActivity: a little hysteresis

    static int frame = -1, now, before, stick;
    static bool broken;

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    [DllImport ("QubMac")] static extern int QubPad_State (out float x, out float y);
#endif

    static void Poll () {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        before = now;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        if (broken) return;
        try {
            float x, y;
            int bits = QubPad_State (out x, out y);
            stick = Axis (stick, x, Left, Right);
            stick = Axis (stick, y, Down, Up);
            now = bits | stick;
        } catch (System.Exception e) {
            Debug.LogWarning ("[MacPad] controllers unavailable: " + e.Message);
            broken = true;
            now = 0;
        }
#endif
    }

    // One stick axis as two direction bits, kept on until the stick is mostly back.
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
