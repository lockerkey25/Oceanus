using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Screen overlay for the shark chase: cinematic letterbox bars, fade to/from black,
// the red danger vignette, a warning flash on the left edge, big "punch" words,
// a hint line at the bottom, the distance counter, the tutorial prompt card with
// keyboard keys that light up when pressed, and the HP bar reveal. Everything animates
// in real time, so it keeps moving while the game is paused for a prompt.
// Built by "Oceanus > Scene Setup (already done) > Create Shark Chase Level"; the ChaseDirector tells it what to show.
public class ChaseTutorialUI : MonoBehaviour
{
    public enum Prompt { None, Swim, Dash, Trash, Shelter, Food, Net }

    [Serializable]
    public class KeyIcon
    {
        public Key key;
        public Image fill;
    }

    [Header("Fade & Letterbox")]
    public CanvasGroup fade;
    public RectTransform letterboxTop;
    public RectTransform letterboxBottom;
    [Tooltip("Height of each letterbox bar when fully in, in reference pixels (1080 tall).")]
    public float letterboxHeight = 130f;

    [Header("Danger")]
    public Image vignette;
    public Image edgeWarning;
    [Range(0f, 1f)] public float maxVignette = 0.75f;
    [Tooltip("How strong the red flash around all four edges is when the shark winds up a lunge.")]
    [Range(0f, 1f)] public float warningOpacity = 0.55f;

    [Header("Prompt")]
    public CanvasGroup prompt;
    public Image dim;
    public Text promptTitle;
    public Text promptBody;
    public GameObject swimKeys;
    public GameObject dashKeys;
    public KeyIcon[] keys;
    [Tooltip("How dark the screen gets behind the prompt.")]
    [Range(0f, 1f)] public float dimOpacity = 0.25f;
    [Header("Keycaps (flat, so they read as keyboard keys, not buttons)")]
    [Header("Catalog Link")]
    [Tooltip("Food, trash and shelter cards use the Catalog page's name and picture, so the card and the \"added to catalog\" toast match.")]
    public bool useCatalogNames = true;
    [Tooltip("Extra card width made room for the picture.")]
    public float pictureExtraWidth = 130f;

    public Color keyFace = new Color(0.17f, 0.2f, 0.25f, 1f);
    public Color keyFacePressed = new Color(0.3f, 0.35f, 0.42f, 1f);
    public Color keyOutline = new Color(0.78f, 0.84f, 0.9f, 1f);
    public Color keyLabel = new Color(0.95f, 0.97f, 1f, 1f);

    [Header("Prompt Card Size")]
    public float cardWidth = 640f;
    [Tooltip("Card height, title y, keys y, body y (reference pixels) for each card.")]
    public Vector4 swimLayout = new Vector4(370f, 135f, 10f, -130f);
    public Vector4 dashLayout = new Vector4(300f, 100f, 5f, -95f);
    public Vector4 trashLayout = new Vector4(190f, 45f, 0f, -38f);
    public Vector4 shelterLayout = new Vector4(190f, 45f, 0f, -38f);
    public Vector4 foodLayout = new Vector4(190f, 45f, 0f, -38f);
    public Vector4 netLayout = new Vector4(330f, 115f, 15f, -100f);

    [Header("Prompt Text (\\n = new line)")]
    public string swimTitle = "SWIM";
    [TextArea] public string swimBody = "";
    public string dashTitle = "DASH!";
    [TextArea] public string dashBody = "Press SPACE to dash.";
    public string foodTitle = "FOOD";
    [TextArea] public string foodBody = "Restores HP.";
    public string trashTitle = "TRASH!";
    [TextArea] public string trashBody = "Decreases HP.";
    public string shelterTitle = "SHELTER!";
    [TextArea] public string shelterBody = "Hide in the coral.";
    public string netTitle = "NETS!";
    [TextArea] public string netBody = "Dash through.\nCaught? Mash SPACE!";

    [Header("HP Bar Reveal")]
    public float hudRevealTime = 0.6f;
    public float hudSlideDistance = 600f;

