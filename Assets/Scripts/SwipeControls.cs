using UnityEngine;

// Gesture controls, replacing the on-screen move/rotate/drop buttons.
//   Drag left/right: tip the piece one step per cell-width dragged (follows your finger)
//   Drag down      : one gravity step per cell-width dragged, straight away
// Keys (rebindable, see Controls): move left / right / down, repeating every 0.25s while held,
// and one key per special.
[RequireComponent(typeof(Game))]
public class SwipeControls : MonoBehaviour
{
    [Tooltip("Horizontal drag, as a fraction of screen width, that moves the piece one column.")]
    public float columnStep = 0.11f;
    [Tooltip("Movement (fraction of screen width) before a touch counts as a swipe rather than a tap.")]
    public float deadZone = 0.04f;

    static readonly string[] ButtonsToHide =
        { "Left Button", "Right Button", "Down Button", "Rotate Button", "Left Dir Image", "Right Dir Image " };

    enum Mode { Undecided, Horizontal, Down, Done }

    Game game;
    Mode mode;
    bool tracking;
    int fingerId;
    Vector2 startPos, lastStepPos;
    float startTime;
    int stepsTaken;

    void Awake()
    {
        game = GetComponent<Game>();
        var canvas = GameObject.Find("Canvas");
        if (canvas != null)
            foreach (var name in ButtonsToHide)
            {
                var t = canvas.transform.Find(name);
                if (t != null) t.gameObject.SetActive(false);
            }
    }

    bool Playable => game.enabled && Time.timeScale > 0f;

    void Update()
    {
        if (!Playable)
        {
            Cancel();
            return;
        }
        HandleKeyboard();

        if (Input.touchCount > 0)
            HandleTouches();
        else if (Input.touchSupported == false || Application.isEditor)
            HandleMouse();
    }

    void HandleTouches()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (!tracking && t.phase == TouchPhase.Began)
            {
                if (IsOverUI(t.position)) continue;   // let the pause button etc. handle it
                Begin(t.position, t.fingerId);
            }
            else if (tracking && t.fingerId == fingerId)
            {
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) Move(t.position);
                else if (t.phase == TouchPhase.Ended) End(t.position);
                else if (t.phase == TouchPhase.Canceled) Cancel();
            }
        }
    }

    void HandleMouse()
    {
        if (Input.GetMouseButtonDown(0) && !IsOverUI(Input.mousePosition)) Begin(Input.mousePosition, -1);
        else if (tracking && Input.GetMouseButton(0)) Move(Input.mousePosition);
        else if (tracking && Input.GetMouseButtonUp(0)) End(Input.mousePosition);
    }

    // Only real, visible buttons (e.g. pause) block a gesture; invisible UI elsewhere never does.
    static bool IsOverButton(Vector2 screenPos, out string name)
    {
        foreach (var s in UnityEngine.UI.Selectable.allSelectablesArray)
        {
            if (!s.isActiveAndEnabled || !s.interactable) continue;
            var rt = s.transform as RectTransform;
            var canvas = s.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam))
            {
                name = s.name;
                return true;
            }
        }
        name = null;
        return false;
    }

    public static bool PointerOverButton(Vector2 screenPos) { return IsOverButton(screenPos, out _); }

    bool IsOverUI(Vector2 screenPos)
    {
        bool over = IsOverButton(screenPos, out string hit);
        if (logTouches)
            Debug.Log($"[Swipe] touch at {screenPos} (screen {Screen.width}x{Screen.height}) over button: {(over ? hit : "none")}");
        return over;
    }

    [Tooltip("Log each touch start to the device log (adb logcat -s Unity).")]
    public bool logTouches = false;

    void Begin(Vector2 pos, int id)
    {
        tracking = true;
        fingerId = id;
        startPos = lastStepPos = pos;
        startTime = Time.unscaledTime;
        mode = Mode.Undecided;
        stepsTaken = 0;
    }

    void Move(Vector2 pos)
    {
        float w = Screen.width;
        Vector2 delta = pos - startPos;

        if (mode == Mode.Undecided && delta.magnitude > deadZone * w)
        {
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)) mode = Mode.Horizontal;
            else if (delta.y < 0) mode = Mode.Down;
            else mode = Mode.Done;                      // flick up: nothing (pieces turn by tipping)
        }

        // One step per cell-width of drag (several if the finger moved fast), applied immediately.
        float step = columnStep * w;
        if (mode == Mode.Horizontal)
        {
            float dx = pos.x - lastStepPos.x;
            while (Mathf.Abs(dx) >= step)
            {
                int dir = dx > 0 ? 1 : -1;
                game.HorizontalMoveBtn(dir);
                stepsTaken++;
                lastStepPos.x += dir * step;
                dx = pos.x - lastStepPos.x;
            }
        }
        else if (mode == Mode.Down)
        {
            while (lastStepPos.y - pos.y >= step && mode == Mode.Down)
            {
                lastStepPos.y -= step;
                StepDown();
            }
        }
    }

    // One gravity step now. If the piece lands, the gesture ends so it can't push the next piece.
    void StepDown()
    {
        stepsTaken++;
        if (!game.DownStep()) mode = Mode.Done;
    }

    void End(Vector2 pos)
    {
        Move(pos);   // fast flicks can lift off before a Moved event reports the full distance
        Vector2 delta = pos - startPos;
        if (stepsTaken == 0)
        {
            // A clear flick always counts for one step.
            if (mode == Mode.Horizontal) game.HorizontalMoveBtn(delta.x > 0 ? 1 : -1);
            else if (mode == Mode.Down) StepDown();
        }
        if (logTouches) Debug.Log($"[Swipe] end mode={mode} delta={delta} steps={stepsTaken} time={Time.unscaledTime - startTime:F2}s");
        Cancel();
    }

    void Cancel()
    {
        tracking = false;
        mode = Mode.Undecided;
    }

    bool downLocked;     // the held Down key landed a piece: let go before it moves the next one

    static readonly (GameAction key, Game.Special special)[] SpecialKeys = {
        (GameAction.Rows, Game.Special.Rows), (GameAction.Columns, Game.Special.Columns),
        (GameAction.Colour, Game.Special.Colour), (GameAction.Freeze, Game.Special.Freeze),
        (GameAction.Wipe, Game.Special.Wipe),
    };

    void HandleKeyboard()
    {
        foreach (var k in SpecialKeys)
            if (Controls.Pressed(k.key)) game.UseSpecialFromKey(k.special);
        if (game.pickingColour) return;           // left / right choose the colour instead (GameSpecials)

        if (Controls.Repeat(GameAction.Left)) game.HorizontalMoveBtn(-1);
        if (Controls.Repeat(GameAction.Right)) game.HorizontalMoveBtn(1);
        if (downLocked && !Controls.Held(GameAction.Down)) downLocked = false;
        if (!downLocked && Controls.Repeat(GameAction.Down) && !game.DownStep()) downLocked = true;
    }
}
