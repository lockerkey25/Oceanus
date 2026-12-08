using UnityEngine;
using UnityEngine.UI;

// The animal of a stage, as drawn in the health gauge (TideGauge), for the stage select.
//   Chosen : beats "lub-dub" like in the gauge (squash and stretch, a glow); moving onto it splashes a few drops.
//   Idle   : breathes and bobs a little.
//   Locked : washed out and still, on the gauge's heart gone dim. (Open stages have no heart: the user's choice.)
//   Cleared: blue glints twinkle round it.
public class StageBadge : MonoBehaviour
{
    const int Size = TideGauge.HeartSize;
    const float Pixel = 5f;                  // screen (reference) pixels per drawing pixel

    class Spark
    {
        public RectTransform r;
        public Image image;
        public Vector2 at, velocity;
        public float age = 10f, life = 1f, size;
        public Color color;
    }

    RawImage heart, glow;
    Texture2D picture;
    readonly Spark[] sparks = new Spark[30];
    const int Glints = 2;
    readonly Image[] glints = new Image[Glints * 2];   // plus signs, two bars each
    int nextSpark;
    char[][] animal;
    bool unlocked, cleared, chosen;
    float chosenAt = -10f, hitAt = -10f, beat, sinceBeat = 10f, sinceSecond = 10f, phase;
    int lastStep = -1;

    static Texture2D glowPicture;

    // sea colours for the particles: they sit on white, on the blue of a chosen box and on the navy panel
    static readonly Color Foam = new Color(0.82f, 0.96f, 1f), Shallow = new Color(0.45f, 0.86f, 1f),
                          Wave = new Color(0.20f, 0.62f, 1f), Sea = new Color(0.14f, 0.42f, 0.92f);

    public static StageBadge Create(Transform parent, string stage, Vector2 position)
    {
        RectTransform rt = UIKit.Rect("Badge", parent);
        UIKit.Center(rt, Vector2.one * Size * Pixel, position);
        StageBadge b = rt.gameObject.AddComponent<StageBadge>();
        b.Build(stage);
        return b;
    }

    void Build(string stage)
    {
        animal = TideGauge.StageAnimal(stage);
        phase = (stage.Length * 0.37f) % 1f;
        picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        glow = Layer("Glow", GlowPicture(), 150f);
        heart = Layer("Heart", picture, Size * Pixel);
        for (int i = 0; i < sparks.Length; i++)
        {
            Image image = UIKit.Image("Drop", transform, Color.clear);
            sparks[i] = new Spark { image = image, r = image.rectTransform };
            UIKit.Center(sparks[i].r, Vector2.one * Pixel, Vector2.zero);
        }
        for (int i = 0; i < glints.Length; i++)
        {
            glints[i] = UIKit.Image("Glint", transform, Color.clear);
            UIKit.Center(glints[i].rectTransform, Vector2.zero, Vector2.zero);
        }
    }

