// Dev helper: renders the game board from the 3D camera to PNGs (original FOV and CameraFit FOV),
// so visual changes can be checked without a device build.
// Usage: unity run . -- -executeMethod RenderCheck.Run -renderOut <dir>
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RenderCheck
{
    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int ai = Array.IndexOf(args, "-renderOut");
        string outDir = ai >= 0 ? args[ai + 1] : "Logs";

        EditorSceneManager.OpenScene("Assets/Scenes/Game_Scene.unity", OpenSceneMode.Single);
        var game = UnityEngine.Object.FindFirstObjectByType<Game>();
        var cam = Resources.FindObjectsOfTypeAll<Camera>().First(c => c.name == "Potrait 3D Camera" && c.gameObject.scene.IsValid());
        cam.gameObject.SetActive(true);

        // Build the board the same way Game.GenerateMap does (without starting gameplay).
        var gridTex = typeof(Game).GetMethod("GridTexture", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var rnd = new System.Random(1);
        for (int y = 0; y < game.mapSize.y; y++)
            for (int x = 0; x < game.mapSize.x; x++)
            {
                var pos = new Vector3(-game.mapSize.x / 2 + 0.5f + x, 0, -game.mapSize.y / 2 + 0.5f + y);
                var t = (Transform)UnityEngine.Object.Instantiate(game.tile, pos, Quaternion.Euler(Vector3.right * 90));
                var r = t.GetComponent<Renderer>();
                if (gridTex != null) r.material.mainTexture = (Texture)gridTex.Invoke(null, null);
                r.material.color = game.colorStart;
                if (y < 3) t.GetChild(rnd.Next(0, 4)).gameObject.SetActive(true);   // a few cubes for scale
            }

        var tiles = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("3D Tile")).ToArray();
        Debug.Log($"[RenderCheck] tiles={tiles.Length} quadNormal(world)={tiles[0].transform.rotation * Vector3.back} camForward={cam.transform.forward} bounds={tiles[0].bounds} enabled={tiles[0].enabled} shadowMode={tiles[0].shadowCastingMode}");
        var m0 = tiles[0].sharedMaterial; Debug.Log($"[RenderCheck] std metallic={m0.GetFloat("_Metallic")} gloss={m0.GetFloat("_Glossiness")} emission={m0.GetColor("_EmissionColor")} color={m0.color} sun={RenderSettings.sun} skybox={RenderSettings.skybox}");
        foreach (var (label, fov) in new[] { ("std_nometal", 88f), ("uidefault", 88f), ("legacydiffuse", 88f) })
        {
            if (label == "std_nometal") foreach (var m in tiles) { m.material.SetFloat("_Metallic", 0); m.material.SetFloat("_Glossiness", 0); m.material.DisableKeyword("_EMISSION"); }
            if (label == "uidefault") foreach (var m in tiles) m.material.shader = Shader.Find("UI/Default");
            if (label == "legacydiffuse") foreach (var m in tiles) m.material.shader = Shader.Find("Legacy Shaders/Diffuse");
            cam.fieldOfView = fov;
            var rt = new RenderTexture(540, 1196, 24);
            cam.targetTexture = rt;
            cam.aspect = 540f / 1196f;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"render_{label}.png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
        }
        var mat = game.tile.GetComponent<Renderer>().sharedMaterial;
        Debug.Log($"[RenderCheck] done. tile material keywords: {string.Join(" ", mat.shaderKeywords)} mode={(mat.HasProperty("_Mode") ? mat.GetFloat("_Mode") : -1)} " +
                  $"light={RenderSettings.sun?.intensity} ambientMode={RenderSettings.ambientMode} ambient={RenderSettings.ambientLight} cullingMask={cam.cullingMask} tileLayer={game.tile.gameObject.layer}");
    }
}
