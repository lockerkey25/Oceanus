using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Reruns all sprite border rects and Collider2D shapes so they match the exact
// non-transparent pixels of every sprite asset in Assets/.
public static class SpriteBorderSync
{
    private const byte AlphaThreshold = 5;

    [MenuItem("Oceanus/Art Tools/Rerun All Sprite Borders & Colliders", false, 431)]
    public static void RerunAllSpriteBorders()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Sprite Border Sync", "Exit Play Mode before running.", "OK");
            return;
        }

        int updatedTextures = SyncAllTextureSpriteRects();
        int updatedPrefabs = SyncAllPrefabColliders();
        int updatedSceneObjects = SyncActiveSceneColliders();

        AssetDatabase.SaveAssets();
        if (updatedSceneObjects > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log($"[SpriteBorderSync] Done! Tightened {updatedTextures} sprite rect(s), " +
                  $"synced {updatedPrefabs} prefab collider(s) and {updatedSceneObjects} scene collider(s) to actual asset pixels.");
    }

    public static int SyncAllTextureSpriteRects()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
        int count = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                continue;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.textureType != TextureImporterType.Sprite)
                continue;

            if (!TryComputeTightPixelRect(path, out Rect tightRect))
                continue;

            var so = new SerializedObject(importer);
            var spritesProp = so.FindProperty("m_SpriteSheet.m_Sprites");
            bool changed = false;

            if (spritesProp != null && spritesProp.isArray && spritesProp.arraySize == 1)
            {
                var rectProp = spritesProp.GetArrayElementAtIndex(0).FindPropertyRelative("m_Rect");
                if (rectProp != null && rectProp.rectValue != tightRect)
                {
                    rectProp.rectValue = tightRect;
                    changed = true;
                }
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
                count++;
            }
        }

        return count;
    }

    private static bool TryComputeTightPixelRect(string assetPath, out Rect tightRect)
    {
        tightRect = default;
        string fullPath = Path.GetFullPath(assetPath);
        if (!File.Exists(fullPath)) return false;

        byte[] bytes = File.ReadAllBytes(fullPath);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(bytes))
        {
            Object.DestroyImmediate(tex);
            return false;
        }

        int w = tex.width;
        int h = tex.height;
        Color32[] pixels = tex.GetPixels32();
        Object.DestroyImmediate(tex);

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (pixels[row + x].a > AlphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY) return false;
        tightRect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        return true;
    }

    public static int SyncAllPrefabColliders()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" });
        int count = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;

            bool changed = SyncGameObjectHierarchyColliders(root);
            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                count++;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        return count;
    }

    public static int SyncActiveSceneColliders()
    {
        int count = 0;
        var shapePoints = new List<Vector2>();
        SpriteRenderer[] renderers = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr.sprite == null) continue;
            GameObject go = sr.gameObject;
            if (go.name == "Reef Maze" || go.name == "Seafloor" || go.CompareTag("terrain")) continue;

            if (SyncSingleSpriteObject(go, sr, shapePoints))
            {
                EditorUtility.SetDirty(go);
                count++;
            }
        }

        return count;
    }

    private static bool SyncGameObjectHierarchyColliders(GameObject root)
    {
        bool any = false;
        var shapePoints = new List<Vector2>();
        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null || sr.sprite == null) continue;
            GameObject go = sr.gameObject;
            if (go.name == "Reef Maze" || go.name == "Seafloor") continue;
            if (SyncSingleSpriteObject(go, sr, shapePoints))
                any = true;
        }
        return any;
    }

    private static bool SyncSingleSpriteObject(GameObject go, SpriteRenderer sr, List<Vector2> shapePoints)
    {
        bool changed = false;
        Sprite sprite = sr.sprite;
        Vector2 spriteSize = sprite.bounds.size;

        if (sr.drawMode == SpriteDrawMode.Simple && sr.size != spriteSize)
        {
            sr.size = spriteSize;
            changed = true;
        }

        PolygonCollider2D poly = go.GetComponent<PolygonCollider2D>();
        if (poly != null)
        {
            int shapeCount = sprite.GetPhysicsShapeCount();
            if (shapeCount > 0)
            {
                poly.pathCount = shapeCount;
                for (int i = 0; i < shapeCount; i++)
                {
                    shapePoints.Clear();
                    sprite.GetPhysicsShape(i, shapePoints);
                    poly.SetPath(i, shapePoints);
                }
                EditorUtility.SetDirty(poly);
                changed = true;
            }
        }

        CapsuleCollider2D capsule = go.GetComponent<CapsuleCollider2D>();
        if (capsule != null)
        {
            capsule.size = spriteSize;
            capsule.offset = sprite.bounds.center;
            EditorUtility.SetDirty(capsule);
            changed = true;
        }

        return changed;
    }
}
