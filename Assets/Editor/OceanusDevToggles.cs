using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Testing switches under "Oceanus > Dev". They only affect the editor, never a built game.
//   Skip Intro Cutscene   : START GAME always goes straight to the first level
//   Play From Main Menu   : pressing Play starts at the main menu, whatever scene is open
//   Skip Shark Chase      : the first level is the Reef instead of the chase
//   Skip Chase Tutorial   : the chase starts right away, no shark reveal or tutorial pauses
//   Reset First Play      : the intro and the chase tutorial play again
[InitializeOnLoad]
public static class OceanusDevToggles
{
    const string SkipIntroMenu = "Oceanus/Dev/Skip Intro Cutscene";
    const string PlayFromMenuMenu = "Oceanus/Dev/Play From Main Menu";
    const string PlayFromMenuKey = "Oceanus.Dev.PlayFromMenu";
    const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

    static OceanusDevToggles()
    {
        // Play-mode start scene isn't remembered between editor sessions, so reapply it.
        EditorApplication.delayCall += ApplyPlayFromMenu;
    }

    [MenuItem(SkipIntroMenu, false, 120)]
    static void ToggleSkipIntro()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevSkipIntroKey, false);
        EditorPrefs.SetBool(SceneFlow.DevSkipIntroKey, on);
        Debug.Log(on ? "Dev: intro cutscene will be skipped." : "Dev: intro cutscene plays on first play again.");
    }

    [MenuItem(SkipIntroMenu, true)]
    static bool ToggleSkipIntroCheck()
    {
        Menu.SetChecked(SkipIntroMenu, EditorPrefs.GetBool(SceneFlow.DevSkipIntroKey, false));
        return true;
    }

    [MenuItem(PlayFromMenuMenu, false, 121)]
    static void TogglePlayFromMenu()
    {
        bool on = !EditorPrefs.GetBool(PlayFromMenuKey, true);
        EditorPrefs.SetBool(PlayFromMenuKey, on);
        ApplyPlayFromMenu();
        Debug.Log(on ? "Dev: Play now starts at the main menu." : "Dev: Play starts in the open scene.");
    }

    [MenuItem(PlayFromMenuMenu, true)]
    static bool TogglePlayFromMenuCheck()
    {
        Menu.SetChecked(PlayFromMenuMenu, EditorPrefs.GetBool(PlayFromMenuKey, true));
        return true;
    }

    const string SkipChaseMenu = "Oceanus/Dev/Skip Shark Chase (start in Reef)";
    const string SkipChaseTutorialMenu = "Oceanus/Dev/Skip Chase Tutorial";

    [MenuItem(SkipChaseMenu, false, 122)]
    static void ToggleSkipChase()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevSkipChaseKey, false);
        EditorPrefs.SetBool(SceneFlow.DevSkipChaseKey, on);
        Debug.Log(on ? "Dev: START GAME / the intro now go straight to the Reef." : "Dev: the shark chase is the first level again.");
    }

    [MenuItem(SkipChaseMenu, true)]
    static bool ToggleSkipChaseCheck()
    {
        Menu.SetChecked(SkipChaseMenu, EditorPrefs.GetBool(SceneFlow.DevSkipChaseKey, false));
        return true;
    }

    [MenuItem(SkipChaseTutorialMenu, false, 123)]
    static void ToggleSkipChaseTutorial()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevSkipChaseTutorialKey, false);
        EditorPrefs.SetBool(SceneFlow.DevSkipChaseTutorialKey, on);
        Debug.Log(on ? "Dev: the chase starts right away (no shark reveal, no tutorial pauses)."
                     : "Dev: the chase plays its shark reveal and tutorial again.");
    }

    [MenuItem(SkipChaseTutorialMenu, true)]
    static bool ToggleSkipChaseTutorialCheck()
    {
        Menu.SetChecked(SkipChaseTutorialMenu, EditorPrefs.GetBool(SceneFlow.DevSkipChaseTutorialKey, false));
        return true;
    }

    [MenuItem("Oceanus/Dev/Reset First Play (show intro again)", false, 160)]
    static void ResetFirstPlay()
    {
        SceneFlow.ResetIntroSeen();
        ChaseDirector.ResetTutorial();
        Debug.Log("Dev: first play reset. The intro and the chase tutorial play again.");
    }

    // Plays only the scene that's open right now (skipping the main menu), just this once.
    // Shortcut: Cmd+Alt+P. The normal Play button still starts at the main menu.
    [MenuItem("Oceanus/Dev/Test Open Scene Only %&p", false, 100)]
    static void TestOpenScene()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.playModeStateChanged -= RestoreAfterTest;
        EditorApplication.playModeStateChanged += RestoreAfterTest;
        EditorApplication.isPlaying = true;
    }

    // Plays the scene that is open right now, just this once (used by the stage test shortcuts).
    public static void PlayOpenSceneOnce()
    {
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.playModeStateChanged -= RestoreAfterTest;
        EditorApplication.playModeStateChanged += RestoreAfterTest;
        EditorApplication.isPlaying = true;
    }

    static void RestoreAfterTest(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= RestoreAfterTest;
        ApplyPlayFromMenu();
    }

    static void ApplyPlayFromMenu()
    {
        bool on = EditorPrefs.GetBool(PlayFromMenuKey, true);
        SceneAsset menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath);
        EditorSceneManager.playModeStartScene = on ? menu : null;
        if (on && menu == null)
            Debug.LogWarning("Dev: 'Play From Main Menu' is on, but there's no MainMenu scene yet. " +
                             "Run Oceanus > Setup (already done) > Create Main Menu + Intro.");
    }

    // ---- Progress & Catalog ----
    const string UnlockAllMenu = "Oceanus/Dev/Unlock All Regions + Catalog";

    [MenuItem(UnlockAllMenu, false, 161)]
    static void ToggleUnlockAll()
    {
        bool on = !EditorPrefs.GetBool(Progress.DevUnlockAllKey, false);
        EditorPrefs.SetBool(Progress.DevUnlockAllKey, on);
        Debug.Log(on ? "Dev: every Endless stage and Catalog page shows as unlocked."
                     : "Dev: Endless stages and the Catalog use your real progress again.");
    }

    [MenuItem(UnlockAllMenu, true)]
    static bool ToggleUnlockAllCheck()
    {
        Menu.SetChecked(UnlockAllMenu, EditorPrefs.GetBool(Progress.DevUnlockAllKey, false));
        return true;
    }

    [MenuItem("Oceanus/Dev/Reset Progress (catalog, unlocks, bests)", false, 162)]
    static void ResetProgress()
    {
        if (!EditorUtility.DisplayDialog("Reset Progress",
                "Forget every Catalog discovery, stage completion and Endless best on this computer?", "Reset", "Cancel"))
            return;
        Catalog.ResetAll();
        ReefCoralGuide.ResetAll();
        Progress.ResetAll(SceneFlow.Chase, SceneFlow.Game, "Overfishing", "Oceanus");
        Debug.Log("Dev: Catalog, stage completions and Endless bests were reset.");
    }

    const string TitleCardMenu = "Oceanus/Dev/Play Title Card When Reef Starts";

    [MenuItem(TitleCardMenu, false, 124)]
    static void ToggleTitleCard()
    {
        bool on = !EditorPrefs.GetBool(SceneFlow.DevForceTitleCardKey, false);
        EditorPrefs.SetBool(SceneFlow.DevForceTitleCardKey, on);
        Debug.Log(on ? "Dev: the OCEANUS title card plays every time the Reef loads."
                     : "Dev: the title card only plays after finishing the shark chase.");
    }

    [MenuItem(TitleCardMenu, true)]
    static bool ToggleTitleCardCheck()
    {
        Menu.SetChecked(TitleCardMenu, EditorPrefs.GetBool(SceneFlow.DevForceTitleCardKey, false));
        return true;
    }
}
