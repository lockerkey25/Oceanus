using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Create Shark Chase Level". One click builds the
// SharkChase scene, the first level, which plays right after the intro cutscene:
//  1. Imports the shark (closed and open mouth) and the new ground strip from Assets/Chase,
//     and measures the ground's top edge so the fish can't swim into it.
//  2. Copies the Reef so the fish, HP bar, game over screen, audio, light and water
//     are exactly the same, then removes everything else (prey, predators, coral,
//     spawners, old seafloor, sky tiles, follow camera).
//  3. Adds the chase: auto-scrolling camera, endless ground and road patterns, the
//     shark, parallax sky and reef silhouettes, speed bubbles, the cinematic/tutorial
//     overlay, and the ChaseDirector that runs it all.
//  4. Build order becomes MainMenu, Intro, SharkChase, Reef. Saves and opens the scene.
// Running it again rebuilds SharkChase from the current Reef (your Reef isn't changed).
public static class ChaseSetup
{
    const string ScenesFolder = "Assets/Scenes";
    static string ReefPath => $"{ScenesFolder}/{SceneFlow.Game}.unity";
    static string ChasePath => $"{ScenesFolder}/{SceneFlow.Chase}.unity";
    static string MenuPath => $"{ScenesFolder}/{SceneFlow.MainMenu}.unity";
    static string IntroPath => $"{ScenesFolder}/{SceneFlow.Intro}.unity";

    // The hand-drawn frames (the older shark_closed / shark_open art is still in the folder).
    const string SharkClosedPath = "Assets/Chase/shark_idle_1.png";
    const string SharkSwimPath = "Assets/Chase/shark_idle_2.png";
    const string SharkOpenPath = "Assets/Chase/shark_bite.png";
    const float SharkPixelsPerUnit = 58f;
    const string GroundPath = "Assets/Chase/ground_strip.png";
    const string SkyPath = "Assets/Free-Sky-with-Clouds-Background-Pixel-Art6-1536x1024.png";
    const string CoralPath = "Assets/shelter.png";
    const string SeaweedPath = "Assets/seaweed.png";
    const string SpawnableFolder = "Assets/Prefabs/Spawnable";
    const string UiFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";
    const string TitleFontPath = "Assets/UI/Fonts/Jersey10-Regular.ttf";

    const float GroundPixelsPerUnit = 160f;  // ground strip about 1.1 units tall
    const float GroundBottomY = -2f;
    const float SharkScale = 1.35f;          // about 5.2 x 1.5 units
    const float CameraY = 1.25f;
    const float CameraSize = 3f;

    static readonly Color Navy = new Color(0.03f, 0.09f, 0.19f, 0.94f);
    static readonly Color KeyBlue = new Color(0.2f, 0.5f, 0.82f, 1f);

    [MenuItem("Oceanus/Scene Setup (already done)/Create Shark Chase Level", false, 601)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Shark Chase", "Press Stop first, then run this again.", "OK");
            return;
        }

