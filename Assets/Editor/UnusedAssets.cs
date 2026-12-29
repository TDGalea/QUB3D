using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Lists assets under Assets/ that nothing in the build depends on (scenes, Resources, icons).
// NOT reliable on its own: it missed that the tile prefab's cubes use "Miss assets/Non Rounded Cube.fbx"
// (old binary assets don't always report their references). Test a build on a device before deleting.
public static class UnusedAssets {
    public static void Report () {
        var roots = new List<string> ();
        roots.AddRange (EditorBuildSettings.scenes.Where (s => s.enabled).Select (s => s.path));
        roots.AddRange (AssetDatabase.GetAllAssetPaths ().Where (p => p.Contains ("/Resources/")));
        foreach (var t in new[] { UnityEditor.Build.NamedBuildTarget.Unknown, UnityEditor.Build.NamedBuildTarget.Android })
            foreach (var icon in PlayerSettings.GetIcons (t, IconKind.Any))
                if (icon != null) roots.Add (AssetDatabase.GetAssetPath (icon));
        var used = new HashSet<string> (AssetDatabase.GetDependencies (roots.ToArray (), true));
        var lines = new List<string> { "BUILD SCENES: " + string.Join (", ", EditorBuildSettings.scenes.Select (s => s.path + (s.enabled ? "" : " (off)"))) };
        foreach (var p in AssetDatabase.GetAllAssetPaths ().Where (p => p.StartsWith ("Assets/") && !AssetDatabase.IsValidFolder (p)).OrderBy (p => p)) {
            if (used.Contains (p) || p.Contains ("/Editor/")) continue;
            long size = File.Exists (p) ? new FileInfo (p).Length : 0;
            lines.Add (string.Format ("{0,10}  {1}", size, p));
        }
        File.WriteAllLines ("Logs/unused-assets.txt", lines);
        Debug.Log ("[UnusedAssets] " + (lines.Count - 1) + " unused");
    }
}
