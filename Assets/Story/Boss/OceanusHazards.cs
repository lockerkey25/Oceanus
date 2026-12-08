using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// What Oceanus throws at the turtle while it works on her hair:
//   - Bubbles drift after it. Caught inside one, it floats away until SPACE is mashed to pop it
//     (dashing into a bubble pops it first).
//   - Lionfish swim at it from the sides.
//   - Later, a shark: an arrow warns of the line it will charge along.
//   - Every knot freed whips that strand of hair across the screen, from the side it hung on.
public class OceanusHazards : MonoBehaviour
{
    [Header("Bubbles")]
    public Vector2 bubbleEvery = new Vector2(4.5f, 7.5f);
    public float bubbleSpeed = 1.15f;
    public int bubblePresses = 8;
    [Header("Animals")]
    [Tooltip("Seconds between lionfish: at the start, and with every knot freed.")]
    public Vector2 fishEvery = new Vector2(4.6f, 2.2f);
    public float fishSpeed = 3.3f;
    public float fishDamage = 15f;
    [Tooltip("The shark joins once this share of the knots is free.")]
    [Range(0f, 1f)] public float sharkFrom = 0.34f;
    public float sharkEvery = 9f;
    public float sharkDamage = 25f;
    [Header("Hair sweeps")]
    public float sweepWarning = 1.15f;
    public float sweepTime = 1.5f;
    public float sweepDamage = 20f;
    public Color hairColor = new Color(0.6f, 0.77f, 1f, 1f);
    public Color hairEdge = new Color(0.09f, 0.29f, 0.61f, 1f);        // the same line colour as her drawn hair
    public Color warningColor = new Color(0.85f, 0.45f, 1f, 1f);

    TurtleController turtle;
    public bool Running { get; private set; }
    public float Progress { get; set; }          // share of knots freed: how angry she is
    public float Overtime { get; set; }          // Endless, past full anger: attacks come that much oftener

    class Bubble { public Transform t; public SpriteRenderer r; public Vector2 velocity; public float age; }
    class Animal { public Transform t; public SpriteRenderer r; public Sprite[] frames; public Vector2 velocity; public float damage, radius, wave, age; }
    readonly List<Bubble> bubbles = new List<Bubble>();
    readonly List<Animal> animals = new List<Animal>();
    readonly List<GameObject> effects = new List<GameObject>();
    Bubble holding;
    float struggle, lastPress;
    float nextBubble, nextFish, nextShark;
    Sprite bubbleSprite, dot;
    Sprite[] lionfish, tuna, shark;

    // All eased for a player who keeps dying (BossAssist).
    float BubbleSpeed => bubbleSpeed * BossAssist.Ease(BossAssist.pace) * K;
    // The stage's scale (OceanusStage.WorldScale): speeds grow with it, so everything crosses the screen in
    // the same time, and so does anything made of her hair. The creatures and bubbles keep their size.
    static float K => OceanusStage.WorldScale;
    float PressesNeeded => Mathf.Max(1f, Mathf.Round(bubblePresses * BossAssist.Ease(BossAssist.presses)));
    float SweepWarning => sweepWarning * BossAssist.Ease(BossAssist.warning);

    public void Init(TurtleController player)
    {
        turtle = player;
        bubbleSprite = MakeBubble(64);
        dot = MakeDisc(16);
        lionfish = Frames("lionfish_", 3, 1.55f);
        tuna = Frames("tuna_", 5, 1.9f);
        shark = Frames("shark_", 2, 4.6f);
    }

