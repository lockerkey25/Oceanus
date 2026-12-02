using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The fan screen wipe: a wavy edge sweeps round the screen like a clock's hand, leaving black behind it until
// the screen is covered; a second sweep takes the black off the same way. One flat colour (black), pixel-sized
// like the rest. (This is the wave of the bird stage's first time swipe, with the night taken out.)
public class FanWipe : MonoBehaviour
{
    const int W = 384, H = 216;               // drawn this small: 5 screen pixels each
    const float Turn = Mathf.PI * 2f;
    const int Rings = 224;

    Texture2D picture;
    Color32[] px;
    float[] angle, radius;
    readonly float[] lapAt = new float[Rings], swellAt = new float[Rings];
    static readonly Color32 Black = new Color32(0, 0, 0, 255), Clear = new Color32(0, 0, 0, 0);

    public static FanWipe Create(Transform parent, int order = 235)
    {
        FanWipe w = new GameObject("Fan Wipe").AddComponent<FanWipe>();
        w.transform.SetParent(parent, false);
        w.Build(order);
        return w;
    }

    void Build(int order)
    {
        Canvas canvas = UIKit.NewCanvas("Fan Wipe Canvas", order, transform);
        canvas.pixelPerfect = false;
        picture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        angle = new float[W * H]; radius = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = x + 0.5f - W * 0.5f, dy = y + 0.5f - H * 0.5f;
                angle[y * W + x] = Mathf.Repeat(Mathf.Atan2(dx, dy), Turn);
                radius[y * W + x] = Mathf.Sqrt(dx * dx + dy * dy);
            }
        RawImage sheet = UIKit.Rect("Wipe", canvas.transform).gameObject.AddComponent<RawImage>();
        sheet.raycastTarget = false;
        sheet.texture = picture;
        UIKit.Stretch(sheet.rectTransform);
        Draw(0f, true);
    }

    // The first sweep covers the screen in black, the second uncovers it. 0..1 each time.
    public IEnumerator Cover(float seconds, System.Action each = null)
    {
        AudioManager.Sfx("splash_in", 0.9f, 0.05f);
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { Draw(Mathf.SmoothStep(0f, 1f, t / seconds), true); each?.Invoke(); yield return null; }
        Draw(1f, true);
    }

    public IEnumerator Reveal(float seconds, System.Action each = null)
    {
        AudioManager.Sfx("splash_out", 0.8f, 0.05f);
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { Draw(Mathf.SmoothStep(0f, 1f, t / seconds), false); each?.Invoke(); yield return null; }
        Clear_();
    }

    void Clear_()
    {
        System.Array.Clear(px, 0, px.Length);
        picture.SetPixels32(px); picture.Apply();
    }

    // Black is behind the wave while it covers, ahead of it while it uncovers; the wave trails behind its front.
    void Draw(float sweep, bool covering)
    {
        float time = Time.unscaledTime;
        float lead = sweep * Turn;
        float moving = Mathf.Clamp01(Mathf.Sin(sweep * Mathf.PI) * 3.5f);
        for (int k = 0; k < Rings; k++)
        {
            swellAt[k] = (Mathf.Sin(k * 0.085f - time * 9f) * 4.5f + Mathf.Sin(k * 0.23f + time * 13f) * 2f) * moving;
            lapAt[k] = (Mathf.Sin(k * 0.19f + time * 6f) * 3f + Mathf.Sin(k * 0.065f - time * 4f) * 2.5f) * Mathf.Min(1f, k / 24f) * moving;
        }
        for (int i = 0; i < px.Length; i++)
        {
            float r = radius[i];
            int ring = (int)r;
            float a = angle[i] - lapAt[ring] / r;
            if (a < 0f) a += Turn; else if (a >= Turn) a -= Turn;
            float s = (lead - a) * r + swellAt[ring];
            bool behind = sweep >= 0.999f || (sweep > 0.001f && s >= 0f);
            bool dark = covering ? behind : !behind;
            px[i] = dark ? Black : Clear;
        }
        picture.SetPixels32(px);
        picture.Apply();
    }

    void OnDestroy() { if (picture != null) Destroy(picture); }
}