    [Header("Text")]
    public Text punch;
    public Text hint;
    public Text distance;

    private float fadeTarget, fadeSpeed = 1f;
    private float letterbox, letterboxTarget, letterboxVelocity;
    private float danger, warningAlpha;
    private float promptAlpha, promptTarget, promptShownAt, promptDim;
    private float punchTime = -10f, punchDuration = 1f;
    private float hintTime = -10f, hintDuration;
    private float distanceAlpha, distanceTarget;
    private Image cardBorder;

    private RectTransform hudBar;
    private CanvasGroup hudGroup;
    private Vector2? hudHome;
    private float hudRevealAt = -1f;

    public bool PromptVisible => promptTarget > 0f;
    public float PromptAge => Time.unscaledTime - promptShownAt;

    void Awake()
    {
        if (vignette != null && vignette.sprite == null) vignette.sprite = MakeVignette();
        if (edgeWarning != null)
        {
            // Red around all four edges (not just the left), so it's seen wherever you're looking.
            edgeWarning.sprite = MakeBorderGradient();
            RectTransform wrt = edgeWarning.rectTransform;
            wrt.anchorMin = Vector2.zero;
            wrt.anchorMax = Vector2.one;
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.offsetMin = wrt.offsetMax = Vector2.zero;
        }
        StyleKeycaps();
        BuildCardPicture();
        DressCard();
        if (prompt != null) ContinueIndicator.AddTo(prompt.transform as RectTransform, promptBody != null ? promptBody.font : null);
        SetAlpha(vignette, 0f);
        SetAlpha(edgeWarning, 0f);
        if (prompt != null) prompt.alpha = 0f;
        if (dim != null) SetAlpha(dim, 0f);
        if (punch != null) punch.enabled = false;
        if (hint != null) hint.enabled = false;
        if (distance != null) SetAlpha(distance, 0f);
    }

    // ------------------------------------------------------------------ API

    public void SetFade(float alpha) { fadeTarget = alpha; if (fade != null) fade.alpha = alpha; }
    public void FadeTo(float alpha, float seconds) { fadeTarget = alpha; fadeSpeed = seconds > 0f ? 1f / seconds : 1000f; }

    public void SetLetterbox(float amount, bool instant = false)
    {
        letterboxTarget = Mathf.Clamp01(amount);
        if (instant) { letterbox = letterboxTarget; letterboxVelocity = 0f; ApplyLetterbox(); }
    }

    public void SetDanger(float value) => danger = Mathf.Clamp01(value);
    public void FlashWarning() => warningAlpha = 1f;

