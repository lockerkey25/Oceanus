using UnityEngine;
using UnityEngine.UI;

// The picture of one of the bird stage's time swipes: a clock. Its hands spin through a day, noon to noon,
// stopping at midnight, while the sky behind it goes dark (a dither of night over the day, stars and a moon)
// and light again, and a plate in the sky counts the distance down and the oil up. Everything is drawn in
// code, under the cinematic bars. BirdStage makes it, drives it and removes it.
public class TimeSkipView : MonoBehaviour
{
    const int W = 384, H = 216;               // the sky is drawn this small: 5 screen pixels each
    const int Clock = 72;                     // and the clock: 5 screen pixels each too
    const int Order = 240;                    // just under the cutscene bars (250)

    static readonly Color32 Ink = new Color32(32, 34, 189, 255);
    static readonly Color32 Brass = new Color32(96, 204, 214, 255);          // a ship's porthole: aqua rim, foam face, ink hands
    static readonly Color32 BrassDark = new Color32(40, 122, 160, 255);
    static readonly Color32 Face = new Color32(226, 246, 252, 255);
    static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    Texture2D picture, dial;
    Color32[] px, night, dialPx;
    float[] threshold;                         // an 8 x 8 dither, per pixel
    RawImage dialView, sheet;
    Image oilFill;
    Text metres, oil;
    CanvasGroup plate;
    float shownNight = -1f;
    [Tooltip("The plate with the distance and the oil share. Off for the whale's journey.")]
    public bool showPlate = true;
    [Tooltip("The night laid over the scene as a dither. Off: only the clock (it sits on the fan wipe's black).")]
    public bool showNight = true;
    [Tooltip("A still, muted clock: no racing hand and no growing as it appears. For the opening's years-later card.")]
    public bool quiet;
    [System.NonSerialized] public float beat;   // a swell of the clock, for the tick it lands on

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
        night = Night();
        threshold = new float[W * H];
        var bayer = new[] { 0, 32, 8, 40, 2, 34, 10, 42, 48, 16, 56, 24, 50, 18, 58, 26, 12, 44, 4, 36, 14, 46, 6, 38, 60, 28, 52, 20, 62, 30, 54, 22,
                            3, 35, 11, 43, 1, 33, 9, 41, 51, 19, 59, 27, 49, 17, 57, 25, 15, 47, 7, 39, 13, 45, 5, 37, 63, 31, 55, 23, 61, 29, 53, 21 };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) threshold[y * W + x] = (bayer[(y & 7) * 8 + (x & 7)] + 0.5f) / 64f;
        sheet = UIKit.Rect("Sky", canvas.transform).gameObject.AddComponent<RawImage>();
        sheet.raycastTarget = false;
        sheet.texture = picture;
        UIKit.Stretch(sheet.rectTransform);

        dial = new Texture2D(Clock, Clock, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        dialPx = new Color32[Clock * Clock];
        dialView = UIKit.Rect("Clock", canvas.transform).gameObject.AddComponent<RawImage>();
        dialView.raycastTarget = false;
        dialView.texture = dial;
        UIKit.Center(dialView.rectTransform, new Vector2(Clock * 5f, Clock * 5f), new Vector2(0f, -30f));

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
    // the second the morning). fade: 0..1, for the clock and the plate.
    public void Show(float days, float fade, string distance, float oilShare)
    {
        float day = Mathf.Repeat(days, 1f);
        // How dark the sky is: it falls with the evening, holds through the night, lifts at dawn.
        float dark = day <= 0.5f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.46f, day))
                                 : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.54f, 0.98f, day));
        if (showNight) Sky(dark); else if (sheet != null && sheet.enabled) sheet.enabled = false;   // (an unfilled picture is grey)
        Dial(day, dark, fade);

        plate.alpha = showPlate ? fade : 0f;
        metres.text = distance;
        oilFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(oilShare), 1f);
        oil.text = Mathf.RoundToInt(oilShare * 100f) + "%";
    }

    // The night, laid over the day a pixel at a time (so the change is a dither, not a fade).
    void Sky(float dark)
    {
        if (Mathf.Abs(dark - shownNight) < 0.004f && shownNight >= 0f) return;
        shownNight = dark;
        for (int i = 0; i < px.Length; i++) px[i] = dark > threshold[i] ? night[i] : Clear;
        picture.SetPixels32(px);
        picture.Apply();
    }

    // The clock face with its hands at this time of the day (noon to noon: the hour hand goes round twice).
    void Dial(float day, float dark, float fade)
    {
        System.Array.Clear(dialPx, 0, dialPx.Length);
        const float c = Clock * 0.5f;
        float hour = (1f + 2f * day) * 360f;                 // degrees clockwise from 12
        float minute = hour * 4f;                             // not 12 to 1: it would be a blur
        float second = hour * 9f;

        for (int y = 0; y < Clock; y++)
            for (int x = 0; x < Clock; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                if (d > 34f) continue;
                if (d > 32.2f) dialPx[y * Clock + x] = Ink;
                else if (d > 28.6f) dialPx[y * Clock + x] = (x + y * 2 < Clock * 1.4f && y > c - 6f) || y > c ? BrassDark : Brass;
                else if (d > 27.4f) dialPx[y * Clock + x] = Ink;
                else dialPx[y * Clock + x] = Color32.Lerp(Face, new Color32(190, 196, 230, 255), dark * 0.5f);
            }
        // The hours.
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            float from = i % 3 == 0 ? 20f : 23.5f;
            Beam(c, a, from, 26f, i % 3 == 0 ? 2 : 1, Ink);
        }
        // Sun by day, moon by night, under the twelve.
        Sprite(dark < 0.5f);
        // Hands: hour, minute, and a thin red one that races.
        Beam(c, hour * Mathf.Deg2Rad, 0f, 14f, 3, Ink);
        Beam(c, minute * Mathf.Deg2Rad, 0f, 22f, 2, Ink);
        if (!quiet) Beam(c, second * Mathf.Deg2Rad, 0f, 25f, 1, new Color32(255, 128, 104, 255));           // coral
        for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
                if (x * x + y * y <= 5) Put((int)c + x, (int)c + y, x * x + y * y <= 2 ? Brass : Ink);
        dial.SetPixels32(dialPx);
        dial.Apply();
        dialView.color = quiet ? new Color(0.62f, 0.68f, 0.82f, fade) : new Color(1f, 1f, 1f, fade);
        dialView.rectTransform.localScale = Vector3.one * ((quiet ? 1f : 0.8f + 0.2f * fade) * (1f + beat));
    }

    void Put(int x, int y, Color32 color)
    {
        if (x >= 0 && x < Clock && y >= 0 && y < Clock) dialPx[y * Clock + x] = color;
    }

    // A line from `from` to `to` pixels out from the middle, at an angle clockwise from 12.
    void Beam(float c, float angle, float from, float to, int thick, Color32 color)
    {
        Vector2 way = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        for (float r = from; r <= to; r += 0.5f)
            for (int t = 0; t < thick; t++)
            {
                float side = t - (thick - 1) * 0.5f;
                Put(Mathf.FloorToInt(c + way.x * r + way.y * side), Mathf.FloorToInt(c + way.y * r - way.x * side), color);
            }
    }

    // A tiny sun or crescent moon, upright, a little under the twelve.
    void Sprite(bool sun)
    {
        const int cx = Clock / 2, cy = Clock / 2 + 12;
        for (int y = -4; y <= 4; y++)
            for (int x = -4; x <= 4; x++)
            {
                int d = x * x + y * y;
                if (sun)
                {
                    if (d <= 6) Put(cx + x, cy + y, new Color32(255, 214, 120, 255));
                    else if (d <= 9 && (x == 0 || y == 0 || Mathf.Abs(x) == Mathf.Abs(y))) Put(cx + x, cy + y, new Color32(255, 160, 50, 255));
                }
                else if (d <= 14 && (x + 2) * (x + 2) + (y - 1) * (y - 1) > 10) Put(cx + x, cy + y, new Color32(250, 232, 150, 255));
            }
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
        if (dial != null) Destroy(dial);
    }
}
