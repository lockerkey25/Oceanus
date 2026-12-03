using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Stage 2 (Reef) intro cards, same style as the shark chase lessons. The first time
// something new comes on screen, the game slows to a stop, the screen dims, every one of
// those things flashes red above the dim, and a short card explains it. Any key (WASD,
// Space, Enter) carries on.
//   Predators     : bigger fish that eat you (anything with the Pred script)
//   Microplastics : the small see-through circles (trash using the Microplastic Sprite)
// Each card shows once per play session; "try again" doesn't repeat them.
// Builds its own card UI at runtime. Added by "Oceanus > Scene Setup (already done) > Apply Playtest Fixes (Reef)".
public class ReefTutorial : MonoBehaviour
{
    [Header("Links")]
    public PlayerMovement player;
    [Tooltip("Sprite used by microplastics. Trash with this sprite gets the microplastics card.")]
    public Sprite microplasticSprite;
    public Font titleFont;
    public Font bodyFont;

    [Header("Cards (\\n = new line)")]
    [Tooltip("Use the Catalog page's name and picture on the card, so the card and the \"added to catalog\" toast match.")]
    public bool useCatalogNames = true;
    public bool showPredatorCard = true;
    public string predatorTitle = "PREDATORS!";
    [TextArea] public string predatorBody = "Will chase you.\nHide in coral reefs.";
    public bool showMicroplasticCard = true;
    public string microplasticTitle = "MICROPLASTICS!";
    [TextArea] public string microplasticBody = "Decreases HP.";
    public bool showNetCard = true;
    public string netTitle = "FISHING NETS!";
    [TextArea] public string netBody = "Caught? Spam SPACE to break free.\nDASH to tear through. Free trapped fish!";

    [Header("Look")]
    public Color flashColor = UIKit.Danger;
    [Tooltip("Blinks per second.")]
    public float flashRate = 1.2f;
    [Tooltip("How dark the scene gets around the highlighted things (0 = none, 1 = black).")]
    [Range(0f, 1f)] public float dim = 0.7f;
    [Range(0f, 1f)] public float cardOpacity = 0.55f;
    [Tooltip("Faint things (microplastics) are this solid while their card is up.")]
    [Range(0f, 1f)] public float introAlpha = 0.95f;
    public string dimSortingLayer = "overlay";
    public int dimSortingOrder = 50;

    [Header("Timing")]
    [Tooltip("Seconds after the level starts before any card can show.")]
    public float startDelay = 1.5f;

    // Each card shows once, ever (see Tutorials).
    [Tooltip("A small reminder floating over the first net. Off: the player was told in the chase, and knows.")]
    public bool showNetHint = false;

    private FishHealth health;
    private Camera cam;
    private SpriteRenderer dimmer;
    private CanvasGroup cardGroup;
    private RectTransform cardRect;
    private Image cardFace, cardBorder, pictureFrame, picture;
    private Text learnMore;
    private Text titleText, bodyText;
    private bool busy;
    private float checkTimer;
    private float startedAt;

