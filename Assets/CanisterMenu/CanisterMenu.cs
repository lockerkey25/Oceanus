using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// PROTOTYPE main menu: a canister sunk in an aquarium, on the left of the screen. The label wraps
// around it: OCEANUS on the top band, then one band per menu option, top to bottom. The text is
// placed letter by letter on the curve, so it bends round the can and slides out of view as it turns.
//   Mouse : hover a band to pick it, click to choose. Moving the cursor down/up over the can
//           turns it (it also drifts slowly on its own).
//   Keys  : W/S or Up/Down pick a band, Enter/Space chooses.
//
// Lives in its own scene (MainMenuCanister, built by Oceanus > Prototype > Build Canister Menu Scene).
// It hides that scene's copy of the old title + buttons and drives the existing MenuSelector, so the
// START / ENDLESS / CATALOG / OPTIONS logic in MainMenu is reused unchanged.
public class CanisterMenu : MonoBehaviour
{
    public MainMenu mainMenu;

    [Header("Placement")]
    [Tooltip("Canister centre, as a fraction of the screen (0,0 = bottom-left, 1,1 = top-right).")]
    public Vector2 screenPosition = new Vector2(0.27f, 0.47f);
    [Tooltip("Canister height as a fraction of the screen height.")]
    public float screenHeight = 0.78f;
    [Tooltip("Width / height of the can.")]
    public float aspect = 0.5f;
    [Tooltip("Lean, degrees.")]
    public float tilt = -9f;
    public float bobAmount = 0.06f;
    public float bobSpeed = 0.35f;

    [Header("Look")]
    public Color tinColor = new Color(0.60f, 0.68f, 0.70f);
    public Color titleBand = new Color(0.10f, 0.28f, 0.42f);
    public Color optionBand = new Color(0.86f, 0.80f, 0.64f);
    public Color optionBandAlt = new Color(0.80f, 0.74f, 0.58f);
    public Color textColor = new Color(0.10f, 0.16f, 0.22f);
    public Color titleColor = new Color(0.95f, 0.98f, 1f);
    public Color selectedBand = new Color(0.22f, 0.52f, 0.85f);
    public Color selectedText = Color.white;
    public string sortingLayer = "Default";
    public int sortingOrder = 40;

    [Header("Turning")]
    [Tooltip("Idle drift, degrees per second.")]
    public float idleSpin = 6f;
    [Tooltip("Degrees of turn per pixel of vertical mouse movement over the can.")]
    public float mouseTurn = 0.5f;
    [Tooltip("How many times each label is printed around the can (2 = front and back, so one is always readable).")]
    public int labelRepeats = 2;
    public int optionFontSize = 30;
    public int titleFontSize = 110;

    // ------------------------------------------------------------------ runtime
    MenuSelector selector;
    Camera cam;
    Transform root;
    SpriteRenderer body, glow, highlight;
    readonly List<Sprite> bandHighlights = new List<Sprite>();
    const float Ell = 12f, TexH = 256f;   // lid ellipse half-height and body texture height, px
    RectTransform canvasRect;
    readonly List<GameObject> hidden = new List<GameObject>();
    readonly List<Band> bands = new List<Band>();
    readonly List<Bubble> bubbles = new List<Bubble>();
    Sprite bubbleSprite;

    float spin, spinVel, hover, shownAt, nextBubble;
    int selected, n;
    bool wasOver;
    Vector2 lastMouse;
    float radius, height;   // world units, from the screen fractions

    class Band { public float y0, y1; public bool title; public int option; public List<Glyph> glyphs = new List<Glyph>(); }
    class Glyph { public Text t; public float angle; }
    class Bubble { public Transform t; public SpriteRenderer r; public float speed, wobble, life; }

    // Band layout in "can space": y from -0.5 (bottom) to 0.5 (top).
    const float TitleTop = 0.40f, TitleBottom = 0.22f, OptionsTop = 0.19f, OptionsBottom = -0.40f;

