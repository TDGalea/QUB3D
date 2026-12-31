using UnityEngine;
using UnityEngine.UI;

// Where the HUD goes. Portrait keeps the scene's layout: score and next piece above the board,
// power and specials below. Widescreen puts the score, level, next piece and power bar in the column
// left of the board, and the specials in the column to its right (SpecialsHud).
public partial class Game
{
    bool layoutSaved;
    Vector2 scoreHome, levelHome;          // canvas units, so they survive the screen turning
    Vector3 nextHome;

    // The board (and cubes standing on it) on screen, in pixels.
    public Rect BoardScreenRect () {
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera> ();
        if (cam == null) return new Rect (Screen.width * 0.3f, 0, Screen.width * 0.4f, Screen.height);
        float hx = mapSize.x / 2f, hz = mapSize.y / 2f;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (float x in new[] { -hx, hx })
            foreach (float z in new[] { -hz, hz })
                foreach (float y in new[] { 0f, 1f }) {
                    Vector3 p = cam.WorldToScreenPoint (new Vector3 (x, y, z));
                    x0 = Mathf.Min (x0, p.x); x1 = Mathf.Max (x1, p.x);
                    y0 = Mathf.Min (y0, p.y); y1 = Mathf.Max (y1, p.y);
                }
        return Rect.MinMaxRect (x0, y0, x1, y1);
    }

    // Portrait: the lowest of the score and level, in pixels from the bottom.
    public float TopHudBottom () {
        var c = new Vector3[4];
        float y = Screen.height;
        foreach (Text t in new[] { scoreText, levelText }) {
            if (t == null) continue;
            t.rectTransform.GetWorldCorners (c);        // overlay canvas: pixels
            y = Mathf.Min (y, c [0].y);
        }
        return y;
    }

    // Centre x (pixels) of the left and right columns beside the board.
    public void SideColumns (out float left, out float right) {
        Rect b = BoardScreenRect ();
        left = Mathf.Max (0f, b.xMin) * 0.5f;
        right = (Mathf.Min (Screen.width, b.xMax) + Screen.width) * 0.5f;
    }

    Transform NextDisplay { get { return nextTile1 != null ? nextTile1.transform.parent : null; } }

    // Called by SpecialsHud once the camera has settled, and again if the screen turns.
    public void LayoutSides () {
        Transform next = NextDisplay;
        if (!layoutSaved) {
            layoutSaved = true;
            scoreHome = scoreText.rectTransform.anchoredPosition;
            if (levelText != null) levelHome = levelText.rectTransform.anchoredPosition;
            if (next != null) nextHome = next.position;
        }
        if (!ScreenShape.Wide) {
            scoreText.rectTransform.anchoredPosition = scoreHome;
            if (levelText != null) levelText.rectTransform.anchoredPosition = levelHome;
            if (next != null) next.position = nextHome;
            return;
        }

        SideColumns (out float left, out float right);
        // The canvas is screen-space overlay, so UI positions are in pixels.
        scoreText.rectTransform.position = new Vector3 (left, Screen.height * 0.93f, 0);
        if (levelText != null) levelText.rectTransform.anchoredPosition = scoreText.rectTransform.anchoredPosition + (levelHome - scoreHome);

        // Next piece: on the floor plane, under the level, in the left column.
        if (next != null) {
            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera> ();
            Ray ray = cam.ScreenPointToRay (new Vector3 (left, Screen.height * 0.64f, 0));
            if (Mathf.Abs (ray.direction.y) > 1e-4f) {
                Vector3 target = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
                next.position = nextHome;
                Vector3 centre = Vector3.zero;
                int n = 0;
                foreach (GameObject t in new[] { nextTile1, nextTile2, nextTile3 })
                    if (t != null) { centre += t.transform.position; n++; }
                centre /= Mathf.Max (1, n);
                Vector3 move = target - centre;
                move.y = 0f;
                next.position = nextHome + move;
            }
        }
    }
}
