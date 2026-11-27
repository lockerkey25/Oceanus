using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the menu item "Oceanus > Scene Setup (already done) > Set Up Water Surface". One click:
//  1. Creates "Water Surface", which draws the ocean art with a moving wave top,
//     the blue underwater tint clipped to the same wave, and a white surface line.
//     It copies the tile size, scroll speed and look from your ScrollingBackground,
//     and the tint color and depth from the "Square" overlay.
//  2. Turns off the old ScrollingBackground tiles and the Square (the water replaces
//     both). They're only deactivated, not deleted.
//  3. Moves the sky down a little if needed, so there's sky behind the lowest wave dips.
//  4. Saves the scene. Running it again rebuilds the water from the same sources.
// Cmd/Ctrl+Z undoes the scene changes in one step.
public static class WaterSetup
{
    const string ShaderPath = "Assets/Shaders/OceanusWater.shader";
    const string SkyTexturePath = "Assets/Free-Sky-with-Clouds-Background-Pixel-Art6-1536x1024.png";
    const string TintObjectName = "Square";
    const string CameraBoundsName = "CameraBounds";
    const string TerrainTag = "terrain";

    [MenuItem("Oceanus/Scene Setup (already done)/Set Up Water Surface", false, 606)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Water Surface",
                "The game is running, and changes made now are lost when you press Stop.\n\n" +
                "Press Stop first, then run this again.", "OK");
            return;
        }

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Water Surface", $"Couldn't find the water shader at {ShaderPath}.", "OK");
            return;
        }

        // The old scrolling tiles are the source for the art, tile size and scroll.
        ScrollingBackground scroller = Object.FindObjectsByType<ScrollingBackground>(FindObjectsInactive.Include).FirstOrDefault();
        SpriteRenderer[] tiles = scroller != null
            ? scroller.GetComponentsInChildren<SpriteRenderer>(true).Where(t => t.sprite != null).ToArray()
            : new SpriteRenderer[0];
        if (tiles.Length == 0)
        {
            EditorUtility.DisplayDialog("Water Surface",
                "Couldn't find the ScrollingBackground with its ocean tiles, which the water copies its art from.", "OK");
            return;
        }

        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        float restY = player != null ? player.waterLevelY : 3.15f;

        // ScrollingBackground lines tiles up from the left-most one when the game starts.
        SpriteRenderer first = tiles.OrderBy(t => t.transform.position.x).First();
        Rect firstBounds = WorldRect(first);
        Vector2 tileSize = firstBounds.size;

        Undo.SetCurrentGroupName("Set Up Water Surface");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (WaterSurface old in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include))
            Undo.DestroyObjectImmediate(old.gameObject);

        // Create inactive, fill in, then switch on, so it builds once with the right values.
        GameObject go = new GameObject("Water Surface");
        go.SetActive(false);
        WaterSurface water = go.AddComponent<WaterSurface>();

        water.shader = shader;
        water.restY = restY;
        water.waterSprite = first.sprite;
        water.tileSize = tileSize;
        water.tilePhase = firstBounds.xMin;
        water.scrollSpeed = scroller.speed * (scroller.moveLeftInstead ? -1f : 1f);
        water.trimTop = Mathf.Clamp(firstBounds.yMax - restY, 0f, tileSize.y * 0.5f);

        // Horizontal reach: everything the camera can show, plus margin.
        Rect reach = LevelRect(tiles);
        Camera cam = Camera.main;
        float halfView = cam != null && cam.orthographic ? cam.orthographicSize * 2.4f : 8f;  // covers up to ~21:9
        water.left = reach.xMin - halfView - 1f;
        water.right = reach.xMax + halfView + 1f;

        // Underwater tint: copy the Square overlay, then turn it off.
        SpriteRenderer square = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include)
            .FirstOrDefault(s => s.name == TintObjectName);
        if (square != null)
        {
            water.showTint = true;
            water.tintColor = square.color;
            water.tintBottomY = WorldRect(square).yMin;
            water.tintSortingLayer = square.sortingLayerName;
            water.tintSortingOrder = square.sortingOrder;
            water.lineSortingLayer = square.sortingLayerName;
            water.lineSortingOrder = square.sortingOrder + 1;
            SetActive(square.gameObject, false);
        }
        else
        {
            water.showTint = false;
            Debug.LogWarning($"Water Surface: no '{TintObjectName}' overlay found, so there's no underwater tint.");
        }

        // Sky: draw the water just in front of it, and make sure it reaches below the deepest dip.
        SpriteRenderer[] skies = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include)
            .Where(s => s.sprite != null && AssetDatabase.GetAssetPath(s.sprite) == SkyTexturePath).ToArray();
        float lowestSurface = restY - (water.maxDisplacement + Mathf.Abs(water.idleAmplitude1) +
                                       Mathf.Abs(water.idleAmplitude2) + 0.05f);
        float skyMoved = 0f;
        foreach (SpriteRenderer sky in skies)
        {
            float overhang = WorldRect(sky).yMin - lowestSurface;
            if (overhang > 0f)
            {
                Undo.RecordObject(sky.transform, "Set Up Water Surface");
                sky.transform.position -= new Vector3(0f, overhang, 0f);
                skyMoved = Mathf.Max(skyMoved, overhang);
            }
        }
        if (skies.Length > 0)
        {
            water.bodySortingLayer = skies[0].sortingLayerName;
            water.bodySortingOrder = skies.Max(s => s.sortingOrder) + 10;
        }
        else
        {
            water.bodySortingLayer = first.sortingLayerName;
            water.bodySortingOrder = -40;
            Debug.LogWarning("Water Surface: couldn't find the sky sprites. Check that there's sky behind the water's wave dips.");
        }

        // The water replaces the old tiles.
        SetActive(scroller.gameObject, false);

        go.SetActive(true);
        Undo.RegisterCreatedObjectUndo(go, "Set Up Water Surface");
        Undo.CollapseUndoOperations(undoGroup);

        var scene = go.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = go;

        Debug.Log($"Water Surface ready: surface at y={restY:0.###}, x {water.left:0.#} to {water.right:0.#}, " +
                  $"tile {tileSize.x:0.##}x{tileSize.y:0.##}, scroll {water.scrollSpeed:0.##}/s. " +
                  "Turned off ScrollingBackground" + (square != null ? " and the Square tint" : "") +
                  (skyMoved > 0f ? $", moved the sky down {skyMoved:0.##}" : "") +
                  (saved ? ". Scene saved." : ". Saving failed, press Cmd+S."));
    }

    // World rectangle of a sprite, computed from the transform so it also works on
    // inactive objects (whose renderer bounds are empty). Assumes no rotation.
    static Rect WorldRect(SpriteRenderer sr)
    {
        Bounds b = sr.sprite.bounds;
        Vector3 s = sr.transform.lossyScale;
        Vector3 p = sr.transform.position;
        float x0 = p.x + b.min.x * s.x, x1 = p.x + b.max.x * s.x;
        float y0 = p.y + b.min.y * s.y, y1 = p.y + b.max.y * s.y;
        return Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1));
    }

    // Area the level covers: the seafloor, the camera limits and the old tiles.
    static Rect LevelRect(SpriteRenderer[] tiles)
    {
        float xMin = float.MaxValue, xMax = float.MinValue;
        void Include(float a, float b) { xMin = Mathf.Min(xMin, a); xMax = Mathf.Max(xMax, b); }

        foreach (SpriteRenderer t in tiles)
        {
            Rect r = WorldRect(t);
            Include(r.xMin, r.xMax);
        }

        GameObject[] terrain;
        try { terrain = GameObject.FindGameObjectsWithTag(TerrainTag); }
        catch (UnityException) { terrain = new GameObject[0]; }
        foreach (GameObject t in terrain)
        {
            Collider2D col = t.GetComponent<Collider2D>();
            if (col != null && col.bounds.size.x > 0f) Include(col.bounds.min.x, col.bounds.max.x);
        }

        GameObject bounds = GameObject.Find(CameraBoundsName);
        Collider2D boundsCol = bounds != null ? bounds.GetComponent<Collider2D>() : null;
        if (boundsCol != null && boundsCol.bounds.size.x > 0f) Include(boundsCol.bounds.min.x, boundsCol.bounds.max.x);

        return Rect.MinMaxRect(xMin, 0f, xMax, 1f);
    }

    static void SetActive(GameObject go, bool active)
    {
        if (go.activeSelf == active) return;
        Undo.RecordObject(go, "Set Up Water Surface");
        go.SetActive(active);
    }
}
