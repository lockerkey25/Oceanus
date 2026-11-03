using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Adds "Oceanus > Build Deep Reef Maze". One click turns the Reef into a deep, maze-like
// level using the generated art in Assets/ReefMaze:
//   ReefMaze_Rock_*.png       rock walls (solid, tagged "terrain"), in 2048 px tiles
//   ReefMaze_Decor_*.png      corals and seaweed (no collision)
//   ReefMaze_Back_*.png       deep-water backdrop behind the reef
//   ReefMaze_Colliders.json   tile list, rock outlines traced from the art, invisible edge walls
// It also:
//   - switches off the old floor ("Seafloor"), the old cliff art (foreground.png) and any
//     other terrain edge colliders. They're switched off, not deleted, so it's reversible.
//   - extends CameraBounds right and down so the camera can follow the fish through the reef
//   - widens the water surface to the new right edge
//   - extends the underwater tint down to the bottom of the maze
//   - extends the food/trash spawn areas to cover the maze
//   - drops coral shelters and seaweed onto the new seabed, and lifts anything that ended
//     up inside the new rock (fish, trash) out into open water
// Running it again replaces its own "Reef Maze" object.
public static class ReefMazeSetup
{
    const string Folder = "Assets/ReefMaze";
    const string DataPath = Folder + "/ReefMaze_Colliders.json";
    const string OldCliffArt = "Assets/foreground.png";
    const string TerrainTag = "terrain";
    const string RootName = "Reef Maze";

    [System.Serializable] class Pt { public float x, y; }
    [System.Serializable] class Path { public Pt[] points; }
    [System.Serializable] class Box { public float x0, y0, x1, y1; }
    [System.Serializable] class Tile { public string file; public float x, y; }
    [System.Serializable] class Data
    {
        public float ppu, originX, originY, backTop, boundsRight, boundsBottom, tintBottom, waterRight;
        public Path[] paths;
        public Box[] barriers;
        public Tile[] rockTiles, decorTiles, backTiles;
    }

