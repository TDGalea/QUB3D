using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Settings > Controls: every action with its two keys. Pick a key slot, then press the key (or
// remote button) to use; Back cancels. A key already used elsewhere moves to the new action.
// RESET puts the defaults back.
public class ControlsPage : MonoBehaviour
{
    Text[,] slotLabels;
    Button[,] slotButtons;
    Text hint;
    int listenAction = -1, listenSlot, listenFrame, doneFrame = -1;
    // Also true on the frame listening ended, so the key that was just bound (or Back that cancelled)
    // isn't taken by the menu as well.
    public bool Listening { get { return Waiting || doneFrame == Time.frameCount; } }
    bool Waiting { get { return listenAction >= 0; } }

    const float RowH = 62f, Gap = 6f, SlotW = 118f, SlotH = 50f;

    // Built from a copy of the settings panel (same frame, header and back button).
    public static ControlsPage Build (GameObject settingsPanel, Transform rowTemplate, Font font, UnityEngine.Events.UnityAction back) {
        GameObject panel = Instantiate (settingsPanel, settingsPanel.transform.parent);
        panel.name = "Controls Panel";
        panel.SetActive (false);
        Transform content = panel.transform.Find ("Settings Scroll View/Viewport/Content");
        for (int i = content.childCount - 1; i >= 0; i--) DestroyImmediate (content.GetChild (i).gameObject);
        Button backBtn = panel.transform.Find ("Back Button").GetComponent<Button> ();
        backBtn.onClick = new Button.ButtonClickedEvent ();
        backBtn.onClick.AddListener (back);
        UiSkin.Header (panel.transform.Find ("Settings Image").GetComponent<Image> (), "controls");
        var page = panel.AddComponent<ControlsPage> ();
        page.Fill ((RectTransform)content, (RectTransform)rowTemplate, font);
        return page;
    }

    void Fill (RectTransform content, RectTransform template, Font font) {
        float w = template.sizeDelta.x;
        Image templateBg = template.GetComponent<Image> ();
        int n = Controls.All.Length;
        slotLabels = new Text[n, Controls.Slots];
        slotButtons = new Button[n, Controls.Slots];
        float y = -10f;
        for (int a = 0; a < n; a++) {
            RectTransform row = TopRow (content, Controls.ActionNames [a] + " Row", w, RowH, y);
            if (templateBg != null) {
                var bg = row.gameObject.AddComponent<Image> ();
                bg.sprite = templateBg.sprite;
                bg.type = templateBg.type;
                bg.color = templateBg.color;
                bg.raycastTarget = false;
            }
            Text label = UiKit.Label (row, "Label", Controls.ActionNames [a], font, 22, new Vector2 (-w / 2 + 12 + 90, 0), new Vector2 (180, RowH), TextAnchor.MiddleLeft);
            UiSkin.FitWords (label);
            for (int s = 0; s < Controls.Slots; s++) {
                int action = a, slot = s;
                float x = w / 2 - 10 - SlotW / 2 - (Controls.Slots - 1 - s) * (SlotW + 8);
                Button b = TextButton (row, "Key " + s, new Vector2 (x, 0), new Vector2 (SlotW, SlotH), font, () => Listen (action, slot));
                slotButtons [a, s] = b;
                slotLabels [a, s] = b.GetComponentInChildren<Text> ();
            }
            y -= RowH + Gap;
        }
        y -= 8f;
        RectTransform last = TopRow (content, "Reset Row", w, 60, y);
        TextButton (last, "Reset Button", Vector2.zero, new Vector2 (170, 54), font, ResetKeys).GetComponentInChildren<Text> ().text = "RESET";
        hint = UiKit.Label (content, "Hint", "", font, 18, Vector2.zero, new Vector2 (w, 30));
        RectTransform hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2 (0.5f, 1f);
        hrt.anchoredPosition = new Vector2 (0, y - 60 - 22);
        hint.color = new Color (1, 1, 1, 0.7f);
        y -= 60 + 46;
        content.sizeDelta = new Vector2 (content.sizeDelta.x, -y + 10f);
        Refresh ();
    }

    static RectTransform TopRow (Transform parent, string name, float w, float h, float y) {
        RectTransform rt = UiKit.Rect (parent, name, Vector2.zero, new Vector2 (w, h));
        rt.anchorMin = rt.anchorMax = new Vector2 (0.5f, 1f);
        rt.pivot = new Vector2 (0.5f, 1f);
        rt.anchoredPosition = new Vector2 (0, y);
        return rt;
    }

    // An outlined rectangle with a label: the key slots and RESET.
    static Button TextButton (Transform parent, string name, Vector2 pos, Vector2 size, Font font, UnityEngine.Events.UnityAction onClick) {
        Image img = UiKit.Picture (parent, name, UiIcons.Bar (false, UiSkin.Ink), Color.white, pos, size);
        img.type = Image.Type.Sliced;
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button> ();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener (onClick);
        Text t = UiKit.Label (img.transform, "Label", "", font, 20, Vector2.zero, size - new Vector2 (12, 0));
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return b;
    }

    void Listen (int action, int slot) {
        if (Listening) return;      // Select that just set a key isn't a new click
        GameAudio.Click ();
        listenAction = action;
        listenSlot = slot;
        listenFrame = Time.frameCount;
        KeyNav.Modal = this;
        Refresh ();
    }

    void StopListening () {
        listenAction = -1;
        doneFrame = Time.frameCount;
        if (KeyNav.Modal == (object)this) KeyNav.Modal = null;
        Refresh ();
    }

    void ResetKeys () {
        GameAudio.Click ();
        Controls.ResetAll ();
        Refresh ();
    }

    void Update () {
        if (!Waiting) return;
        if (Input.GetMouseButtonDown (0) || Input.touchCount > 0) {         // tapped elsewhere: cancel
            if (Input.touchCount == 0 || Input.GetTouch (0).phase == TouchPhase.Began) { StopListening (); return; }
        }
        if (Time.frameCount <= listenFrame) return;                         // not the key that opened it
        if (Controls.EscapePressed ()) { StopListening (); return; }   // (a controller's B gets bound, not taken as Back)
        int code = Controls.ListenForKey ();
        if (code == Controls.None) return;
        Controls.Set ((GameAction)listenAction, listenSlot, code);
        GameAudio.Click ();
        StopListening ();
    }

    void OnDisable () { if (Waiting) StopListening (); }

    void Refresh () {
        if (slotLabels == null) return;
        for (int a = 0; a < slotLabels.GetLength (0); a++)
            for (int s = 0; s < Controls.Slots; s++) {
                bool waiting = a == listenAction && s == listenSlot;
                slotLabels [a, s].text = waiting ? "PRESS A KEY" : Controls.KeyName (Controls.Get ((GameAction)a, s));
                slotLabels [a, s].color = Color.white;
                slotLabels [a, s].fontSize = 20;
                UiSkin.FitWords (slotLabels [a, s]);
            }
        hint.text = Waiting ? "PRESS THE KEY TO USE.  BACK CANCELS." : "";
    }

    void LateUpdate () {
        if (!Waiting) return;
        Text t = slotLabels [listenAction, listenSlot];
        t.color = new Color (1f, 0.92f, 0.65f, 0.6f + 0.4f * Mathf.Sin (Time.unscaledTime * 6f));
    }

    void OnEnable () { Refresh (); }
}
