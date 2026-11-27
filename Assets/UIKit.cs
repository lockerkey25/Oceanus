using UnityEngine;
using UnityEngine.UI;

// Small helpers for building pixel-style UI from code (used by the Catalog and Endless menus).
// Everything is laid out on a 1920 x 1080 reference screen, centered at (0, 0).
public static class UIKit
{
    public static readonly Color Navy = new Color(0.03f, 0.09f, 0.19f, 0.94f);
    // Outlines: the main character's blue (#2022BD), used wherever a frame or text had a black one.
    public static readonly Color Ink = new Color(32f / 255f, 34f / 255f, 189f / 255f, 1f);
    public static readonly Color Blue = new Color(0.2f, 0.5f, 0.82f, 1f);
    public static readonly Color LightBlue = new Color(0.8f, 0.92f, 1f, 1f);

    private static Font cached;

    // Press Start 2P (copied to Resources/Fonts), or Unity's built-in font if it's missing.
    // The font of the OCEANUS title on the main menu (Jersey 10, copied to Resources/Fonts).
    private static Font titleCached;
    public static Font TitleFont()
    {
        if (titleCached == null) titleCached = Resources.Load<Font>("Fonts/Jersey10-Regular");
        if (titleCached == null) titleCached = PixelFont();
        return titleCached;
    }

    public static Font PixelFont()
    {
        if (cached == null) cached = Resources.Load<Font>("Fonts/PressStart2P");
        if (cached == null) cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return cached;
    }

    public static Canvas NewCanvas(string name, int sortingOrder, Transform parent = null)
    {
        GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
        if (parent != null) go.transform.SetParent(parent, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        canvas.pixelPerfect = true;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image Image(string name, Transform parent, Color color)
    {
        Image image = Rect(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Text Text(string name, Transform parent, string content, int size, Color color,
                            TextAnchor alignment = TextAnchor.MiddleCenter, bool wrap = false)
    {
        Text text = Rect(name, parent).gameObject.AddComponent<Text>();
        text.text = content;
        text.font = PixelFont();
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static void Center(RectTransform rt, Vector2 size, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    // A black-bordered box with a coloured face. Returns the face so children go inside it.
    public static Image Box(string name, Transform parent, Vector2 size, Vector2 position, Color face,
                            float border, out Image borderImage)
    {
        borderImage = Image(name, parent, Ink);
        Center(borderImage.rectTransform, size, position);
        Image faceImage = Image("Face", borderImage.rectTransform, face);
        Stretch(faceImage.rectTransform, border);
        return faceImage;
    }
}
