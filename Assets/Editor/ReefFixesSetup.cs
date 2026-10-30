using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Adds the menu item "Oceanus > Apply Playtest Fixes (Reef)". One click, then it saves:
//  1. Seafloor: replaces the Reef's old placeholder floor with the chase's ground art,
//     tiled across the whole level (every other tile mirrored, so it's seamless), with a
//     matching floor collider and walls at the level's left and right ends. The old floor
//     object is only switched off, not deleted.
//  2. Microplastics: the old black dots become see-through white circles (new art in the
//     same file), with colliders resized to match. Done in the Reef, the main menu
//     aquarium and the spawnable prefab.
//  3. Intro cards: adds ReefTutorial, which introduces predators and microplastics.
// Running it again is safe: it replaces its own seafloor and tutorial objects.
public static class ReefFixesSetup
{
    const string ScenesFolder = "Assets/Scenes";
    static string ReefPath => $"{ScenesFolder}/{SceneFlow.Game}.unity";
    static string MenuPath => $"{ScenesFolder}/{SceneFlow.MainMenu}.unity";

    const string GroundPath = "Assets/Chase/ground_strip.png";
    const string MicroplasticPath = "Assets/1c69c72b-dfc9-4501-ab6f-d5261cf7c519.png";
    const string MicroplasticPrefab = "Assets/Prefabs/Spawnable/Trash_Placeholder1.prefab";
    const string TitleFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";
    const string TerrainTag = "terrain";
    const string SeafloorName = "Seafloor";

    const float GroundPixelsPerUnit = 160f;  // same size as in the chase
    const float GroundBottomY = -1.9f;       // just below the lowest the Reef camera shows
    const float WallTop = 8f;                // walls reach well above the water
    static readonly Color MicroplasticColor = new Color(1f, 1f, 1f, 0.14f);

