using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Fish are solid to each other in the Reef. Two fish that overlap are pushed apart (the lighter one
// moves more), and they bounce off each other like real bodies: the speed along the line between
// them is exchanged with some bounce, so a fast fish knocks a slow one away and a head-on meeting
// sends both back. Bigger fish are heavier. The player is included (a dash shoves small fish aside).
//   - small fish with small fish, and predators with predators, collide;
//   - the player collides with the small fish;
//   - predator with prey, and predator with the player, are NOT collisions: touching them is
//     the bite / the meal, as before.
// Everything pushed is kept out of walls. Not in any scene: it builds itself when the Reef loads.
public class FishCollisions : MonoBehaviour
{
    [Header("Feel")]
    [Tooltip("How bouncy a hit is. 0 = the fish stop dead against each other, 1 = a perfect bounce.")]
    [Range(0f, 1f)] public float bounce = 0.55f;
    [Tooltip("How much of each overlap is fixed every frame (1 = all at once).")]
    [Range(0.1f, 1f)] public float separation = 0.8f;
    [Tooltip("Body size used for the hit, as a share of the sprite (fish are long and thin, so this is below 1).")]
    [Range(0.3f, 1f)] public float bodyShare = 0.75f;
    [Tooltip("The player counts this many times heavier than a fish of its size, so it is not shoved around easily.")]
    public float playerWeight = 1.6f;
    [Tooltip("Hit sound when two fish meet harder than this (relative speed). 0 = never.")]
    public float soundAbove = 1.6f;
    [Tooltip("The same for the player hitting a fish.")]
    public float playerSoundAbove = 0.7f;
    private float nextPlayerSound;

    private class Body
    {
        public Transform t;
        public SpriteRenderer sr;
        public Prey prey;
        public Pred pred;
        public PlayerMovement player;
        public Vector2 pos, lastPos, velocity;
        public float radius, mass;
    }

    private readonly List<Body> bodies = new List<Body>();
    private Dictionary<Transform, Body> byTransform = new Dictionary<Transform, Body>();
    private float nextScan;
    private float nextSound;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game) return;
        new GameObject("Fish Collisions").AddComponent<FishCollisions>();
    }

    // Look for fish a couple of times a second (new ones appear, eaten ones go). Fish that were already
    // known keep their record, so their speed stays continuous.
    void Scan()
    {
        Dictionary<Transform, Body> old = byTransform;
        byTransform = new Dictionary<Transform, Body>();
        bodies.Clear();
        foreach (Prey p in FindObjectsByType<Prey>()) Add(old, p.transform, p, null, null);
        foreach (Pred p in FindObjectsByType<Pred>()) Add(old, p.transform, null, p, null);
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) Add(old, player.transform, null, null, player);
    }

    void Add(Dictionary<Transform, Body> old, Transform t, Prey prey, Pred pred, PlayerMovement player)
    {
        if (t == null) return;
        if (!old.TryGetValue(t, out Body b))
            b = new Body { t = t, sr = t.GetComponent<SpriteRenderer>(), prey = prey, pred = pred, player = player, lastPos = t.position };
        byTransform[t] = b;
        bodies.Add(b);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.5f; Scan(); }

        // Where everyone is now, how fast they are going, and how big (and so how heavy) they are.
        foreach (Body b in bodies)
        {
            if (b.t == null) continue;
            b.pos = b.t.position;
            b.velocity = (b.pos - b.lastPos) / dt;
            b.lastPos = b.pos;
            Vector3 e = b.sr != null ? b.sr.bounds.extents : new Vector3(0.2f, 0.2f, 0f);
            b.radius = Mathf.Max(0.05f, Mathf.Max(e.y, e.x * 0.55f) * bodyShare);
            b.mass = b.radius * b.radius * (b.player != null ? playerWeight : 1f);
        }

        // Every pair that overlaps.
        for (int i = 0; i < bodies.Count; i++)
        {
            Body a = bodies[i];
            if (a.t == null || Dead(a)) continue;
            for (int j = i + 1; j < bodies.Count; j++)
            {
                Body b = bodies[j];
                if (b.t == null || Dead(b)) continue;
                if (!Collides(a, b)) continue;
                Vector2 d = b.pos - a.pos;
                float min = a.radius + b.radius;
                float sq = d.sqrMagnitude;
                if (sq >= min * min) continue;
                float dist = Mathf.Sqrt(sq);
                Vector2 n = dist > 0.0001f ? d / dist : Vector2.up;     // from a toward b
                Resolve(a, b, n, min - dist);
            }
        }
    }

    static bool Dead(Body b) => b.player != null && b.player.IsDead;

    // Fish with fish and fish with the player collide; predators with prey or the player do not (that is the bite).
    static bool Collides(Body a, Body b)
    {
        bool aPred = a.pred != null, bPred = b.pred != null;
        if (aPred != bPred) return false;                 // a predator and anything else: that is eating
        return true;                                       // prey-prey, prey-player, pred-pred
    }

    void Resolve(Body a, Body b, Vector2 n, float penetration)
    {
        float total = a.mass + b.mass;
        float moveA = b.mass / total, moveB = a.mass / total;     // the lighter fish moves more

        // 1. Push them apart (not into walls).
        Push(a, -n * penetration * separation * moveA);
        Push(b, n * penetration * separation * moveB);

        // 2. Bounce: swap the speed along the line between them (a collision between two bodies).
        float approach = Vector2.Dot(b.velocity - a.velocity, n);   // negative = coming together
        if (approach >= 0f) return;                                  // already moving apart
        float j = -(1f + bounce) * approach / (1f / a.mass + 1f / b.mass);
        Knock(a, -n * (j / a.mass));
        Knock(b, n * (j / b.mass));

        // The player knocking into a fish: one of two bump sounds, even on gentler hits.
        if (a.player != null || b.player != null)
        {
            if (-approach > playerSoundAbove && Time.unscaledTime > nextPlayerSound)
            {
                nextPlayerSound = Time.unscaledTime + 0.4f;
                AudioManager.SfxRandom(0.65f, "fish_bump_bubble", "bump_tick");
            }
        }
        else if (soundAbove > 0f && -approach > soundAbove && Time.unscaledTime > nextSound)
        {
            nextSound = Time.unscaledTime + 0.15f;
            AudioManager.Sfx("ui_hover", 0.35f, 0.25f, 0.05f);
        }
    }

    static void Push(Body b, Vector2 offset)
    {
        if (b.prey != null) b.prey.PushBy(offset);
        else if (b.pred != null) b.pred.PushBy(offset);
        else if (b.player != null) b.player.PushBy(offset);
    }

    static void Knock(Body b, Vector2 deltaVelocity)
    {
        if (b.prey != null) b.prey.Bump(deltaVelocity);
        else if (b.pred != null) b.pred.Bump(deltaVelocity);
        else if (b.player != null) b.player.Bump(deltaVelocity);
    }
}
