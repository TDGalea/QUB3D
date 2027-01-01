using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// The app's name, package id and version. Applied by QubBuild on every build so ProjectSettings
// (a binary file) can't drift; change them here.
public static class AppIdentity {
    public const string Company = "TDGalea";
    public const string Product = "QUB3D";
    public const string PackageId = "uk.co.tdgalea.qub3d";
    public const string Version = "1.2";      // shown to players
    public const int VersionCode = 3;         // must go up by at least 1 for every release

    public static void Apply () {
        Debug.Log ("[AppIdentity] was: " + PlayerSettings.companyName + " / " + PlayerSettings.productName + " / " +
                   PlayerSettings.GetApplicationIdentifier (NamedBuildTarget.Android) + " / " + PlayerSettings.bundleVersion +
                   " (" + PlayerSettings.Android.bundleVersionCode + ")");
        PlayerSettings.companyName = Company;
        PlayerSettings.productName = Product;
        foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone, NamedBuildTarget.tvOS })
            PlayerSettings.SetApplicationIdentifier (t, PackageId);
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.Android.bundleVersionCode = VersionCode;
        // Any orientation allowed; DeviceShape (and QubActivity on Android) keep phones portrait.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = true;
        AssetDatabase.SaveAssets ();
    }
}