    void Awake()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) health = player.GetComponent<FishHealth>();
        BuildCard();
    }

    void Start()
    {
        startedAt = Time.time;
        // Things whose card is still to come: no banner for them first, if the catalog notices them before the card does.
        if (showPredatorCard && !Tutorials.Seen("reef.predator")) CatalogUI.Covered("predator");
        if (showMicroplasticCard && microplasticSprite != null && !Tutorials.Seen("reef.microplastic")) CatalogUI.Covered("microplastics");
        if (showNetCard && !ChaseDirector.NetCardShown && !Tutorials.Seen("reef.net")) CatalogUI.Covered("net");
    }

    void OnDisable()
    {
        if (busy) Time.timeScale = 1f;  // never leave the game paused
    }

    void Update()
    {
        if (busy || player == null || player.IsDead) return;
        if (Time.timeScale <= 0f || Time.time - startedAt < startDelay) return;

        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer > 0f) return;
        checkTimer = 0.2f;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (showPredatorCard && !Tutorials.Seen("reef.predator"))
        {
            List<GameObject> all = Predators();
            if (AnyOnScreen(all)) { StartCoroutine(Lesson("predator", all, predatorTitle, predatorBody)); return; }
        }
        if (showMicroplasticCard && microplasticSprite != null && !Tutorials.Seen("reef.microplastic"))
        {
            List<GameObject> all = Microplastics();
            if (AnyOnScreen(all)) { StartCoroutine(Lesson("microplastic", all, microplasticTitle, microplasticBody)); return; }
        }
        // Nets were already introduced in the shark chase: just a small floating reminder above the first net.
        if (showNetHint && ChaseDirector.NetCardShown && !netHintShown && NetTrap.All.Count > 0)
        {
            foreach (NetTrap n in NetTrap.All)
                if (n != null && !n.IsTorn && OnScreen(n.transform.position)) { netHintShown = true; StartCoroutine(NetHint(n.transform)); break; }
        }
        // Nets were already introduced in the shark chase this playthrough: no second card.
        if (showNetCard && !ChaseDirector.NetCardShown && !Tutorials.Seen("reef.net") && NetTrap.All.Count > 0)
        {
            var nets = new List<GameObject>();
            foreach (NetTrap n in NetTrap.All) if (n != null && !n.IsTorn) nets.Add(n.gameObject);
            if (AnyOnScreen(nets)) StartCoroutine(Lesson("net", nets, netTitle, netBody));
        }
    }

    bool netHintShown;

    // A small label that floats above a net for a few seconds and fades (no pause, no card).
    IEnumerator NetHint(Transform net)
    {
        Canvas c = UIKit.NewCanvas("Net Hint", 90, transform);
        RectTransform cr = (RectTransform)c.transform;
        Text t = UIKit.Text("Hint", c.transform, "NET  -  dash through, or spam SPACE if caught", 16, new Color(1f, 0.92f, 0.7f, 1f));
        t.rectTransform.sizeDelta = new Vector2(900f, 30f);
        Outline o = t.gameObject.AddComponent<Outline>(); o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(2f, -2f);
        for (float time = 0f; time < 5f && net != null; time += Time.deltaTime)
        {
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                Vector2 sp = cam.WorldToScreenPoint(net.position + Vector3.up * 1.1f);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cr, sp, null, out Vector2 lp)) t.rectTransform.anchoredPosition = lp;
            }
            float a = Mathf.Clamp01(time / 0.3f) * Mathf.Clamp01((5f - time) / 0.8f);
            t.color = new Color(1f, 0.92f, 0.7f, a);
            yield return null;
        }
        Destroy(c.gameObject);
    }

    // ------------------------------------------------------------------ lesson

    IEnumerator Lesson(string id, List<GameObject> targets, string title, string body)
    {
        busy = true;
        Tutorials.Mark("reef." + id);
        CatalogUI.CardOpened();  // the catalog toast waits until this card is gone
        player.inputEnabled = false;
        yield return SlowTo(0f, 0.3f);

        // Faint things (microplastics) are shown solid while they're being introduced.
        var faded = new List<(SpriteRenderer, Color)>();
        foreach (GameObject t in targets)
        {
            if (t == null) continue;
            foreach (SpriteRenderer sr in t.GetComponentsInChildren<SpriteRenderer>())
                if (sr.color.a < introAlpha) { faded.Add((sr, sr.color)); Color c = sr.color; c.a = introAlpha; sr.color = c; }
        }

        var flashes = new List<FlashHighlight>();
        float averageY = 0f;
        int count = 0;
        foreach (GameObject t in targets)
        {
            if (t == null) continue;
            FlashHighlight f = FlashHighlight.Flash(t, 0f, flashRate, true, flashColor);
            f.BringToFront(dimSortingLayer, dimSortingOrder + 1);
            flashes.Add(f);
            if (OnScreen(t.transform.position)) { averageY += t.transform.position.y; count++; }
        }
        averageY = count > 0 ? averageY / count : cam.transform.position.y;

        PlaceDimmer();
        StartCoroutine(Fade(a => dimmer.color = new Color(0f, 0f, 0f, a), 0f, dim, 0.3f));

        // Card on the half of the screen away from what it's pointing at.
        // Same name and picture as the Catalog page this adds.
        string catalogId = id == "microplastic" ? "microplastics" : id;     // predator, microplastics, net: each has a page
        Sprite seen = null;
        foreach (GameObject t in targets)
        {
            SpriteRenderer tr = t != null ? t.GetComponent<SpriteRenderer>() : null;
            if (tr != null && tr.sprite != null) { seen = tr.sprite; break; }
        }
        if (Catalog.Get(catalogId) != null) Catalog.Discover(catalogId, seen);
        if (id == "net") Catalog.Discover("fishing");                            // Fishing Nets sits inside Industrial Fishing
        CatalogEntry entry = Catalog.Get(catalogId);
        if (entry != null) CatalogUI.Covered(catalogId);   // this card says it: no "added to catalog" banner too
        if (useCatalogNames && entry != null && !string.IsNullOrEmpty(entry.title)) title = entry.title.ToUpperInvariant();
        Sprite pic = entry != null ? Catalog.IconFor(entry) : null;
        float extra = pic != null ? 130f : 0f;
        cardRect.sizeDelta = new Vector2(640f + extra, 200f);
        titleText.rectTransform.anchoredPosition = new Vector2(extra * 0.5f, 45f);
        bodyText.rectTransform.anchoredPosition = new Vector2(extra * 0.5f, -40f);
        learnMore.gameObject.SetActive(entry != null);
        pictureFrame.gameObject.SetActive(pic != null);
        if (pic != null)
        {
            picture.sprite = pic;
            pictureFrame.rectTransform.anchoredPosition = new Vector2(-(640f + extra) * 0.5f + 80f, 0f);
        }

        titleText.text = title;
        bodyText.text = body.Replace("\\n", "\n");
        bool high = averageY > cam.transform.position.y;
        cardRect.anchoredPosition = new Vector2(0f, high ? -280f : 280f);
        cardFace.color = new Color(cardFace.color.r, cardFace.color.g, cardFace.color.b, cardOpacity);
        cardBorder.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, cardOpacity);
        float shownAt = Time.unscaledTime;
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
        yield return Fade(a => { cardGroup.alpha = a; cardRect.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, a); }, 0f, 1f, 0.2f);

        while (!(Time.unscaledTime - shownAt > 0.8f && ContinueIndicator.Pressed()))
        {
            // F opens the Catalog page for what this card introduces.
            if (entry != null && !CatalogUI.SwallowsKeys && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                CatalogUI.Open(entry);
            yield return null;
        }

        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
        CatalogUI.CardClosed();
        StartCoroutine(Fade(a => cardGroup.alpha = a, 1f, 0f, 0.2f));
        yield return Fade(a => dimmer.color = new Color(0f, 0f, 0f, a), dim, 0f, 0.25f);
        foreach (FlashHighlight f in flashes)
            if (f != null) Destroy(f);  // back to normal colors and draw order

        yield return null;  // let this key press go by, so Space doesn't also dash
        foreach ((SpriteRenderer sr, Color c) in faded)
            if (sr != null) sr.color = c;  // faint again
        if (player != null && !player.IsDead) player.inputEnabled = true;
        yield return SlowTo(1f, 0.25f);
        busy = false;
    }

    // ------------------------------------------------------------------ finding things

    List<GameObject> Predators()
    {
        var list = new List<GameObject>();
        foreach (Pred p in FindObjectsByType<Pred>()) list.Add(p.gameObject);
        return list;
    }

    List<GameObject> Microplastics()
    {
        var list = new List<GameObject>();
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>())
            if (sr.sprite == microplasticSprite && sr.gameObject.activeInHierarchy) list.Add(sr.gameObject);
        return list;
    }

    bool AnyOnScreen(List<GameObject> list)
    {
        foreach (GameObject g in list)
            if (g != null && OnScreen(g.transform.position)) return true;
        return false;
    }

    // Inside the view, a little in from the edges so it's clearly visible.
    bool OnScreen(Vector2 p)
    {
        Vector2 c = cam.transform.position;
        float h = cam.orthographicSize - 0.3f, w = cam.orthographicSize * cam.aspect - 0.5f;
        return Mathf.Abs(p.x - c.x) < w && Mathf.Abs(p.y - c.y) < h;
    }

    static bool AnyKey()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        return kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ||
               kb.dKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
    }

    // ------------------------------------------------------------------ helpers

    IEnumerator SlowTo(float target, float seconds)
    {
        float from = Time.timeScale;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            if (player == null || player.IsDead) { Time.timeScale = 1f; yield break; }
            Time.timeScale = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        Time.timeScale = target;
    }

    static IEnumerator Fade(System.Action<float> apply, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            apply(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        apply(to);
    }

    // A black sheet over the whole view, above the game world but below the UI.
    void PlaceDimmer()
    {
        if (dimmer == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            GameObject go = new GameObject("Reef Tutorial Dimmer");
            dimmer = go.AddComponent<SpriteRenderer>();
            dimmer.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
            dimmer.sortingLayerName = dimSortingLayer;
            dimmer.sortingOrder = dimSortingOrder;
            dimmer.color = new Color(0f, 0f, 0f, 0f);
        }
        Vector3 c = cam.transform.position;
        float h = cam.orthographicSize * 2f + 4f;
        dimmer.transform.position = new Vector3(c.x, c.y, 0f);
        dimmer.transform.localScale = new Vector3(h * cam.aspect + 4f, h, 1f);
    }

    void BuildCard()
    {
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject canvasGO = new GameObject("Reef Tutorial Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;  // above the HP bar, below the game over screen
        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        cardRect = NewRect("Card", canvasGO.transform);
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(640f, 200f);
        cardGroup = cardRect.gameObject.AddComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;

        cardBorder = NewRect("Border", cardRect).gameObject.AddComponent<Image>();
        Stretch(cardBorder.rectTransform, 0f);
        cardFace = NewRect("Face", cardRect).gameObject.AddComponent<Image>();
        cardFace.color = new Color(0.03f, 0.09f, 0.19f, 1f);
        Stretch(cardFace.rectTransform, 8f);

        titleText = NewText("Title", cardRect, titleFont != null ? titleFont : fallback, 40, Color.white);
        titleText.rectTransform.anchoredPosition = new Vector2(0f, 45f);
        bodyText = NewText("Body", cardRect, bodyFont != null ? bodyFont : fallback, 18, new Color(0.8f, 0.92f, 1f, 1f));
        bodyText.rectTransform.anchoredPosition = new Vector2(0f, -40f);
        bodyText.lineSpacing = 1.5f;
        pictureFrame = NewRect("Catalog Picture", cardRect).gameObject.AddComponent<Image>();
        pictureFrame.color = new Color(0.1f, 0.2f, 0.35f, 1f);
        pictureFrame.raycastTarget = false;
        pictureFrame.rectTransform.anchorMin = pictureFrame.rectTransform.anchorMax = pictureFrame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        pictureFrame.rectTransform.sizeDelta = new Vector2(116f, 116f);
        picture = NewRect("Picture", pictureFrame.rectTransform).gameObject.AddComponent<Image>();
        picture.raycastTarget = false;
        picture.preserveAspect = true;
        Stretch(picture.rectTransform, 10f);
        pictureFrame.gameObject.SetActive(false);

        // "[F] LEARN MORE" in the bottom-left corner (the ENTER mark is bottom-right).
        learnMore = NewText("Learn More", cardRect, bodyText.font, 14, new Color(0.5f, 0.8f, 1f, 1f));
        learnMore.text = "[F] LEARN MORE";
        learnMore.alignment = TextAnchor.MiddleLeft;
        RectTransform lr = learnMore.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = Vector2.zero;
        lr.sizeDelta = new Vector2(280f, 30f);
        lr.anchoredPosition = new Vector2(22f, 16f);

        ContinueIndicator.AddTo(cardRect, bodyText.font);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Text NewText(string name, Transform parent, Font font, int size, Color color)
    {
        Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(600f, 80f);
        return t;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }
}
