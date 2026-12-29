using UnityEditor;
using UnityEngine;

// Creates Assets/Resources/OutlineGlow.mat (used by SquareOutline) so its shader is included in builds.
public static class OutlineMaterialBuilder
{
    const string Path = "Assets/Resources/OutlineGlow.mat";

    public static bool Refresh()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(Path) != null) return true;
        var shader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
        if (shader == null) { Debug.LogError("[OutlineMaterial] no suitable shader found"); return false; }
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var mat = new Material(shader);
        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));  // neutral (shader doubles it)
        AssetDatabase.CreateAsset(mat, Path);
        AssetDatabase.SaveAssets();
        Debug.Log("[OutlineMaterial] created with " + shader.name);
        return true;
    }
}
