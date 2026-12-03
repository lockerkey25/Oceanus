using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The options panel: Music on/off, SFX on/off, Music volume, SFX volume, Back.
// Same feel as the other menus (unscaled time, pixel-style rows, fish-free here):
//   W / S or Up / Down     : move between rows (wraps)
//   A / D or Left / Right  : change the selected row (toggle, or nudge a slider)
//   Enter / Space          : flip a toggle, or activate Back
//   Esc / Backspace        : Back
//   Mouse                  : hover a row to select it, click a toggle to flip it,
//                            click or drag a slider track to set it, click Back
// All changes go straight to the AudioManager, which saves them. Raise Closed to react
// to Back. Built and wired by "Oceanus > Scene Setup (already done) > Set Up Audio".
public class OptionsMenu : MonoBehaviour
{
    public enum RowKind { MusicToggle, SfxToggle, MusicVolume, SfxVolume, Back, Controls }

    [Serializable]
    public class Row
    {
        public RowKind kind;
        public RectTransform root;      // the whole clickable row
        public Image fill;              // row background (blue when selected)
        public Graphic arrow;           // the ">" marker, shown only when selected
        public Text label;              // left-hand label

        [Header("Toggle rows")]
        public Text valueText;          // shows "ON" / "OFF"

        [Header("Slider rows")]
        public RectTransform sliderTrack;   // the bar the handle moves along
        public RectTransform sliderFill;    // the filled part (left of the handle)
        public RectTransform sliderHandle;  // the handle itself
    }

    [Tooltip("Rows top to bottom. Built by Oceanus > Scene Setup (already done) > Set Up Audio.")]
    public Row[] rows;

    [Tooltip("Shown/hidden as the panel opens and closes.")]
    public GameObject panelRoot;

    [Header("Look")]
    public Color selectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    public Color unselectedFill = Color.white;

    [Header("Feel")]
    [Tooltip("How much a left/right press changes a volume slider.")]
    public float volumeStep = 0.1f;
    [Tooltip("Seconds after opening before input is accepted, so the click/key that " +
             "opened the panel doesn't immediately act.")]
    public float inputDelay = 0.25f;

    // Fired when the player leaves via Back (or Esc).
    public event Action Closed;

    public bool IsOpen => panelRoot == null || panelRoot.activeSelf;

    private int selected;
    private float shownAt;
    private Vector2 lastMouse;
    private bool draggingSlider;

    // ------------------------------------------------------------------ the panel
    // Built here, in the same style as the Catalog and the other menus (ink border, navy face, white rows, the X in the
    // corner), for the main menu and the pause menu alike. A scene-built panel, if there is one, is switched off for good.
    // The last row, CONTROLS, opens a second page with the keys (read only).
    private bool built, viewControls;
    private RectTransform listRoot, controlsRoot;
    private Text titleText;
    private GameObject shell;       // the main menu's own canvas, switched off while closed: it opens and closes with the panel

    static readonly string[,] Controls =
    {
        { "MOVE", "W,A,S,D|ARROWS" },
        { "DASH / DIVE", "SPACE" },
        { "HOLD BREATH", "HOLD SPACE" },
        { "READ A CORAL", "F" },
        { "CATALOG", "C" },
        { "FLIP PICTURES", "A,D" },
        { "PAUSE", "ESC" },
        { "TALK ON", "SPACE|ENTER|CLICK" },
        { "CHOOSE", "W,S|MOUSE|1,2,3" },
    };

    void Awake() => EnsureBuilt();

