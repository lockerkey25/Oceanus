using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Main menu: fades in over the live aquarium, then
//   START GAME : fades to black, then the intro, then the story (first time only)
//   CONTINUE   : once the player has been into the story: back to the stage they were last in
//                (shown beside it, e.g. "STAGE 2 - CORAL REEF"). Replaces START GAME.
//   STAGE SELECT: added under CONTINUE once stage 1 is completed: pick any opened story stage
//   ENDLESS    : the stage map; stages open once their story stage is completed
//   CATALOG    : everything the player has discovered so far
//   OPTIONS    : audio settings
// Each button is recognised by its label text, so the order of the buttons can change.
// Built by "Oceanus > Scene Setup (already done) > Create Main Menu + Intro"; ENDLESS and CATALOG are added by
// "Oceanus > Scene Setup (already done) > Set Up Catalog + Endless Mode".
public class MainMenu : MonoBehaviour
{
    public MenuSelector selector;
    [Tooltip("Full-screen black layer used for fading in and out.")]
    public CanvasGroup fade;
    [Tooltip("Short message shown under the buttons.")]
    public Text toast;
    [Tooltip("Options panel. Opened by the OPTIONS button. Wired by Oceanus > Scene Setup (already done) > Set Up Audio.")]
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
    const string ContinueLabel = "CONTINUE";
    const string StageSelectLabel = "STAGE SELECT";

    [Tooltip("Once the player has been into the story, START GAME becomes CONTINUE (back to the last stage played)\n" +
             "and STAGE SELECT is its own option under it. Off = the old START GAME (which opened the stage select).")]
    public bool continueOption = true;

    // "STAGE 2 - CORAL REEF" when CONTINUE is shown (the canister menu shows it too), else null.
    public string ContinueCaption { get; private set; }
    private bool storyOptionsReady;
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
        EnsureStoryOptions();

