using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Oceanus, phase 1: untangle her hair.
//   - Trash is snagged in five strands, with hair wound over it (it is there from the moment she appears).
//     Only the outermost piece left on a strand can be reached: it works loose and catches the light.
//   - F next to a knot starts a quick time event: press the shown directions in order, in time.
//     (Deeper knots ask for more. SPACE lets go; being hit breaks it off.)
//   - Each freed knot hurts her and her creatures come thicker. On the two side strands it also makes the
//     strand lash across the screen (OceanusHazards.Sweep); the three running upward stay where they are.
//   - Free them all to finish the phase.
// Endless (OceanusStage): the same fight with no end. Trash keeps catching in her hair again, the words grow from
// 3 letters to 10 and the creatures thicken, very gradually; fewer jellyfish; it lasts until the turtle dies.
public class OceanusPhase1 : MonoBehaviour
{
    [Header("Quick time event")]
    [Tooltip("Letters in the word for the outer knot of a strand, plus one for each layer further in.")]
    public int firstKnotKeys = 3;
    [Tooltip("Word list in Resources (one word per line, # starts a comment). Words are picked by length.")]
    public string wordFile = "Oceanus/untangle_words";
    [Tooltip("Seconds lost for a wrong letter (the word is kept, so a typo doesn't start it over).")]
    public float wrongLetterPenalty = 0.4f;
    [Tooltip("Knots that ask for this many letters or more take any word of at least this length (no exact length).")]
    public int openLengthFrom = 99;   // exact lengths now: 3, 4, then 5 letters (the innermost layer)
    public float secondsPerKey = 0.95f;
    public float extraSeconds = 1.2f;
    [Header("Reach")]
    public float reach = 1.15f;
    [Header("Endless")]
    [Tooltip("Seconds before freed hair catches trash again: at the start, and at full difficulty.")]
    public Vector2 regrowAfter = new Vector2(14f, 7f);
    [Tooltip("Share of the story's seconds per letter left at the hardest.")]
    public float fastestTyping = 0.7f;
    public string longWordFile = "Oceanus/endless_words";
    [System.NonSerialized] public bool endless;

    // How far Endless has got: 0 as it starts, 1 = as hard as the story gets (about 40 words), and on past that.
    float survived;
    float Heat => (freed + survived / 20f) / 45f;

    // Strand paths in the drawing's pixels (640 x 360), from the scalp outwards, and how far along
    // each knot sits (outermost first). The right side mirrors the left. The outer knots sit well in from
    // the strand ends, so the trash stays clear of the screen edges and her bar (it used to be at
    // 0.86 / 0.85 / 0.9, out where the hair leaves the screen).
    class Strand
    {
        public Vector2[] path;
        public float[] knots;
        public bool lashes;                  // a freed knot on it swings the strand across the screen
        public readonly List<Knot> list = new List<Knot>();
    }

    class Knot
    {
        public Strand strand;
        public int depth;                    // 0 = outermost
        public Vector2 art;
        public bool free;
        public Transform root;
        public SpriteRenderer trash, shade, tangle, glint, glint2;
        public float shake, tilt, offset;
        public float born = -10f, regrowAt;      // Endless: when it caught again / catches again
    }

    readonly List<Strand> strands = new List<Strand>();
    readonly List<Knot> knots = new List<Knot>();
    List<Sprite> pieces;                     // what a knot is dressed from
    Color32[] drawing;
    Sprite star;
    float artPixel;
    int dressed;
    OceanusRig rig;
    TurtleController turtle;
    OceanusHazards hazards;
    OceanusSnacks snacks;
    BossBar bossBar;
    int freed;
    bool playing, busy;

    Canvas hud;
    RectTransform shieldFill, healthFill, qteRoot, prompt;
    Text counter, hint;
    static bool seenIntro => Tutorials.Seen("oceanus.gallery");   // the how-to cards show once, ever


    public TurtleController Turtle => turtle;
    // The fight has begun (before that the knots only hang in her hair).
    public bool Started { get; private set; }

    // Runs the whole phase; finishes when her hair is free. (If the turtle dies, the Game Over menu
    // takes over and this never finishes.)
    // Share of the knots freed (for the journey card).
    public float StoryProgress => knots.Count > 0 ? freed / (float)knots.Count : 0f;

    public static readonly Vector2 StartSpot = new Vector2(-6.5f, -3.4f) * OceanusStage.WorldScale;

    // `swimmer`: the turtle already in the scene (after the descent), or null for a new one.
    [System.NonSerialized] public bool lastPieceOnly;      // testing: every piece but one is already freed

