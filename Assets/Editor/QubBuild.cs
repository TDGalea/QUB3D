// Command-line Android build for QUB3D.
// Usage: unity build --target Android --execute-method QubBuild.BuildAndroid --output Builds/QUB3D.apk
using System;
using System.IO;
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
        EditorUserBuildSettings.buildAppBundle = false;
        AppIdentity.Apply();
        if (!ConfigureSigning()) { EditorApplication.Exit(1); return; }

        if (!GameAudioBankBuilder.Refresh() || !OutlineMaterialBuilder.Refresh()) { EditorApplication.Exit(1); return; }

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = FallbackScenes;
        Debug.Log("[QubBuild] Scenes: " + string.Join(", ", scenes));
        Debug.Log("[QubBuild] Bundle id: " + PlayerSettings.GetApplicationIdentifier(android) +
                  ", minSdk: " + PlayerSettings.Android.minSdkVersion +
                  ", targetSdk: " + PlayerSettings.Android.targetSdkVersion);

        // The build re-saves a few baked lighting values with no visible change; put the files back
        // afterwards so builds don't leave them modified in git.
        var lighting = Directory.GetFiles("Assets/Scenes", "LightingData.asset", SearchOption.AllDirectories)
                                .ToDictionary(p => p, File.ReadAllBytes);
        BuildReport report;
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
        }
        finally
        {
            foreach (var kv in lighting)
                if (!File.ReadAllBytes(kv.Key).SequenceEqual(kv.Value)) File.WriteAllBytes(kv.Key, kv.Value);
            PlayerSettings.Android.useCustomKeystore = false;   // don't save the keystore path into ProjectSettings
            PlayerSettings.Android.keystoreName = "";
            PlayerSettings.Android.keyaliasName = "";
        }

        Debug.Log($"[QubBuild] Result: {report.summary.result}, size {report.summary.totalSize} bytes, errors {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // Release builds are signed with your own key when QUB3D_KEYSTORE and QUB3D_KEYSTORE_PASS are set
    // (build-release.sh sets them from the macOS Keychain); otherwise with Unity's debug key.
    // The key must never change between releases, or phones refuse to update over the old version.
    static bool ConfigureSigning()
    {
        string ks = Environment.GetEnvironmentVariable("QUB3D_KEYSTORE");
        string pass = Environment.GetEnvironmentVariable("QUB3D_KEYSTORE_PASS");
        if (string.IsNullOrEmpty(ks))
        {
            PlayerSettings.Android.useCustomKeystore = false;
            Debug.Log("[QubBuild] Signing: debug key");
            return true;
        }
        if (!File.Exists(ks) || string.IsNullOrEmpty(pass))
        {
            Debug.LogError("[QubBuild] QUB3D_KEYSTORE set but the file or QUB3D_KEYSTORE_PASS is missing");
            return false;
        }
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = ks;
        PlayerSettings.Android.keystorePass = pass;
        PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("QUB3D_KEY_ALIAS") ?? "qub3d";
        PlayerSettings.Android.keyaliasPass = pass;
        Debug.Log("[QubBuild] Signing: release key " + ks);
        return true;
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
