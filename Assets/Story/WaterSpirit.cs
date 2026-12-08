using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The water spirit in person, for the talks between stages. Her picture is the user's pixel art
// (Resources/WaterSpirit/spirit.bytes, 80 x 79, facing right). She gathers out of drifting pixels, floats beside
// whoever she is talking to, and goes like water: her rows sway, then she turns into rising bubbles that pop.
public class WaterSpirit : MonoBehaviour
{
    const float Px = 4f;                                  // screen pixels (at 1920x1080) per art pixel
    const int PadSide = 24, PadTop = 56, PadBottom = 8;   // room round the art for the pixels to drift in
    const float Gather = 0.9f;                            // seconds to appear
    const float Ripple = 0.5f, Dissolve = 1.5f;           // seconds she wobbles like water, then turns into bubbles
    const float FadeSpan = 0.22f;                         // how much of the dissolve one pixel takes to leave
    const float BubbleChance = 0.011f;                    // of the pixels that leave, the share that becomes a bubble
    const float RippleDepth = 2.2f;                       // art pixels the rows sway at most
    const float Spread = 0.55f;                           // how much later the last pixel leaves than the first
    const float Apart = 430f;                             // how far to the side of the listener

    const int WandFrom = 49;                              // the wand and its orb: the art's pixels from this column on
    const int WandRise = 16;                              // how far up it is raised, in art pixels

    struct Bit { public int x, y; public Color32 colour; public float wait, dx, dy, vwait; public bool wand; }
    int lift;                                             // how far the wand is raised now
    bool vanishing;                                       // wobbling and turning into bubbles
    float ripple, vanish;                                 // how far the rows sway (art pixels), how far the dissolve has got (0..1)
    readonly List<Bit> bits = new List<Bit>();

    Texture2D picture, halo;
    Color32[] pixels;
    RectTransform body;
    RawImage glow;
    Vector2 home;
    float gone = 1f;                                      // 0 whole, 1 not there

    // Beside the listener (on whichever side has room), facing them. Not there yet: call Appear.
    public static WaterSpirit Beside(Transform owner, Transform listener)
    {
        Vector2 size = ScreenSize(owner);
        Camera cam = Camera.main;
        Vector3 at = cam != null && listener != null ? cam.WorldToViewportPoint(listener.position) : new Vector3(0.5f, 0.5f, 0f);
        bool right = at.x < 0.5f;
        float x = (at.x - 0.5f) * size.x + (right ? Apart : -Apart);
        float y = (at.y - 0.5f) * size.y + 50f;
        float room = size.x * 0.5f - 220f;

        // kept above the dialogue box and on screen
        WaterSpirit spirit = At(owner, new Vector2(Mathf.Clamp(x, -room, room), Mathf.Clamp(y, 0f, 200f)), right);
        if (spirit != null && listener != null) spirit.SinkInto(listener.position);
        return spirit;
    }

    // Beside someone who is under the sea, she is under it too: her screen is moved from the top of every screen layer
    // into the world's own sorting, just beneath the water's blue tint, so the same blue (and the depth tint and the
    // distortion over it) lies on her as on the fish and the coral. In the air she stays as she was.
    public void SinkInto(Vector3 listener)
    {
        WaterSurface water = WaterSurface.Active;
        Camera cam = Camera.main;
        Canvas canvas = GetComponent<Canvas>();
        if (water == null || !water.showTint || cam == null || canvas == null || listener.y > water.restY - 0.3f) return;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = Mathf.Max(1f, cam.nearClipPlane + 1f);
        canvas.sortingLayerName = water.tintSortingLayer;
        canvas.sortingOrder = water.tintSortingOrder - 1;
    }

    // Opposite the listener: mirrored about the middle of the screen, at the same height, facing them. Kept clear of the
    // middle (so she is never on top of them) and above the dialogue box.
    public static WaterSpirit Opposite(Transform owner, Transform listener)
    {
        Vector2 size = ScreenSize(owner);
        Camera cam = Camera.main;
        Vector3 at = cam != null && listener != null ? cam.WorldToViewportPoint(listener.position) : new Vector3(0.25f, 0.6f, 0f);
        float offset = (at.x - 0.5f) * size.x;
        float x = Mathf.Clamp(-offset, 300f, size.x * 0.5f - 220f);
        float y = Mathf.Clamp((at.y - 0.5f) * size.y, 0f, 260f);
        return At(owner, new Vector2(x, y), x > 0f);
    }

    // The screen in the spirit canvas's units (1920 x 1080 for a 16:9 screen).
    public static Vector2 ScreenSize(Transform owner)
    {
        Canvas probe = UIKit.NewCanvas("Spirit Measure", 290, owner);
        Canvas.ForceUpdateCanvases();
        Vector2 size = ((RectTransform)probe.transform).rect.size;
        Destroy(probe.gameObject);
        return size.x < 100f || size.y < 100f ? new Vector2(1920f, 1080f) : size;
    }

