using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Game over screen. When the fish's FishHealth reaches zero, it waits Menu Delay
// seconds while the fish rolls belly up and floats to the surface. Then the game
// pauses, the screen dims, and two options appear with a little fish pointing at
// the selected one.
//   W / S or Up / Down : choose
//   Enter or Space     : select
//   Mouse              : hover to choose, click to select
// Built by the menu item "Oceanus > Setup (already done) > Create Game Over Menu".
public class GameOverMenu : MonoBehaviour
{
    [Header("Links (filled in by Oceanus > Setup (already done) > Create Game Over Menu)")]
    [Tooltip("Fish whose death opens this menu. Found automatically if empty.")]
    public FishHealth health;

    [Tooltip("Everything shown on game over. Hidden while playing.")]
    public GameObject menuRoot;

    [Tooltip("Fades the dim and the panel in.")]
    public CanvasGroup fade;

    [Tooltip("Option buttons, top to bottom: try again, return.")]
    public RectTransform[] options;
    public Text[] labels;

    [Tooltip("Inside color of each button. Blue when selected, white otherwise.")]
    public Image[] fills;

    [Tooltip("The '>' marker in each button, shown only on the selected one.")]
    public Graphic[] arrows;

    [Tooltip("The small fish that points at the selected option.")]
    public RectTransform cursor;
    public Image cursorImage;

    [Tooltip("Frames for the fish cursor's swim animation.")]
    public Sprite[] cursorFrames;

    [Header("Death")]
    [Tooltip("Seconds between death and the menu, so the fish can roll belly up and float " +
             "to the surface first. Keep it a little longer than Death Float Time on the fish.")]
    public float menuDelay = 1.6f;

    [Header("Feel")]
    public float fadeInTime = 0.5f;

    [Tooltip("Seconds before a choice is accepted, so a dash pressed at the moment of death " +
             "doesn't pick an option by accident.")]
    public float inputDelay = 0.6f;

    public float cursorFrameTime = 0.3f;
    [Tooltip("How far the fish swims back and forth, in pixels.")]
    public float cursorBob = 8f;
    [Tooltip("Space between the fish and the option text, in pixels.")]
    public float cursorGap = 36f;

    public Color selectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    public Color unselectedFill = Color.white;
    public Color selectedColor = Color.black;
    public Color unselectedColor = Color.black;

    [Header("Return")]
    [Tooltip("Scene loaded by 'return'. Empty = the MainMenu scene. Quits if that scene isn't in Build Settings.")]
    public string mainMenuScene = "";

    const int TryAgain = 0;

    private int selected;
    private bool dying;
    private bool open;
    private bool leaving;
    private float openedAt;
    private Vector2 lastMouse;

    void Awake()
    {
        if (health == null) health = FindAnyObjectByType<FishHealth>();
        if (menuRoot != null) menuRoot.SetActive(false);
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += HandleDied;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= HandleDied;
    }

    void HandleDied()
    {
        if (dying || open) return;
        StartCoroutine(DeathSequence());
    }

    // The fish's own death animation (PlayerMovement: roll belly up, float to the
    // surface) plays first, with the world still running. Then the menu opens.
    IEnumerator DeathSequence()
    {
        dying = true;
        if (menuDelay > 0f) yield return new WaitForSeconds(menuDelay);
        Open();
    }

    void OnDestroy()
    {
        // Never leave the game paused, e.g. when Play mode stops with the menu open.
        if (open) Time.timeScale = 1f;
    }

    public void Open()
    {
        if (open) return;
        AudioManager.Sfx("lose_level", 0.9f, 0f);
        open = true;
        openedAt = Time.unscaledTime;

        // Freeze the world and turn off the fish's controls (Space would still dash).
        Time.timeScale = 0f;
        if (health != null)
        {
            PlayerMovement player = health.GetComponent<PlayerMovement>();
            if (player != null) player.enabled = false;
        }

        if (menuRoot != null) menuRoot.SetActive(true);
        if (fade != null) fade.alpha = 0f;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();

        Select(TryAgain, true);
    }

