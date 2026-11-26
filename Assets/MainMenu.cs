using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Main menu: fades in over the live aquarium, then
//   START GAME : fades to black, then the intro, then the story
//   ENDLESS    : the stage map; stages open once their story stage is completed
//   CATALOG    : everything the player has discovered so far
//   OPTIONS    : audio settings
// Each button is recognised by its label text, so the order of the buttons can change.
// Built by "Oceanus > Setup (already done) > Create Main Menu + Intro"; ENDLESS and CATALOG are added by
// "Oceanus > Setup (already done) > Set Up Catalog + Endless Mode".
public class MainMenu : MonoBehaviour
{
    public MenuSelector selector;
    [Tooltip("Full-screen black layer used for fading in and out.")]
    public CanvasGroup fade;
    [Tooltip("Short message shown under the buttons.")]
    public Text toast;
    [Tooltip("Options panel. Opened by the OPTIONS button. Wired by Oceanus > Setup (already done) > Set Up Audio.")]
    public OptionsMenu optionsMenu;
    [Tooltip("Endless stage map. Created automatically if left empty.")]
    public EndlessMenu endlessMenu;
    [Tooltip("Normal-mode stage select (same map as Endless). Created automatically.")]
    public EndlessMenu stageMenu;
    [Tooltip("Catalog list. Created automatically if left empty.")]
    public CatalogMenu catalogMenu;

    public float fadeTime = 0.6f;
    public float toastTime = 1.6f;
    public string optionsMessage = "OPTIONS - COMING SOON";

    // Button labels (matched case-insensitively).
    const string StartLabel = "START GAME";
    const string EndlessLabel = "ENDLESS";
    const string CatalogLabel = "CATALOG";
    const string OptionsLabel = "OPTIONS";

    private bool leaving;
    private float toastTimer;

    void Awake()
    {
        Time.timeScale = 1f;  // in case we arrived from a paused game over screen
        SceneFlow.ClearEndless();
        if (fade != null) { fade.alpha = 1f; fade.blocksRaycasts = false; }
        if (toast != null) toast.enabled = false;
        if (optionsMenu != null) optionsMenu.Close();  // hidden until OPTIONS is chosen

        // These two build their own UI, so they need no scene setup.
        if (endlessMenu == null) endlessMenu = new GameObject("Endless Menu").AddComponent<EndlessMenu>();
        if (catalogMenu == null) catalogMenu = new GameObject("Catalog Menu").AddComponent<CatalogMenu>();
        if (stageMenu == null) { stageMenu = new GameObject("Stage Select").AddComponent<EndlessMenu>(); stageMenu.storyMode = true; }
    }

    // After MusicStarter's Start (which starts the ambience), so the menu theme wins.
    void Start() => StartCoroutine(MenuMusicNextFrame());
    IEnumerator MenuMusicNextFrame()
    {
        yield return null;
        AudioManager.PlayMenuMusic();
    }

    void OnEnable()
    {
        if (selector != null) selector.Confirmed += OnConfirmed;
        if (optionsMenu != null) optionsMenu.Closed += OnPanelClosed;
        if (endlessMenu != null)
        {
            endlessMenu.Closed += OnPanelClosed;
            endlessMenu.RegionChosen += OnRegionChosen;
        }
        if (catalogMenu != null) catalogMenu.Closed += OnPanelClosed;
        if (stageMenu != null)
        {
            stageMenu.Closed += OnPanelClosed;
            stageMenu.RegionChosen += OnStageChosen;
        }
    }

    void OnDisable()
    {
        if (selector != null) selector.Confirmed -= OnConfirmed;
        if (optionsMenu != null) optionsMenu.Closed -= OnPanelClosed;
        if (endlessMenu != null)
        {
            endlessMenu.Closed -= OnPanelClosed;
            endlessMenu.RegionChosen -= OnRegionChosen;
        }
        if (catalogMenu != null) catalogMenu.Closed -= OnPanelClosed;
        if (stageMenu != null)
        {
            stageMenu.Closed -= OnPanelClosed;
            stageMenu.RegionChosen -= OnStageChosen;
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (!leaving && fade != null && fade.alpha > 0f)
            fade.alpha = Mathf.MoveTowards(fade.alpha, 0f, fadeTime > 0f ? dt / fadeTime : 1f);

        if (toast != null && toast.enabled)
        {
            toastTimer -= dt;
            Color c = toast.color;
            c.a = Mathf.Clamp01(toastTimer / 0.3f);  // fade out over the last 0.3 s
            toast.color = c;
            if (toastTimer <= 0f) toast.enabled = false;
        }
    }

    void OnConfirmed(int option)
    {
        if (leaving) return;

        switch (LabelOf(option))
        {
            case StartLabel:
                // A first-time player goes straight in. Once stage 1 is completed, START GAME opens
                // the stage select (each stage opens when the one before it is completed).
                if (stageMenu != null && Progress.IsCompleted(SceneFlow.Chase)) OpenPanel(() => stageMenu.Open());
                else StartCoroutine(FadeAndGo(SceneFlow.StartGame));
                break;
            case EndlessLabel: OpenPanel(() => endlessMenu.Open()); break;
            case CatalogLabel: OpenPanel(() => catalogMenu.Open()); break;
            case OptionsLabel: OpenOptions(); break;
        }
    }

    // The button's label text, upper-case. Falls back to the original two-button order
    // (START GAME, OPTIONS) if the scene hasn't been updated yet.
    string LabelOf(int option)
    {
        if (selector != null && selector.labels != null && option >= 0 && option < selector.labels.Length &&
            selector.labels[option] != null)
            return selector.labels[option].text.Trim().ToUpperInvariant();
        return option == 0 ? StartLabel : OptionsLabel;
    }

    // Opens a panel on top of the menu and hands control to it until it closes.
    void OpenPanel(System.Action open)
    {
        if (selector != null) selector.interactable = false;
        open();
    }

    // Open the options panel if it exists; otherwise fall back to the old toast so the
    // menu still works before Oceanus > Setup (already done) > Set Up Audio has been run.
    void OpenOptions()
    {
        if (optionsMenu == null) { ShowToast(optionsMessage); return; }
        OpenPanel(() => optionsMenu.Open());
    }

    // Hand control back to the main menu list when a panel closes. Waits one frame, so the
    // key press or click that closed the panel (Enter on BACK, a click) isn't also read by
    // the main menu, which would pick the same button again and reopen the panel.
    void OnPanelClosed()
    {
        if (leaving) return;
        StartCoroutine(EnableSelectorNextFrame());
    }

    IEnumerator EnableSelectorNextFrame()
    {
        yield return null;
        if (selector != null && !leaving) selector.interactable = true;
    }

    void OnRegionChosen(string region)
    {
        if (leaving) return;
        endlessMenu.Hide();  // so it doesn't sit on top of the fade
        StartCoroutine(FadeAndGo(() => SceneFlow.StartEndless(region)));
    }

    void OnStageChosen(string stage)
    {
        if (leaving) return;
        stageMenu.Hide();
        StartCoroutine(FadeAndGo(() => SceneFlow.StartStoryAt(stage)));
    }

    IEnumerator FadeAndGo(System.Action go)
    {
        leaving = true;
        if (selector != null) selector.interactable = false;

        if (fade != null)
        {
            while (fade.alpha < 1f)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, 1f, fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f);
                yield return null;
            }
        }
        go();
    }

    void ShowToast(string message)
    {
        if (toast == null) return;
        toast.text = message;
        toast.enabled = true;
        toastTimer = toastTime;
    }
}
