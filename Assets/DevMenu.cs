using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// The test switches. In the editor they are EditorPrefs, shared with Oceanus > Test Shortcuts; in a built game
// they live in memory only, so reloading the page is always the real game again.
public static class DevFlags
{
#if !UNITY_EDITOR
    static readonly HashSet<string> on = new HashSet<string>();
#endif

    public static bool Get(string key)
    {
#if UNITY_EDITOR
        return UnityEditor.EditorPrefs.GetBool(key, false);
#else
        return on.Contains(key);
#endif
    }

    public static void Set(string key, bool value)
    {
#if UNITY_EDITOR
        UnityEditor.EditorPrefs.SetBool(key, value);
#else
        if (value) on.Add(key); else on.Remove(key);
#endif
    }

    // A one-shot: true once, then off again.
    public static bool Take(string key)
    {
        if (!Get(key)) return false;
        Set(key, false);
        return true;
    }
}

// The hidden dev tools, for testing and showing the game (itch too). Type the code anywhere in the game to open
// them; Esc or CLOSE puts them away. While they are up the game is frozen and gets no keys or clicks.
// Plain Unity GUI on purpose. Not in any scene: it makes itself.
public class DevMenu : MonoBehaviour
{
    const string Code = "csc194";        // the course code; lower case letters and digits
    const float CodeGap = 3f;            // seconds allowed between two keys

    static DevMenu instance;

    bool open;
    string typed = "";                   // the last keys, as many as the code is long
    float typedAt;
    float savedScale = 1f;
    Scene openedOn;
    bool savedCursor = true;
    string note = "", armed = "", saved = "";
    System.Action pending;               // a button's work, done in Update (not in the middle of drawing)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => instance = null;      // domain reload is off

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Make()
    {
        if (instance != null) return;
        GameObject go = new GameObject("Dev Menu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DevMenu>();
    }

    void OnEnable() => InputSystem.onEvent += Swallow;
    void OnDisable() => InputSystem.onEvent -= Swallow;

    // While open, the game's input never hears the keyboard or mouse (this GUI reads them its own way).
    void Swallow(InputEventPtr e, InputDevice device)
    {
        if (open && (device is Keyboard || device is Pointer)) e.handled = true;
    }

    void Update()
    {
        if (pending != null)
        {
            System.Action run = pending;
            pending = null;
            run();
        }
        if (open) Time.timeScale = 0f;       // a screen that changes behind the menu sets it back to 1
        else ListenForCode();                // every screen: this object outlives them all
    }

    // Every key is checked on its own. (anyKey only fires when no key was already down, so quick typing, where one
    // key goes down before the last is up, lost letters and the code never matched.)
    void ListenForCode()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        foreach (var key in kb.allKeys)
        {
            if (key == null || !key.wasPressedThisFrame || IsModifier(key.keyCode)) continue;
            if (Time.unscaledTime - typedAt > CodeGap) typed = "";
            typedAt = Time.unscaledTime;
            typed += CharOf(key.keyCode);
            if (typed.Length > Code.Length) typed = typed.Substring(typed.Length - Code.Length);
            if (typed != Code) continue;
            typed = "";
            Open();
            return;
        }
    }

    static bool IsModifier(Key k) => k == Key.LeftShift || k == Key.RightShift || k == Key.CapsLock;

    // Letters and digits (top row or number pad); anything else breaks the code.
    static char CharOf(Key k)
    {
        if (k >= Key.A && k <= Key.Z) return (char)('a' + (k - Key.A));
        if (k >= Key.Digit1 && k <= Key.Digit9) return (char)('1' + (k - Key.Digit1));
        if (k >= Key.Numpad0 && k <= Key.Numpad9) return (char)('0' + (k - Key.Numpad0));
        return k == Key.Digit0 ? '0' : ' ';
    }

    void Open()
    {
        ReleaseKeys();
        open = true;
        note = armed = saved = "";
        savedScale = Time.timeScale;
        openedOn = SceneManager.GetActiveScene();
        savedCursor = Cursor.visible;
        Time.timeScale = 0f;
        Cursor.visible = true;
    }

    void Close()
    {
        if (!open) return;
        open = false;
        Time.timeScale = SceneManager.GetActiveScene() == openedOn ? savedScale : 1f;   // a new screen runs normally
        Cursor.visible = savedCursor;
        ReleaseKeys();
    }

    // So nothing stays "held" because its release was swallowed (or the fish keeps swimming).
    static void ReleaseKeys()
    {
        if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
        if (Mouse.current != null) InputSystem.ResetDevice(Mouse.current);
    }

    // ------------------------------------------------------------------ jumping