    // The game is paused while the menu is open, so everything here uses unscaled time.
    void Update()
    {
        if (!open || leaving) return;

        float since = Time.unscaledTime - openedAt;
        if (fade != null) fade.alpha = fadeInTime > 0f ? Mathf.Clamp01(since / fadeInTime) : 1f;
        bool ready = since >= inputDelay;

        HandleKeyboard(ready);
        if (leaving) return;
        HandleMouse(ready);
        AnimateCursor();
    }

    void HandleKeyboard(bool ready)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);

        bool confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                       kb.spaceKey.wasPressedThisFrame;
        if (ready && confirm) Confirm(selected);
    }

    void HandleMouse(bool ready)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 pos = mouse.position.ReadValue();
        int hovered = OptionAt(pos);

        // Only follow the mouse when it actually moves, so it doesn't fight the keyboard.
        if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
        lastMouse = pos;

        if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame) Confirm(hovered);
    }

    int OptionAt(Vector2 screenPos)
    {
        for (int i = 0; i < options.Length; i++)
        {
            // Null camera = screen-space overlay canvas.
            if (options[i] != null && RectTransformUtility.RectangleContainsScreenPoint(options[i], screenPos, null))
                return i;
        }
        return -1;
    }

    void Select(int index, bool snapCursor = false)
    {
        int count = options.Length;
        if (count == 0) return;

        int previous = selected;
        selected = (index % count + count) % count;  // wraps: up from the top goes to the bottom

        // Blip only when the selection actually moves (and not on the first snap).
        if (!snapCursor && selected != previous) AudioManager.PlayHover();

        for (int i = 0; i < count; i++)
        {
            bool on = i == selected;
            if (labels != null && i < labels.Length && labels[i] != null) labels[i].color = on ? selectedColor : unselectedColor;
            if (fills != null && i < fills.Length && fills[i] != null) fills[i].color = on ? selectedFill : unselectedFill;
            if (arrows != null && i < arrows.Length && arrows[i] != null) arrows[i].enabled = on;
        }

        if (snapCursor && cursor != null) cursor.anchoredPosition = CursorTarget();
    }

    // Just outside the left edge of the selected button. The cursor and the buttons share a parent.
    Vector2 CursorTarget()
    {
        RectTransform row = options[selected];
        float x = row.anchoredPosition.x - row.rect.width * 0.5f - cursorGap - cursor.rect.width * 0.5f;
        return new Vector2(x, row.anchoredPosition.y);
    }

    void AnimateCursor()
    {
        if (cursor == null) return;

        // Glide between options, and swim back and forth toward the text.
        Vector2 target = CursorTarget();
        float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        Vector2 p = cursor.anchoredPosition;
        p.y = Mathf.Lerp(p.y, target.y, t);
        p.x = target.x + Mathf.Sin(Time.unscaledTime * 6f) * cursorBob;
        cursor.anchoredPosition = p;

        // Flip between the fish's swim frames, like the in-game animation.
        if (cursorImage != null && cursorFrames != null && cursorFrames.Length > 0 && cursorFrameTime > 0f)
        {
            int frame = (int)(Time.unscaledTime / cursorFrameTime) % cursorFrames.Length;
            cursorImage.sprite = cursorFrames[frame];
        }
    }

    void Confirm(int index)
    {
        if (leaving) return;
        leaving = true;
        Time.timeScale = 1f;

        AudioManager.PlaySelect();

        if (index == TryAgain) Restart();
        else ReturnToMenu();
    }

    // For now "try again" just reloads the level from the start.
    void Restart()
    {
        int buildIndex = SceneManager.GetActiveScene().buildIndex;
        if (buildIndex >= 0)
        {
            SceneManager.LoadScene(buildIndex);
            return;
        }

        Debug.LogError("GameOverMenu: this scene isn't in Build Settings, so it can't be reloaded. " +
                       "Add it under File > Build Profiles, or run Oceanus > Setup (already done) > Create Game Over Menu again.");
        leaving = false;
    }

    // Loads the main menu (SceneFlow.MainMenu unless another scene is set). Quits if
    // there's no menu scene in Build Settings yet.
    void ReturnToMenu()
    {
        string menu = string.IsNullOrEmpty(mainMenuScene) ? SceneFlow.MenuScene : mainMenuScene;
        if (Application.CanStreamedLevelBeLoaded(menu))
        {
            SceneManager.LoadScene(menu);
            return;
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;  // "quit" inside the editor
#else
        Application.Quit();
#endif
    }
}
