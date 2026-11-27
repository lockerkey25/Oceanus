using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Create HP Bar". One click builds a working HP bar:
// a screen-space UI Canvas, an HP Bar image in the top-left corner, the 6 sliced
// hp sprites assigned in order, and the fish with FishHealth linked up.
// Everything it does can be undone with Ctrl/Cmd+Z.
public static class HPBarSetup
{
    const string SpritePath = "Assets/hp.png";
    const string CanvasName = "HUD Canvas";
    const float BarScale = 2f;  // bar size on a 1920x1080 screen = sprite pixels x this

    [MenuItem("Oceanus/Scene Setup (already done)/Create HP Bar", false, 604)]
    public static void CreateHPBar()
    {
        // Anything created during Play mode is thrown away when you press Stop,
        // so only allow this in Edit mode.
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Create HP Bar",
                "The game is running. Anything added now disappears when you press Stop.\n\n" +
                "Press Stop first, then run Oceanus > Scene Setup (already done) > Create HP Bar again.", "OK");
            return;
        }

        // 1. Make the pixel art crisp (Point filtering instead of blurry Bilinear).
        if (AssetImporter.GetAtPath(SpritePath) is TextureImporter importer &&
            importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }

        // 2. Load the sliced sprites hp_0 (full) ... hp_5 (empty), in name order.
        Sprite[] states = AssetDatabase.LoadAllAssetsAtPath(SpritePath)
            .OfType<Sprite>()
            .OrderBy(s => s.name, StringComparer.Ordinal)
            .ToArray();

        if (states.Length < 2)
        {
            EditorUtility.DisplayDialog("Create HP Bar",
                $"Couldn't find the sliced HP sprites in {SpritePath}.\n\n" +
                "Select hp.png, set Sprite Mode to Multiple, and slice it into 6 in the Sprite Editor.", "OK");
            return;
        }

        // 3. Find the fish that has FishHealth.
        FishHealth fish = UnityEngine.Object.FindAnyObjectByType<FishHealth>();
        if (fish == null)
        {
            EditorUtility.DisplayDialog("Create HP Bar",
                "No object in the scene has a Fish Health component.\n\n" +
                "Add Fish Health to your player fish, then run this again.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Create HP Bar");
        int undoGroup = Undo.GetCurrentGroup();

        // 4. Remove any old HP bars so there's only one (this includes a bar that was
        //    set up by hand and isn't working).
        foreach (HPBar old in UnityEngine.Object.FindObjectsByType<HPBar>())
            Undo.DestroyObjectImmediate(old.gameObject);

        // 5. Reuse or create a screen-space Canvas, so the bar sticks to the screen
        //    corner instead of floating in the world.
        Canvas canvas = UnityEngine.Object.FindObjectsByType<Canvas>()
            .FirstOrDefault(c => c.name == CanvasName);
        if (canvas == null)
        {
            GameObject canvasGO = new GameObject(CanvasName, typeof(Canvas), typeof(CanvasScaler));
            Undo.RegisterCreatedObjectUndo(canvasGO, "Create HP Bar");

            canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;  // draw above the game

            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        // 6. Create the bar in the top-left corner.
        GameObject barGO = new GameObject("HP Bar", typeof(RectTransform), typeof(Image), typeof(HPBar));
        Undo.RegisterCreatedObjectUndo(barGO, "Create HP Bar");
        barGO.transform.SetParent(canvas.transform, false);

        RectTransform rt = barGO.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -40f);
        rt.sizeDelta = new Vector2(states[0].rect.width, states[0].rect.height) * BarScale;

        Image image = barGO.GetComponent<Image>();
        image.sprite = states[0];      // shows a full bar in the editor
        image.raycastTarget = false;   // the bar doesn't need clicks

        HPBar bar = barGO.GetComponent<HPBar>();
        bar.health = fish;
        bar.states = states;

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(barGO.scene);
        Selection.activeGameObject = barGO;

        // Save right away so the bar is kept permanently.
        bool saved = EditorSceneManager.SaveScene(barGO.scene);
        Debug.Log(saved
            ? $"HP Bar created, linked to '{fish.name}', and the scene was saved."
            : $"HP Bar created and linked to '{fish.name}', but saving failed. Press Cmd+S to save.");
    }
}
