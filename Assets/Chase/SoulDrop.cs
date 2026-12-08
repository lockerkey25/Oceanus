using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// How the story reaches the sea, once the intro's bubble wipe clears: a soul gathers in the air, golden and shaped
// like a fish (the turtle's glow and orange outline), drops through the surface, sinks, and the glow lets go of him
// until he is simply a fish. One sound (SFX/soul_drop) runs the whole way: the water takes him on its swell and the
// last of the gold goes as it dies away.
//   Create : he is held out of sight above the water and the camera looks up at the surface.
//   Play   : the drop.
//   End    : everything where it belongs. Also what SKIP calls, at any moment.
public class SoulDrop : MonoBehaviour
{
    // Seconds from the start of the sound.
    const float PlungeAt = 0.75f;      // the soul has gathered, and falls
    const float HitAt = 1.25f;         // into the water (the sound's loudest moment)
    const float DeepAt = 2.35f;        // the bottom of its sink
    const float SettledAt = 3.0f;      // back up to where it rests
    const float FreeAt = 3.6f;         // the glow is gone: he is the fish
    const float Done = 3.95f;
    const float Volume = 0.32f;
    const float Hover = 0.95f;         // how far above the surface the soul gathers

    static readonly Color Gold = new Color(1f, 0.82f, 0.38f);
    static readonly Color Rim = new Color(1f, 0.74f, 0.2f);          // the turtle's outline
    static readonly Vector2[] RimDirs =
    {
        new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.7071f, -0.7071f),
    };

    class Mote { public SpriteRenderer r; public Vector2 from, velocity; public float born, life, size; public bool inward; }
    class Bubble { public SpriteRenderer r; public float born, life, size, rise, phase; }
    class Burst { public RectTransform rt; public Image image; public float x, speed, life, phase; }

    PlayerMovement_chase player;
    ChaseCamera view;
    SpriteRenderer body;
    System.Func<Vector2, Vector2> keptConstraint;
    Vector2 rest, hover, at, restFocus, skyFocus;
    float surface, barHeight;

    SpriteRenderer halo, fill;
    readonly SpriteRenderer[] rim = new SpriteRenderer[8];
    Material plain, flat;
    float glow, gold;                   // the halo and outline; the golden skin over the fish
    readonly List<Mote> motes = new List<Mote>();
    readonly List<Bubble> bubbles = new List<Bubble>();
    readonly List<Burst> burst = new List<Burst>();
    Canvas canvas;
    RectTransform frame;
    Image flash;
    AudioSource sound;
    float clock, flashAt = -1f, trailIn;
    bool over;

    // restFocus: where the close-up looks once he is down. Call after the fish has its resting spot.
    public static SoulDrop Create(PlayerMovement_chase player, ChaseCamera view, Vector2 restFocus, float surfaceY, float barHeight)
    {
        SpriteRenderer body = player != null ? player.GetComponentInChildren<SpriteRenderer>() : null;
        if (body == null || view == null) return null;
        SoulDrop drop = new GameObject("Soul Drop").AddComponent<SoulDrop>();
        drop.player = player;
        drop.view = view;
        drop.body = body;
        drop.barHeight = barHeight;
        drop.surface = surfaceY;
        drop.rest = player.transform.position;
        drop.hover = new Vector2(drop.rest.x - 0.15f, surfaceY + Hover);
        drop.restFocus = restFocus;
        drop.skyFocus = new Vector2(restFocus.x, surfaceY - 0.35f);
        drop.at = drop.hover;

        // Held in the air (the net's hook pins it and stills its momentum), and not kept below the top of the screen.
        drop.keptConstraint = player.constrainPosition;
        player.constrainPosition = null;
        player.heldInNet = p => drop.at;
        player.transform.position = new Vector3(drop.at.x, drop.at.y, player.transform.position.z);
        body.enabled = false;

        view.focusPoint = drop.skyFocus;
        return drop;
    }

    // ------------------------------------------------------------------ the drop

    public IEnumerator Play()
    {
        yield return null;         // with no bubble wipe to wait for, this is called before the fish's own Start
        if (over) yield break;
        BuildGlow();
        BuildCanvas();
        AudioClip clip = Resources.Load<AudioClip>("SFX/soul_drop");
        if (clip != null && AudioManager.Instance != null)
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.clip = clip;
            sound.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
            sound.volume = Volume * AudioManager.Instance.SfxBaseVolume;
            sound.Play();
        }
        Gather();

        bool hit = false, freed = false;
        while (clock < Done && !over)
        {
            clock += Time.deltaTime;
            float t = clock;
            body.enabled = true;

            Vector2 stretch = Vector2.one;
            float tilt = 0f, size = 1f;
            if (t < PlungeAt)
            {
                float k = Mathf.Clamp01(t / (PlungeAt - 0.2f));
                size = EaseOutBack(k);
                // A small lift before the fall.
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlungeAt - 0.25f, PlungeAt, t));
                at = hover + new Vector2(0f, Mathf.Sin(t * 7f) * 0.03f + lift * 0.14f);
                tilt = lift * 12f;
            }
            else if (t < HitAt)
            {
                float k = Mathf.InverseLerp(PlungeAt, HitAt, t);
                Vector2 top = hover + new Vector2(0f, 0.14f);
                at = new Vector2(Mathf.Lerp(hover.x, rest.x, k * 0.4f), Mathf.Lerp(top.y, surface - 0.05f, k * k));
                tilt = Mathf.Lerp(12f, -72f, Mathf.SmoothStep(0f, 1f, k * 1.6f));
                stretch = new Vector2(1f + 0.28f * k, 1f - 0.18f * k);
            }
            else
            {
                if (!hit) { hit = true; Splash(); }
                if (t < DeepAt)
                {
                    float k = Mathf.InverseLerp(HitAt, DeepAt, t);
                    float ease = 1f - Mathf.Pow(1f - k, 3f);                      // fast in, the water slows him
                    at = new Vector2(Mathf.Lerp(Mathf.Lerp(hover.x, rest.x, 0.4f), rest.x, ease), Mathf.Lerp(surface - 0.05f, rest.y - 0.28f, ease));
                    tilt = Mathf.Lerp(-72f, 9f, Mathf.SmoothStep(0f, 1f, k * 1.15f));
                }
                else
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DeepAt, SettledAt, t));
                    at = new Vector2(rest.x, Mathf.Lerp(rest.y - 0.28f, rest.y, k));
                    tilt = Mathf.Lerp(9f, 0f, k);
                }
                float since = t - HitAt;
                float wobble = Mathf.Exp(-since * 6f) * Mathf.Cos(since * 17f);   // squashed by the water, then rings out
                stretch = new Vector2(1f - 0.26f * wobble, 1f + 0.24f * wobble);
            }

            // The soul lets go: first the golden skin, then the light around it.
            gold = 0.94f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.9f, 3.2f, t)));
            glow = Mathf.Clamp01(t / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.4f, FreeAt, t)));
            if (!freed && t >= FreeAt) { freed = true; LetGo(); }
            if (freed) size *= 1f + 0.16f * Mathf.Exp(-(t - FreeAt) * 11f);       // a little pop: himself

            Pose(size, stretch, tilt);
            float down = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HitAt + 0.1f, DeepAt + 0.45f, t));
            view.focusPoint = Vector2.Lerp(skyFocus, restFocus, down);

            if (sound != null && AudioManager.Instance != null) sound.volume = Volume * AudioManager.Instance.SfxBaseVolume;
            yield return null;
        }
        End();
    }

    // The player's own update has just set its position and scale: shape it after that.
    void Pose(float size, Vector2 stretch, float tilt)
    {
        Transform fish = player.transform;
        fish.position = new Vector3(at.x, at.y, fish.position.z);
        fish.rotation = Quaternion.Euler(0f, 0f, tilt);
        float scale = Mathf.Abs(fish.localScale.y);
        if (restScale <= 0f) restScale = scale;
        float facing = Mathf.Sign(fish.localScale.x);
        fish.localScale = new Vector3(facing * restScale * size * stretch.x, restScale * size * stretch.y, 1f);
    }
    float restScale;

    void Splash()
    {
        view.Shake(0.22f, 0.45f);
        AudioManager.Sfx("splash_in", 0.4f, 0.03f);
        WaterSurface water = WaterSurface.Active;
        if (water != null)
        {
            water.Splash(at.x - 0.9f, -2.2f, 0.7f);
            water.Splash(at.x + 0.9f, -2.0f, 0.7f);
            water.Splash(at.x, -3f, 0.9f);
            WaterSurface.RaiseCrossed(new Vector2(at.x, surface), new Vector2(0f, -6f), player.Radius * 1.8f, true, true);   // spray
        }
        flashAt = clock;
        RiseBurst(34);
        for (int i = 0; i < 26; i++) AddBubble(new Vector2(at.x + Random.Range(-0.45f, 0.45f), surface - Random.Range(0.1f, 0.7f)), Random.Range(0.05f, 0.15f));
        for (int i = 0; i < 16; i++)
        {
            float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            AddMote(new Vector2(at.x, surface), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(1.2f, 2.8f), Random.Range(0.4f, 0.75f), false);
        }
    }

    // Light drawing in to make the soul.
    void Gather()
    {
        for (int i = 0; i < 18; i++)
        {
            float angle = i / 18f * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            Vector2 from = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.7f, 1.25f);
            AddMote(from, Vector2.zero, Random.Range(0.35f, 0.55f), true);
            motes[motes.Count - 1].born = Random.Range(0f, 0.28f);
        }
    }

    // The last of the soul drifts off him.
    void LetGo()
    {
        for (int i = 0; i < 12; i++)
        {
            float angle = i / 12f * Mathf.PI * 2f;
            AddMote(at, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f + 0.35f) * Random.Range(0.7f, 1.2f), Random.Range(0.45f, 0.8f), false);
        }
    }

    // ------------------------------------------------------------------ the glow and the bits

    void BuildGlow()
    {
        Shader sprites = Shader.Find("Sprites/Default");
        if (sprites != null) plain = new Material(sprites);
        Shader solid = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        if (solid != null) flat = new Material(solid);

        halo = Part("Soul Halo", -6, plain);
        halo.sprite = Spirit.HaloSprite();
        for (int i = 0; i < rim.Length; i++) rim[i] = Part("Soul Outline", -1, flat);
        fill = Part("Soul Gold", 1, flat);
    }

    SpriteRenderer Part(string name, int order, Material material)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(body.transform, false);
        if (material != null) r.sharedMaterial = material;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder + order;
        r.color = Color.clear;
        return r;
    }

    void AddMote(Vector2 from, Vector2 velocity, float life, bool inward)
    {
        SpriteRenderer r = new GameObject("Soul Mote").AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = Spirit.HaloSprite();
        if (plain != null) r.sharedMaterial = plain;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder + 3;
        r.color = Color.clear;
        motes.Add(new Mote { r = r, from = from, velocity = velocity, born = clock, life = life, size = Random.Range(0.05f, 0.1f), inward = inward });
    }

    void AddBubble(Vector2 where, float size)
    {
        SpriteRenderer r = new GameObject("Drop Bubble").AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = BubbleWipe.MakeBubbleSprite();                 // one unit across
        if (plain != null) r.sharedMaterial = bubbleSkin != null ? bubbleSkin : bubbleSkin = new Material(plain);
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder + 2;
        r.transform.position = where;
        r.transform.localScale = Vector3.one * size;
        bubbles.Add(new Bubble { r = r, born = clock, life = Random.Range(0.8f, 1.6f), size = size, rise = Random.Range(0.35f, 0.95f), phase = Random.value * 6.28f });
    }
    Material bubbleSkin;      // its own: one material can't be shared by two textures here

    // Over the picture, between the bars: the flash and the rush of big bubbles, as at the start of the Reef.
    void BuildCanvas()
    {
        canvas = UIKit.NewCanvas("Soul Drop Canvas", 280, transform);      // under the dialogue box
        canvas.pixelPerfect = false;
        frame = UIKit.Rect("Frame", canvas.transform);
        frame.gameObject.AddComponent<RectMask2D>();
        UIKit.Stretch(frame);
        frame.offsetMin = new Vector2(0f, barHeight);
        frame.offsetMax = new Vector2(0f, -barHeight);
        flash = UIKit.Image("Flash", frame, Color.clear);
        UIKit.Stretch(flash.rectTransform);
    }

    void RiseBurst(int count)
    {
        if (frame == null) return;
        Sprite sprite = BubbleWipe.MakeBubbleSprite();
        for (int i = 0; i < count; i++)
        {
            Image image = UIKit.Image("Bit", frame, new Color(1f, 1f, 1f, 0.9f));
            image.sprite = sprite;
            RectTransform rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            float size = Random.Range(18f, 70f);
            rt.sizeDelta = new Vector2(size, size);
            float x = Random.Range(-900f, 900f);
            rt.anchoredPosition = new Vector2(x, -40f - Random.Range(0f, 120f));
            rt.SetSiblingIndex(0);                                     // under the flash
            burst.Add(new Burst { rt = rt, image = image, x = x, speed = Random.Range(500f, 1100f) * (1.4f - size / 100f), life = Random.Range(1.4f, 2.4f), phase = Random.value * 6.28f });
        }
    }

    // After the fish and its animation have settled for this frame.
    void LateUpdate()
    {
        if (over || body == null) return;
        float dt = Time.deltaTime;

        if (halo != null)
        {
            float pulse = Mathf.Sin(clock * 2.4f);
            Vector3 s = body.transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(s.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(s.y));
            float width = body.sprite != null ? body.sprite.bounds.size.x * sx : 1f;
            float swell = 1.05f + 0.06f * pulse + 0.55f * Mathf.Exp(-Mathf.Abs(clock - HitAt) * 5f);     // flares as it hits
            // Round and its own size whatever the body is doing.
            halo.transform.localScale = new Vector3(width / 2f * swell / sx, width / 2f * swell / sy, 1f);
            halo.color = new Color(Gold.r, Gold.g, Gold.b, (0.62f + 0.1f * pulse) * glow);

            Camera cam = view.Cam;
            float per = cam != null ? 2f * cam.orthographicSize / Mathf.Max(1, Screen.height) : 0.01f;
            for (int i = 0; i < rim.Length; i++)
            {
                SpriteRenderer r = rim[i];
                r.sprite = body.sprite; r.flipX = body.flipX; r.flipY = body.flipY;
                r.transform.localPosition = new Vector3(RimDirs[i].x * per * 2f / sx, RimDirs[i].y * per * 2f / sy, 0f);
                r.color = new Color(Rim.r, Rim.g, Rim.b, glow);
            }
            fill.sprite = body.sprite; fill.flipX = body.flipX; fill.flipY = body.flipY;
            fill.color = new Color(1f, 0.86f, 0.46f, gold * Mathf.Clamp01(clock / 0.2f));
        }

        foreach (Mote m in motes)
        {
            float k = (clock - m.born) / m.life;
            if (k < 0f || k >= 1f) { m.r.color = Color.clear; continue; }
            Vector2 where = m.inward ? at + m.from * (1f - k * k)
                                     : m.from + m.velocity * (clock - m.born) * (1f - 0.35f * k);
            m.r.transform.position = where;
            m.r.transform.localScale = Vector3.one * m.size * (m.inward ? 0.6f + 0.6f * k : 1.2f - 0.7f * k);
            m.r.color = new Color(1f, 0.86f, 0.45f, m.inward ? Mathf.Clamp01(k * 3f) : 1f - k * k);
        }

        // A trail of bubbles while he sinks fast.
        if (clock > HitAt && clock < DeepAt - 0.3f)
        {
            trailIn -= dt;
            if (trailIn <= 0f)
            {
                trailIn = 0.045f;
                AddBubble(at + new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(0.02f, 0.2f)), Random.Range(0.035f, 0.09f));
            }
        }
        foreach (Bubble b in bubbles)
        {
            float k = (clock - b.born) / b.life;
            if (k >= 1f || b.r.transform.position.y > surface - 0.06f) { b.r.enabled = false; continue; }
            Vector3 p = b.r.transform.position;
            p.y += b.rise * dt;
            p.x += Mathf.Sin(clock * 6f + b.phase) * 0.12f * dt;
            b.r.transform.position = p;
            b.r.color = new Color(1f, 1f, 1f, 0.7f * (1f - k * k));
        }

        if (flash != null && flashAt >= 0f)
            flash.color = new Color(1f, 1f, 1f, 0.32f * Mathf.Clamp01(1f - (clock - flashAt) / 0.3f));
        foreach (Burst b in burst)
        {
            float age = clock - flashAt;
            Vector2 p = b.rt.anchoredPosition;
            p.y += b.speed * dt;
            p.x = b.x + Mathf.Sin(age * 5f + b.phase) * 18f;
            b.rt.anchoredPosition = p;
            b.image.color = new Color(1f, 1f, 1f, 0.9f * Mathf.Clamp01((b.life - age) / 0.6f));
        }
    }

    // ------------------------------------------------------------------ after

    public void End()
    {
        if (over) return;
        over = true;
        if (player != null)
        {
            player.heldInNet = null;
            player.constrainPosition = keptConstraint;
            Transform fish = player.transform;
            player.Place(rest);
            fish.rotation = Quaternion.identity;
            if (restScale > 0f) fish.localScale = new Vector3(Mathf.Sign(fish.localScale.x) * restScale, restScale, 1f);
        }
        if (body != null) body.enabled = true;
        if (halo != null) Destroy(halo.gameObject);
        if (fill != null) Destroy(fill.gameObject);
        foreach (SpriteRenderer r in rim) if (r != null) Destroy(r.gameObject);
        Destroy(gameObject);                                           // motes, bubbles, the canvas and the sound
    }

    static float EaseOutBack(float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        float u = t - 1f;
        return 1f + 2.9f * u * u * u + 1.9f * u * u;
    }

    void OnDestroy()
    {
        if (plain != null) Destroy(plain);
        if (flat != null) Destroy(flat);
        if (bubbleSkin != null) Destroy(bubbleSkin);
    }
}
