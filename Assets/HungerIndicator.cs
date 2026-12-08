using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Hunger bar, a thin pixel-art bar tucked under the HP bar (Reef and shark chase).
//   The bar is made of chunky pixel blocks inside a black outline, with a little fish skeleton
//   at its left end. It shows how long until the next hunger bite (the 5 HP drain): the blocks
//   go out one by one, the fish loses HP, and they light up again. Eating food refills it at once
//   (FishHealth, Food Refills Hunger) with a green flash. It is green while there is plenty, turns the
//   red of the "-5 Hunger" number as it runs low, and flashes that red on a bite. Nearly empty it blinks
//   and "HUNGRY!" shows, so players see that hunger is why their HP is dropping.
// It only reads FishHealth. Not in any scene: it builds itself when the Reef or the chase loads.
public class HungerIndicator : MonoBehaviour
{
    [Header("Size and place")]
    [Tooltip("Height of the bar including its outline, in reference pixels (1080 tall).")]
    public float barHeight = 13f;
    [Tooltip("Gap between the bottom of the HP bar and this bar.")]
    public float gap = 2f;
    [Tooltip("Nudge the bar, in reference pixels (x right, y up).")]
    public Vector2 nudge = Vector2.zero;
    [Tooltip("Pixel blocks the bar is made of.")]
    public int blocks = 20;
    [Tooltip("Thickness of the black outline, in reference pixels.")]
    public float outline = 2f;
    [Tooltip("Used only if there is no HP bar: size and distance from the top middle of the screen.")]
    public Vector2 fallbackSize = new Vector2(240f, 13f);
    public float fallbackTop = 46f;

    [Header("Look")]
    [Tooltip("The warning starts when this share of the timer is left.")]
    [Range(0.05f, 0.6f)] public float warnAt = 0.3f;
    public Color fullColor = new Color(0.62f, 0.96f, 0.72f, 1f);
    [Tooltip("The same red as the floating damage numbers (HpPopups).")]
    public Color lowColor = new Color(1f, 0.22f, 0.2f, 1f);
    [Tooltip("Share of the timer left at which it starts turning from green to red (all red at Warn At).")]
    [Range(0.1f, 1f)] public float redFrom = 0.6f;
    public Color backColor = new Color(0.85f, 0.95f, 1f, 0.3f);
    public Color outlineColor = new Color(32f / 255f, 34f / 255f, 189f / 255f, 1f);
    [Tooltip("How fast the bar fills back up after eating (bars per second).")]
    public float refillSpeed = 3f;

    private FishHealth health;
    private HPBar hpBar;
    private RectTransform hpRect;
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    private Canvas canvas;
    private RectTransform canvasRect, root, blockRoot, boneRect;
    private Image boneImage;
    private CanvasGroup group, hpGroup;
    private Image[] block;
    private Text warning;
    private float flash;        // set to 1 on a hunger bite, fades to 0
    private float eatFlash;     // set to 1 when food refills the bar
    private float shown = 1f;   // the fill the player sees
    private float lastF = 1f;

