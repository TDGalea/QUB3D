using UnityEngine;

// A soft glowing frame drawn flat over the top faces of a 2x2 square of cubes.
// Fades in quickly when created; FadeOut() fades it away and destroys it.
public class SquareOutline : MonoBehaviour
{
    public static Color GlowColour = new Color (1f, 0.92f, 0.65f);   // warm white (fallback)
    const float HaloWidth = 0.55f, CoreWidth = 0.1f, Margin = 0.06f, FadeInTime = 0.08f;

    static Material material;
    static Texture2D softTex;

    LineRenderer halo, core;
    Color haloColour = GlowColour, coreColour = GlowColour;
    float alpha, fadeFrom = -1f, fadeTime, fadeStart, bornAt;

    // bounds: combined renderer bounds of the four cubes.
    // colour: the cubes' colour. The halo glows in it; the thin core line is a lighter tint so it
    // still reads against cubes of the same colour.
    public static SquareOutline Create (Bounds bounds, Color colour) {
        var go = new GameObject ("2x2 Outline");
        var o = go.AddComponent<SquareOutline> ();
        o.haloColour = colour;
        o.coreColour = Color.Lerp (colour, Color.white, 0.45f);
        float y = bounds.max.y + 0.01f;
        float x0 = bounds.min.x - Margin, x1 = bounds.max.x + Margin;
        float z0 = bounds.min.z - Margin, z1 = bounds.max.z + Margin;
        Vector3[] corners = {
            new Vector3 (x0, y, z0), new Vector3 (x0, y, z1), new Vector3 (x1, y, z1), new Vector3 (x1, y, z0)
        };
        o.halo = o.NewLine ("Halo", corners, HaloWidth, 0);
        o.core = o.NewLine ("Core", corners, CoreWidth, 1);
        o.bornAt = Time.time;
        o.Apply (0f);
        return o;
    }

    LineRenderer NewLine (string name, Vector3[] corners, float width, int order) {
        var child = new GameObject (name);
        child.transform.SetParent (transform, false);
        child.transform.rotation = Quaternion.Euler (90f, 0f, 0f);   // lie flat on the board, facing up
        var lr = child.AddComponent<LineRenderer> ();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = corners.Length;
        lr.SetPositions (corners);
        lr.alignment = LineAlignment.TransformZ;
        lr.widthMultiplier = width;
        lr.numCornerVertices = 4;
        lr.textureMode = LineTextureMode.Stretch;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = Material ();
        lr.sortingOrder = order;
        return lr;
    }

    public void FadeOut (float time) {
        fadeFrom = alpha;
        fadeTime = Mathf.Max (0.01f, time);
        fadeStart = Time.time;
    }

    void Update () {
        if (fadeFrom >= 0f) {
            float t = (Time.time - fadeStart) / fadeTime;
            Apply (Mathf.Lerp (fadeFrom, 0f, t));
            if (t >= 1f) Destroy (gameObject);
        } else {
            Apply (Mathf.Clamp01 ((Time.time - bornAt) / FadeInTime));
        }
    }

    public void Apply (float a) {   // public for editor render checks
        alpha = a;
        SetColour (halo, haloColour, a);
        SetColour (core, coreColour, a);
    }

    static void SetColour (LineRenderer lr, Color c, float a) {
        c.a = a;
        lr.startColor = c; lr.endColor = c;
    }

    // Additive particle material from Resources (generated at build time so the shader ships),
    // with a soft across-the-line falloff texture so the halo glows rather than looking like a bar.
    static Material Material () {
        if (material != null) return material;
        var src = Resources.Load<Material> ("OutlineGlow");
        material = src != null ? new Material (src) : new Material (Shader.Find ("Sprites/Default"));
        if (softTex == null) {
            const int h = 64;
            softTex = new Texture2D (4, h, TextureFormat.RGBA32, false);
            var px = new Color32[4 * h];
            for (int y = 0; y < h; y++) {
                float d = Mathf.Abs ((y + 0.5f) / h * 2f - 1f);        // 0 at the centre line, 1 at the edge
                byte v = (byte)(255 * Mathf.Pow (1f - d, 1.6f));
                for (int x = 0; x < 4; x++) px [y * 4 + x] = new Color32 (255, 255, 255, v);
            }
            softTex.SetPixels32 (px);
            softTex.wrapMode = TextureWrapMode.Clamp;
            softTex.Apply ();
        }
        material.mainTexture = softTex;
        return material;
    }
}
