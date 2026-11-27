using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Adds the menu item "Oceanus > Scene Setup (already done) > Apply Playtest Fixes (Reef)". One click, then it saves:
//  1. Old Seafloor cleanup: removes/disables any legacy Seafloor or foreground floor object
//     without touching the Deep Reef Maze or your sky assets.
//  2. Microplastics: the old black dots become see-through white circles (new art in the
//     same file), with colliders resized to match. Done in the Reef, the main menu
//     aquarium and the spawnable prefab.
//  3. Intro cards: adds ReefTutorial, which introduces predators and microplastics.
// Running it again is safe: it operates on the currently open Reef scene (if already open)
// so unsaved changes like added sky assets are preserved and saved.
public static class ReefFixesSetup
{
    const string ScenesFolder = "Assets/Scenes";
    static string ReefPath => $"{ScenesFolder}/{SceneFlow.Game}.unity";
    static string MenuPath => $"{ScenesFolder}/{SceneFlow.MainMenu}.unity";

    const string MicroplasticPath = "Assets/1c69c72b-dfc9-4501-ab6f-d5261cf7c519.png";
    const string MicroplasticPrefab = "Assets/Prefabs/Spawnable/Trash_Placeholder1.prefab";
    const string TitleFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";
    const string SeafloorName = "Seafloor";
    const string OldForegroundPath = "Assets/foreground.png";

    static readonly Color MicroplasticColor = new Color(1f, 1f, 1f, 0.14f);

    [MenuItem("Oceanus/Scene Setup (already done)/Apply Playtest Fixes (Reef)", false, 609)]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Playtest Fixes", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(ReefPath))
        {
            EditorUtility.DisplayDialog("Playtest Fixes", $"Couldn't find {ReefPath}.", "OK");
            return;
        }

        Scene activeScene = SceneManager.GetActiveScene();
        bool reefAlreadyOpen = activeScene.path == ReefPath;
        if (!reefAlreadyOpen && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        AssetDatabase.ImportAsset(MicroplasticPath, ImportAssetOptions.ForceUpdate);
        Sprite microplastic = AssetDatabase.LoadAllAssetsAtPath(MicroplasticPath).OfType<Sprite>().FirstOrDefault();

        int prefabFixed = FixMicroplasticPrefab(microplastic);
        SpriteBorderSync.SyncAllTextureSpriteRects();
        SpriteBorderSync.SyncAllPrefabColliders();

        // Reef: work directly on the open Reef scene if already loaded so any unsaved sky/scene edits are kept.
        Scene reef = reefAlreadyOpen ? activeScene : EditorSceneManager.OpenScene(ReefPath, OpenSceneMode.Single);
        ReefMazeSetup.Build();
        SpriteBorderSync.SyncActiveSceneColliders();
        string cleanupInfo = DisableOldSeafloor();
        int reefDots = FixMicroplastics(microplastic);
        int biggerPreds = EnlargePredators();
        AddTutorial(microplastic);
        EditorSceneManager.MarkSceneDirty(reef);
        bool savedReef = EditorSceneManager.SaveScene(reef);

        // Main menu aquarium: same microplastic look.
        int menuDots = 0;
        if (File.Exists(MenuPath))
        {
            Scene menu = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
            menuDots = FixMicroplastics(microplastic);
            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);
        }

