using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the menu item "Oceanus > Scene Setup (already done) > Set Up Food and Trash Spawners". One click:
//  1. Turns each different-looking Food and Trash object in the scene into a prefab
//     (saved in Assets/Prefabs/Spawnable), so the spawners have something to copy.
//  2. Creates a "Food Spawner" (grows food on the seafloor, only when fewer than 3)
//     and a "Trash Spawner" (adds trash in the water, up to 30).
//  3. Sizes both spawn areas to the seafloor, from just below the water surface down.
//  4. Saves the scene. Running it again replaces the old spawners.
public static class SpawnerSetup
{
    const string PrefabFolder = "Assets/Prefabs/Spawnable";
    const string TerrainTag = "terrain";

    const int FoodLimit = 3;       // spawn food only while fewer than this exist
    const float FoodInterval = 4f;
    const int TrashLimit = 30;     // keep adding trash until this many exist
    const float TrashInterval = 5f;
    const int MicroplasticLimit = 50;
    const float MicroplasticInterval = 0.5f;
    const string MicroplasticPrefabPath = "Assets/Prefabs/Spawnable/Trash_Placeholder1.prefab";

    [MenuItem("Oceanus/Scene Setup (already done)/Set Up Food and Trash Spawners", false, 605)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Spawners",
                "The game is running, and changes made now are lost when you press Stop.\n\n" +
                "Press Stop first, then run this again.", "OK");
            return;
        }

        List<GameObject> foodPrefabs = MakePrefabs("Food");

        // Trash: every trash image in the project, not only the kinds in the scene.
        // Falls back to the scene copies if there's no trash art to build from.
        List<GameObject> sceneTrash = MakePrefabs("Trash");
        List<GameObject> trashPrefabs = TrashTypesSetup.CompleteTrashList(sceneTrash);
        if (trashPrefabs.Count == 0) trashPrefabs = sceneTrash;
        if (foodPrefabs.Count == 0 || trashPrefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("Spawners",
                "Couldn't find objects to copy. The scene needs at least one object tagged " +
                "'Food' and one tagged 'Trash', each with a Sprite Renderer.", "OK");
            return;
        }

        // Spawn area: across the seafloor, from just below the water surface to under the floor.
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        float surface = player != null ? player.waterLevelY : 3f;
        Bounds floor = FloorBounds();
        float left = floor.min.x + 0.5f;
        float right = floor.max.x - 0.5f;
        float top = surface - 0.3f;
        float bottom = floor.min.y - 0.5f;

        GameObject boundsGO = GameObject.Find("CameraBounds");
        Collider2D camCol = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        if (camCol != null && camCol.bounds.size.x > 0f)
        {
            Bounds cb = camCol.bounds;
            left = Mathf.Max(left, cb.min.x + 0.5f);
            right = Mathf.Min(right, cb.max.x - 0.5f);
            top = Mathf.Min(top, cb.max.y - 0.5f);
            bottom = Mathf.Max(bottom, cb.min.y + 0.5f);
        }

        Vector2 center = new Vector2((left + right) * 0.5f, (top + bottom) * 0.5f);
        Vector2 size = new Vector2(right - left, top - bottom);

        Undo.SetCurrentGroupName("Set Up Spawners");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (ItemSpawner old in Object.FindObjectsByType<ItemSpawner>())
            Undo.DestroyObjectImmediate(old.gameObject);

        CreateSpawner("Food Spawner", "Food", foodPrefabs, ItemSpawner.Placement.OnSeafloor,
                      FoodLimit, FoodInterval, center, size);
        CreateSpawner("Trash Spawner", "Trash", trashPrefabs, ItemSpawner.Placement.InWater,
                      TrashLimit, TrashInterval, center, size);

        GameObject microPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MicroplasticPrefabPath);
        if (microPrefab != null)
        {
            CreateSpawner("Microplastic Spawner", "Trash", new List<GameObject> { microPrefab },
                          ItemSpawner.Placement.InWater, MicroplasticLimit, MicroplasticInterval, center, size);
        }

        Undo.CollapseUndoOperations(undoGroup);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        int foodNow = GameObject.FindGameObjectsWithTag("Food").Length;
        int trashNow = GameObject.FindGameObjectsWithTag("Trash").Length;
        Debug.Log($"Spawners ready. Food: {foodPrefabs.Count} type(s), {foodNow} in scene now, " +
                  $"spawns while fewer than {FoodLimit}. Trash: {trashPrefabs.Count} type(s), " +
                  $"{trashNow} in scene now, spawns until {TrashLimit}. " +
                  (saved ? "Scene saved." : "Saving failed, press Cmd+S."));
    }

    // One prefab per different sprite among the objects with this tag.
    static List<GameObject> MakePrefabs(string tag)
    {
        var result = new List<GameObject>();

        GameObject[] items;
        try { items = GameObject.FindGameObjectsWithTag(tag); }
        catch (UnityException) { return result; }

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "Spawnable");

        var seenSprites = new HashSet<Sprite>();
        int placeholders = 0;

        foreach (GameObject item in items.OrderBy(i => i.name))
        {
            SpriteRenderer sr = item.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null || !seenSprites.Add(sr.sprite)) continue;

            // Long auto-generated sprite names (like the black dot) get a readable name.
            string label = sr.sprite.name.Length > 24 ? "Placeholder" + (++placeholders) : sr.sprite.name;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(item, $"{PrefabFolder}/{tag}_{label}.prefab");
            if (prefab != null) result.Add(prefab);
        }
        return result;
    }

    // World bounds of the seafloor. Falls back to the spread of the food and trash.
    static Bounds FloorBounds()
    {
        bool found = false;
        Bounds bounds = default;

        GameObject[] terrain;
        try { terrain = GameObject.FindGameObjectsWithTag(TerrainTag); }
        catch (UnityException) { terrain = new GameObject[0]; }

        foreach (GameObject t in terrain)
        {
            Bounds b = default;
            Collider2D col = t.GetComponent<Collider2D>();
            Renderer rend = t.GetComponent<Renderer>();
            if (col != null && col.bounds.size.sqrMagnitude > 0f) b = col.bounds;
            else if (rend != null) b = rend.bounds;
            else continue;

            if (!found) { bounds = b; found = true; }
            else bounds.Encapsulate(b);
        }

        if (!found)
        {
            foreach (string tag in new[] { "Food", "Trash" })
                foreach (GameObject g in GameObject.FindGameObjectsWithTag(tag))
                {
                    if (!found) { bounds = new Bounds(g.transform.position, Vector3.one); found = true; }
                    else bounds.Encapsulate(g.transform.position);
                }
        }
        return bounds;
    }

    static void CreateSpawner(string name, string tag, List<GameObject> prefabs,
                              ItemSpawner.Placement placement, int limit, float interval,
                              Vector2 center, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(ItemSpawner));
        Undo.RegisterCreatedObjectUndo(go, "Set Up Spawners");

        ItemSpawner spawner = go.GetComponent<ItemSpawner>();
        spawner.prefabs = prefabs.ToArray();
        spawner.countTag = tag;
        spawner.placement = placement;
        spawner.spawnWhileFewerThan = limit;
        if (tag == "Food")
        {
            spawner.maxPerShelter = 1;
            spawner.shelterTag = "shelter";
            spawner.fillOnStart = true;
        }
        if (name == "Microplastic Spawner")
        {
            spawner.firstDelay = 0.5f;
            spawner.preferOffscreen = true;
        }
        spawner.interval = interval;
        spawner.areaCenter = center;
        spawner.areaSize = size;
        spawner.terrainTag = TerrainTag;
    }
}
