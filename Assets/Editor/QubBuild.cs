// Command-line builds for QUB3D.
// Android: unity build --target Android --execute-method QubBuild.BuildAndroid --output Builds/QUB3D.apk
// Mac:     unity build --target StandaloneOSX --execute-method QubBuild.BuildMac --output Builds/Mac/QUB3D.app
// Windows: unity build --target StandaloneWindows64 --execute-method QubBuild.BuildWindows --output Builds/Windows/QUB3D.exe
// Linux:   unity build --target StandaloneLinux64 --execute-method QubBuild.BuildLinux --output Builds/Linux/QUB3D.x86_64
// Web:     unity build --target WebGL --execute-method QubBuild.BuildWeb --output Builds/Web
// (build-mac.sh, build-desktop.sh and build-web.sh wrap these.)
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
        KeepAdbAlive.Apply();

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        var android = UnityEditor.Build.NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.Android.forceInternetPermission = true;   // the global leaderboard
        AppIdentity.Apply();
        MacPlugin();
        InputAxes.Apply();
        AudioConfig.Apply();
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
        ScoreKey.Write();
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
            ScoreKey.Remove();
        }

        Debug.Log($"[QubBuild] Result: {report.summary.result}, size {report.summary.totalSize} bytes, errors {report.summary.totalErrors}");
        if (report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // A universal (Apple silicon + Intel) Mac app, Mono. Opens in a resizable window; the green
    // button or the system shortcut makes it full screen.
    // The Mac plugin (Native/macOS) belongs in the Mac player only.
    static void MacPlugin()
    {
        const string path = "Assets/Plugins/macOS/QubMac.bundle";
        AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as PluginImporter;
        if (imp == null) { Debug.LogWarning("[QubBuild] " + path + " missing: run Native/macOS/build.sh"); return; }
        imp.SetCompatibleWithAnyPlatform(false);
        imp.SetCompatibleWithEditor(false);
        imp.SetCompatibleWithPlatform(BuildTarget.Android, false);
        imp.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, false);
        imp.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
        imp.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
        imp.SetPlatformData(BuildTarget.StandaloneOSX, "CPU", "AnyCPU");
        imp.SaveAndReimport();
    }

    public static void BuildMac()
    {
        string output = GetArg("-buildOutput") ?? "Builds/Mac/QUB3D.app";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX);

        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
        PlayerSettings.macRetinaSupport = true;
        PlayerSettings.macOS.buildNumber = AppIdentity.VersionCode.ToString();
        PlayerSettings.macOS.applicationCategoryType = "public.app-category.puzzle-games";
        BuildDesktop(output, BuildTarget.StandaloneOSX);
    }

    public static void BuildWindows()
    {
        string output = GetArg("-buildOutput") ?? "Builds/Windows/QUB3D.exe";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        BuildDesktop(output, BuildTarget.StandaloneWindows64);
    }

    public static void BuildLinux()
    {
        string output = GetArg("-buildOutput") ?? "Builds/Linux/QUB3D.x86_64";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64);
        BuildDesktop(output, BuildTarget.StandaloneLinux64);
    }

    // The web player: a page filling the browser window (Assets/WebGLTemplates/QUB3D), gzipped files
    // the server sends as they are (see Web/nginx-qub3d.conf), cached by the browser between visits.
    public static void BuildWeb()
    {
        string output = GetArg("-buildOutput") ?? "Builds/Web";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        PlayerSettings.WebGL.template = "PROJECT:QUB3D";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.showDiagnostics = false;
        PlayerSettings.runInBackground = false;
        AppIdentity.Apply();
        MacPlugin();
        InputAxes.Apply();
        AudioConfig.Apply();
        if (!GameAudioBankBuilder.Refresh() || !OutlineMaterialBuilder.Refresh()) { EditorApplication.Exit(1); return; }
        Build(output, BuildTarget.WebGL);
    }

    // What every desktop build shares: Mono, a resizable 1280x800 window, paused when in the background.
    static void BuildDesktop(string output, BuildTarget target)
    {
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 800;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = false;
        AppIdentity.Apply();
        MacPlugin();
        InputAxes.Apply();
        AudioConfig.Apply();
        if (!GameAudioBankBuilder.Refresh() || !OutlineMaterialBuilder.Refresh()) { EditorApplication.Exit(1); return; }
        Build(output, target);
    }

    static void Build(string output, BuildTarget target)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = FallbackScenes;
        var lighting = Directory.GetFiles("Assets/Scenes", "LightingData.asset", SearchOption.AllDirectories)
                                .Concat(Directory.GetFiles("Assets/Scenes", "ReflectionProbe-*.exr", SearchOption.AllDirectories))
                                .ToDictionary(p => p, File.ReadAllBytes);
        BuildReport report;
        // QUB3D_DEBUG=1: a test build that reads testing options from the page address (web), and
        // never gets the score key, so it can't post to the global board.
        bool debug = Environment.GetEnvironmentVariable("QUB3D_DEBUG") == "1";
        if (!debug) ScoreKey.Write();
        try
        {
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                { scenes = scenes, locationPathName = output, target = target, options = BuildOptions.None,
                  extraScriptingDefines = debug ? new[] { "QUB_DEBUG" } : null });
        }
        finally
        {
            ScoreKey.Remove();
            foreach (var kv in lighting)
                if (!File.ReadAllBytes(kv.Key).SequenceEqual(kv.Value)) File.WriteAllBytes(kv.Key, kv.Value);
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
