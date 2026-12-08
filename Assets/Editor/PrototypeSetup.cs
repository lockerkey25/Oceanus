using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Oceanus > Visual Effects (switches) and Oceanus > Scene Setup (already done) > Visual FX (adding/removing): the depth/atmosphere kit and the canister main menu. All reversible:
//   Depth FX On (all scenes)   : checkmark, project-wide switch (saved in Resources/OceanusVisualSettings).
//   Canister Main Menu On      : checkmark; when on, the game uses the MainMenuCanister scene as its menu.
//   Add / Remove Depth FX ...  : put or take the single "Depth FX (prototype)" object in scenes.
//   Build Canister Menu Scene  : makes Assets/Scenes/MainMenuCanister.unity from a COPY of MainMenu
//                                (the original MainMenu scene is not changed).
// Oceanus > Art Tools > Normal Maps: Generate makes <sprite>_n.png next to each selected sprite texture and
//   links it as the sprite's _NormalMap; Remove unlinks it and moves the generated file to the trash.
public static class PrototypeSetup
{
    const string DepthName = "Depth FX (prototype)";
    const string CanisterName = "Canister Menu (prototype)";
    const string SettingsPath = "Assets/Resources/OceanusVisualSettings.asset";
    const string MenuPath = "Assets/Scenes/MainMenu.unity";
    const string CanisterPath = "Assets/Scenes/MainMenuCanister.unity";
    static readonly string[] DepthScenes = { "Assets/Scenes/MainMenu.unity", CanisterPath, "Assets/Scenes/SharkChase.unity", "Assets/Scenes/Reef.unity" };
    // Overfishing (bird stage) is left out: it's mostly above water.

    // ------------------------------------------------------------------ switches
    const string DepthToggle = "Oceanus/Visual Effects/Depth FX On (all scenes)";
    const string CanisterToggle = "Oceanus/Visual Effects/Canister Main Menu On";

    static VisualSettings Settings()
    {
        VisualSettings vs = AssetDatabase.LoadAssetAtPath<VisualSettings>(SettingsPath);
        if (vs == null)
        {
            Directory.CreateDirectory("Assets/Resources");
            vs = ScriptableObject.CreateInstance<VisualSettings>();
            AssetDatabase.CreateAsset(vs, SettingsPath);
            AssetDatabase.SaveAssets();
        }
        return vs;
    }

    [MenuItem(DepthToggle, false, 400)]
    static void ToggleDepth()
    {
        VisualSettings vs = Settings();
        Undo.RecordObject(vs, "Toggle Depth FX");
        vs.depthFX = !vs.depthFX;
        EditorUtility.SetDirty(vs); AssetDatabase.SaveAssets();
        Debug.Log("Oceanus: Depth FX " + (vs.depthFX ? "ON" : "OFF") + " in every scene (applies next time a scene starts).");
    }
    [MenuItem(DepthToggle, true)]
    static bool ToggleDepthCheck() { Menu.SetChecked(DepthToggle, VisualSettings.DepthFXOn); return true; }

    [MenuItem(CanisterToggle, false, 401)]
    static void ToggleCanister()
    {
        VisualSettings vs = Settings();
        Undo.RecordObject(vs, "Toggle Canister Menu");
        vs.canisterMenu = !vs.canisterMenu;
        EditorUtility.SetDirty(vs); AssetDatabase.SaveAssets();
        if (vs.canisterMenu && AssetDatabase.LoadAssetAtPath<SceneAsset>(CanisterPath) == null)
            Dialog("Canister menu switched on, but its scene doesn't exist yet. Run Oceanus > Scene Setup (already done) > Build Canister Menu Scene.");
        else
            Debug.Log("Oceanus: main menu is now the " + (vs.canisterMenu ? "CANISTER prototype" : "ORIGINAL menu") + ".");
    }
    [MenuItem(CanisterToggle, true)]
    static bool ToggleCanisterCheck() { Menu.SetChecked(CanisterToggle, VisualSettings.CanisterMenuOn); return true; }

