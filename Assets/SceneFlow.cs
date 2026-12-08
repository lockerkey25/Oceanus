using UnityEngine;
using UnityEngine.SceneManagement;

// One place for moving between scenes:
//   Main Menu -> Intro -> Shark Chase (first level) -> Reef (later)
//   Game Over "try again" -> same scene, "return" -> Main Menu
// START GAME always plays the intro (in the editor: Oceanus > Test Shortcuts > Skip Intro Cutscene skips it).
// The story stage last played is saved for the main menu's CONTINUE.
public static class SceneFlow
{
    public const string MainMenu = "MainMenu";
    public const string CanisterMenu = "MainMenuCanister";   // prototype menu, see VisualSettings

    // The menu scene to load: the canister prototype when it's switched on and built, else the original.
    public static string MenuScene => VisualSettings.CanisterMenuOn && CanLoad(CanisterMenu) ? CanisterMenu : MainMenu;
    public static bool IsMainMenu(string scene) => scene == MainMenu || scene == CanisterMenu;

    // A build starts in MainMenu (first in Build Settings); hop to the canister menu if it's switched on.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void RedirectFirstMenu()
    {
        if (SceneManager.GetActiveScene().name == MainMenu && MenuScene != MainMenu) SceneManager.LoadScene(MenuScene);
    }
    public const string Intro = "Intro";
    public const string Chase = "SharkChase";  // first level: the shark chase + tutorial
    public const string Game = "Reef";
    public const string Bird = "Overfishing";  // stage 3: the bird, shown as OIL SPILL (the scene and saves keep this old name)
    public const string Whale = "Whale";       // after the bird: the whale conversation
    public const string Oceanus = "Oceanus";   // stage 4: the goddess, then the endings

    const string IntroSeenKey = "Oceanus.IntroSeen";
    public const string DevSkipIntroKey = "Oceanus.Dev.SkipIntro";                  // dev switch (DevFlags)
    public const string DevSkipChaseTutorialKey = "Oceanus.Dev.SkipChaseTutorial";  // dev switch (DevFlags)

    // Where the game starts after the intro: the shark chase (the Reef if the chase scene is missing).
    // (The old "Skip Shark Chase" switch is gone: use Oceanus > Play > Coral Reef, or the stage select.)
    public static string FirstLevel => CanLoad(Chase) ? Chase : Game;

    // ---- Endless mode ----
    // Set when a stage is started from ENDLESS in the main menu. The chase reads it to
    // skip its tutorial, drop the shelter ending and count distance.
    public static bool Endless { get; private set; }
    public static string EndlessRegion { get; private set; }

    public static void StartEndless(string region)
    {
        Endless = true;
        EndlessRegion = region;
        Load(region);  // a region's id is its scene name
    }

    public static void ClearEndless()
    {
        Endless = false;
        EndlessRegion = null;
    }

    // Domain reload is off in this project, so statics survive pressing Stop.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { ClearEndless(); TitleCardPending = false; }

    // Set by the chase ending; the Reef reads it to play the OCEANUS title card once.
    public static bool TitleCardPending;
    public const string DevForceTitleCardKey = "Oceanus.Dev.ForceTitleCard";   // dev switch (DevFlags)
    public static bool DevForceTitleCard => EditorPref(DevForceTitleCardKey);
    // Bird stage (Overfishing) testing, editor only.
    public const string DevQuickNetKey = "Oceanus.Dev.QuickNet";
    public const string DevBirdNearEndKey = "Oceanus.Dev.BirdNearEnd";
    // Oceanus > Play > The Credits: one-shot, the next story bird stage plays the credits at once (dev).
    public const string DevCreditsKey = "Oceanus.Dev.Credits";
    public static bool TakeDevCredits() => DevFlags.Take(DevCreditsKey);
    // Oceanus > Play > The Good Ending: one-shot, like The Credits but with the good ending's film first (dev).
    public const string DevGoodEndingKey = "Oceanus.Dev.GoodEnding";
    public static bool TakeDevGoodEnding() => DevFlags.Take(DevGoodEndingKey);
    // Oceanus > Play > The Finale: one-shot, the Oceanus scene goes straight to the culmination (dev).
    public const string DevFinaleKey = "Oceanus.Dev.Finale";
    public static bool TakeDevFinale() => DevFlags.Take(DevFinaleKey);
    // Oceanus > Play > The Last ATONE: one-shot, the fight opens with one piece of trash left, next to the turtle.
    public const string DevLastKnotKey = "Oceanus.Dev.LastKnot";
    public static bool TakeDevLastKnot() => DevFlags.Take(DevLastKnotKey);
    public static bool DevQuickNet => EditorPref(DevQuickNetKey);
    public static bool DevBirdNearEnd => EditorPref(DevBirdNearEndKey);
    public static bool DevSkipChaseTutorial => EditorPref(DevSkipChaseTutorialKey);

    static bool EditorPref(string key) => DevFlags.Get(key);   // (the editor menu, or the in-game dev tools)

    public static bool IntroSeen => PlayerPrefs.GetInt(IntroSeenKey, 0) == 1;

