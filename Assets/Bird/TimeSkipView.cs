using UnityEngine;
using UnityEngine.UI;

// The picture of one of the bird stage's time swipes: a wave of water sweeps round the screen like a
// clock's hand, leaving night behind it, and then a second one brings the morning, while a plate in the
// sky counts the distance down and the oil up. The wave is pixel water: a foam edge that laps, bands of
// blue behind it, spray ahead and bubbles trailing. Everything is drawn in code, under the cinematic
// bars. BirdStage makes it, drives it and removes it.
public class TimeSkipView : MonoBehaviour
{
    const int W = 384, H = 216;               // the water is drawn this small: 5 screen pixels each
    const int Order = 240;                    // just under the cutscene bars (250)
    const float Turn = Mathf.PI * 2f;

    static readonly Color32 Foam = new Color32(236, 250, 255, 255);
    static readonly Color32 Light = new Color32(132, 210, 248, 245);
    static readonly Color32 Middle = new Color32(58, 128, 226, 232);
    static readonly Color32 Low = new Color32(34, 60, 190, 222);
    static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    Texture2D picture;
    Color32[] px, night;
    float[] angle, radius;                    // of every pixel, from the middle: clockwise from straight up
    const int Rings = 224;                    // a little more than the furthest pixel's distance
    readonly float[] lapAt = new float[Rings], swellAt = new float[Rings];     // the waves, by that distance
    Image oilFill;
    Text metres, oil;
    CanvasGroup plate;

    public static TimeSkipView Create(Transform parent)
    {
        TimeSkipView view = new GameObject("Time Skip").AddComponent<TimeSkipView>();
        view.transform.SetParent(parent, false);
        view.Build();
        return view;
    }

    void Build()
    {
        Canvas canvas = UIKit.NewCanvas("Time Skip Canvas", Order, transform);
        canvas.pixelPerfect = false;

        picture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        angle = new float[W * H];
        radius = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = x + 0.5f - W * 0.5f, dy = y + 0.5f - H * 0.5f;
                angle[y * W + x] = Mathf.Repeat(Mathf.Atan2(dx, dy), Turn);
                radius[y * W + x] = Mathf.Sqrt(dx * dx + dy * dy);
            }
        night = Night();
        RawImage sheet = UIKit.Rect("Water", canvas.transform).gameObject.AddComponent<RawImage>();
        sheet.raycastTarget = false;
        sheet.texture = picture;
        UIKit.Stretch(sheet.rectTransform);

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
        Water(sweep, falling, Time.time);