    public IEnumerator Run(OceanusRig puppet, TurtleController swimmer = null)
    {
        Prepare(puppet);
        Started = true;
        turtle = swimmer != null ? swimmer : TurtleController.Create(StartSpot, transform);
        turtle.transform.SetParent(transform, true);
        turtle.autoTarget = null;
        turtle.safe = true;
        hazards = gameObject.AddComponent<OceanusHazards>();
        hazards.Init(turtle);
        snacks = gameObject.AddComponent<OceanusSnacks>();
        snacks.Init(turtle);
        GameOverMenu.CreateRuntime(turtle.Health, "Oceanus/eyes");
        if (endless)
        {
            BossAssist.Clear();                            // Endless is the same for everyone
            snacks.first = 10f;
            snacks.bagChance = 0.55f;
            snacks.jellyShield = 10f;
            PaceSnacks();
        }
        else turtle.Health.OnDied += BossAssist.Died;      // keep dying and the fight eases
        BuildHud();
        turtle.Hurt += () => { if (rig != null) rig.Anger(0.35f); };

        OceanusFinale.WarmImpact();                          // the last word's picture, made while nothing is moving
        // Her own music (Resources/Music/oceanus_fight), in as soon as the fight's tutorial cards (or the fight itself) begin;
        // the chase theme if it is missing.
        AudioClip fightMusic = AudioManager.Track("oceanus_fight");
        OceanusDescent.TalkSounding = false;                 // the whale's calls end with her talk music
        if (fightMusic != null) AudioManager.FadeMusicTo(fightMusic, 0.5f, 0.2f); else AudioManager.PlayChaseMusic();
        if (lastPieceOnly) LeaveOnePiece();
        else yield return Intro();
        playing = true;
        if (!lastPieceOnly) { turtle.safe = false; hazards.Begin(); snacks.Begin(); }     // the test is left in peace
        if (bossBar != null) bossBar.Appear();

        while (endless || freed < knots.Count)             // (Endless never gets past here)
        {
            if (endless && !turtle.IsDead) { survived += Time.deltaTime; Regrow(); }
            yield return null;
        }

        // Done. No fanfare: the last word cuts straight to the finale (an impact frame, then the dark).
        playing = false;
        turtle.safe = true;
        hazards.End();
        snacks.End();
        BossAssist.Clear();
        if (prompt != null) prompt.gameObject.SetActive(false);
        AudioManager.FadeOutMusic(0.05f, false);
    }

    public const string LastWord = "ATONE";
    // The typing game's colours, taken from what is on screen: her blues and white, the orange of the main
    // character's soul for the key to press next, the red of the HP bar for a mistake and the time running out.
    public static readonly Color KeyIdle = new Color(0.09f, 0.29f, 0.61f, 1f);      // her line blue
    public static readonly Color KeyDone = new Color(0.82f, 0.88f, 0.98f, 1f);      // her palest blue-white
    public static readonly Color KeyNext = new Color(1f, 0.62f, 0.16f, 1f);         // the soul
    public static readonly Color KeyRed = new Color(0.95f, 0.30f, 0.47f, 1f);       // HP
    // Where on the screen (0..1) the last word was typed: the finale's impact frames strike there.
    public static Vector2 LastWordSpot = new Vector2(0.5f, 0.5f);

    // Testing (Oceanus > Play > The Last ATONE): frees all but the last strand's innermost piece and puts
    // the turtle beside it.
    void LeaveOnePiece()
    {
        for (int i = 0; i < knots.Count - 1; i++)
        {
            knots[i].free = true;
            knots[i].root.gameObject.SetActive(false);
        }
        freed = Mathf.Max(0, knots.Count - 1);
        if (knots.Count > 0) turtle.transform.position = knots[knots.Count - 1].root.position + new Vector3(0f, -0.7f, 0f);
    }

    // ------------------------------------------------------------------ setting up
    // Puts the trash in her hair. OceanusStage calls this as she appears; Run does if nobody has.
    public void Prepare(OceanusRig puppet)
    {
        if (knots.Count > 0 || puppet == null) return;
        rig = puppet;
        BuildStrands();
        BuildKnots();
        PlaceKnots();
    }

    void BuildStrands()
    {
        Strand top = new Strand
        {
            path = new[] { new Vector2(320, 128), new Vector2(320, 92), new Vector2(321, 62), new Vector2(320, 34) },
            knots = new[] { 0.62f, 0.28f }
        };
        Strand upper = new Strand
        {
            path = new[] { new Vector2(272, 132), new Vector2(232, 113), new Vector2(197, 95), new Vector2(183, 64), new Vector2(166, 36), new Vector2(150, 24) },
            knots = new[] { 0.6f, 0.42f, 0.22f }
        };
        Strand wavy = new Strand
        {
            path = new[] { new Vector2(255, 175), new Vector2(225, 163), new Vector2(195, 182), new Vector2(150, 204), new Vector2(118, 185),
                           new Vector2(110, 142), new Vector2(82, 112), new Vector2(42, 112), new Vector2(26, 120) },
            knots = new[] { 0.74f, 0.4f },
            lashes = true                    // only the side locks; the three running upward stay put
        };
        strands.Add(top);
        foreach (Strand left in new[] { upper, wavy })
        {
            strands.Add(left);
            Strand right = new Strand { path = new Vector2[left.path.Length], knots = left.knots, lashes = left.lashes };
            for (int i = 0; i < left.path.Length; i++) right.path[i] = new Vector2(640f - left.path[i].x, left.path[i].y);
            strands.Add(right);
        }
    }

    static Vector2 Along(Vector2[] path, float share)
    {
        float total = 0f;
        for (int i = 1; i < path.Length; i++) total += Vector2.Distance(path[i - 1], path[i]);
        float want = total * Mathf.Clamp01(share);
        for (int i = 1; i < path.Length; i++)
        {
            float step = Vector2.Distance(path[i - 1], path[i]);
            if (want <= step) return Vector2.Lerp(path[i - 1], path[i], step > 0f ? want / step : 0f);
            want -= step;
        }
        return path[path.Length - 1];
    }