    // ------------------------------------------------------------------ Depth FX
    [MenuItem("Oceanus/Scene Setup (already done)/Visual FX/Add Depth FX To Open Scene", false, 660)]
    static void AddDepthFXOpen() { AddDepthFX(EditorSceneManager.GetActiveScene().path); Save("Depth FX added to the open scene."); }

    [MenuItem("Oceanus/Scene Setup (already done)/Visual FX/Add Depth FX To All Scenes", false, 661)]
    static void AddDepthFXAll() => ForEachScene(DepthScenes, AddDepthFX, "Depth FX added to: ");

    [MenuItem("Oceanus/Scene Setup (already done)/Visual FX/Remove Depth FX From All Scenes", false, 662)]
    static void RemoveDepthFXAll() => ForEachScene(DepthScenes, path =>
    {
        foreach (DepthFX fx in Object.FindObjectsByType<DepthFX>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(fx.gameObject);
    }, "Depth FX removed from: ");

    static void AddDepthFX(string scenePath)
    {
        if (scenePath == CanisterPath) return;   // the canister menu draws its own scene behind the can (AbyssalBackdrop)
        DepthFX fx = Object.FindAnyObjectByType<DepthFX>(FindObjectsInactive.Include);
        if (fx == null)
        {
            GameObject go = new GameObject(DepthName);
            Undo.RegisterCreatedObjectUndo(go, "Add Depth FX");
            fx = go.AddComponent<DepthFX>();
        }
        fx.gameObject.SetActive(true);
        fx.enabled = true;
        fx.layerShader = Shader.Find("Oceanus/DepthFX/Layer");
        fx.raysShader = Shader.Find("Oceanus/DepthFX/GodRays");
        fx.causticsShader = Shader.Find("Oceanus/DepthFX/Caustics");
        fx.tintShader = Shader.Find("Oceanus/DepthFX/DepthTint");
        fx.particleShader = Shader.Find("Oceanus/DepthFX/SoftParticle");
        fx.planeShader = Shader.Find("Oceanus/DepthFX/SurfacePlane");
        fx.occluderShader = Shader.Find("Oceanus/DepthFX/Occluder");
        fx.layersShader = Shader.Find("Oceanus/DepthFX/SurfaceLayers");
        fx.surfaceLayers = true; fx.layeredTerrain = false;
        // Shared look (re-running this menu resets these): perspective surface on, blurry ridges and
        // white specks off (they read like microplastics), softer light.
        fx.surfacePlane = true; fx.planeUsesWaterArt = true; fx.parallaxRidges = false; fx.marineSnow = false;
        fx.raysIntensity = 0.25f; fx.causticsIntensity = 0.1f;
        fx.planeSortingLayer = ""; fx.planeOrder = -35; fx.planeBelowFade = 0f; fx.planeDrift = 0f;

        string scene = Path.GetFileNameWithoutExtension(scenePath);
        switch (scene)
        {
            case "MainMenu":   // still camera: ridges on screen, mouse parallax
                fx.ridgesFollowView = true; fx.ridgeViewTops = new[] { 0.42f, 0.30f, 0.18f };
                fx.mouseParallax = 0.35f; fx.floorY = -12f; fx.maxTint = 0.3f;
                fx.diverLight = false; fx.foregroundKelp = false;
                break;
            case "MainMenuCanister":   // fully submerged aquarium
                fx.ridgesFollowView = true; fx.ridgeViewTops = new[] { 0.55f, 0.38f, 0.20f };
                fx.mouseParallax = 0.45f; fx.floorY = -5f; fx.maxTint = 0.5f;
                fx.diverLight = false; fx.foregroundKelp = false; fx.raysIntensity = 0.3f;
                fx.maxTint = 0.35f;
                // The surface sits just above the top of the screen, so the top half is its underside in
                // perspective, drifting slowly. Drawn over the backdrop's water (Default 10), behind its junk.
                fx.planeSortingLayer = "Default"; fx.planeOrder = 11; fx.planeBelowFade = 0.25f; fx.planeDrift = 0.15f;
                {
                    Camera mc = Camera.main;
                    WaterSurface ws = Object.FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include);
                    if (ws != null && mc != null)
                    {
                        ws.restY = mc.transform.position.y + mc.orthographicSize + 0.3f;
                        ws.showTint = false;   // the flat blue strip would sit over the can
                        EditorUtility.SetDirty(ws);
                    }
                    CanisterMenu can = Object.FindAnyObjectByType<CanisterMenu>(FindObjectsInactive.Include);
                    if (can != null)
                    {
                        can.tilt = 15f;   // top leans left
                        can.paintColor = new Color(0.62f, 0.90f, 0.90f);
                        can.paintSelectedColor = Color.white;
                        can.dividerLines = true;
                        EditorUtility.SetDirty(can);
                    }
                }
                break;
            // The story goes deeper as it goes on: each stage a little darker (Global Light 2D scale).
            case "SharkChase":   // keep the chase readable: no foreground kelp
                fx.ridgesFollowView = true; fx.ridgeViewTops = new[] { 0.35f, 0.24f, 0.12f };
                fx.mouseParallax = 0f; fx.floorY = -10f; fx.maxTint = 0.3f;
                fx.diverLight = false; fx.foregroundKelp = false; fx.globalLightScale = 0.85f;   // first stage: bright blue water
                fx.spotLight = true; fx.spotIntensity = 0.9f; fx.spotAngle = 75f;           // soft light from above: shows the shark's normal maps
                fx.layeredTerrain = false; fx.terrainBaseline = -1.0f;                         // generated rocks: off (user prefers the original ground)
                break;
            default:   // Reef: world depths, everything on
                fx.ridgesFollowView = false; fx.mouseParallax = 0f; fx.floorY = -23f; fx.maxTint = 0.75f;
                fx.diverLight = true; fx.foregroundKelp = false; fx.globalLightScale = 0.85f;   // deeper: a bit darker
                fx.layeredTerrain = true; fx.terrainBaseline = -23f;                           // far rock layers behind the reef (the coral stage keeps them)
                fx.terrainHeights = new[] { 7f, 5.5f, 4f };
                break;
        }
        // Player fish shading: make its normal maps if they don't exist yet.
        var fishPaths = PlayerSpritePaths();
        if (fishPaths != null)
        {
            var missing = new List<string>();
            foreach (string fp in fishPaths) if (!File.Exists(Path.ChangeExtension(fp, null) + "_n.png")) missing.Add(fp);
            if (missing.Count > 0) GenerateFor(missing, 1);
        }
        EditorUtility.SetDirty(fx);
    }

