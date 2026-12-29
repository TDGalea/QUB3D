using UnityEngine;

// Widens the game camera on narrow/tall screens so the whole board stays on screen.
// The scene's cameras keep a fixed vertical view, so on tall phones (e.g. 20:9) the board's
// sides got cropped. This only ever widens the view (never zooms in past the original framing).
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    public Vector2 boardSize = new Vector2(7, 11);   // cells (x, z), board centred on the origin
    public float cubeHeight = 1f;                     // also fit the tops of cubes sitting on the board
    public float edgeMargin = 0.015f;                 // viewport fraction left clear at each side

    Camera cam;
    float baseFov, baseOrthoSize;
    int lastW, lastH;

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        baseOrthoSize = cam.orthographicSize;
    }

    void LateUpdate()
    {
        if (Screen.width == lastW && Screen.height == lastH) return;
        lastW = Screen.width;
        lastH = Screen.height;
        Fit();
    }

    void Fit()
    {
        if (cam.orthographic)
        {
            cam.orthographicSize = baseOrthoSize;
            float lo = baseOrthoSize, hi = baseOrthoSize * 4f;
            if (Fits()) return;
            for (int i = 0; i < 24; i++) { cam.orthographicSize = (lo + hi) / 2; if (Fits()) hi = cam.orthographicSize; else lo = cam.orthographicSize; }
            cam.orthographicSize = hi;
        }
        else
        {
            cam.fieldOfView = baseFov;
            float lo = baseFov, hi = 150f;
            if (Fits()) return;
            for (int i = 0; i < 24; i++) { cam.fieldOfView = (lo + hi) / 2; if (Fits()) hi = cam.fieldOfView; else lo = cam.fieldOfView; }
            cam.fieldOfView = hi;
        }
    }

    // True if every board corner (at floor and cube-top height) is inside the horizontal viewport.
    bool Fits()
    {
        float hx = boardSize.x / 2f, hz = boardSize.y / 2f;
        foreach (float x in new[] { -hx, hx })
        foreach (float z in new[] { -hz, hz })
        foreach (float y in new[] { 0f, cubeHeight })
        {
            Vector3 v = cam.WorldToViewportPoint(new Vector3(x, y, z));
            if (v.z <= 0 || v.x < edgeMargin || v.x > 1 - edgeMargin) return false;
        }
        return true;
    }
}
