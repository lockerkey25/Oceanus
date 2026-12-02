using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// What a net needs from the player fish. Both PlayerMovement (Reef) and PlayerMovement_chase
// (shark chase) implement it.
public interface INetCatchable
{
    Transform transform { get; }
    bool IsDashing { get; }
    bool IsDead { get; }
    bool InputEnabled { get; }
    // Non-null while a net holds the fish: it gets the fish's position and returns where it may be.
    System.Func<Vector2, Vector2> HeldInNet { get; set; }
}

// A fishing net that catches the player fish (shark chase and Reef).
//   - Swim into it: caught. The fish is held and has to mash SPACE to break free
//     (Presses To Escape; the struggle slowly drains if you stop pressing).
//   - Dash into it: the fish passes through without being caught.
//   - Nets can hold trapped fish (TrappedFish). Ripping the net (dashing through it, or
//     breaking free from inside) frees them, and each one freed adds 1 karma.
// Build one from code with NetTrap.Create(...). The art is a child ("Art") that sways, so
// FlashHighlight and scripts can scale or move the root freely.
public class NetTrap : MonoBehaviour
{
    public enum Shape { Diamond, Box }

    // Every net in the scene (the chase director looks for the first one on screen).
    public static readonly List<NetTrap> All = new List<NetTrap>();
    // The net holding the fish right now, or null.
    public static NetTrap Holding { get; private set; }
    public static event System.Action<NetTrap> AnyCaught, AnyEscaped, AnyTorn;
    // The fish dashed through a net (where, and whether it ripped). The chase counts these in its combo.
    public static event System.Action<NetTrap, Vector2, bool> AnyDashedThrough;
    // Trapped fish were let go (how many).
    public static event System.Action<NetTrap, int> AnyFreed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        All.Clear();
        Holding = null;
        AnyCaught = AnyEscaped = AnyTorn = null;
        AnyDashedThrough = null;
        AnyFreed = null;
        player = null;
        roadHintsShown = 0;
    }

    [Header("Catching")]
    public Shape shape = Shape.Diamond;
    [Tooltip("Half width and half height of the catching area in the net's own units (before scale). (0, 0) = from the sprite and Catch Inset.")]
    public Vector2 halfSize;
    [Tooltip("Share of the sprite that catches (the loose rope ends at the edges don't).")]
    [Range(0.3f, 1f)] public float catchInset = 0.75f;
    public bool canCatch = true;
    [Tooltip("A dash that ended this many seconds ago still counts, so a dash just before the net gets through.")]
    public float dashGrace = 0.15f;

    [Header("Breaking Free")]
    [Tooltip("SPACE presses needed to break free.")]
    public int pressesToEscape = 7;
    [Tooltip("Presses lost per second while not pressing.")]
    public float struggleDecay = 2f;
    [Tooltip("How fast the net pulls the caught fish to where it got stuck (world units per second).")]
    public float holdPull = 4f;

    [Header("Tearing")]
    [Tooltip("Dashing through rips the net apart. Nets with trapped fish always rip, so the fish go free.")]
    public bool tearOnDash = false;
    [Tooltip("Breaking free rips the net (so it can't catch again).")]
    public bool tearOnEscape = true;
    [Tooltip("Karma for each trapped fish freed.")]
    public int karmaPerFish = 1;

    [Header("Road Block")]
    [Tooltip("A net strung across a corridor: solid like rock to a swimming fish (it bounces off), and only a dash\n" +
             "rips through it. Set with MakeRoadBlock (ReefNets does this for its corridor nets).")]
    public bool blocksRoad;
    [Tooltip("Road block: how many times the DASH! hint pops up when the fish swims into it.")]
    public int roadHints = 3;
    static int roadHintsShown;
    private BoxCollider2D roadCollider;
    private float lastBlockedHint = -10f;

    [Header("Look")]
    [Tooltip("Gentle sway in degrees, like a net drifting in the current.")]
    public float sway = 3f;
    public float bob = 0.05f;
    public float swaySpeed = 0.35f;
    public Color ropeColor = new Color(0.8f, 0.63f, 0.36f, 1f);

    [System.NonSerialized] public Transform art;
    [System.NonSerialized] public SpriteRenderer artRenderer;
    public readonly List<TrappedFish> trapped = new List<TrappedFish>();

    public bool IsHolding => Holding == this;
    public bool IsTorn => torn;
    public float StruggleFraction => pressesToEscape > 0 ? Mathf.Clamp01(struggle / pressesToEscape) : 1f;
    public INetCatchable Player => player;

    public event System.Action<NetTrap> Caught, Escaped, Torn;

    static INetCatchable player;
    private bool torn, passingThrough;
    private float struggle, lastPress = -10f, lastDash = -10f;
    private float wobble, phase, squeeze;
    private Vector3 holdLocal;
    private float tornAt;

    // ------------------------------------------------------------------ building

    // Loads Resources/Nets/<name> (net, net_panel, net_seabed), or draws a simple stand-in.
    public static Sprite LoadSprite(string name)
    {
        Sprite s = Resources.Load<Sprite>("Nets/" + name);
        if (s == null)
        {
            Sprite[] all = Resources.LoadAll<Sprite>("Nets/" + name);
            if (all != null && all.Length > 0) s = all[0];
        }
        return s != null ? s : FallbackSprite();
    }

    public static NetTrap Create(Sprite sprite, Vector3 position, float scale, Shape shape,
                                 string sortingLayer, int sortingOrder, Material material = null, Transform parent = null)
    {
        GameObject go = new GameObject("Fishing Net");
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = new Vector3(scale, scale, 1f);

        GameObject artGo = new GameObject("Art");
        artGo.transform.SetParent(go.transform, false);
        SpriteRenderer sr = artGo.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;

        NetTrap net = go.AddComponent<NetTrap>();
        net.shape = shape;
        net.art = artGo.transform;
        net.artRenderer = sr;
        return net;
    }

    // A few red-and-white floats along the top edge (for nets hanging from the surface).
    public void AddFloats(int count, float topLocalY)
    {
        if (art == null || artRenderer == null) return;
        Sprite buoy = BuoySprite();
        float w = artRenderer.sprite != null ? artRenderer.sprite.bounds.extents.x * 0.8f : 1f;
        for (int i = 0; i < count; i++)
        {
            float x = count == 1 ? 0f : Mathf.Lerp(-w, w, i / (count - 1f));
            GameObject b = new GameObject("Float");
            b.transform.SetParent(art, false);
            b.transform.localPosition = new Vector3(x, topLocalY, 0f);
            SpriteRenderer r = b.AddComponent<SpriteRenderer>();
            r.sprite = buoy;
            r.sharedMaterial = artRenderer.sharedMaterial;
            r.sortingLayerID = artRenderer.sortingLayerID;
            r.sortingOrder = artRenderer.sortingOrder + 1;
        }
    }

    // Turns this net into a wall across a corridor (see Blocks Road). The collider is on its own child,
    // tagged like rock, so every swimmer treats it as rock until the net is ripped.
    public void MakeRoadBlock(string terrainTag = "terrain")
    {
        blocksRoad = true;
        canCatch = false;
        tearOnDash = true;
        if (roadCollider != null) return;
        GameObject go = new GameObject("Road Block");
        go.transform.SetParent(transform, false);
        try { go.tag = terrainTag; } catch (UnityException) { Debug.LogWarning("NetTrap: no \"" + terrainTag + "\" tag, the road block isn't solid."); }
        roadCollider = go.AddComponent<BoxCollider2D>();
        Vector2 h = HalfSize();
        roadCollider.size = new Vector2(h.x * 2f, h.y * 2f);
    }

    // A fish stuck in this net, wriggling, freed when the net rips.
    public TrappedFish AddTrappedFish(Sprite sprite, float height, bool spriteFacesRight, bool followForever = false)
    {
        if (sprite == null || art == null) return null;
        Vector2 h = HalfSize() * 0.55f;
        Vector2 spot = Vector2.zero;
        for (int tries = 0; tries < 12; tries++)
        {
            spot = new Vector2(Random.Range(-h.x, h.x), Random.Range(-h.y, h.y));
            bool clear = true;
            foreach (TrappedFish other in trapped)
                if (other != null && Vector2.Distance(other.transform.localPosition, spot) < 0.45f / Mathf.Max(0.1f, transform.lossyScale.y)) clear = false;
            if (clear && LocalContains(spot)) break;
        }
        GameObject go = new GameObject("Trapped Fish");
        go.transform.SetParent(art, false);   // moves with the swaying mesh
        go.transform.localPosition = spot;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (artRenderer != null)
        {
            sr.sharedMaterial = artRenderer.sharedMaterial;
            sr.sortingLayerID = artRenderer.sortingLayerID;
            sr.sortingOrder = artRenderer.sortingOrder + 2;   // in front of the net and its floats: seen plainly (behind the mesh it was lost in the cords)
        }
        float worldScale = height / Mathf.Max(0.01f, sprite.bounds.size.y);
        float s = worldScale / Mathf.Max(0.01f, transform.lossyScale.y);
        int dir = Random.value < 0.5f ? 1 : -1;
        go.transform.localScale = new Vector3(s * dir * (spriteFacesRight ? 1f : -1f), s, 1f);
        TrappedFish fish = go.AddComponent<TrappedFish>();
        fish.followForever = followForever;
        fish.Init(this, dir, spriteFacesRight);
        trapped.Add(fish);
        return fish;
    }

    // ------------------------------------------------------------------ life

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }

    void OnDisable()
    {
        All.Remove(this);
        if (Holding == this) Release(false);
    }

    void Start()
    {
        phase = Random.value * 10f;
        if (art == null)
        {
            Transform a = transform.Find("Art");
            if (a != null) { art = a; artRenderer = a.GetComponent<SpriteRenderer>(); }
        }
        // The ropes bend where the fish touches them: ground nets are tied at the bottom, hanging nets
        // (the box ones without their own catch size) at the top, free nets only at the rim.
        if (art != null && artRenderer != null && artRenderer.sprite != null && art.GetComponent<NetCloth>() == null)
            art.gameObject.AddComponent<NetCloth>().Init(this, artRenderer,
                halfSize.x > 0f && shape == Shape.Box ? NetCloth.Tie.Bottom :
                shape == Shape.Box ? NetCloth.Tie.Top : NetCloth.Tie.Rim);
    }

    void LateUpdate()
    {
        AnimateArt();
        if (torn)
        {
            FadeTorn();
            return;
        }

        if (!Alive(player)) player = FindPlayer();
        if (!Alive(player)) return;

        if (player.IsDashing) lastDash = Time.time;
        Vector2 fish = player.transform.position;

        if (Holding == this)
        {
            UpdateHeld(fish);
            return;
        }

        if (blocksRoad && UpdateRoadBlock(fish)) return;

        bool inside = Contains(fish);
        if (!inside) { passingThrough = false; return; }
        if (passingThrough || Time.timeScale <= 0f) return;

        bool dashing = player.IsDashing || Time.time - lastDash < dashGrace;
        if (dashing)
        {
            PassThrough(fish);
            return;
        }
        if (canCatch && Holding == null && player.InputEnabled && !player.IsDead && player.HeldInNet == null)
            Catch(fish);
    }

    // Road block: solid while the fish swims, open while it dashes; a dash that reaches it rips it.
    // Returns true when the normal catch logic should be skipped this frame.
    bool UpdateRoadBlock(Vector2 fish)
    {
        if (roadCollider == null) return false;
        bool dashing = player.IsDashing || Time.time - lastDash < dashGrace;
        float r = player is Component c ? TerrainBlocker.RadiusOf(c) : 0.2f;
        bool touching = ContainsPadded(fish, r + 0.08f);
        if (dashing && touching && Time.timeScale > 0f) { PassThrough(fish); return true; }
        // Only shut again once the fish is clear of it, so it never closes around the fish.
        roadCollider.enabled = !dashing && !ContainsPadded(fish, r * 0.9f);
        if (!dashing && ContainsPadded(fish, r + 0.15f) && Time.time - lastBlockedHint > 0.5f)
        {
            lastBlockedHint = Time.time;
            wobble = Mathf.Max(wobble, 0.6f);   // the ropes give a little
            if (roadHintsShown < roadHints && player.InputEnabled)
            {
                roadHintsShown++;
                ComboMeter.Popup(transform.position + Vector3.up * 0.4f, "DASH!", Color.white, 56);
                lastBlockedHint = Time.time + 2f;
            }
        }
        return true;
    }

    // Inside the catching shape, grown by pad (world units).
    bool ContainsPadded(Vector2 world, float pad)
    {
        Vector2 p = transform.InverseTransformPoint(world);
        Vector2 h = HalfSize();
        float sx = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.x)), sy = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
        return Mathf.Abs(p.x) <= h.x + pad / sx && Mathf.Abs(p.y) <= h.y + pad / sy;
    }

    // ------------------------------------------------------------------ catching

    void PassThrough(Vector2 fish)
    {
        passingThrough = true;   // stays safe until it is out the other side
        wobble = 1f;
        bool rips = tearOnDash || trapped.Count > 0;
        // Big, clear feedback: the loudest sound in the game, a split-second freeze, a shake and rope bits.
        AudioManager.Sfx("net_break", 1f, 0.06f, 0.15f);
        GameFeel.HitStop(rips ? 0.07f : 0.045f);
        GameFeel.Shake(rips ? 0.16f : 0.09f, rips ? 0.3f : 0.2f);
        NetFX.RopeBurst(fish, ropeColor, rips ? 10 : 8, 0.25f);
        if (rips) Tear(fish);
        ComboMeter.Popup(fish, "BREAK!", ComboMeter.Gold, 64);
        AnyDashedThrough?.Invoke(this, fish, rips);
    }

    void Catch(Vector2 fish)
    {
        Holding = this;
        struggle = 0f;
        lastPress = Time.time;
        // Held a little in from where it touched, so it sits inside the mesh.
        holdLocal = transform.InverseTransformPoint(Vector2.Lerp(fish, transform.position, 0.2f));
        player.HeldInNet = HoldFish;
        wobble = 1f;
        squeeze = 1f;
        AudioManager.Sfx("splash_in", 0.7f, 0.05f);
        NetStruggleUI.Show(this);
        Caught?.Invoke(this);
        AnyCaught?.Invoke(this);
    }

    Vector2 HoldPoint => transform.TransformPoint(holdLocal);

    // Called by the fish each frame while held.
    Vector2 HoldFish(Vector2 p)
    {
        float t = Time.time * 18f;
        Vector2 jiggle = new Vector2(Mathf.Sin(t), Mathf.Cos(t * 1.3f)) * 0.02f * (0.4f + wobble);
        return Vector2.MoveTowards(p, HoldPoint + jiggle, holdPull * Time.deltaTime);
    }

    void UpdateHeld(Vector2 fish)
    {
        if (player.IsDead)
        {
            Release(false);
            return;
        }

        // Something else (the chase keeping the fish on screen) pushed the fish sideways:
        // the net is dragged along with it instead of the fish slipping out.
        float dx = fish.x - HoldPoint.x;
        if (Mathf.Abs(dx) > 0.2f) transform.position += new Vector3(dx - Mathf.Sign(dx) * 0.2f, 0f, 0f);

        Keyboard kb = Keyboard.current;
        bool pressed = Time.timeScale > 0f && player.InputEnabled && kb != null && kb.spaceKey.wasPressedThisFrame;
        if (pressed)
        {
            struggle += 1f;
            lastPress = Time.time;
            wobble = 1f;
            AudioManager.Sfx("ui_hover", 0.55f, 0.15f);
            NetStruggleUI.Pulse();
        }
        else if (Time.time - lastPress > 0.35f)
        {
            struggle = Mathf.Max(0f, struggle - struggleDecay * Time.deltaTime);
        }

        if (struggle >= pressesToEscape) Escape(fish);
    }

    void Escape(Vector2 fish)
    {
        Release(true);
        passingThrough = true;
        if (tearOnEscape) Tear(fish);
    }

    // Lets go of the fish. escaped = it broke free (not died / net removed).
    void Release(bool escaped)
    {
        if (Holding == this) Holding = null;
        if (Alive(player) && player.HeldInNet != null) player.HeldInNet = null;
        NetStruggleUI.Hide(this);
        if (escaped)
        {
            AudioManager.Sfx("net_break", 1f, 0.06f, 0.3f);   // broke free
            GameFeel.HitStop(0.05f);
            GameFeel.Shake(0.12f, 0.25f);
            Escaped?.Invoke(this);
            AnyEscaped?.Invoke(this);
        }
    }

    // ------------------------------------------------------------------ tearing

    // Rips the net: rope bits fly, trapped fish swim free (+karma), the net fades away.
    public void Tear(Vector2 from, bool byShark = false)
    {
        if (torn) return;
        if (Holding == this) Release(false);
        torn = true;
        tornAt = Time.time;
        if (roadCollider != null) roadCollider.enabled = false;
        // The fish's own dash / break-free sound plays where that happens; the shark has its own crash.
        if (byShark && artRenderer != null && AudioManager.SfxIfVisible("net_shark_break", artRenderer.bounds, 1f, 0.06f, 0.35f))
            GameFeel.Shake(0.14f, 0.3f);   // nets get the big crash; small things the shark smashes are quiet
        NetFX.RopeBurst(transform.position, ropeColor, 18, HalfSize().magnitude * transform.lossyScale.x);

        int freed = 0;
        foreach (TrappedFish f in trapped)
        {
            if (f == null) continue;
            Vector2 away = ((Vector2)f.transform.position - from);
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
            f.Free(away.normalized);
            freed++;
        }
        trapped.Clear();
        if (freed > 0) AnyFreed?.Invoke(this, freed);
        if (freed > 0 && karmaPerFish != 0)
        {
            for (int i = 0; i < freed; i++) Karma.Add(karmaPerFish, "Freed fish");
            int total = freed * karmaPerFish;
            NetFX.Popup(transform.position + Vector3.up * 0.6f, (total > 0 ? "+" : "") + total + " KARMA", NetFX.KarmaColor);
            AudioManager.Sfx("achievement", 0.8f, 0f);
        }
        Torn?.Invoke(this);
        AnyTorn?.Invoke(this);
    }

    void FadeTorn()
    {
        float t = (Time.time - tornAt) / 0.5f;
        if (art != null)
        {
            art.localScale = Vector3.one * (1f + 0.25f * t);
            foreach (SpriteRenderer r in art.GetComponentsInChildren<SpriteRenderer>())
            {
                Color c = r.color;
                c.a = 1f - Mathf.Clamp01(t);
                r.color = c;
            }
        }
        if (t >= 1f) Destroy(gameObject);
    }

    // ------------------------------------------------------------------ shape

    public Vector2 HalfSize()
    {
        if (halfSize.x > 0f && halfSize.y > 0f) return halfSize;
        if (artRenderer != null && artRenderer.sprite != null) return (Vector2)artRenderer.sprite.bounds.extents * catchInset;
        return new Vector2(0.8f, 0.8f);
    }

    public bool Contains(Vector2 world) => LocalContains(transform.InverseTransformPoint(world));

    bool LocalContains(Vector2 p)
    {
        Vector2 h = HalfSize();
        if (h.x <= 0f || h.y <= 0f) return false;
        if (shape == Shape.Diamond) return Mathf.Abs(p.x) / h.x + Mathf.Abs(p.y) / h.y <= 1f;
        return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y;
    }

    void AnimateArt()
    {
        if (art == null || torn) return;
        float t = Time.time * swaySpeed * Mathf.PI * 2f + phase;
        wobble = Mathf.MoveTowards(wobble, 0f, 1.8f * Time.deltaTime);
        squeeze = Mathf.MoveTowards(squeeze, IsHolding ? 0.6f : 0f, 2f * Time.deltaTime);
        float shake = Mathf.Sin(Time.time * 45f) * wobble;
        art.localPosition = new Vector3(shake * 0.03f, Mathf.Sin(t) * bob, 0f);
        art.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f) * sway + shake * 2f);
        float s = 1f - 0.05f * squeeze + 0.03f * shake;
        art.localScale = new Vector3(s, s, 1f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector2 h = HalfSize();
        if (shape == Shape.Box) Gizmos.DrawWireCube(Vector3.zero, new Vector3(h.x * 2f, h.y * 2f, 0f));
        else
        {
            Gizmos.DrawLine(new Vector3(-h.x, 0), new Vector3(0, h.y));
            Gizmos.DrawLine(new Vector3(0, h.y), new Vector3(h.x, 0));
            Gizmos.DrawLine(new Vector3(h.x, 0), new Vector3(0, -h.y));
            Gizmos.DrawLine(new Vector3(0, -h.y), new Vector3(-h.x, 0));
        }
    }

    // ------------------------------------------------------------------ helpers

    static bool Alive(INetCatchable p) => p is Object o && o != null;

    static INetCatchable FindPlayer()
    {
        INetCatchable p = FindAnyObjectByType<PlayerMovement_chase>();
        if (Alive(p)) return p;
        p = FindAnyObjectByType<PlayerMovement>();
        return Alive(p) ? p : null;
    }

    static Sprite fallback, buoy;

    // A plain square mesh, used only if Resources/Nets/net.png is missing.
    static Sprite FallbackSprite()
    {
        if (fallback != null) return fallback;
        const int n = 96, cell = 12;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Net (generated)" };
        Color rope = new Color(0.8f, 0.63f, 0.36f, 1f), clear = new Color(0f, 0f, 0f, 0f);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = (x % cell == 0 || y % cell == 0) ? rope : clear;
        tex.SetPixels(px);
        tex.Apply();
        fallback = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 60f);
        return fallback;
    }

    // 7 x 6 pixel float: red top, white band, dark navy outline.
    static Sprite BuoySprite()
    {
        if (buoy != null) return buoy;
        string[] rows =
        {
            ".OOOOO.",
            "OrrrrrO",
            "OwwwwwO",
            "OrrrrrO",
            "ORRRRRO",
            ".OOOOO.",
        };
        int w = rows[0].Length, h = rows.Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Net Float (generated)" };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                Color col = c == 'O' ? new Color32(32, 34, 189, 255)
                          : c == 'r' ? new Color32(232, 64, 52, 255)
                          : c == 'R' ? new Color32(170, 36, 40, 255)
                          : c == 'w' ? new Color32(245, 240, 228, 255)
                          : new Color(0f, 0f, 0f, 0f);
                tex.SetPixel(x, y, col);
            }
        tex.Apply();
        buoy = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 60f);
        return buoy;
    }
}
