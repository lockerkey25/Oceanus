using System.Collections.Generic;
using UnityEngine;

// How the turtle gets its shield back: now and then something drifts across the fight.
//   - A jellyfish (what leatherbacks eat): swim into it for shield. With a full shield it is left alone.
//   - A plastic bag that looks much like one: swallowing it costs shield and slows the turtle for a
//     moment. It never touches HP.
// Art: Resources/Oceanus/jelly_0..3 and bag_0..3 (Tools/make_pickups.py).
public class OceanusSnacks : MonoBehaviour
{
    [Tooltip("Seconds between things drifting by (min, max).")]
    public Vector2 every = new Vector2(8f, 12f);
    [Tooltip("Seconds before the first one.")]
    public float first = 6f;
    [Range(0f, 1f)] public float bagChance = 0.45f;
    public float jellyShield = 15f;
    public float bagShield = 10f;
    public float bagSlowSeconds = 2f;
    public float driftSpeed = 1.15f;
    [Tooltip("Height of each in world units.")]
    public float size = 0.95f;

    class Snack { public Transform t; public SpriteRenderer r, halo; public bool bag; public float speed, age, phase; }
    readonly List<Snack> snacks = new List<Snack>();
    TurtleController turtle;
    Sprite[] jelly, bag;
    Sprite soft;
    float next;
    int same;                 // how many of the same kind in a row
    bool lastBag, running;

    public void Init(TurtleController player)
    {
        turtle = player;
        jelly = Frames("jelly_");
        bag = Frames("bag_");
        soft = Soft();
    }

    Sprite[] Frames(string name)
    {
        var list = new List<Sprite>();
        for (int i = 0; ; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/" + name + i);
            if (t == null) break;
            t.filterMode = FilterMode.Point;
            list.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / size, 0, SpriteMeshType.FullRect));
        }
        return list.ToArray();
    }

    public void Begin()
    {
        running = true;
        next = Time.time + first;
        same = 0;
    }

    // The fight is over: they fade away.
    public void End()
    {
        running = false;
        foreach (Snack s in snacks) if (s.t != null) { NetFX.RopeBurst(s.t.position, new Color(0.8f, 0.93f, 1f), 6, 0.4f); Destroy(s.t.gameObject); }
        snacks.Clear();
    }

    void Update()
    {
        if (turtle == null || Time.deltaTime <= 0f) return;
        if (running && !turtle.IsDead && Time.time >= next)
        {
            next = Time.time + Random.Range(every.x, every.y) * BossAssist.Ease(BossAssist.snackSpacing);
            // The first is always a jellyfish; never more than two of a kind running.
            bool isBag = Random.value < bagChance * BossAssist.Ease(BossAssist.bagShare);
            if (same == 0) isBag = false;
            else if (same >= 2) isBag = !lastBag;
            Spawn(isBag);
        }

        Camera cam = Camera.main;
        Vector2 half = cam != null ? new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) : new Vector2(8.9f, 5f);
        float dt = Time.deltaTime;
        for (int i = snacks.Count - 1; i >= 0; i--)
        {
            Snack s = snacks[i];
            if (s.t == null) { snacks.RemoveAt(i); continue; }
            s.age += dt;
            float beat = s.age * 1.1f + s.phase;
            Sprite[] frames = s.bag ? bag : jelly;
            Vector3 move = new Vector3(s.speed, 0f, 0f);
            if (s.bag)
            {
                // Limp: tumbles and sags with the current.
                s.r.sprite = frames[(int)(s.age * 2.3f) % frames.Length];
                move.y = Mathf.Sin(s.age * 0.9f + s.phase) * 0.35f - 0.04f;
                s.t.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(s.age * 0.8f + s.phase) * 32f + Mathf.Sin(s.age * 2.1f) * 7f);
            }
            else
            {
                // Alive: a steady pulse, each squeeze lifting it a little.
                s.r.sprite = frames[(int)(Mathf.Repeat(beat, 1f) * frames.Length) % frames.Length];
                move.y = Mathf.Max(0f, Mathf.Sin(Mathf.Repeat(beat, 1f) * Mathf.PI * 2f)) * 0.75f - 0.22f;
                s.t.rotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(s.speed) * 9f);
                s.halo.color = new Color(0.75f, 0.88f, 1f, 0.16f + 0.14f * Mathf.Max(0f, Mathf.Sin(beat * Mathf.PI * 2f)));
            }
            s.t.position += move * (OceanusStage.WorldScale * dt);     // the same pace across the wider view

            // Swallowed, unless it is busy with a knot, caught in a bubble, or in a cutscene.
            if (running && !turtle.IsDead && !turtle.safe && !turtle.locked && !turtle.trapped &&
                Vector2.Distance(turtle.Position, s.t.position) < turtle.radius + size * 0.36f && Swallow(s))
            {
                Destroy(s.t.gameObject); snacks.RemoveAt(i);
                continue;
            }
            if (Mathf.Abs(s.t.position.x) > half.x + 1.5f && Mathf.Sign(s.t.position.x) == Mathf.Sign(s.speed) ||
                Mathf.Abs(s.t.position.y) > half.y + 1.5f) { Destroy(s.t.gameObject); snacks.RemoveAt(i); }
        }
    }

    // False: left where it is (a jellyfish while the shield is already full).
    bool Swallow(Snack s)
    {
        if (s.bag)
        {
            turtle.Choke(bagShield, bagSlowSeconds);
            EatBite.Play(s.t.gameObject, turtle.transform, 0, EatBite.Kind.Trash);
            AudioManager.Sfx("eat_trash", 0.9f, 0.05f, 0.2f);
            return true;
        }
        if (!turtle.Nourish(jellyShield)) return false;
        EatBite.Play(s.t.gameObject, turtle.transform, 0, EatBite.Kind.Jelly);
        AudioManager.Sfx("eat_food_1", 0.9f, 0.06f, 0.2f);
        return true;
    }

    public void Spawn(bool isBag)
    {
        if (jelly == null || jelly.Length == 0 || bag.Length == 0) return;
        same = same > 0 && isBag == lastBag ? same + 1 : 1;
        lastBag = isBag;
        Camera cam = Camera.main;
        Vector2 half = cam != null ? new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) : new Vector2(8.9f, 5f);
        float side = Random.value < 0.5f ? -1f : 1f;
        Snack s = new Snack { bag = isBag, speed = -side * driftSpeed * Random.Range(0.85f, 1.15f), phase = Random.value * 6.28f };
        s.r = LitSprites.Apply(new GameObject(isBag ? "Plastic Bag" : "Jellyfish").AddComponent<SpriteRenderer>());
        s.t = s.r.transform;
        s.t.SetParent(transform, false);
        s.t.position = new Vector3(side * (half.x + 0.8f), Random.Range(-half.y * 0.75f, half.y * 0.3f), 0f);
        s.r.sprite = isBag ? bag[0] : jelly[0];
        s.r.sortingOrder = 51;
        if (!isBag)
        {
            s.halo = new GameObject("Glow").AddComponent<SpriteRenderer>();
            s.halo.transform.SetParent(s.t, false);
            s.halo.sprite = soft;
            s.halo.transform.localScale = Vector3.one * size * 1.7f;
            s.halo.sortingOrder = 50;
        }
        // Green: a jellyfish is food. Red: a bag hurts, however much it looks like one.
        ItemOutlines.Track(s.t.gameObject, isBag ? UIKit.Danger : ItemOutlines.FoodGreen);
        snacks.Add(s);
    }

    // A soft round glow one unit across.
    static Sprite Soft()
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, d))));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
