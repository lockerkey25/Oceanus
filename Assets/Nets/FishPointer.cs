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
        arrow.sprite = Arrow();
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(22f, 22f);
    }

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

        Vector2 net = target.transform.position;
        float lift = Mathf.Abs(target.HalfSize().y * target.transform.lossyScale.y) + 0.9f;       // above the net
        Vector3 screen = cam.WorldToScreenPoint(new Vector3(net.x, net.y + lift, 0f));
        float k = Screen.height / 1080f;
        float left = 190f * k, right = Screen.width - 190f * k, bottom = 150f * k, top = Screen.height - 330f * k;   // clear of the gauge
        bool onScreen = screen.x > left && screen.x < right && screen.y > bottom && screen.y < top;
        Vector2 middle = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 pos = screen, aim = Vector2.down;
        if (!onScreen)
        {
            Vector2 dir = (Vector2)screen - middle;
            float tx = Mathf.Abs(dir.x) > 0.001f ? ((dir.x > 0f ? right : left) - middle.x) / dir.x : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.001f ? ((dir.y > 0f ? top : bottom) - middle.y) / dir.y : float.MaxValue;
            pos = middle + dir * Mathf.Min(1f, Mathf.Min(tx, ty));
            aim = dir.normalized;
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pos, null, out Vector2 local);
        marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        float bob = Mathf.Sin(Time.unscaledTime * 4f + 1.3f) * 4f;
        pointer.anchoredPosition = aim * (44f + bob);
        pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);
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

    static Sprite Arrow()
    {
        const int n = 11;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int half = (n - 1 - y) / 2;                              // wide at the bottom, a point at the top
                bool inside = Mathf.Abs(x - n / 2) <= half && y >= 1;
                bool edge = inside && (Mathf.Abs(x - n / 2) == half || y == 1);
                t.SetPixel(x, y, edge ? (Color)new Color32(32, 34, 189, 255) : inside ? Warm : Color.clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    static readonly string[] FishPixels =
    {
        "....kkkk.....",
        "k..kowwokk...",
        "kk.kowwowwkk.",
        "kokkowwowkwwk",
        "koooowwowkwyk",
        "kokkowwowwwk.",
        "kk.kowwowwk..",
        "k...kowwkk...",
        ".....kkk.....",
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
