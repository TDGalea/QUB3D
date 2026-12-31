using UnityEngine;

// Frames the board for the screen's shape.
//  - Portrait: widens the camera on narrow/tall screens so the whole board stays on screen (the
//    scene's cameras keep a fixed vertical view, so on 20:9 phones the sides got cropped). It only
//    ever widens, never zooms in past the original framing.
//  - Widescreen: the HUD sits beside the board, so the board fills the height, centred: the camera
//    zooms to fit it top to bottom and tilts (or, top-down, slides) to centre it.
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    public Vector2 boardSize = new Vector2(7, 11);   // cells (x, z), board centred on the origin
    public float cubeHeight = 1f;                     // also fit the tops of cubes sitting on the board
    public float edgeMargin = 0.015f;                 // viewport fraction left clear at each side
    public float wideMargin = 0.045f;                 // widescreen: clear space above and below the board

    Camera cam;
    float baseFov, baseOrthoSize;
    Vector3 basePos;
    Quaternion baseRot;
    int lastW, lastH;
    bool lastWide;

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        baseOrthoSize = cam.orthographicSize;
        basePos = transform.position;
        baseRot = transform.rotation;
    }

    void LateUpdate()
    {
        if (Screen.width == lastW && Screen.height == lastH && ScreenShape.Wide == lastWide) return;
        lastW = Screen.width;
        lastH = Screen.height;
        lastWide = ScreenShape.Wide;          // (which can change at the same size: see ScreenShape.Wide)
        transform.SetPositionAndRotation(basePos, baseRot);
        if (ScreenShape.Wide) FitWide(); else Fit();
    }

    // Portrait on a screen that isn't tall (a desktop window just too narrow for widescreen): the board
    // would fill the height, under the score above and the power bar and specials below. There it must
    // also fit between them. Phones and portrait tablets keep the framing they were made with.
    float bandBottom, bandTop = 1f;
    void PortraitBand()
    {
        bandBottom = 0f; bandTop = 1f;
        float h = Screen.height;
        if (Screen.width < h * SpecialsHud.PortraitMaxAspect) return;
        float w = Mathf.Min(Screen.width, h * SpecialsHud.PortraitMaxAspect);   // SpecialsHud's portrait width, in pixels
        bandBottom = PortraitHudGap * w / h;
        Game game = FindAnyObjectByType<Game>();
        if (game != null) bandTop = game.TopHudBottom() / h - 0.01f;
    }
    const float PortraitHudGap = 0.42f;      // room under the board for the power bar and specials, in portrait widths

    void Fit()
    {
        PortraitBand();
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

    // True if every board corner (at floor and cube-top height) is inside the horizontal viewport
    // (and the portrait band, where there is one).
    bool Fits()
    {
        foreach (Vector3 corner in Corners())
        {
            Vector3 v = cam.WorldToViewportPoint(corner);
            if (v.z <= 0 || v.x < edgeMargin || v.x > 1 - edgeMargin) return false;
            if (v.y < bandBottom || v.y > bandTop) return false;
        }
        return true;
    }

    System.Collections.Generic.IEnumerable<Vector3> Corners()
    {
        float hx = boardSize.x / 2f, hz = boardSize.y / 2f;
        foreach (float x in new[] { -hx, hx })
        foreach (float z in new[] { -hz, hz })
        foreach (float y in new[] { 0f, cubeHeight })
            yield return new Vector3(x, y, z);
    }

    // The board's vertical extent on screen, as viewport fractions.
    void Extent(out float lo, out float hi)
    {
        lo = float.MaxValue; hi = float.MinValue;
        foreach (Vector3 corner in Corners())
        {
            Vector3 v = cam.WorldToViewportPoint(corner);
            lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y);
        }
    }

    bool FitsTall()
    {
        foreach (Vector3 corner in Corners())
        {
            Vector3 v = cam.WorldToViewportPoint(corner);
            if (v.z <= 0 || v.y < wideMargin || v.y > 1 - wideMargin) return false;
        }
        return true;
    }

    void FitWide()
    {
        for (int pass = 0; pass < 6; pass++)
        {
            // Smallest view that holds the board top to bottom...
            if (cam.orthographic)
            {
                float lo = 0.5f, hi = baseOrthoSize * 4f;
                for (int i = 0; i < 24; i++) { cam.orthographicSize = (lo + hi) / 2; if (FitsTall()) hi = cam.orthographicSize; else lo = cam.orthographicSize; }
                cam.orthographicSize = hi;
            }
            else
            {
                float lo = 5f, hi = 150f;
                for (int i = 0; i < 24; i++) { cam.fieldOfView = (lo + hi) / 2; if (FitsTall()) hi = cam.fieldOfView; else lo = cam.fieldOfView; }
                cam.fieldOfView = hi;
            }
            // ...then centre it, and fit again.
            Extent(out float bottom, out float top);
            float off = (bottom + top) / 2f - 0.5f;          // > 0: the board sits above the middle
            if (Mathf.Abs(off) < 0.002f) break;
            if (cam.orthographic) transform.position += transform.up * (off * 2f * cam.orthographicSize);
            else transform.Rotate(Vector3.right, -off * cam.fieldOfView, Space.Self);
        }
    }
}