    void OnEnable()
    {
        if (mainMenu == null) mainMenu = FindAnyObjectByType<MainMenu>();
        selector = mainMenu != null ? mainMenu.selector : null;
        cam = Camera.main;
        if (selector == null || cam == null) { Debug.LogWarning("CanisterMenu: no MainMenu/selector or camera."); enabled = false; return; }
        n = selector.labels != null ? selector.labels.Length : 0;
        selected = Mathf.Clamp(selector.Selected, 0, Mathf.Max(0, n - 1));
        HideOldMenu();
        Build();
        shownAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
    }

    void OnDisable()
    {
        foreach (GameObject g in hidden) if (g != null) g.SetActive(true);
        hidden.Clear();
        if (selector != null) selector.enabled = true;
        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        bands.Clear(); bubbles.Clear(); bandHighlights.Clear();
    }

    void HideOldMenu()
    {
        selector.enabled = false;   // stop its input; MainMenu still listens to its Confirmed event
        void Hide(GameObject g) { if (g != null && g.activeSelf) { g.SetActive(false); hidden.Add(g); } }
        if (selector.options != null) foreach (RectTransform r in selector.options) if (r != null) Hide(r.gameObject);
        if (selector.cursor != null) Hide(selector.cursor.gameObject);
        Transform t = FindDeep(selector.transform, "Title");
        if (t != null) Hide(t.gameObject);
    }

    static Transform FindDeep(Transform p, string name)
    {
        foreach (Transform c in p) { if (c.name == name) return c; Transform f = FindDeep(c, name); if (f != null) return f; }
        return null;
    }

    // ------------------------------------------------------------------ build
    void Build()
    {
        height = cam.orthographicSize * 2f * screenHeight;
        radius = height * aspect * 0.5f;

        root = new GameObject("Canister").transform;
        root.SetParent(transform, false);

        // Bands: title, then one per option.
        bands.Add(new Band { y0 = TitleBottom, y1 = TitleTop, title = true, option = -1 });
        float step = n > 0 ? (OptionsTop - OptionsBottom) / n : 0f;
        for (int i = 0; i < n; i++)
            bands.Add(new Band { y1 = OptionsTop - i * step, y0 = OptionsTop - (i + 1) * step + 0.012f, option = i });

        glow = NewSprite("Glow", MakeGlowSprite(), sortingOrder - 1);
        glow.transform.localScale = new Vector3(radius * 3.6f, height * 1.35f, 1f);

        body = NewSprite("Body", MakeBodySprite(), sortingOrder);
        body.transform.localScale = new Vector3(radius * 2f, height * 0.5f, 1f);   // sprite is 1 x 2 units

        for (int i = 0; i < n; i++) bandHighlights.Add(MakeHighlightSprite(bands[i + 1]));
        highlight = NewSprite("Selected Band", n > 0 ? bandHighlights[0] : null, sortingOrder + 1);
        highlight.transform.localScale = body.transform.localScale;

        bubbleSprite = MakeBubbleSprite();

        // Letters live on a screen overlay just under the main menu canvas (so its fade still covers them).
        Canvas mainCanvas = selector.GetComponentInParent<Canvas>();
        Canvas canvas = UIKit.NewCanvas("Canister Label", mainCanvas != null ? mainCanvas.sortingOrder - 1 : 0, transform);
        canvasRect = (RectTransform)canvas.transform;
        Canvas.ForceUpdateCanvases();

        foreach (Band b in bands)
        {
            string s = b.title ? "OCEANUS" : (selector.labels[b.option] != null ? selector.labels[b.option].text.Trim().ToUpperInvariant() : "?");
            Font font = b.title ? UIKit.TitleFont() : UIKit.PixelFont();
            int size = b.title ? titleFontSize : optionFontSize;
            AddGlyphs(b, s, font, size);
        }
    }

