using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The opening's "A few years later..." card: a muted clock on black that jumps on each tick (SFX/clock_ticking, one a
// second), further every time, so the hours turn into years. Beneath it faint bubbles wash upward, thickening toward
// a last surge, and litter sinks past and piles up along the bottom: what those years did to the sea.
public class YearsLaterCard : MonoBehaviour
{
    const int BackdropOrder = 230;                          // under the clock (240), under the bars (310)
    const int Ticks = 7;
    const float FirstTick = 0.7f, ClockLength = 7.7f;
    const float Floor = -388f;                              // where litter comes to rest, just above the lower bar
    // How far the hour hand jumps at each tick, in degrees.
    static readonly float[] Jump = { 15f, 30f, 60f, 120f, 240f, 480f, 960f };

    class Bubble { public RectTransform rt; public Image image; public float born, x, speed, wobble, phase, alpha; }
    class Litter { public RectTransform rt; public Image image; public float born, x, speed, rest, spin, tilt, phase; }

    TimeSkipView clock;
    readonly List<Bubble> bubbles = new List<Bubble>();
    readonly List<Litter> litter = new List<Litter>();
    readonly Image[] rings = new Image[Ticks];
    Transform litterLayer, bubbleLayer, ringLayer;
    Text words;
    AudioSource ticking;
    Texture2D ringTexture;
    Sprite ringSprite;

    public static IEnumerator Run(string text, float minSeconds)
    {
        YearsLaterCard card = new GameObject("Years Later").AddComponent<YearsLaterCard>();
        card.Build(text);
        yield return card.Play(minSeconds);
        Destroy(card.gameObject);
    }

    void Build(string text)
    {
        Canvas canvas = UIKit.NewCanvas("Years Later Backdrop", BackdropOrder, transform);
        canvas.pixelPerfect = false;
        litterLayer = Layer("Litter", canvas.transform);
        bubbleLayer = Layer("Bubbles", canvas.transform);
        ringLayer = Layer("Rings", canvas.transform);
        words = UIKit.Text("Words", canvas.transform, text, 30, Color.clear);
        UIKit.Center(words.rectTransform, new Vector2(1200f, 60f), new Vector2(0f, -290f));

        clock = TimeSkipView.Create(transform);
        clock.showPlate = false;
        clock.showNight = false;
        clock.quiet = true;

        var random = new System.Random(11);                  // the same every time
        BuildRings();
        BuildBubbles(random);
        BuildLitter(random);

        AudioClip clip = Resources.Load<AudioClip>("SFX/clock_ticking");
        if (clip != null && AudioManager.Instance != null)
        {
            ticking = gameObject.AddComponent<AudioSource>();
            ticking.playOnAwake = false;
            ticking.clip = clip;
            ticking.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
        }
    }

    static Transform Layer(string name, Transform parent)
    {
        RectTransform r = UIKit.Rect(name, parent);
        UIKit.Stretch(r);
        return r;
    }

    // A thin pixel ring the size of the clock's rim, thrown off at each tick.
    void BuildRings()
    {
        const int n = 68;                                    // 5 screen pixels each, like the clock
        ringTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                ringTexture.SetPixel(x, y, d <= 33.5f && d > 32.2f ? Color.white : Color.clear);
            }
        ringTexture.Apply();
        ringSprite = Sprite.Create(ringTexture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        for (int i = 0; i < Ticks; i++)
        {
            rings[i] = UIKit.Image("Ring", ringLayer, Color.clear);
            rings[i].sprite = ringSprite;
            UIKit.Center(rings[i].rectTransform, new Vector2(n * 5f, n * 5f), new Vector2(0f, -30f));
        }
    }

    void BuildBubbles(System.Random random)
    {
        float R() => (float)random.NextDouble();
        Sprite sprite = BubbleWipe.MakeBubbleSprite();
        void Add(float born, float size, float speed, float alpha)
        {
            Image image = UIKit.Image("Bubble", bubbleLayer, Color.clear);
            image.sprite = sprite;
            UIKit.Center(image.rectTransform, new Vector2(size, size), new Vector2(0f, -700f));
            bubbles.Add(new Bubble
            {
                rt = image.rectTransform, image = image, born = born, speed = speed, alpha = alpha,
                x = Mathf.Lerp(-1050f, 1050f, R()), wobble = Mathf.Lerp(8f, 34f, R()), phase = R() * 6.28f,
            });
        }
        // A thin stream at first, thicker as the ticks go by.
        for (int i = 0; i < 90; i++)
        {
            float size = Mathf.Lerp(22f, 110f, R() * R());
            Add(Mathf.Lerp(-1.5f, ClockLength - 1.5f, Mathf.Sqrt(R())), size, Mathf.Lerp(190f, 400f, R()), Mathf.Lerp(0.12f, 0.24f, R()));
        }
        // On the last tick, a wash of big ones: the wipe, seen faintly.
        for (int i = 0; i < 55; i++)
            Add(FirstTick + (Ticks - 1) - 0.25f + R() * 0.45f, Mathf.Lerp(110f, 300f, R()), Mathf.Lerp(850f, 1300f, R()), Mathf.Lerp(0.1f, 0.18f, R()));
    }