    // Whole-screen red flash for taking a hit (the shark's bite). Built on first use.
    [Tooltip("Peak strength of the red flash when the fish is hurt.")]
    [Range(0f, 1f)] public float hurtFlashOpacity = 0.5f;
    public float hurtFlashSeconds = 0.5f;
    private Image hurtFlash;
    private float hurtAlpha;
    public void FlashHurt()
    {
        if (hurtFlash == null)
        {
            Transform parent = edgeWarning != null ? edgeWarning.transform.parent : (vignette != null ? vignette.transform.parent : null);
            if (parent == null) return;
            GameObject go = new GameObject("Hurt Flash", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            hurtFlash = go.GetComponent<Image>();
            hurtFlash.color = new Color(0.95f, 0.05f, 0.05f, 0f);
            hurtFlash.raycastTarget = false;
            if (edgeWarning != null) go.transform.SetSiblingIndex(edgeWarning.transform.GetSiblingIndex() + 1);
        }
        hurtAlpha = 1f;
    }

    public void Punch(string text, float seconds = 1.1f)
    {
        if (punch == null) return;
        punch.text = text;
        punch.enabled = true;
        punchTime = Time.unscaledTime;
        punchDuration = seconds;
    }

    public void Hint(string text, float seconds = 4f)
    {
        if (hint == null) return;
        hint.text = text;
        hint.enabled = true;
        hintTime = Time.unscaledTime;
        hintDuration = seconds;
    }

    public void ShowDistance(bool show) => distanceTarget = show ? 1f : 0f;
    public void SetDistance(float meters) { if (distance != null) distance.text = Mathf.FloorToInt(meters) + " m"; }
    // A quick pop of the distance counter (every 100 m, a new best), tinted gold for a moment.
    private float distancePop;
    private Color distanceBaseColor = Color.clear;
    public void PulseDistance() => distancePop = 1f;

    // cardY: where the card sits, in reference pixels from the screen center (up is positive).
    public void ShowPrompt(Prompt kind, float cardY = 20f)
    {
        if (prompt == null) return;
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
        if (swimKeys != null) swimKeys.SetActive(kind == Prompt.Swim);
        if (dashKeys != null) dashKeys.SetActive(kind == Prompt.Dash || kind == Prompt.Net);

        string title = kind == Prompt.Swim ? swimTitle : kind == Prompt.Dash ? dashTitle
                     : kind == Prompt.Shelter ? shelterTitle : kind == Prompt.Food ? foodTitle
                     : kind == Prompt.Net ? netTitle : trashTitle;
        string body = kind == Prompt.Swim ? swimBody : kind == Prompt.Dash ? dashBody
                    : kind == Prompt.Shelter ? shelterBody : kind == Prompt.Food ? foodBody
                    : kind == Prompt.Net ? netBody : trashBody;
        // The lesson card shows the same name and picture as the Catalog page it adds.
        CatalogEntry entry = CatalogEntryOf(kind);
        if (useCatalogNames && entry != null && !string.IsNullOrEmpty(entry.title)) title = entry.title.ToUpperInvariant();
        Sprite pic = entry != null ? Catalog.IconFor(entry) : null;
        bool hasPicture = pic != null;
        cardEntry = entry;
        if (entry != null) CatalogUI.Covered(entry.id);   // this card says it: no "added to catalog" banner too
        // The key lessons (swim, dash) carry on when you press the key they teach, so no ENTER mark.
        Transform cont = prompt.transform.Find("Continue");
        if (cont != null) cont.gameObject.SetActive(kind != Prompt.Swim && kind != Prompt.Dash);
        if (learnMore != null) learnMore.gameObject.SetActive(entry != null);
        float extra = hasPicture ? pictureExtraWidth : 0f;
        // The lesson cards' words are in Resources/Tutorials/cards.json (the fields above are only a fallback).
        TutorialBook.Words(kind == Prompt.Swim ? "swim" : kind == Prompt.Dash ? "dash" : kind == Prompt.Shelter ? "shelter" : "",
                           ref title, ref body);
        if (promptTitle != null) promptTitle.text = title;
        if (promptBody != null) promptBody.text = body.Replace("\\n", "\n");

        // Size the card to what it holds, so there's no big empty space.
        // (height, title y, keys y, body y) in reference pixels.
        Vector4 layout = kind == Prompt.Swim ? swimLayout : kind == Prompt.Dash ? dashLayout
                       : kind == Prompt.Shelter ? shelterLayout : kind == Prompt.Food ? foodLayout
                       : kind == Prompt.Net ? netLayout : trashLayout;
        if (prompt.transform is RectTransform rt)
        {
            rt.sizeDelta = new Vector2(cardWidth + extra, layout.x);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, cardY);
        }
        SetY(promptTitle, layout.y, cardWidth - 40f);
        SetY(promptBody, layout.w, cardWidth - 40f);
        SetX(promptTitle, extra * 0.5f);  // text moves right to make room for the picture
        SetX(promptBody, extra * 0.5f);
        PlaceCardPicture(hasPicture, pic, cardWidth + extra);
        if (swimKeys != null) SetY(swimKeys.transform as RectTransform, layout.z);
        if (dashKeys != null) SetY(dashKeys.transform as RectTransform, layout.z);

        // The trash and shelter cards skip this dim: the director dims the world behind
        // the highlighted object instead.
        promptDim = (kind == Prompt.Trash || kind == Prompt.Shelter || kind == Prompt.Food || kind == Prompt.Net) ? 0f : dimOpacity;
        promptTarget = 1f;
        promptShownAt = Time.unscaledTime;
        if (!cardCounted) { cardCounted = true; CatalogUI.CardOpened(); }  // the catalog toast waits for the card
    }