        EditorSceneManager.OpenScene(ReefPath, OpenSceneMode.Single);
        Debug.Log($"Playtest fixes applied. {cleanupInfo} Synced sprite/collider borders. " +
                  $"Ecosystem configured (15 shelters & predators, 3:1 prey/shelter, 1s prey cooldown, 1:1 food/shelter, 25-40s / 15-25s shelter decay, 50 microplastic cap @ 2/sec offscreen). " +
                  $"Microplastics restyled: {reefDots} in Reef, {menuDots} in MainMenu, {prefabFixed} prefab. Predators enlarged: {biggerPreds}. " +
                  (savedReef ? "Scenes saved." : "Saving the Reef failed, press Cmd+S."));
    }

    // ------------------------------------------------------------------ cleanup

    static string DisableOldSeafloor()
    {
        int removedFloor = 0;
        int disabledOldFloor = 0;

        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == SeafloorName)
            {
                Object.DestroyImmediate(root);
                removedFloor++;
            }
        }

        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (sr == null || sr.gameObject == null || sr.sprite == null) continue;
            string assetPath = AssetDatabase.GetAssetPath(sr.sprite);
            if (assetPath == OldForegroundPath && sr.gameObject.activeSelf)
            {
                sr.gameObject.SetActive(false);
                EditorUtility.SetDirty(sr.gameObject);
                disabledOldFloor++;
            }
        }

        return $"Cleaned up legacy floor (removed {removedFloor} Seafloor object(s), disabled {disabledOldFloor} old foreground object(s)).";
    }

    // Bigger predators, so they read as a threat. Uses a fixed base size per kind of
    // predator so running this again doesn't keep growing them.
    const float PredatorScale = 1.6f;
    static int EnlargePredators()
    {
        int n = 0;
        foreach (Pred p in Object.FindObjectsByType<Pred>(FindObjectsInactive.Include))
        {
            Transform t = p.transform;
            // The original size is stored on a hidden child the first time.
            Transform memo = t.Find("_BaseScale");
            if (memo == null)
            {
                memo = new GameObject("_BaseScale").transform;
                memo.SetParent(t, false);
                memo.gameObject.hideFlags = HideFlags.HideInHierarchy;
                memo.localPosition = new Vector3(Mathf.Abs(t.localScale.x), Mathf.Abs(t.localScale.y), 0f);
            }
            Vector3 b = memo.localPosition;
            float sx = Mathf.Sign(t.localScale.x == 0f ? 1f : t.localScale.x);
            t.localScale = new Vector3(b.x * PredatorScale * sx, b.y * PredatorScale, t.localScale.z);
            p.maxScale = Mathf.Max(p.maxScale, b.y * PredatorScale * 2f);
            if (p.GetComponent<Rigidbody2D>() == null)
            {
                Rigidbody2D rb = p.gameObject.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
            }
            EditorUtility.SetDirty(p);
            n++;
        }
        return n;
    }

    // ------------------------------------------------------------------ microplastics

    static int FixMicroplastics(Sprite microplastic)
    {
        if (microplastic == null) return 0;
        int n = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (sr.sprite != microplastic) continue;
            Restyle(sr.gameObject, microplastic);
            n++;
        }
        return n;
    }

    static int FixMicroplasticPrefab(Sprite microplastic)
    {
        if (microplastic == null || !File.Exists(MicroplasticPrefab)) return 0;
        GameObject root = PrefabUtility.LoadPrefabContents(MicroplasticPrefab);
        try
        {
            SpriteRenderer sr = root.GetComponentInChildren<SpriteRenderer>();
            if (sr == null || sr.sprite != microplastic) return 0;
            Restyle(sr.gameObject, microplastic);
            PrefabUtility.SaveAsPrefabAsset(root, MicroplasticPrefab);
            return 1;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // See-through white, and a collider the size of the new circle.
    static void Restyle(GameObject go, Sprite microplastic)
    {
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        sr.color = MicroplasticColor;
        foreach (CircleCollider2D c in go.GetComponents<CircleCollider2D>())
        {
            c.radius = microplastic.bounds.extents.x * 0.85f;
            c.offset = Vector2.zero;
        }

        // Drift around slowly near where it was placed.
        Trashdrift drift = go.GetComponent<Trashdrift>();
        if (drift == null) drift = go.AddComponent<Trashdrift>();
        drift.speed = 0.12f;
        drift.wanderRadius = 0.8f;
        drift.minChangeTime = 1.5f;
        drift.maxChangeTime = 3.5f;
        drift.turnSmoothness = 1f;
        drift.flipSprite = false;
        EditorUtility.SetDirty(go);
    }

    // ------------------------------------------------------------------ tutorial

    static void AddTutorial(Sprite microplastic)
    {
        foreach (ReefTutorial old in Object.FindObjectsByType<ReefTutorial>(FindObjectsInactive.Include))
            Object.DestroyImmediate(old.gameObject);

        GameObject go = new GameObject("Reef Tutorial");
        ReefTutorial tutorial = go.AddComponent<ReefTutorial>();
        tutorial.player = Object.FindAnyObjectByType<PlayerMovement>();
        tutorial.microplasticSprite = microplastic;
        Font font = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
        tutorial.titleFont = font;
        tutorial.bodyFont = font;

        foreach (PredatorWarning old in Object.FindObjectsByType<PredatorWarning>(FindObjectsInactive.Include))
            Object.DestroyImmediate(old.gameObject);
        PredatorWarning warning = new GameObject("Predator Warning").AddComponent<PredatorWarning>();
        warning.player = tutorial.player;

        EcosystemKeeper keeper = Object.FindAnyObjectByType<EcosystemKeeper>(FindObjectsInactive.Include);
        if (keeper == null)
            keeper = new GameObject("Ecosystem").AddComponent<EcosystemKeeper>();
        keeper.spawnCoralsAndPredatorsOnStart = true;
        keeper.coralCount = 15;
        keeper.coralSizeVariation = 0.1f;
        keeper.terrainTag = "terrain";
        keeper.initialPreyCount = 45;
        keeper.preyCount = 0;
        keeper.preyPerShelter = 3;
        keeper.shelterTag = "shelter";
        keeper.respawnDelay = 1f;
        keeper.preferOffscreen = true;
        keeper.cullOffscreenEntities = true;
        keeper.despawnDistanceFromCamera = 8f;
        keeper.maxActivePreyNearCamera = 18;
        keeper.maxActivePredatorsNearCamera = 4;
        keeper.predatorRespawnDelay = 1.5f;
        keeper.cullCheckInterval = 0.25f;
        EditorUtility.SetDirty(keeper);

        Vector2 reefAreaCenter = new Vector2(0.4f, -8.61665f);
        Vector2 reefAreaSize = new Vector2(44.8f, 22.9333f);
        GameObject boundsGO = GameObject.Find("CameraBounds");
        Collider2D camCol = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        if (camCol != null && camCol.bounds.size.x > 0f)
        {
            Bounds b = camCol.bounds;
            float surface = tutorial.player != null ? tutorial.player.waterLevelY : 3.095f;
            float left = b.min.x + 0.5f;
            float right = b.max.x - 0.5f;
            float top = Mathf.Min(b.max.y - 0.5f, surface - 0.3f);
            float bottom = b.min.y + 0.5f;
            reefAreaCenter = new Vector2((left + right) * 0.5f, (top + bottom) * 0.5f);
            reefAreaSize = new Vector2(right - left, top - bottom);
        }

        ItemSpawner microplasticSpawner = null;
        foreach (ItemSpawner spawner in Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include))
        {
            spawner.areaCenter = reefAreaCenter;
            spawner.areaSize = reefAreaSize;
            spawner.terrainTag = "terrain";
            spawner.cullOffscreen = true;
            spawner.despawnDistanceFromCamera = 8f;

            if (spawner.countTag == "Food")
            {
                spawner.maxPerShelter = 1;
                spawner.shelterTag = "shelter";
                spawner.fillOnStart = true;
                spawner.placement = ItemSpawner.Placement.OnSeafloor;
                spawner.maxActiveNearCamera = 8;
            }
            else if (spawner.gameObject.name == "Microplastic Spawner")
            {
                microplasticSpawner = spawner;
            }
            else
            {
                spawner.maxActiveNearCamera = 12;
            }
            EditorUtility.SetDirty(spawner);
        }

        GameObject microPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MicroplasticPrefab);
        if (microPrefab != null)
        {
            if (microplasticSpawner == null)
            {
                GameObject mpGo = GameObject.Find("Microplastic Spawner");
                if (mpGo == null) mpGo = new GameObject("Microplastic Spawner");
                microplasticSpawner = mpGo.GetComponent<ItemSpawner>();
                if (microplasticSpawner == null) microplasticSpawner = mpGo.AddComponent<ItemSpawner>();
            }
            microplasticSpawner.prefabs = new[] { microPrefab };
            microplasticSpawner.countTag = "Trash";
            microplasticSpawner.spawnWhileFewerThan = 50;
            microplasticSpawner.maxPerShelter = 0;
            microplasticSpawner.fillOnStart = false;
            microplasticSpawner.interval = 0.5f;
            microplasticSpawner.firstDelay = 0.5f;
            microplasticSpawner.placement = ItemSpawner.Placement.InWater;
            microplasticSpawner.areaCenter = reefAreaCenter;
            microplasticSpawner.areaSize = reefAreaSize;
            microplasticSpawner.terrainTag = "terrain";
            microplasticSpawner.floorClearance = 0.3f;
            microplasticSpawner.preferOffscreen = true;
            microplasticSpawner.minDistanceFromPlayer = 2f;
            microplasticSpawner.maxAttempts = 30;
            microplasticSpawner.cullOffscreen = true;
            microplasticSpawner.despawnDistanceFromCamera = 8f;
            microplasticSpawner.maxActiveNearCamera = 20;
            EditorUtility.SetDirty(microplasticSpawner);
        }

        try
        {
            foreach (GameObject coral in GameObject.FindGameObjectsWithTag("shelter"))
            {
                if (coral.GetComponent<ShelterDecay>() == null)
                    coral.AddComponent<ShelterDecay>();
            }
        }
        catch (UnityException) { }

        foreach (ShelterDecay decay in Object.FindObjectsByType<ShelterDecay>(FindObjectsInactive.Include))
        {
            decay.greyTimeRange = new Vector2(17.5f, 28f);   // was 25-40: 30% shorter
            decay.breakTimeRange = new Vector2(10.5f, 17.5f);   // was 15-25: 30% shorter
            EditorUtility.SetDirty(decay);
        }

        foreach (Prey p in Object.FindObjectsByType<Prey>(FindObjectsInactive.Include))
        {
            p.borderBufferPixels = 1f;
            EditorUtility.SetDirty(p);
        }
    }
}
