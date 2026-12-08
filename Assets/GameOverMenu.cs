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
// Built by the menu item "Oceanus > Scene Setup (already done) > Create Game Over Menu".
public class GameOverMenu : MonoBehaviour
{
    [Header("Links (filled in by Oceanus > Scene Setup (already done) > Create Game Over Menu)")]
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
    [Tooltip("Reef: the menu opens when the dead fish reaches the surface, or after this many seconds, whichever comes first.")]
    public float maxFloatWait = 5f;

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
        ApplyDeathLayout();
    }

    // GAME OVER on the left; on the right the main character lying dead, the options under him and the tip under
    // those (the tip and the letterbox bars no longer crowd the buttons). After an Endless run (EndlessRun) the left
    // holds the records (RecordsPanel) instead of GAME OVER, in every stage.
    bool laidOut;
    Vector2? tipAt;
    void ApplyDeathLayout()
    {
        if (laidOut || menuRoot == null) return;
        laidOut = true;
        bool records = EndlessRun.Active, oceanus = SceneManager.GetActiveScene().name == SceneFlow.Oceanus;
        if (oceanus && !records) return;     // the Oceanus fight keeps the original centred screen, no sprite
        RectTransform root = menuRoot.transform as RectTransform;
        if (root == null) return;
        Sprite pic = oceanus ? null : Resources.Load<Sprite>("UI/death_mc");     // (her fight is a turtle's, not the fish's)
        const float LeftX = -430f, RightX = 440f;
        const float TitleY = 20f, PictureY = 175f, OptionsTop = -75f, TipY = -310f;

        RectTransform title = root.Find("Title") as RectTransform;
        if (title != null)
        {
            Image ti = title.GetComponent<Image>();
            if (ti != null && ti.sprite != null)
            {
                float w = 560f / 0.81f;
                title.sizeDelta = new Vector2(w, w * ti.sprite.rect.height / ti.sprite.rect.width);
            }
            title.anchorMin = title.anchorMax = title.pivot = new Vector2(0.5f, 0.5f);
            title.anchoredPosition = pic == null ? new Vector2(0f, 150f) : new Vector2(LeftX, TitleY);
            if (records) title.gameObject.SetActive(false);
        }
        if (pic == null && !records) return;
        if (pic != null)
        {
            Image pi = UIKit.Image("Death MC", root, Color.white);
            pi.sprite = pic; pi.preserveAspect = true;
            UIKit.Center(pi.rectTransform, new Vector2(620f, 364f), new Vector2(RightX, PictureY));
        }
        if (options != null && options.Length > 0)
        {
            float top = float.MinValue;
            foreach (RectTransform o in options) if (o != null) top = Mathf.Max(top, o.anchoredPosition.y);
            foreach (RectTransform o in options)
                if (o != null) o.anchoredPosition = new Vector2(RightX, o.anchoredPosition.y - top + (pic != null ? OptionsTop : 60f));
        }
        tipAt = new Vector2(RightX, pic != null ? TipY : -200f);
    }

    void OnEnable()
    {
        if (health == null) return;
        health.OnDied += HandleDied;
        health.OnHpChangedBy += NoteCause;
    }

    void OnDisable()
    {
        if (health == null) return;
        health.OnDied -= HandleDied;
        health.OnHpChangedBy -= NoteCause;
    }

    // What dealt the last hit, and the tip that goes with how it ended (GameTips, Resources/Tips.txt).
    string lastCause, tipCondition;

    void NoteCause(float change, string cause)
    {
        if (change < 0f) lastCause = cause;
    }

    // Optional: a stage can say a death shouldn't open this menu (the bird stage's success ending).
    [System.NonSerialized] public System.Func<bool> openWhen;

    void HandleDied()
    {
        if (dying || open) return;
        if (openWhen != null && !openWhen()) return;
        tipCondition = GameTips.Condition(health, lastCause);     // now, while a net or bubble still holds
        StartCoroutine(DeathSequence());
    }

    // A failure with no body to fall (the canister's quick time event): the menu opens at once, no damage dealt.
    public void OpenNow(string cause)
    {
        if (dying || open) return;
        dying = true;
        lastCause = cause;
        tipCondition = GameTips.Condition(health, cause);
        Open();
    }

    // The fish's own death animation (PlayerMovement: roll belly up, float to the
    // surface) plays first, with the world still running. Then the menu opens.
    IEnumerator DeathSequence()
    {
        dying = true;
        PlayerMovement reefFish = health != null ? health.GetComponent<PlayerMovement>() : null;
        if (reefFish != null)
        {
            // Reef: wait until the fish has floated up to the surface, or Max Float Wait, whichever is first
            // (but at least long enough for it to roll belly up).
            float minWait = Mathf.Max(0f, reefFish.deathRollTime);
            for (float t = 0f; t < maxFloatWait && !(reefFish.DeathFloatDone && t >= minWait); t += Time.deltaTime)
                yield return null;
        }
        else if (menuDelay > 0f) yield return new WaitForSeconds(menuDelay);
        Open();
    }

    // ------------------------------------------------------------------ built in code
    // The same menu the editor's "Create Game Over Menu" builds into a scene, for stages that are built in
    // code (the bird stage), so every stage has the same game over screen. Art comes from Resources/UI.
    // Plays a list of pictures once, in real time, and holds the last.
    class FramePlayer : MonoBehaviour
    {
        RawImage image; Texture2D[] frames; float fps, start;
        public void Init(RawImage i, Texture2D[] f, float rate) { image = i; frames = f; fps = rate; start = Time.unscaledTime; }
        void OnEnable() { start = Time.unscaledTime; }
        void Update()
        {
            if (image == null || frames == null) return;
            image.texture = frames[Mathf.Min(frames.Length - 1, (int)((Time.unscaledTime - start) * fps))];
        }
    }

    public static GameOverMenu CreateRuntime(FishHealth fish, string backgroundResource = null, bool stillBackdrop = false)
    {
        Color dimColor = new Color(0.01f, 0.05f, 0.14f, 0.72f);
        Color selFill = new Color(0.2f, 0.5f, 0.82f, 1f);
        Vector2 buttonSize = new Vector2(440f, 84f), cursorSize = new Vector2(72f, 72f);
        const float titleY = 150f, firstY = -130f, spacing = 108f, border = 6f;
        string[] names = { "TRY AGAIN", "RETURN" };
        Font font = UIKit.PixelFont();

        GameObject canvasGO = new GameObject("Game Over Canvas", typeof(RectTransform));
        canvasGO.SetActive(false);
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = UIKit.Rect("Menu", canvasGO.transform);
        UIKit.Stretch(root);
        CanvasGroup fade = root.gameObject.AddComponent<CanvasGroup>();
        // A picture behind the menu (Oceanus: her eyes opening in the dark, from the first cutscene), under a lighter dim.
        // (a folder of frames: they play once, her eyes opening, and stay on the last one)
        Texture2D[] backdrop = string.IsNullOrEmpty(backgroundResource) ? null : Resources.LoadAll<Texture2D>(backgroundResource);
        if (backdrop != null && backdrop.Length > 0)
        {
            System.Array.Sort(backdrop, (a, b) => string.CompareOrdinal(a.name, b.name));
            RawImage pic = UIKit.Rect("Background", root).gameObject.AddComponent<RawImage>();
            pic.texture = backdrop[0]; pic.raycastTarget = false;
            UIKit.Stretch(pic.rectTransform);
            if (!stillBackdrop) pic.gameObject.AddComponent<FramePlayer>().Init(pic, backdrop, 9f);     // still: her eyes stay closed (the first frame)
            dimColor = new Color(0f, 0.02f, 0.08f, 0.3f);
        }
        UIKit.Stretch(UIKit.Image("Dim", root, dimColor).rectTransform);

        Sprite title = Resources.Load<Sprite>("UI/GameOver");
        if (title != null)
        {
            Image ti = UIKit.Image("Title", root, Color.white);
            ti.sprite = title; ti.preserveAspect = true;
            float w = 600f / 0.81f, h = w * title.rect.height / title.rect.width;
            UIKit.Center(ti.rectTransform, new Vector2(w, h), new Vector2(0f, titleY));
        }
        else
        {
            Text tt = UIKit.Text("Title", root, "GAME OVER", 96, Color.white);
            UIKit.Center(tt.rectTransform, new Vector2(1000f, 300f), new Vector2(0f, titleY));
            Outline o = tt.gameObject.AddComponent<Outline>(); o.effectColor = Color.black; o.effectDistance = new Vector2(8f, -8f);
        }

        var rows = new RectTransform[2]; var labels = new Text[2]; var fills = new Image[2]; var arrows = new Graphic[2];
        for (int i = 0; i < 2; i++)
        {
            Image b = UIKit.Image("Button - " + names[i], root, Color.black);
            UIKit.Center(b.rectTransform, buttonSize, new Vector2(0f, firstY - spacing * i));
            Image fill = UIKit.Image("Fill", b.rectTransform, i == 0 ? selFill : Color.white);
            UIKit.Stretch(fill.rectTransform, border);
            UIKit.Round(b); UIKit.Round(fill);
            Text arrow = UIKit.Text("Arrow", b.rectTransform, ">", 32, Color.black, TextAnchor.MiddleLeft);
            arrow.font = font; UIKit.Stretch(arrow.rectTransform); arrow.rectTransform.offsetMin = new Vector2(30f, 0f);
            arrow.enabled = i == 0;
            Text label = UIKit.Text("Label", b.rectTransform, names[i], 32, Color.black);
            label.font = font; UIKit.Stretch(label.rectTransform);
            rows[i] = b.rectTransform; labels[i] = label; fills[i] = fill; arrows[i] = arrow;
        }

        Sprite[] frames = { Resources.Load<Sprite>("UI/cursor_fish1"), Resources.Load<Sprite>("UI/cursor_fish2") };
        Image cursor = UIKit.Image("Fish Cursor", root, Color.white);
        cursor.preserveAspect = true;
        if (frames[0] != null) cursor.sprite = frames[0];
        UIKit.Center(cursor.rectTransform, cursorSize, new Vector2(-buttonSize.x * 0.5f - 24f - cursorSize.x * 0.5f, firstY));

        GameOverMenu menu = canvasGO.AddComponent<GameOverMenu>();
        menu.health = fish;
        menu.menuRoot = root.gameObject;
        menu.fade = fade;
        menu.options = rows; menu.labels = labels; menu.fills = fills; menu.arrows = arrows;
        menu.selectedFill = selFill; menu.unselectedFill = Color.white;
        menu.cursor = cursor.rectTransform; menu.cursorImage = cursor;
        menu.cursorFrames = System.Array.FindAll(frames, f => f != null);
        menu.cursorGap = 24f; menu.cursorBob = 6f;
        canvasGO.SetActive(true);   // Awake hides the menu; OnEnable listens for the death
        return menu;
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
        if (menuRoot != null) GameTips.Show(menuRoot.transform, GameTips.Next(tipCondition), tipAt);
        if (menuRoot != null && EndlessRun.Active) RecordsPanel.Show(menuRoot.transform, SceneManager.GetActiveScene().name);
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
                       "Add it under File > Build Profiles, or run Oceanus > Scene Setup (already done) > Create Game Over Menu again.");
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
