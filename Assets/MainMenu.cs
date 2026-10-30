using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Main menu: fades in over the live aquarium, then
//   START GAME : fades to black, then the intro (first play only) or the game
//   OPTIONS    : placeholder, shows "coming soon"
// Built by "Oceanus > Create Main Menu + Intro".
public class MainMenu : MonoBehaviour
{
    public MenuSelector selector;
    [Tooltip("Full-screen black layer used for fading in and out.")]
    public CanvasGroup fade;
    [Tooltip("Short message shown under the buttons.")]
    public Text toast;
    [Tooltip("Options panel. Opened by the OPTIONS button. Wired by Oceanus > Set Up Audio.")]
    public OptionsMenu optionsMenu;

    public float fadeTime = 0.6f;
    public float toastTime = 1.6f;
    public string optionsMessage = "OPTIONS - COMING SOON";

    const int StartGameOption = 0;
    const int OptionsOption = 1;

    private bool leaving;
    private float toastTimer;

    void Awake()
    {
        Time.timeScale = 1f;  // in case we arrived from a paused game over screen
        if (fade != null) { fade.alpha = 1f; fade.blocksRaycasts = false; }
        if (toast != null) toast.enabled = false;
        if (optionsMenu != null) optionsMenu.Close();  // hidden until OPTIONS is chosen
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
        if (optionsMenu != null) optionsMenu.Closed += OnOptionsClosed;
    }

    void OnDisable()
    {
        if (selector != null) selector.Confirmed -= OnConfirmed;
        if (optionsMenu != null) optionsMenu.Closed -= OnOptionsClosed;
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
        if (option == StartGameOption) StartCoroutine(StartGame());
        else if (option == OptionsOption) OpenOptions();
    }

    // Open the options panel if it exists; otherwise fall back to the old toast so the
    // menu still works before Oceanus > Set Up Audio has been run.
    void OpenOptions()
    {
        if (optionsMenu == null) { ShowToast(optionsMessage); return; }
        if (selector != null) selector.interactable = false;
        optionsMenu.Open();
    }

    // Hand control back to the main menu list when the options panel closes.
    void OnOptionsClosed()
    {
        if (selector != null) selector.interactable = true;
    }

    IEnumerator StartGame()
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
        SceneFlow.StartGame();
    }

    void ShowToast(string message)
    {
        if (toast == null) return;
        toast.text = message;
        toast.enabled = true;
        toastTimer = toastTime;
    }
}