    // Leaves whatever is going on and loads a screen, like Oceanus > Play does in the editor.
    // oneShot: a SceneFlow.Dev...Key the arriving scene takes. A jump never moves the CONTINUE save by itself.
    void Jump(string scene, string oneShot = null)
    {
        if (!SceneFlow.CanLoad(scene)) { note = scene + " is not in this build."; return; }
        Close();
        foreach (string key in new[] { SceneFlow.DevCreditsKey, SceneFlow.DevGoodEndingKey, SceneFlow.DevFinaleKey, SceneFlow.DevLastKnotKey })
            DevFlags.Set(key, false);
        if (oneShot != null) DevFlags.Set(oneShot, true);

        Time.timeScale = 1f;
        SceneFlow.ClearEndless();
        SceneFlow.TitleCardPending = false;
        SceneFlow.SkipNextStageSave();
        PauseMenu.Block(false);
        OceanusStage.DevForget();             // she appears from the start again
        WhaleHandoff.Active = false;
        TitleCardSequence.DevAllowAgain();
        AudioManager.MusicLocked = false;
        AudioManager.SetMusicDepth(0f);
        if (!SceneFlow.IsMainMenu(scene)) AudioManager.PlayAmbience();   // not the last screen's music
        SceneManager.LoadScene(scene);
    }

    // ------------------------------------------------------------------ save data

    static readonly (string label, string key)[] Shortcuts =
    {
        ("Skip intro cutscene", SceneFlow.DevSkipIntroKey),
        ("Skip chase tutorial", SceneFlow.DevSkipChaseTutorialKey),
        ("Reef title card every time", SceneFlow.DevForceTitleCardKey),
        ("Reef net comes quickly", SceneFlow.DevQuickNetKey),
        ("Bird stage starts near the end", SceneFlow.DevBirdNearEndKey),
        ("Unlock everything (stages + catalog)", Progress.DevUnlockAllKey),
    };

    static void AllShortcutsOff()
    {
        foreach (var s in Shortcuts) DevFlags.Set(s.key, false);
    }

    void ResetToFirstRun()
    {
        Karma.ResetRun();
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        AllShortcutsOff();
        Jump(SceneFlow.MenuScene);
    }

    void ResetStoryProgress()
    {
        Catalog.ResetAll();
        StoryEndings.ResetReached();
        ReefCoralGuide.ResetAll();
        Progress.ResetAll(SceneFlow.StoryStages);
        SceneFlow.ClearContinue();
        Karma.ResetRun();
        Jump(SceneFlow.MenuScene);       // so the menu shows it at once
    }

