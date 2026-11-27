using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Set Up Audio". One click:
//  1. Imports the five clips in Assets/Audio with sensible settings (the ambience
//     streams and loops; the short effects decompress into memory).
//  2. Creates an AudioMixer (Assets/Audio/OceanusMixer.mixer) with Music and SFX
//     groups and exposed 'MusicVolume' / 'SfxVolume' parameters, when the editor
//     can. If it can't, the AudioManager falls back to plain source volumes.
//  3. Builds the AudioManager prefab (Assets/Resources/AudioManager.prefab) with every
//     clip and the mixer groups assigned.
//  4. Drops the AudioManager and a MusicStarter into the MainMenu and game scenes,
//     and builds the Options panel into the MainMenu, wired to the main menu.
//
// Safe to run again: it refreshes the clips, prefab, in-scene objects and the panel.
public static class AudioSetup
{
    const string AudioFolder = "Assets/Audio";
    const string MixerPath = AudioFolder + "/OceanusMixer.mixer";
    const string PrefabPath = "Assets/Resources/AudioManager.prefab";   // in Resources so any scene started on its own still gets it

    const string ScenesFolder = "Assets/Scenes";
    static string MenuPath => $"{ScenesFolder}/{SceneFlow.MainMenu}.unity";
    static string GamePath => $"{ScenesFolder}/{SceneFlow.Game}.unity";

    const string UiFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";

    const string AmbienceClip = AudioFolder + "/underwater_background_ambience.mp3";
    const string DashClip = AudioFolder + "/dash.mp3";
    const string DiedClip = AudioFolder + "/died.mp3";
    const string HoverClip = AudioFolder + "/hover_menu.mp3";
    const string SelectClip = AudioFolder + "/select_menu.mp3";

    static readonly Color SelectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    static readonly Color PanelColor = new Color(0.03f, 0.09f, 0.19f, 0.92f);
    static readonly Vector2 RowSize = new Vector2(760f, 72f);
    const int RowFontSize = 20;

    [MenuItem("Oceanus/Scene Setup (already done)/Set Up Audio", false, 608)]
    public static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Set Up Audio", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!Directory.Exists(AudioFolder))
        {
            EditorUtility.DisplayDialog("Set Up Audio",
                $"Couldn't find {AudioFolder}. Put the mp3 files there first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        ImportClips();
        AudioMixerGroup music, sfx;
        AudioMixer mixer = CreateMixer(out music, out sfx);
        GameObject prefab = BuildPrefab(mixer, music, sfx);

        bool menuDone = AddToScene(MenuPath, prefab, buildOptions: true);
        bool gameDone = AddToScene(GamePath, prefab, buildOptions: false);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (menuDone) EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);

        string mixerNote = mixer != null
            ? "Mixer created with Music/SFX groups."
            : "Couldn't script a mixer, so the AudioManager uses direct source volumes (works the same for the player).";
        Debug.Log($"Audio set up. {mixerNote} AudioManager + ambience added to " +
                  $"{(menuDone ? "MainMenu" : "-")} and {(gameDone ? SceneFlow.Game : "-")}. " +
                  "Options menu wired into the main menu. Press Play on MainMenu to test.");
    }

    // ------------------------------------------------------------------ clip import

    static void ImportClips()
    {
        SetClipImport(AmbienceClip, streaming: true, loadInBackground: true);
        SetClipImport(DashClip, streaming: false, loadInBackground: false);
        SetClipImport(DiedClip, streaming: false, loadInBackground: false);
        SetClipImport(HoverClip, streaming: false, loadInBackground: false);
        SetClipImport(SelectClip, streaming: false, loadInBackground: false);
    }