    // Lays a word round the can: each letter gets its own angle from its real advance width.
    void AddGlyphs(Band b, string s, Font font, int size)
    {
        float cpu = CanvasUnitsPerWorld();
        font.RequestCharactersInTexture(s, size);
        float[] adv = new float[s.Length];
        float total = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            adv[i] = font.GetCharacterInfo(s[i], out CharacterInfo ci, size) ? ci.advance : size * 0.6f;
            if (!b.title) adv[i] += size * 0.15f;                          // a little tracking for the pixel font
            total += adv[i];
        }
        float toAngle = Mathf.Rad2Deg / Mathf.Max(0.01f, radius * cpu);   // canvas units of arc -> degrees

        for (int rep = 0; rep < Mathf.Max(1, labelRepeats); rep++)
        {
            float centre = rep * 360f / Mathf.Max(1, labelRepeats);
            float a = centre - total * 0.5f * toAngle;
            for (int i = 0; i < s.Length; i++)
            {
                float mid = a + adv[i] * 0.5f * toAngle;
                a += adv[i] * toAngle;
                if (s[i] == ' ') continue;
                Text t = UIKit.Text("ch", canvasRect, s[i].ToString(), size, b.title ? titleColor : textColor);
                t.font = font;
                t.rectTransform.sizeDelta = new Vector2(size * 1.2f, size * 1.4f);
                if (b.title)
                {
                    Outline o = t.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0.03f, 0.09f, 0.19f, 0.9f); o.effectDistance = new Vector2(3f, -3f);
                }
                b.glyphs.Add(new Glyph { t = t, angle = mid });
            }
        }
    }

    float CanvasUnitsPerWorld() => canvasRect.rect.height / Mathf.Max(0.01f, cam.orthographicSize * 2f);

    SpriteRenderer NewSprite(string name, Sprite s, int order)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root, false);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return r;
    }

    // ------------------------------------------------------------------ update
    void Update()
    {
        if (root == null) return;
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;

        Vector3 c = cam.transform.position;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        float bob = Mathf.Sin(now * bobSpeed * Mathf.PI * 2f) * bobAmount * h * 0.1f;
        root.position = new Vector3(c.x - w * 0.5f + w * screenPosition.x, c.y - h * 0.5f + h * screenPosition.y + bob, 0f);
        root.rotation = Quaternion.Euler(0f, 0f, tilt + Mathf.Sin(now * bobSpeed * 1.7f) * 1.2f);

        bool active = selector.interactable && !IsFading() && now - shownAt > selector.inputDelay;

        // Input -------------------------------------------------------
        bool over = false;
        int hoveredBand = -1;
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mp = mouse.position.ReadValue();
            Vector3 wp = cam.ScreenToWorldPoint(new Vector3(mp.x, mp.y, -c.z));
            Vector3 local = root.InverseTransformPoint(wp);
            float u = local.x / radius, v = local.y / height;
            over = Mathf.Abs(u) < 1.05f && Mathf.Abs(v) < 0.52f;
            if (over)
                for (int i = 0; i < n; i++)
                {
                    Band b = bands[i + 1];
                    if (v >= b.y0 - 0.006f && v <= b.y1 + 0.006f) { hoveredBand = i; break; }
                }

            if (active && over)
            {
                float dy = mp.y - lastMouse.y;
                // cursor down -> the can turns; the push carries on briefly as momentum
                if (Mathf.Abs(dy) > 0.01f) spinVel = Mathf.Lerp(spinVel, -dy * mouseTurn / Mathf.Max(dt, 0.001f), 0.5f);
                if (hoveredBand >= 0 && (mp - lastMouse).sqrMagnitude > 0.01f) SetSelected(hoveredBand);
                if (mouse.leftButton.wasPressedThisFrame && hoveredBand >= 0) { SetSelected(hoveredBand); Choose(); }
            }
            lastMouse = mp;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && active && n > 0)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) { SetSelected((selected - 1 + n) % n); spinVel -= 40f; }
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) { SetSelected((selected + 1) % n); spinVel += 40f; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Choose();
        }

        // Turning: idle drift + momentum from the mouse, easing out.
        spinVel = Mathf.Lerp(spinVel, 0f, 1f - Mathf.Exp(-2.5f * dt));
        spin += (idleSpin + spinVel) * dt;

        // Hover glow --------------------------------------------------
        hover = Mathf.MoveTowards(hover, over && active ? 1f : 0f, dt * 4f);
        if (over && !wasOver && active) AudioManager.PlayHover();
        wasOver = over;
        glow.color = new Color(0.6f, 0.92f, 1f, 0.10f + 0.22f * hover + 0.04f * Mathf.Sin(now * 1.7f));

        // Selected band highlight
        if (n > 0)
        {
            highlight.sprite = bandHighlights[selected];
            Color hc = selectedBand; hc.a = active ? 0.85f + 0.15f * Mathf.Sin(now * 4f) : 0.4f;
            highlight.color = hc;
        }

        // Letters round the can --------------------------------------
        float cpu = CanvasUnitsPerWorld();
        foreach (Band b in bands)
        {
            bool sel = b.option == selected;
            float yMid = (b.y0 + b.y1) * 0.5f * height;
            foreach (Glyph g in b.glyphs)
            {
                float a = (g.angle + spin) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(a);
                if (cos <= 0.02f) { if (g.t.enabled) g.t.enabled = false; continue; }
                if (!g.t.enabled) g.t.enabled = true;
                // Bands bow down at the front of the can (we look at it slightly from above).
                float bow = cos * Ell / TexH * height;
                Vector3 world = root.TransformPoint(new Vector3(Mathf.Sin(a) * radius, yMid - bow, 0f));
                Vector2 sp = cam.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 lp);
                RectTransform rt = g.t.rectTransform;
                rt.anchoredPosition = lp;
                rt.localRotation = root.rotation;
                rt.localScale = new Vector3(cos, 1f, 1f);
                Color col = b.title ? titleColor : (sel ? selectedText : textColor);
                col.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.45f, cos)) * (active || b.title ? 1f : 0.55f);
                g.t.color = col;
            }
        }

        UpdateBubbles(dt, now);
    }

    void SetSelected(int i)
    {
        if (i == selected) return;
        selected = i;
        AudioManager.PlayHover();
        selector.Select(i, true);   // keep MenuSelector in step (no sound: snap)
    }

    bool IsFading() => mainMenu != null && mainMenu.fade != null && mainMenu.fade.alpha > 0.5f;

    void Choose()
    {
        if (n == 0) return;
        spinVel += 120f;   // a little roll as it's picked
        selector.ConfirmExternal(selected);
    }

    // ------------------------------------------------------------------ bubbles from the lid seam
    void UpdateBubbles(float dt, float now)
    {
        if (now >= nextBubble)
        {
            nextBubble = now + Random.Range(0.3f, 1.1f) * (1f - 0.5f * hover);
            GameObject g = new GameObject("Bubble");
            g.transform.SetParent(transform, false);
            SpriteRenderer r = g.AddComponent<SpriteRenderer>();
            r.sprite = bubbleSprite; r.sortingLayerName = sortingLayer; r.sortingOrder = sortingOrder + 3;
            g.transform.localScale = Vector3.one * Random.Range(0.05f, 0.15f) * height / 4f;
            g.transform.position = root.TransformPoint(new Vector3(Random.Range(-0.8f, 0.8f) * radius, height * 0.47f, 0f));
            bubbles.Add(new Bubble { t = g.transform, r = r, speed = Random.Range(0.5f, 1.1f), wobble = Random.Range(0f, 6f) });
        }
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            b.life += dt;
            b.t.position += new Vector3(Mathf.Sin(now * 3f + b.wobble) * 0.2f * dt, b.speed * dt, 0f);
            b.r.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - b.life / 7f) * 0.8f);
            if (b.life > 7f) { Destroy(b.t.gameObject); bubbles.RemoveAt(i); }
        }
    }

    // ------------------------------------------------------------------ procedural sprites
    static Texture2D NewTex(int w, int h, FilterMode f = FilterMode.Point) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = f, wrapMode = TextureWrapMode.Clamp };

    // Cylinder 1 x 2 units: lid on top, bands following the curve, shading across.
    Sprite MakeBodySprite()
    {
        const int W = 128, H = (int)TexH;
        const float ell = Ell;
        Texture2D t = NewTex(W, H);
        Color32[] px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W * 2f - 1f;
                float ex = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float top = H - 1 - ell + ex * ell, bot = ell - ex * ell;
                if (y < bot || y > top) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }

                // can-space y of this pixel, with the bands bowed by the cylinder (front lower than edges)
                float v = (y + ex * ell) / H - 0.5f;
                Color col = tinColor;
                foreach (Band b in bands)
                    if (v >= b.y0 && v <= b.y1) col = b.title ? titleBand : (b.option % 2 == 0 ? optionBand : optionBandAlt);
                foreach (Band b in bands)   // thin dark seams
                    if (Mathf.Abs(v - b.y0) < 0.004f || Mathf.Abs(v - b.y1) < 0.004f) col = Color.Lerp(col, Color.black, 0.45f);
                if (Mathf.Abs(v - 0.455f) < 0.006f || Mathf.Abs(v + 0.455f) < 0.006f) col = Color.Lerp(tinColor, Color.black, 0.35f); // rolled rims

                float shade = 0.5f + 0.5f * ex + 0.3f * Mathf.Exp(-Mathf.Pow((u + 0.38f) / 0.16f, 2f)) - 0.2f * Mathf.Pow(Mathf.Abs(u), 6f);

                float dy = (y - (H - 1 - ell)) / ell;   // lid
                if (u * u + dy * dy <= 1f)
                {
                    col = Color.Lerp(tinColor, Color.white, 0.2f);
                    float r2 = u * u + dy * dy;
                    shade = r2 > 0.82f ? 0.65f : (r2 > 0.7f ? 1.05f : 0.85f + 0.12f * dy);
                }
                Color c = col * shade; c.a = 1f;
                if (Mathf.Abs(u) > 0.97f || y - bot < 1.5f || top - y < 1.5f) c = Color.Lerp(c, new Color(0.04f, 0.07f, 0.1f), 0.7f);
                px[y * W + x] = c;
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W, 0, SpriteMeshType.FullRect);
    }

    // Same size as the body (1 x 2 units): only one band painted, bowed like the body's bands, with
    // the same cylinder shading. White, tinted by SpriteRenderer.color.
    static Sprite MakeHighlightSprite(Band b)
    {
        const int W = 128, H = (int)TexH;
        Texture2D t = NewTex(W, H);
        Color32[] px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W * 2f - 1f;
                float ex = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float v = (y + ex * Ell) / H - 0.5f;
                bool inside = v >= b.y0 + 0.004f && v <= b.y1 - 0.004f && Mathf.Abs(u) < 0.97f;
                float s = 0.55f + 0.45f * ex + 0.3f * Mathf.Exp(-Mathf.Pow((u + 0.38f) / 0.16f, 2f));
                px[y * W + x] = inside ? new Color(s, s, s, 1f) : new Color(0f, 0f, 0f, 0f);
            }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W, 0, SpriteMeshType.FullRect);
    }

    static Sprite MakeGlowSprite()
    {
        const int S = 64; Texture2D t = NewTex(S, S, FilterMode.Bilinear);
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
            px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f));
        }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
    }

    static Sprite MakeBubbleSprite()
    {
        const int S = 16; Texture2D t = NewTex(S, S);
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8));
            byte a = d < 7f && d > 5.6f ? (byte)230 : (d <= 5.6f ? (byte)40 : (byte)0);
            if (Mathf.Abs(x - 5) < 1.2f && Mathf.Abs(y - 10) < 1.2f) a = 255;
            px[y * S + x] = new Color32(220, 245, 255, a);
        }
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
    }
}
