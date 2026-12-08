using UnityEngine;
using UnityEngine.UI;

// The Reef's pointer to the nearest net with a trapped fish still in it (story mode; Endless shows a
// FREED count under the HP bar instead). A round orange badge with a little fish on it, shaped and coloured
// unlike the coral quest pointer (a mint diamond with a coral), so the two read apart: over the net when it
// is on screen, at the edge of the screen with an arrow when it is not.
public class FishPointer : MonoBehaviour
{
    static readonly Color Warm = new Color(1f, 0.78f, 0.48f, 1f);

    PlayerMovement fish;
    Camera cam;
    RectTransform canvas, marker, pointer;
    CanvasGroup group;

    void Start()
    {
        fish = FindAnyObjectByType<PlayerMovement>();
        cam = Camera.main;
        if (fish == null || cam == null) { Destroy(gameObject); return; }
        Build();
    }

    void Build()
    {
        Canvas c = UIKit.NewCanvas("Fish Pointer", 119, transform);       // just under the coral pointer
        c.pixelPerfect = false;
        canvas = (RectTransform)c.transform;
        marker = UIKit.Rect("Marker", canvas);
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;
        group = marker.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Sprite disc = Disc();
        Image ring = UIKit.Image("Ring", marker, UIKit.Ink);
        ring.sprite = disc;
        ring.rectTransform.sizeDelta = new Vector2(46f, 46f);
        Image face = UIKit.Image("Face", ring.rectTransform, Warm);
        face.sprite = disc;
        UIKit.Stretch(face.rectTransform, 4f);
        Image icon = UIKit.Image("Fish", face.rectTransform, Color.white);
        icon.sprite = FishIcon();
        icon.preserveAspect = true;
        UIKit.Center(icon.rectTransform, new Vector2(30f, 22f), Vector2.zero);
        Image arrow = UIKit.Image("Pointer", marker, Warm);
        arrow.sprite = Arrow(Warm);
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(22f, 22f);
        words = UIKit.Text("Words", marker, "Save", 18, Color.white);
        UIKit.Center(words.rectTransform, new Vector2(200f, 30f), new Vector2(0f, 44f));
        Outline o = words.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
        warning = ReefQuests.PointerIcon(words, WarningPixels);
    }

    Text words;
    Image warning;
    // A warning triangle with a "!" (white, like the words), until the player has the karma for the good ending.
    static readonly string[] WarningPixels =
    {
        ".......k.......",
        "......kwk......",
        "......kwk......",
        ".....kwwwk.....",
        ".....kwkwk.....",
        "....kwwkwwk....",
        "....kwwkwwk....",
        "...kwwwkwwwk...",
        "...kwwwwwwwk...",
        "..kwwwwkwwwwk..",
        "..kwwwwwwwwwk..",
        ".kkkkkkkkkkkkk.",
    };

    static NetTrap Nearest(Vector2 from)
    {
        NetTrap best = null;
        float far = float.MaxValue;
        foreach (NetTrap n in NetTrap.All)
        {
            if (n == null || n.IsTorn || n.trapped.Count == 0) continue;
            float d = Vector2.Distance(from, n.transform.position);
            if (d < far) { far = d; best = n; }
        }
        return best;
    }

    void Update()
    {
        if (group == null) return;
        if (fish == null) return;
        NetTrap target = Nearest(fish.transform.position);
        bool playing = fish.inputEnabled && !fish.IsDead && Time.timeScale > 0f && target != null && !NetTrap.Holding;
        group.alpha = Mathf.MoveTowards(group.alpha, playing ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        if (!playing) return;

        Vector2 net = target.transform.position;                                                    // the net's middle
        float lift = Mathf.Abs(target.HalfSize().y * target.transform.lossyScale.y) + 0.9f;       // above the net
        float bob = Mathf.Sin(Time.unscaledTime * 4f + 1.3f) * 4f;
        Vector2 aim = ReefQuests.Point(cam, canvas, marker, pointer, net + new Vector2(0f, lift), net, bob, 190f, 150f, 330f);
        warning.enabled = Karma.Value < StoryEndings.goodEndingKarma;     // enough karma: no longer urgent
        ReefQuests.Beside(words, warning, aim.y > 0.3f ? -44f : 44f);      // under it when the triangle points up
    }

    // ------------------------------------------------------------------ small pictures, drawn in code
    static Sprite Disc()
    {
        const int n = 48;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                t.SetPixel(x, y, Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) <= n * 0.5f ? Color.white : Color.clear);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    // The quest markers' triangle, in the badge's colour with a blue edge.
    public static Sprite Arrow(Color fill)
    {
        const int n = 11;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int half = (n - 1 - y) / 2;                              // wide at the bottom, a point at the top
                bool inside = Mathf.Abs(x - n / 2) <= half && y >= 1;
                bool edge = inside && (Mathf.Abs(x - n / 2) == half || y == 1);
                t.SetPixel(x, y, edge ? (Color)new Color32(32, 34, 189, 255) : inside ? fill : Color.clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    // Just a plain fish (the striped one is the player's own).
    static readonly string[] FishPixels =
    {
        "......kkkk...",
        "k...kkwwwwk..",
        "kk.kwwwwwwwk.",
        "kwkwwwwwwkwwk",
        "kk.kwwwwwwwk.",
        "k...kkwwwwk..",
        "......kkkk...",
    };

    static Sprite FishIcon()
    {
        int w = FishPixels[0].Length, h = FishPixels.Length;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c;
                switch (FishPixels[y][x])
                {
                    case 'k': c = new Color32(32, 34, 189, 255); break;
                    case 'w': c = new Color32(255, 252, 244, 255); break;
                    case 'o': c = new Color32(255, 150, 52, 255); break;
                    case 'y': c = new Color32(255, 214, 84, 255); break;
                    default: c = new Color32(0, 0, 0, 0); break;
                }
                t.SetPixel(x, h - 1 - y, c);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
