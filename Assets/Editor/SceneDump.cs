// Dev helper: dumps a scene's hierarchy (transforms, cameras, canvases, UI rects, components) to text.
// Usage: unity run . -- -executeMethod SceneDump.Dump -scenePath Assets/Scenes/Game_Scene.unity -dumpOut <file>
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class SceneDump
{
    public static void Dump()
    {
        var args = Environment.GetCommandLineArgs();
        string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        string scenePath = Arg("-scenePath") ?? "Assets/Scenes/Game_Scene.unity";
        string outPath = Arg("-dumpOut") ?? "Logs/scenedump.txt";

        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine($"Scene: {scenePath}  PlayerSettings default orientation: {PlayerSettings.defaultInterfaceOrientation}");
        foreach (var root in scene.GetRootGameObjects())
            DumpGO(root.transform, 0, sb);
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[SceneDump] wrote " + outPath);
    }

    public static void DumpPrefab()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-prefabPath");
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(args[i + 1]);
        var sb = new StringBuilder();
        DumpGO(go.transform, 0, sb);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m) sb.AppendLine($"MAT {r.name}: {m.name} shader={m.shader.name} color={(m.HasProperty("_Color") ? m.color.ToString() : "-")} tex={(m.mainTexture ? m.mainTexture.name : "none")} renderQueue={m.renderQueue}");
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            sb.AppendLine($"MESH {mf.name}: {(mf.sharedMesh ? mf.sharedMesh.name + " bounds=" + mf.sharedMesh.bounds : "none")}");
        Debug.Log("[PrefabDump]\n" + sb);
    }

    // Runs CameraFit's search on both game cameras at several phone aspect ratios and logs the result.
    public static void CheckCameraFit()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Game_Scene.unity", OpenSceneMode.Single);
        var fit = typeof(CameraFit).GetMethod("Fit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var awake = typeof(CameraFit).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        foreach (var name in new[] { "Potrait 3D Camera", "Potrait 2D Camera " })
        {
            var cam = Resources.FindObjectsOfTypeAll<Camera>().First(c => c.name == name && c.gameObject.scene.IsValid());
            var cf = cam.gameObject.AddComponent<CameraFit>();
            awake.Invoke(cf, null);
            foreach (var (label, aspect) in new[] { ("16:9", 9f / 16), ("18:9", 9f / 18), ("19.5:9", 9f / 19.5f), ("20:9", 9f / 20), ("21:9", 9f / 21) })
            {
                cam.aspect = aspect;
                fit.Invoke(cf, null);
                Debug.Log($"[FitCheck] {name.Trim()} {label}: fov {cam.fieldOfView:F1} orthoSize {cam.orthographicSize:F2}");
            }
        }
    }

    static void DumpGO(Transform t, int depth, StringBuilder sb)
    {
        string ind = new string(' ', depth * 2);
        var go = t.gameObject;
        sb.Append($"{ind}- \"{go.name}\" active={go.activeSelf}");
        if (t is RectTransform rt)
            sb.Append($" rect[anchMin={rt.anchorMin} anchMax={rt.anchorMax} pivot={rt.pivot} pos={rt.anchoredPosition} size={rt.sizeDelta}]");
        else
            sb.Append($" pos={t.localPosition} rot={t.localEulerAngles} scale={t.localScale}");
        sb.AppendLine();

        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null) { sb.AppendLine($"{ind}    * <missing script>"); continue; }
            if (c is Transform) continue;
            sb.Append($"{ind}    * {c.GetType().Name}");
            switch (c)
            {
                case Camera cam:
                    sb.Append($" ortho={cam.orthographic} size={cam.orthographicSize} fov={cam.fieldOfView} rect={cam.rect} worldPos={cam.transform.position} worldRot={cam.transform.eulerAngles}");
                    break;
                case Canvas cv:
                    sb.Append($" mode={cv.renderMode} cam={(cv.worldCamera ? cv.worldCamera.name : "none")}");
                    break;
                case CanvasScaler cs:
                    sb.Append($" scaleMode={cs.uiScaleMode} ref={cs.referenceResolution} match={cs.matchWidthOrHeight} screenMatch={cs.screenMatchMode}");
                    break;
                case Button b:
                    sb.Append(" onClick=[" + string.Join(", ", Enumerable.Range(0, b.onClick.GetPersistentEventCount())
                        .Select(i => $"{(b.onClick.GetPersistentTarget(i) ? b.onClick.GetPersistentTarget(i).name : "null")}.{b.onClick.GetPersistentMethodName(i)}")) + "]");
                    break;
                case UnityEngine.EventSystems.EventTrigger et:
                    foreach (var e in et.triggers)
                        sb.Append($" {e.eventID}=[" + string.Join(", ", Enumerable.Range(0, e.callback.GetPersistentEventCount())
                            .Select(i => $"{(e.callback.GetPersistentTarget(i) ? e.callback.GetPersistentTarget(i).name : "null")}.{e.callback.GetPersistentMethodName(i)}")) + "]");
                    break;
                case Graphic gr:
                    sb.Append($" color={gr.color} raycastTarget={gr.raycastTarget}");
                    if (gr is Image im) sb.Append($" sprite={(im.sprite ? AssetDatabase.GetAssetPath(im.sprite) + ":" + im.sprite.name : "none")} type={im.type}");
                    if (gr is Text tx) sb.Append($" text=\"{tx.text}\"");
                    break;
                case Renderer r:
                    sb.Append(" materials=[" + string.Join(", ", r.sharedMaterials.Select(m => m ? $"{m.name}({m.shader.name})" : "null")) + "]");
                    break;
                case Game g:
                    sb.Append($" tile={(g.tile ? AssetDatabase.GetAssetPath(g.tile) : "none")} colorStart={g.colorStart} colorEnd={g.colorEnd} duration={g.duration}");
                    sb.Append($" mapSize={g.mapSize} outline={g.outlinePercent}");
                    break;
            }
            sb.AppendLine();
        }
        foreach (Transform child in t) DumpGO(child, depth + 1, sb);
    }
}