    // ------------------------------------------------------------------ Water FX
    const string WaterToggle = "Oceanus/Visual Effects/Water FX On (all scenes)";
    const string WaterName = "Water FX (prototype)";
    const string RendererPath = "Assets/Settings/Renderer2D.asset";

    [MenuItem(WaterToggle, false, 402)]
    static void ToggleWater()
    {
        VisualSettings vs = Settings();
        Undo.RecordObject(vs, "Toggle Water FX");
        vs.waterFX = !vs.waterFX;
        EditorUtility.SetDirty(vs); AssetDatabase.SaveAssets();
        Debug.Log("Oceanus: Water FX " + (vs.waterFX ? "ON" : "OFF") + " in every scene.");
    }
    [MenuItem(WaterToggle, true)]
    static bool ToggleWaterCheck() { Menu.SetChecked(WaterToggle, VisualSettings.WaterFXOn); return true; }

    [MenuItem("Oceanus/Scene Setup (already done)/Visual FX/Add Water FX To All Scenes", false, 663)]
    static void AddWaterAll()
    {
        bool refr = SetRefractionTexture(true);
        ForEachScene(DepthScenes, path =>
        {
            if (path == CanisterPath) return;   // no water surface there any more: AbyssalBackdrop draws that scene
            if (Object.FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include) == null) return;
            WaterFX fx = Object.FindAnyObjectByType<WaterFX>(FindObjectsInactive.Include);
            if (fx == null) fx = new GameObject(WaterName).AddComponent<WaterFX>();
            fx.gameObject.SetActive(true);
            fx.surfaceShader = Shader.Find("Oceanus/Water/SurfaceFX");
            fx.particleShader = Shader.Find("Oceanus/Water/Particle");
            fx.refractionAvailable = refr;
            EditorUtility.SetDirty(fx);
        }, "Water FX added to: ");
    }

    [MenuItem("Oceanus/Scene Setup (already done)/Visual FX/Remove Water FX From All Scenes", false, 664)]
    static void RemoveWaterAll()
    {
        ForEachScene(DepthScenes, path =>
        {
            foreach (WaterFX fx in Object.FindObjectsByType<WaterFX>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(fx.gameObject);
        }, "Water FX removed from: ");
        SetRefractionTexture(false);
    }

    // Refraction reads a copy of the screen the 2D renderer makes after the "shelter" sorting layer
    // (everything in the world, before the "overlay" layer where the water effects draw).
    // Turning it off puts the renderer back to how it was (-1 = no copy).
    static bool SetRefractionTexture(bool on)
    {
        Object rd = AssetDatabase.LoadMainAssetAtPath(RendererPath);
        if (rd == null) return false;
        SerializedObject so = new SerializedObject(rd);
        SerializedProperty bound = so.FindProperty("m_CameraSortingLayersTextureBound");
        if (bound == null) return false;
        int shelter = SortingLayer.NameToID("shelter");
        if (on && shelter == 0) return false;
        bound.intValue = on ? shelter : -1;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(rd); AssetDatabase.SaveAssets();
        return on;
    }

    // ------------------------------------------------------------------ Canister menu scene
    [MenuItem("Oceanus/Scene Setup (already done)/Build Canister Menu Scene", false, 680)]
    static void BuildCanisterScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CanisterPath) != null &&
            !EditorUtility.DisplayDialog("Oceanus", "MainMenuCanister already exists. Rebuild it from a fresh copy of MainMenu?", "Rebuild", "Cancel"))
            return;

        // 0. Take the earlier in-place prototype out of the original menu scene, if it's there.
        var menuScene = EditorSceneManager.OpenScene(MenuPath);
        bool changed = false;
        foreach (CanisterMenu old in Object.FindObjectsByType<CanisterMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { Object.DestroyImmediate(old.gameObject); changed = true; }
        if (changed) EditorSceneManager.SaveScene(menuScene);

        // 1. Copy the original menu scene (keeps all the menu wiring: options, endless, catalog...).
        AssetDatabase.DeleteAsset(CanisterPath);
        AssetDatabase.CopyAsset(MenuPath, CanisterPath);
        var scene = EditorSceneManager.OpenScene(CanisterPath);

        // 2. Sink it: raise the water surface above the view, so the whole screen is underwater.
        WaterSurface water = Object.FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include);
        Camera cam = Camera.main;
        if (water != null && cam != null)
        {
            water.restY = cam.transform.position.y + cam.orthographicSize + 2.5f;
            EditorUtility.SetDirty(water);
        }
        // Sky art would sit above the (now higher) surface; turn it off rather than delete it.
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (sr.gameObject.name.Contains("Sky")) sr.gameObject.SetActive(false);

        // 3. Only the canister stays. The copied aquarium (fish, corals, floor, water surface and the
        //    depth / water effects) is switched off, not deleted: CanisterMenu adds AbyssalBackdrop,
        //    which draws the whole scene behind the can in code.
        foreach (GameObject rootObject in scene.GetRootGameObjects())
            if (IsAquarium(rootObject)) rootObject.SetActive(false);
        GameObject go = new GameObject(CanisterName);
        go.AddComponent<CanisterMenu>().mainMenu = Object.FindAnyObjectByType<MainMenu>();
        EditorSceneManager.SaveScene(scene);

        // 4. Build Settings: add after MainMenu, so the game can load it.
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(e => e.path == CanisterPath))
        {
            int at = list.FindIndex(e => e.path == MenuPath);
            list.Insert(at >= 0 ? at + 1 : list.Count, new EditorBuildSettingsScene(CanisterPath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // 5. Switch the game over to it (undo with the "Canister Main Menu On" checkmark).
        VisualSettings vs = Settings();
        vs.canisterMenu = true;
        EditorUtility.SetDirty(vs); AssetDatabase.SaveAssets();
        Dialog("Built Assets/Scenes/MainMenuCanister.unity and switched the main menu to it.\n\n" +
               "Press Play here, or from the MainMenu scene (it hops over). Untick Oceanus > Visual Effects > Canister Main Menu On to go back to the original menu.");
    }

    // Part of the old aquarium menu: anything drawn with sprites, the water, the spawners and the
    // effect kits. The camera, the light, the UI canvases and the helpers are left alone.
    static bool IsAquarium(GameObject g)
    {
        if (g.GetComponentInChildren<Canvas>(true) != null || g.GetComponentInChildren<Camera>(true) != null) return false;
        return g.GetComponentInChildren<SpriteRenderer>(true) != null || g.GetComponentInChildren<WaterSurface>(true) != null
            || g.GetComponentInChildren<EcosystemKeeper>(true) != null || g.GetComponentInChildren<ItemSpawner>(true) != null
            || g.GetComponentInChildren<DepthFX>(true) != null || g.GetComponentInChildren<WaterFX>(true) != null;
    }

    // ------------------------------------------------------------------ Canister menu look (one click)
    // Grey can with some rust and the butterfly fish's blue outline, big OCEANUS title on the right
    // (rule of thirds: can on the left third, title on the upper-right third), boxed highlight with the
    // > pointer and fish, aquarium of the game's own fish and trash, normal maps for them, and the shark
    // chase's dark silhouette scatter layers switched off (not deleted).
    [MenuItem("Oceanus/Scene Setup (already done)/Apply Canister Menu Look", false, 681)]
    static void ApplyCanisterLook()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        { Dialog("Unity is still compiling/importing. Wait for the spinner in the bottom-right to finish, then run this again."); return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CanisterPath) == null) { Dialog("Build the canister menu scene first (Build Canister Menu Scene)."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string start = EditorSceneManager.GetActiveScene().path;

        Sprite[] fishSprites = SpritesAt("Assets/npcfish1.png", "Assets/npcfish2.png", "Assets/npcfish3.png", "Assets/npcfish4.png");
        Sprite[] trashSprites = SpritesAt("Assets/trash1.png", "Assets/trash2.png", "Assets/trash3.png", "Assets/trash4.png");

        // 1. Normal maps for everything the aquarium shows (only the missing ones).
        var need = new List<string>();
        foreach (Sprite sp in fishSprites) AddIfMissing(need, sp);
        foreach (Sprite sp in trashSprites) AddIfMissing(need, sp);
        int made = need.Count > 0 ? GenerateFor(need, 3) : 0;

        // 2. The canister scene.
        var sc = EditorSceneManager.OpenScene(CanisterPath);
        CanisterMenu can = Object.FindAnyObjectByType<CanisterMenu>(FindObjectsInactive.Include);
        if (can != null)
        {
            Undo.RecordObject(can, "Canister Menu Look");
            can.tilt = 15f;                                      // top leans left
            can.screenPosition = new Vector2(0.27f, 0.46f);      // left third, nudged left
            can.metalColor = new Color(0.60f, 0.62f, 0.64f);
            can.rustCoverage = 0.78f; can.barnacles = 30; can.waterBlend = 0.18f;
            can.outlineColor = new Color(32f / 255f, 34f / 255f, 189f / 255f);
            can.paintColor = new Color(0.62f, 0.90f, 0.90f); can.paintSelectedColor = Color.white;
            can.dividerLines = true; can.dividerColor = new Color(0.62f, 0.90f, 0.90f, 0.75f);
            can.logoOnCan = false; can.titlePosition = new Vector2(0.69f, 0.50f); can.backgroundLighten = 0.4f; can.bigTitleSize = 200;   // upper-right third
            can.hoverBox = true;
            can.aquarium = true; can.aquariumFish = fishSprites; can.aquariumTrash = trashSprites;
            can.dramaticLight = true;
            EditorUtility.SetDirty(can);
        }
        foreach (DepthFX d in Object.FindObjectsByType<DepthFX>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { d.occluderShader = Shader.Find("Oceanus/DepthFX/Occluder"); d.layersShader = Shader.Find("Oceanus/DepthFX/SurfaceLayers"); EditorUtility.SetDirty(d); }
        // Depth FX / Water Surface / Water FX were saved switched off here: switch them on.
        foreach (DepthFX d in Object.FindObjectsByType<DepthFX>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.gameObject.SetActive(true);
        foreach (WaterSurface w in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.gameObject.SetActive(true);
        foreach (WaterFX w in Object.FindObjectsByType<WaterFX>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.gameObject.SetActive(true);
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);

        // 3. Shark chase: switch off the dark coral/seaweed silhouette layers (Depth FX gives the depth now).
        int off = 0;
        var chase = EditorSceneManager.OpenScene("Assets/Scenes/SharkChase.unity");
        foreach (ParallaxScatter ps in Object.FindObjectsByType<ParallaxScatter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (ps.gameObject.activeSelf) { ps.gameObject.SetActive(false); off++; }
        EditorSceneManager.MarkSceneDirty(chase);
        EditorSceneManager.SaveScene(chase);

        if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start);
        Dialog($"Canister menu look applied ({fishSprites.Length} fish, {trashSprites.Length} trash sprites, {made} new normal maps).\n" +
               $"Shark chase: {off} silhouette layer(s) switched off (re-enable 'Far Reef Silhouettes' / 'Near Silhouettes' to bring them back).\n\n" +
               "Open MainMenuCanister and press Play.");
    }

    static Sprite[] SpritesAt(params string[] paths)
    {
        var list = new List<Sprite>();
        foreach (string p in paths)
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(p))
                if (o is Sprite sp) { list.Add(sp); break; }
        return list.ToArray();
    }

    static void AddIfMissing(List<string> list, Sprite sp)
    {
        string p = AssetDatabase.GetAssetPath(sp.texture);
        if (!string.IsNullOrEmpty(p) && p.EndsWith(".png") && !File.Exists(Path.ChangeExtension(p, null) + "_n.png") && !list.Contains(p)) list.Add(p);
    }

    // ------------------------------------------------------------------ scene loop
    static void ForEachScene(string[] paths, System.Action<string> act, string label)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string start = EditorSceneManager.GetActiveScene().path;
        var done = new List<string>();
        foreach (string p in paths)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(p) == null) continue;
            var sc = EditorSceneManager.OpenScene(p);
            act(p);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            done.Add(Path.GetFileNameWithoutExtension(p));
        }
        if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start);
        Debug.Log("Oceanus: " + label + string.Join(", ", done));
    }

    // ------------------------------------------------------------------ Normal maps
    [MenuItem("Oceanus/Art Tools/Normal Maps/Generate For Selected Sprites", false, 450)]
    static void GenerateNormals()
    {
        int done = GenerateFor(SelectedTexturePaths(), 3);
        Dialog(done > 0
            ? $"Made {done} normal map(s). They light up under point/spot 2D lights with Normal Maps enabled (Depth FX's Diver Light does this)."
            : "Select one or more sprite textures in the Project window first.");
    }

    // Player fish: every sprite on it and in its animations (open scene).
    [MenuItem("Oceanus/Art Tools/Normal Maps/Generate For Player Fish (open scene)", false, 452)]
    static void GenerateForPlayer()
    {
        var paths = PlayerSpritePaths();
        if (paths == null) { Dialog("No player fish in the open scene."); return; }
        int done = GenerateFor(paths, 1);
        Dialog($"Made {done} normal map(s) for the player fish ({string.Join(", ", paths)}).\n\n" +
               "They show under Depth FX's fish light. Undo: select those PNGs and run Remove From Selected Sprites.");
    }

    static HashSet<string> PlayerSpritePaths()
    {
        Component pm = (Component)Object.FindAnyObjectByType<PlayerMovement>() ?? Object.FindAnyObjectByType<PlayerMovement_chase>();
        if (pm == null) return null;
        var paths = new HashSet<string>();
        void AddSprite(Sprite sp) { if (sp != null) { string p = AssetDatabase.GetAssetPath(sp.texture); if (p.EndsWith(".png")) paths.Add(p); } }
        foreach (SpriteRenderer sr in pm.GetComponentsInChildren<SpriteRenderer>(true)) AddSprite(sr.sprite);
        foreach (Animator an in pm.GetComponentsInChildren<Animator>(true))
            if (an.runtimeAnimatorController != null)
                foreach (AnimationClip clip in an.runtimeAnimatorController.animationClips)
                    foreach (EditorCurveBinding b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                        foreach (ObjectReferenceKeyframe k in AnimationUtility.GetObjectReferenceCurve(clip, b))
                            AddSprite(k.value as Sprite);
        // Any other sprites the movement script swaps in (e.g. dash frames) referenced from its fields.
        SerializedProperty it = new SerializedObject(pm).GetIterator();
        while (it.Next(true))
            if (it.propertyType == SerializedPropertyType.ObjectReference) AddSprite(it.objectReferenceValue as Sprite);
        return paths;
    }

    static int GenerateFor(IEnumerable<string> paths, int bevel)
    {
        int done = 0;
        foreach (string path in paths)
        {
            if (path.EndsWith("_n.png")) continue;
            Texture2D src = new Texture2D(2, 2);
            if (!src.LoadImage(File.ReadAllBytes(path))) continue;
            Texture2D nrm = MakeNormalMap(src, 2.5f, bevel);
            string outPath = Path.ChangeExtension(path, null) + "_n.png";
            File.WriteAllBytes(outPath, nrm.EncodeToPNG());
            AssetDatabase.ImportAsset(outPath);

            TextureImporter srcImp = (TextureImporter)AssetImporter.GetAtPath(path);
            TextureImporter nImp = (TextureImporter)AssetImporter.GetAtPath(outPath);
            nImp.textureType = TextureImporterType.NormalMap;
            nImp.filterMode = srcImp.filterMode;
            nImp.textureCompression = TextureImporterCompression.Uncompressed;
            nImp.mipmapEnabled = false;
            nImp.SaveAndReimport();

            Texture2D nTex = AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            var list = new List<SecondarySpriteTexture>(srcImp.secondarySpriteTextures ?? new SecondarySpriteTexture[0]);
            list.RemoveAll(s => s.name == "_NormalMap");
            list.Add(new SecondarySpriteTexture { name = "_NormalMap", texture = nTex });
            srcImp.secondarySpriteTextures = list.ToArray();
            srcImp.SaveAndReimport();
            done++;
        }
        return done;
    }

    [MenuItem("Oceanus/Art Tools/Normal Maps/Remove From Selected Sprites", false, 451)]
    static void RemoveNormals()
    {
        int done = 0;
        foreach (string path in SelectedTexturePaths())
        {
            if (path.EndsWith("_n.png")) continue;
            TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
            var list = new List<SecondarySpriteTexture>(imp.secondarySpriteTextures ?? new SecondarySpriteTexture[0]);
            if (list.RemoveAll(s => s.name == "_NormalMap") > 0) { imp.secondarySpriteTextures = list.ToArray(); imp.SaveAndReimport(); }
            string n = Path.ChangeExtension(path, null) + "_n.png";
            if (File.Exists(n)) { AssetDatabase.MoveAssetToTrash(n); done++; }
        }
        Dialog($"Removed {done} generated normal map(s) (moved to the Trash).");
    }

    static IEnumerable<string> SelectedTexturePaths()
    {
        var seen = new HashSet<string>();
        foreach (Object o in Selection.objects)
        {
            string p = AssetDatabase.GetAssetPath(o);
            if (!string.IsNullOrEmpty(p) && p.EndsWith(".png") && AssetImporter.GetAtPath(p) is TextureImporter && seen.Add(p)) yield return p;
        }
    }

    // Height = soft bevel from the alpha edge + a little luminance detail; normal from its slope.
    static Texture2D MakeNormalMap(Texture2D src, float strength, int bevel)
    {
        int w = src.width, h = src.height;
        Color32[] c = src.GetPixels32();
        float[] alpha = new float[w * h], lum = new float[w * h];
        for (int i = 0; i < c.Length; i++) { alpha[i] = c[i].a / 255f; lum[i] = (0.3f * c[i].r + 0.59f * c[i].g + 0.11f * c[i].b) / 255f; }
        // Rounded "pillow" body: height rises with distance from the sprite's edge (a dome, so the light
        // shades it like a 3D shape), plus a little detail from the pixel colours.
        float[] dist = EdgeDistance(alpha, w, h);
        float R = Mathf.Max(3f, bevel * 5f);
        float[] height = new float[w * h];
        for (int i = 0; i < height.Length; i++)
        {
            float d = Mathf.Clamp01(dist[i] / R);
            height[i] = (1f - (1f - d) * (1f - d)) * 0.8f + lum[i] * 0.2f * alpha[i];
        }
        height = Blur(height, w, h, 1);

        Texture2D o = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[w * h];
        float H(int x, int y) => height[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (H(x + 1, y - 1) + 2 * H(x + 1, y) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2 * H(x - 1, y) + H(x - 1, y + 1));
                float dy = (H(x - 1, y + 1) + 2 * H(x, y + 1) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2 * H(x, y - 1) + H(x + 1, y - 1));
                Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        o.SetPixels32(px); o.Apply();
        return o;
    }

    // Chamfer distance (in pixels) from each opaque pixel to the nearest transparent one.
    static float[] EdgeDistance(float[] alpha, int w, int h)
    {
        float[] d = new float[w * h];
        const float big = 1e6f, diag = 1.4142f;
        for (int i = 0; i < d.Length; i++) d[i] = alpha[i] > 0.1f ? big : 0f;
        float D(int x, int y) => (x < 0 || y < 0 || x >= w || y >= h) ? 0f : d[y * w + x];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int i = y * w + x; if (d[i] == 0f) continue;
            d[i] = Mathf.Min(d[i], Mathf.Min(D(x - 1, y) + 1, Mathf.Min(D(x, y - 1) + 1, Mathf.Min(D(x - 1, y - 1) + diag, D(x + 1, y - 1) + diag))));
        }
        for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--)
        {
            int i = y * w + x; if (d[i] == 0f) continue;
            d[i] = Mathf.Min(d[i], Mathf.Min(D(x + 1, y) + 1, Mathf.Min(D(x, y + 1) + 1, Mathf.Min(D(x + 1, y + 1) + diag, D(x - 1, y + 1) + diag))));
        }
        return d;
    }

    static float[] Blur(float[] a, int w, int h, int r)
    {
        float[] t = new float[a.Length], o = new float[a.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        { float s = 0; int n = 0; for (int k = -r; k <= r; k++) { int xx = x + k; if (xx < 0 || xx >= w) continue; s += a[y * w + xx]; n++; } t[y * w + x] = s / n; }
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        { float s = 0; int n = 0; for (int k = -r; k <= r; k++) { int yy = y + k; if (yy < 0 || yy >= h) continue; s += t[yy * w + x]; n++; } o[y * w + x] = s / n; }
        return o;
    }

    // ------------------------------------------------------------------ helpers
    static void Save(string message)
    {
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Oceanus: " + message);
    }

    static void Dialog(string message) => EditorUtility.DisplayDialog("Oceanus", message, "OK");
}
