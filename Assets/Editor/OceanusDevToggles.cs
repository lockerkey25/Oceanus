using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Everything for testing, under the Oceanus menu. Editor only: a built game never sees any of it.
//
//   Oceanus > Play
//       From Main Menu (on/off)   pressing Play starts at the main menu, whatever scene is open
//       Open Scene Only  Cmd+Alt+P plays just the open scene, this once
//       Shark Chase / Coral Reef / Bird Stage / Whale / Oceanus / The Credits   open that stage (or the ending credits) and play it, this once
//   Oceanus > Test Shortcuts      on/off switches that bend the game for testing (all off = the real game)
//       Skip Intro Cutscene, Skip Chase Tutorial, Reef Title Card Every Time, Reef Net Comes Quickly,
//       Bird Stage Starts Near The End, Unlock Everything (stages + catalog), Turn All Off
//   Oceanus > Save Data
//       Reset To First Run        wipes this computer's save and turns every shortcut off: the next Play is
//                                 exactly a new player's first run (intro, tutorials, START GAME, no unlocks)
//       Reset Story Progress Only stages, CONTINUE, catalog, karma and bests (keeps audio and menu settings)
//       Karma: Give Enough For Good Ending / Karma: Reset To 0   (in or out of Play; START GAME wipes karma)
//       Show Saved Data           prints what's saved to the Console
//
// Stage launches from Play don't change the CONTINUE stage (SceneFlow ignores the scene Play started in),
// so testing a stage doesn't move a tester's story save.
[InitializeOnLoad]
public static class OceanusDevToggles
{
    const string PlayFromMenuKey = "Oceanus.Dev.PlayFromMenu";
    const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
    const string ChasePath = "Assets/Scenes/SharkChase.unity";
    const string ReefPath = "Assets/Scenes/Reef.unity";
    const string BirdPath = "Assets/Scenes/Overfishing.unity";
    const string WhalePath = "Assets/Scenes/Whale.unity";
    const string OceanusPath = "Assets/Scenes/Oceanus.unity";

    // Old switches that were removed from the menu. Cleared once, so one left on can't keep bending the game.
    static readonly string[] RetiredKeys = { "Oceanus.Dev.SkipChase" };

