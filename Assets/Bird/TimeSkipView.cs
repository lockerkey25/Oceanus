using UnityEngine;
using UnityEngine.UI;

// The picture of one of the bird stage's time swipes: a hand sweeps round the screen like a clock's,
// drawing night over the day and then day over the night, while a plate in the sky counts the distance
// down and the oil up. Everything is drawn in code. BirdStage makes it, drives it and removes it.
public class TimeSkipView : MonoBehaviour
{
    const float Size = 2600f;                 // a square this big covers the screen whichever way it turns

    Image night, twilight, hand, oilFill;
    Text metres, oil;
    CanvasGroup plate;
    readonly System.Collections.Generic.List<Object> made = new System.Collections.Generic.List<Object>();

    public static TimeSkipView Create(Transform parent)
    {
        TimeSkipView view = new GameObject("Time Skip").AddComponent<TimeSkipView>();
        view.transform.SetParent(parent, false);
        view.Build();
        return view;
    }

    void Build()
    {
        Canvas canvas = UIKit.NewCanvas("Time Skip Canvas", 320, transform);
        canvas.pixelPerfect = false;

        night = Square("Night", canvas.transform, Night());
        night.type = Image.Type.Filled;
        night.fillMethod = Image.FillMethod.Radial360;
        night.fillOrigin = (int)Image.Origin360.Top;
        night.fillAmount = 0f;
        twilight = Square("Twilight", canvas.transform, Twilight());
        hand = UIKit.Image("Hand", canvas.transform, new Color(1f, 0.95f, 0.8f, 0f));
        RectTransform h = hand.rectTransform;
        h.anchorMin = h.anchorMax = new Vector2(0.5f, 0.5f);
        h.pivot = new Vector2(0.5f, 0f);
        h.sizeDelta = new Vector2(6f, Size * 0.5f);

        RectTransform root = UIKit.Rect("Plate", canvas.transform);
        UIKit.Center(root, new Vector2(520f, 190f), new Vector2(0f, 250f));     // in the sky, clear of the bird
        plate = root.gameObject.AddComponent<CanvasGroup>();
        plate.alpha = 0f;
        Image edge = UIKit.Image("Edge", root, UIKit.Ink);
        UIKit.Stretch(edge.rectTransform);
        Image face = UIKit.Image("Face", root, new Color(0.05f, 0.07f, 0.28f, 0.94f));
        UIKit.Stretch(face.rectTransform, 5f);
        Sprite canister = Resources.Load<Sprite>("Goal/canister");
        if (canister != null)
        {
            Image icon = UIKit.Image("Canister", root, Color.white);
            icon.sprite = canister;
            icon.preserveAspect = true;
            UIKit.Center(icon.rectTransform, new Vector2(78f, 78f), new Vector2(-175f, 34f));
            icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        }
        metres = UIKit.Text("Metres", root, "", 44, Color.white);
        UIKit.Center(metres.rectTransform, new Vector2(360f, 70f), new Vector2(50f, 34f));
        Text label = UIKit.Text("Oil Label", root, "SEA OIL", 18, UIKit.LightBlue);
        UIKit.Center(label.rectTransform, new Vector2(150f, 30f), new Vector2(-160f, -48f));
        Image track = UIKit.Image("Oil Track", root, new Color(0.62f, 0.8f, 0.95f, 0.35f));
        UIKit.Center(track.rectTransform, new Vector2(230f, 26f), new Vector2(30f, -48f));
        oilFill = UIKit.Image("Oil", track.rectTransform, new Color(0.42f, 0.2f, 0.55f, 1f));
        oilFill.rectTransform.anchorMin = Vector2.zero;
        oilFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        oilFill.rectTransform.offsetMin = new Vector2(3f, 3f);
        oilFill.rectTransform.offsetMax = new Vector2(0f, -3f);
        oil = UIKit.Text("Oil Share", root, "", 18, Color.white);
        UIKit.Center(oil.rectTransform, new Vector2(100f, 30f), new Vector2(200f, -48f));
    }

