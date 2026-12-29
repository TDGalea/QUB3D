using UnityEditor;
using UnityEngine;

// Audio output settings, applied by QubBuild on every build (ProjectSettings is a binary file).
// The project used the system default, which Unity ran at 24 kHz on Android (losing everything
// above 12 kHz) with "best performance" buffers (~85 ms from trigger to speaker).
public static class AudioConfig {
    public const int SampleRate = 48000;
    public const int DspBufferSize = 256;      // "Best latency"; 512 = "Good latency" if a phone crackles

    public static void Apply () {
        var so = new SerializedObject (AssetDatabase.LoadAllAssetsAtPath ("ProjectSettings/AudioManager.asset") [0]);
        so.FindProperty ("m_SampleRate").intValue = SampleRate;
        so.FindProperty ("m_DSPBufferSize").intValue = DspBufferSize;
        SerializedProperty req = so.FindProperty ("m_RequestedDSPBufferSize");
        if (req != null) req.intValue = DspBufferSize;
        so.ApplyModifiedPropertiesWithoutUndo ();
        Debug.Log ("[AudioConfig] " + SampleRate + " Hz, DSP buffer " + DspBufferSize +
                   (req != null ? " (requested " + req.intValue + ")" : ""));
    }
}
