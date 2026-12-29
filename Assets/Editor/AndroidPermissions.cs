using System.IO;
using UnityEditor.Android;

// Adds permissions the game needs that Unity can't infer from the code. VIBRATE used to be added
// automatically because of Handheld.Vibrate; Haptics calls Android's vibrator directly instead.
class AndroidPermissions : IPostGenerateGradleAndroidProject {
    public int callbackOrder { get { return 0; } }

    static readonly string[] Needed = { "android.permission.VIBRATE" };

    public void OnPostGenerateGradleAndroidProject (string unityLibraryPath) {
        string manifest = Path.Combine (unityLibraryPath, "src", "main", "AndroidManifest.xml");
        string xml = File.ReadAllText (manifest);
        foreach (string p in Needed) {
            if (xml.Contains ("\"" + p + "\"")) continue;
            int at = xml.IndexOf ("<application");
            xml = xml.Insert (at, "<uses-permission android:name=\"" + p + "\" />\n  ");
        }
        File.WriteAllText (manifest, xml);
    }
}