    RawImage Layer(string name, Texture texture, float size)
    {
        RectTransform rt = UIKit.Rect(name, transform);
        UIKit.Center(rt, Vector2.one * size, Vector2.zero);
        RawImage image = rt.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    public bool noGlow;                    // the records screen: just the animal

    public void Show(bool isUnlocked, bool isCleared)
    {
        unlocked = isUnlocked; cleared = isCleared; chosen = false;
        beat = 0f; lastStep = -1; sinceBeat = sinceSecond = 10f; chosenAt = hitAt = -10f;
        foreach (Spark s in sparks) { s.age = 10f; s.image.color = Color.clear; }
        var px = new Color32[Size * Size];
        TideGauge.PaintHeart(px, animal, unlocked ? new Color(1f, 0.38f, 0.56f) : new Color(0.24f, 0.24f, 0.45f), !unlocked, !unlocked);   // only a locked stage keeps the (dim) heart
        picture.SetPixels32(px);
        picture.Apply();
    }

    // lively: you moved onto it (a small pop and splash). Not lively: it was already chosen as the screen opened.
    public void Select(bool on, bool lively)
    {
        if (on == chosen) return;
        chosen = on;
        if (!on || !unlocked) return;
        if (!lively) { beat = 0.5f; lastStep = 1; return; }     // the first beat comes after a moment
        chosenAt = Time.unscaledTime;
        beat = 0f; lastStep = -1;          // starts on a beat
        Burst(5);
    }

    // Drops fly out of the heart (and it takes a big thump).
    public void Burst(int count)
    {
        hitAt = Time.unscaledTime;
        count = Mathf.CeilToInt(count * 0.35f);          // only a few, small and faint (the twinkles do the shining)
        for (int i = 0; i < count; i++)
        {
            Spark s = sparks[nextSpark];
            nextSpark = (nextSpark + 1) % sparks.Length;
            float a = (i + Random.value * 0.6f) / count * Mathf.PI * 2f;
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            s.at = way * 38f;
            s.velocity = way * Random.Range(90f, 190f) + Vector2.up * 40f;
            s.size = Pixel * (i % 3 == 0 ? 1f : 0.8f);
            s.life = Random.Range(0.35f, 0.65f);
            s.age = 0f;
            s.color = i % 3 == 0 ? Foam : i % 3 == 1 ? Wave : Shallow;
        }
    }

    static float Thump(float t) => t < 0f || t > 0.35f ? 0f : Mathf.Sin(Mathf.Min(1f, t / 0.07f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 0.07f) * 13f);

    void Update()
    {
        float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool beating = chosen && unlocked;
        sinceBeat += dt; sinceSecond += dt;
        if (beating)
        {
            beat += dt * 1.05f;
            int step = Mathf.FloorToInt(beat) * 2 + (Mathf.Repeat(beat, 1f) >= 0.22f ? 1 : 0);
            if (step != lastStep)
            {
                lastStep = step;
                if (step % 2 == 0) sinceBeat = 0f; else sinceSecond = 0f;
            }
        }
        float kick = Mathf.Min(1.2f, Thump(sinceBeat) + 0.65f * Thump(sinceSecond));

        float since = now - chosenAt, hit = now - hitAt;
        float pop = since < 1f ? Mathf.Exp(-since * 8f) * Mathf.Sin(since * 24f) * 0.15f : 0f;
        float big = hit < 0.5f ? Mathf.Exp(-hit * 9f) * 0.2f : 0f;
        float breathe = unlocked && !chosen ? Mathf.Sin((now * 0.45f + phase) * Mathf.PI * 2f) * 0.025f : 0f;
        float size = (beating ? 1.08f : unlocked ? 1f : 0.8f) + 0.2f * kick + pop + big + breathe;
        float wobble = beating ? Mathf.Sin(sinceBeat * 34f) * Mathf.Exp(-sinceBeat * 9f) * 0.09f : 0f;
        float bob = unlocked ? Mathf.Sin((now * 0.6f + phase) * Mathf.PI * 2f) * (chosen ? 4f : 2f) : 0f;
        RectTransform h = heart.rectTransform;
        h.anchoredPosition = new Vector2(0f, bob);
        h.localScale = new Vector3(size * (1f + wobble), size * (1f - wobble), 1f);
        h.localRotation = Quaternion.Euler(0f, 0f, beating && since < 0.8f ? Mathf.Sin(since * 28f) * 6f * Mathf.Exp(-since * 6f) : 0f);
        heart.color = unlocked ? Color.white : new Color(0.82f, 0.84f, 0.92f, 0.85f);

        glow.color = new Color(0.55f, 0.86f, 1f, beating && !noGlow ? 0.3f + 0.45f * kick : 0f);
        glow.rectTransform.anchoredPosition = h.anchoredPosition;

        foreach (Spark s in sparks)
        {
            if (s.age >= s.life) { s.image.color = Color.clear; continue; }
            s.age += dt;
            s.velocity.y -= 520f * dt;
            s.at += s.velocity * dt;
            Color c = s.color; c.a = 0.45f * Mathf.Clamp01((s.life - s.age) / (s.life * 0.4f));
            s.image.color = c;
            s.r.anchoredPosition = s.at;
            s.r.sizeDelta = Vector2.one * s.size;
        }

        // Cleared: blue glints (light on a chosen box, deeper on a white one), one after another, at changing spots round the heart.
        for (int i = 0; i < Glints; i++)
        {
            float u = now * 0.7f + i / (float)Glints + phase;
            float life = Mathf.Repeat(u, 1f);
            float shine = cleared ? Mathf.Sin(Mathf.Clamp01(life * 1.8f) * Mathf.PI) : 0f;
            float a = (Mathf.Floor(u) * 2.4f + i * 2.1f);
            Vector2 at = new Vector2(Mathf.Cos(a) * 62f, Mathf.Sin(a) * 34f + 6f);
            for (int k = 0; k < 2; k++)
            {
                Image g = glints[i * 2 + k];
                Color tint = chosen ? (i == 1 ? Shallow : Foam) : (i == 1 ? Sea : Wave);
                g.color = new Color(tint.r, tint.g, tint.b, shine);
                g.rectTransform.anchoredPosition = at;
                float arm = Pixel * 3f * shine;
                g.rectTransform.sizeDelta = k == 0 ? new Vector2(arm, Pixel * 0.8f) : new Vector2(Pixel * 0.8f, arm);
            }
        }
    }

    void OnDestroy() { if (picture != null) Destroy(picture); }

    static Texture2D GlowPicture()
    {
        if (glowPicture != null) return glowPicture;
        const int n = 48;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * n * 0.5f) / (n * 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, d)))));
            }
        glowPicture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        glowPicture.SetPixels32(px); glowPicture.Apply();
        return glowPicture;
    }

}
