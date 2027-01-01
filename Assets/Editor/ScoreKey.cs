using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// The global leaderboard's signing key goes into official builds only: written to
// Assets/Resources/ScoreKey.txt just before a build, from QUB3D_SCORES_KEY or ~/Keys/qub3d-scores.key,
// and removed straight after (it's also in .gitignore). Without the key a build still shows the
// global board but doesn't submit to it.
public static class ScoreKey
{
    const string Asset = "Assets/Resources/ScoreKey.txt";

    public static void Write()
    {
        string path = Environment.GetEnvironmentVariable("QUB3D_SCORES_KEY");
        if (string.IsNullOrEmpty(path))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Keys", "qub3d-scores.key");
        if (!File.Exists(path)) { Debug.LogWarning("[QubBuild] No leaderboard key at " + path + ": this build won't submit scores"); return; }
        File.WriteAllText(Asset, File.ReadAllText(path).Trim());
        AssetDatabase.ImportAsset(Asset);
        Debug.Log("[QubBuild] Leaderboard key included");
    }

    public static void Remove()
    {
        if (File.Exists(Asset)) AssetDatabase.DeleteAsset(Asset);
    }
}
