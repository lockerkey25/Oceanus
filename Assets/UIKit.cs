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
    // The one red for anything that can hurt you (outlines, the shark's lunge marker, warnings): the health
    // bar's red, not a pure signal red.
    public static readonly Color Danger = new Color(0.93f, 0.30f, 0.45f, 1f);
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

    // ---- Rounded, pixel-stepped shapes (a water-bubble outline) in the same navy / ink colours as before.
    static readonly Sprite[] shapes = new Sprite[3];
    static readonly float[] shapeUnits = { 4f, 3f, 2f };    // canvas units per art pixel
    static Sprite bubbleRing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetShapes() { shapes[0] = shapes[1] = shapes[2] = null; bubbleRing = null; }

    public static Sprite ShapeSprite(float minSide)
    {
        int k = minSide >= 130f ? 0 : minSide >= 52f ? 1 : 2;
        if (shapes[k] != null) return shapes[k];
        const int N = 12, R = 5;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int cx = Mathf.Max(0, R - 1 - Mathf.Min(x, N - 1 - x)), cy = Mathf.Max(0, R - 1 - Mathf.Min(y, N - 1 - y));
                bool inside = cx * cx + cy * cy <= (R - 1) * (R - 1) + 1;
                t.SetPixel(x, y, inside ? Color.white : Color.clear);
            }
        t.Apply();
        return shapes[k] = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f / shapeUnits[k], 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
    }

    // Gives a plain Image the rounded shape (keeps its colour).
    public static void Round(Image image)
    {
        if (image == null || image.sprite != null) return;
        Rect r = image.rectTransform.rect;
        float side = Mathf.Min(r.width > 1f ? r.width : 400f, r.height > 1f ? r.height : 70f);
        image.sprite = ShapeSprite(side);
        image.type = UnityEngine.UI.Image.Type.Sliced;
    }

    // A scene-built button (border image with a fill inside): both get the shape. Safe to call twice.
    public static void RoundButton(RectTransform button, Image fill)
    {
        if (button != null) Round(button.GetComponent<Image>());
        Round(fill);
    }

    public static Sprite BubbleRing()
    {
        if (bubbleRing != null) return bubbleRing;
        const int N = 11;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                Color px = Color.clear;
                if (d <= 5.2f && d > 3.8f) px = Color.white;                       // the ring
                else if (d <= 3.8f) px = new Color(1f, 1f, 1f, 0.12f);             // faint body
                if (x == 3 && y == 7 || x == 4 && y == 7 || x == 3 && y == 6) px = Color.white;   // glint
                t.SetPixel(x, y, px);
            }
        t.Apply();
        return bubbleRing = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 1f);
    }

    // A few small bubbles sitting on the frame's corners and edges, never over the middle where the text is.
    public static void Decorate(RectTransform panel, Vector2 size)
    {
        if (size.x < 280f || size.y < 130f) return;
        Color c = new Color(0.55f, 0.82f, 1f, 0.5f);
        float hw = size.x * 0.5f, hh = size.y * 0.5f;
        float[,] spots = { { -1f, 1f, 30f, 36f, -4f }, { -1f, 1f, 16f, 66f, 0f }, { 1f, -1f, 34f, 30f, 6f }, { 1f, -1f, 18f, 66f, -2f }, { 1f, -1f, 12f, 92f, 0f }, { -1f, -1f, 14f, 28f, 0f } };
        for (int i = 0; i < spots.GetLength(0); i++)
        {
            float sz = spots[i, 2];
            Image b = Image("Bubble", panel, c);
            b.sprite = BubbleRing();
            RectTransform rt = b.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(sz, sz);
            // hugging the corner: centre sits a little inside the frame line
            rt.anchoredPosition = new Vector2(spots[i, 0] * (hw - spots[i, 3] * 0.55f) + spots[i, 4], spots[i, 1] * (hh - spots[i, 3] * 0.2f));
            if (i == 2 || i == 3) rt.anchoredPosition = new Vector2(spots[i, 0] * (hw - 6f) - (i == 3 ? 28f : 0f), spots[i, 1] * (hh - 6f) + (i == 3 ? 4f : 0f) + (i == 2 ? 0f : 0f));
        }
    }

    // A black-bordered box with a coloured face. Returns the face so children go inside it.
    public static Image Box(string name, Transform parent, Vector2 size, Vector2 position, Color face,
                            float border, out Image borderImage)
    {
        borderImage = Image(name, parent, Ink);
        Center(borderImage.rectTransform, size, position);
        Image faceImage = Image("Face", borderImage.rectTransform, face);
        Stretch(faceImage.rectTransform, border);
        borderImage.sprite = ShapeSprite(Mathf.Min(size.x, size.y)); borderImage.type = UnityEngine.UI.Image.Type.Sliced;
        faceImage.sprite = ShapeSprite(Mathf.Min(size.x, size.y) - border * 2f); faceImage.type = UnityEngine.UI.Image.Type.Sliced;
        Decorate(faceImage.rectTransform, size - new Vector2(border * 2f, border * 2f));
        return faceImage;
    }
}