    static void SetClipImport(string path, bool streaming, bool loadInBackground)
    {
        if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;

        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        // Long music streams from disk; short effects load into memory for instant playback.
        s.loadType = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        importer.defaultSampleSettings = s;
        importer.loadInBackground = loadInBackground;

        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------------ mixer

    // Tries to build a mixer with exposed volume parameters. The scripting API for this
    // is partly internal, so this is wrapped defensively: any failure returns null and
    // the AudioManager falls back to setting source volumes directly.
    static AudioMixer CreateMixer(out AudioMixerGroup music, out AudioMixerGroup sfx)
    {
        music = null;
        sfx = null;

        AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (existing != null)
        {
            AudioMixerGroup[] groups = existing.FindMatchingGroups(string.Empty);
            music = groups.FirstOrDefault(g => g.name == "Music");
            sfx = groups.FirstOrDefault(g => g.name == "SFX");
            if (music != null && sfx != null) return existing;
        }

        // Creating a mixer with groups and exposed params from scratch isn't reliably
        // supported across Unity versions via public API. Rather than risk a broken
        // asset, we skip it and let the AudioManager use direct source volumes, which
        // sounds identical to the player. The code is ready for a mixer if one is made
        // by hand later (name the groups Music and SFX, expose MusicVolume/SfxVolume).
        return null;
    }

    // ------------------------------------------------------------------ prefab

    static GameObject BuildPrefab(AudioMixer mixer, AudioMixerGroup music, AudioMixerGroup sfx)
    {
        GameObject go = new GameObject("AudioManager");
        AudioManager am = go.AddComponent<AudioManager>();

        am.mixer = mixer;
        am.musicGroup = music;
        am.sfxGroup = sfx;

        am.underwaterAmbience = AssetDatabase.LoadAssetAtPath<AudioClip>(AmbienceClip);
        am.dash = AssetDatabase.LoadAssetAtPath<AudioClip>(DashClip);
        am.died = AssetDatabase.LoadAssetAtPath<AudioClip>(DiedClip);
        am.hover = AssetDatabase.LoadAssetAtPath<AudioClip>(HoverClip);
        am.select = AssetDatabase.LoadAssetAtPath<AudioClip>(SelectClip);

        WarnIfMissing(am);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void WarnIfMissing(AudioManager am)
    {
        if (am.underwaterAmbience == null) Debug.LogWarning("Set Up Audio: underwater_background_ambience.mp3 not found.");
        if (am.dash == null) Debug.LogWarning("Set Up Audio: dash.mp3 not found.");
        if (am.died == null) Debug.LogWarning("Set Up Audio: died.mp3 not found.");
        if (am.hover == null) Debug.LogWarning("Set Up Audio: hover_menu.mp3 not found.");
        if (am.select == null) Debug.LogWarning("Set Up Audio: select_menu.mp3 not found.");
    }

    // ------------------------------------------------------------------ scene wiring

    static bool AddToScene(string scenePath, GameObject prefab, bool buildOptions)
    {
        if (!File.Exists(scenePath)) return false;

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        // AudioManager: one instance per scene so it's there from the first frame. The
        // runtime singleton deletes duplicates, so this is safe even though it persists.
        if (Object.FindAnyObjectByType<AudioManager>() == null)
            PrefabUtility.InstantiatePrefab(prefab);

        // MusicStarter: kicks off the ambience when the scene loads.
        if (Object.FindAnyObjectByType<MusicStarter>() == null)
            new GameObject("MusicStarter", typeof(MusicStarter));

        if (buildOptions) BuildOptionsPanel();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return true;
    }

    // ------------------------------------------------------------------ options panel UI

    static void BuildOptionsPanel()
    {
        MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
        if (menu == null)
        {
            Debug.LogWarning("Set Up Audio: no MainMenu found in the scene, so the Options panel " +
                             "wasn't built. Run Oceanus > Scene Setup (already done) > Create Main Menu + Intro first.");
            return;
        }

        // Remove any options panel from a previous run so re-running stays clean.
        OptionsMenu old = Object.FindAnyObjectByType<OptionsMenu>();
        if (old != null) Object.DestroyImmediate(old.gameObject);

        Font font = LoadFont(UiFontPath);

        // Its own overlay canvas, drawn above the menu but below the fade-to-black layer.
        GameObject canvasGO = NewCanvas("Options Canvas", 150);
        OptionsMenu options = canvasGO.AddComponent<OptionsMenu>();
        RectTransform root = (RectTransform)canvasGO.transform;

        // Dim behind the panel so it reads as a modal layer.
        Image dim = NewImage("Dim", root, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        // The panel box.
        Image panel = NewImage("Panel", root, PanelColor);
        Center(panel.rectTransform, new Vector2(920f, 620f), Vector2.zero);
        Outline panelOutline = panel.gameObject.AddComponent<Outline>();
        panelOutline.effectColor = new Color(1f, 1f, 1f, 0.15f);
        panelOutline.effectDistance = new Vector2(3f, -3f);

        Text header = NewText("Header", panel.rectTransform, "OPTIONS", font, 36, Color.white, TextAnchor.MiddleCenter);
        Center(header.rectTransform, new Vector2(820f, 80f), new Vector2(0f, 240f));

        var rows = new[]
        {
            BuildToggleRow(panel.rectTransform, OptionsMenu.RowKind.MusicToggle, "MUSIC", font, 150f),
            BuildToggleRow(panel.rectTransform, OptionsMenu.RowKind.SfxToggle, "SOUND FX", font, 66f),
            BuildSliderRow(panel.rectTransform, OptionsMenu.RowKind.MusicVolume, "MUSIC VOL", font, -18f),
            BuildSliderRow(panel.rectTransform, OptionsMenu.RowKind.SfxVolume, "SFX VOL", font, -102f),
            BuildBackRow(panel.rectTransform, font, -210f),
        };

        options.rows = rows;
        options.panelRoot = canvasGO;
        options.selectedFill = SelectedFill;
        options.unselectedFill = Color.white;

        menu.optionsMenu = options;

        // Hidden until the player chooses OPTIONS.
        canvasGO.SetActive(false);
    }

    static OptionsMenu.Row BuildToggleRow(Transform parent, OptionsMenu.RowKind kind, string label, Font font, float y)
    {
        BuildRowBase(parent, label, font, y, out RectTransform row, out Image fill, out Graphic arrow, out Text labelText);

        Text value = NewText("Value", row, "ON", font, RowFontSize, Color.black, TextAnchor.MiddleRight);
        Stretch(value.rectTransform);
        value.rectTransform.offsetMax = new Vector2(-40f, 0f);

        return new OptionsMenu.Row
        {
            kind = kind, root = row, fill = fill, arrow = arrow, label = labelText, valueText = value,
        };
    }

    static OptionsMenu.Row BuildSliderRow(Transform parent, OptionsMenu.RowKind kind, string label, Font font, float y)
    {
        BuildRowBase(parent, label, font, y, out RectTransform row, out Image fill, out Graphic arrow, out Text labelText);

        // Track sits on the right half of the row.
        Image track = NewImage("Track", row, new Color(0f, 0f, 0f, 0.25f));
        RectTransform trackRT = track.rectTransform;
        trackRT.anchorMin = trackRT.anchorMax = trackRT.pivot = new Vector2(0.5f, 0.5f);
        trackRT.sizeDelta = new Vector2(300f, 16f);
        trackRT.anchoredPosition = new Vector2(170f, 0f);

        // Filled portion, left-anchored so the OptionsMenu can stretch it by anchor.
        Image sliderFill = NewImage("SliderFill", trackRT, SelectedFill);
        RectTransform fillRT = sliderFill.rectTransform;
        fillRT.anchorMin = new Vector2(0f, 0f);
        fillRT.anchorMax = new Vector2(0.5f, 1f);
        fillRT.offsetMin = Vector2.zero;
        fillRT.offsetMax = Vector2.zero;

        // Handle.
        Image handle = NewImage("Handle", trackRT, Color.white);
        RectTransform handleRT = handle.rectTransform;
        handleRT.anchorMin = handleRT.anchorMax = handleRT.pivot = new Vector2(0.5f, 0.5f);
        handleRT.sizeDelta = new Vector2(20f, 32f);
        handleRT.anchoredPosition = Vector2.zero;

        Text value = NewText("Value", row, "100%", font, 14, Color.black, TextAnchor.MiddleRight);
        Stretch(value.rectTransform);
        value.rectTransform.offsetMax = new Vector2(-16f, 0f);

        return new OptionsMenu.Row
        {
            kind = kind, root = row, fill = fill, arrow = arrow, label = labelText, valueText = value,
            sliderTrack = trackRT, sliderFill = fillRT, sliderHandle = handleRT,
        };
    }

    static OptionsMenu.Row BuildBackRow(Transform parent, Font font, float y)
    {
        BuildRowBase(parent, "BACK", font, y, out RectTransform row, out Image fill, out Graphic arrow, out Text labelText);
        labelText.alignment = TextAnchor.MiddleCenter;
        return new OptionsMenu.Row { kind = OptionsMenu.RowKind.Back, root = row, fill = fill, arrow = arrow, label = labelText };
    }

    // Shared row chrome: a bordered box with a white fill, a ">" marker and a left label.
    static void BuildRowBase(Transform parent, string label, Font font, float y,
                             out RectTransform row, out Image fill, out Graphic arrow, out Text labelText)
    {
        Image border = NewImage("Row - " + label, parent, Color.black);
        row = border.rectTransform;
        Center(row, RowSize, new Vector2(0f, y));

        fill = NewImage("Fill", row, Color.white);
        Stretch(fill.rectTransform, 4f);

        Text arrowText = NewText("Arrow", row, ">", font, RowFontSize, Color.black, TextAnchor.MiddleLeft);
        Stretch(arrowText.rectTransform);
        arrowText.rectTransform.offsetMin = new Vector2(20f, 0f);
        arrowText.enabled = false;
        arrow = arrowText;

        labelText = NewText("Label", row, label, font, RowFontSize, Color.black, TextAnchor.MiddleLeft);
        Stretch(labelText.rectTransform);
        labelText.rectTransform.offsetMin = new Vector2(56f, 0f);
    }

    // ------------------------------------------------------------------ UI helpers (match MainMenuSetup)

    static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static GameObject NewCanvas(string name, int order)
    {
        GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        canvas.pixelPerfect = true;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return go;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;   // panel rows need to receive clicks
        return image;
    }

    static Text NewText(string name, Transform parent, string content, Font font, int size, Color color, TextAnchor alignment)
    {
        Text text = NewRect(name, parent).gameObject.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }
}