    static Sprite[] Frames(string name, int count, float width)
    {
        var list = new List<Sprite>();
        for (int i = 0; i < count; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/" + name + i);
            if (t == null) continue;
            t.filterMode = FilterMode.Point;
            list.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width / width, 0, SpriteMeshType.FullRect));
        }
        return list.ToArray();
    }

    public void Begin()
    {
        Running = true;
        nextBubble = Time.time + 3f;
        nextFish = Time.time + 4f;
        nextShark = Time.time + 6f;
    }

    // The fight is over: everything pops and swims off.
    public void End()
    {
        Running = false;
        StopAllCoroutines();
        Release();
        foreach (HairRopes.Lock strand in taken) strand.Release();
        taken.Clear();
        foreach (Bubble b in bubbles) if (b.t != null) { NetFX.RopeBurst(b.t.position, new Color(0.8f, 0.93f, 1f), 8, 0.5f); Destroy(b.t.gameObject); }
        foreach (Animal a in animals) if (a.t != null) Destroy(a.t.gameObject);
        foreach (GameObject g in effects) if (g != null) Destroy(g);
        bubbles.Clear(); animals.Clear(); effects.Clear();
    }

    Vector2 HalfView()
    {
        Camera cam = Camera.main;
        return cam != null ? new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) : new Vector2(8.9f, 5f);
    }

    SpriteRenderer NewSprite(string name, Sprite s, int order)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject(name).AddComponent<SpriteRenderer>());
        r.transform.SetParent(transform, false);
        r.sprite = s;
        r.sortingOrder = order;
        return r;
    }

    void Update()
    {
        if (turtle == null || Time.deltaTime <= 0f) return;
        float t = Time.time, dt = Time.deltaTime;
        if (Running && !turtle.IsDead)
        {
            if (t >= nextBubble)
            {
                nextBubble = t + Random.Range(bubbleEvery.x, bubbleEvery.y) * Mathf.Lerp(1f, 0.7f, Progress) * BossAssist.Ease(BossAssist.spacing) / (1f + Overtime);
                SpawnBubble();
            }
            if (t >= nextFish)
            {
                nextFish = t + Mathf.Lerp(fishEvery.x, fishEvery.y, Progress) * Random.Range(0.8f, 1.25f) * BossAssist.Ease(BossAssist.spacing) / (1f + Overtime);
                SpawnFish();
            }
            if (Progress >= sharkFrom && t >= nextShark)
            {
                nextShark = t + sharkEvery * Random.Range(0.85f, 1.2f) * BossAssist.Ease(BossAssist.spacing) / (1f + Overtime);
                StartCoroutine(SharkCharge());
            }
        }
        UpdateBubbles(dt);
        UpdateAnimals(dt);
    }

    // ------------------------------------------------------------------ bubbles
    public void SpawnBubble()
    {
        if (turtle == null) return;
        Vector2 half = HalfView();
        Vector2 at = Random.value < 0.6f ? new Vector2(Random.Range(-half.x, half.x), -half.y - 0.8f)
                                         : new Vector2(Random.value < 0.5f ? -half.x - 0.8f : half.x + 0.8f, Random.Range(-half.y, 0f));
        SpriteRenderer r = NewSprite("Bubble", bubbleSprite, 57);
        r.transform.position = at;
        bubbles.Add(new Bubble { t = r.transform, r = r, velocity = (turtle.Position - at).normalized * BubbleSpeed });
    }

    void UpdateBubbles(float dt)
    {
        Vector2 half = HalfView();
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            if (b.t == null) { bubbles.RemoveAt(i); continue; }
            b.age += dt;
            float wobble = 1f + Mathf.Sin(b.age * 5f) * 0.05f;
            if (b == holding) { UpdateTrapped(b, dt); continue; }
            // Follows lazily, so it can be out-swum.
            Vector2 want = (turtle.Position - (Vector2)b.t.position).normalized * BubbleSpeed;
            b.velocity = Vector2.MoveTowards(b.velocity, want, 0.7f * K * dt);
            b.t.position += (Vector3)(b.velocity + new Vector2(Mathf.Sin(b.age * 2f) * 0.35f * K, 0f)) * dt;
            b.t.localScale = new Vector3(wobble, 2f - wobble, 1f) * 1.15f;
            float distance = Vector2.Distance(turtle.Position, b.t.position);
            if (distance < 0.62f + turtle.radius * 0.5f && !turtle.IsDead)
            {
                if (turtle.IsDashing) { Pop(b); continue; }
                if (holding == null && !turtle.trapped && !turtle.safe) { Trap(b); continue; }
            }
            if (b.age > 14f || Mathf.Abs(b.t.position.x) > half.x + 2f || b.t.position.y > half.y + 2f) Pop(b);
        }
    }

    void Trap(Bubble b)
    {
        holding = b;
        struggle = 0f;
        lastPress = Time.time;
        turtle.trapped = true;
        AudioManager.Sfx("bump_dash", 0.9f, 0.05f, 0.2f);
        NetStruggleUI.ShowCustom(turtle.transform, () => struggle / PressesNeeded, 310);
    }

    void UpdateTrapped(Bubble b, float dt)
    {
        if (turtle.IsDead) { Release(); Pop(b); return; }
        turtle.Drift(turtle.Position + new Vector2(Mathf.Sin(b.age * 2.4f) * 0.5f, 0.45f) * (K * dt));
        b.t.position = turtle.Position;
        b.t.localScale = Vector3.one * (1.7f + Mathf.Sin(b.age * 9f) * 0.05f);
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            struggle += 1f;
            lastPress = Time.time;
            NetStruggleUI.Pulse();
            AudioManager.Sfx("ui_hover", 0.55f, 0.15f);
        }
        else if (Time.time - lastPress > 0.4f) struggle = Mathf.Max(0f, struggle - 2f * dt);
        if (struggle >= PressesNeeded) { Release(); Pop(b); }
    }

    void Release()
    {
        if (holding == null) return;
        holding = null;
        if (turtle != null) turtle.trapped = false;
        NetStruggleUI.HideCustom();
    }

    void Pop(Bubble b)
    {
        if (b.t != null)
        {
            NetFX.RopeBurst(b.t.position, new Color(0.8f, 0.93f, 1f), 10, 0.55f);
            AudioManager.Sfx("fish_bump_bubble", 0.7f, 0.1f, 0.1f);
            Destroy(b.t.gameObject);
        }
        bubbles.Remove(b);
    }

    // ------------------------------------------------------------------ animals
    void SpawnFish()
    {
        if (lionfish.Length == 0) return;
        Vector2 half = HalfView();
        float side = Random.value < 0.5f ? -1f : 1f;
        Vector2 at = new Vector2(side * (half.x + 1.2f), Random.Range(-half.y * 0.9f, half.y * 0.6f));
        Vector2 aim = turtle.Position + Random.insideUnitCircle * 0.8f - at;
        aim.y = Mathf.Clamp(aim.y, -Mathf.Abs(aim.x) * 0.5f, Mathf.Abs(aim.x) * 0.5f);   // mostly sideways
        // a random predator each time, not always the lionfish (the tuna is the bigger, plainer swimmer)
        bool tunaNow = tuna.Length > 0 && Random.value < 0.4f;
        Add(tunaNow ? "Tuna" : "Lionfish", tunaNow ? tuna : lionfish, at, aim.normalized * fishSpeed * (tunaNow ? 1.15f : 1f) * Mathf.Lerp(1f, 1.3f, Progress) * (1f + 0.25f * Overtime) * BossAssist.Ease(BossAssist.pace), fishDamage, tunaNow ? 0.55f : 0.45f, tunaNow ? 0.35f : 0.7f);
        AudioManager.Sfx("predator_alert", 0.35f, 0.05f, 1f);
    }

    void Add(string name, Sprite[] frames, Vector2 at, Vector2 velocity, float damage, float radius, float wave)
    {
        velocity *= K;
        wave *= K;
        SpriteRenderer r = NewSprite(name, frames[0], 52);
        r.transform.position = at;
        r.flipX = velocity.x < 0f;       // the art faces right
        if (frames == tuna) Point(r.transform, velocity);
        animals.Add(new Animal { t = r.transform, r = r, frames = frames, velocity = velocity, damage = damage, radius = radius, wave = wave });
    }

    // Tilts a swimmer so its head leads along `move` (flipX already turns it left or right).
    static void Point(Transform t, Vector2 move)
    {
        float tilt = Mathf.Atan2(move.y, Mathf.Abs(move.x)) * Mathf.Rad2Deg;
        t.rotation = Quaternion.Euler(0f, 0f, move.x < 0f ? -tilt : tilt);
    }

    IEnumerator SharkCharge()
    {
        if (shark.Length == 0) yield break;
        Vector2 half = HalfView();
        float side = Random.value < 0.5f ? -1f : 1f;
        float y = Mathf.Clamp(turtle.Position.y, -half.y + 1f, half.y - 1f);
        // Warning: a flashing line of dashes where it will come.
        var marks = new List<SpriteRenderer>();
        for (float x = -half.x + 0.4f; x < half.x; x += 0.9f)
        {
            SpriteRenderer m = NewSprite("Shark Warning", dot, 53);
            m.transform.position = new Vector3(x, y, 0f);
            m.transform.localScale = new Vector3(0.42f, 0.09f, 1f);
            marks.Add(m); effects.Add(m.gameObject);
        }
        AudioManager.Sfx("shark_growl", 0.7f, 0.03f);
        float warned = 1.15f * BossAssist.Ease(BossAssist.warning);
        for (float t = 0f; t < warned; t += Time.deltaTime)
        {
            Color c = warningColor; c.a = Mathf.Sin(t * 22f) > -0.2f ? 0.85f : 0.15f;
            foreach (SpriteRenderer m in marks) if (m != null) m.color = c;
            yield return null;
        }
        foreach (SpriteRenderer m in marks) if (m != null) Destroy(m.gameObject);
        Add("Shark", shark, new Vector2(side * (half.x + 3f), y), new Vector2(-side * 12f * BossAssist.Ease(BossAssist.pace), 0f), sharkDamage, 0.7f, 0f);
        AudioManager.Sfx("shark_lunge", 0.8f, 0.04f);
    }

    void UpdateAnimals(float dt)
    {
        Vector2 half = HalfView();
        for (int i = animals.Count - 1; i >= 0; i--)
        {
            Animal a = animals[i];
            if (a.t == null) { animals.RemoveAt(i); continue; }
            a.age += dt;
            Vector2 move = a.velocity + new Vector2(0f, Mathf.Cos(a.age * 4f) * a.wave);
            a.t.position += (Vector3)move * dt;
            if (a.frames == tuna) Point(a.t, move);          // nose along its path
            // Three or more frames play there and back (0 1 2 1); the tuna's tail beats faster.
            int n = a.frames.Length;
            if (n > 2)
            {
                int step = (int)(a.age * (a.frames == tuna ? 14f : 7f)) % (n * 2 - 2);
                a.r.sprite = a.frames[step < n ? step : n * 2 - 2 - step];
            }
            else a.r.sprite = a.frames[(int)(a.age * 6f) % n];
            // Long bodies: measure from the nearest point along them.
            float reach = a.r.sprite.bounds.extents.x * 0.65f;
            Vector2 p = a.t.position, hero = turtle.Position;
            Vector2 axis = a.t.right;
            Vector2 near = p + axis * Mathf.Clamp(Vector2.Dot(hero - p, axis), -reach, reach);
            if (Vector2.Distance(hero, near) < a.radius + turtle.radius && turtle.Hit(a.damage, near, a.frames == shark ? "Shark" : a.frames == tuna ? "Tuna" : "Lionfish") && holding != null)
            { Bubble held = holding; Release(); Pop(held); }       // a bite bursts the bubble it is caught in
            if (Mathf.Abs(p.x) > half.x + 4f && Mathf.Sign(p.x) == Mathf.Sign(a.velocity.x)) { Destroy(a.t.gameObject); animals.RemoveAt(i); }
        }
    }

    // ------------------------------------------------------------------ hair sweeps
    // A freed strand lashes round from where it hung (pivot, start angle) through `arc` degrees.
    public void Sweep(Vector2 pivot, float startAngle, float arc) => StartCoroutine(SweepRoutine(pivot, startAngle, arc));

    IEnumerator SweepRoutine(Vector2 pivot, float startAngle, float arc)
    {
        const int N = 84;                                                  // close together: a smooth edge, not scallops
        float length = 13f * K, from = 1.4f * K;
        var holder = new GameObject("Hair Sweep");
        holder.transform.SetParent(transform, false);
        effects.Add(holder);
        var edge = new SpriteRenderer[N];
        var fill = new SpriteRenderer[N];
        var points = new Vector2[N];
        for (int i = 0; i < N; i++)
        {
            edge[i] = NewSprite("edge", dot, 56); edge[i].transform.SetParent(holder.transform, false);
            fill[i] = NewSprite("hair", dot, 58); fill[i].transform.SetParent(holder.transform, false);
        }
        // Dots along the path it is about to take.
        var marks = new List<SpriteRenderer>();
        foreach (float ring in new[] { 3.4f * K, 5.6f * K, 7.8f * K })
            for (float k = 0.12f; k <= 1f; k += 0.11f)
            {
                float a = (startAngle + arc * k) * Mathf.Deg2Rad;
                SpriteRenderer m = NewSprite("path", dot, 53);
                m.transform.SetParent(holder.transform, false);
                m.transform.position = pivot + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring;
                m.transform.localScale = Vector3.one * (0.1f + 0.1f * k);
                marks.Add(m);
            }
        AudioManager.Sfx("predator_alert", 0.7f, 0.02f);

        void Shape(float angle, float lashing, float alpha, float time)
        {
            for (int i = 0; i < N; i++)
            {
                float u = i / (N - 1f);
                float r = from + u * (length - from);
                // The tip trails behind the root as it swings, and ripples.
                float bend = -Mathf.Sign(arc) * lashing * 22f * u * u + Mathf.Sin(u * 9f - time * 11f) * 5f * u;
                float a = (angle + bend) * Mathf.Deg2Rad;
                points[i] = pivot + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float thick = Mathf.Lerp(0.72f, 0.16f, u) * K;
                edge[i].transform.position = fill[i].transform.position = points[i];
                edge[i].transform.localScale = Vector3.one * (thick + 0.075f * K);   // a thin outline, like her hair
                fill[i].transform.localScale = Vector3.one * thick;
                Color ec = hairEdge; ec.a = alpha; edge[i].color = ec;
                Color fc = Color.Lerp(hairColor, Color.white, 0.25f * Mathf.Max(0f, Mathf.Sin(u * 14f - time * 8f))); fc.a = alpha; fill[i].color = fc;
            }
        }

        float warned = SweepWarning;
        for (float t = 0f; t < warned; t += Time.deltaTime)
        {
            float blink = Mathf.Sin(t * (14f + 20f * t)) > 0f ? 1f : 0.35f;
            Shape(startAngle, 0f, 0.28f * blink, t);
            Color mc = warningColor; mc.a = 0.9f * blink;
            foreach (SpriteRenderer m in marks) m.color = mc;
            yield return null;
        }
        foreach (SpriteRenderer m in marks) m.enabled = false;
        AudioManager.Sfx("whale_rumble", 0.7f, 0.05f);
        for (float t = 0f; t < sweepTime; t += Time.deltaTime)
        {
            float k = t / sweepTime;
            float e = k * k * (3f - 2f * k);
            Shape(startAngle + arc * e, Mathf.Sin(k * Mathf.PI), 1f, t);
            for (int i = 0; i < N; i++)
                if (Vector2.Distance(turtle.Position, points[i]) < turtle.radius + Mathf.Lerp(0.34f, 0.08f, i / (N - 1f)) * K)
                {
                    turtle.Hit(sweepDamage, points[i], "Hair");
                    break;
                }
            yield return null;
        }
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            Shape(startAngle + arc, 0f, 1f - t / 0.5f, sweepTime + t);
            yield return null;
        }
        effects.Remove(holder);
        Destroy(holder);
    }

    // ------------------------------------------------------------------ her own lock as the sweep
    readonly List<HairRopes.Lock> taken = new List<HairRopes.Lock>();

    // The lock a knot was torn from lashes round from where it hangs to point at `finish` (screen
    // degrees); side -1 swings it down the left, 1 down the right. False without rope hair.
    public bool SweepLock(OceanusRig rig, Vector2 art, float finish, float side)
    {
        HairRopes.Lock strand = rig != null ? rig.Grab(art, 3) : null;
        if (strand == null) return false;
        StartCoroutine(LockRoutine(rig, strand, finish, side));
        return true;
    }

    IEnumerator LockRoutine(OceanusRig rig, HairRopes.Lock strand, float finish, float side)
    {
        while (strand.Busy) yield return null;
        float start = strand.Direction;
        float turn = side < 0f ? Mathf.Repeat(finish - start, 360f) : -Mathf.Repeat(start - finish, 360f);
        turn = Mathf.Clamp(turn, -190f, 190f);
        strand.Take(42);                          // over her other hair, under the knots
        taken.Add(strand);

        // The warning: a soft glow over the water it will cross, with a brighter band running along it.
        Vector2 pivot = rig.PlacedToWorld(strand.Root);
        float reach = Vector2.Distance(pivot, rig.PlacedToWorld(strand.Root + new Vector2(strand.Length, 0f)));
        Sprite wideArt = Fan(start, turn, 0.22f), bandArt = Fan(start - 9f, 18f, 0f);
        SpriteRenderer wide = NewSprite("Sweep Warning", wideArt, 41), band = NewSprite("Sweep Band", bandArt, 41);
        wide.transform.position = band.transform.position = pivot;
        wide.transform.localScale = band.transform.localScale = Vector3.one * reach;
        effects.Add(wide.gameObject); effects.Add(band.gameObject);
        AudioManager.Sfx("predator_alert", 0.6f, 0.02f);

        Color glow = warningColor;
        float warned = SweepWarning;
        for (float t = 0f; t < warned; t += Time.deltaTime)
        {
            float k = t / warned;
            float fade = Mathf.SmoothStep(0f, 1f, k * 3f);
            float pulse = 0.5f - 0.5f * Mathf.Cos(k * Mathf.PI * 6f);          // three smooth swells
            Color c = warningColor;
            c.a = fade * (0.14f + 0.12f * pulse); wide.color = c;
            c.a = fade * 0.3f * Mathf.Sin(Mathf.Repeat(k * 2f, 1f) * Mathf.PI); band.color = c;
            band.transform.rotation = Quaternion.Euler(0f, 0f, turn * Mathf.SmoothStep(0f, 1f, Mathf.Repeat(k * 2f, 1f)));
            // It draws back a little before it goes.
            strand.Set(-Mathf.Sign(turn) * 12f * Mathf.SmoothStep(0f, 1f, k), fade * (0.2f + 0.35f * pulse), glow, k * 0.6f);
            yield return null;
        }

        AudioManager.Sfx("whale_rumble", 0.7f, 0.05f);
        var joints = new List<Vector2>();
        bool hit = false;
        for (float t = 0f; t < sweepTime; t += Time.deltaTime)
        {
            float k = t / sweepTime;
            float e = k * k * (3f - 2f * k);
            strand.Set(Mathf.Lerp(-Mathf.Sign(turn) * 12f, turn, e), 0.3f * (1f - k), glow, 1f);
            Color c = warningColor; c.a = 0.18f * (1f - Mathf.Clamp01(k * 2.5f)); wide.color = c;
            band.color = Color.clear;
            strand.Points(joints);
            if (!hit)
                for (int i = 0; i < joints.Count; i++)
                    if (Vector2.Distance(turtle.Position, rig.PlacedToWorld(joints[i])) <
                        turtle.radius + Mathf.Lerp(0.34f, 0.1f, i / Mathf.Max(1f, joints.Count - 1f)) * K)
                    {
                        hit = turtle.Hit(sweepDamage, rig.PlacedToWorld(joints[i]), "Hair");
                        break;
                    }
            yield return null;
        }
        // Drifts back to where it hung.
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);
            strand.Set(Mathf.Lerp(turn, 0f, k), 0f, glow, 1f - Mathf.Clamp01((t / 1.1f - 0.55f) / 0.45f));
            yield return null;
        }
        strand.Release();
        taken.Remove(strand);
        effects.Remove(wide.gameObject); effects.Remove(band.gameObject);
        Destroy(wide.gameObject); Destroy(band.gameObject);
        Destroy(wideArt.texture); Destroy(bandArt.texture); Destroy(wideArt); Destroy(bandArt);
    }

    // A smooth fan from `start` through `turn` degrees, one unit in radius, soft on every edge.
    // `rise` is how much fainter it is where the sweep begins.
    static Sprite Fan(float start, float turn, float rise)
    {
        const int n = 192;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[n * n];
        float span = Mathf.Max(1f, Mathf.Abs(turn)), way = Mathf.Sign(turn);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float along = Mathf.Repeat((Mathf.Atan2(dy, dx) * Mathf.Rad2Deg - start) * way + 20f, 360f) - 20f;
                float side = Mathf.SmoothStep(0f, 1f, along / (span * 0.2f + 2f)) * Mathf.SmoothStep(0f, 1f, (span - along) / (span * 0.2f + 2f));
                float ring = Mathf.SmoothStep(0f, 1f, (r - 0.2f) / 0.3f) * Mathf.SmoothStep(0f, 1f, (1f - r) / 0.3f);
                float a = side * ring * Mathf.Lerp(1f - rise * 3f, 1f, Mathf.Clamp01(along / span));
                pixels[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        t.SetPixels32(pixels);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f);
    }

    // ------------------------------------------------------------------ pixel shapes
    static Sprite MakeDisc(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                t.SetPixel(x, y, d <= n * 0.5f ? Color.white : Color.clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // A glassy bubble: bright rim, faint inside, two glints.
    static Sprite MakeBubble(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Vector2 c = new Vector2(n * 0.5f, n * 0.5f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(p, c) / (n * 0.5f);
                Color col = Color.clear;
                if (d <= 1f) col = d > 0.9f ? new Color(0.13f, 0.13f, 0.74f, 0.95f)
                                 : d > 0.8f ? new Color(0.82f, 0.95f, 1f, 0.9f)
                                 : new Color(0.6f, 0.82f, 1f, 0.16f + 0.22f * d * d);
                if (Vector2.Distance(p, c + new Vector2(-n * 0.18f, n * 0.2f)) < n * 0.08f ||
                    Vector2.Distance(p, c + new Vector2(-n * 0.02f, n * 0.29f)) < n * 0.035f) col = Color.white;
                t.SetPixel(x, y, col);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
