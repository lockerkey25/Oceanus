using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Oceanus, phase 1: untangle her hair.
//   - Trash is knotted into five strands. Only the outermost knot left on a strand can be reached.
//   - E next to a knot starts a quick time event: press the shown directions in order, in time.
//     (Deeper knots ask for more. SPACE lets go; being hit breaks it off.)
//   - Each freed knot hurts her: that strand lashes across the screen (OceanusHazards.Sweep), so the
//     order you choose decides where the sweeps come from, and her creatures come thicker.
//   - Free them all to finish the phase.
public class OceanusPhase1 : MonoBehaviour
{
    [Header("Quick time event")]
    [Tooltip("Keys asked for: the outer knot of a strand, plus one for each layer further in.")]
    public int firstKnotKeys = 3;
    public float secondsPerKey = 0.95f;
    public float extraSeconds = 1.2f;
    [Header("Reach")]
    public float reach = 1.15f;

    // Strand paths in the drawing's pixels (640 x 360), from the scalp outwards, and how far along
    // each knot sits (outermost first). The right side mirrors the left.
    class Strand
    {
        public Vector2[] path;
        public float[] knots;
        public readonly List<Knot> list = new List<Knot>();
    }

    class Knot
    {
        public Strand strand;
        public int depth;                    // 0 = outermost
        public Vector2 art;
        public bool free;
        public Transform root;
        public SpriteRenderer trash, ring, loopA, loopB;
        public float shake;
    }

    readonly List<Strand> strands = new List<Strand>();
    readonly List<Knot> knots = new List<Knot>();
    OceanusRig rig;
    TurtleController turtle;
    OceanusHazards hazards;
    int freed;
    bool playing, busy;

    Canvas hud;
    RectTransform shieldFill, healthFill, qteRoot, prompt;
    Text counter, hint;
    static bool seenIntro;                   // the how-to card shows once; not again on TRY AGAIN

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => seenIntro = false;

    public TurtleController Turtle => turtle;

    // Runs the whole phase; finishes when her hair is free. (If the turtle dies, the Game Over menu
    // takes over and this never finishes.)
    // Share of the knots freed (for the journey card).
    public float StoryProgress => knots.Count > 0 ? freed / (float)knots.Count : 0f;

    public IEnumerator Run(OceanusRig puppet)
    {
        rig = puppet;
        BuildStrands();
        turtle = TurtleController.Create(new Vector2(-6.5f, -3.4f), transform);
        turtle.safe = true;
        hazards = gameObject.AddComponent<OceanusHazards>();
        hazards.Init(turtle);
        GameOverMenu.CreateRuntime(turtle.Health);
        BuildKnots();
        BuildHud();
        turtle.Hurt += () => { if (rig != null) rig.Anger(0.35f); };

        yield return Intro();
        AudioManager.PlayChaseMusic();
        playing = true;
        turtle.safe = false;
        hazards.Begin();

        while (freed < knots.Count) yield return null;

        // Done: calm.
        playing = false;
        turtle.safe = true;
        hazards.End();
        if (prompt != null) prompt.gameObject.SetActive(false);
        AudioManager.FadeOutMusic(2.5f, true);
        AudioManager.Sfx("level_clear", 0.9f, 0f);
        yield return Banner("HER HAIR IS FREE", 3.2f);
    }

