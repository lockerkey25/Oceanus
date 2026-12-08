using UnityEngine;

// A fish stuck in a fishing net (made by NetTrap.AddTrappedFish). It wriggles and turns
// back and forth, with the odd distress bubble. When the net rips it darts out, then follows the
// player around as a little school for a while (so the rescue stays on screen), then swims off and fades.
// With Follow Forever (the Reef) it stays with the player until the end, where the Reef's final net
// scoops the whole school up with the player (CatchFollowers / DropFollowers, used by NetFinale).
public class TrappedFish : MonoBehaviour
{
    public float freeSpeed = 3.2f;
    public float freeSeconds = 1.8f;
    [Tooltip("Seconds a freed fish follows the player before swimming off (0 = it swims off at once).")]
    public float followSeconds = 9f;
    [Tooltip("Fastest a following fish swims (the player's dash is about 8).")]
    public float followMaxSpeed = 9f;
    [Tooltip("Follow the player for good instead of for Follow Seconds (the Reef: the school grows as you free fish).")]
    public bool followForever;

    const float WaterFallbackY = 3.095f;   // the flat surface, in a scene with no waves
    const float AirGravity = 10f;
    const float LeapSpeed = 2.5f;          // upward speed it takes to jump out

    // The freed fish following the player right now.
    static readonly System.Collections.Generic.List<TrappedFish> following = new System.Collections.Generic.List<TrappedFish>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { following.Clear(); }
    public static int FollowerCount => following.Count;

    private System.Func<Vector2> netted;   // set while a net holds this fish: where the net is

    private NetTrap net;
    private Vector3 home;
    private float phase, turnTimer, bubbleTimer;
    private int dir = 1;
    private bool facesRight = true, free;
    private Vector2 velocity;
    private float freeAge;
    private Transform leader;
    private Vector2 slot;   // its place in the school, around the player
    private SpriteRenderer sr;
    private float baseScale;

    public void Init(NetTrap owner, int facing, bool spriteFacesRight)
    {
        net = owner;
        dir = facing;
        facesRight = spriteFacesRight;
        home = transform.localPosition;
        phase = Random.value * 10f;
        turnTimer = Random.Range(0.6f, 2f);
        bubbleTimer = Random.Range(0.5f, 2.5f);
        sr = GetComponent<SpriteRenderer>();
        baseScale = Mathf.Abs(transform.localScale.y);
        // Playtest: nobody noticed the fish in the nets. A pulsing "!" bubble above it says "help me".
        GameObject m = new GameObject("Help Marker");
        marker = m.AddComponent<SpriteRenderer>();
        marker.sprite = HelpSprite();
        if (sr != null) { marker.sortingLayerID = sr.sortingLayerID; marker.sortingOrder = sr.sortingOrder + 5; }
    }

