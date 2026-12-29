// Dev helper: renders the board with a 2x2 square + its glowing outline from both game cameras.
// Usage: unity run . -- -executeMethod OutlineCheck.Run -renderOut <dir>
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class OutlineCheck
{
    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int ai = Array.IndexOf(args, "-renderOut");
        string outDir = ai >= 0 ? args[ai + 1] : "Logs";

        EditorSceneManager.OpenScene("Assets/Scenes/Game_Scene.unity", OpenSceneMode.Single);
        var game = UnityEngine.Object.FindFirstObjectByType<Game>();
        var gridTex = typeof(Game).GetMethod("GridTexture", BindingFlags.NonPublic | BindingFlags.Static);
        var rnd = new System.Random(3);
        int[,] colours = new int[11, 7];
        for (int y = 0; y < 3; y++) for (int x = 0; x < 7; x++) colours[y, x] = rnd.Next(1, 5);
        colours[0, 2] = colours[0, 3] = colours[1, 2] = colours[1, 3] = 2; colours[2, 3] = 2;   // a 2x2 (+1) cluster

        game.cell.Clear();
        for (int y = 0; y < game.mapSize.y; y++)
            for (int x = 0; x < game.mapSize.x; x++)
            {
                var pos = new Vector3(-game.mapSize.x / 2 + 0.5f + x, 0, -game.mapSize.y / 2 + 0.5f + y);
                var t = (Transform)UnityEngine.Object.Instantiate(game.tile, pos, Quaternion.Euler(Vector3.right * 90));
                t.localScale = Vector3.one * (1 - game.outlinePercent);
                var r = t.GetComponent<Renderer>();
                r.material.mainTexture = (Texture)gridTex.Invoke(null, null);
                r.material.SetFloat("_Metallic", 0); r.material.SetFloat("_Glossiness", 0);
                r.material.color = game.colorStart;
                if (colours[y, x] > 0) t.GetChild(colours[y, x] - 1).gameObject.SetActive(true);
                game.cell.Add(t.gameObject);
            }

        // Simulate the just-landed case: top half of the square not drawn yet when bounds are measured.
        game.cellData = new int[20, 20];
        for (int y = 0; y < 11; y++) for (int x = 0; x < 7; x++) game.cellData[y, x] = colours[y, x];
        foreach (int idx in new[] { 1 * 7 + 2, 1 * 7 + 3 }) game.cell[idx].transform.GetChild(1).gameObject.SetActive(false);
        var bounds = (Bounds)typeof(Game).GetMethod("SquareBounds", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(game, new object[] { new Vector2Int(0, 2) });
        Debug.Log("[OutlineCheck] square bounds " + bounds);
        var colour = (Color)typeof(Game).GetMethod("CubeColour", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(game, new object[] { 2 });
        Debug.Log("[OutlineCheck] colour " + colour);
        foreach (int idx in new[] { 1 * 7 + 2, 1 * 7 + 3 }) game.cell[idx].transform.GetChild(1).gameObject.SetActive(true);
        var outline = SquareOutline.Create(bounds, colour);
        outline.Apply(1f);

        foreach (var cam in Resources.FindObjectsOfTypeAll<Camera>().Where(c => c.gameObject.scene.IsValid() && c.name.Contains("Camera")))
        {
            cam.gameObject.SetActive(true);
            var rt = new RenderTexture(540, 1196, 24);
            cam.targetTexture = rt; cam.aspect = 540f / 1196f;
            if (cam.orthographic) cam.orthographicSize = 8.02f; else cam.fieldOfView = 88f;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "outline_" + cam.name.Replace(" ", "_") + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Debug.Log("[OutlineCheck] rendered " + cam.name + " ortho=" + cam.orthographic);
        }
    }
}
