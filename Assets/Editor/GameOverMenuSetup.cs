using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Adds the menu item "Oceanus > Scene Setup (already done) > Create Game Over Menu". One click builds the game
// over screen (hidden until the fish dies), links it to the fish, and saves the scene.
// Layout, on a 1920x1080 reference screen:
//   dark blue dim over the whole game
//   GAME OVER title (Assets/UI/GameOver.png)
//   two pixel-style buttons: thick black border, white inside, blue when selected,
//   black pixel-font text, a ">" on the selected one, and the fish swimming beside it
// Everything is regular UI in the Hierarchy under "Game Over Canvas", so colors and
// positions can be tweaked there afterwards. Running this again replaces it.
public static class GameOverMenuSetup
{
    const string TitlePath = "Assets/UI/GameOver.png";
    const string FontPath = "Assets/UI/Fonts/PressStart2P-Regular.ttf";
    static readonly string[] FishFramePaths = { "Assets/fish1.png", "Assets/fish2.png" };
    static readonly string[] OptionNames = { "TRY AGAIN", "RETURN" };

    // Blue theme. Black text sits on white or light blue, so it stays readable.
    static readonly Color DimColor = new Color(0.01f, 0.05f, 0.14f, 0.72f);
    static readonly Color BorderColor = Color.black;
    static readonly Color UnselectedFill = Color.white;
    static readonly Color SelectedFill = new Color(0.2f, 0.5f, 0.82f, 1f);  // darker blue; black text still ~5:1 contrast

    const float TitleLetterWidth = 600f;      // width of the GAME OVER letters on screen
    const float TitleContentFraction = 0.81f; // the letters fill ~81% of the image width; the rest is transparent
    const float TitleY = 150f;

    static readonly Vector2 ButtonSize = new Vector2(440f, 84f);
    const float BorderWidth = 6f;
    const float FirstButtonY = -130f;
    const float ButtonSpacing = 108f;
    const int FontSize = 32;                  // Press Start 2P is drawn on an 8px grid; multiples of 8 stay crisp
    const float ArrowInset = 30f;             // ">" distance from the button's left edge
    static readonly Vector2 CursorSize = new Vector2(72f, 72f);

