using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Set Up Catalog + Endless Mode". One click, then it saves:
//  1. Creates Assets/Resources/CatalogDatabase.asset: the five Catalog pages (seaweed, trash,
//     microplastics, predators, coral) with their pictures. Open it in the Inspector to edit
//     text or icons. Running this again keeps your edits and only fills in what's missing.
//  2. Rebuilds the main menu buttons as START GAME, ENDLESS, CATALOG, OPTIONS. The ENDLESS
//     map and the CATALOG list build their own screens when the game runs.
// The Catalog toast, the F key page and the discovery checks need no setup.
public static class CatalogEndlessSetup
{
    const string DbPath = "Assets/Resources/CatalogDatabase.asset";
    static string MenuPath => $"Assets/Scenes/{SceneFlow.MainMenu}.unity";
    static string ReefPath => $"Assets/Scenes/{SceneFlow.Game}.unity";
    const string UiFontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";

    static readonly string[] ButtonNames = { "START GAME", "ENDLESS", "CATALOG", "OPTIONS" };
    static readonly Color SelectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);
    static readonly Vector2 ButtonSize = new Vector2(440f, 84f);
    const float BorderWidth = 6f;
    const int FontSize = 32;
    const float FirstY = -40f;
    const float Spacing = 100f;

    [MenuItem("Oceanus/Scene Setup (already done)/Set Up Catalog + Endless Mode", false, 607)]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Catalog + Endless", "Press Stop first, then run this again.", "OK");
            return;
        }
        if (!File.Exists(MenuPath))
        {
            EditorUtility.DisplayDialog("Catalog + Endless", $"Couldn't find {MenuPath}.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Sprite predator = FindPredatorSprite();
        string dbInfo = CreateOrUpdateDatabase(predator);
        string menuInfo = RebuildMenuButtons();

        Debug.Log($"Catalog + Endless set up. {dbInfo} {menuInfo} " +
                  "Unlock Endless by finishing the shark chase (or Oceanus > Test Shortcuts > Unlock Everything (stages + catalog)).");
    }

    // ------------------------------------------------------------------ catalog asset

    static string CreateOrUpdateDatabase(Sprite predator)
    {
        var icons = new Dictionary<string, Sprite>
        {
            { "seaweed", FirstSprite("Assets/seaweed.png") },
            { "trash", FirstSprite("Assets/trash1.png") },
            { "microplastics", FirstSprite("Assets/1c69c72b-dfc9-4501-ab6f-d5261cf7c519.png") },
            { "predator", predator },
            { "coral", FirstSprite("Assets/shelter.png") },
        };

        CatalogDatabase db = AssetDatabase.LoadAssetAtPath<CatalogDatabase>(DbPath);
        bool created = db == null;
        if (created)
        {
            db = ScriptableObject.CreateInstance<CatalogDatabase>();
            db.entries = CatalogDatabase.Defaults();
            AssetDatabase.CreateAsset(db, DbPath);
        }

        int added = 0, iconsSet = 0;
        foreach (CatalogEntry d in CatalogDatabase.Defaults())
            if (!db.entries.Any(e => e.id == d.id)) { db.entries.Add(d); added++; }
        foreach (CatalogEntry e in db.entries)
            if (e.icon == null && icons.TryGetValue(e.id, out Sprite s) && s != null) { e.icon = s; iconsSet++; }

        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
        return (created ? "Created the Catalog asset" : "Catalog asset kept") +
               $" ({db.entries.Count} pages, {iconsSet} pictures set, {added} pages added).";
    }

    static Sprite FirstSprite(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
    }

    // The Reef's predator sprite, read from the scene.
    static Sprite FindPredatorSprite()
    {
        if (!File.Exists(ReefPath)) return null;
        EditorSceneManager.OpenScene(ReefPath, OpenSceneMode.Single);
        Pred pred = Object.FindAnyObjectByType<Pred>(FindObjectsInactive.Include);
        SpriteRenderer sr = pred != null ? pred.GetComponent<SpriteRenderer>() : null;
        return sr != null ? sr.sprite : null;
    }

    // ------------------------------------------------------------------ main menu buttons

    static string RebuildMenuButtons()
    {
        Scene scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
        MenuSelector selector = Object.FindAnyObjectByType<MenuSelector>();
        MainMenu menu = Object.FindAnyObjectByType<MainMenu>();
        if (selector == null || menu == null || selector.options == null || selector.options.Length == 0)
            return "The main menu has no buttons to update. Run Oceanus > Scene Setup (already done) > Create Main Menu + Intro first.";

        RectTransform parent = selector.options[0].parent as RectTransform;
        int baseIndex = selector.options.Where(o => o != null).Min(o => o.GetSiblingIndex());
        Font font = LoadFont(UiFontPath);

        foreach (RectTransform old in selector.options)
            if (old != null) Object.DestroyImmediate(old.gameObject);

        int n = ButtonNames.Length;
        var rows = new RectTransform[n];
        var labels = new Text[n];
        var fills = new Image[n];
        var arrows = new Graphic[n];
        for (int i = 0; i < n; i++)
        {
            BuildButton(parent, ButtonNames[i], font, new Vector2(0f, FirstY - Spacing * i), i == 0,
                        out rows[i], out labels[i], out fills[i], out arrows[i]);
            rows[i].SetSiblingIndex(baseIndex + i);  // behind the fish cursor and the fade layer
        }

        selector.options = rows;
        selector.labels = labels;
        selector.fills = fills;
        selector.arrows = arrows;
        if (selector.cursor != null)
            selector.cursor.anchoredPosition = new Vector2(-ButtonSize.x * 0.5f - 60f, FirstY);

        // The message line moves down so the fourth button doesn't cover it.
        if (menu.toast != null) menu.toast.rectTransform.anchoredPosition = new Vector2(0f, -440f);

        EditorUtility.SetDirty(selector);
        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        return $"Main menu now has {n} buttons: {string.Join(", ", ButtonNames)}. " + (saved ? "Scene saved." : "Saving failed, press Cmd+S.");
    }

    static void BuildButton(Transform parent, string text, Font font, Vector2 position, bool selected,
                            out RectTransform row, out Text label, out Image fill, out Graphic arrow)
    {
        Image border = NewImage("Button - " + text, parent, Color.black);
        row = border.rectTransform;
        Center(row, ButtonSize, position);

        fill = NewImage("Fill", row, selected ? SelectedFill : Color.white);
        Stretch(fill.rectTransform, BorderWidth);

        Text arrowText = NewText("Arrow", row, ">", font, FontSize, TextAnchor.MiddleLeft);
        Stretch(arrowText.rectTransform);
        arrowText.rectTransform.offsetMin = new Vector2(30f, 0f);
        arrowText.enabled = selected;
        arrow = arrowText;

        label = NewText("Label", row, text, font, FontSize, TextAnchor.MiddleCenter);
        Stretch(label.rectTransform);
    }

    static Font LoadFont(string path)
    {
        if (AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer &&
            importer.fontRenderingMode != FontRenderingMode.HintedRaster)
        {
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;  // crisp pixels
            importer.SaveAndReimport();
        }
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Text NewText(string name, Transform parent, string content, Font font, int size, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = Color.black;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static void Center(RectTransform rt, Vector2 size, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }
}
