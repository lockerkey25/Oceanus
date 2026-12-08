using UnityEngine;
using UnityEngine.UI;

// One look for every tutorial card (chase, Reef, hunger, bird, Oceanus, the clip cards): the hunger card's deep
// blue inside an ink-blue edge, as see-through as the swim card always was, rounded, with a few small bubbles,
// over the same light dim. White title, pale blue text, and one kind of keycap that turns gold while it is down.
//   Image card = CardStyle.Panel(parent, size, position);       // put the card's words inside it
public static class CardStyle
{
    public const float Opacity = 0.8f;                      // what the swim card's two 0.55 layers added up to
    public const int TitleSize = 36, BodySize = 18;
    public static readonly Color Face = new Color(0.03f, 0.09f, 0.19f, 1f);          // the hunger card's blue
    public static readonly Color TitleColor = Color.white;
    public static readonly Color BodyColor = new Color(0.8f, 0.92f, 1f, 1f);
    public static readonly Color Dim = new Color(0.01f, 0.05f, 0.14f, 0.25f);

    public static readonly Color KeyOutline = new Color(0.78f, 0.84f, 0.9f, 1f);
    public static readonly Color KeyFace = new Color(0.17f, 0.2f, 0.25f, 1f);
    public static readonly Color KeyLabel = new Color(0.95f, 0.97f, 1f, 1f);
    public static readonly Color KeyOutlineDown = new Color(1f, 0.88f, 0.48f, 1f);
    public static readonly Color KeyFaceDown = new Color(0.48f, 0.38f, 0.12f, 1f);

    static Sprite frame, ring;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => frame = ring = null;

    // A gold frame beating round `target`, to point at something. min / max: how far past its bottom-left and
    // top-right corners (min is negative to go outwards). Destroy the returned object to take it away.
    public static RectTransform Highlight(RectTransform target, Vector2 min, Vector2 max)
    {
        if (ring == null)
        {
            const int N = 14, R = 5;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int cx = Mathf.Max(0, R - 1 - Mathf.Min(x, N - 1 - x)), cy = Mathf.Max(0, R - 1 - Mathf.Min(y, N - 1 - y));
                    bool inside = cx * cx + cy * cy <= (R - 1) * (R - 1) + 1;
                    int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(N - 1 - x, N - 1 - y));
                    bool band = inside && (edge < 2 || (cx > 0 && cy > 0 && cx * cx + cy * cy >= (R - 3) * (R - 3)));
                    t.SetPixel(x, y, band ? Color.white : new Color(1f, 1f, 1f, 0f));
                }
            t.Apply();
            ring = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 40f, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        }
        Image mark = UIKit.Image("Highlight", target, KeyOutlineDown);
        mark.sprite = ring;
        mark.type = Image.Type.Sliced;
        RectTransform r = mark.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = min;
        r.offsetMax = max;
        mark.gameObject.AddComponent<CardHighlight>();
        return r;
    }

    // The edge and the inside in one picture, so the see-through card is one even layer.
    static Sprite Frame()
    {
        if (frame != null) return frame;
        const int N = 14, R = 5, Edge = 2;
        bool Rounded(int x, int y, int inset, int radius)
        {
            int n = N - inset * 2;
            x -= inset; y -= inset;
            if (x < 0 || y < 0 || x >= n || y >= n) return false;
            int cx = Mathf.Max(0, radius - 1 - Mathf.Min(x, n - 1 - x)), cy = Mathf.Max(0, radius - 1 - Mathf.Min(y, n - 1 - y));
            return cx * cx + cy * cy <= (radius - 1) * (radius - 1) + 1;
        }
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                t.SetPixel(x, y, !Rounded(x, y, 0, R) ? Color.clear : Rounded(x, y, Edge, R - Edge) ? Face : UIKit.Ink);
        t.Apply();
        return frame = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 25f, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
    }

    // Turns a plain Image into the card.
    public static void Dress(Image panel)
    {
        panel.sprite = Frame();
        panel.type = Image.Type.Sliced;
        panel.color = new Color(1f, 1f, 1f, Opacity);
    }

    // A few small bubbles by the top corners (they follow the card if it is resized).
    public static void Bubbles(RectTransform card)
    {
        float[,] spots = { { 0f, 22f, -22f, 30f }, { 0f, 52f, -15f, 16f }, { 1f, -24f, -20f, 24f }, { 1f, -50f, -14f, 12f } };
        for (int i = 0; i < spots.GetLength(0); i++)
        {
            Image b = UIKit.Image("Bubble", card, new Color(0.55f, 0.82f, 1f, 0.45f));
            b.sprite = UIKit.BubbleRing();
            RectTransform r = b.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(spots[i, 0], 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(spots[i, 3], spots[i, 3]);
            r.anchoredPosition = new Vector2(spots[i, 1], spots[i, 2]);
        }
    }

    public static Image Panel(Transform parent, Vector2 size, Vector2 position)
    {
        Image card = UIKit.Image("Card", parent, Color.white);
        UIKit.Center(card.rectTransform, size, position);
        Dress(card);
        Bubbles(card.rectTransform);
        return card;
    }
}