        // The same textured shafts as the stages, tinted blue (DepthFX.raysColor), not a thin white wash.
        DepthFX fx = FindAnyObjectByType<DepthFX>(FindObjectsInactive.Include);
        if (fx != null && !fx.raysFan) { fx.godRays = true; fx.raysIntensity = Mathf.Max(fx.raysIntensity, 0.4f); fx.raysDepthFade = 0f; }
    }

    // START GAME -> CONTINUE (+ caption), and a STAGE SELECT button copied from it right below (the
    // buttons under it move down one row). Runs once; the canister menu calls it too before reading
    // the labels, whichever wakes first.
    public void EnsureStoryOptions()
    {
        if (storyOptionsReady) return;
        storyOptionsReady = true;
        if (!continueOption || selector == null || selector.options == null || selector.labels == null) return;
        if (!SceneFlow.HasStoryProgress) return;   // first time: plain START GAME
        int start = IndexOfLabel(StartLabel);
        if (start < 0) return;

        ContinueCaption = EndlessMenu.StageCaption(SceneFlow.ContinueStage);
        selector.labels[start].text = ContinueLabel;
        if (Progress.IsCompleted(SceneFlow.Chase)) InsertOptionAfter(start, StageSelectLabel);
        AddCaption(selector.options[start], ContinueCaption);
    }

    int IndexOfLabel(string label)
    {
        for (int i = 0; i < selector.labels.Length; i++)
            if (selector.labels[i] != null && selector.labels[i].text.Trim().ToUpperInvariant() == label) return i;
        return -1;
    }

    // A small line to the right of a button.
    static void AddCaption(RectTransform button, string text)
    {
        if (button == null || string.IsNullOrEmpty(text)) return;
        Text t = UIKit.Text("Continue Caption", button, text, 16, new Color(1f, 0.88f, 0.55f, 1f), TextAnchor.MiddleLeft);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        t.rectTransform.pivot = new Vector2(0f, 0.5f);
        t.rectTransform.sizeDelta = new Vector2(420f, 30f);
        t.rectTransform.anchoredPosition = new Vector2(18f, 0f);
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
    }

    // Copies button `index` (with its label, fill and arrow) into the row below it and moves the
    // buttons under it down one row.
    void InsertOptionAfter(int index, string label)
    {
        RectTransform src = selector.options[index];
        if (src == null) return;
        int count = selector.options.Length;
        float step = count > 1 && selector.options[0] != null && selector.options[1] != null
            ? selector.options[1].anchoredPosition.y - selector.options[0].anchoredPosition.y
            : -(src.rect.height + 16f);

        RectTransform copy = Instantiate(src, src.parent);
        copy.name = "Button - " + label;
        copy.SetSiblingIndex(src.GetSiblingIndex() + 1);
        Text copyLabel = Twin(src, copy, selector.labels[index]);
        if (copyLabel == null) { Destroy(copy.gameObject); Debug.LogWarning("MainMenu: couldn't copy the START button for STAGE SELECT."); return; }
        copyLabel.text = label;
        Image copyFill = selector.fills != null && index < selector.fills.Length ? Twin(src, copy, selector.fills[index]) : null;
        Graphic copyArrow = selector.arrows != null && index < selector.arrows.Length ? Twin(src, copy, selector.arrows[index]) : null;

        copy.anchoredPosition = src.anchoredPosition + new Vector2(0f, step);
        for (int i = index + 1; i < count; i++)
            if (selector.options[i] != null) selector.options[i].anchoredPosition += new Vector2(0f, step);

        selector.options = Insert(selector.options, index + 1, copy);
        selector.labels = Insert(selector.labels, index + 1, copyLabel);
        if (selector.fills != null && selector.fills.Length == count) selector.fills = Insert(selector.fills, index + 1, copyFill);
        if (selector.arrows != null && selector.arrows.Length == count) selector.arrows = Insert(selector.arrows, index + 1, copyArrow);
        selector.Select(selector.Selected, true);
    }

    // The same component in the copy (found by its path under the button).
    static T Twin<T>(Transform srcRoot, Transform copyRoot, T part) where T : Component
    {
        if (part == null) return null;
        var path = new System.Collections.Generic.List<int>();
        Transform t = part.transform;
        while (t != null && t != srcRoot) { path.Add(t.GetSiblingIndex()); t = t.parent; }
        if (t == null) return null;   // not inside the button
        Transform c = copyRoot;
        for (int i = path.Count - 1; i >= 0; i--)
        {
            if (path[i] >= c.childCount) return null;
            c = c.GetChild(path[i]);
        }
        return c.GetComponent<T>();
    }

    static T[] Insert<T>(T[] array, int at, T item)
    {
        var list = new System.Collections.Generic.List<T>(array);
        list.Insert(Mathf.Clamp(at, 0, list.Count), item);
        return list.ToArray();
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
                // A first-time player goes straight in. (With Continue Option off, the old behaviour: once
                // stage 1 is completed, START GAME opens the stage select.)
                if (!continueOption && stageMenu != null && Progress.IsCompleted(SceneFlow.Chase)) OpenPanel(() => stageMenu.Open());
                else if (!PlayerName.Asked) AskName();
                else StartCoroutine(FadeAndGo(SceneFlow.StartGame));
                break;
            case ContinueLabel: StartCoroutine(FadeAndGo(SceneFlow.ContinueStory)); break;
            case StageSelectLabel: if (stageMenu != null) OpenPanel(() => stageMenu.Open()); break;
            case EndlessLabel: OpenPanel(() => endlessMenu.Open()); break;
            case CatalogLabel: OpenPanel(() => catalogMenu.Open()); break;
            case OptionsLabel: OpenOptions(); break;
        }
    }

    // Before the very first story: what are you called? Done (with or without a name) starts it; backing out
    // returns to the menu, and the question comes again next time. OPTIONS > NAME changes it later.
    void AskName()
    {
        if (selector != null) selector.interactable = false;
        NameEntry.Show("ENTER YOUR CHARACTER'S NAME", done =>
        {
            if (done) StartCoroutine(FadeAndGo(SceneFlow.StartGame));
            else OnPanelClosed();
        });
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
    // menu still works before Oceanus > Scene Setup (already done) > Set Up Audio has been run.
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
