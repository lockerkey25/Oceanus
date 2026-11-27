using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Create Main Menu + Intro". One click:
//  1. Game scene: moves the fish (and camera) to the starting spot at the left of the map.
//  2. MainMenu scene: a copy of the game level turned into a live aquarium. The player,
//     HUD, game over screen and follow camera are removed, the camera drifts slowly
//     across, coral stops decaying, predators can actually catch prey, and new prey
//     swim in so it never empties. On top: the OCEANUS title and START GAME / OPTIONS.
//  3. Intro scene: placeholder cutscene (black screen, typed lines, skippable).
//  4. Build Settings: MainMenu first, then Intro, then the game.
// Running it again rebuilds MainMenu and Intro from the current game level.
public static class MainMenuSetup
{
    const string ScenesFolder = "Assets/Scenes";
    static string GamePath => $"{ScenesFolder}/{SceneFlow.Game}.unity";
    static string MenuPath => $"{ScenesFolder}/{SceneFlow.MainMenu}.unity";
    static string IntroPath => $"{ScenesFolder}/{SceneFlow.Intro}.unity";

    const string TitleFontPath = "Assets/UI/Fonts/Jersey10-Regular.ttf";
    const string UiFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";
    static readonly string[] FishFramePaths = { "Assets/fish1.png", "Assets/fish2.png" };
    const string CameraBoundsName = "CameraBounds";
    const string TerrainTag = "terrain";

    static readonly Color SelectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    static readonly Vector2 ButtonSize = new Vector2(440f, 84f);
    const float BorderWidth = 6f;
    const int ButtonFontSize = 32;

    [MenuItem("Oceanus/Scene Setup (already done)/Create Main Menu + Intro", false, 600)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Main Menu", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(GamePath))
        {
            EditorUtility.DisplayDialog("Main Menu", $"Couldn't find the game scene at {GamePath}.", "OK");
            return;
        }
        if ((File.Exists(MenuPath) || File.Exists(IntroPath)) &&
            !EditorUtility.DisplayDialog("Main Menu",
                "This replaces the existing MainMenu and Intro scenes with fresh ones built from the game level.",
                "Replace", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string startInfo = SetUpGameScene();
        BuildMenuScene();
        BuildIntroScene();
        SetBuildOrder();

        EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
        Debug.Log($"Main menu and intro created. {startInfo} Build order: MainMenu, Intro, {SceneFlow.Game}. " +
                  "Press Play here to see the menu.");
    }

    // ------------------------------------------------------------------ game scene

    static string SetUpGameScene()
    {
        Scene scene = EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);

        PlayerMovement fish = Object.FindAnyObjectByType<PlayerMovement>();
        Camera cam = Camera.main;
        if (fish == null) return "No player fish found, so the start position wasn't changed.";

        if (!TryCameraBounds(out Rect bounds))
            return "No CameraBounds found, so the start position wasn't changed.";

        float halfH = cam != null ? cam.orthographicSize : 3f;
        float halfW = halfH * 16f / 9f;

        // Left side of the first screen, halfway between the seafloor and the surface.
        float x = bounds.xMin + halfW * 0.4f;
        float surface = fish.waterLevelY;
        float floor = FloorAt(x, surface - 6f);
        float y = Mathf.Lerp(floor, surface, 0.45f);

        fish.transform.position = new Vector3(x, y, fish.transform.position.z);

        // Frame the first shot on the fish, kept inside the camera bounds.
        Vector3 camPos = new Vector3(
            Mathf.Clamp(x, bounds.xMin + halfW, bounds.xMax - halfW),
            Mathf.Clamp(y, bounds.yMin + halfH, bounds.yMax - halfH), 0f);
        foreach (Transform t in CameraTransforms())
            t.position = new Vector3(camPos.x, camPos.y, t.position.z);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"The fish now starts at ({x:0.##}, {y:0.##}), on the left of the map.";
    }

    // The Main Camera plus any Cinemachine camera objects.
    static IEnumerable<Transform> CameraTransforms()
    {
        var result = new HashSet<Transform>();
        if (Camera.main != null) result.Add(Camera.main.transform);
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>())
            if (mb != null && mb.GetType().Name == "CinemachineCamera") result.Add(mb.transform);
        return result;
    }

    static bool TryCameraBounds(out Rect rect)
    {
        rect = default;
        GameObject go = GameObject.Find(CameraBoundsName);
        if (go == null) return false;

        if (go.GetComponent<PolygonCollider2D>() is PolygonCollider2D poly && poly.pathCount > 0)
        {
            Vector2[] pts = poly.GetPath(0).Select(p => (Vector2)poly.transform.TransformPoint(p + poly.offset)).ToArray();
            rect = Rect.MinMaxRect(pts.Min(p => p.x), pts.Min(p => p.y), pts.Max(p => p.x), pts.Max(p => p.y));
            return true;
        }
        Collider2D col = go.GetComponent<Collider2D>();
        if (col == null || col.bounds.size.x <= 0f) return false;
        rect = Rect.MinMaxRect(col.bounds.min.x, col.bounds.min.y, col.bounds.max.x, col.bounds.max.y);
        return true;
    }

