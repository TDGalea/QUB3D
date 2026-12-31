using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Makes the Android build at home on TVs (Fire TV, Android TV) as well as phones:
//  - Runs QubActivity (Assets/Plugins/Android) instead of Unity's activity, for remote media keys
//    and the phone / tablet / TV check. An activity-alias keeps the old launcher name, so home-screen
//    shortcuts made before this change still work.
//  - Lists the game on the TV home screen (LEANBACK_LAUNCHER) with a 320x180 banner.
//  - Lets the activity rotate; QubActivity and GameController then keep phones portrait.
class AndroidTv : IPostGenerateGradleAndroidProject {
    public int callbackOrder { get { return 1; } }

    const string UnityActivity = "com.unity3d.player.UnityPlayerActivity";
    const string OurActivity = "uk.co.tdgalea.qub3d.QubActivity";
    const string BannerSource = "Assets/Textures/App Icon/tv_banner.png";

    public void OnPostGenerateGradleAndroidProject (string unityLibraryPath) {
        string manifest = Path.Combine (unityLibraryPath, "src", "main", "AndroidManifest.xml");
        string xml = File.ReadAllText (manifest);
        if (xml.Contains (OurActivity)) return;

        // Our activity, without Unity's launcher intent (that moves to the alias).
        int filter = xml.IndexOf ("<intent-filter>");
        int filterEnd = xml.IndexOf ("</intent-filter>", filter) + "</intent-filter>".Length;
        if (filter < 0) throw new System.Exception ("[AndroidTv] no launcher intent-filter in " + manifest);
        xml = xml.Remove (filter, filterEnd - filter);
        xml = xml.Replace ("android:name=\"" + UnityActivity + "\"", "android:name=\"" + OurActivity + "\"");

        // Any orientation in the manifest: the activity picks per device at start-up.
        xml = System.Text.RegularExpressions.Regex.Replace (xml, "android:screenOrientation=\"[a-zA-Z]+\"", "android:screenOrientation=\"fullUser\"");
        xml = xml.Replace ("@string/FreeformWindowOrientation_portrait", "@string/FreeformWindowOrientation_landscape");

        string alias =
            "\n    <activity-alias android:name=\"" + UnityActivity + "\" android:targetActivity=\"" + OurActivity + "\" android:exported=\"true\">\n" +
            "      <intent-filter>\n" +
            "        <action android:name=\"android.intent.action.MAIN\" />\n" +
            "        <category android:name=\"android.intent.category.LAUNCHER\" />\n" +
            "        <category android:name=\"android.intent.category.LEANBACK_LAUNCHER\" />\n" +
            "      </intent-filter>\n" +
            "    </activity-alias>";
        int actEnd = xml.IndexOf ("</activity>") + "</activity>".Length;
        xml = xml.Insert (actEnd, alias);

        // TV home screen: leanback is optional (phones install it too), plus the banner.
        int app = xml.IndexOf ("<application");
        xml = xml.Insert (app, "<uses-feature android:name=\"android.software.leanback\" android:required=\"false\" />\n  ");
        xml = xml.Replace ("<application ", "<application android:banner=\"@drawable/app_banner\" ");
        File.WriteAllText (manifest, xml);

        string drawable = Path.Combine (unityLibraryPath, "src", "main", "res", "drawable");
        Directory.CreateDirectory (drawable);
        File.Copy (BannerSource, Path.Combine (drawable, "app_banner.png"), true);
        Debug.Log ("[AndroidTv] activity, alias, leanback and banner added");
    }
}
