using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Reusable list of pixel-style menu buttons, same controls as the game over menu:
//   W / S or Up / Down : choose (wraps around)
//   Enter or Space     : select
//   Mouse              : hover to choose, click to select
// The selected button turns blue and shows a ">", and a little fish swims beside it.
// Listen to Confirmed to react to a choice. Uses unscaled time, so it works while paused.
public class MenuSelector : MonoBehaviour
{
    [Tooltip("Buttons, top to bottom.")]
    public RectTransform[] options;
    public Text[] labels;
    [Tooltip("Inside color of each button.")]
    public Image[] fills;
    [Tooltip("The '>' marker in each button, shown only on the selected one.")]
    public Graphic[] arrows;

    [Header("Fish Cursor")]
    public RectTransform cursor;
    public Image cursorImage;
    public Sprite[] cursorFrames;
    public float cursorFrameTime = 0.3f;
    [Tooltip("How far the fish swims back and forth, in pixels.")]
    public float cursorBob = 6f;
    [Tooltip("Space between the fish and the button, in pixels.")]
    public float cursorGap = 24f;

    [Header("Look")]
    public Color selectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    public Color unselectedFill = Color.white;

    [Header("Input")]
    [Tooltip("Seconds after showing before a choice is accepted, so a key held from before doesn't pick one.")]
    public float inputDelay = 0.3f;
    [Tooltip("Turn off to ignore input, e.g. while a transition plays.")]
    public bool interactable = true;

    public event Action<int> Confirmed;
    public int Selected => selected;

    private int selected;
    private float shownAt;
    private Vector2 lastMouse;

    bool rounded;
    void OnEnable()
    {
        if (!rounded && options != null && fills != null)
        {
            rounded = true;
            for (int i = 0; i < options.Length && i < fills.Length; i++) UIKit.RoundButton(options[i], fills[i]);
        }
        shownAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        Select(selected, true);
    }

    void Update()
    {
        AnimateCursor();
        if (!interactable) return;

        bool ready = Time.unscaledTime - shownAt >= inputDelay;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);

            bool confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                           kb.spaceKey.wasPressedThisFrame;
            if (ready && confirm) { AudioManager.PlaySelect(); Confirmed?.Invoke(selected); return; }
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            int hovered = OptionAt(pos);

            // Only follow the mouse when it moves, so it doesn't fight the keyboard.
            if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
            lastMouse = pos;

            if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                Select(hovered);
                AudioManager.PlaySelect();
                Confirmed?.Invoke(hovered);
            }
        }
    }

    public void Select(int index, bool snapCursor = false)
    {
        if (options == null || options.Length == 0) return;
        int count = options.Length;
        int previous = selected;
        selected = (index % count + count) % count;

        // Blip only when the selection actually moves (and not on the first snap).
        if (!snapCursor && selected != previous) AudioManager.PlayHover();

        for (int i = 0; i < count; i++)
        {
            bool on = i == selected;
            if (fills != null && i < fills.Length && fills[i] != null) fills[i].color = on ? selectedFill : unselectedFill;
            if (arrows != null && i < arrows.Length && arrows[i] != null) arrows[i].enabled = on;
        }

        if (snapCursor && cursor != null) cursor.anchoredPosition = CursorTarget();
    }

    // Lets another front end (e.g. the prototype CanisterMenu) choose an option through this
    // selector, so MainMenu's Confirmed handling is reused unchanged.
    public void ConfirmExternal(int index)
    {
        Select(index, true);
        AudioManager.PlaySelect();
        Confirmed?.Invoke(selected);
    }

    int OptionAt(Vector2 screenPos)
    {
        for (int i = 0; i < options.Length; i++)
            if (options[i] != null && RectTransformUtility.RectangleContainsScreenPoint(options[i], screenPos, null))
                return i;
        return -1;
    }

    // Just outside the selected button's left edge. Cursor and buttons share a parent.
    Vector2 CursorTarget()
    {
        RectTransform row = options[selected];
        float x = row.anchoredPosition.x - row.rect.width * 0.5f - cursorGap - cursor.rect.width * 0.5f;
        return new Vector2(x, row.anchoredPosition.y);
    }

    void AnimateCursor()
    {
        if (cursor == null || options == null || options.Length == 0) return;

        Vector2 target = CursorTarget();
        float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        Vector2 p = cursor.anchoredPosition;
        p.y = Mathf.Lerp(p.y, target.y, t);
        p.x = target.x + Mathf.Sin(Time.unscaledTime * 6f) * cursorBob;
        cursor.anchoredPosition = p;

        if (cursorImage != null && cursorFrames != null && cursorFrames.Length > 0 && cursorFrameTime > 0f)
            cursorImage.sprite = cursorFrames[(int)(Time.unscaledTime / cursorFrameTime) % cursorFrames.Length];
    }
}
