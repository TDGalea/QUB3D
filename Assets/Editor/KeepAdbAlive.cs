using UnityEditor;

// Unity stops adb when the editor exits (and kills adb servers it didn't start), which drops the
// phone's wireless debugging connection. The setting doesn't stick (Unity saves it back on exit), so
// it's switched off every time the editor loads and again as it quits, builds and helper runs alike.
[InitializeOnLoad]
static class KeepAdbAlive {
    static KeepAdbAlive () {
        Apply ();
        EditorApplication.quitting += Apply;
    }

    public static void Apply () {
        EditorPrefs.SetBool ("AndroidADBKillExternalInstance", false);
        EditorPrefs.SetBool ("AndroidADBKillServerOnExit", false);
    }
}