    private SpriteRenderer marker;
    static Sprite helpSprite;
    public static Sprite HelpSprite()          // (the opening uses it too: the fish noticing the shark)
    {
        if (helpSprite != null) return helpSprite;
        string[] rows = {             // pixel art: a round white bubble, navy outline, red "!", little tail
            "..#######..",
            ".#WWWWWWW#.",
            "#WWWWRWWWW#",
            "#WWWWRWWWW#",
            "#WWWWRWWWW#",
            "#WWWWRWWWW#",
            "#WWWWWWWWW#",
            "#WWWWRWWWW#",
            ".#WWWWWWW#.",
            "..###W###..",
            ".....#.....",
        };
        int h = rows.Length, w = rows[0].Length;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                t.SetPixel(x, y, c == '#' ? UIKit.Ink : c == 'W' ? Color.white : c == 'R' ? new Color(0.9f, 0.2f, 0.2f) : new Color(0, 0, 0, 0));
            }
        t.Apply();
        helpSprite = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 32f);
        return helpSprite;
    }

    void LateUpdate()
    {
        if (marker == null) return;
        if (free) { Destroy(marker.gameObject); return; }
        float t = Time.time * 3f + phase;
        marker.transform.position = transform.position + new Vector3(0f, 0.32f + Mathf.Sin(t) * 0.05f, 0f);
        float s = 1f + 0.12f * Mathf.Max(0f, Mathf.Sin(t * 2f));
        marker.transform.localScale = new Vector3(s, s, 1f);
        if (sr != null) sr.color = Color.Lerp(Color.white, new Color(1f, 1f, 0.75f), 0.35f + 0.35f * Mathf.Sin(t * 1.5f));   // a soft glow pulse
    }

    void OnDestroy()
    {
        if (marker != null) Destroy(marker.gameObject);
        following.Remove(this);
    }

    public void Free(Vector2 direction)
    {
        if (free) return;
        free = true;
        transform.SetParent(null, true);
        float s = Mathf.Abs(transform.lossyScale.y);
        baseScale = s;
        velocity = direction * freeSpeed * 0.4f;
        if (Mathf.Abs(direction.x) > 0.05f) dir = direction.x > 0f ? 1 : -1;
        Face(dir, s);
        transform.rotation = Quaternion.identity;
        INetCatchable p = net != null ? net.Player : null;
        leader = p is Component c && c != null && followSeconds > 0f ? c.transform : null;
        slot = Random.insideUnitCircle * 0.5f + new Vector2(-0.6f, 0f);
        if (leader != null && !following.Contains(this)) following.Add(this);
        // Once free it swims with the player, so it draws on the player's layer, just behind the player
        // (it kept the net's order, in front of everything, so it showed over the shelter corals).
        if (sr != null && p is Component pc && pc != null)
        {
            SpriteRenderer playerSprite = pc.GetComponentInChildren<SpriteRenderer>();
            if (playerSprite != null)
            {
                sr.sortingLayerID = playerSprite.sortingLayerID;
                sr.sortingOrder = playerSprite.sortingOrder - 1;
            }
        }
    }

    // A net closes round the player: every fish following it is caught too, and held round where() (wriggling).
    public static void CatchFollowers(System.Func<Vector2> where)
    {
        foreach (TrappedFish f in following)
        {
            if (f == null) continue;
            f.netted = where;
            f.slot = Random.insideUnitCircle * 0.38f;
            if (f.sr != null) { f.sr.sortingLayerName = "Default"; f.sr.sortingOrder = 19; }   // just behind the trawl net's mesh (Default 20)
        }
    }

    // The net bursts open: the caught followers tumble out and away from it, and fade.
    public static void DropFollowers(Vector2 from)
    {
        foreach (TrappedFish f in following)
        {
            if (f == null) continue;
            f.netted = null;
            f.leader = null;
            f.freeAge = 0f;
            Vector2 away = (Vector2)f.transform.position - from;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
            // Always out sideways and DOWN, back into the sea: the net bursts at the surface, and a fish thrown
            // upwards used to swim off into the sky as the seabird dived in.
            away = new Vector2(away.x, -Mathf.Abs(away.y) - 0.6f);
            f.velocity = away.normalized * f.freeSpeed * 0.6f + Vector2.down * 1.2f;
        }
        following.Clear();
    }

    void Update()
    {
        if (free) { Swim(); return; }

        // Struggling: quick wiggle, short tugs, and turning to face the other way now and then.
        float t = Time.time * 9f + phase;
        transform.localPosition = home + new Vector3(Mathf.Sin(t) * 0.03f * dir, Mathf.Sin(t * 1.7f) * 0.02f, 0f);
        transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 12f);
        turnTimer -= Time.deltaTime;
        if (turnTimer <= 0f)
        {
            turnTimer = Random.Range(0.8f, 2.2f);
            dir = -dir;
            Face(dir, baseScale);
        }
        bubbleTimer -= Time.deltaTime;
        if (bubbleTimer <= 0f)
        {
            bubbleTimer = Random.Range(1.2f, 3f);
            NetFX.RopeBurst(transform.position + Vector3.up * 0.15f, new Color(0.75f, 0.92f, 1f, 0.9f), 2, 0.1f);
        }
    }

    void Swim()
    {
        freeAge += Time.deltaTime;
        if (netted != null) { InNet(); return; }
        if (leader != null && (followForever || freeAge < followSeconds) && freeAge > 0.35f)
        {
            Follow();
            return;
        }
        if (leader != null && !followForever && freeAge >= followSeconds)
        {   // now swim off and fade
            freeAge = 0f;
            leader = null;
            following.Remove(this);
        }
        Vector2 heading = velocity.sqrMagnitude > 0.001f ? velocity.normalized : new Vector2(dir, 0f);
        // A fish never swims out of the water: near or above the surface it heads down.
        WaterSurface water = WaterSurface.Active;
        if (water != null && transform.position.y > WaterSurface.SurfaceY(transform.position.x, water.restY) - 0.35f)
            heading = new Vector2(heading.x, -Mathf.Max(0.5f, Mathf.Abs(heading.y))).normalized;
        velocity = Vector2.MoveTowards(velocity, heading * freeSpeed, freeSpeed * 2f * Time.deltaTime);
        transform.position += (Vector3)(velocity * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(freeAge * 14f) * 6f);
        if (sr != null)
        {
            Color c = sr.color;
            c.a = 1f - Mathf.Clamp01((freeAge - freeSeconds) / 0.6f);
            sr.color = c;
        }
        if (freeAge > freeSeconds + 0.6f) Destroy(gameObject);
    }

    // Swims after the player: its spot sits behind the player (on whichever side it's heading from),
    // with a little wander so the school doesn't look locked in place. It obeys the water like the player:
    // it can't swim up into the air, only jump there with a fast rush, and then it falls back.
    void Follow()
    {
        float dt = Time.deltaTime;
        Vector2 lead = leader.position;
        float side = leader.lossyScale.x < 0f ? -1f : 1f;   // the player faces this way
        float t = Time.time * 1.3f + phase;
        Vector2 target = lead + new Vector2(slot.x * side, slot.y) + new Vector2(Mathf.Sin(t), Mathf.Cos(t * 0.8f)) * 0.15f;
        Vector2 pos = transform.position;
        float surface = WaterSurface.SurfaceY(pos.x, WaterFallbackY);
        float half = sr != null && sr.sprite != null ? sr.sprite.bounds.extents.y * baseScale : 0.2f;
        float ceiling = surface - half * 0.75f;          // swimming: no more than the top fin above the water
        // While the player is under water the school aims below the surface too. When the player jumps, it may rush up after.
        bool leaderInAir = lead.y > WaterSurface.SurfaceY(lead.x, WaterFallbackY) + 0.1f;
        if (!leaderInAir) target.y = Mathf.Min(target.y, ceiling - 0.05f);

        if (pos.y > surface)
        {   // in the air: no swimming, only the momentum it left with and gravity
            velocity.y = Mathf.Max(velocity.y - AirGravity * dt, -8f);
            pos += velocity * dt;
        }
        else
        {
            Vector2 want = Vector2.ClampMagnitude((target - pos) * 4f, followMaxSpeed);
            velocity = Vector2.MoveTowards(velocity, want, 18f * dt);
            pos += velocity * dt;
            if (pos.y > ceiling && velocity.y < LeapSpeed)
            {   // too slow to break out: held under (eased, so a passing wave trough doesn't snap it down)
                pos.y = Mathf.MoveTowards(pos.y, ceiling, (Mathf.Abs(velocity.y) + 1.5f) * dt);
                velocity.y = Mathf.Min(velocity.y, 0f);
            }
        }
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        if (Mathf.Abs(velocity.x) > 0.3f)
        {
            int d = velocity.x > 0f ? 1 : -1;
            if (d != dir) { dir = d; Face(dir, baseScale); }
        }
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(velocity.y * 6f, -25f, 25f) * dir + Mathf.Sin(t * 9f) * 4f);
        if (sr != null) { Color c = sr.color; c.a = 1f; sr.color = c; }
    }

    // Held in the net with the player: pulled in round its centre, wriggling and turning.
    void InNet()
    {
        float dt = Time.deltaTime;
        float t = Time.time * 9f + phase;
        Vector2 target = netted() + slot + new Vector2(Mathf.Sin(t) * 0.04f, Mathf.Sin(t * 1.7f) * 0.03f);
        transform.position = Vector2.MoveTowards(transform.position, target, 7f * dt);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 14f);
        turnTimer -= dt;
        if (turnTimer <= 0f) { turnTimer = Random.Range(0.4f, 1.1f); dir = -dir; Face(dir, baseScale); }
        if (sr != null) { Color c = sr.color; c.a = 1f; sr.color = c; }
    }

    void Face(int d, float scale)
    {
        // Scale in the parent's space: undo the parent's scale while still in the net.
        float sx = scale * d * (facesRight ? 1f : -1f);
        transform.localScale = new Vector3(sx, scale, 1f);
    }
}
