using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the menu item "Oceanus > Fix Sky Layering + Dash". One click, then it saves:
//  1. Moves every sky sprite onto the "bg" sorting layer, behind the fish. The sky
//     was on the same layer and order as the fish, so Unity picked which one draws
//     on top by position, and one of the fish's two animation frames lost. That's
//     what made the fish flicker above the water.
//  2. Sets the player's Dash Speed to 8 (was 10), so each dash goes about 20% less far.
// Cmd/Ctrl+Z undoes it in one step.
public static class OceanusFixes
{
    const string SkyTexturePath = "Assets/Free-Sky-with-Clouds-Background-Pixel-Art6-1536x1024.png";
    const string BackgroundLayer = "bg";
    const int SkyOrder = -50;       // above the ocean background (-100), below everything else
    const float NewDashSpeed = 8f;

    [MenuItem("Oceanus/Fix Sky Layering + Dash")]
    public static void ApplyFixes()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Oceanus Fixes",
                "The game is running, and changes made now are lost when you press Stop.\n\n" +
                "Press Stop first, then run this again.", "OK");
            return;
        }

        if (!SortingLayer.IsValid(SortingLayer.NameToID(BackgroundLayer)))
        {
            EditorUtility.DisplayDialog("Oceanus Fixes",
                $"Couldn't find a sorting layer named '{BackgroundLayer}'.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Oceanus Fixes");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Sky sorting
        int skyCount = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>())
        {
            if (sr.sprite == null) continue;
            if (AssetDatabase.GetAssetPath(sr.sprite) != SkyTexturePath) continue;

            Undo.RecordObject(sr, "Oceanus Fixes");
            sr.sortingLayerName = BackgroundLayer;
            sr.sortingOrder = SkyOrder;
            skyCount++;
        }

        // 2. Dash distance
        int fishCount = 0;
        foreach (PlayerMovement player in Object.FindObjectsByType<PlayerMovement>())
        {
            Undo.RecordObject(player, "Oceanus Fixes");
            player.dashSpeed = NewDashSpeed;
            fishCount++;
        }

        Undo.CollapseUndoOperations(undoGroup);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log($"Oceanus fixes: moved {skyCount} sky sprite(s) behind the fish, " +
                  $"set Dash Speed to {NewDashSpeed} on {fishCount} player fish. " +
                  (saved ? "Scene saved." : "Saving failed, press Cmd+S."));
    }
}