    // Seafloor height at x, read from the terrain edge colliders.
    static float FloorAt(float x, float fallback)
    {
        float best = float.MinValue;
        GameObject[] terrain;
        try { terrain = GameObject.FindGameObjectsWithTag(TerrainTag); }
        catch (UnityException) { return fallback; }

        foreach (GameObject t in terrain)
        foreach (EdgeCollider2D edge in t.GetComponents<EdgeCollider2D>())
        {
            Vector2[] pts = edge.points.Select(p => (Vector2)edge.transform.TransformPoint(p + edge.offset)).ToArray();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                if (x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x) || Mathf.Approximately(a.x, b.x)) continue;
                best = Mathf.Max(best, Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x)));
            }
        }
        return best > float.MinValue ? best : fallback;
    }

    // ------------------------------------------------------------------ main menu scene

    static void BuildMenuScene()
    {
        AssetDatabase.DeleteAsset(MenuPath);
        AssetDatabase.CopyAsset(GamePath, MenuPath);
        Scene scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);

        // Remove the player and everything that belongs to playing.
        var remove = new HashSet<GameObject>();
        foreach (PlayerMovement p in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include)) remove.Add(p.gameObject);
        foreach (HPBar bar in Object.FindObjectsByType<HPBar>(FindObjectsInactive.Include))
        {
            Canvas c = bar.GetComponentInParent<Canvas>(true);
            remove.Add(c != null ? c.rootCanvas.gameObject : bar.gameObject);
        }
        foreach (GameOverMenu m in Object.FindObjectsByType<GameOverMenu>(FindObjectsInactive.Include)) remove.Add(m.gameObject);

        // Replace the follow camera with a slow drift.
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null) continue;
            string type = mb.GetType().Name;
            if (type == "CinemachineBrain") Object.DestroyImmediate(mb);
            else if (type.StartsWith("Cinemachine")) remove.Add(mb.gameObject);
            else if (mb is CameraFollow) Object.DestroyImmediate(mb);
        }
        foreach (GameObject go in remove)
            if (go != null) Object.DestroyImmediate(go);

        // Keep the coral: no decaying and breaking in the menu.
        foreach (ShelterDecay decay in Object.FindObjectsByType<ShelterDecay>(FindObjectsInactive.Include))
            Object.DestroyImmediate(decay);

        // Predators need a (kinematic) physics body to notice touching prey.
        int fixedPredators = 0;
        foreach (Pred pred in Object.FindObjectsByType<Pred>(FindObjectsInactive.Include))
        {
            if (pred.GetComponent<Rigidbody2D>() != null) continue;
            Rigidbody2D rb = pred.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            fixedPredators++;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            MenuCameraDrift drift = cam.gameObject.AddComponent<MenuCameraDrift>();
            GameObject boundsGO = GameObject.Find(CameraBoundsName);
            drift.bounds = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        }

        new GameObject("Ecosystem", typeof(EcosystemKeeper));

        BuildMenuUI();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        if (fixedPredators > 0)
            Debug.Log($"Main menu: gave {fixedPredators} predator(s) a kinematic Rigidbody2D so they can catch prey. " +
                      $"The predators in {SceneFlow.Game} have none, so they can't catch prey there either.");
    }

    static void BuildMenuUI()
    {
        Font titleFont = LoadFont(TitleFontPath);
        Font uiFont = LoadFont(UiFontPath);
        Sprite[] fishFrames = FishFramePaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(s => s != null).ToArray();

        GameObject canvasGO = NewCanvas("Main Menu Canvas", 100);
        RectTransform root = (RectTransform)canvasGO.transform;

        // Title: white with a heavy dark outline and drop shadow, readable over sky or water.
        Text title = NewText("Title", root, "OCEANUS", titleFont, 200, Color.white, TextAnchor.MiddleCenter);
        Center(title.rectTransform, new Vector2(1600f, 260f), new Vector2(0f, 250f));
        Outline outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.02f, 0.07f, 0.16f, 1f);
        outline.effectDistance = new Vector2(6f, -6f);
        Shadow shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(0f, -14f);

        string[] names = { "START GAME", "OPTIONS" };
        var rows = new RectTransform[names.Length];
        var labels = new Text[names.Length];
        var fills = new Image[names.Length];
        var arrows = new Graphic[names.Length];
        for (int i = 0; i < names.Length; i++)
            BuildButton(root, names[i], uiFont, new Vector2(0f, -70f - 108f * i), i == 0,
                        out rows[i], out labels[i], out fills[i], out arrows[i]);

        Image cursor = NewImage("Fish Cursor", root, Color.white);
        cursor.preserveAspect = true;
        if (fishFrames.Length > 0) cursor.sprite = fishFrames[0];
        Center(cursor.rectTransform, new Vector2(72f, 72f), new Vector2(-ButtonSize.x * 0.5f - 60f, -70f));

        Text toast = NewText("Toast", root, "", uiFont, 24, Color.white, TextAnchor.MiddleCenter);
        Center(toast.rectTransform, new Vector2(1200f, 60f), new Vector2(0f, -300f));
        Outline toastOutline = toast.gameObject.AddComponent<Outline>();
        toastOutline.effectColor = Color.black;
        toastOutline.effectDistance = new Vector2(3f, -3f);
        toast.enabled = false;

        // Fade layer last, so it covers everything.
        Image fadeImage = NewImage("Fade", root, Color.black);
        Stretch(fadeImage.rectTransform);
        CanvasGroup fade = fadeImage.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0f;  // the menu fades it in from black when played
        fade.blocksRaycasts = false;

        MenuSelector selector = canvasGO.AddComponent<MenuSelector>();
        selector.options = rows;
        selector.labels = labels;
        selector.fills = fills;
        selector.arrows = arrows;
        selector.cursor = cursor.rectTransform;
        selector.cursorImage = cursor;
        selector.cursorFrames = fishFrames;
        selector.selectedFill = SelectedFill;
        selector.unselectedFill = Color.white;

        MainMenu menu = canvasGO.AddComponent<MainMenu>();
        menu.selector = selector;
        menu.fade = fade;
        menu.toast = toast;
    }

    static void BuildButton(Transform parent, string text, Font font, Vector2 position, bool selected,
                            out RectTransform row, out Text label, out Image fill, out Graphic arrow)
    {
        Image border = NewImage("Button - " + text, parent, Color.black);
        row = border.rectTransform;
        Center(row, ButtonSize, position);

        fill = NewImage("Fill", row, selected ? SelectedFill : Color.white);
        Stretch(fill.rectTransform, BorderWidth);

        Text arrowText = NewText("Arrow", row, ">", font, ButtonFontSize, Color.black, TextAnchor.MiddleLeft);
        Stretch(arrowText.rectTransform);
        arrowText.rectTransform.offsetMin = new Vector2(30f, 0f);
        arrowText.enabled = selected;
        arrow = arrowText;

        label = NewText("Label", row, text, font, ButtonFontSize, Color.black, TextAnchor.MiddleCenter);
        Stretch(label.rectTransform);
    }

    // ------------------------------------------------------------------ intro scene

    static void BuildIntroScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGO = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGO.tag = "MainCamera";
        camGO.transform.position = new Vector3(0f, 0f, -10f);
        Camera cam = camGO.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.orthographic = true;

        Font uiFont = LoadFont(UiFontPath);
        GameObject canvasGO = NewCanvas("Intro Canvas", 0);
        RectTransform root = (RectTransform)canvasGO.transform;

        Image black = NewImage("Black", root, Color.black);
        Stretch(black.rectTransform);

        Text line = NewText("Line", root, "", uiFont, 32, Color.white, TextAnchor.MiddleCenter);
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        line.lineSpacing = 1.5f;
        Center(line.rectTransform, new Vector2(1500f, 400f), Vector2.zero);

        Text hint = NewText("Skip Hint", root, "SPACE / CLICK  SKIP", uiFont, 16, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerRight);
        RectTransform hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(1f, 0f);
        hrt.sizeDelta = new Vector2(600f, 40f);
        hrt.anchoredPosition = new Vector2(-48f, 40f);

        IntroCutscene intro = canvasGO.AddComponent<IntroCutscene>();
        intro.line = line;
        intro.skipHint = hint;

        AssetDatabase.DeleteAsset(IntroPath);
        EditorSceneManager.SaveScene(scene, IntroPath);
    }

    // ------------------------------------------------------------------ build settings

    static void SetBuildOrder()
    {
        var ordered = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MenuPath, true),
            new EditorBuildSettingsScene(IntroPath, true),
            new EditorBuildSettingsScene(GamePath, true),
        };
        string[] mine = { MenuPath, IntroPath, GamePath };
        ordered.AddRange(EditorBuildSettings.scenes.Where(s => !mine.Contains(s.path)));
        EditorBuildSettings.scenes = ordered.ToArray();
    }

    // ------------------------------------------------------------------ UI helpers

    static Font LoadFont(string path)
    {
        if (AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer &&
            importer.fontRenderingMode != FontRenderingMode.HintedRaster)
        {
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;  // crisp pixels
            importer.SaveAndReimport();
        }
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static GameObject NewCanvas(string name, int order)
    {
        GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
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
        image.raycastTarget = false;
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
