using System;
using System.Runtime.InteropServices;
using UnityEngine;

// Controller rumble, alongside a phone's vibration (Haptics sends each pulse to both). Every pad that
// can rumble gets it:
//  Mac      pads with haptics (Xbox, PlayStation ...), through the QubMac plugin's Core Haptics
//  Windows  Xbox (XInput) pads
//  Linux    pads whose kernel driver does force feedback (Xbox, Stadia, PlayStation ...)
//  Android  pads that report a vibrator
//  Web      pads the browser can rumble (Chrome, Edge), through the QubWeb plugin
// Count is how many there are now, checked every couple of seconds (pads come and go).
public static class PadRumble
{
    const float RecheckEvery = 2f;
    static float nextCheck = -1f;
    static int count;

    public static int Count {
        get {
            if (Time.unscaledTime >= nextCheck) {
                nextCheck = Time.unscaledTime + RecheckEvery;
                try { count = Find (); } catch (Exception e) { Debug.LogWarning ("[PadRumble] " + e.Message); count = 0; }
            }
            return count;
        }
    }

    // strength 0..1.
    public static void Pulse (float strength, float seconds) {
        if (Count == 0) return;
        try { Rumble (Mathf.Clamp01 (strength), seconds); }
        catch (Exception e) { Debug.LogWarning ("[PadRumble] " + e.Message); }
    }

#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
    [DllImport ("QubMac")] static extern int QubPad_RumbleCount ();
    [DllImport ("QubMac")] static extern void QubPad_Rumble (float strength, float seconds);
    static int Find () { return QubPad_RumbleCount (); }
    static void Rumble (float strength, float seconds) { QubPad_Rumble (strength, seconds); }

#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [StructLayout (LayoutKind.Sequential)]
    struct XVibration { public ushort left, right; }
    [StructLayout (LayoutKind.Sequential)]
    struct XState { public uint packet; public ushort buttons; public byte lt, rt; public short lx, ly, rx, ry; }
    [DllImport ("xinput1_4.dll", EntryPoint = "XInputSetState")] static extern int XSet14 (int user, ref XVibration v);
    [DllImport ("xinput9_1_0.dll", EntryPoint = "XInputSetState")] static extern int XSet910 (int user, ref XVibration v);
    [DllImport ("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int XGet14 (int user, out XState s);
    [DllImport ("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int XGet910 (int user, out XState s);
    static int dll;                                     // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
    static readonly bool[] connected = new bool[4];

    static int Find () {
        if (dll == 0) {
            XState s;
            try { XGet14 (0, out s); dll = 1; }
            catch (Exception) { try { XGet910 (0, out s); dll = 2; } catch (Exception) { dll = -1; } }
        }
        if (dll < 0) return 0;
        int n = 0;
        for (int u = 0; u < 4; u++) {
            XState s;
            connected [u] = (dll == 1 ? XGet14 (u, out s) : XGet910 (u, out s)) == 0;
            if (connected [u]) n++;
        }
        return n;
    }

    static void Set (ushort left, ushort right) {
        for (int u = 0; u < 4; u++) {
            if (!connected [u]) continue;
            var v = new XVibration { left = left, right = right };
            if (dll == 1) XSet14 (u, ref v); else XSet910 (u, ref v);
        }
    }

    // XInput motors run until told to stop: a runner stops them when the pulse is over.
    static float stopAt = -1f;
    static Stopper stopper;
    class Stopper : MonoBehaviour {
        void Update () { if (stopAt >= 0f && Time.unscaledTime >= stopAt) { stopAt = -1f; Set (0, 0); } }
        void OnApplicationQuit () { Set (0, 0); }
    }

    static void Rumble (float strength, float seconds) {
        if (stopper == null) {
            var go = new GameObject ("Pad Rumble");
            UnityEngine.Object.DontDestroyOnLoad (go);
            stopper = go.AddComponent<Stopper> ();
        }
        ushort m = (ushort)(strength * 65535f);
        Set (m, m);                                     // both motors: the heavy left one and the light right
        stopAt = Time.unscaledTime + seconds;
    }

#elif UNITY_STANDALONE_LINUX && !UNITY_EDITOR
    // The kernel's force feedback (evdev): find /dev/input/event* nodes that are gamepads with
    // FF_RUMBLE, upload one rumble effect to each and play it. The effect itself has the length.
    [DllImport ("libc", SetLastError = true)] static extern int open (string path, int flags);
    [DllImport ("libc")] static extern int close (int fd);
    [DllImport ("libc", SetLastError = true)] static extern int ioctl (int fd, ulong request, byte[] arg);
    [DllImport ("libc", SetLastError = true)] static extern IntPtr write (int fd, byte[] buf, IntPtr count);

    const int O_RDWR = 2, O_NONBLOCK = 0x800, O_CLOEXEC = 0x80000;
    const int EV_KEY = 0x01, EV_FF = 0x15, FF_RUMBLE = 0x50, BTN_SOUTH = 0x130;
    const int EffectSize = 48;                          // struct ff_effect on 64-bit
    static ulong Ior (int nr, int size) { return (2UL << 30) | ((ulong)size << 16) | ((ulong)'E' << 8) | (ulong)nr; }
    static readonly ulong EVIOCSFF = (1UL << 30) | ((ulong)EffectSize << 16) | ((ulong)'E' << 8) | 0x80;

    class Device { public string path; public int fd; public short effect = -1; }
    static readonly System.Collections.Generic.List<Device> devices = new System.Collections.Generic.List<Device> ();
    static string lastListing;

    static bool HasBit (byte[] bits, int bit) { return (bits [bit / 8] & (1 << (bit % 8))) != 0; }

    static int Find () {
        string[] nodes = System.IO.Directory.GetFiles ("/dev/input", "event*");
        Array.Sort (nodes);
        string listing = string.Join (",", nodes);
        if (listing == lastListing) return devices.Count;
        lastListing = listing;
        foreach (Device d in devices) close (d.fd);
        devices.Clear ();
        foreach (string path in nodes) {
            int fd = open (path, O_RDWR | O_NONBLOCK | O_CLOEXEC);
            if (fd < 0) continue;                       // not ours to open (keyboards, the lid switch ...)
            var ff = new byte[16];
            var keys = new byte[96];
            bool pad = ioctl (fd, Ior (0x20 + EV_FF, ff.Length), ff) >= 0 && HasBit (ff, FF_RUMBLE) &&
                       ioctl (fd, Ior (0x20 + EV_KEY, keys.Length), keys) >= 0 && HasBit (keys, BTN_SOUTH);
            if (pad) devices.Add (new Device { path = path, fd = fd });
            else close (fd);
        }
        return devices.Count;
    }

    static void Rumble (float strength, float seconds) {
        ushort m = (ushort)(strength * 65535f);
        ushort ms = (ushort)Mathf.Clamp (seconds * 1000f, 1f, 65535f);
        for (int i = devices.Count - 1; i >= 0; i--) {
            Device d = devices [i];
            var e = new byte[EffectSize];
            BitConverter.GetBytes ((ushort)FF_RUMBLE).CopyTo (e, 0);      // type
            BitConverter.GetBytes (d.effect).CopyTo (e, 2);               // id: -1 for a new one
            BitConverter.GetBytes (ms).CopyTo (e, 10);                    // replay.length
            BitConverter.GetBytes (m).CopyTo (e, 16);                     // u.rumble.strong_magnitude
            BitConverter.GetBytes (m).CopyTo (e, 18);                     // u.rumble.weak_magnitude
            if (ioctl (d.fd, EVIOCSFF, e) < 0) {                          // gone (or the effect was): drop it
                close (d.fd);
                devices.RemoveAt (i);
                lastListing = null;
                continue;
            }
            d.effect = BitConverter.ToInt16 (e, 2);
            var ev = new byte[24];                                        // struct input_event: time, type, code, value
            BitConverter.GetBytes ((ushort)EV_FF).CopyTo (ev, 16);
            BitConverter.GetBytes ((ushort)d.effect).CopyTo (ev, 18);
            BitConverter.GetBytes (1).CopyTo (ev, 20);
            write (d.fd, ev, (IntPtr)ev.Length);
        }
    }

#elif UNITY_ANDROID && !UNITY_EDITOR
    // Each pad's own vibrator (Android 12+: its VibratorManager's default one).
    const int SourceGamepad = 0x401, SourceJoystick = 0x1000010;
    static readonly System.Collections.Generic.List<AndroidJavaObject> vibrators = new System.Collections.Generic.List<AndroidJavaObject> ();
    static int sdk = -1;

    static int Find () {
        if (sdk < 0) sdk = new AndroidJavaClass ("android.os.Build$VERSION").GetStatic<int> ("SDK_INT");
        foreach (AndroidJavaObject v in vibrators) v.Dispose ();
        vibrators.Clear ();
        using (var inputDevice = new AndroidJavaClass ("android.view.InputDevice")) {
            int[] ids = inputDevice.CallStatic<int[]> ("getDeviceIds");
            foreach (int id in ids) {
                AndroidJavaObject dev = inputDevice.CallStatic<AndroidJavaObject> ("getDevice", id);
                if (dev == null) continue;
                int sources = dev.Call<int> ("getSources");
                bool pad = (sources & SourceGamepad) == SourceGamepad || (sources & SourceJoystick) == SourceJoystick;
                AndroidJavaObject v = null;
                if (pad) {
                    v = sdk >= 31 ? dev.Call<AndroidJavaObject> ("getVibratorManager").Call<AndroidJavaObject> ("getDefaultVibrator")
                                  : dev.Call<AndroidJavaObject> ("getVibrator");
                    if (v != null && !v.Call<bool> ("hasVibrator")) { v.Dispose (); v = null; }
                }
                if (v != null) vibrators.Add (v);
                dev.Dispose ();
            }
        }
        return vibrators.Count;
    }

    static void Rumble (float strength, float seconds) {
        long ms = (long)(seconds * 1000f);
        int amplitude = Mathf.Clamp (Mathf.RoundToInt (strength * 255f), 1, 255);
        using (var effects = new AndroidJavaClass ("android.os.VibrationEffect")) {
            foreach (AndroidJavaObject v in vibrators) {
                if (sdk >= 26) {
                    using (var effect = effects.CallStatic<AndroidJavaObject> ("createOneShot", ms, v.Call<bool> ("hasAmplitudeControl") ? amplitude : -1))
                        v.Call ("vibrate", effect);
                } else v.Call ("vibrate", ms);
            }
        }
    }

#elif UNITY_WEBGL && !UNITY_EDITOR
    [DllImport ("__Internal")] static extern int QubWeb_RumbleCount ();
    [DllImport ("__Internal")] static extern void QubWeb_Rumble (float strength, float seconds);
    static int Find () { return QubWeb_RumbleCount (); }
    static void Rumble (float strength, float seconds) { QubWeb_Rumble (strength, seconds); }

#else
    static int Find () { return 0; }
    static void Rumble (float strength, float seconds) { }
#endif
}