    // At a spot on the screen (from its middle). faceLeft: the art faces right, so this mirrors it.
    public static WaterSpirit At(Transform owner, Vector2 spot, bool faceLeft)
    {
        TextAsset file = Resources.Load<TextAsset>("WaterSpirit/spirit");
        if (file == null) return null;
        Texture2D art = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        art.LoadImage(file.bytes);

        Canvas canvas = UIKit.NewCanvas("Water Spirit", 290, owner);          // under the dialogue box
        canvas.pixelPerfect = false;
        WaterSpirit spirit = canvas.gameObject.AddComponent<WaterSpirit>();
        spirit.Build(art, faceLeft, spot);
        Destroy(art);
        return spirit;
    }

    void Build(Texture2D art, bool mirror, Vector2 at)
    {
        home = at;
        int w = art.width, h = art.height;
        Color32[] source = art.GetPixels32();                              // rows from the bottom
        var random = new System.Random(7);
        var leaving = new System.Random(11);                               // the order she turns into bubbles in: from the bottom up
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = source[y * w + (mirror ? w - 1 - x : x)];
                if (c.a < 8) continue;
                float noise = (float)random.NextDouble();
                bits.Add(new Bit
                {
                    x = x + PadSide, y = y + PadBottom, colour = c, wand = (mirror ? w - 1 - x : x) >= WandFrom,
                    wait = Spread * (0.7f * (h - 1 - y) / (h - 1f) + 0.3f * noise),   // the top goes first
                    vwait = 0.7f * y / (h - 1f) + 0.3f * (float)leaving.NextDouble(),
                    dx = Mathf.Lerp(-14f, 14f, (float)random.NextDouble()),
                    dy = Mathf.Lerp(18f, PadTop - 2f, (float)random.NextDouble())
                });
            }

        halo = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var soft = new Color32[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                float a = Mathf.Clamp01(1f - d);
                soft[y * 64 + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
            }
        halo.SetPixels32(soft);
        halo.Apply();
        glow = UIKit.Rect("Glow", transform).gameObject.AddComponent<RawImage>();
        glow.texture = halo;
        glow.raycastTarget = false;
        UIKit.Center(glow.rectTransform, new Vector2(620f, 620f), at);

        picture = new Texture2D(w + PadSide * 2, h + PadTop + PadBottom, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        pixels = new Color32[picture.width * picture.height];
        RawImage image = UIKit.Rect("Spirit", transform).gameObject.AddComponent<RawImage>();
        image.texture = picture;
        image.raycastTarget = false;
        body = image.rectTransform;
        UIKit.Center(body, new Vector2(picture.width, picture.height) * Px, at);
        Draw();
    }

    public IEnumerator Appear() => Change(1f, 0f, Gather);

    // She goes like water: her rows begin to sway and her colours run paler, then she lets go of herself from the
    // bottom up as bubbles that rise past what is left of her, wobble, and pop in a few drops. Her own pixels
    // simply fade where each bubble leaves. The bubbles are the game's own pixel bubble (UIKit.BubbleRing).
    public IEnumerator Disintegrate()
    {
        vanishing = true;
        vanish = 0f;
        for (float t = 0f; t < Ripple; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / Ripple);
            ripple = RippleDepth * k;
            Draw();
            yield return null;
        }
        ripple = RippleDepth;
        Sprite ring = UIKit.BubbleRing();
        var pick = new System.Random(23);
        float before = 0f;
        for (float t = 0f; t < Dissolve; t += Time.deltaTime)
        {
            vanish = t / Dissolve;
            gone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, vanish));      // her glow goes out with her
            ripple = RippleDepth * (1f - 0.5f * vanish);
            foreach (Bit b in bits)
            {   // the pixels that let go this frame: a few of them take the shape of a bubble
                float leave = b.vwait * (1f - FadeSpan);
                if (leave <= before || leave > vanish || pick.NextDouble() > BubbleChance) continue;
                float roll = (float)pick.NextDouble();
                float size = roll < 0.6f ? 22f : roll < 0.88f ? 33f : 44f;
                Vector2 at = new Vector2((b.x - picture.width * 0.5f + 0.5f) * Px, (b.y - picture.height * 0.5f) * Px);
                SpiritBubble.Spawn(this, ring, body.anchoredPosition + at, size, pick);
            }
            before = vanish;
            Draw();
            yield return null;
        }
        vanishing = false;
        gone = 1f;
        ripple = 0f;
        Draw();
    }

    IEnumerator Change(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            gone = Mathf.Lerp(from, to, t / seconds);
            Draw();
            yield return null;
        }
        gone = to;
        Draw();
    }

    // A small dip, then the wand goes up and stays there. Just the movement: no spell.
    public IEnumerator RaiseWand()
    {
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            lift = Mathf.RoundToInt(-3f * Mathf.Sin(t / 0.25f * Mathf.PI * 0.5f));
            Draw();
            yield return null;
        }
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.6f, 3f);
            lift = Mathf.RoundToInt(Mathf.Lerp(-3f, WandRise, k));
            Draw();
            yield return null;
        }
        lift = WandRise;
        Draw();
    }

    void Draw()
    {
        System.Array.Clear(pixels, 0, pixels.Length);
        int w = picture.width, h = picture.height;
        var pale = new Color32(205, 236, 255, 255);
        foreach (Bit b in bits)
        {
            if (vanishing)
            {   // water: the rows sway, the colours run pale, and each pixel fades where it left as a bubble
                float leave = Mathf.Clamp01((vanish - b.vwait * (1f - FadeSpan)) / FadeSpan);
                if (leave >= 1f) continue;
                int sway = Mathf.RoundToInt(Mathf.Sin(b.y * 0.45f + Time.time * 13f) * ripple);
                int vx = b.x + sway, vy = b.y + Mathf.RoundToInt(leave * 3f) + (b.wand ? lift : 0);
                if (vx < 0 || vy < 0 || vx >= w || vy >= h) continue;
                Color32 water = Color32.Lerp(b.colour, pale, 0.3f * ripple / RippleDepth + 0.6f * leave);
                water.a = (byte)(b.colour.a * (1f - leave));
                pixels[vy * w + vx] = water;
                continue;
            }
            float u = Mathf.Clamp01((gone - b.wait) / (1f - Spread));
            if (u >= 1f) continue;
            int x = b.x + Mathf.RoundToInt(b.dx * u), y = b.y + Mathf.RoundToInt(b.dy * u * u) + (b.wand ? lift : 0);
            if (x < 0 || y < 0 || x >= w || y >= h) continue;
            Color32 c = Color32.Lerp(b.colour, pale, u);
            c.a = (byte)(b.colour.a * (1f - u));
            pixels[y * w + x] = c;
        }
        picture.SetPixels32(pixels);
        picture.Apply();
    }

    void Update()
    {
        if (body == null) return;
        float bob = Mathf.Sin(Time.time * 2.1f) * 9f;
        body.anchoredPosition = home + new Vector2(0f, bob);
        glow.rectTransform.anchoredPosition = home + new Vector2(0f, bob);
        glow.color = new Color(0.4f, 0.72f, 1f, (0.26f + 0.05f * Mathf.Sin(Time.time * 3.3f)) * (1f - gone));
    }

    void OnDestroy()
    {
        if (picture != null) Destroy(picture);
        if (halo != null) Destroy(halo);
    }
}

