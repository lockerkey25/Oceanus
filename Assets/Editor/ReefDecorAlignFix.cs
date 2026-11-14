using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Adds "Oceanus > Fix Reef Coral F Alignment".
//
// The reef's decor coral tiles must be imported with a BOTTOM-LEFT pivot and a FULL-RECT
// mesh, and placed at the origin listed in ReefMaze_Colliders.json. ReefMazeSetup builds
// them that way, but if the decor PNGs are re-imported with Unity's defaults they come
// back with a CENTRE pivot and a TIGHT mesh. That shifts the painted art by half a tile
// and shrinks its bounds, so the "F" bubbles and the glow (which ReefCoralGuide lines up
// to the tile) no longer sit on the coral.
//
// This one click:
//   1. Reimports each ReefMaze_Decor_*.png with bottom-left pivot + full-rect mesh @ 60 PPU.
//   2. Moves the decor tile objects in the Reef scene to their JSON origin.
// Safe to run again. Reversible (re-run Oceanus > Build Deep Reef Maze to rebuild tiles).
public static class ReefDecorAlignFix
{
    const string Folder = "Assets/ReefMaze";
    const string DataPath = Folder + "/ReefMaze_Colliders.json";

    [System.Serializable] class Tile { public string file; public float x, y; }
    [System.Serializable] class Data { public float ppu; public Tile[] decorTiles; }

    [MenuItem("Oceanus/Fix Reef Coral F Alignment")]
    public static void Fix()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Fix Coral Alignment", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(DataPath))
        {
            EditorUtility.DisplayDialog("Fix Coral Alignment", "Missing " + DataPath, "OK");
            return;
        }

        Data data = JsonUtility.FromJson<Data>(File.ReadAllText(DataPath));
        float ppu = data.ppu > 0f ? data.ppu : 60f;

        // 1. Reimport every decor tile with the settings ReefCoralGuide relies on.
        int reimported = 0;
        foreach (Tile t in data.decorTiles)
        {
            string path = Folder + "/" + t.file;
            if (!File.Exists(path)) continue;
            if (ReimportDecor(path, ppu)) reimported++;
        }

        // 2. Place the decor tiles in the Reef scene at their JSON origin (bottom-left pivot).
        int moved = 0;
        string sceneNote = "Reef scene not open; tile positions left as-is.";
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name == SceneFlow.Game)
        {
            foreach (Tile t in data.decorTiles)
            {
                string objName = Path.GetFileNameWithoutExtension(t.file);
                GameObject go = GameObject.Find(objName);
                if (go == null) continue;
                Vector3 target = new Vector3(t.x, t.y, go.transform.position.z);
                if ((go.transform.position - target).sqrMagnitude > 0.0001f)
                {
                    Undo.RecordObject(go.transform, "Align decor tile");
                    go.transform.position = target;
                    moved++;
                }
            }
            if (moved > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            sceneNote = $"{moved} decor tile(s) repositioned in the Reef scene.";
        }

        Debug.Log($"Coral F alignment fix: {reimported} decor tile(s) reimported (bottom-left pivot, " +
                  $"full-rect mesh @ {ppu} PPU). {sceneNote} " +
                  "Open the Reef scene and run this again if the tiles weren't moved.");
    }

    static bool ReimportDecor(string path, float ppu)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return false;

        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.filterMode = FilterMode.Point;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.maxTextureSize = 2048;

        TextureImporterSettings settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;   // ReefMazeSetup positions bottom-left
        settings.spriteMeshType = SpriteMeshType.FullRect;            // full-rect so bounds == whole tile
        imp.SetTextureSettings(settings);

        imp.SaveAndReimport();
        return true;
    }
}