    [Header("Tutorial card")]
    [Tooltip("The first time the bar starts to drain, pause once and explain it.")]
    public bool showTutorialCard = true;
    public string cardTitle = "HUNGER";
    [TextArea] public string cardBody = "Eat food to refill it.\nWhen it empties, you lose HP.";
    // The panel the bubbles sit in (other HUD pieces stack under it).
    public RectTransform Panel => root;
    private static bool taught => Tutorials.Seen("hunger");     // once, ever
    private GameObject cardRoot;
    private RectTransform mark;           // the gold frame round the bar while the card is up
    private float cardOpenedAt, savedScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        bone = bubble = leaf = null;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;   // the bird stage creates this itself, after it has built the bird
        new GameObject("Hunger Indicator").AddComponent<HungerIndicator>();
    }

    void Awake()
    {
        health = FindAnyObjectByType<FishHealth>();
        if (health == null) { Destroy(gameObject); return; }
        reefPlayer = health.GetComponent<PlayerMovement>();
        chasePlayer = health.GetComponent<PlayerMovement_chase>();
        hpBar = FindAnyObjectByType<HPBar>();
        hpRect = hpBar != null ? hpBar.transform as RectTransform : null;
        health.OnDamaged += OnDamaged;
        Build();
    }

    void OnDestroy()
    {
        if (cardRoot != null) { Time.timeScale = savedScale > 0f ? savedScale : 1f; CatalogUI.CardClosed(); }
        if (health != null) health.OnDamaged -= OnDamaged;
    }

    void OnDamaged(float amount, bool fromDecay)
    {
        if (fromDecay) flash = 1f;
    }

    void Build()
    {
        canvas = UIKit.NewCanvas("Hunger", 105, transform);
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;

        root = UIKit.Rect("Root", canvas.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0f, 1f);                     // placed by its top-left corner
        root.sizeDelta = fallbackSize;
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // With the tide gauge: a string of bubbles that pop one by one. Without: outline, track, blocks.
        bool bubbles = TideGauge.Enabled;
        Image border = UIKit.Image("Outline", root, bubbles ? Color.clear : outlineColor);
        UIKit.Stretch(border.rectTransform);
        Image back = UIKit.Image("Track", root, bubbles ? Color.clear : backColor);
        UIKit.Stretch(back.rectTransform, bubbles ? 0f : outline);
        blockRoot = back.rectTransform;

        int n = bubbles ? 12 : Mathf.Max(4, blocks);
        block = new Image[n];
        for (int i = 0; i < n; i++)
        {
            Image b = UIKit.Image("Block", blockRoot, fullColor);
            RectTransform r = b.rectTransform;
            float x0 = i / (float)n, x1 = (i + 1) / (float)n;
            r.anchorMin = new Vector2(x0, 0f);
            r.anchorMax = new Vector2(x1, 1f);
            r.offsetMin = new Vector2(1f, 1f);                 // a 1 px gap between blocks, like pixel art cells
            r.offsetMax = new Vector2(-1f, -1f);
            if (bubbles)
            {
                b.sprite = BubbleSprite();
                b.preserveAspect = true;
                r.offsetMin = new Vector2(-1f, -3f);
                r.offsetMax = new Vector2(1f, 5f);
                block[i] = b;
                continue;
            }
            // A lighter top edge on each block gives it a little pixel-art shading.
            Image shine = UIKit.Image("Shine", r, new Color(1f, 1f, 1f, 0.35f));
            RectTransform sr = shine.rectTransform;
            sr.anchorMin = new Vector2(0f, 0.6f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.offsetMin = sr.offsetMax = Vector2.zero;
            block[i] = b;
        }

        // The fish skeleton, to the left of the bar.
        Image icon = UIKit.Image("Skeleton", root, Color.white);
        icon.sprite = bubbles ? LeafSprite() : MakeBoneSprite();
        icon.preserveAspect = true;
        boneImage = icon;
        boneRect = icon.rectTransform;
        boneRect.anchorMin = boneRect.anchorMax = new Vector2(0f, 0.5f);
        boneRect.pivot = new Vector2(1f, 0.5f);
        boneRect.sizeDelta = new Vector2(46f, 24f);
        boneRect.anchoredPosition = new Vector2(-6f, 0f);

        warning = UIKit.Text("Warning", root, "HUNGRY!", 18, lowColor, TextAnchor.MiddleLeft);
        Shadow sh = warning.gameObject.AddComponent<Shadow>();
        sh.effectColor = UIKit.Ink;
        sh.effectDistance = new Vector2(2f, -2f);
        RectTransform wr = warning.rectTransform;
        wr.anchorMin = new Vector2(0f, 0f);
        wr.anchorMax = new Vector2(0f, 0f);
        wr.pivot = new Vector2(0f, 1f);
        wr.sizeDelta = new Vector2(300f, 24f);
        wr.anchoredPosition = new Vector2(0f, -2f);
        warning.enabled = false;
    }

    bool HasControl()
    {
        if (reefPlayer != null) return reefPlayer.inputEnabled && !reefPlayer.IsDead;
        if (chasePlayer != null) return chasePlayer.inputEnabled && !chasePlayer.IsDead;
        return health != null && health.HasControl();   // the bird
    }

    // Sits under the HP bar's fill area, and follows it if the HP bar moves (it slides in during the chase intro).
    void Place()
    {
        if (hpRect == null || !hpRect.gameObject.activeInHierarchy)
        {
            root.anchoredPosition = new Vector2(-fallbackSize.x * 0.5f, canvasRect.rect.height * 0.5f - fallbackTop);
            root.sizeDelta = fallbackSize;
            return;
        }
        Vector3[] c = new Vector3[4];
        hpRect.GetWorldCorners(c);                            // 0 bottom-left, 2 top-right (screen space for an overlay canvas)
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, c[0], null, out Vector2 bl);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, c[2], null, out Vector2 tr);
        float width = tr.x - bl.x;
        float x0 = bl.x + width * hpBar.fillStart;
        float x1 = bl.x + width * hpBar.fillEnd;
        root.sizeDelta = new Vector2(Mathf.Max(60f, x1 - x0), barHeight);
        root.anchoredPosition = new Vector2(x0, bl.y - gap) + nudge;
    }

    void Update()
    {
        if (health == null || group == null) return;
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        bool hpVisible = hpRect == null || (hpRect.gameObject.activeInHierarchy && (hpBar.GetComponentInParent<Canvas>() == null || hpBar.GetComponentInParent<Canvas>().enabled));
        bool show = hpVisible && HasControl() && !health.IsDead && health.decayOverTime;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, 4f * dt);
        // Never ahead of the HP bar: while the chase intro holds it back and slides it in (it fades in with the slide),
        // this bar stays hidden and arrives together with it.
        if (hpRect != null)
        {
            if (hpGroup == null) hpGroup = hpRect.GetComponent<CanvasGroup>();
            if (hpGroup != null) group.alpha = Mathf.Min(group.alpha, hpGroup.alpha);
        }
        if (cardRoot != null) UpdateCard();
        if (group.alpha <= 0.001f) return;
        Place();

        float f = health.TimeToNextDecayFraction;
        if (!taught && showTutorialCard && show && group.alpha > 0.9f && f < 0.9f && Time.timeScale > 0f && !CatalogUI.SwallowsKeys)
            OpenCard();
        if (f > lastF + 0.15f && flash <= 0f) eatFlash = 1f;     // jumped up: food refilled the clock
        lastF = f;
        flash = Mathf.MoveTowards(flash, 0f, 3f * dt);
        eatFlash = Mathf.MoveTowards(eatFlash, 0f, 2.5f * dt);
        shown = f > shown ? Mathf.MoveTowards(shown, f, refillSpeed * dt) : f;   // visible refill after food

        Color c = Color.Lerp(lowColor, fullColor, Mathf.InverseLerp(warnAt, redFrom, shown));
        bool warn = f < warnAt || health.Fraction < 0.3f;
        if (warn) c = Color.Lerp(c, Color.white, (0.5f + 0.5f * Mathf.Sin(now * 14f)) * 0.22f);
        if (flash > 0f) c = Color.Lerp(c, lowColor, flash);                          // hunger bite
        if (eatFlash > 0f) c = Color.Lerp(c, new Color(0.45f, 1f, 0.55f, 1f), eatFlash);   // food refill

        // Blocks light up from the left; the one being used up is the last lit block.
        int lit = Mathf.CeilToInt(shown * block.Length - 0.001f);
        for (int i = 0; i < block.Length; i++)
        {
            bool on = i < lit;
            block[i].enabled = on;
            if (on) block[i].color = c;
            Transform shine = block[i].transform.childCount > 0 ? block[i].transform.GetChild(0) : null;
            if (shine != null) shine.gameObject.SetActive(on);
        }

        warning.enabled = warn;
        if (warn)
        {
            Color wc = lowColor;
            wc.a = 0.75f + 0.25f * Mathf.Sin(now * 10f);
            warning.color = wc;
        }

        // The skeleton and bar swell slightly when something happens to them (kept in whole steps, like pixels).
        float spotlight = cardRoot != null ? 0.5f + 0.5f * Mathf.Sin(now * 8f) : 0f;   // the bar throbs while its card is open
        float pop = 1f + Mathf.Round(Mathf.Max(Mathf.Max(flash, eatFlash), spotlight) * 3f) * 0.08f;
        root.localScale = new Vector3(pop, pop, 1f);
        boneImage.color = Color.Lerp(Color.white, c, Mathf.Max(flash, eatFlash) * 0.6f);
    }

    // ------------------------------------------------------------------ tutorial card
    // Pauses the game once, dims everything except the bar, and explains it in two short lines.
    void OpenCard()
    {
        Tutorials.Mark("hunger");
        savedScale = Time.timeScale;
        Time.timeScale = 0f;
        cardOpenedAt = Time.unscaledTime;
        CatalogUI.CardOpened();   // a catalog toast steps aside while the card is up
        AudioManager.Sfx("card_show", 0.7f, 0.02f);

        // The dim sits on a canvas BELOW the hunger bar's, so the bar stays bright above it.
        GameObject go = new GameObject("Hunger Card");
        go.transform.SetParent(transform, false);
        cardRoot = go;
        Canvas dimCanvas = UIKit.NewCanvas("Dim", 104, go.transform);
        // Darker than the other cards' dim, so the lit bar stands out, with a gold frame beating round it.
        UIKit.Stretch(UIKit.Image("Dim", dimCanvas.transform, new Color(0.01f, 0.04f, 0.1f, 0.62f)).rectTransform);
        mark = CardStyle.Highlight(root, new Vector2(-(boneRect.sizeDelta.x + 18f), -13f), new Vector2(14f, 15f));
        Canvas cardCanvas = UIKit.NewCanvas("Card", 110, go.transform);
        cardCanvas.pixelPerfect = false;

        Vector2 bar = root.anchoredPosition;                    // top-left of the bar, canvas coordinates
        Vector2 size = new Vector2(800f, 230f);
        Vector2 centre = new Vector2(bar.x + size.x * 0.5f - 20f, bar.y - 60f - size.y * 0.5f);
        Image face = CardStyle.Panel(cardCanvas.transform, size, centre);
        string heading = cardTitle, words = cardBody;
        TutorialBook.Words("hunger", ref heading, ref words);
        Text title = UIKit.Text("Title", face.rectTransform, heading, CardStyle.TitleSize, CardStyle.TitleColor);
        UIKit.Center(title.rectTransform, new Vector2(size.x - 60f, 44f), new Vector2(0f, 68f));
        Text body = UIKit.Text("Body", face.rectTransform, words.Replace("\\n", "\n"), CardStyle.BodySize, CardStyle.BodyColor, TextAnchor.MiddleCenter, true);
        body.lineSpacing = 1.3f;
        UIKit.Center(body.rectTransform, new Vector2(size.x - 80f, 100f), new Vector2(0f, -22f));
        ContinueIndicator.AddTo(face.rectTransform, UIKit.PixelFont());
    }

    void UpdateCard()
    {
        Time.timeScale = 0f;   // stay paused even if a slow-motion effect is still easing
        if (Time.unscaledTime - cardOpenedAt < 0.8f) return;
        if (!ContinueIndicator.Pressed()) return;
        CloseCard();
    }

    void CloseCard()
    {
        if (cardRoot != null) Destroy(cardRoot);
        cardRoot = null;
        if (mark != null) Destroy(mark.gameObject);
        Time.timeScale = savedScale > 0f ? savedScale : 1f;
        CatalogUI.CardClosed();
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
    }

    // The bar as drawn on its card in OPTIONS > TUTORIALS: the leaf and its bubbles, nearly full, in the gold frame.
    public static void Picture(Transform parent, Vector2 centre)
    {
        const int n = 12, lit = 9;
        const float width = 320f, height = 17f;
        RectTransform bar = UIKit.Rect("Hunger Picture", parent);
        UIKit.Center(bar, new Vector2(width, height), centre + new Vector2(28f, 0f));
        for (int i = 0; i < n; i++)
        {
            Image b = UIKit.Image("Bubble", bar, new Color(0.62f, 0.96f, 0.72f, i < lit ? 1f : 0.18f));
            b.sprite = BubbleSprite();
            b.preserveAspect = true;
            UIKit.Center(b.rectTransform, new Vector2(width / n + 2f, height + 6f), new Vector2((i + 0.5f) * width / n - width * 0.5f, 0f));
        }
        Image leafArt = UIKit.Image("Leaf", bar, Color.white);
        leafArt.sprite = LeafSprite();
        leafArt.preserveAspect = true;
        UIKit.Center(leafArt.rectTransform, new Vector2(46f, 24f), new Vector2(-width * 0.5f - 29f, 0f));
        CardStyle.Highlight(bar, new Vector2(-64f, -13f), new Vector2(14f, 15f));
    }

    // Pixel art for the bubble style: a round bubble (white, so it takes the bar's colour) and a leaf.
    static Sprite bubble, leaf;
    static Sprite BubbleSprite() => bubble != null ? bubble : (bubble = Paint(new[]
    {
        "...####...",
        ".##oooo##.",
        ".#owwooo#.",
        "#owwoooos#",
        "#owoooooo#",
        "#oooooooo#",
        "#ooooooos#",
        ".#oooosso#",
        ".##ssss##.",
        "...####...",
    }));

    static Sprite LeafSprite() => leaf != null ? leaf : (leaf = Paint(new[]
    {
        "...........##...",
        ".........##gl#..",
        "......###glll#..",
        "....##ggglllg#..",
        "...#gggllllgg#..",
        "..#ggllllgggg#..",
        "..#glllgggggg#..",
        "..#llgggggg##...",
        ".#lggggggg#.....",
        ".#l######.......",
        "#l#.............",
        "##..............",
    }));

    static Sprite Paint(string[] rows)
    {
        int w = rows[0].Length, h = rows.Length;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char k = rows[y][x];
                Color c = k == '#' ? UIKit.Ink : k == 'w' ? Color.white : k == 'o' ? new Color(0.88f, 0.9f, 0.92f) :
                          k == 's' ? new Color(0.66f, 0.7f, 0.8f) : k == 'g' ? new Color(0.28f, 0.66f, 0.42f) :
                          k == 'l' ? new Color(0.72f, 0.96f, 0.42f) : Color.clear;
                t.SetPixel(x, h - 1 - y, c);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    // Tiny pixel fish skeleton (head, spine, ribs, tail) with a dark pixel outline.
    static Sprite bone;
    static Sprite MakeBoneSprite()
    {
        if (bone != null) return bone;
        const int w = 30, h = 16;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        bool[] on = new bool[w * h];
        System.Action<int, int> set = (x, y) => { if (x >= 0 && x < w && y >= 0 && y < h) on[y * w + x] = true; };
        int cy = h / 2;
        for (int x = 8; x <= 23; x++) set(x, cy);                                                     // spine
        for (int x = 10; x <= 20; x += 3) for (int d = 1; d <= 4; d++) { set(x, cy + d); set(x, cy - d); }   // ribs
        for (int y = cy - 3; y <= cy + 3; y++)                                                        // head
            for (int x = 2; x <= 7; x++)
                if ((x - 4) * (x - 4) + (y - cy) * (y - cy) <= 9 && !(x == 4 && y == cy + 1)) set(x, y);
        for (int d = 0; d < 4; d++) { set(24 + d, cy + d); set(24 + d, cy - d); }                      // tail
        Color32[] px = new Color32[w * h];
        Color32 boneColor = new Color32(235, 242, 255, 255), dark = new Color32(32, 34, 189, 255), clear = new Color32(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (on[y * w + x]) { px[y * w + x] = boneColor; continue; }
                bool edge = false;
                for (int dx = -1; dx <= 1 && !edge; dx++)
                    for (int dy = -1; dy <= 1 && !edge; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h && on[ny * w + nx]) edge = true;
                    }
                px[y * w + x] = edge ? dark : clear;
            }
        tex.SetPixels32(px);
        tex.Apply();
        bone = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return bone;
    }
}