// A talk between stages, read from Resources/Dialogue/<name>.txt: the main character ("MC") and the water spirit
// ("Spirit", who appears with their first line; "@disintegrate" sends them away). SKIP ends the whole talk.
public static class StoryTalk
{
    // sceneSides: for a scene composed with the listener on the left. The spirit appears on the right, and the main
    // character's name plate is on the left and the spirit's on the right.
    // mirror: the spirit takes the spot opposite the listener, the same height and the same distance from the middle of the
    // screen on the other side, facing them (the bird talk). The plates go the same way as for sceneSides.
    public static IEnumerator Run(MonoBehaviour host, string name, Transform listener, bool sceneSides = false, bool mirror = false)
    {
        DialogueScript script = DialogueScript.Load(name);
        if (script == null) yield break;
        DialogueUI box = DialogueUI.Create(host.transform);
        box.mainOnLeft = sceneSides || mirror;
        WaterSpirit spirit = null;
        bool done = false, skipped = false;
        // Inside a cutscene that has its own SKIP (CutsceneRun), that one covers the talk too: it flicks past.
        SkipButton skip = CutsceneRun.Current != null ? null : SkipButton.Create(host.transform, () => skipped = true, 1f);

        IEnumerator Play()
        {
            for (int index = 0; index < script.steps.Count; index++)
            {
                DialogueScript.Step step = script.steps[index];
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "disintegrate" && spirit != null)
                {
                    box.Hide();
                    yield return spirit.Disintegrate();
                    yield return new WaitForSeconds(0.25f);
                }
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "sound") AudioManager.Sfx(step.text.Trim(), 0.9f, 0f);   // as the next line starts
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "achievement") Catalog.Discover(step.text.Trim());   // the catalog page + achievement toast, as the next line starts
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "wait")        // @wait 2.5: the box is put away for a moment
                {
                    box.Hide();
                    float seconds;
                    if (!float.TryParse(step.text.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds)) seconds = 1f;
                    yield return new WaitForSeconds(seconds);
                }
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "yell") box.Doubled = true;   // the next line's voice is doubled
                if (step.kind != DialogueScript.Kind.Line) continue;
                // "@soundend name" right after a line: the sound comes as that line has been said in full, not when the player presses on.
                if (index + 1 < script.steps.Count && script.steps[index + 1].kind == DialogueScript.Kind.Command && script.steps[index + 1].speaker == "soundend")
                {
                    string cue = script.steps[index + 1].text.Trim();
                    box.Typed = () => AudioManager.Sfx(cue, 1f, 0f);
                }
                bool mc = step.speaker == "MC";
                if (!mc && spirit == null)
                {
                    box.Hide();
                    spirit = mirror ? WaterSpirit.Opposite(host.transform, listener)
                        : sceneSides
                        ? WaterSpirit.At(host.transform, new Vector2(0.22f * WaterSpirit.ScreenSize(host.transform).x, -20f), true)
                        : WaterSpirit.Beside(host.transform, listener);
                    if (spirit != null) yield return spirit.Appear();
                }
                yield return box.Say(mc ? PlayerName.Plate : step.speaker, step.text, mc ? "mc" : step.speaker.ToLowerInvariant());
            }
            done = true;
        }

        box.StartCoroutine(Play());                      // on the box, so skipping can drop it all with the box
        while (!done && !skipped) yield return null;
        if (skip != null) skip.Remove();
        Object.Destroy(box.gameObject);
        if (spirit != null) Object.Destroy(spirit.gameObject);
        // The press that closed the last box (or skipped) is not a dash or a dive.
        do yield return null;
        while ((Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
               (Mouse.current != null && Mouse.current.leftButton.isPressed));
    }
}