    // ------------------------------------------------------------------ setting up
    void BuildStrands()
    {
        Strand top = new Strand
        {
            path = new[] { new Vector2(320, 128), new Vector2(320, 92), new Vector2(321, 62), new Vector2(320, 34) },
            knots = new[] { 0.86f, 0.4f }
        };
        Strand upper = new Strand
        {
            path = new[] { new Vector2(272, 132), new Vector2(232, 113), new Vector2(197, 95), new Vector2(183, 64), new Vector2(166, 36), new Vector2(150, 24) },
            knots = new[] { 0.85f, 0.57f, 0.28f }
        };
        Strand wavy = new Strand
        {
            path = new[] { new Vector2(255, 175), new Vector2(225, 163), new Vector2(195, 182), new Vector2(150, 204), new Vector2(118, 185),
                           new Vector2(110, 142), new Vector2(82, 112), new Vector2(42, 112), new Vector2(26, 120) },
            knots = new[] { 0.9f, 0.45f }
        };
        strands.Add(top);
        foreach (Strand left in new[] { upper, wavy })
        {
            strands.Add(left);
            Strand right = new Strand { path = new Vector2[left.path.Length], knots = left.knots };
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

    void BuildKnots()
    {
        var trash = new List<Sprite>();
        for (int i = 0; i < 4; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/trash_" + i);
            if (t != null) trash.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / 1.0f, 0, SpriteMeshType.FullRect));
        }
        Sprite halo = Ring(48, 0.78f, 1f), loop = Ring(48, 0.74f, 0.98f);
        int n = 0;
        foreach (Strand s in strands)
            for (int depth = 0; depth < s.knots.Length; depth++)
            {
                Knot k = new Knot { strand = s, depth = depth, art = Along(s.path, s.knots[depth]) };
                k.root = new GameObject("Knot").transform;
                k.root.SetParent(transform, false);
                k.ring = Piece(k.root, halo, 43, Vector3.one * 1.35f);
                k.trash = Piece(k.root, trash.Count > 0 ? trash[n % trash.Count] : halo, 45, Vector3.one);
                k.trash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f));
                // Two loops of her hair wrapped round it, one behind and one across the front.
                k.loopA = Piece(k.root, loop, 44, new Vector3(1.15f, 0.5f, 1f));
                k.loopA.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(15f, 45f));
                k.loopB = Piece(k.root, loop, 46, new Vector3(1.05f, 0.28f, 1f));
                k.loopB.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-55f, -20f));
                s.list.Add(k);
                knots.Add(k);
                n++;
            }
    }

    SpriteRenderer Piece(Transform parent, Sprite s, int order, Vector3 scale)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject("part").AddComponent<SpriteRenderer>());
        r.transform.SetParent(parent, false);
        r.transform.localScale = scale;
        r.sprite = s;
        r.sortingOrder = order;
        return r;
    }

    static Sprite Ring(int n, float inner, float outer)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                t.SetPixel(x, y, d >= inner && d <= outer ? Color.white : Color.clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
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
            holder.anchorMin = holder.anchorMax = holder.pivot = Vector2.zero;
            holder.sizeDelta = new Vector2(416f, 136f);
            holder.anchoredPosition = new Vector2(34f, 24f);
            TideGauge.Create(holder, () => turtle.Health.Fraction, () => turtle.Shield / Mathf.Max(1f, turtle.maxShield));
        }
        else
        {
            shieldFill = Bar("SHIELD", 96f, new Color(0.55f, 0.82f, 1f, 1f));
            healthFill = Bar("HP", 48f, new Color(0.96f, 0.42f, 0.62f, 1f));
        }

        counter = UIKit.Text("Knots", hud.transform, "", 28, Color.white);
        counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        counter.rectTransform.sizeDelta = new Vector2(600f, 40f);
        counter.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        Edge(counter);
        hint = UIKit.Text("Hint", hud.transform, "WASD swim    SPACE dash    E untangle", 18, new Color(0.85f, 0.93f, 1f, 1f));
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(1f, 0.5f);
        hint.rectTransform.sizeDelta = new Vector2(760f, 30f);
        hint.rectTransform.anchoredPosition = new Vector2(-40f, 48f);
        hint.alignment = TextAnchor.MiddleRight;
        Edge(hint);

        Image key = UIKit.Box("Prompt", hud.transform, new Vector2(64f, 60f), Vector2.zero, UIKit.Navy, 5f, out Image border);
        Text e = UIKit.Text("E", key.rectTransform, "E", 28, Color.white);
        UIKit.Stretch(e.rectTransform);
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
        if (seenIntro) { yield return Banner("UNTANGLE HER HAIR", 1.6f); yield break; }
        seenIntro = true;
        Image dim = UIKit.Image("Dim", hud.transform, new Color(0.03f, 0.02f, 0.14f, 0.7f));
        UIKit.Stretch(dim.rectTransform);
        Image face = UIKit.Box("Card", dim.rectTransform, new Vector2(1240f, 520f), Vector2.zero, UIKit.Navy, 6f, out Image border);
        Text title = UIKit.Text("Title", face.rectTransform, "UNTANGLE HER HAIR", 40, new Color(0.8f, 0.75f, 1f));
        UIKit.Center(title.rectTransform, new Vector2(1180f, 60f), new Vector2(0f, 185f));
        Text body = UIKit.Text("Body", face.rectTransform,
            "Trash is knotted into Oceanus's hair.\n\nPress E by a glowing knot, then follow the keys.\nOuter knots come first.\n\n" +
            "A freed strand lashes out. Dodge it, her creatures\nand her bubbles. Caught in a bubble? Mash SPACE.", 22, Color.white, TextAnchor.MiddleCenter, true);
        body.lineSpacing = 1.35f;
        UIKit.Center(body.rectTransform, new Vector2(1180f, 300f), new Vector2(0f, -10f));
        ContinueIndicator.AddTo(face.rectTransform, UIKit.PixelFont());
        float shown = Time.unscaledTime;
        yield return null;
        while (!(Time.unscaledTime - shown > 0.8f && Time.timeScale > 0f && ContinueIndicator.Pressed())) yield return null;
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
        Destroy(dim.gameObject);
        yield return null;   // let that key press go by
    }

    IEnumerator Banner(string words, float seconds)
    {
        Text t = UIKit.Text("Banner", hud.transform, words, 80, Color.white);
        t.font = UIKit.TitleFont();
        UIKit.Center(t.rectTransform, new Vector2(1700f, 130f), new Vector2(0f, -250f));
        Edge(t);
        for (float s = 0f; s < seconds; s += Time.deltaTime)
        {
            float a = Mathf.Clamp01(Mathf.Min(s / 0.3f, (seconds - s) / 0.5f));
            t.color = new Color(1f, 1f, 1f, a);
            t.rectTransform.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01(1f - s / 0.3f));
            yield return null;
        }
        Destroy(t.gameObject);
    }

    // ------------------------------------------------------------------ every frame
    void LateUpdate()
    {
        if (turtle == null || rig == null) return;
        Camera cam = Camera.main;
        if (cam != null)
        {
            // She watches the turtle.
            Vector2 half = new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize);
            rig.lookAt = new Vector2(turtle.Position.x / half.x, turtle.Position.y / half.y);
        }
        hazards.Progress = knots.Count > 0 ? freed / (float)knots.Count : 0f;

        if (shieldFill != null) shieldFill.anchorMax = new Vector2(Mathf.Clamp01(turtle.Shield / Mathf.Max(1f, turtle.maxShield)), 1f);
        if (healthFill != null) healthFill.anchorMax = new Vector2(Mathf.Clamp01(turtle.Health.Fraction), 1f);
        counter.text = "KNOTS " + freed + "/" + knots.Count;
        if (hint != null && playing && Time.timeSinceLevelLoad > 40f) hint.color = new Color(1f, 1f, 1f, Mathf.MoveTowards(hint.color.a, 0f, Time.deltaTime));

        // Knots ride the moving hair.
        Knot nearest = null;
        float best = reach;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
        foreach (Knot k in knots)
        {
            if (k.free) continue;
            Vector3 at = rig.ArtToWorld(k.art, 3);
            if (cam != null)        // the hair swings wide: a knot near the edge stays on screen
            {
                float edgeX = cam.orthographicSize * cam.aspect - 0.65f, edgeY = cam.orthographicSize - 0.65f;
                at = new Vector3(Mathf.Clamp(at.x, -edgeX, edgeX), Mathf.Clamp(at.y, -edgeY, edgeY), at.z);
            }
            k.shake = Mathf.MoveTowards(k.shake, 0f, Time.deltaTime * 3f);
            k.root.position = at + (Vector3)(Random.insideUnitCircle * 0.08f * k.shake);
            bool open = Reachable(k);
            k.root.localScale = Vector3.one * (open ? 1f : 0.7f);
            k.trash.color = open ? Color.white : new Color(0.38f, 0.34f, 0.62f, 0.9f);
            Color hair = open ? new Color(0.66f, 0.8f, 1f, 1f) : new Color(0.3f, 0.38f, 0.75f, 0.9f);
            k.loopA.color = hair; k.loopB.color = hair;
            k.ring.enabled = open;
            k.ring.color = new Color(1f, 0.5f, 0.85f, 0.35f + 0.5f * pulse);
            k.ring.transform.localScale = Vector3.one * (1.2f + 0.22f * pulse);
            float d = Vector2.Distance(turtle.Position, at);
            if (open && d < best) { best = d; nearest = k; }
        }

        bool can = playing && !busy && !turtle.IsDead && !turtle.trapped && Time.timeScale > 0f && nearest != null;
        prompt.gameObject.SetActive(can);
        if (can)
        {
            Vector2 above = ToHud(nearest.root.position);
            float top = ((RectTransform)hud.transform).rect.height * 0.5f;
            prompt.anchoredPosition = above + new Vector2(0f, above.y > top - 160f ? -96f : 92f);   // under, near the top
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) StartCoroutine(Untangle(nearest));
        }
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

        int count = firstKnotKeys + k.depth;
        string[] letters = { "W", "A", "S", "D" };
        var keys = new int[count];
        for (int i = 0; i < count; i++) keys[i] = Random.Range(0, 4);

        qteRoot = UIKit.Rect("Quick Time Event", hud.transform);
        qteRoot.anchorMin = qteRoot.anchorMax = new Vector2(0.5f, 0.5f);
        var faces = new Image[count];
        var marks = new Text[count];
        for (int i = 0; i < count; i++)
        {
            faces[i] = UIKit.Box("Key", qteRoot, new Vector2(76f, 72f), new Vector2((i - (count - 1) * 0.5f) * 96f, 0f), UIKit.Navy, 5f, out Image b);
            marks[i] = UIKit.Text("Letter", faces[i].rectTransform, letters[keys[i]], 30, Color.white);
            UIKit.Stretch(marks[i].rectTransform);
        }
        Image back = UIKit.Image("Timer Back", qteRoot, new Color(0.05f, 0.04f, 0.22f, 0.95f));
        UIKit.Center(back.rectTransform, new Vector2(count * 96f, 18f), new Vector2(0f, -62f));
        Image fill = UIKit.Image("Timer", back.rectTransform, new Color(0.78f, 0.55f, 1f, 1f));
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = new Vector2(3f, 3f); fill.rectTransform.offsetMax = new Vector2(-3f, -3f);

        float total = extraSeconds + secondsPerKey * count, left = total;
        int done = 0;
        float wrong = 0f;
        bool letGo = false;
        yield return null;       // the E press doesn't count
        while (done < count && left > 0f && !hit && !letGo && !turtle.IsDead && !turtle.trapped)
        {
            if (Time.timeScale > 0f)
            {
                left -= Time.deltaTime;
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    int pressed = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame ? 0
                                : kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ? 1
                                : kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ? 2
                                : kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ? 3 : -1;
                    if (kb.spaceKey.wasPressedThisFrame) letGo = true;
                    else if (pressed == keys[done]) { done++; k.shake = 1f; AudioManager.Sfx("ui_hover", 0.7f, 0.05f, 0.02f); }
                    else if (pressed >= 0) { done = 0; wrong = 1f; AudioManager.Sfx("eat_trash", 0.6f, 0.05f, 0.1f); }
                }
            }
            wrong = Mathf.MoveTowards(wrong, 0f, Time.deltaTime * 4f);
            for (int i = 0; i < count; i++)
            {
                faces[i].color = i < done ? new Color(0.35f, 0.75f, 0.65f, 1f) : i == done ? new Color(0.45f, 0.35f, 0.85f, 1f) : UIKit.Navy;
                if (wrong > 0.4f) faces[i].color = new Color(0.8f, 0.25f, 0.5f, 1f);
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
        Destroy(qteRoot.gameObject);
        turtle.locked = false;
        if (done >= count) Free(k);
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
        Vector3 at = k.root.position;
        NetFX.RopeBurst(at, new Color(0.7f, 0.82f, 1f), 18, 0.8f);
        NetFX.Popup(at + Vector3.up * 0.7f, "FREED!", new Color(0.75f, 1f, 0.9f));
        AudioManager.Sfx("net_break", 0.85f, 0.06f, 0.1f);
        StartCoroutine(Discard(k));
        rig.Anger(2f);
        rig.Tug(k.art, 3);                // the lock it was torn out of whips and settles
        if (freed >= knots.Count) return;

        // That strand lashes out from the side it hung on, round through the lower water.
        Vector2 pivot = rig.ArtToWorld(k.strand.path[0], 2);
        Vector2 hung = (Vector2)at - pivot;
        float start = Mathf.Atan2(hung.y, hung.x) * Mathf.Rad2Deg;
        float side = Mathf.Abs(hung.x) < 0.8f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(hung.x);
        float finish = side < 0f ? 295f : -115f;
        // Her own lock swings (rope hair), out and down its own side so it crosses the open water, not her face.
        if (hazards.SweepLock(rig, k.art, side < 0f ? 232f : -52f, side)) return;
        if (side < 0f && start < 0f) start += 360f;
        hazards.Sweep(pivot, start, finish - start);
    }

    // The piece of trash tumbles away.
    IEnumerator Discard(Knot k)
    {
        k.ring.enabled = false;
        k.loopA.enabled = false;
        k.loopB.enabled = false;
        Vector3 velocity = new Vector3(Random.Range(-1.5f, 1.5f), -0.5f, 0f);
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            velocity.y -= 3f * Time.deltaTime;
            k.root.position += velocity * Time.deltaTime;
            k.root.Rotate(0f, 0f, 220f * Time.deltaTime);
            k.trash.color = new Color(1f, 1f, 1f, 1f - t / 1.6f);
            yield return null;
        }
        k.root.gameObject.SetActive(false);
    }
}