    [MenuItem("Oceanus/Apply Playtest Fixes (Reef)")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Playtest Fixes", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(ReefPath) || !File.Exists(GroundPath))
        {
            EditorUtility.DisplayDialog("Playtest Fixes", $"Couldn't find {ReefPath} or {GroundPath}.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Sprite ground = ChaseSetup.ImportSprite(GroundPath, GroundPixelsPerUnit, FilterMode.Point, SpriteAlignment.BottomCenter);
        float[] profile = ChaseSetup.MeasureTopEdge(GroundPath, 64);
        AssetDatabase.ImportAsset(MicroplasticPath, ImportAssetOptions.ForceUpdate);
        Sprite microplastic = AssetDatabase.LoadAllAssetsAtPath(MicroplasticPath).OfType<Sprite>().FirstOrDefault();
        if (ground == null || profile == null)
        {
            EditorUtility.DisplayDialog("Playtest Fixes", "Couldn't load the ground art.", "OK");
            return;
        }

        int prefabFixed = FixMicroplasticPrefab(microplastic);

        // Reef: floor, microplastics, tutorial.
        Scene reef = EditorSceneManager.OpenScene(ReefPath, OpenSceneMode.Single);
        string floorInfo = ReplaceFloor(ground, profile, out System.Func<float, float> floorAt);
        int grounded = SnapToFloor(floorAt);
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
        Debug.Log($"Playtest fixes applied. {floorInfo} Microplastics restyled: {reefDots} in Reef, {menuDots} in MainMenu, " +
                  $"{prefabFixed} prefab. Set {grounded} coral/food onto the floor. Predators enlarged: {biggerPreds}. Added ReefTutorial (predator + microplastic cards) and Predator Warning (range circles + vignette). " +
                  (savedReef ? "Scenes saved." : "Saving the Reef failed, press Cmd+S."));
    }

    // ------------------------------------------------------------------ floor

    static string ReplaceFloor(Sprite ground, float[] profile, out System.Func<float, float> floorAt)
    {
        // Old floor: terrain-tagged objects with an edge collider. Switched off, not deleted.
        GameObject[] terrain;
        try { terrain = GameObject.FindGameObjectsWithTag(TerrainTag); }
        catch (UnityException) { terrain = new GameObject[0]; }

        Material material = null;
        string layer = "terrain";
        int order = 0;
        int disabled = 0;
        foreach (GameObject t in terrain)
        {
            if (t.name == SeafloorName) continue;
            if (t.GetComponent<EdgeCollider2D>() == null) continue;
            SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                material = sr.sharedMaterial;
                layer = sr.sortingLayerName;
                order = sr.sortingOrder;
            }
            t.SetActive(false);
            disabled++;
        }

        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == SeafloorName) Object.DestroyImmediate(root);

        // Span: the camera bounds, which is what the player can see.
        float xMin = -23f, xMax = 12f;
        GameObject bounds = GameObject.Find("CameraBounds");
        Collider2D boundsCol = bounds != null ? bounds.GetComponent<Collider2D>() : null;
        if (boundsCol is PolygonCollider2D poly && poly.pathCount > 0)
        {
            Vector2[] pts = poly.GetPath(0).Select(p => (Vector2)poly.transform.TransformPoint(p + poly.offset)).ToArray();
            xMin = pts.Min(p => p.x);
            xMax = pts.Max(p => p.x);
        }
        else if (boundsCol != null)
        {
            xMin = boundsCol.bounds.min.x;
            xMax = boundsCol.bounds.max.x;
        }

        GameObject floor = new GameObject(SeafloorName);
        floor.tag = TerrainTag;

        float tileW = ground.bounds.size.x;
        float tileH = ground.bounds.size.y;
        int first = Mathf.FloorToInt((xMin - 1f - xMin) / tileW);
        int last = Mathf.FloorToInt((xMax + 1f - xMin) / tileW);
        for (int k = first; k <= last; k++)
        {
            bool mirrored = (k & 1) == 1;
            GameObject tile = new GameObject("Ground Tile");
            tile.transform.SetParent(floor.transform, false);
            tile.transform.position = new Vector3(xMin + (k + 0.5f) * tileW, GroundBottomY, 0f);
            tile.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
            sr.sprite = ground;  // pivot at the bottom center
            if (material != null) sr.sharedMaterial = material;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
        }

        // Collider following the ground's top edge, with walls at both ends.
        float FloorY(float x)
        {
            float f = (x - xMin) / tileW;
            int k = Mathf.FloorToInt(f);
            float u = f - k;
            if ((k & 1) == 1) u = 1f - u;
            float p = u * (profile.Length - 1);
            int i = Mathf.Clamp((int)p, 0, profile.Length - 2);
            return GroundBottomY + Mathf.Lerp(profile[i], profile[i + 1], p - i) * tileH;
        }

        var points = new List<Vector2> { new Vector2(xMin, WallTop) };
        const float step = 0.1f;
        for (float x = xMin; x < xMax; x += step) points.Add(new Vector2(x, FloorY(x)));
        points.Add(new Vector2(xMax, FloorY(xMax)));
        points.Add(new Vector2(xMax, WallTop));

        EdgeCollider2D edge = floor.AddComponent<EdgeCollider2D>();
        edge.SetPoints(points);
        floorAt = FloorY;

        return $"Seafloor replaced (x {xMin:0.#} to {xMax:0.#}, {last - first + 1} tiles, old floor switched off: {disabled}).";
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
            EditorUtility.SetDirty(p);
            n++;
        }
        return n;
    }

    // Coral and seaweed were placed on the old floor. Sit each one on the new floor,
    // roots slightly sunk in, using the floor height under its middle.
    static int SnapToFloor(System.Func<float, float> floorAt)
    {
        int moved = 0;
        foreach (string tag in new[] { "shelter", "Food" })
        {
            GameObject[] objects;
            try { objects = GameObject.FindGameObjectsWithTag(tag); }
            catch (UnityException) { continue; }

            foreach (GameObject go in objects)
            {
                if (go.transform.parent != null) continue;
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;

                Bounds b = sr.bounds;
                float sink = Mathf.Min(0.12f, b.size.y * 0.08f);
                float floor = Mathf.Min(floorAt(b.min.x + b.size.x * 0.25f), floorAt(b.center.x), floorAt(b.max.x - b.size.x * 0.25f));
                float dy = floor - sink - b.min.y;
                if (Mathf.Abs(dy) < 0.005f) continue;
                go.transform.position += new Vector3(0f, dy, 0f);
                EditorUtility.SetDirty(go.transform);
                moved++;
            }
        }
        return moved;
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
    }
}