    [MenuItem("Oceanus/Scene Setup (already done)/Create Game Over Menu", false, 603)]
    public static void Create()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Game Over Menu",
                "The game is running, and changes made now are lost when you press Stop.\n\n" +
                "Press Stop first, then run this again.", "OK");
            return;
        }

        FishHealth fish = Object.FindAnyObjectByType<FishHealth>();
        if (fish == null)
        {
            EditorUtility.DisplayDialog("Game Over Menu",
                "No object in the scene has a Fish Health component. Add it to your fish first.", "OK");
            return;
        }

        Sprite title = LoadTitleSprite();
        Font font = LoadPixelFont();
        Sprite[] fishFrames = FishFramePaths.Select(AssetDatabase.LoadAssetAtPath<Sprite>)
                                            .Where(s => s != null).ToArray();

        Undo.SetCurrentGroupName("Create Game Over Menu");
        int undoGroup = Undo.GetCurrentGroup();

        foreach (GameOverMenu old in Object.FindObjectsByType<GameOverMenu>())
            Undo.DestroyObjectImmediate(old.gameObject);

        // Canvas, drawn above the HUD.
        GameObject canvasGO = new GameObject("Game Over Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GameOverMenu));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        canvas.pixelPerfect = true;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Root that gets shown on death.
        RectTransform root = NewRect("Menu", canvasGO.transform);
        Stretch(root);
        CanvasGroup fade = root.gameObject.AddComponent<CanvasGroup>();

        Image dim = NewImage("Dim", root, DimColor);
        Stretch(dim.rectTransform);

        // Title
        if (title != null)
        {
            Image titleImage = NewImage("Title", root, Color.white);
            titleImage.sprite = title;
            titleImage.preserveAspect = true;

            float width = TitleLetterWidth / TitleContentFraction;
            float height = width * title.rect.height / title.rect.width;
            Center(titleImage.rectTransform, new Vector2(width, height), new Vector2(0f, TitleY));
        }
        else
        {
            // No title art: white letters with a thick black outline, like the image.
            Text titleText = NewText("Title", root, "GAME OVER", font, 96, Color.white, TextAnchor.MiddleCenter);
            Center(titleText.rectTransform, new Vector2(1000f, 300f), new Vector2(0f, TitleY));
            Outline outline = titleText.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(8f, -8f);
        }

        // Buttons: black border > fill > "> " marker + label
        var rows = new RectTransform[OptionNames.Length];
        var labels = new Text[OptionNames.Length];
        var fills = new Image[OptionNames.Length];
        var arrows = new Graphic[OptionNames.Length];
        for (int i = 0; i < OptionNames.Length; i++)
        {
            bool selected = i == 0;

            Image border = NewImage("Button - " + OptionNames[i], root, BorderColor);
            RectTransform row = border.rectTransform;
            Center(row, ButtonSize, new Vector2(0f, FirstButtonY - ButtonSpacing * i));

            Image fill = NewImage("Fill", row, selected ? SelectedFill : UnselectedFill);
            Stretch(fill.rectTransform, BorderWidth);

            Text arrow = NewText("Arrow", row, ">", font, FontSize, Color.black, TextAnchor.MiddleLeft);
            Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(ArrowInset, 0f);
            arrow.enabled = selected;

            Text label = NewText("Label", row, OptionNames[i], font, FontSize, Color.black, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);

            rows[i] = row;
            labels[i] = label;
            fills[i] = fill;
            arrows[i] = arrow;
        }

        // Fish cursor, swimming just outside the selected button.
        Image cursor = NewImage("Fish Cursor", root, Color.white);
        cursor.preserveAspect = true;
        if (fishFrames.Length > 0) cursor.sprite = fishFrames[0];
        Center(cursor.rectTransform, CursorSize,
               new Vector2(-ButtonSize.x * 0.5f - 24f - CursorSize.x * 0.5f, FirstButtonY));

        // Link everything to the script.
        GameOverMenu menu = canvasGO.GetComponent<GameOverMenu>();
        menu.health = fish;
        menu.menuRoot = root.gameObject;
        menu.fade = fade;
        menu.options = rows;
        menu.labels = labels;
        menu.fills = fills;
        menu.arrows = arrows;
        menu.selectedFill = SelectedFill;
        menu.unselectedFill = UnselectedFill;
        menu.cursor = cursor.rectTransform;
        menu.cursorImage = cursor;
        menu.cursorFrames = fishFrames;
        menu.cursorGap = 24f;
        menu.cursorBob = 6f;

        // Hidden until the fish dies.
        root.gameObject.SetActive(false);

        Undo.RegisterCreatedObjectUndo(canvasGO, "Create Game Over Menu");
        Undo.CollapseUndoOperations(undoGroup);

        var scene = canvasGO.scene;
        EnsureInBuildSettings(scene.path);  // "try again" reloads the scene, which needs this
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        Debug.Log("Game Over menu created and linked to '" + fish.name + "'" +
                  (title == null ? " (no " + TitlePath + " found, so the title is text)" : "") +
                  (font.name == "LegacyRuntime" ? " (no pixel font at " + FontPath + ", using Unity's default)" : "") +
                  (saved ? ". Scene saved." : ". Saving failed, press Cmd+S."));
    }

    // Pixel art settings for the title: sprite, crisp (Point) filtering, no compression.
    static Sprite LoadTitleSprite()
    {
        if (AssetImporter.GetAtPath(TitlePath) is TextureImporter importer)
        {
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(TitlePath);
    }

    // Press Start 2P, set to render without smoothing so the pixels stay sharp.
    // Falls back to Unity's built-in font if the file is missing.
    static Font LoadPixelFont()
    {
        if (AssetImporter.GetAtPath(FontPath) is TrueTypeFontImporter importer &&
            importer.fontRenderingMode != FontRenderingMode.HintedRaster)
        {
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            importer.SaveAndReimport();
        }

        Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    static void EnsureInBuildSettings(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath)) return;
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == scenePath)) return;
        scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;  // the menu does its own mouse checks
        return image;
    }

    static Text NewText(string name, Transform parent, string content, Font font, int size, Color color, TextAnchor alignment)
    {
        Text text = NewRect(name, parent).gameObject.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = color;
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