    static OceanusDevToggles()
    {
        foreach (string k in RetiredKeys) if (EditorPrefs.HasKey(k)) EditorPrefs.DeleteKey(k);
        // The play-mode start scene isn't remembered between editor sessions, so reapply it. Also put it back
        // after every play session, so a one-off stage launch never leaves Play stuck on that stage.
        EditorApplication.delayCall += ApplyPlayFromMenu;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredEditMode) ApplyPlayFromMenu();
    }

    // ================================================================== Play
    const string PlayFromMenuMenu = "Oceanus/Play/From Main Menu";

    [MenuItem(PlayFromMenuMenu, false, 100)]
    static void TogglePlayFromMenu()
    {
        bool on = !EditorPrefs.GetBool(PlayFromMenuKey, true);
        EditorPrefs.SetBool(PlayFromMenuKey, on);
        ApplyPlayFromMenu();
        Debug.Log(on ? "Play now starts at the main menu." : "Play starts in the open scene.");
    }

    [MenuItem(PlayFromMenuMenu, true)]
    static bool TogglePlayFromMenuCheck()
    {
        Menu.SetChecked(PlayFromMenuMenu, EditorPrefs.GetBool(PlayFromMenuKey, true));
        return true;
    }

    [MenuItem("Oceanus/Play/Open Scene Only %&p", false, 101)]
    static void PlayOpenScene()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PlayOpenSceneOnce();
    }

    [MenuItem("Oceanus/Play/Shark Chase", false, 112)] static void PlayChase() => PlayStage(ChasePath);
    [MenuItem("Oceanus/Play/Coral Reef", false, 113)] static void PlayReef() => PlayStage(ReefPath);
    [MenuItem("Oceanus/Play/Bird Stage", false, 114)]
    static void PlayBird()
    {
        if (!System.IO.File.Exists(BirdPath)) BirdStageSetup.Create();
        PlayStage(BirdPath);
    }

    [MenuItem("Oceanus/Play/Whale (dialogue)", false, 115)] static void PlayWhale() => PlayStage(WhalePath);
    [MenuItem("Oceanus/Play/Oceanus (goddess)", false, 116)] static void PlayOceanus() => PlayStage(OceanusPath);

    // The ending credits at once: the bird scene is only a host, it plays the credits and goes back to the main menu.
    [MenuItem("Oceanus/Play/The Credits (ending roll)", false, 117)]
    static void PlayCredits()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!System.IO.File.Exists(BirdPath)) BirdStageSetup.Create();
        EditorPrefs.SetBool(SceneFlow.DevCreditsKey, true);
        PlayStage(BirdPath);
        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorPrefs.SetBool(SceneFlow.DevCreditsKey, false);   // the launch was cancelled
    }

    // The good ending's film and then the credits, hosted by the bird scene like The Credits. Nothing is saved.
    [MenuItem("Oceanus/Play/The Good Ending (film + credits)", false, 120)]
    static void PlayGoodEnding()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!System.IO.File.Exists(BirdPath)) BirdStageSetup.Create();
        EditorPrefs.SetBool(SceneFlow.DevGoodEndingKey, true);
        PlayStage(BirdPath);
        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorPrefs.SetBool(SceneFlow.DevGoodEndingKey, false);   // the launch was cancelled
    }

    // The culmination (hair, canister, SPACE dash, her eyes) at once, skipping the dive and the fight.
    [MenuItem("Oceanus/Play/The Finale (canister QTE)", false, 118)]
    static void PlayFinale()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        EditorPrefs.SetBool(SceneFlow.DevFinaleKey, true);
        PlayStage(OceanusPath);
        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorPrefs.SetBool(SceneFlow.DevFinaleKey, false);   // the launch was cancelled
    }

    // The end of the fight: one piece left beside the turtle. Press F, type ATONE, watch the way into the finale.
    [MenuItem("Oceanus/Play/The Last ATONE (into the finale)", false, 119)]
    static void PlayLastKnot()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        EditorPrefs.SetBool(SceneFlow.DevLastKnotKey, true);
        PlayStage(OceanusPath);
        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorPrefs.SetBool(SceneFlow.DevLastKnotKey, false);   // the launch was cancelled
    }

    static void PlayStage(string path)
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (!System.IO.File.Exists(path)) { Debug.LogWarning("No scene at " + path); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        PlayOpenSceneOnce();
    }

    // Plays the scene that is open right now, just this once (Play goes back to the main menu afterwards).
    public static void PlayOpenSceneOnce()
    {
        EditorSceneManager.playModeStartScene = null;
        EditorApplication.isPlaying = true;
    }

    static void ApplyPlayFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        bool on = EditorPrefs.GetBool(PlayFromMenuKey, true);
        SceneAsset menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath);
        EditorSceneManager.playModeStartScene = on ? menu : null;
        if (on && menu == null) Debug.LogWarning("'Play > From Main Menu' is on, but there's no " + MainMenuPath + ".");
    }

    // ================================================================== Test Shortcuts
    // name in the menu, EditorPrefs key, what it does (for the Console)
    static readonly (string menu, string key, string on, string off)[] Shortcuts =
    {
        ("Oceanus/Test Shortcuts/Skip Intro Cutscene", SceneFlow.DevSkipIntroKey,
            "START GAME goes straight to the shark chase.", "START GAME plays the intro again."),
        ("Oceanus/Test Shortcuts/Skip Chase Tutorial", SceneFlow.DevSkipChaseTutorialKey,
            "The chase starts right away (no shark reveal, no tutorial).", "The chase plays its reveal and tutorial again."),
        ("Oceanus/Test Shortcuts/Reef Title Card Every Time", SceneFlow.DevForceTitleCardKey,
            "The OCEANUS title card plays every time the Reef loads.", "The title card only plays after the chase."),
        ("Oceanus/Test Shortcuts/Reef Net Comes Quickly", SceneFlow.DevQuickNetKey,
            "The Reef's final net drops after a few metres.", "The Reef's final net comes at the normal distance."),
        ("Oceanus/Test Shortcuts/Bird Stage Starts Near The End", SceneFlow.DevBirdNearEndKey,
            "The bird stage starts with the sea mostly oiled.", "The bird stage starts clean."),
        ("Oceanus/Test Shortcuts/Unlock Everything (stages + catalog)", Progress.DevUnlockAllKey,
            "Every stage and catalog page shows as unlocked.", "Stages and the catalog use the real save again."),
    };

    static void Toggle(int i)
    {
        var s = Shortcuts[i];
        bool on = !EditorPrefs.GetBool(s.key, false);
        EditorPrefs.SetBool(s.key, on);
        Debug.Log("Test shortcut: " + (on ? s.on : s.off));
    }

    static bool Check(int i)
    {
        Menu.SetChecked(Shortcuts[i].menu, EditorPrefs.GetBool(Shortcuts[i].key, false));
        return true;
    }

    // (MenuItem paths have to be constants, so each switch gets its own pair.)
    [MenuItem("Oceanus/Test Shortcuts/Skip Intro Cutscene", false, 200)] static void T0() => Toggle(0);
    [MenuItem("Oceanus/Test Shortcuts/Skip Intro Cutscene", true)] static bool C0() => Check(0);
    [MenuItem("Oceanus/Test Shortcuts/Skip Chase Tutorial", false, 201)] static void T1() => Toggle(1);
    [MenuItem("Oceanus/Test Shortcuts/Skip Chase Tutorial", true)] static bool C1() => Check(1);
    [MenuItem("Oceanus/Test Shortcuts/Reef Title Card Every Time", false, 202)] static void T2() => Toggle(2);
    [MenuItem("Oceanus/Test Shortcuts/Reef Title Card Every Time", true)] static bool C2() => Check(2);
    [MenuItem("Oceanus/Test Shortcuts/Reef Net Comes Quickly", false, 203)] static void T3() => Toggle(3);
    [MenuItem("Oceanus/Test Shortcuts/Reef Net Comes Quickly", true)] static bool C3() => Check(3);
    [MenuItem("Oceanus/Test Shortcuts/Bird Stage Starts Near The End", false, 204)] static void T4() => Toggle(4);
    [MenuItem("Oceanus/Test Shortcuts/Bird Stage Starts Near The End", true)] static bool C4() => Check(4);
    [MenuItem("Oceanus/Test Shortcuts/Unlock Everything (stages + catalog)", false, 205)] static void T5() => Toggle(5);
    [MenuItem("Oceanus/Test Shortcuts/Unlock Everything (stages + catalog)", true)] static bool C5() => Check(5);

    [MenuItem("Oceanus/Test Shortcuts/Turn All Off", false, 220)]
    public static void TurnAllShortcutsOff()
    {
        foreach (var s in Shortcuts) EditorPrefs.SetBool(s.key, false);
        Debug.Log("Test shortcuts: all off. The game plays as it would for a player.");
    }

    // ================================================================== Save Data
    [MenuItem("Oceanus/Save Data/Reset To First Run (new player)", false, 300)]
    static void ResetToFirstRun()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
        int choice = EditorUtility.DisplayDialogComplex("Reset To First Run",
            "Make the next Play exactly a new player's first run?\n\n" +
            "- Deletes this computer's whole save: stages, CONTINUE, catalog, karma, Endless bests, audio and menu settings\n" +
            "- Turns every Test Shortcut off\n" +
            "- Play starts at the main menu (START GAME, intro, every tutorial)",
            "Reset and Play", "Cancel", "Reset only");
        if (choice == 1) return;

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        TurnAllShortcutsOff();
        EditorPrefs.SetBool(PlayFromMenuKey, true);
        ApplyPlayFromMenu();
        Debug.Log("Save data: reset to a first run. Next Play = a brand new player.");
        if (choice == 0) EditorApplication.isPlaying = true;
    }

    [MenuItem("Oceanus/Save Data/Reset Story Progress Only", false, 301)]
    static void ResetStoryProgress()
    {
        if (!EditorUtility.DisplayDialog("Reset Story Progress",
                "Forget stage completions, the CONTINUE stage, catalog discoveries, karma and Endless bests?\n" +
                "(Audio and menu settings are kept.)", "Reset", "Cancel"))
            return;
        Catalog.ResetAll();
        StoryEndings.ResetReached();
        ReefCoralGuide.ResetAll();
        Progress.ResetAll(SceneFlow.Chase, SceneFlow.Game, SceneFlow.Bird, SceneFlow.Whale, "Oceanus");
        SceneFlow.ClearContinue();
        Karma.ResetRun();
        Debug.Log("Save data: story progress reset.");
    }

    // Karma: the good ending needs Karma.Value >= StoryEndings.goodEndingKarma when the Oceanus stage ends.
    [MenuItem("Oceanus/Save Data/Karma: Give Enough For Good Ending", false, 305)]
    static void GiveGoodEndingKarma()
    {
        int boost = Karma.DevGiveEnoughForGoodEnding();
        Debug.Log("Karma: " + Karma.Value + " / " + StoryEndings.goodEndingKarma + " needed -> good ending." +
                  (boost > 0 ? " (dev boost +" + boost + ")" : " (already had enough, no boost)") +
                  " START GAME starts a new story and wipes it: use CONTINUE, the stage select or the Play menu.");
    }

    [MenuItem("Oceanus/Save Data/Karma: Reset To 0", false, 306)]
    static void ResetKarma()
    {
        Karma.DevResetToZero();
        Debug.Log("Karma: reset to 0 (good ending needs " + StoryEndings.goodEndingKarma + ").");
    }

    [MenuItem("Oceanus/Save Data/Show Saved Data", false, 312)]
    static void ShowSavedData()
    {
        var sb = new System.Text.StringBuilder("Saved data on this computer:\n");
        sb.Append("  Menu shows: ").Append(SceneFlow.HasStoryProgress ? "CONTINUE -> " + SceneFlow.ContinueStage : "START GAME (first run)").Append('\n');
        foreach (string stage in SceneFlow.StoryStages)
            sb.Append("  ").Append(stage).Append(": ").Append(Progress.IsCompletedSaved(stage) ? "completed" : "not completed")
              .Append(", Endless best ").Append(Progress.BestDistance(stage)).Append(" m\n");
        sb.Append("  Catalog: ").Append(Catalog.DiscoveredCount).Append(" discovered\n");
        sb.Append("  Karma: ").Append(Karma.Value).Append(" / ").Append(StoryEndings.goodEndingKarma).Append(" for the good ending (fish freed: ")
          .Append(Karma.CountOf("Freed fish")).Append(", dev boost: ").Append(Karma.CountOf("Dev boost")).Append(")\n");
        int onCount = 0;
        foreach (var s in Shortcuts) if (EditorPrefs.GetBool(s.key, false)) { onCount++; sb.Append("  Test shortcut ON: ").Append(s.menu.Substring(s.menu.LastIndexOf('/') + 1)).Append('\n'); }
        if (onCount == 0) sb.Append("  Test shortcuts: all off\n");
        Debug.Log(sb.ToString());
    }
}
