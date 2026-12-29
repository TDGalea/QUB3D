using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Dev helper: lists every AudioClip reference in build scenes and prefabs.
// Run: unity run . -- -executeMethod AudioUsage.Dump -dumpOut <file>
public static class AudioUsage
{
    public static void Dump()
    {
        string outPath = "audio_usage.txt";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-dumpOut") outPath = args[i + 1];

        var sb = new StringBuilder();
        foreach (var s in EditorBuildSettings.scenes)
        {
            var scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var c in root.GetComponentsInChildren<Component>(true))
                    Report(sb, s.path, c);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            foreach (var c in go.GetComponentsInChildren<Component>(true)) Report(sb, p, c);
        }
        File.WriteAllText(outPath, sb.ToString());
        EditorApplication.Exit(0);
    }

    static void Report(StringBuilder sb, string where, Component c)
    {
        if (c == null) return;
        var so = new SerializedObject(c);
        var it = so.GetIterator();
        while (it.Next(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
            var clip = it.objectReferenceValue as AudioClip;
            if (clip == null) continue;
            string extra = "";
            var src = c as AudioSource;
            if (src != null) extra = " playOnAwake=" + src.playOnAwake + " loop=" + src.loop;
            sb.AppendLine(AssetDatabase.GetAssetPath(clip) + "\t" + where + "\t" + Path(c.transform) + "\t" + c.GetType().Name + "." + it.propertyPath + extra);
        }
    }

    static string Path(Transform t) { return t.parent == null ? t.name : Path(t.parent) + "/" + t.name; }
}
