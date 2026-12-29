// Command-line Android build for QUB3D.
// Usage: unity build --target Android --execute-method QubBuild.BuildAndroid --output Builds/QUB3D.apk
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class QubBuild
{
    static readonly string[] FallbackScenes =
    {
        "Assets/Scenes/Persistance.unity",
        "Assets/Scenes/Main_Menu.unity",
        "Assets/Scenes/Game_Scene.unity",
    };

    public static void BuildAndroid()
    {
        string output = GetArg("-buildOutput") ?? "Builds/QUB3D.apk";

        // Unity normally kills any adb server it didn't start (and its own on exit), which drops the
        // phone's wireless debugging connection after every build. Leave the user's adb alone.
        EditorPrefs.SetBool("AndroidADBKillExternalInstance", false);
        EditorPrefs.SetBool("AndroidADBKillServerOnExit", false);

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        var android = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        // The bundled user.keystore is the original author's release key (password unknown);
        // sign with Unity's debug key so the APK can be sideloaded.
        PlayerSettings.Android.useCustomKeystore = false;
        EditorUserBuildSettings.buildAppBundle = false;

        if (!GameAudioBankBuilder.Refresh() || !OutlineMaterialBuilder.Refresh()) { EditorApplication.Exit(1); return; }

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = FallbackScenes;
        Debug.Log("[QubBuild] Scenes: " + string.Join(", ", scenes));
        Debug.Log("[QubBuild] Bundle id: " + PlayerSettings.GetApplicationIdentifier(android) +
                  ", minSdk: " + PlayerSettings.Android.minSdkVersion +
                  ", targetSdk: " + PlayerSettings.Android.targetSdkVersion);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });

        Debug.Log($"[QubBuild] Result: {report.summary.result}, size {report.summary.totalSize} bytes, errors {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