    // days: how many have gone by (the fraction is the time of this one: the first half brings the night,
    // the second the morning). fade: 0..1, for the plate.
    public void Show(float days, float fade, string distance, float oilShare)
    {
        float day = Mathf.Repeat(days, 1f);
        bool falling = day < 0.5f;
        float sweep = Mathf.SmoothStep(0f, 1f, falling ? day * 2f : day * 2f - 1f);
        // Night fills clockwise from the top; morning then clears it the same way round.
        night.fillClockwise = falling;
        night.fillAmount = falling ? sweep : 1f - sweep;
        Quaternion turn = Quaternion.Euler(0f, 0f, -360f * sweep);
        float moving = Mathf.Clamp01(Mathf.Sin(sweep * Mathf.PI) * 3f);
        twilight.rectTransform.localRotation = turn;
        twilight.color = falling ? new Color(1f, 0.45f, 0.34f, moving) : new Color(1f, 0.82f, 0.46f, moving);
        hand.rectTransform.localRotation = turn;
        hand.color = new Color(1f, 0.95f, 0.8f, 0.85f * moving);

        plate.alpha = fade;
        metres.text = distance;
        oilFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(oilShare), 1f);
        oil.text = Mathf.RoundToInt(oilShare * 100f) + "%";
    }

    static Image Square(string name, Transform parent, Sprite sprite)
    {
        Image image = UIKit.Image(name, parent, Color.white);
        image.sprite = sprite;
        UIKit.Center(image.rectTransform, new Vector2(Size, Size), Vector2.zero);
        return image;
    }

    Sprite Keep(Texture2D t)
    {
        t.Apply();
        Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        made.Add(t); made.Add(s);
        return s;
    }

    // A night sky: deep blue, darker upwards, with stars and a crescent moon.
    Sprite Night()
    {
        const int n = 650;                    // 4 reference pixels each
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            // The screen is the middle band of the square.
            float up = Mathf.Clamp01((y - n * 0.29f) / (n * 0.42f));
            Color32 c = Color.Lerp(new Color(0.09f, 0.13f, 0.38f, 0.82f), new Color(0.02f, 0.02f, 0.14f, 0.9f), up);
            for (int x = 0; x < n; x++) px[y * n + x] = c;
        }
        var random = new System.Random(5);
        for (int i = 0; i < 520; i++)
        {
            int x = random.Next(2, n - 2), y = random.Next(2, n - 2);
            byte a = (byte)random.Next(90, 256);
            var star = new Color32(235, 242, 255, a);
            px[y * n + x] = star;
            if (i % 14 != 0) continue;
            var arm = new Color32(235, 242, 255, (byte)(a / 2));
            px[y * n + x + 1] = arm; px[y * n + x - 1] = arm; px[(y + 1) * n + x] = arm; px[(y - 1) * n + x] = arm;
        }
        const int mx = 462, my = 418, r = 19;
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r && (x + 9) * (x + 9) + (y - 5) * (y - 5) > r * r)
                    px[(my + y) * n + mx + x] = new Color32(255, 244, 200, 255);
        t.SetPixels32(px);
        return Keep(t);
    }

    // The glow of dusk or dawn: a soft wedge just ahead of the hand (clockwise of straight up).
    Sprite Twilight()
    {
        const int n = 256;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float angle = Mathf.Atan2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f) * Mathf.Rad2Deg;      // clockwise from up
                float a = angle >= 0f ? 0.6f * Mathf.Pow(Mathf.Clamp01(1f - angle / 55f), 2f)
                                      : 0.25f * Mathf.Clamp01(1f + angle / 6f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        return Keep(t);
    }

    void OnDestroy()
    {
        foreach (Object o in made) if (o != null) Destroy(o);
    }
}