        string missing = string.Join("\n", new[] { ReefPath, SharkClosedPath, SharkOpenPath, GroundPath }.Where(p => !File.Exists(p)));
        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog("Shark Chase", "Couldn't find:\n" + missing, "OK");
            return;
        }
        if (File.Exists(ChasePath) &&
            !EditorUtility.DisplayDialog("Shark Chase",
                "This replaces the existing SharkChase scene with a fresh one built from the Reef.", "Replace", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // 1. Art
        Sprite sharkClosed = ImportSprite(SharkClosedPath, SharkPixelsPerUnit, FilterMode.Point, SpriteAlignment.Center);
        Sprite sharkSwim = ImportSprite(SharkSwimPath, SharkPixelsPerUnit, FilterMode.Point, SpriteAlignment.Center);
        Sprite sharkOpen = ImportSprite(SharkOpenPath, SharkPixelsPerUnit, FilterMode.Point, SpriteAlignment.Center);
        Sprite ground = ImportSprite(GroundPath, GroundPixelsPerUnit, FilterMode.Point, SpriteAlignment.BottomCenter);
        float[] profile = MeasureTopEdge(GroundPath, 64);
        if (sharkClosed == null || sharkOpen == null || ground == null || profile == null)
        {
            EditorUtility.DisplayDialog("Shark Chase", "Couldn't import the shark or ground art in Assets/Chase.", "OK");
            return;
        }

        // 2. Copy the Reef and keep only what the chase reuses.
        AssetDatabase.DeleteAsset(ChasePath);
        if (!AssetDatabase.CopyAsset(ReefPath, ChasePath))
        {
            EditorUtility.DisplayDialog("Shark Chase", $"Couldn't copy {ReefPath}.", "OK");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(ChasePath, OpenSceneMode.Single);

        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        WaterSurface water = Object.FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include);
        Camera cam = Camera.main;
        if (player == null || water == null || cam == null)
        {
            EditorUtility.DisplayDialog("Shark Chase",
                "The Reef needs the player fish, a Water Surface and a Main Camera to build the chase from.", "OK");
            return;
        }

        SpriteRenderer fishRenderer = player.GetComponent<SpriteRenderer>();
        Material spriteMaterial = fishRenderer != null ? fishRenderer.sharedMaterial : null;
        SpriteRenderer skyInScene = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include)
            .FirstOrDefault(s => s.sprite != null && AssetDatabase.GetAssetPath(s.sprite) == SkyPath);
        float skyY = skyInScene != null ? skyInScene.transform.position.y : 6.9f;
        string skyLayer = skyInScene != null ? skyInScene.sortingLayerName : "bg";
        int skyOrder = skyInScene != null ? skyInScene.sortingOrder : -50;
        Material skyMaterial = skyInScene != null ? skyInScene.sharedMaterial : spriteMaterial;

        int removed = StripToEssentials(scene, cam);

        // NEW: in the chase copy only, swap the fish's Reef script for the chase script
        // (same settings carried over). The original Reef scene is not touched.
        PlayerMovement_chase chasePlayer = SwapToChasePlayer(player);
        player = null;  // the old component is gone; use chasePlayer from here on

        // 3. Camera, fish, water
        foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
        {
            string type = mb.GetType().Name;
            if (type == "CinemachineBrain" || mb is CameraFollow || mb is MenuCameraDrift ||
                mb is MouseParallax || mb is ParallaxDepth)
                Object.DestroyImmediate(mb);
        }
        cam.orthographic = true;
        cam.orthographicSize = CameraSize;
        cam.transform.SetPositionAndRotation(new Vector3(0f, CameraY, -10f), Quaternion.identity);
        ChaseCamera chaseCamera = cam.gameObject.AddComponent<ChaseCamera>();
        chaseCamera.baseY = CameraY;
        chaseCamera.minBottom = GroundBottomY + 0.1f;
        chaseCamera.size = CameraSize;

        chasePlayer.chaseCamera = chaseCamera;  // NEW: the 60% screen limit reads this camera
        chasePlayer.transform.position = new Vector3(-CameraSize * 16f / 9f + 3.6f, 1.2f,
                                                     chasePlayer.transform.position.z);  // CHANGED

        water.followCamera = true;
        water.followTarget = cam.transform;
        water.left = -12f;
        water.right = 12f;
        water.scrollSpeed = 0f;
        water.tintBottomY = GroundBottomY - 0.3f;
        water.enabled = false;  // rebuild its meshes with the new settings
        water.enabled = true;

        // Level
        GameObject levelGO = new GameObject("Chase Level");
        ChaseLevel level = levelGO.AddComponent<ChaseLevel>();
        level.chaseCamera = chaseCamera;
        level.spriteMaterial = spriteMaterial;
        level.surfaceY = water.restY;
        level.groundSprite = ground;
        level.groundProfile = profile;
        level.groundBottomY = GroundBottomY;
        level.groundOriginX = -20f;
        level.trashPrefabs = LoadPrefabs("Trash_trash");
        level.foodPrefabs = LoadPrefabs("Food_");
        level.decorSprites = LoadSprites(CoralPath);

        // Shark
        GameObject sharkGO = new GameObject("Shark");
        sharkGO.transform.position = new Vector3(-12f, 1.2f, 0f);
        sharkGO.transform.localScale = new Vector3(SharkScale, SharkScale, 1f);
        SpriteRenderer sharkRenderer = sharkGO.AddComponent<SpriteRenderer>();
        sharkRenderer.sprite = sharkClosed;
        if (spriteMaterial != null) sharkRenderer.sharedMaterial = spriteMaterial;
        sharkRenderer.sortingLayerName = fishRenderer != null ? fishRenderer.sortingLayerName : "Default";
        sharkRenderer.sortingOrder = (fishRenderer != null ? fishRenderer.sortingOrder : 0) + 5;  // in front of the fish
        ChaseShark shark = sharkGO.AddComponent<ChaseShark>();
        shark.chaseCamera = chaseCamera;
        shark.player = chasePlayer;  // CHANGED
        shark.level = level;
        shark.body = sharkRenderer;
        shark.closedMouth = sharkClosed;
        shark.openMouth = sharkOpen;
        shark.mouthOffset = new Vector2(1.39f, -0.18f);  // just behind the nose, on the jaw line
        shark.swimFrame = sharkSwim;
        shark.biteRadius = 0.4f;
        shark.bodyHalfHeight = 0.45f;

        // Backgrounds and effects
        GameObject fx = new GameObject("Chase FX");

        ParallaxLoop sky = NewChild<ParallaxLoop>(fx, "Sky");
        sky.sprite = LoadSprites(SkyPath).FirstOrDefault();
        sky.factor = 0.06f;
        sky.y = skyY;
        sky.material = skyMaterial;
        sky.sortingLayer = skyLayer;
        sky.sortingOrder = skyOrder;

        Sprite[] silhouettes = LoadSprites(CoralPath).Concat(LoadSprites(SeaweedPath)).ToArray();

        ParallaxScatter far = NewChild<ParallaxScatter>(fx, "Far Reef Silhouettes");
        far.sprites = silhouettes;
        far.factor = 0.5f;
        far.baselineY = -1.05f;
        far.spacing = new Vector2(1.8f, 4.5f);
        far.height = new Vector2(0.6f, 1.2f);
        far.color = new Color(0.07f, 0.22f, 0.36f, 0.9f);
        far.material = spriteMaterial;
        far.sortingLayer = water.bodySortingLayer;
        far.sortingOrder = water.bodySortingOrder + 10;  // in front of the far ocean art

        ParallaxScatter near = NewChild<ParallaxScatter>(fx, "Near Silhouettes");
        near.sprites = silhouettes;
        near.factor = 1.45f;
        near.baselineY = GroundBottomY - 0.15f;
        near.spacing = new Vector2(8f, 15f);
        near.height = new Vector2(0.8f, 1.3f);
        near.color = new Color(0.01f, 0.04f, 0.09f, 0.92f);
        near.material = spriteMaterial;
        near.sortingLayer = "overlay";
        near.sortingOrder = 8;

        SpeedBubbles bubbles = NewChild<SpeedBubbles>(fx, "Speed Bubbles");
        bubbles.player = chasePlayer;  // CHANGED (SpeedBubbles' player field must be PlayerMovement_chase too)
        bubbles.chaseCamera = chaseCamera;
        bubbles.level = level;
        bubbles.material = spriteMaterial;

        // Overlay and director
        ChaseTutorialUI ui = BuildOverlay();

        GameObject directorGO = new GameObject("Chase Director");
        ChaseDirector director = directorGO.AddComponent<ChaseDirector>();
        director.chaseCamera = chaseCamera;
        director.shark = shark;
        director.level = level;
        director.ui = ui;
        director.player = chasePlayer;                               // CHANGED
        director.health = chasePlayer.GetComponent<FishHealth>();   // CHANGED
        director.water = water;

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        SetBuildOrder();
        Selection.activeGameObject = directorGO;

        Debug.Log($"Shark chase built: {ChasePath} ({removed} Reef objects left out). " +
                  $"Trash types: {level.trashPrefabs.Length}, food types: {level.foodPrefabs.Length}. " +
                  "Build order: MainMenu, Intro, SharkChase, Reef. " +
                  (saved ? "Scene saved. Press Play to try it." : "Saving failed, press Cmd+S."));
    }

    // NEW: replaces the Reef player script with the chase one on the same object, carrying
    // over every setting the two share (speed, dash, tags, death, ...). Settings only the
    // chase script has (like the 60% screen limit) start at their defaults.
    static PlayerMovement_chase SwapToChasePlayer(PlayerMovement old)
    {
        GameObject fish = old.gameObject;
        PlayerMovement_chase chase = fish.GetComponent<PlayerMovement_chase>();
        if (chase == null) chase = fish.AddComponent<PlayerMovement_chase>();

        string settings = JsonUtility.ToJson(old);
        JsonUtility.FromJsonOverwrite(settings, chase);

        Object.DestroyImmediate(old);
        return chase;
    }

    // ------------------------------------------------------------------ scene stripping

    // Keeps the root objects the chase reuses and deletes the rest. Returns how many were removed.
    static int StripToEssentials(Scene scene, Camera cam)
    {
        var keep = new HashSet<GameObject>();
        void Keep(Component c) { if (c != null) keep.Add(c.transform.root.gameObject); }

        foreach (var c in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<PlayerMovement_chase>(FindObjectsInactive.Include)) Keep(c);  // NEW
        foreach (var c in Object.FindObjectsByType<HPBar>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<GameOverMenu>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<AudioManager>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<MusicStarter>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include)) Keep(c);
        foreach (var c in Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include))
            if (c != null && c.GetType().Name == "Light2D") Keep(c);
        Keep(cam);

        int removed = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (keep.Contains(root)) continue;
            Object.DestroyImmediate(root);
            removed++;
        }
        return removed;
    }

    // ------------------------------------------------------------------ overlay UI

    static ChaseTutorialUI BuildOverlay()
    {
        Font uiFont = LoadFont(UiFontPath);
        Font titleFont = LoadFont(TitleFontPath);

        GameObject canvasGO = new GameObject("Chase Canvas", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;  // above the HP bar (100), below the game over screen (200)
        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)canvasGO.transform;

        ChaseTutorialUI ui = canvasGO.AddComponent<ChaseTutorialUI>();

        // Danger: red vignette and left-edge warning (their gradients are generated at runtime).
        Image vignette = NewImage("Danger Vignette", root, new Color(0.85f, 0f, 0.05f, 0f));
        Stretch(vignette.rectTransform);
        Image warning = NewImage("Edge Warning", root, new Color(1f, 0.12f, 0.08f, 0f));
        RectTransform wrt = warning.rectTransform;
        wrt.anchorMin = new Vector2(0f, 0f);
        wrt.anchorMax = new Vector2(0f, 1f);
        wrt.pivot = new Vector2(0f, 0.5f);
        wrt.sizeDelta = new Vector2(520f, 0f);
        wrt.anchoredPosition = Vector2.zero;

        // Distance counter, top right.
        Text distance = NewText("Distance", root, "0 m", uiFont, 26, Color.white, TextAnchor.UpperRight);
        Outlined(distance, 3f);
        RectTransform drt = distance.rectTransform;
        drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(1f, 1f);
        drt.sizeDelta = new Vector2(500f, 50f);
        drt.anchoredPosition = new Vector2(-48f, -44f);

        // Hint line near the bottom.
        Text hint = NewText("Hint", root, "", uiFont, 20, Color.white, TextAnchor.MiddleCenter);
        Outlined(hint, 3f);
        RectTransform hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0f);
        hrt.pivot = new Vector2(0.5f, 0.5f);
        hrt.sizeDelta = new Vector2(1700f, 50f);
        hrt.anchoredPosition = new Vector2(0f, 90f);

        // Big punch words ("SWIM!", "NICE!").
        Text punch = NewText("Punch", root, "", titleFont, 170, Color.white, TextAnchor.MiddleCenter);
        Center(punch.rectTransform, new Vector2(1500f, 260f), new Vector2(0f, 230f));
        Outline po = punch.gameObject.AddComponent<Outline>();
        po.effectColor = new Color(0.02f, 0.07f, 0.16f, 1f);
        po.effectDistance = new Vector2(6f, -6f);
        Shadow ps = punch.gameObject.AddComponent<Shadow>();
        ps.effectColor = new Color(0f, 0f, 0f, 0.55f);
        ps.effectDistance = new Vector2(0f, -12f);

        // Tutorial prompt: dim behind, then a navy card with a title, keys and a line of text.
        Image dim = NewImage("Prompt Dim", root, new Color(0f, 0f, 0f, 0f));
        Stretch(dim.rectTransform);

        RectTransform promptRT = NewRect("Prompt", root);
        Center(promptRT, new Vector2(820f, 440f), new Vector2(0f, 20f));
        CanvasGroup prompt = promptRT.gameObject.AddComponent<CanvasGroup>();
        prompt.alpha = 0f;
        prompt.blocksRaycasts = false;
        Image border = NewImage("Border", promptRT, Color.black);
        Stretch(border.rectTransform);
        Image card = NewImage("Card", promptRT, Navy);
        Stretch(card.rectTransform, 8f);

        Text title = NewText("Title", promptRT, "SWIM", uiFont, 44, Color.white, TextAnchor.MiddleCenter);
        Center(title.rectTransform, new Vector2(760f, 70f), new Vector2(0f, 155f));
        Text body = NewText("Body", promptRT, "", uiFont, 18, new Color(0.8f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
        body.lineSpacing = 1.5f;
        Center(body.rectTransform, new Vector2(760f, 90f), new Vector2(0f, -160f));

        var keys = new List<ChaseTutorialUI.KeyIcon>();
        RectTransform swim = NewRect("Swim Keys", promptRT);
        Center(swim, new Vector2(400f, 220f), new Vector2(0f, 10f));
        keys.Add(BuildKey(swim, "W", Key.W, uiFont, new Vector2(0f, 52f), new Vector2(88f, 88f)));
        keys.Add(BuildKey(swim, "A", Key.A, uiFont, new Vector2(-100f, -48f), new Vector2(88f, 88f)));
        keys.Add(BuildKey(swim, "S", Key.S, uiFont, new Vector2(0f, -48f), new Vector2(88f, 88f)));
        keys.Add(BuildKey(swim, "D", Key.D, uiFont, new Vector2(100f, -48f), new Vector2(88f, 88f)));

        RectTransform dash = NewRect("Dash Keys", promptRT);
        Center(dash, new Vector2(460f, 120f), new Vector2(0f, 10f));
        keys.Add(BuildKey(dash, "SPACE", Key.Space, uiFont, Vector2.zero, new Vector2(440f, 92f)));
        dash.gameObject.SetActive(false);

        // Letterbox bars, then the fade (on top of everything).
        RectTransform top = NewImage("Letterbox Top", root, Color.black).rectTransform;
        top.anchorMin = new Vector2(0f, 1f);
        top.anchorMax = new Vector2(1f, 1f);
        top.pivot = new Vector2(0.5f, 1f);
        top.sizeDelta = new Vector2(0f, 0f);
        top.anchoredPosition = Vector2.zero;
        RectTransform bottom = NewImage("Letterbox Bottom", root, Color.black).rectTransform;
        bottom.anchorMin = new Vector2(0f, 0f);
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.sizeDelta = new Vector2(0f, 0f);
        bottom.anchoredPosition = Vector2.zero;

        Image fadeImage = NewImage("Fade", root, Color.black);
        Stretch(fadeImage.rectTransform);
        CanvasGroup fade = fadeImage.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 1f;  // the scene opens on black and fades in
        fade.blocksRaycasts = false;

        ui.fade = fade;
        ui.letterboxTop = top;
        ui.letterboxBottom = bottom;
        ui.vignette = vignette;
        ui.edgeWarning = warning;
        ui.prompt = prompt;
        ui.dim = dim;
        ui.promptTitle = title;
        ui.promptBody = body;
        ui.swimKeys = swim.gameObject;
        ui.dashKeys = dash.gameObject;
        ui.keys = keys.ToArray();
        ui.punch = punch;
        ui.hint = hint;
        ui.distance = distance;
        return ui;
    }

    static ChaseTutorialUI.KeyIcon BuildKey(Transform parent, string label, Key key, Font font, Vector2 position, Vector2 size)
    {
        Image keyBorder = NewImage("Key " + label, parent, Color.black);
        Center(keyBorder.rectTransform, size, position);
        Image fill = NewImage("Fill", keyBorder.rectTransform, Color.white);
        Stretch(fill.rectTransform, 6f);
        Text text = NewText("Label", keyBorder.rectTransform, label, font, label.Length > 1 ? 26 : 32, Color.black, TextAnchor.MiddleCenter);
        Stretch(text.rectTransform);
        return new ChaseTutorialUI.KeyIcon { key = key, fill = fill };
    }

    // ------------------------------------------------------------------ assets

    public static Sprite ImportSprite(string path, float pixelsPerUnit, FilterMode filter, SpriteAlignment pivot)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = filter;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Height of the art's top edge across its width (0 = bottom, 1 = top), read straight
    // from the PNG. Each sample takes the median of a few columns to ignore stray pixels.
    public static float[] MeasureTopEdge(string path, int samples)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path))) return null;
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();

            int TopOf(int x)
            {
                for (int y = h - 1; y >= 0; y--)  // row 0 is the bottom
                    if (px[y * w + x].a > 127) return y + 1;
                return 0;
            }

            var result = new float[samples];
            var column = new List<int>();
            for (int i = 0; i < samples; i++)
            {
                int cx = Mathf.RoundToInt(i * (w - 1f) / (samples - 1f));
                column.Clear();
                for (int dx = -3; dx <= 3; dx++) column.Add(TopOf(Mathf.Clamp(cx + dx, 0, w - 1)));
                column.Sort();
                result[i] = column[column.Count / 2] / (float)h;
            }
            return result;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }

    static GameObject[] LoadPrefabs(string namePrefix)
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { SpawnableFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileName(p).StartsWith(namePrefix))
            .OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            .Where(g => g != null)
            .ToArray();
    }

    static Sprite[] LoadSprites(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToArray();
    }

    static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static void SetBuildOrder()
    {
        string[] order = { MenuPath, IntroPath, ChasePath, ReefPath };
        var scenes = order.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToList();
        scenes.AddRange(EditorBuildSettings.scenes.Where(s => !order.Contains(s.path)));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------------ helpers

    static T NewChild<T>(GameObject parent, string name) where T : Component
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go.AddComponent<T>();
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

    static void Outlined(Text text, float width)
    {
        Outline o = text.gameObject.AddComponent<Outline>();
        o.effectColor = Color.black;
        o.effectDistance = new Vector2(width, -width);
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