// One bubble of the spirit's going. It forms, rises with a sway (the bigger ones faster), and pops into a few
// tiny bubbles that fly apart and fade. It runs itself and lives under the spirit, so it goes with her.
class SpiritBubble : MonoBehaviour
{
    static readonly Color Water = new Color(0.62f, 0.86f, 1f, 0.9f);
    const float Forms = 0.15f, Pops = 0.1f;

    RectTransform rt;
    Image image;
    Sprite ring;
    Vector2 from, velocity;
    float size, rise, sway, swayRate, phase, life, age;
    bool drop;

    public static void Spawn(WaterSpirit owner, Sprite ring, Vector2 at, float size, System.Random r)
    {
        SpiritBubble b = Make(owner.transform, ring, at, size);
        b.rise = Mathf.Lerp(80f, 170f, (float)r.NextDouble()) * (0.8f + size / 110f);
        b.sway = Mathf.Lerp(8f, 24f, (float)r.NextDouble());
        b.swayRate = Mathf.Lerp(2.5f, 4.5f, (float)r.NextDouble());
        b.phase = (float)r.NextDouble() * Mathf.PI * 2f;
        b.life = Mathf.Lerp(0.9f, 2.1f, (float)r.NextDouble());
    }

    static SpiritBubble Make(Transform parent, Sprite ring, Vector2 at, float size)
    {
        Image image = UIKit.Image("Spirit Bubble", parent, Water);
        image.sprite = ring;
        UIKit.Center(image.rectTransform, new Vector2(size, size), at);
        SpiritBubble b = image.gameObject.AddComponent<SpiritBubble>();
        b.image = image; b.rt = image.rectTransform; b.ring = ring; b.from = at; b.size = size;
        return b;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (drop)
        {   // a drop of the pop: flies out, slows, fades
            rt.anchoredPosition += velocity * Time.deltaTime;
            velocity *= Mathf.Max(0f, 1f - 3f * Time.deltaTime);
            image.color = new Color(Water.r, Water.g, Water.b, Water.a * (1f - age / life));
            if (age >= life) Destroy(gameObject);
            return;
        }
        if (age < life)
        {
            float formed = Mathf.Lerp(0.4f, 1f, Mathf.Min(1f, age / Forms));
            rt.anchoredPosition = from + new Vector2(Mathf.Sin(age * swayRate + phase) * sway, rise * age * (1f + 0.3f * age));
            rt.localScale = Vector3.one * formed * (1f + 0.04f * Mathf.Sin(age * 9f + phase));    // it quivers as it rises
            return;
        }
        float k = (age - life) / Pops;
        rt.localScale = Vector3.one * (1f + 0.35f * k);
        image.color = new Color(Water.r, Water.g, Water.b, Water.a * (1f - k));
        if (k < 1f) return;
        AudioManager.Sfx("fish_bump_bubble", 0.15f, 0.2f, 0.12f);
        for (int i = 0; i < 4; i++)
        {
            SpiritBubble d = Make(transform.parent, ring, rt.anchoredPosition, 11f);
            float a = (i + Random.value * 0.6f) * Mathf.PI * 0.5f;
            d.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(90f, 170f);
            d.drop = true;
            d.life = 0.35f;
        }
        Destroy(gameObject);
    }
}
