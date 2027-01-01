using UnityEngine;

// Short vibration pulses. Unity's Handheld.Vibrate is a long buzz that Android files as touch
// feedback, which the system drops when touch haptics are switched off in the phone's settings.
// These are filed as media (Android's category for games), so the in-game vibration toggle is what
// decides. Phones without amplitude control get the pulse at full strength, just short.
// Cube pulses wait out the audio output delay (sound reaches the speaker tens of ms after it's
// triggered, while the motor starts at once), so the tap lands with the destroy sound.
public static class Haptics
{
    const long CubeMs = 25, ConfirmMs = 45, GameOverMs = 350;
    const float ExtraDelay = 0.02f;   // on top of Unity's mix buffers: the phone's own output path (tunable)
    const int CubeAmplitude = 110, ConfirmAmplitude = 200;   // 1..255, where supported

    // Pads get longer, matching pulses (PadRumble): their motors barely stir in a phone's 25 ms.
    const float PadCube = 0.08f, PadConfirm = 0.12f, PadGameOver = 0.4f;

    // Anything to vibrate: the phone, or a pad that rumbles. The vibration toggles show only then.
    public static bool Available { get { return PhoneVibrates || PadRumble.Count > 0; } }

    static bool Enabled { get { return PlayerPrefs.GetInt ("VibrationEnabled") == 1; } }

    public static void CubeDestroyed () { if (Enabled) Later (AudioDelay, CubeMs, CubeAmplitude, PadCube); }

    // Seconds from triggering a sound to hearing it, as far as Unity knows (its mix buffers) plus a
    // little for the phone's own output path.
    public static float AudioDelay {
        get {
            if (audioDelay < 0) {
                int length, count;
                AudioSettings.GetDSPBufferSize (out length, out count);
                audioDelay = (float)length * count / Mathf.Max (1, AudioSettings.outputSampleRate) + ExtraDelay;
                Debug.Log ("[Haptics] DSP buffer " + length + " x " + count + " @ " + AudioSettings.outputSampleRate + " Hz -> pulse delay " + Mathf.RoundToInt (audioDelay * 1000) + " ms");
            }
            return audioDelay;
        }
    }
    static float audioDelay = -1f;

    // Pulses waiting for their moment, fired from a small runner's Update (each new vibration
    // replaces the one before, so the delay can't be left to the vibrator itself).
    struct Pending { public float due; public long ms; public int amplitude; public float padSeconds; }
    static readonly System.Collections.Generic.List<Pending> pending = new System.Collections.Generic.List<Pending> ();
    static Runner runner;

    static void Later (float delay, long ms, int amplitude, float padSeconds) {
        if (runner == null) {
            var go = new GameObject ("Haptics");
            Object.DontDestroyOnLoad (go);
            runner = go.AddComponent<Runner> ();
        }
        pending.Add (new Pending { due = Time.unscaledTime + delay, ms = ms, amplitude = amplitude, padSeconds = padSeconds });
    }

    class Runner : MonoBehaviour {
        void Update () {
            for (int i = 0; i < pending.Count; i++)
                if (Time.unscaledTime >= pending [i].due) { Both (pending [i].ms, pending [i].amplitude, pending [i].padSeconds); pending.RemoveAt (i--); }
        }
    }
    public static void GameOver () { if (Enabled) Both (GameOverMs, 255, PadGameOver); }
    public static void Confirm () { Both (ConfirmMs, ConfirmAmplitude, PadConfirm); }   // vibration was just switched on

    static void Both (long ms, int amplitude, float padSeconds) {
        Pulse (ms, amplitude);
        PadRumble.Pulse (amplitude / 255f, padSeconds);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject vibrator, attributes;
    static AndroidJavaClass effectClass;
    static bool ready, amplitudeControl;
    static int sdk;

    static void Init () {
        ready = true;
        try {
            sdk = new AndroidJavaClass ("android.os.Build$VERSION").GetStatic<int> ("SDK_INT");
            var activity = new AndroidJavaClass ("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject> ("currentActivity");
            vibrator = activity.Call<AndroidJavaObject> ("getSystemService", "vibrator");
            if (vibrator == null || !vibrator.Call<bool> ("hasVibrator")) { vibrator = null; return; }
            if (sdk >= 26) {
                effectClass = new AndroidJavaClass ("android.os.VibrationEffect");
                amplitudeControl = vibrator.Call<bool> ("hasAmplitudeControl");
            }
            if (sdk >= 33) {
                const int UsageMedia = 19;                                   // VibrationAttributes.USAGE_MEDIA
                attributes = new AndroidJavaClass ("android.os.VibrationAttributes").CallStatic<AndroidJavaObject> ("createForUsage", UsageMedia);
            } else if (sdk >= 26) {
                const int UsageGame = 14;                                    // AudioAttributes.USAGE_GAME
                attributes = new AndroidJavaObject ("android.media.AudioAttributes$Builder").Call<AndroidJavaObject> ("setUsage", UsageGame).Call<AndroidJavaObject> ("build");
            }
        } catch (System.Exception e) {
            Debug.LogWarning ("[Haptics] unavailable: " + e.Message);
            vibrator = null;
        }
    }

    static bool PhoneVibrates { get { if (!ready) Init (); return vibrator != null; } }

    static void Pulse (long ms, int amplitude) {
        if (!ready) Init ();
        if (vibrator == null) return;
        try {
            if (sdk >= 26) {
                var effect = effectClass.CallStatic<AndroidJavaObject> ("createOneShot", ms, amplitudeControl ? amplitude : -1);   // -1 = default strength
                if (attributes != null) vibrator.Call ("vibrate", effect, attributes);
                else vibrator.Call ("vibrate", effect);
                effect.Dispose ();
            } else {
                vibrator.Call ("vibrate", ms);
            }
        } catch (System.Exception e) {
            Debug.LogWarning ("[Haptics] " + e.Message);
        }
    }
#elif UNITY_WEBGL && !UNITY_EDITOR
    // Android browsers: navigator.vibrate, at full strength (the web has no amplitude).
    [System.Runtime.InteropServices.DllImport ("__Internal")] static extern int QubWeb_PhoneVibrates ();
    [System.Runtime.InteropServices.DllImport ("__Internal")] static extern void QubWeb_Vibrate (int ms);
    static int phone = -1;
    static bool PhoneVibrates { get { if (phone < 0) phone = QubWeb_PhoneVibrates (); return phone == 1; } }
    static void Pulse (long ms, int amplitude) { if (PhoneVibrates) QubWeb_Vibrate ((int)ms); }
#else
    static bool PhoneVibrates { get { return false; } }
    static void Pulse (long ms, int amplitude) { }
#endif
}