    [MenuItem("Oceanus/Build Deep Reef Maze")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Reef Maze", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(DataPath))
        {
            EditorUtility.DisplayDialog("Reef Maze", "Missing " + DataPath, "OK");
            return;
        }

        // Work in the Reef scene.
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneFlow.Game)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string reef = $"Assets/Scenes/{SceneFlow.Game}.unity";
            if (!File.Exists(reef)) { EditorUtility.DisplayDialog("Reef Maze", "Couldn't find " + reef, "OK"); return; }
            scene = EditorSceneManager.OpenScene(reef, OpenSceneMode.Single);
        }

        Data data = JsonUtility.FromJson<Data>(File.ReadAllText(DataPath));
        if (data.rockTiles == null || data.rockTiles.Length == 0)
        {
            EditorUtility.DisplayDialog("Reef Maze", "ReefMaze_Colliders.json has no tile list. Copy in the new reef files.", "OK");
            return;
        }
        foreach (Tile[] set in new[] { data.rockTiles, data.decorTiles, data.backTiles })
            foreach (Tile t in set)
                if (!File.Exists(Folder + "/" + t.file) || Import(Folder + "/" + t.file, data.ppu) == null)
                {
                    EditorUtility.DisplayDialog("Reef Maze", "Couldn't import " + t.file, "OK");
                    return;
                }

        // Use the same sprite material as the old cliff art (keeps 2D lighting working).
        Material material = null;
        string oldLayer = "terrain";
        int oldOrder = 0;

        // 1. Switch off the old floor and cliffs.
        int switchedOff = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (sr.sprite == null || sr.transform.root.name == RootName) continue;
            if (AssetDatabase.GetAssetPath(sr.sprite) != OldCliffArt) continue;
            material = sr.sharedMaterial;
            oldLayer = sr.sortingLayerName;
            oldOrder = sr.sortingOrder;
            sr.gameObject.SetActive(false);
            switchedOff++;
        }
        GameObject[] terrain;
        try { terrain = GameObject.FindGameObjectsWithTag(TerrainTag); }
        catch (UnityException) { terrain = new GameObject[0]; }
        foreach (GameObject t in terrain)
        {
            if (t.transform.root.name == RootName) continue;
            if (t.GetComponent<EdgeCollider2D>() == null && t.name != "Seafloor") continue;
            if (material == null)
            {
                SpriteRenderer sr = t.GetComponentInChildren<SpriteRenderer>();
                if (sr != null) material = sr.sharedMaterial;
            }
            t.SetActive(false);
            switchedOff++;
        }

        // 2. Build the maze.
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name != RootName) continue;
            // Rebuilding: the old cliffs are already off, so reuse the old maze's rock material and layer.
            Transform oldRock = r.transform.Find("Rock");
            SpriteRenderer prev = oldRock != null ? oldRock.GetComponentInChildren<SpriteRenderer>() : null;
            if (prev != null && switchedOff == 0)
            {
                if (material == null) material = prev.sharedMaterial;
                oldLayer = prev.sortingLayerName;
                oldOrder = prev.sortingOrder;
            }
            Object.DestroyImmediate(r);
        }

        GameObject root = new GameObject(RootName);
        Vector3 origin = new Vector3(data.originX, data.originY, 0f);

        Tiles(root, "Deep Water", data.backTiles, material, "bg", -41);
        Tiles(root, "Rock", data.rockTiles, material, oldLayer, oldOrder);
        Tiles(root, "Corals", data.decorTiles, material, oldLayer, oldOrder + 3);

        // One collider for the whole reef, on its own object at the art's origin.
        GameObject rockCol = new GameObject("Rock Collider");
        rockCol.transform.SetParent(root.transform, false);
        rockCol.transform.position = origin;
        rockCol.tag = TerrainTag;
        PolygonCollider2D col = rockCol.AddComponent<PolygonCollider2D>();
        col.pathCount = data.paths.Length;
        for (int i = 0; i < data.paths.Length; i++)
        {
            var pts = new Vector2[data.paths[i].points.Length];
            for (int k = 0; k < pts.Length; k++)
                pts[k] = new Vector2(data.paths[i].points[k].x - origin.x, data.paths[i].points[k].y - origin.y);
            col.SetPath(i, pts);
        }

        // Invisible walls where the art is open but the level ends (the entrance on the left).
        if (data.barriers != null)
        {
            for (int i = 0; i < data.barriers.Length; i++)
            {
                Box b = data.barriers[i];
                GameObject wall = new GameObject("Edge Barrier " + (i + 1));
                wall.transform.SetParent(root.transform, false);
                wall.transform.position = new Vector3((b.x0 + b.x1) * 0.5f, (b.y0 + b.y1) * 0.5f, 0f);
                wall.tag = TerrainTag;
                BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
                box.size = new Vector2(Mathf.Abs(b.x1 - b.x0), Mathf.Abs(b.y1 - b.y0));
            }
        }

        // 2b. Settle the existing objects onto the new reef.
        Physics2D.SyncTransforms();
        int settled = SettleObjects(scene);

        // 3. Camera bounds: same left and top, new right edge and bottom.
        string boundsNote = "CameraBounds not found";
        GameObject bounds = GameObject.Find("CameraBounds");
        PolygonCollider2D bp = bounds != null ? bounds.GetComponent<PolygonCollider2D>() : null;
        if (bp != null && bp.pathCount > 0)
        {
            Rect r = WorldRect(bp);
            float right = data.boundsRight > 0f ? data.boundsRight : r.xMax;
            Vector2[] rect =
            {
                new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, data.boundsBottom),
                new Vector2(right, data.boundsBottom), new Vector2(right, r.yMax),
            };
            for (int i = 0; i < rect.Length; i++)
                rect[i] = (Vector2)bp.transform.InverseTransformPoint(rect[i]) - bp.offset;
            bp.pathCount = 1;
            bp.SetPath(0, rect);
            InvalidateConfiners();
            boundsNote = $"camera bounds now reach x {right} and y {data.boundsBottom}";
        }

        // 4. Underwater tint all the way down.
        WaterSurface water = Object.FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include);
        if (water != null)
        {
            Undo.RecordObject(water, "Reef Maze water");
            water.tintBottomY = data.tintBottom;
            if (data.waterRight > water.right) water.right = data.waterRight;
            EditorUtility.SetDirty(water);
            if (water.enabled) { water.enabled = false; water.enabled = true; }  // rebuild its meshes
        }

        // 5. Spawn areas cover the whole reef (left and top kept).
        int spawners = 0;
        foreach (ItemSpawner s in Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include))
        {
            float top = s.areaCenter.y + s.areaSize.y * 0.5f;
            float left = s.areaCenter.x - s.areaSize.x * 0.5f;
            float bottom = data.boundsBottom + 1f;
            float rightEdge = Mathf.Max(s.areaCenter.x + s.areaSize.x * 0.5f, data.boundsRight - 1f);
            s.areaCenter = new Vector2((left + rightEdge) * 0.5f, (top + bottom) * 0.5f);
            s.areaSize = new Vector2(rightEdge - left, top - bottom);
            EditorUtility.SetDirty(s);
            spawners++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = root;
        Debug.Log($"Reef maze built: {data.paths.Length} rock outlines, {switchedOff} old floor/cliff objects switched off, " +
                  $"{boundsNote}, {spawners} spawner areas extended, {settled} objects moved onto or out of the new reef. " +
                  (saved ? "Scene saved." : "Saving failed, press Cmd+S."));
    }

    // Shelters and seaweed sat on the old flat floor: drop them onto whatever is below them now.
    // Anything else (fish, trash) that ends up inside rock is lifted until it's in open water.
    static int SettleObjects(Scene scene)
    {
        const float surface = 3.15f;
        int moved = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == RootName || root.name == "CameraBounds" || root.GetComponent<Camera>() != null) continue;
            SpriteRenderer sr = root.GetComponentInChildren<SpriteRenderer>();
            if (sr == null || root.CompareTag(TerrainTag)) continue;

            Vector3 p = root.transform.position;
            bool restsOnFloor = root.CompareTag("shelter") || root.name.ToLowerInvariant().StartsWith("seaweed");

            if (restsOnFloor)
            {
                float pivotToBottom = p.y - sr.bounds.min.y;
                float from = surface - 0.2f;
                foreach (RaycastHit2D hit in Physics2D.RaycastAll(new Vector2(p.x, from), Vector2.down, 40f))
                {
                    if (!hit.collider.CompareTag(TerrainTag) || hit.collider.transform.root.name != RootName) continue;
                    float y = hit.point.y + pivotToBottom - 0.05f;
                    if (Mathf.Abs(y - p.y) > 0.01f)
                    {
                        Undo.RecordObject(root.transform, "Settle on reef");
                        root.transform.position = new Vector3(p.x, y, p.z);
                        moved++;
                    }
                    break;
                }
                continue;
            }

            if (!InsideRock(p)) continue;
            for (int i = 1; i <= 80; i++)  // lift in small steps until clear of the rock
            {
                Vector2 q = new Vector2(p.x, p.y + i * 0.2f);
                if (q.y > surface - 0.3f) break;
                if (InsideRock(q)) continue;
                Undo.RecordObject(root.transform, "Lift out of reef");
                root.transform.position = new Vector3(q.x, q.y + 0.3f, p.z);
                moved++;
                break;
            }
        }
        return moved;
    }

    static bool InsideRock(Vector2 point)
    {
        foreach (Collider2D c in Physics2D.OverlapPointAll(point))
            if (c.CompareTag(TerrainTag) && c.transform.root.name == RootName) return true;
        return false;
    }

    static void Tiles(GameObject root, string name, Tile[] tiles, Material mat, string layer, int order)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(root.transform, false);
        foreach (Tile t in tiles)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "/" + t.file);
            Layer(group, System.IO.Path.GetFileNameWithoutExtension(t.file), s, new Vector3(t.x, t.y, 0f), mat, layer, order);
        }
    }

    static SpriteRenderer Layer(GameObject root, string name, Sprite sprite, Vector3 pos, Material mat, string layer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;  // sprites are pivoted bottom-left
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    static Sprite Import(string path, float ppu)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter imp)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Point;  // crisp pixels
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;  // tiles are at most 2048 px
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Rect WorldRect(PolygonCollider2D poly)
    {
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
        foreach (Vector2 p in poly.GetPath(0))
        {
            Vector2 w = poly.transform.TransformPoint(p + poly.offset);
            min = Vector2.Min(min, w);
            max = Vector2.Max(max, w);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    // Cinemachine caches the confiner shape; tell any confiner to rebuild it.
    static void InvalidateConfiners()
    {
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null || !mb.GetType().Name.Contains("Confiner")) continue;
            foreach (string m in new[] { "InvalidateBoundingShapeCache", "InvalidateCache", "InvalidateLensCache" })
            {
                MethodInfo mi = mb.GetType().GetMethod(m, BindingFlags.Public | BindingFlags.Instance, null, System.Type.EmptyTypes, null);
                if (mi != null) mi.Invoke(mb, null);
            }
            EditorUtility.SetDirty(mb);
        }
    }
}