    void BuildLitter(System.Random random)
    {
        float R() => (float)random.NextDouble();
        var sprites = new List<Sprite>();
        foreach (string name in new[] { "trash_0", "trash_1", "trash_2", "trash_3", "bag_0", "bag_1" })
        {
            Sprite s = Resources.Load<Sprite>("Oceanus/" + name);
            if (s != null) sprites.Add(s);
        }
        if (sprites.Count == 0) return;
        int n = 0;
        for (int tick = 0; tick < Ticks; tick++)
            for (int i = 0; i < 2 + tick / 2; i++, n++)      // more with every year
            {
                Sprite s = sprites[(n * 5 + tick) % sprites.Count];
                float tall = Mathf.Lerp(48f, 92f, R());
                Image image = UIKit.Image("Piece", litterLayer, Color.clear);
                image.sprite = s;
                UIKit.Center(image.rectTransform, new Vector2(tall * s.rect.width / s.rect.height, tall), new Vector2(0f, 700f));
                litter.Add(new Litter
                {
                    rt = image.rectTransform, image = image,
                    born = FirstTick + tick + R() * 0.7f - (tick == 0 ? 0.7f : 0.2f),
                    x = Mathf.Lerp(-880f, 880f, (n * 0.618f + R() * 0.08f) % 1f),   // spread out evenly
                    speed = Mathf.Lerp(190f, 290f, R()), rest = Floor + R() * 34f,
                    spin = Mathf.Lerp(-40f, 40f, R()), tilt = Mathf.Lerp(-70f, 70f, R()), phase = R() * 6.28f,
                });
            }
    }

    IEnumerator Play(float minSeconds)
    {
        float total = ticking != null ? Mathf.Max(minSeconds, ClockLength) : Mathf.Max(3f, minSeconds);
        if (ticking != null)
        {
            ticking.volume = AudioManager.Instance.SfxBaseVolume;
            ticking.Play();
        }
        float t = 0f, waited = 0f;
        while (t < total && waited < total + 2f)
        {
            Draw(t, total);
            yield return null;
            waited += Time.unscaledDeltaTime;
            // Kept in step with the sound, so every jump lands on its tick.
            t = ticking != null && ticking.isPlaying && ticking.time > 0.05f ? ticking.time : t + Time.unscaledDeltaTime;
        }
    }

    void Draw(float t, float total)
    {
        float fade = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / 1.2f, (total - t) / 0.9f));

        float day = 0.3f + t * 0.004f, beat = 0f;
        for (int k = 0; k < Ticks; k++)
        {
            float since = t - (FirstTick + k);
            Image ring = rings[k];
            if (since < 0f) { ring.color = Color.clear; continue; }
            float u = Mathf.Clamp01(since / Mathf.Lerp(0.16f, 0.75f, k / (Ticks - 1f)));
            day += Jump[k] / 720f * (1f - (1f - u) * (1f - u) * (1f - u));
            beat += (0.025f + 0.007f * k) * Mathf.Exp(-since * 10f);
            float spread = Mathf.Clamp01(since / 0.9f);
            ring.rectTransform.localScale = Vector3.one * (1f + (0.25f + 0.1f * k) * Mathf.Sqrt(spread));
            ring.color = new Color(0.62f, 0.76f, 1f, (0.14f + 0.025f * k) * (1f - spread) * fade);
        }
        clock.beat = beat;
        clock.Show(day, fade, "", 0f);

        foreach (Bubble b in bubbles)
        {
            float age = t - b.born;
            float y = -560f + age * b.speed;
            if (age < 0f || y > 600f) { b.image.color = Color.clear; continue; }
            b.rt.anchoredPosition = new Vector2(b.x + Mathf.Sin(age * 2.2f + b.phase) * b.wobble, y);
            b.image.color = new Color(1f, 1f, 1f, b.alpha * Mathf.Clamp01((total - t) / 0.9f));
        }

        foreach (Litter l in litter)
        {
            float age = t - l.born;
            if (age < 0f) { l.image.color = Color.clear; continue; }
            float y = Mathf.Max(l.rest, 470f - age * l.speed);
            float landed = Mathf.Clamp01((l.rest + 90f - y) / 90f);          // settling over the last of the fall
            float sway = Mathf.Sin(Mathf.Min(age, (470f - l.rest) / l.speed) * 1.6f + l.phase) * 28f;
            l.rt.anchoredPosition = new Vector2(l.x + sway, y);
            float turning = Mathf.Min(age, (470f - l.rest) / l.speed) * l.spin;
            l.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(turning, l.tilt, landed));
            l.image.color = new Color(0.34f, 0.44f, 0.7f, 0.6f * Mathf.Clamp01(age * 3f) * Mathf.Clamp01((total - t) / 0.9f));
        }

        float up = Mathf.SmoothStep(0f, 1f, Mathf.Min((t - 1.2f) / 1.2f, (total - t) / 0.9f));
        words.color = new Color(0.62f, 0.72f, 0.9f, up);
    }

    void OnDestroy()
    {
        if (ringSprite != null) Destroy(ringSprite);
        if (ringTexture != null) Destroy(ringTexture);
    }
}
