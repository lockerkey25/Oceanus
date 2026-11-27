using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the menu item "Oceanus > Art Tools > Use All Trash Types (after adding trash art)".
// Makes the Trash Spawner pick from every trash image in the project (Assets/trash*.png),
// not just the kinds that happened to be placed in the scene:
//  - Any trash image without a prefab gets one, copied from an existing trash prefab
//    (same drifting, tag and size) with its own sprite and a collider shaped to fit.
//  - The old black-dot placeholder is taken out of the spawner. Dots already placed
//    in the scene stay where they are.
// Adding a new trash5.png later? Slice it as a sprite and run this again.
public static class TrashTypesSetup
{
    const string PrefabFolder = "Assets/Prefabs/Spawnable";
    const string TrashArtPrefix = "Assets/trash";

    [MenuItem("Oceanus/Art Tools/Use All Trash Types (after adding trash art)", false, 432)]
    public static void Apply()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Trash Types", "Press Stop first, then run this again.", "OK");
            return;
        }

        ItemSpawner spawner = Object.FindObjectsByType<ItemSpawner>()
            .FirstOrDefault(s => s.countTag == "Trash" && s.gameObject.name != "Microplastic Spawner");
        if (spawner == null)
        {
            EditorUtility.DisplayDialog("Trash Types",
                "No Trash Spawner in the scene. Run Oceanus > Scene Setup (already done) > Set Up Food and Trash Spawners first.", "OK");
            return;
        }

        List<GameObject> prefabs = CompleteTrashList(spawner.prefabs);
        if (prefabs.Count == 0)
        {
            EditorUtility.DisplayDialog("Trash Types",
                "Couldn't find any trash art. Expected sliced sprites in Assets/trash*.png.", "OK");
            return;
        }

        Undo.RecordObject(spawner, "Use All Trash Types");
        spawner.prefabs = prefabs.ToArray();

        var scene = spawner.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"Trash Spawner now spawns {prefabs.Count} types: " +
                  string.Join(", ", prefabs.Select(p => p.name)) +
                  (saved ? ". Scene saved." : ". Saving failed, press Cmd+S."));
    }

    // Returns one prefab per trash image, reusing existing prefabs where possible.
    // Prefabs whose art isn't a trash image (the black-dot placeholder) are dropped.
    public static List<GameObject> CompleteTrashList(IEnumerable<GameObject> current)
    {
        List<GameObject> existing = (current ?? Enumerable.Empty<GameObject>()).Where(p => p != null).ToList();

        // Template for new types: a real trash prefab, preferably one that drifts.
        GameObject template =
            existing.FirstOrDefault(p => IsTrashArt(SpriteOf(p)) && p.GetComponent<Trashdrift>() != null) ??
            existing.FirstOrDefault(p => IsTrashArt(SpriteOf(p)));

        var result = new List<GameObject>();
        foreach (Sprite sprite in TrashSprites())
        {
            GameObject prefab = existing.FirstOrDefault(p => SpriteOf(p) == sprite);
            if (prefab == null && template != null) prefab = CreateFromTemplate(template, sprite);
            if (prefab != null && !result.Contains(prefab)) result.Add(prefab);
        }
        return result;
    }

    static IEnumerable<Sprite> TrashSprites()
    {
        return AssetDatabase.FindAssets("t:Sprite", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.StartsWith(TrashArtPrefix) && path.EndsWith(".png"))
            .Distinct()
            .OrderBy(path => path)
            .SelectMany(path => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name));
    }

    static bool IsTrashArt(Sprite sprite)
    {
        if (sprite == null) return false;
        string path = AssetDatabase.GetAssetPath(sprite);
        return path.StartsWith(TrashArtPrefix) && path.EndsWith(".png");
    }

    static Sprite SpriteOf(GameObject prefab)
    {
        SpriteRenderer sr = prefab.GetComponent<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }

    static GameObject CreateFromTemplate(GameObject template, Sprite sprite)
    {
        GameObject temp = Object.Instantiate(template);
        try
        {
            temp.name = "Trash_" + sprite.name;
            temp.GetComponent<SpriteRenderer>().sprite = sprite;

            // Swap the old collider for one traced around the new sprite.
            bool isTrigger = false;
            foreach (Collider2D old in temp.GetComponents<Collider2D>())
            {
                isTrigger |= old.isTrigger;
                Object.DestroyImmediate(old);
            }
            PolygonCollider2D col = temp.AddComponent<PolygonCollider2D>();
            col.isTrigger = isTrigger;

            int shapes = sprite.GetPhysicsShapeCount();
            if (shapes > 0)
            {
                col.pathCount = shapes;
                var points = new List<Vector2>();
                for (int i = 0; i < shapes; i++)
                {
                    points.Clear();
                    sprite.GetPhysicsShape(i, points);
                    col.SetPath(i, points);
                }
            }

            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Spawnable");

            return PrefabUtility.SaveAsPrefabAsset(temp, $"{PrefabFolder}/Trash_{sprite.name}.prefab");
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }
}