    static string SavedData()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("Menu shows: ").Append(SceneFlow.HasStoryProgress ? "CONTINUE (" + SceneFlow.ContinueStage + ")" : "START GAME").Append('\n');
        foreach (string stage in SceneFlow.StoryStages)
            sb.Append(stage).Append(": ").Append(Progress.IsCompletedSaved(stage) ? "completed" : "-")
              .Append(", best ").Append(Progress.BestDistance(stage)).Append(" m\n");
        sb.Append("Catalog: ").Append(Catalog.DiscoveredCount).Append(" discovered\n");
        sb.Append("Fish freed: ").Append(Karma.CountOf("Freed fish")).Append(", dev boost: ").Append(Karma.CountOf("Dev boost"));
        return sb.ToString();
    }

    // ------------------------------------------------------------------ drawing

    const float Width = 880f, Height = 510f;

    void OnGUI()
    {
        if (!open) { DrawLookStrip(); return; }
        Event e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { pending = Close; e.Use(); }

        GUI.depth = -1000;
        float scale = Mathf.Max(0.1f, Mathf.Min(Screen.width / (Width + 20f), Screen.height / (Height + 20f)));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        Rect screen = new Rect(0f, 0f, Screen.width / scale, Screen.height / scale);
        Rect panel = new Rect((screen.width - Width) * 0.5f, (screen.height - Height) * 0.5f, Width, Height);
        Fill(screen, new Color(0f, 0f, 0f, 0.6f));
        Fill(panel, new Color(0.13f, 0.13f, 0.14f, 1f));

        GUILayout.BeginArea(new Rect(panel.x + 16f, panel.y + 12f, Width - 32f, Height - 24f));
        GUILayout.BeginHorizontal();
        GUILayout.Label("DEV TOOLS    (now on: " + SceneManager.GetActiveScene().name + ")");
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("CLOSE (Esc)", GUILayout.Width(120f))) pending = Close;
        GUILayout.EndHorizontal();
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();
        GUILayout.Label("SEE THE 3 MAIN MENUS:", GUILayout.Width(170f));
        LookButtons();
        GUILayout.EndHorizontal();
        GUILayout.Space(10f);

        GUILayout.BeginHorizontal();
        DrawPlay();
        GUILayout.Space(24f);
        DrawShortcuts();
        GUILayout.Space(24f);
        DrawSaveData();
        GUILayout.EndHorizontal();

        GUILayout.FlexibleSpace();
        GUILayout.Label(note);
        GUILayout.EndArea();
    }

    void DrawPlay()
    {
        GUILayout.BeginVertical(GUILayout.Width(260f));
        GUILayout.Label("PLAY");
        Go("Main menu", SceneFlow.MenuScene);
        Go("Intro cutscene", SceneFlow.Intro);
        GUILayout.Space(8f);
        GUILayout.Label("Stages");
        Go("Shark chase", SceneFlow.Chase);
        Go("Coral reef", SceneFlow.Game);
        Go("Bird stage", SceneFlow.Bird);
        Go("Whale (dialogue)", SceneFlow.Whale);
        Go("Oceanus (goddess)", SceneFlow.Oceanus);
        GUILayout.Space(8f);
        GUILayout.Label("Endings");
        Go("The last ATONE (into the finale)", SceneFlow.Oceanus, SceneFlow.DevLastKnotKey);
        Go("The finale (canister QTE)", SceneFlow.Oceanus, SceneFlow.DevFinaleKey);
        Go("The good ending (film + credits)", SceneFlow.Bird, SceneFlow.DevGoodEndingKey);
        Go("The credits (ending roll)", SceneFlow.Bird, SceneFlow.DevCreditsKey);
        GUILayout.EndVertical();
    }

    void Go(string label, string scene, string oneShot = null)
    {
        if (GUILayout.Button(label)) pending = () => Jump(scene, oneShot);
    }

    void DrawShortcuts()
    {
        GUILayout.BeginVertical(GUILayout.Width(270f));
        GUILayout.Label("TEST SHORTCUTS");
        foreach (var s in Shortcuts)
        {
            bool was = DevFlags.Get(s.key);
            bool now = GUILayout.Toggle(was, " " + s.label);
            if (now == was) continue;
            DevFlags.Set(s.key, now);
            note = s.label + (now ? ": on." : ": off.") + " Applies when a screen next loads.";
        }
        GUILayout.Space(8f);
        if (GUILayout.Button("Turn all off")) { AllShortcutsOff(); note = "Test shortcuts: all off."; }
        GUILayout.EndVertical();
    }

    void DrawSaveData()
    {
        GUILayout.BeginVertical(GUILayout.Width(270f));
        GUILayout.Label("SAVE DATA");
        if (Sure("Reset to first run (new player)")) pending = ResetToFirstRun;
        if (Sure("Reset story progress only")) pending = ResetStoryProgress;
        GUILayout.Space(8f);
        GUILayout.Label("Karma: " + Karma.Value + " / " + StoryEndings.goodEndingKarma + " for the good ending");
        if (GUILayout.Button("Give enough for the good ending"))
        {
            Karma.DevGiveEnoughForGoodEnding();
            note = "Karma topped up. Use the Play buttons or CONTINUE: START GAME wipes it.";
        }
        if (GUILayout.Button("Reset karma to 0")) { Karma.DevResetToZero(); note = "Karma: 0."; }
        GUILayout.Space(8f);
        if (GUILayout.Button(saved.Length > 0 ? "Hide saved data" : "Show saved data"))
            pending = () => saved = saved.Length > 0 ? "" : SavedData();     // between frames: it changes the layout
        if (saved.Length > 0) GUILayout.Label(saved);
        GUILayout.EndVertical();
    }

    // ------------------------------------------------------------------ the three main menus

    void LookButtons()
    {
        Look("1  Chase (light blue)", MenuLook.Kind.Chase);
        Look("2  Coral (original)", MenuLook.Kind.Coral);
        Look("3  Deep (whale, Oceanus)", MenuLook.Kind.Deep);
        Look("By story (normal)", MenuLook.Kind.Auto);
    }

    // Loads the canister menu in that version (even if the classic menu is switched on: only the can has versions).
    void Look(string label, MenuLook.Kind kind)
    {
        bool current = kind != MenuLook.Kind.Auto && MenuLook.DevForced == kind;
        if (GUILayout.Button(current ? "> " + label + " <" : label))
            pending = () => { MenuLook.DevForce(kind); Jump(SceneFlow.CanisterMenu); };
    }

    // While one is being previewed, the same buttons stay in the menu's top corner, to flip between them
    // without typing the code again. "By story" puts them away.
    void DrawLookStrip()
    {
        if (MenuLook.DevForced == MenuLook.Kind.Auto || SceneManager.GetActiveScene().name != SceneFlow.CanisterMenu) return;
        float scale = Mathf.Max(0.1f, Mathf.Min(Screen.width / (Width + 20f), Screen.height / (Height + 20f)));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        Rect strip = new Rect(Screen.width / scale - 698f, 8f, 690f, 32f);
        Fill(strip, new Color(0.13f, 0.13f, 0.14f, 0.85f));
        GUILayout.BeginArea(new Rect(strip.x + 6f, strip.y + 5f, strip.width - 12f, strip.height - 8f));
        GUILayout.BeginHorizontal();
        LookButtons();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    // A button that wipes something: the first click asks, the second does it.
    bool Sure(string label)
    {
        if (!GUILayout.Button(armed == label ? "Click again to confirm" : label)) return false;
        if (armed != label) { armed = label; return false; }
        armed = "";
        return true;
    }

    static void Fill(Rect area, Color color)
    {
        Color was = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = was;
    }
}