    public void HidePrompt()
    {
        if (promptTarget > 0f) AudioManager.Sfx("ui_select", 0.7f, 0.03f);
        promptTarget = 0f;
        if (cardCounted) { cardCounted = false; CatalogUI.CardClosed(); }
    }

    void OnDestroy()
    {
        if (cardCounted) { cardCounted = false; CatalogUI.CardClosed(); }
    }

    // ---- catalog picture on the card ----

    private bool cardCounted;
    private Image pictureFrame, picture;
    private Text learnMore;
    private CatalogEntry cardEntry;  // the Catalog page this card introduces (null for swim/dash)

    static CatalogEntry CatalogEntryOf(Prompt kind)
    {
        switch (kind)
        {
            case Prompt.Food: return Catalog.Get("seaweed");
            case Prompt.Trash: return Catalog.Get("trash");
            case Prompt.Shelter: return Catalog.Get("coral");
            case Prompt.Net: return Catalog.Get("net");
            default: return null;
        }
    }

    void BuildCardPicture()
    {
        if (prompt == null) return;
        Transform old = prompt.transform.Find("Catalog Picture");
        if (old != null) Destroy(old.gameObject);

        pictureFrame = UIKit.Image("Catalog Picture", prompt.transform, new Color(0.1f, 0.2f, 0.35f, 1f));
        UIKit.Center(pictureFrame.rectTransform, new Vector2(116f, 116f), Vector2.zero);
        picture = UIKit.Image("Picture", pictureFrame.rectTransform, Color.white);
        UIKit.Stretch(picture.rectTransform, 10f);
        picture.preserveAspect = true;
        pictureFrame.gameObject.SetActive(false);

        // "[F] LEARN MORE" in the bottom-left corner (the ENTER mark is bottom-right).
        Transform oldHint = prompt.transform.Find("Learn More");
        if (oldHint != null) Destroy(oldHint.gameObject);
        learnMore = UIKit.Text("Learn More", prompt.transform, "[F] LEARN MORE", 14, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        RectTransform lr = learnMore.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = Vector2.zero;
        lr.sizeDelta = new Vector2(280f, 30f);
        lr.anchoredPosition = new Vector2(22f, 16f);
        learnMore.gameObject.SetActive(false);
    }

    void PlaceCardPicture(bool show, Sprite sprite, float cardTotalWidth)
    {
        if (pictureFrame == null) return;
        pictureFrame.gameObject.SetActive(show);
        if (!show) return;
        picture.sprite = sprite;
        pictureFrame.rectTransform.anchoredPosition = new Vector2(-cardTotalWidth * 0.5f + 80f, 0f);
    }

    static void SetX(Graphic g, float x)
    {
        if (g == null) return;
        g.rectTransform.anchoredPosition = new Vector2(x, g.rectTransform.anchoredPosition.y);
    }

    // ------------------------------------------------------------------ HP bar reveal

    // Hides the HP bar (during the opening cinematic) and slides it in from the left later.
    public void HideHud(RectTransform bar)
    {
        if (bar == null) return;
        hudBar = bar;
        if (hudHome == null) hudHome = bar.anchoredPosition;
        hudGroup = bar.GetComponent<CanvasGroup>();
        if (hudGroup == null) hudGroup = bar.gameObject.AddComponent<CanvasGroup>();
        hudGroup.alpha = 0f;
        hudRevealAt = -1f;
    }

    public void RevealHud(float delay = 0f)
    {
        if (hudBar == null) return;
        hudRevealAt = Time.unscaledTime + delay;
    }

    void AnimateHud()
    {
        if (hudBar == null || hudRevealAt < 0f || hudHome == null) return;
        float t = (Time.unscaledTime - hudRevealAt) / Mathf.Max(0.01f, hudRevealTime);
        if (t < 0f) return;
        t = Mathf.Clamp01(t);
        // Slides in from off the left edge with a little overshoot, fading in.
        const float back = 1.70158f;
        float ease = 1f + (back + 1f) * Mathf.Pow(t - 1f, 3f) + back * Mathf.Pow(t - 1f, 2f);
        Vector2 home = hudHome.Value;
        hudBar.anchoredPosition = new Vector2(Mathf.LerpUnclamped(home.x - hudSlideDistance, home.x, ease), home.y);
        hudGroup.alpha = Mathf.Clamp01(t * 2.5f);
        if (t >= 1f) hudRevealAt = -1f;
    }

    // ------------------------------------------------------------------ animation

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        AnimateHud();

        // F on a card opens the Catalog page for what it introduces (the game is already paused).
        if (promptTarget > 0f && cardEntry != null && PromptAge > 0.3f && !CatalogUI.SwallowsKeys &&
            Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            CatalogUI.Open(cardEntry);

        if (fade != null) fade.alpha = Mathf.MoveTowards(fade.alpha, fadeTarget, fadeSpeed * dt);

        letterbox = Mathf.SmoothDamp(letterbox, letterboxTarget, ref letterboxVelocity, 0.35f, Mathf.Infinity, dt);
        ApplyLetterbox();

        // Vignette: grows with danger and beats faster the closer the shark is.
        if (vignette != null)
        {
            float beat = 0.8f + 0.2f * Mathf.Sin(now * Mathf.Lerp(4f, 12f, danger));
            float target = danger * danger * maxVignette * beat;
            SetAlpha(vignette, Mathf.MoveTowards(vignette.color.a, target, 3f * dt));
        }

        if (hurtFlash != null)
        {
            hurtAlpha = Mathf.MoveTowards(hurtAlpha, 0f, dt / Mathf.Max(0.05f, hurtFlashSeconds));
            SetAlpha(hurtFlash, hurtAlpha * hurtAlpha * hurtFlashOpacity);   // quick drop-off
        }
        if (edgeWarning != null)
        {
            warningAlpha = Mathf.MoveTowards(warningAlpha, 0f, 1.6f * dt);
            float blink = 0.6f + 0.4f * Mathf.Sin(now * 30f);
            SetAlpha(edgeWarning, warningAlpha * blink * warningOpacity);
        }

        // Prompt card: fades in with a little pop; keys light up while held.
        promptAlpha = Mathf.MoveTowards(promptAlpha, promptTarget, 5f * dt);
        if (prompt != null)
        {
            prompt.alpha = promptAlpha;
            float pop = promptTarget > 0f ? 1f + 0.08f * Mathf.Exp(-12f * (now - promptShownAt)) : 1f;
            prompt.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, promptAlpha) * pop;
        }
        if (dim != null) SetAlpha(dim, promptAlpha * promptDim);
        if (keys != null && Keyboard.current != null)
            foreach (KeyIcon k in keys)
                if (k != null && k.fill != null)
                    k.fill.color = Keyboard.current[k.key].isPressed ? CardStyle.KeyFaceDown : keyFace;

        if (punch != null && punch.enabled)
        {
            float t = (now - punchTime) / punchDuration;
            if (t >= 1f) punch.enabled = false;
            else
            {
                float scale = t < 0.15f ? Mathf.Lerp(1.6f, 1f, t / 0.15f) : 1f;  // slam in
                punch.transform.localScale = Vector3.one * scale;
                SetAlpha(punch, t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f);
            }
        }

        if (hint != null && hint.enabled)
        {
            float t = now - hintTime;
            if (t >= hintDuration) hint.enabled = false;
            else SetAlpha(hint, Mathf.Min(Mathf.Clamp01(t / 0.3f), Mathf.Clamp01((hintDuration - t) / 0.6f)));
        }

        if (distance != null)
        {
            distanceAlpha = Mathf.MoveTowards(distanceAlpha, distanceTarget, 2f * dt);
            if (distanceBaseColor == Color.clear) distanceBaseColor = distance.color;
            distancePop = Mathf.MoveTowards(distancePop, 0f, 2.5f * dt);
            Color dc = Color.Lerp(distanceBaseColor, ComboMeter.Gold, distancePop);
            distance.color = dc;
            distance.rectTransform.localScale = Vector3.one * (1f + 0.4f * distancePop * distancePop);
            SetAlpha(distance, distanceAlpha);
        }
    }