    void EnsureBuilt()
    {
        if (built) return;
        built = true;
        Transform parent = transform;
        if (rows != null && panelRoot == gameObject)
        {
            // The scene's "panel" is this whole canvas (its dimmer and its old box): keep the canvas, drop the box.
            shell = gameObject;
            Transform old = transform.Find("Panel");
            if (old != null) old.gameObject.SetActive(false);
        }
        else if (rows != null && panelRoot != null && panelRoot.transform.parent != null)
        {
            parent = panelRoot.transform.parent;
            panelRoot.SetActive(false);                       // the old, scene-built panel
        }
        const float W = 880f, H = 650f;
        Image face = UIKit.Box("Options Panel", parent, new Vector2(W, H), Vector2.zero, UIKit.Navy, 8f, out Image border);
        panelRoot = border.gameObject;
        CloseButton.Add(border.rectTransform, Back, 60f, 20f);

        titleText = UIKit.Text("Title", face.rectTransform, "OPTIONS", 44, Color.white);
        UIKit.Center(titleText.rectTransform, new Vector2(780f, 60f), new Vector2(0f, H * 0.5f - 66f));

        listRoot = UIKit.Rect("List", face.rectTransform);
        UIKit.Stretch(listRoot);
        var kinds = new[] { RowKind.MusicToggle, RowKind.SfxToggle, RowKind.MusicVolume, RowKind.SfxVolume, RowKind.Controls };
        string[] names = { "MUSIC", "SOUND FX", "MUSIC VOL", "SFX VOL", "CONTROLS" };
        rows = new Row[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            bool slider = kinds[i] == RowKind.MusicVolume || kinds[i] == RowKind.SfxVolume;
            float y = H * 0.5f - 160f - i * 88f - (i == 4 ? 18f : 0f);
            Image fill = UIKit.Box(names[i], listRoot, new Vector2(780f, 72f), new Vector2(0f, y), Color.white, 5f, out Image edge);
            var row = new Row { kind = kinds[i], root = edge.rectTransform, fill = fill };
            Text arrow = UIKit.Text("Arrow", fill.rectTransform, ">", 26, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(18f, 0f);
            row.arrow = arrow;
            row.label = UIKit.Text("Label", fill.rectTransform, names[i], 22, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(row.label.rectTransform);
            row.label.rectTransform.offsetMin = new Vector2(52f, 0f);
            if (kinds[i] != RowKind.Controls)
            {
                row.valueText = UIKit.Text("Value", fill.rectTransform, "", 24, Color.black, TextAnchor.MiddleRight);
                UIKit.Stretch(row.valueText.rectTransform);
                row.valueText.rectTransform.offsetMax = new Vector2(-32f, 0f);
            }
            if (slider)
            {
                Image track = UIKit.Image("Track", fill.rectTransform, new Color(0f, 0f, 0f, 0.28f));
                UIKit.Center(track.rectTransform, new Vector2(280f, 16f), Vector2.zero);
                Image level = UIKit.Image("Level", track.rectTransform, UIKit.Navy);
                UIKit.Stretch(level.rectTransform);
                Image handle = UIKit.Image("Handle", track.rectTransform, UIKit.Ink);
                UIKit.Center(handle.rectTransform, new Vector2(16f, 40f), Vector2.zero);
                row.sliderTrack = track.rectTransform;
                row.sliderFill = level.rectTransform;
                row.sliderHandle = handle.rectTransform;
            }
            rows[i] = row;
        }

        BuildControlsPage(face.rectTransform, W, H);
        controlsRoot.gameObject.SetActive(false);
        panelRoot.SetActive(false);
    }

    // The keys, Genshin style: the action on the left, its keys on the right, each in a box of its own.
    void BuildControlsPage(RectTransform face, float W, float H)
    {
        controlsRoot = UIKit.Rect("Controls", face);
        UIKit.Stretch(controlsRoot);
        Color rowTint = new Color(0.1f, 0.2f, 0.4f, 0.55f);
        Color keyFace = new Color(0.16f, 0.28f, 0.56f, 1f);
        float y = H * 0.5f - 136f;
        for (int i = 0; i < Controls.GetLength(0); i++)
        {
            Image bar = UIKit.Image("Row", controlsRoot, rowTint);
            UIKit.Center(bar.rectTransform, new Vector2(780f, 46f), new Vector2(0f, y - i * 54f));
            UIKit.Round(bar);
            Text action = UIKit.Text("Action", bar.rectTransform, Controls[i, 0], 20, Color.white, TextAnchor.MiddleLeft);
            UIKit.Stretch(action.rectTransform);
            action.rectTransform.offsetMin = new Vector2(24f, 0f);

            // keys, laid out from the right edge inwards
            string[] groups = Controls[i, 1].Split('|');
            float x = 390f - 14f;
            for (int g = groups.Length - 1; g >= 0; g--)
            {
                string[] keys = groups[g].Split(',');
                for (int k = keys.Length - 1; k >= 0; k--)
                {
                    Text cap = UIKit.Text("Cap", bar.rectTransform, keys[k], 18, Color.white);
                    float w = Mathf.Max(38f, cap.preferredWidth + 26f);
                    Destroy(cap.gameObject);
                    Image kf = UIKit.Box("Key", bar.rectTransform, new Vector2(w, 34f), new Vector2(x - w * 0.5f, 0f), keyFace, 3f, out Image kb);
                    Text label = UIKit.Text("Label", kf.rectTransform, keys[k], 18, Color.white);
                    UIKit.Stretch(label.rectTransform);
                    x -= w + 8f;
                }
                if (g > 0)
                {
                    Text or = UIKit.Text("Or", bar.rectTransform, "/", 18, new Color(0.6f, 0.82f, 1f, 0.8f));
                    UIKit.Center(or.rectTransform, new Vector2(24f, 34f), new Vector2(x - 8f, 0f));
                    x -= 30f;
                }
            }
        }
        Text hint = UIKit.Text("Hint", controlsRoot, "ESC / X  BACK", 14, new Color(0.5f, 0.8f, 1f, 0.7f));
        UIKit.Center(hint.rectTransform, new Vector2(500f, 24f), new Vector2(0f, -H * 0.5f + 26f));
    }

    void ShowControls(bool on)
    {
        if (listRoot == null) return;
        viewControls = on;
        listRoot.gameObject.SetActive(!on);
        controlsRoot.gameObject.SetActive(on);
        titleText.text = on ? "CONTROLS" : "OPTIONS";
    }

    void OnEnable()
    {
        shownAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        RefreshAll();
        Select(0, playSound: false);
    }

    public void Open()
    {
        EnsureBuilt();
        if (shell != null) shell.SetActive(true);
        ShowControls(false);
        if (panelRoot != null) panelRoot.SetActive(true);
        shownAt = Time.unscaledTime;
        draggingSlider = false;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        RefreshAll();
        Select(0, playSound: false);
    }

    public void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        if (shell != null) shell.SetActive(false);
    }

    void Update()
    {
        if (!IsOpen || rows == null || rows.Length == 0) return;

        bool ready = Time.unscaledTime - shownAt >= inputDelay;
        if (viewControls)
        {
            Keyboard k = Keyboard.current;
            if (ready && k != null && (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) Back();
            return;
        }
        if (ready)
        {
            HandleKeyboard();
            HandleMouse();
        }
    }

    // --------------------------------------------------------------- keyboard

    void HandleKeyboard()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);

        bool left = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
        bool right = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
        if (left) Nudge(selected, -1);
        if (right) Nudge(selected, +1);

        bool confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                       kb.spaceKey.wasPressedThisFrame;
        if (confirm) Activate(selected);

        if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) Back();
    }

    // Left/right on a row: toggles flip, sliders step, Back does nothing.
    void Nudge(int index, int dir)
    {
        Row row = rows[index];
        switch (row.kind)
        {
            case RowKind.MusicToggle:
            case RowKind.SfxToggle:
                Activate(index);
                break;
            case RowKind.MusicVolume:
                SetMusicVolume(Music() + dir * volumeStep);
                break;
            case RowKind.SfxVolume:
                SetSfxVolume(Sfx() + dir * volumeStep);
                break;
        }
    }

    // Enter/Space (or a click) on a row.
    void Activate(int index)
    {
        Row row = rows[index];
        switch (row.kind)
        {
            case RowKind.MusicToggle:
                if (AudioManager.Instance != null) AudioManager.Instance.MusicEnabled = !AudioManager.Instance.MusicEnabled;
                AudioManager.PlaySelect();
                RefreshRow(index);
                break;
            case RowKind.SfxToggle:
                if (AudioManager.Instance != null) AudioManager.Instance.SfxEnabled = !AudioManager.Instance.SfxEnabled;
                AudioManager.PlaySelect();
                RefreshRow(index);
                break;
            case RowKind.Back:
                Back();
                break;
            case RowKind.Controls:
                AudioManager.PlaySelect();
                ShowControls(true);
                break;
            // Enter on a slider does nothing; it's changed with left/right or the mouse.
        }
    }

    void Back()
    {
        if (viewControls) { AudioManager.PlaySelect(); ShowControls(false); return; }   // the keys page goes back to the options
        AudioManager.PlaySelect();
        Close();
        Closed?.Invoke();
    }

    // --------------------------------------------------------------- mouse

    void HandleMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 pos = mouse.position.ReadValue();
        bool moved = (pos - lastMouse).sqrMagnitude > 0.01f;
        lastMouse = pos;

        // Drag a slider that was grabbed, until the button is released.
        if (draggingSlider)
        {
            SetSliderFromMouse(selected, pos);
            if (!mouse.leftButton.isPressed) draggingSlider = false;
            return;
        }

        int hovered = RowAt(pos);
        if (hovered >= 0 && moved) Select(hovered);

        if (hovered >= 0 && mouse.leftButton.wasPressedThisFrame)
        {
            Row row = rows[hovered];
            Select(hovered, playSound: false);

            if ((row.kind == RowKind.MusicVolume || row.kind == RowKind.SfxVolume) &&
                row.sliderTrack != null &&
                RectTransformUtility.RectangleContainsScreenPoint(row.sliderTrack, pos, null))
            {
                // Clicked on the bar: jump to that spot and start dragging.
                draggingSlider = true;
                SetSliderFromMouse(hovered, pos);
            }
            else
            {
                Activate(hovered);
            }
        }
    }

    void SetSliderFromMouse(int index, Vector2 screenPos)
    {
        Row row = rows[index];
        if (row.sliderTrack == null) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(row.sliderTrack, screenPos, null, out Vector2 local);
        float width = row.sliderTrack.rect.width;
        if (width <= 0f) return;

        // Local x runs from -width/2 (left) to +width/2 (right); map that to 0..1.
        float t = Mathf.Clamp01((local.x + width * 0.5f) / width);
        t = (1f + t * (Steps - 1)) / Steps;  // left end = 1, right end = 10
        if (row.kind == RowKind.MusicVolume) SetMusicVolume(t);
        else if (row.kind == RowKind.SfxVolume) SetSfxVolume(t);
    }

    int RowAt(Vector2 screenPos)
    {
        for (int i = 0; i < rows.Length; i++)
            if (rows[i].root != null && RectTransformUtility.RectangleContainsScreenPoint(rows[i].root, screenPos, null))
                return i;
        return -1;
    }

    // --------------------------------------------------------------- values

    float Music() => AudioManager.Instance != null ? AudioManager.Instance.MusicVolume : 0f;
    float Sfx() => AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 0f;

    void SetMusicVolume(float v)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.MusicVolume = Snap(v);
        RefreshRow(IndexOf(RowKind.MusicVolume));
    }

    void SetSfxVolume(float v)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SfxVolume = Snap(v);
        RefreshRow(IndexOf(RowKind.SfxVolume));
    }

    // Volume is a whole step from 1 to 10 (stored as 0.1 .. 1). To silence a channel,
    // use its ON/OFF toggle.
    const int Steps = 10;
    static float Snap(float v) => Mathf.Clamp(Mathf.Round(v * Steps), 1, Steps) / Steps;
    static int StepOf(float v) => Mathf.Clamp(Mathf.RoundToInt(v * Steps), 1, Steps);

    int IndexOf(RowKind kind)
    {
        for (int i = 0; i < rows.Length; i++) if (rows[i].kind == kind) return i;
        return -1;
    }

    // --------------------------------------------------------------- selection + display

    void Select(int index, bool playSound = true)
    {
        int count = rows.Length;
        int previous = selected;
        selected = (index % count + count) % count;

        for (int i = 0; i < count; i++)
        {
            bool on = i == selected;
            if (rows[i].fill != null) rows[i].fill.color = on ? selectedFill : unselectedFill;
            if (rows[i].arrow != null) rows[i].arrow.enabled = on;
        }

        if (playSound && selected != previous) AudioManager.PlayHover();
    }

    void RefreshAll()
    {
        if (rows == null) return;
        for (int i = 0; i < rows.Length; i++) RefreshRow(i);
    }

    void RefreshRow(int index)
    {
        if (index < 0 || index >= rows.Length) return;
        Row row = rows[index];

        switch (row.kind)
        {
            case RowKind.MusicToggle:
                if (row.valueText != null) row.valueText.text = (AudioManager.Instance != null && AudioManager.Instance.MusicEnabled) ? "ON" : "OFF";
                break;
            case RowKind.SfxToggle:
                if (row.valueText != null) row.valueText.text = (AudioManager.Instance != null && AudioManager.Instance.SfxEnabled) ? "ON" : "OFF";
                break;
            case RowKind.MusicVolume:
                UpdateSlider(row, Music());
                break;
            case RowKind.SfxVolume:
                UpdateSlider(row, Sfx());
                break;
        }
    }

    // Moves the handle and stretches the fill to match a 0..1 value.
    void UpdateSlider(Row row, float value)
    {
        int step = StepOf(value);
        value = (step - 1f) / (Steps - 1f);  // bar position: 1 = empty end, 10 = full
        if (row.sliderTrack == null) return;
        LayoutSlider(row);
        float width = row.sliderTrack.rect.width;

        if (row.sliderHandle != null)
        {
            Vector2 p = row.sliderHandle.anchoredPosition;
            p.x = -width * 0.5f + width * value;   // anchored to the track centre
            row.sliderHandle.anchoredPosition = p;
        }
        if (row.sliderFill != null)
        {
            row.sliderFill.anchorMin = new Vector2(0f, row.sliderFill.anchorMin.y);
            row.sliderFill.anchorMax = new Vector2(value, row.sliderFill.anchorMax.y);
            row.sliderFill.offsetMin = new Vector2(0f, row.sliderFill.offsetMin.y);
            row.sliderFill.offsetMax = new Vector2(0f, row.sliderFill.offsetMax.y);
        }
        if (row.valueText != null) row.valueText.text = step.ToString();
    }

    // Keeps the slider bar clear of the number on its right, so the handle never sits on it.
    void LayoutSlider(Row row)
    {
        if (row.root == null || row.sliderTrack == null) return;
        float rowHalf = row.root.rect.width * 0.5f;
        const float numberColumn = 90f;  // room on the right for the 1-10 number
        const float barWidth = 280f;
        RectTransform t = row.sliderTrack;
        t.sizeDelta = new Vector2(barWidth, t.sizeDelta.y);
        t.anchoredPosition = new Vector2(rowHalf - numberColumn - barWidth * 0.5f, t.anchoredPosition.y);
        if (row.valueText != null)
        {
            row.valueText.fontSize = 20;
            row.valueText.alignment = TextAnchor.MiddleRight;
            row.valueText.rectTransform.offsetMax = new Vector2(-32f, row.valueText.rectTransform.offsetMax.y);
        }
    }
}