    public static void MarkIntroSeen()
    {
        PlayerPrefs.SetInt(IntroSeenKey, 1);
        PlayerPrefs.Save();
    }

    public static void ResetIntroSeen()
    {
        PlayerPrefs.DeleteKey(IntroSeenKey);
        PlayerPrefs.Save();
    }

    // Testing switch. Off in a built game unless the dev tools turn it on.
    public static bool DevSkipIntro => DevFlags.Get(DevSkipIntroKey);

    // "Start game": always plays the intro, every time. (The editor-only dev toggle
    // Oceanus > Test Shortcuts > Skip Intro Cutscene can still bypass it while testing.)
    public static void StartGame()
    {
        ClearEndless();
        bool playIntro = !DevSkipIntro && CanLoad(Intro);
        // (Tutorials are taught once, ever: see Tutorials. Starting again does not bring them back.)
        Karma.ResetRun();               // a new story starts with no karma
        Load(playIntro ? Intro : FirstLevel);
    }

    // Normal (story) mode from the STAGE SELECT: stage 1 is the usual start (intro + chase); a later
    // stage loads straight in, as if the player had just arrived from the stage before it.
    public static void StartStoryAt(string stage)
    {
        if (stage == Chase) { StartGame(); return; }
        ClearEndless();
        // (karma is not wiped: stages played before keep theirs until a new survived play overwrites it)
        if (stage == Game) TitleCardPending = true;   // the Reef opens with its OCEANUS title card, like after the chase
        Load(stage);
    }

    // ------------------------------------------------------------------ continue (story)
    // The story stage the player was last in is saved whenever one loads (not in Endless), so the main
    // menu's CONTINUE goes back there.
    const string CurrentStageKey = "Oceanus.Progress.CurrentStage";
    public static readonly string[] StoryStages = { Chase, Game, Bird, Whale, Oceanus };

    static bool startScenePassed;   // the scene Play started in (editor stage tests) never moves the save

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void HookStageSave()
    {
        startScenePassed = false;
        SceneManager.sceneLoaded -= SaveStage;
        SceneManager.sceneLoaded += SaveStage;
    }

    // The dev tools jumping to a screen: that load doesn't move CONTINUE.
    public static void SkipNextStageSave() => startScenePassed = false;

    static void SaveStage(Scene scene, LoadSceneMode mode)
    {
        // A built game always starts at the main menu, so this only skips editor launches straight into a
        // stage (Oceanus > Play > Bird Stage etc.): testing a stage used to make CONTINUE go there.
        bool first = !startScenePassed;
        startScenePassed = true;
        if (first) return;
        if (Endless || System.Array.IndexOf(StoryStages, scene.name) < 0) return;
        PlayerPrefs.SetString(CurrentStageKey, scene.name);
        PlayerPrefs.Save();
    }

    // Has this player been into the story before (so the menu shows CONTINUE instead of START GAME)?
    public static bool HasStoryProgress => Progress.IsCompleted(Chase) || SavedStage != null;

    // The saved stage, only if the story could really have got there (the stage before it is completed).
    // A save left behind by an editor test (e.g. "Overfishing" with nothing completed) is ignored.
    static string SavedStage
    {
        get
        {
            string saved = PlayerPrefs.GetString(CurrentStageKey, "");
            int i = System.Array.IndexOf(StoryStages, saved);
            if (i < 0 || !CanLoad(saved)) return null;
            return i == 0 || Progress.IsCompleted(StoryStages[i - 1]) ? saved : null;
        }
    }

    // Where CONTINUE goes: the last story stage played, or else the furthest one opened.
    public static string ContinueStage
    {
        get
        {
            string saved = SavedStage;
            if (saved != null) return saved;
            for (int i = StoryStages.Length - 1; i > 0; i--)
                if (Progress.IsCompleted(StoryStages[i - 1]) && CanLoad(StoryStages[i])) return StoryStages[i];
            return Chase;
        }
    }

    // CONTINUE keeps the karma earned so far (the endings depend on it); picking a stage starts fresh.
    public static void ContinueStory()
    {
        string stage = ContinueStage;
        if (stage == Chase) { StartGame(); return; }
        ClearEndless();
        if (stage == Game) TitleCardPending = true;
        Load(stage);
    }

    public static void ClearContinue() { PlayerPrefs.DeleteKey(CurrentStageKey); PlayerPrefs.Save(); }

    // Called when the intro ends: the chase plays its tutorial right after the cutscene.
    public static void LoadFirstLevel()
    {
        ClearEndless();
        Load(FirstLevel);
    }
    public static void LoadGame() => Load(Game);
    public static void LoadMainMenu() => Load(MenuScene);

    public static bool CanLoad(string scene) => Application.CanStreamedLevelBeLoaded(scene);

    static void Load(string scene)
    {
        Time.timeScale = 1f;
        if (!CanLoad(scene))
        {
            Debug.LogError($"SceneFlow: '{scene}' isn't in Build Settings. Run Oceanus > Scene Setup (already done) > Create Main Menu + Intro.");
            return;
        }
        SceneManager.LoadScene(scene);
    }
}