    // The scene's own card ("Border" with "Card" on it) given the look every card has (CardStyle).
    void DressCard()
    {
        if (prompt == null) return;
        Transform inner = prompt.transform.Find("Card"), outer = prompt.transform.Find("Border");
        if (inner != null) inner.gameObject.SetActive(false);
        if (outer != null && (cardBorder = outer.GetComponent<Image>()) != null)
        {
            CardStyle.Dress(cardBorder);
            CardStyle.Bubbles(cardBorder.rectTransform);
        }
        if (promptTitle != null) { promptTitle.fontSize = CardStyle.TitleSize; promptTitle.color = CardStyle.TitleColor; }
        if (promptBody != null) { promptBody.fontSize = CardStyle.BodySize; promptBody.color = CardStyle.BodyColor; }
    }

    void ApplyLetterbox()
    {
        float h = letterbox * letterboxHeight;
        if (letterboxTop != null) letterboxTop.sizeDelta = new Vector2(letterboxTop.sizeDelta.x, h);
        if (letterboxBottom != null) letterboxBottom.sizeDelta = new Vector2(letterboxBottom.sizeDelta.x, h);
    }

    static void SetY(Graphic g, float y, float width)
    {
        if (g == null) return;
        RectTransform rt = g.rectTransform;
        rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
        SetY(rt, y);
    }