    // Each piece of trash, back to front: its shadow on her hair, the piece itself, the locks of hair
    // wound across it (pointing the way that strand runs), and a glint.
    void BuildKnots()
    {
        pieces = new List<Sprite>();
        for (int i = 0; i < 4; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/trash_" + i);
            if (t != null) pieces.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / 1.15f, 0, SpriteMeshType.FullRect));
        }
        // The size of one pixel of her drawing, so the wound hair is drawn as blocky as the rest.
        artPixel = Vector2.Distance(rig.ArtToWorld(Vector2.zero, 3), rig.ArtToWorld(new Vector2(100f, 0f), 3)) / 100f;
        if (artPixel < 0.01f || artPixel > 0.15f) artPixel = 0.0297f * OceanusStage.WorldScale;
        drawing = Drawing();
        star = Glint(1f / artPixel);
        foreach (Strand s in strands)
            for (int depth = 0; depth < s.knots.Length; depth++)
            {
                Knot k = new Knot { strand = s, depth = depth, art = Along(s.path, s.knots[depth]) };
                Dress(k);
                s.list.Add(k);
                knots.Add(k);
            }
    }

    // The next piece of trash, hung in its place.
    void Dress(Knot k)
    {
        int n = dressed++;
        Strand s = k.strand;
        k.root = new GameObject("Knot").transform;
        k.root.SetParent(transform, false);
        Sprite piece = pieces.Count > 0 ? pieces[n % pieces.Count] : star;
        k.tilt = Random.Range(-35f, 35f);
        k.offset = n * 0.37f;
        // Some pieces are tucked into the lower layers of her hair, in the cracks, behind the front locks.
        int tuck = 0;     // (tucking pieces under the front hair hid them completely: all stay in view)
        k.shade = Piece(k.root, piece, 43 + tuck, Vector3.one * 1.04f);
        k.trash = Piece(k.root, piece, 44 + tuck, Vector3.one);
        k.tangle = Piece(k.root, Tangle(11 + n * 13, 1f / artPixel, HairColour(drawing, k.art)), 45 + tuck, Vector3.one);
        Vector2 way = Along(s.path, s.knots[k.depth] + 0.06f) - Along(s.path, s.knots[k.depth] - 0.06f);
        float along = Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg;
        if (along > 90f) along -= 180f; else if (along < -90f) along += 180f;      // either way along the strand
        k.tangle.transform.localRotation = Quaternion.Euler(0f, 0f, along);
        k.glint = Piece(k.root, star, 46 + tuck, Vector3.one);
        k.glint.transform.localPosition = new Vector3(0.14f, 0.2f, 0f);
        k.glint2 = Piece(k.root, star, 46 + tuck, Vector3.one);                 // a smaller second sparkle, opposite corner
        k.glint2.transform.localPosition = new Vector3(-0.16f, -0.1f, 0f);
    }

    // Endless: freed hair catches something again after a while, sooner if there is little left to untangle.
    void Regrow()
    {
        int left = 0;
        Knot next = null;
        foreach (Knot k in knots)
        {
            if (!k.free) { left++; continue; }
            if (Time.time >= k.regrowAt)
            {
                k.free = false;
                Dress(k);
                k.born = Time.time;
                NetFX.RopeBurst(rig.ArtToWorld(k.art, 3), new Color(0.6f, 0.72f, 1f), 10, 0.5f);
                AudioManager.Sfx("trash_loose", 0.45f, 0.08f, 0.2f);
                left++;
            }
            else if (next == null || k.regrowAt < next.regrowAt) next = k;
        }
        if (left < 3 && next != null) next.regrowAt = Mathf.Min(next.regrowAt, Time.time + 2f);
    }

    void PaceSnacks() => snacks.every = Vector2.Lerp(new Vector2(12f, 18f), new Vector2(18f, 26f), Heat);     // fewer and fewer

    SpriteRenderer Piece(Transform parent, Sprite s, int order, Vector3 scale)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject("part").AddComponent<SpriteRenderer>());
        r.transform.SetParent(parent, false);
        r.transform.localScale = scale;
        r.sprite = s;
        r.sortingOrder = order;
        return r;
    }

    // Loose strands from the lock the piece is caught in, snagged across it: they leave the hair on one
    // side, cross the front at a slant and sink back into it on the other, in the colour of the hair there
    // with her dark line round them. Uneven on purpose, so they never close into a loop round the piece.
    // (Pointing along x; BuildKnots turns it the way the strand runs.)
    static Sprite Tangle(int seed, float pixelsPerUnit, Color32 hair)
    {
        const int w = 68, h = 44;
        var line = new Color32(23, 74, 156, 255);
        Color32 light = Color32.Lerp(hair, new Color32(235, 242, 255, 255), 0.45f);
        var random = new System.Random(seed);
        float Jitter(float by) => ((float)random.NextDouble() * 2f - 1f) * by;
        float upsideDown = random.Next(2) == 0 ? 1f : -1f;
        var px = new Color32[w * h];
        // Each strand: the heights of its four curve points (left end to right end, pixels up), and half width.
        float[,] strands = { { 6f, 9f, -13f, -6f, 2.5f },      // the main one, slanting across the middle
                             { -9f, -15f, -9f, -2f, 1.5f },    // a second, low down
                             { -1f, 15f, 12f, -8f, 0.6f } };   // one fine hair thrown over the top
        for (int i = 0; i < strands.GetLength(0); i++)
        {
            float reach = i == 2 ? 19f + Jitter(3f) : 30f - Mathf.Abs(Jitter(3f));
            var a = new Vector2(-reach, upsideDown * (strands[i, 0] + Jitter(2f)));
            var b = new Vector2(-reach * 0.3f + Jitter(5f), upsideDown * (strands[i, 1] + Jitter(3f)));
            var c = new Vector2(reach * 0.3f + Jitter(5f), upsideDown * (strands[i, 2] + Jitter(3f)));
            var d = new Vector2(reach, upsideDown * (strands[i, 3] + Jitter(2f)));
            float wide = strands[i, 4];
            for (int pass = 0; pass < 2; pass++)
                for (int step = 0; step <= 220; step++)
                {
                    float t = step / 220f, u = 1f - t;
                    Vector2 p = a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t) + new Vector2(w * 0.5f, h * 0.5f);
                    float end = Mathf.Min(t, u);
                    // Thin where it leaves the hair, full across the piece.
                    float r = Mathf.Max(0.5f, wide * Mathf.SmoothStep(0.15f, 1f, end / 0.38f)) + (pass == 0 ? 1f : 0f);
                    for (int y = Mathf.FloorToInt(p.y - r); y <= Mathf.CeilToInt(p.y + r); y++)
                        for (int x = Mathf.FloorToInt(p.x - r); x <= Mathf.CeilToInt(p.x + r); x++)
                        {
                            if (x < 0 || y < 0 || x >= w || y >= h) continue;
                            var off = new Vector2(x + 0.5f, y + 0.5f) - p;
                            if (off.sqrMagnitude > r * r) continue;
                            // The line gives out at the very ends, so the strand melts into the lock.
                            if (pass == 0 && end < 0.14f && ((x + y) & 1) != 0) continue;
                            bool lit = off.y > wide * 0.3f && end > 0.2f && ((x + y) & 1) == 0;     // dotted light, like her shading
                            px[y * w + x] = pass == 0 ? line : lit ? light : hair;
                        }
                }
        }
        Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(px);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    // The flat drawing's pixels (640 x 360, bottom row first), or null: read back from the graphics card,
    // since the picture isn't kept readable.
    static Color32[] Drawing()
    {
        Texture2D art = Resources.Load<Texture2D>("Oceanus/oceanus_0");
        if (art == null) return null;
        RenderTexture copy = RenderTexture.GetTemporary(640, 360, 0, RenderTextureFormat.ARGB32);
        RenderTexture before = RenderTexture.active;
        Graphics.Blit(art, copy);
        RenderTexture.active = copy;
        Texture2D read = new Texture2D(640, 360, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
        read.Apply();
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(copy);
        Color32[] pixels = read.GetPixels32();
        Destroy(read);
        return pixels;
    }

    // The colour her hair mostly is round a point of the drawing (leaving out the dark lines).
    static Color32 HairColour(Color32[] drawing, Vector2 art)
    {
        var found = new Color32(123, 166, 232, 255);
        if (drawing == null) return found;
        var counts = new Dictionary<int, int>();
        int most = 0;
        for (int y = -8; y <= 8; y++)
            for (int x = -8; x <= 8; x++)
            {
                int ax = Mathf.Clamp((int)art.x + x, 0, 639), ay = Mathf.Clamp((int)art.y + y, 0, 359);
                Color32 c = drawing[(359 - ay) * 640 + ax];
                if (c.r + c.g + c.b < 330) continue;
                int key = c.r << 16 | c.g << 8 | c.b;
                counts.TryGetValue(key, out int n);
                counts[key] = ++n;
                if (n > most) { most = n; found = new Color32(c.r, c.g, c.b, 255); }
            }
        return found;
    }

    // A small four-pointed glint.
    static Sprite Glint(float pixelsPerUnit)
    {
        const int n = 11;
        Texture2D texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Abs(x - n / 2), dy = Mathf.Abs(y - n / 2);
                float a = dx == 0 || dy == 0 ? 1f - Mathf.Max(dx, dy) / (n * 0.5f + 0.5f) : dx <= 1 && dy <= 1 ? 0.7f : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    // Keeps the knots on the moving hair, appearing out of the dark with her.
    void PlaceKnots()
    {
        Camera cam = Camera.main;
        float edgeY = OceanusStage.ViewSize - 0.65f, edgeX = OceanusStage.ViewSize * (cam != null ? cam.aspect : 16f / 9f) - 0.65f;
        float seen = rig.Revealed, time = Time.time;
        foreach (Knot k in knots)
        {
            if (k.free) continue;
            Vector3 at = rig.ArtToWorld(k.art, 3);
            // The hair swings wide: a knot near the edge stays on screen.
            at = new Vector3(Mathf.Clamp(at.x, -edgeX, edgeX),
                             Mathf.Clamp(at.y, -edgeY, BossBar.Enabled && !endless ? BossBar.KnotCeiling(at.x, edgeY) : edgeY), at.z);   // clear of her bar
            k.shake = Mathf.MoveTowards(k.shake, 0f, Time.deltaTime * 3f);
            k.root.position = at + (Vector3)(Random.insideUnitCircle * 0.08f * k.shake);
            bool open = Reachable(k);
            float grow = Mathf.Clamp01((time - k.born) / 0.45f);       // (Endless: it pops back into her hair)
            k.root.localScale = Vector3.one * ((open ? 1f : 0.8f) * (grow + 0.35f * Mathf.Sin(grow * Mathf.PI)));
            // A loose piece rocks in the water; one deeper in is held still and in shadow.
            float rock = open ? Mathf.Sin(time * 2.1f + k.offset * 5f) * 7f : 0f;
            k.trash.transform.localRotation = Quaternion.Euler(0f, 0f, k.tilt + rock);
            k.shade.transform.localRotation = k.trash.transform.localRotation;
            k.shade.transform.localPosition = new Vector3(0.08f, -0.1f, 0f);
            k.trash.color = Out(open ? new Color(0.95f, 0.96f, 1f, 1f) : new Color(0.62f, 0.68f, 0.93f, 1f), seen);
            k.tangle.color = Out(open ? Color.white : new Color(0.86f, 0.9f, 1f, 1f), seen);
            k.shade.color = Out(new Color(0.05f, 0.09f, 0.34f, 0.55f), seen);
            // The light keeps catching a piece that can be pulled free (user: make the shiny trash more
            // noticeable): a big glint about once a second, a smaller one in between, and the piece swells a little
            // with each glint. Still no halo or rings (2026-11-27 decision).
            float turn = Mathf.Repeat(time * 0.9f + k.offset, 1f);
            float flash = open && turn < 0.35f ? Mathf.Sin(turn / 0.35f * Mathf.PI) : 0f;
            float turn2 = Mathf.Repeat(turn + 0.5f, 1f);
            float flash2 = open && turn2 < 0.3f ? Mathf.Sin(turn2 / 0.3f * Mathf.PI) : 0f;
            k.glint.color = new Color(1f, 1f, 1f, flash * seen);
            k.glint.transform.localScale = Vector3.one * (0.7f + 1.1f * flash);
            k.glint.transform.localRotation = Quaternion.Euler(0f, 0f, flash * 25f);
            k.glint2.color = new Color(1f, 1f, 1f, 0.85f * flash2 * seen);
            k.glint2.transform.localScale = Vector3.one * (0.4f + 0.6f * flash2);
            if (open) k.trash.transform.localScale = Vector3.one * (1f + 0.1f * flash);
            k.shade.transform.localScale = k.trash.transform.localScale * 1.04f;
        }
    }

    // A colour as seen when she has come this far out of the dark.
    Color Out(Color c, float seen)
    {
        Color mixed = Color.Lerp(rig.dim, c, seen);
        mixed.a = c.a * Mathf.Clamp01(seen * 1.4f);
        return mixed;
    }

    bool Reachable(Knot k)
    {
        if (k.free) return false;
        for (int i = 0; i < k.depth; i++) if (!k.strand.list[i].free) return false;
        return true;
    }

    // ------------------------------------------------------------------ HUD
    void BuildHud()
    {
        hud = UIKit.NewCanvas("Boss HUD", 120, transform);
        if (TideGauge.Enabled)
        {
            RectTransform holder = UIKit.Rect("Gauge", hud.transform);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0f, 1f);       // where the player's bar always is
            holder.sizeDelta = new Vector2(416f, 136f);
            holder.anchoredPosition = new Vector2(34f, -24f);
            TideGauge.Create(holder, () => turtle.Health.Fraction, () => turtle.Shield / Mathf.Max(1f, turtle.maxShield)).owner = turtle.Health;
        }
        else
        {
            shieldFill = Bar("SHIELD", 96f, new Color(0.55f, 0.82f, 1f, 1f));
            healthFill = Bar("HP", 48f, new Color(0.96f, 0.42f, 0.62f, 1f));
        }

        // Her bar, bottom centre: what is left of the trash. (BossBar.Enabled off: the old count at the bottom.)
        if (BossBar.Enabled && !endless) bossBar = BossBar.Create(hud.transform, () => 1f - StoryProgress, "OCEANUS", 1, 1, true);          // one fight: no phase count

        counter = UIKit.Text("Knots", hud.transform, "", 28, Color.white);
        counter.enabled = bossBar == null;
        counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        counter.rectTransform.sizeDelta = new Vector2(600f, 40f);
        counter.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        Edge(counter);
        hint = UIKit.Text("Hint", hud.transform, "WASD swim    SPACE dash    F untangle", 18, new Color(0.85f, 0.93f, 1f, 1f));
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 1f);   // top right: her bar has the bottom
        hint.rectTransform.pivot = new Vector2(1f, 0.5f);
        hint.rectTransform.sizeDelta = new Vector2(760f, 30f);
        hint.rectTransform.anchoredPosition = new Vector2(-40f, -44f);
        hint.alignment = TextAnchor.MiddleRight;
        Edge(hint);

        Image key = UIKit.Box("Prompt", hud.transform, new Vector2(64f, 60f), Vector2.zero, KeyNext, 5f, out Image border);
        Text f = UIKit.Text("F", key.rectTransform, "F", 28, Color.white);
        UIKit.Stretch(f.rectTransform);
        prompt = border.rectTransform;
        prompt.gameObject.SetActive(false);
    }

    static void Edge(Text t)
    {
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
    }

    RectTransform Bar(string label, float fromBottom, Color color)
    {
        Text t = UIKit.Text(label, hud.transform, label, 20, Color.white, TextAnchor.MiddleLeft);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;     // bottom-left corner
        t.rectTransform.pivot = new Vector2(0f, 0.5f);
        t.rectTransform.sizeDelta = new Vector2(140f, 30f);
        t.rectTransform.anchoredPosition = new Vector2(40f, fromBottom);
        Edge(t);
        Image back = UIKit.Image(label + " Back", hud.transform, new Color(0.05f, 0.04f, 0.22f, 0.95f));
        RectTransform b = back.rectTransform;
        b.anchorMin = b.anchorMax = Vector2.zero;
        b.pivot = new Vector2(0f, 0.5f);
        b.sizeDelta = new Vector2(310f, 30f);
        b.anchoredPosition = new Vector2(180f, fromBottom);
        Image fill = UIKit.Image("Fill", b, color);
        RectTransform f = fill.rectTransform;
        f.anchorMin = new Vector2(0f, 0f); f.anchorMax = new Vector2(1f, 1f);
        f.offsetMin = new Vector2(4f, 4f); f.offsetMax = new Vector2(-4f, -4f);
        return f;
    }

    Vector2 ToHud(Vector3 world)
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector2.zero;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hud.transform, cam.WorldToScreenPoint(world), null, out Vector2 local);
        return local;
    }

    // ------------------------------------------------------------------ cards
    IEnumerator Intro()
    {
        if (seenIntro || endless) yield break;                  // no banner: the fight just starts
        Tutorials.Mark("oceanus.gallery");
        Catalog.Discover("deepsea", null, true);
        // Three clips to page through (A / D), then ENTER starts the fight.
        ClipCard cards = ClipCard.Create(transform, 150, "untangle", "snacks", "dangers");
        if (cards == null) yield break;
        turtle.locked = true;                                   // A and D turn the pages, not the turtle
        yield return cards.Run();
        turtle.locked = false;
    }

    // ------------------------------------------------------------------ every frame
    void LateUpdate()
    {
        if (rig == null) return;
        PlaceKnots();
        if (turtle == null || hazards == null || hud == null) return;
        Camera cam = Camera.main;
        if (cam != null)
        {
            // She watches the turtle.
            Vector2 half = new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize);
            rig.lookAt = new Vector2(turtle.Position.x / half.x, turtle.Position.y / half.y);
        }
        hazards.Progress = endless ? Mathf.Clamp01(Heat) : knots.Count > 0 ? freed / (float)knots.Count : 0f;
        hazards.Overtime = endless ? Mathf.Clamp((Heat - 1f) * 0.35f, 0f, 0.8f) : 0f;
        if (endless) PaceSnacks();

        if (shieldFill != null) shieldFill.anchorMax = new Vector2(Mathf.Clamp01(turtle.Shield / Mathf.Max(1f, turtle.maxShield)), 1f);
        if (healthFill != null) healthFill.anchorMax = new Vector2(Mathf.Clamp01(turtle.Health.Fraction), 1f);
        if (endless)
        {
            int seconds = EndlessRun.Get("time");
            counter.text = "TRASH FREED " + freed + "    " + seconds / 60 + ":" + (seconds % 60).ToString("00");
        }
        else counter.text = "KNOTS " + freed + "/" + knots.Count;
        if (hint != null && playing && Time.timeSinceLevelLoad > 40f) hint.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(hint.color.a, 0f, Time.deltaTime));

        Knot nearest = null;
        float best = reach;
        foreach (Knot k in knots)
        {
            if (!Reachable(k)) continue;
            float d = Vector2.Distance(turtle.Position, k.root.position);
            if (d < best) { best = d; nearest = k; }
        }

        bool can = playing && !busy && !turtle.IsDead && !turtle.trapped && Time.timeScale > 0f && nearest != null;
        prompt.gameObject.SetActive(can);
        if (can || busy) CatalogUI.ClaimF();        // a catalogue note on screen must not open on this F (or an F in a word)
        if (can)
        {
            Vector2 above = ToHud(nearest.root.position);
            float top = ((RectTransform)hud.transform).rect.height * 0.5f;
            prompt.anchoredPosition = above + new Vector2(0f, above.y > top - 160f ? -96f : 92f);   // under, near the top
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) StartCoroutine(Untangle(nearest));
        }
    }

    // ------------------------------------------------------------------ the word list
    // Resources/Oceanus/untangle_words.txt: one word per line, letters only (anything else is dropped),
    // "#" starts a comment. Add or remove words freely; a knot asks for a word of its length, or the
    // closest length the list has.
    static List<string> words;
    static readonly string[] FallbackWords = { "SEA", "REEF", "WAVE", "CORAL", "OCEAN", "PLASTIC" };
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetWords() => words = null;   // re-read the file every Play (domain reload is off)

    string PickWord(int length)
    {
        if (words == null)
        {
            words = new List<string>();
            // (the long list only matters to Endless: the story asks for lengths the first list has)
            foreach (string listed in new[] { wordFile, longWordFile })
            {
                TextAsset file = Resources.Load<TextAsset>(listed);
                if (file == null) continue;
                foreach (string raw in file.text.Split('\n'))
                {
                    string line = raw;
                    int hash = line.IndexOf('#');
                    if (hash >= 0) line = line.Substring(0, hash);
                    var clean = new System.Text.StringBuilder();
                    foreach (char ch in line.ToUpperInvariant()) if (ch >= 'A' && ch <= 'Z') clean.Append(ch);
                    if (clean.Length > 0) words.Add(clean.ToString());
                }
            }
            if (words.Count == 0) { Debug.LogWarning("OceanusPhase1: no words in Resources/" + wordFile + ".txt, using a few defaults."); words.AddRange(FallbackWords); }
        }
        var pool = new List<string>();
        // From 4 letters up there is no exact length: any word of 4 letters or more can come up.
        if (length >= openLengthFrom)
            foreach (string w in words) if (w.Length >= openLengthFrom) pool.Add(w);
        if (pool.Count == 0)
        {
            int best = int.MaxValue;
            foreach (string w in words) best = Mathf.Min(best, Mathf.Abs(w.Length - length));
            foreach (string w in words) if (Mathf.Abs(w.Length - length) == best) pool.Add(w);
        }
        if (pool.Count > 1) pool.Remove(lastPicked);       // not the same word twice running
        return lastPicked = pool[Random.Range(0, pool.Count)];
    }
    string lastPicked;

    // The letter key pressed this frame (A-Z), or '\0'.
    static char LetterPressed(Keyboard kb)
    {
        for (int i = 0; i < 26; i++)
            if (kb[(Key)((int)Key.A + i)].wasPressedThisFrame) return (char)('A' + i);
        return '\0';
    }

    // ------------------------------------------------------------------ the quick time event
    IEnumerator Untangle(Knot k)
    {
        busy = true;
        turtle.locked = true;
        prompt.gameObject.SetActive(false);
        bool hit = false;
        System.Action broken = () => hit = true;
        turtle.Hurt += broken;

        // A word from the dictionary file to type, longer for knots deeper in the hair.
        int lastLayer = k.strand.knots.Length - 1;
        int length = endless ? Mathf.Clamp(3 + freed / 10 + (k.depth > 0 ? 1 : 0), 3, 10)     // one letter longer every ten words
                             : k.depth == 0 ? 3 : k.depth == lastLayer ? 5 : 4;          // 3, 4, and 5 letters only for the innermost layer
        string word = PickWord(length);
        if (!endless && knots.Count - freed == 1) word = LastWord;                   // the very last piece is always this word
        int count = word.Length;

        qteRoot = UIKit.Rect("Quick Time Event", hud.transform);
        qteRoot.anchorMin = qteRoot.anchorMax = new Vector2(0.5f, 0.5f);
        var faces = new Image[count];
        var marks = new Text[count];
        for (int i = 0; i < count; i++)
        {
            faces[i] = UIKit.Box("Key", qteRoot, new Vector2(76f, 72f), new Vector2((i - (count - 1) * 0.5f) * 96f, 0f), KeyIdle, 5f, out Image b);   // (10 letters: 940 wide, fits)
            marks[i] = UIKit.Text("Letter", faces[i].rectTransform, word[i].ToString(), 30, Color.white);
            UIKit.Stretch(marks[i].rectTransform);
        }
        Image back = UIKit.Image("Timer Back", qteRoot, new Color(0.05f, 0.04f, 0.22f, 0.95f));
        UIKit.Center(back.rectTransform, new Vector2(count * 96f - 20f, 10f), new Vector2(0f, -56f));
        Image fill = UIKit.Image("Timer", back.rectTransform, KeyRed);
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = new Vector2(2f, 2f); fill.rectTransform.offsetMax = new Vector2(-2f, -2f);

        float perKey = secondsPerKey * (endless ? Mathf.Lerp(1f, fastestTyping, Heat / 1.5f) : 1f);
        float total = (extraSeconds + perKey * count) * BossAssist.Ease(BossAssist.typing), left = total;
        int done = 0;
        float wrong = 0f;
        bool letGo = false;
        yield return null;       // the F press doesn't count
        while (done < count && left > 0f && !hit && !letGo && !turtle.IsDead && !turtle.trapped)
        {
            if (Time.timeScale > 0f)
            {
                left -= Time.deltaTime;
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    char pressed = LetterPressed(kb);
                    if (kb.spaceKey.wasPressedThisFrame) letGo = true;
                    else if (pressed == word[done]) { done++; if (endless) EndlessRun.Add("letters"); k.shake = 1f; AudioManager.Sfx("ui_hover", 0.7f, 0.05f, 0.02f); }
                    else if (pressed != '\0') { left -= wrongLetterPenalty; wrong = 1f; AudioManager.Sfx("eat_trash", 0.6f, 0.05f, 0.1f); }
                }
            }
            wrong = Mathf.MoveTowards(wrong, 0f, Time.deltaTime * 4f);
            for (int i = 0; i < count; i++)
            {
                faces[i].color = i < done ? KeyDone : i == done ? KeyNext : KeyIdle;
                if (wrong > 0.4f) faces[i].color = KeyRed;
                marks[i].color = i < done && wrong <= 0.4f ? KeyIdle : Color.white;
                faces[i].rectTransform.parent.localScale = Vector3.one * (i == done ? 1.12f : 1f);
            }
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(left / total), 1f);
            Vector2 at = ToHud(k.root.position) + new Vector2(0f, -120f);
            RectTransform canvas = (RectTransform)hud.transform;
            float halfW = canvas.rect.width * 0.5f - count * 48f - 20f, halfH = canvas.rect.height * 0.5f - 110f;
            qteRoot.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -halfW, halfW) + Mathf.Sin(Time.time * 60f) * 10f * wrong,
                                                   Mathf.Clamp(at.y, -halfH, halfH));
            yield return null;
        }

        turtle.Hurt -= broken;
        if (!endless && done >= count && knots.Count - freed == 1)
        {
            Vector2 screen = ((RectTransform)hud.transform).rect.size;     // as parts of the screen, so any canvas can find it again
            LastWordSpot = new Vector2(0.5f + qteRoot.anchoredPosition.x / screen.x, 0.5f + qteRoot.anchoredPosition.y / screen.y);
        }
        Destroy(qteRoot.gameObject);
        turtle.locked = false;
        if (done >= count)
        {
            if (endless) { EndlessRun.Add("words"); EndlessRun.Max("longest", count); }
            Free(k);
        }
        else if (left <= 0f)
        {
            NetFX.Popup(k.root.position + Vector3.up * 0.7f, "TANGLED!", new Color(1f, 0.55f, 0.8f));
            hazards.SpawnBubble();
        }
        yield return null;       // a SPACE that let go shouldn't also be read this frame
        busy = false;
    }

    void Free(Knot k)
    {
        k.free = true;
        freed++;
        if (endless) k.regrowAt = Time.time + Mathf.Lerp(regrowAfter.x, regrowAfter.y, Heat) * Random.Range(0.85f, 1.15f);
        Vector3 at = k.root.position;
        NetFX.RopeBurst(at, new Color(0.7f, 0.82f, 1f), 18, 0.8f);
        NetFX.Popup(at + Vector3.up * 0.7f, "FREED!", new Color(0.75f, 1f, 0.9f));
        AudioManager.Sfx("net_break", 0.85f, 0.06f, 0.1f);
        StartCoroutine(Discard(k));
        rig.Anger(2f);
        rig.Tug(k.art, 3);                // the lock it was torn out of whips and settles
        if ((!endless && freed >= knots.Count) || !k.strand.lashes) return;

        // That strand lashes out from the side it hung on, round through the lower water.
        Vector2 pivot = rig.ArtToWorld(k.strand.path[0], 2);
        Vector2 hung = (Vector2)at - pivot;
        float start = Mathf.Atan2(hung.y, hung.x) * Mathf.Rad2Deg;
        float side = Mathf.Abs(hung.x) < 0.8f * OceanusStage.WorldScale ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(hung.x);
        float finish = side < 0f ? 295f : -115f;
        // Her own lock swings (rope hair), out and down its own side so it crosses the open water, not her face.
        if (hazards.SweepLock(rig, k.art, side < 0f ? 232f : -52f, side)) return;
        if (side < 0f && start < 0f) start += 360f;
        hazards.Sweep(pivot, start, finish - start);
    }

    // The piece of trash tumbles away, and the hair that held it slips off.
    IEnumerator Discard(Knot k)
    {
        Transform root = k.root;             // kept: in Endless the knot is dressed again later
        SpriteRenderer piece = k.trash, tangle = k.tangle;
        k.shade.enabled = false;
        k.glint.enabled = false;
        if (k.glint2 != null) k.glint2.enabled = false;
        Transform held = tangle.transform;
        held.SetParent(transform, true);
        Vector3 size = held.localScale, velocity = new Vector3(Random.Range(-1.5f, 1.5f), -0.5f, 0f);
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            velocity.y -= 3f * Time.deltaTime;
            root.position += velocity * Time.deltaTime;
            root.Rotate(0f, 0f, 220f * Time.deltaTime);
            piece.color = new Color(1f, 1f, 1f, 1f - t / 1.6f);
            float slip = Mathf.Clamp01(t / 0.45f);
            held.localScale = Vector3.Scale(size, new Vector3(1f + 0.35f * slip, 1f - 0.7f * slip, 1f));
            tangle.color = new Color(1f, 1f, 1f, 1f - slip);
            yield return null;
        }
        tangle.enabled = false;
        root.gameObject.SetActive(false);
        if (!endless) yield break;
        Destroy(tangle.sprite.texture);      // every one is drawn afresh, so don't let them pile up
        Destroy(tangle.sprite);
        Destroy(tangle.gameObject);
        Destroy(root.gameObject);
    }
}