        plate.alpha = fade;
        metres.text = distance;
        oilFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(oilShare), 1f);
        oil.text = Mathf.RoundToInt(oilShare * 100f) + "%";
    }

    // Night is behind the wave while it falls, ahead of it while the morning comes. The water always trails
    // behind the way the wave travels, with spray thrown ahead.
    void Water(float sweep, bool falling, float time)
    {
        float lead = sweep * Turn;
        float moving = Mathf.Clamp01(Mathf.Sin(sweep * Mathf.PI) * 3.5f);      // the wave only shows while it travels
        // The waves only depend on how far out a pixel is: worked out once a ring, not once a pixel.
        for (int k = 0; k < Rings; k++)
        {
            // The front: two swells running out along it.
            swellAt[k] = (Mathf.Sin(k * 0.085f - time * 9f) * 4.5f + Mathf.Sin(k * 0.23f + time * 13f) * 2f) * moving;
            // The edge at the top of the clock, where each sweep begins, laps too.
            lapAt[k] = (Mathf.Sin(k * 0.19f + time * 6f) * 3f + Mathf.Sin(k * 0.065f - time * 4f) * 2.5f) * Mathf.Min(1f, k / 24f) * moving;
        }
        for (int i = 0; i < px.Length; i++)
        {
            float r = radius[i];
            int ring = (int)r;
            float a = angle[i] - lapAt[ring] / r;
            if (a < 0f) a += Turn; else if (a >= Turn) a -= Turn;
            float s = (lead - a) * r + swellAt[ring];          // pixels behind the front (negative: still ahead)
            bool behind = sweep >= 0.999f || (sweep > 0.001f && s >= 0f);
            bool dark = falling ? behind : !behind;
            Color32 under = dark ? night[i] : Clear;
            Color32 c = under;

            if (moving > 0.01f)
            {
                int x = i % W, y = i / W;
                float w = s / Mathf.Clamp(r / 40f, 0.2f, 1f);                // finer towards the hub
                if (w > -16f && w < 30f)
                {
                    if (w >= 0f && w < 2.5f) c = Foam;
                    else if (w >= 2.5f && w < 6f) c = Light;
                    else if (w >= 6f && w < 12f) c = ((x + y) & 1) == 0 && w < 8f ? Light : Middle;
                    else if (w >= 12f && w < 19f) c = ((x + y) & 1) == 0 && w < 14f ? Middle : Low;
                    else if (w >= 19f)
                    {
                        // Breaking up, with bubbles left behind.
                        if (((x + y) & 1) == 0 && w < 23f) c = Low;
                        if (Bubble(x, y, time)) c = Light;
                    }
                    else if (w < 0f)
                    {
                        // Spray thrown ahead.
                        int fleck = Hash(x / 2, y / 2 + (int)(time * 14f));
                        if (fleck % 100 < (w > -4f ? 30 : w > -9f ? 9 : 3)) c = w > -6f ? Foam : Light;
                    }
                }
                // A little water along the still edge too, on the night's side of it.
                if (r > 6f && (falling ? behind : !behind))
                {
                    float d = (falling ? a : Turn - a) * r;
                    if (d < 1.5f) c = Light;
                    else if (d < 5f && (((x + y) & 1) == 0 || d < 3f)) c = Middle;
                }
                if (r <= 6f) c = r < 3f ? Light : Middle;                    // a drop where the two edges meet
                if (moving < 1f) c = Color32.Lerp(under, c, moving);
            }
            px[i] = c;
        }
        picture.SetPixels32(px);
        picture.Apply();
    }

    static int Hash(int x, int y)
    {
        int h = x * 374761393 + y * 668265263;
        h = (h ^ (h >> 13)) * 1274126177;
        return (h ^ (h >> 16)) & 0x7fffffff;
    }

    // Small rings on a loose grid, each rising slowly.
    static bool Bubble(int x, int y, float time)
    {
        const int cell = 13;
        int lifted = y - (int)(time * 9f);
        int cx = Mathf.FloorToInt(x / (float)cell), cy = Mathf.FloorToInt(lifted / (float)cell);
        int h = Hash(cx, cy);
        if (h % 3 != 0) return false;
        int dx = x - (cx * cell + 3 + h / 7 % 7), dy = lifted - (cy * cell + 3 + h / 53 % 7);
        int d = dx * dx + dy * dy;
        return h % 2 == 0 ? d >= 3 && d <= 5 : d <= 1;
    }

    // A night sky: deep blue, darker upwards, with stars and a crescent moon.
    static Color32[] Night()
    {
        var sky = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            Color32 c = Color.Lerp(new Color(0.09f, 0.13f, 0.38f, 0.82f), new Color(0.02f, 0.02f, 0.14f, 0.9f), y / (H - 1f));
            for (int x = 0; x < W; x++) sky[y * W + x] = c;
        }
        var random = new System.Random(5);
        for (int i = 0; i < 150; i++)
        {
            int x = random.Next(2, W - 2), y = random.Next(2, H - 2);
            byte a = (byte)random.Next(90, 256);
            var star = new Color32(235, 242, 255, a);
            sky[y * W + x] = star;
            if (i % 12 != 0) continue;
            var arm = new Color32(235, 242, 255, (byte)(a / 2));
            sky[y * W + x + 1] = arm; sky[y * W + x - 1] = arm; sky[(y + 1) * W + x] = arm; sky[(y - 1) * W + x] = arm;
        }
        const int mx = 302, my = 170, r = 15;
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r && (x + 7) * (x + 7) + (y - 4) * (y - 4) > r * r)
                    sky[(my + y) * W + mx + x] = new Color32(255, 244, 200, 255);
        return sky;
    }

    void OnDestroy()
    {
        if (picture != null) Destroy(picture);
    }
}