    static void SetY(RectTransform rt, float y)
    {
        if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }

    static void SetAlpha(Graphic g, float a)
    {
        if (g == null) return;
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    // ------------------------------------------------------------------ generated textures

    // Transparent in the middle, solid toward the edges and corners.
    static Sprite MakeVignette()
    {
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vignette (generated)" };
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = x / (n - 1f) * 2f - 1f, v = y / (n - 1f) * 2f - 1f;
            float d = Mathf.Sqrt(u * u * 0.8f + v * v);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d));
            px[y * n + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // Solid on the left, fading to nothing on the right.
    // Dark flat keycap with a light outline and light label. Each key is
    // "Key X" (outline) > "Fill" (face) + "Label".
    void StyleKeycaps()
    {
        if (keys == null) return;
        foreach (KeyIcon k in keys)
        {
            if (k == null || k.fill == null) continue;
            k.fill.color = keyFace;
            k.fill.rectTransform.offsetMin = new Vector2(4f, 4f);  // thin outline
            k.fill.rectTransform.offsetMax = new Vector2(-4f, -4f);
            Transform key = k.fill.transform.parent;
            if (key == null) continue;
            Image outline = key.GetComponent<Image>();
            if (outline != null) outline.color = keyOutline;
            Transform label = key.Find("Label");
            Text text = label != null ? label.GetComponent<Text>() : null;
            if (text != null) text.color = keyLabel;
        }
    }

    // Solid along all four edges, fading toward the middle.
    static Sprite MakeBorderGradient()
    {
        const int w = 160, h = 90;
        const float band = 18f;  // fade width in texture pixels, same on every edge
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Border Warning (generated)" };
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float d = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
            float a = Mathf.Pow(1f - Mathf.Clamp01(d / band), 2f);
            px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeEdgeGradient()
    {
        const int w = 64, h = 4;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Edge Warning (generated)" };
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float a = Mathf.Pow(1f - x / (w - 1f), 2f);
            px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }
}