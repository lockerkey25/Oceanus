using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// PROTOTYPE main menu: a canister sunk in an aquarium, on the left of the screen. The label wraps
// around it: the OCEANUS logo at the top, then one row per menu option, top to bottom. The options
// are painted straight onto the rusty metal (the game's pixel font, slightly uneven, a little worn); there
// are no coloured label bands. The text is placed letter by letter on the curve, so it bends round the can.
//   Stairs: each option's label sits a step further round the can than the one above it, like a
//           spiral staircase. The can only turns when the selection changes, and it turns exactly
//           far enough to bring the selected label to the middle of the front. It never drifts,
//           so the selected text is always readable. The logo is painted on one spot of the can
//           (above the first option), so it turns away and out of sight as you go down the menu.
//   Mouse : hover a band to pick it, click to choose.
//   Keys  : W/S or Up/Down pick a band, Enter/Space chooses.
//   Rust  : the can has been under sea water for a while: it is rusted all the way round, with
//           a few patches of bare tin left, pits, a few barnacles and algae near the bottom. The rust
//           is painted on the cylinder, so it turns with the can.
//
// Lives in its own scene (MainMenuCanister, built by Oceanus > Scene Setup (already done) > Build Canister Menu Scene).
// It hides that scene's copy of the old title + buttons and drives the existing MenuSelector, so the
// START / ENDLESS / CATALOG / OPTIONS logic in MainMenu is reused unchanged.
[DefaultExecutionOrder(-100)]   // Awake sets up Depth FX's menu lighting before Depth FX builds itself
public class CanisterMenu : MonoBehaviour
{
    public MainMenu mainMenu;

    [Header("Placement")]
    [Tooltip("Canister centre, as a fraction of the screen (0,0 = bottom-left, 1,1 = top-right).")]
    public Vector2 screenPosition = new Vector2(0.27f, 0.46f);
    [Tooltip("Canister height as a fraction of the screen height.")]
    public float screenHeight = 0.62f;
    [Tooltip("Width / height of the can.")]
    public float aspect = 0.72f;
    [Tooltip("Lean, degrees.")]
    public float tilt = 15f;   // positive leans the top to the left
    public float bobAmount = 0.06f;
    public float bobSpeed = 0.35f;

    [Header("Sitting in the water")]
    [Tooltip("How much the can takes on the colour of the water around it, so it belongs to the scene instead of standing out (0 = off).")]
    [Range(0f, 1f)] public float waterBlend = 0.3f;
    [Tooltip("How much of its own colour the can keeps (1 = all). Lower sits it into the scene.")]
    [Range(0f, 1f)] public float canSaturation = 0.72f;
    [Tooltip("How much of the water's colour is veiled over all of the can, rust too; more towards the bottom.")]
    [Range(0f, 0.6f)] public float canVeil = 0.13f;
    public Color waterTint = new Color(0.024f, 0.494f, 0.659f);   // 067ea8, the stages' water

    [Header("Backdrop")]
    [Tooltip("Draw the Abyssal Garden-style scene behind the can (AbyssalBackdrop builds it in code).")]
    public bool abyssalBackdrop = true;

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
    [Tooltip("Where the painted text sits among the sprites, counted from Sorting Order (the can's body). 4 = over the can and its bubbles, under the fish swimming in front of it (MenuAquarium draws those from Sorting Order + 6).")]
    public int labelOrder = 4;

    [Header("Turning (stairs)")]
    [Tooltip("How far round the can each option's label sits from the one above it, in degrees. The can turns by this much per move up or down.")]
    public float stairStep = 32f;
    [Tooltip("Seconds the can takes to turn to the selected label.")]
    public float turnTime = 0.18f;

    [Header("Painted text")]
    [Tooltip("Font for the options, in Resources. Empty = the game's pixel font (Press Start 2P). \"Fonts/Knewave\" = the brush font.")]
    public string paintFont = "";
    public Color paintColor = new Color(0.62f, 0.90f, 0.90f);          // sea-glass aqua
    public Color paintSelectedColor = new Color(1f, 1f, 1f);
    [Tooltip("Painted rings round the can between the rows of text.")]
    public bool dividerLines = true;
    public Color dividerColor = new Color(0.62f, 0.90f, 0.90f, 0.75f);
    public Color paintShadow = new Color(0.12f, 0.05f, 0.03f, 0.85f);
    public int paintSize = 30;
    public int logoSize = 84;
    [Tooltip("How much bigger the selected option is painted.")]
    public float selectedScale = 1.18f;
    [Tooltip("Hand-painted unevenness: each letter is turned and shifted a little (0 = perfectly even).")]
    [Range(0f, 1f)] public float handPainted = 0.6f;

    [Header("Rust")]
    public bool rusty = true;
    [Tooltip("How much of the can has rusted: 0 = a few spots at the rims, 1 = everything.")]
    [Range(0f, 1f)] public float rustCoverage = 0.8f;
    [Tooltip("Barnacles and mussels crusted on the can, thickest round the top and bottom rims.")]
    public int barnacles = 70;
    public Color rustDark = new Color(0.478f, 0.141f, 0.071f);   // 7a2412
    public Color rustMid = new Color(0.741f, 0.227f, 0.106f);    // bd3a1b
    public Color rustLight = new Color(0.886f, 0.369f, 0.165f);  // e25e2a
    public Color algaeColor = new Color(0.353f, 0.659f, 0.227f);  // 5aa83a, the game's seaweed
    public int optionFontSize = 30;
    public int titleFontSize = 110;

    [Header("Look (Oceanus > Scene Setup (already done) > Apply Canister Menu Look sets these)")]
    [Tooltip("Grey metal, before rust.")]
    public Color metalColor = new Color(0.60f, 0.62f, 0.64f);
    [Tooltip("Brightness of the soft sheen down the left of the can (was a narrow 0.22 band plus a crisp line).")]
    [Range(0f, 0.3f)] public float sheenStrength = 0.08f;
    [Tooltip("Saturated outline round the can, the title and the highlight box (the butterfly fish's outline, 2022BD).")]
    public Color outlineColor = new Color(32f / 255f, 34f / 255f, 189f / 255f);
    [Tooltip("Off: OCEANUS is a big title beside the can instead of painted on it.")]
    public bool logoOnCan = false;
    [Tooltip("Big title centre, as a fraction of the screen.")]
    public Vector2 titlePosition = new Vector2(0.69f, 0.50f);
    public int bigTitleSize = 200;   // the original title's size
    [Tooltip("Box, > pointer and swimming fish on the selected option, like the original menu.")]
    public bool hoverBox = true;
    public Color boxFill = new Color(0.20f, 0.50f, 0.82f, 0.55f);

    [Header("Aquarium")]
    [Tooltip("The game's NPC fish and trash in the water around the can (replaces the backdrop's made-up junk).")]
    public bool aquarium = true;
    public Sprite[] aquariumFish;
    public Sprite[] aquariumTrash;

    [Header("Dramatic light (applied to Depth FX when the menu starts)")]
    public bool dramaticLight = true;
    [Range(0f, 2f)] public float rayStrength = 0.5f;
    [Range(0f, 1.5f)] public float sceneLight = 0.85f;
    [Range(0f, 4f)] public float spotStrength = 1.6f;
    public Vector2 lightSource = new Vector2(0.42f, 1.25f);
    [Tooltip("Lightens the backdrop's water (0 = the original deep blue).")]
    [Range(0f, 1f)] public float backgroundLighten = 0.6f;
    [Tooltip("How far the water surface is above the top of the screen (world units). More = deeper, less surface.")]
    public float surfaceAbove = 2.2f;

    [Header("Underwater light on the can (Resources/Shaders/CanisterUnderwater)")]
    public bool underwaterLight = true;
    [Tooltip("The moving net of light the waves cast on it.")]
    [Range(0f, 2f)] public float canCaustics = 0.6f;
    [Tooltip("How dim the underside and the far side are.")]
    [Range(0f, 1f)] public float canShade = 0.4f;
    [Tooltip("Shine of the bare, wet metal (weak under water).")]
    [Range(0f, 1f)] public float canShine = 0.16f;

    [Header("Story look (MenuLook.cs)")]
    [Tooltip("Auto: the water follows the story (shark chase light blue, reef and bird as set above, whale and Oceanus deep blue). Pick one here to preview it.")]
    public MenuLook.Kind previewLook = MenuLook.Kind.Auto;
    public MenuLook.Palette Palette { get; private set; }   // null = the coral look (the settings above)
    Color glowColor = new Color(0.6f, 0.92f, 1f);

    // ------------------------------------------------------------------ runtime
    MenuSelector selector;
    Camera cam;
    Transform root;
    SpriteRenderer body, glow, highlight;
    Material wetMat;
    readonly List<Sprite> bandHighlights = new List<Sprite>();
    const float Ell = 12f, TexH = 256f;   // lid ellipse half-height and body texture height, px
    const float RimPx = 9f;                // how tall the seam rim at each end is, px: what makes the ends read as thick metal
    const float RimOut = 0.955f;           // how far the rims reach, of the half width (the wall is 0.93): just proud of it
    RectTransform canvasRect;
    readonly List<GameObject> hidden = new List<GameObject>();
    readonly List<Band> bands = new List<Band>();
    readonly List<Bubble> bubbles = new List<Bubble>();
    Sprite bubbleSprite;

    float spin, spinVel, hover, shownAt, nextBubble;

    // body painting (the base colours are fixed; the rust layer is sampled round the cylinder as it turns)
    const int BodyW = 184, BodyH = (int)TexH, RustW = 256, RustH = 128;
    Texture2D bodyTex, bodyNormal;
    Color32[] bodyPx;
    Color[] baseCol;        // colour before rust and shading
    float[] baseShade;
    byte[] pxKind;          // 0 outside, 1 side wall, 2 lid, +4 = dark edge
    float[] pxTheta, pxV;
    float[] lidU, lidDy;    // lid pixels: where on the lid (unit disc; dy = -1 is the front rim, nearest us)
    Color lidTin;
    bool[] pxLine;          // painted divider ring between rows   // where on the cylinder each side pixel is (degrees from the front, can-space y)
    float[,] rustMap, rustTone;
    byte[,] rustExtra;      // 1 barnacle shell, 2 barnacle mouth, 3 algae, 4 pit
    float paintedSpin = float.NaN;
    int paintedSelected = -1;
    float labelToAngle = 1f;
    int selected, n;
    bool wasOver;
    Vector2 lastMouse;
    float radius, height;   // world units, from the screen fractions

    class Band { public float y0, y1, centre, half, width; public bool title; public int option; public List<Glyph> glyphs = new List<Glyph>(); }
    class Glyph { public Text t; public float angle, offset, rot, dy, wear = 1f; }   // offset: from the label's middle, in canvas units
    float layoutCpu = float.NaN;   // canvas units per world unit the letters were last laid out with
    // The highlight's extent measured from where the selected letters really are on screen (label-space
    // degrees), so it always covers the text whatever the first frames did to the layout.
    float measA0 = float.NaN, measA1 = float.NaN, measPadA, measLeadA; int measSel = -1;
    [Tooltip("Debug: log the highlight box measurement to the Console.")]
    public bool logBoxLayout = false;
    class Bubble { public Transform t; public SpriteRenderer r; public float speed, wobble, life, size, big; }

    // Band layout in "can space": y from -0.5 (bottom) to 0.5 (top).
    const float TitleTop = 0.40f, TitleBottom = 0.22f, OptionsTop = 0.19f, OptionsBottom = -0.40f;

    void Awake()
    {
        Palette = MenuLook.For(MenuLook.Resolve(previewLook));   // before the backdrop and the lights are built
        if (Palette != null) { waterTint = Palette.canWater; glowColor = Palette.glow; }
        if (!dramaticLight) return;
        Camera mc = Camera.main;
        DepthFX fx = FindAnyObjectByType<DepthFX>(FindObjectsInactive.Include);
        if (fx != null)
        {
            fx.godRays = true; fx.raysFan = true; fx.raysIntensity = rayStrength; fx.raysDepthFade = 0f;
            fx.raysSource = lightSource; fx.raysFanWidth = 0.95f; fx.raysSourceGlow = 0.15f;
            // The rays shine in the water behind the can, not over it (over it they striped the can with light lines).
            fx.raysSortingLayer = sortingLayer; fx.raysOrder = sortingOrder - 2;
            fx.globalLightScale = sceneLight; fx.spotLight = true; fx.spotIntensity = spotStrength;
            fx.caustics = true; fx.causticsIntensity = 0.12f; fx.marineSnow = false; fx.parallaxRidges = false; fx.foregroundKelp = false;
            fx.surfacePlane = true; fx.planeSortingLayer = sortingLayer; fx.planeOrder = sortingOrder - 29;   // just over the backdrop's water
            fx.planeBelowFade = 0.25f; fx.planeDrift = 0.15f; fx.maxTint = 0.12f; fx.diverLight = false; fx.raysLightFish = false;
        }
        if (fx != null && Palette != null)
        {
            fx.raysColor = Palette.rays; fx.spotColor = Palette.spot; fx.causticsIntensity = Palette.caustics;
            fx.waterColor = Palette.surfaceWater; fx.planeGrade = Palette.surfaceGrade;
        }
        WaterSurface ws = FindAnyObjectByType<WaterSurface>(FindObjectsInactive.Include);
        // Deeper in the water: the surface sits well above the screen, and underwater fog swallows the far
        // part of it, so the menu shows less surface and the can reads as properly submerged.
        if (ws != null && mc != null) { ws.restY = mc.transform.position.y + mc.orthographicSize + surfaceAbove; ws.showTint = false; }
        if (fx != null) { fx.planeWaterFog = 0.15f; fx.rayShadows = true; fx.rayShadowDensity = 3.5f; fx.shadowMaskHeight = 240; fx.raysPixel = 1f / 30f; fx.raysWaveFocus = 14f; }
        // These are saved switched OFF in this scene; without them there is no light at all. Water Surface
        // first (Depth FX reads its art and height), then the effects.
        if (ws != null && !ws.gameObject.activeSelf) ws.gameObject.SetActive(true);
        if (fx != null && !fx.gameObject.activeSelf) fx.gameObject.SetActive(true);
        WaterFX wfx = FindAnyObjectByType<WaterFX>(FindObjectsInactive.Include);
        if (wfx != null && !wfx.gameObject.activeSelf) wfx.gameObject.SetActive(true);
    }

    void OnEnable()
    {
        if (mainMenu == null) mainMenu = FindAnyObjectByType<MainMenu>();
        if (mainMenu != null) mainMenu.EnsureStoryOptions();   // CONTINUE / STAGE SELECT, before the labels are read
        selector = mainMenu != null ? mainMenu.selector : null;
        cam = Camera.main;
        if (selector == null || cam == null) { Debug.LogWarning("CanisterMenu: no MainMenu/selector or camera."); enabled = false; return; }
        n = selector.labels != null ? selector.labels.Length : 0;
        selected = Mathf.Clamp(selector.Selected, 0, Mathf.Max(0, n - 1));
        HideOldMenu();
        if (abyssalBackdrop && GetComponent<AbyssalBackdrop>() == null) gameObject.AddComponent<AbyssalBackdrop>();
        if (aquarium && GetComponent<MenuAquarium>() == null) gameObject.AddComponent<MenuAquarium>();   // reads its sprites from here
        Build();
        spin = -selected * stairStep; spinVel = 0f;   // start with the selected label in the middle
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
        if (body != null) DepthFX.RemoveOccluder(body);
        if (wetMat != null) Destroy(wetMat);
        MenuAquarium aq = GetComponent<MenuAquarium>();
        if (aq != null) Destroy(aq);
        measSel = -1; measA0 = measA1 = float.NaN; layoutCpu = float.NaN;
        bigTitle = null; box = null; pointer = null; fish = null; fishImage = null; paintedSelected = -1; continueCaption = null;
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
        // Title band (empty when the logo is a big title beside the can), then one band per option.
        float optTop = logoOnCan ? OptionsTop : TitleTop - 0.02f;
        bands.Add(logoOnCan ? new Band { y0 = TitleBottom, y1 = TitleTop, title = true, option = -1 }
                            : new Band { y0 = TitleTop, y1 = TitleTop, title = true, option = -1 });
        float step = n > 0 ? (optTop - OptionsBottom) / n : 0f;
        for (int i = 0; i < n; i++)
            bands.Add(new Band { y1 = optTop - i * step, y0 = optTop - (i + 1) * step + 0.012f, option = i });

        glow = NewSprite("Glow", MakeGlowSprite(), sortingOrder - 1);
        glow.transform.localScale = new Vector3(radius * 3.6f, height * 1.35f, 1f);

        body = NewSprite("Body", MakeBodySprite(), sortingOrder);
        body.transform.localScale = new Vector3(radius * 2f, height * BodyW / (float)BodyH, 1f);
        DepthFX.AddOccluder(body);   // the can blocks the god rays: a shadow shaft falls behind it   // sprite is 1 unit wide, BodyH / BodyW tall

        if (underwaterLight) BuildWetLight();

        // (No coloured band behind the selected option any more: the paint itself shows it.)

        bubbleSprite = MakeBubbleSprite();

        // Letters live on a camera-space canvas sorted among the sprites: just above the can (and the
        // bubbles from its lid), but under the fish that swim in front of it, so those fish pass over
        // the text too. The main menu canvas is a screen overlay, so its fade still covers them.
        Canvas canvas = UIKit.NewCanvas("Canister Label", 0, transform);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = Mathf.Clamp(-cam.transform.position.z - 0.5f, cam.nearClipPlane + 0.01f, cam.farClipPlane - 0.01f);
        canvas.sortingLayerName = sortingLayer;
        canvas.sortingOrder = sortingOrder + labelOrder;
        canvasRect = (RectTransform)canvas.transform;
        Canvas.ForceUpdateCanvases();

        if (hoverBox) BuildBox();   // under the letters
        if (!logoOnCan) BuildBigTitle();
        BuildContinueCaption();
        foreach (Band b in bands)
        {
            if (b.title && !logoOnCan) continue;
            string s = b.title ? "OCEANUS" : (selector.labels[b.option] != null ? selector.labels[b.option].text.Trim().ToUpperInvariant() : "?");
            Font brush = string.IsNullOrEmpty(paintFont) ? null : Resources.Load<Font>(paintFont);
            Font font = b.title ? UIKit.TitleFont() : (brush != null ? brush : UIKit.PixelFont());
            int size = b.title ? logoSize : paintSize;
            AddGlyphs(b, s, font, size, b.title ? 0f : b.option * stairStep);
        }
    }

    // The water's light, a second picture of the can over the first (see the shader).
    void BuildWetLight()
    {
        Shader shader = Resources.Load<Shader>("Shaders/CanisterUnderwater");
        if (shader == null) return;
        wetMat = new Material(shader) { name = "Canister Underwater" };
        wetMat.SetTexture("_NormalMap", bodyNormal);
        DepthFX fx = FindAnyObjectByType<DepthFX>(FindObjectsInactive.Include);
        wetMat.SetColor("_LightColor", fx != null ? Color.Lerp(fx.spotColor, Color.white, 0.2f) : new Color(0.8f, 0.95f, 1f));
        wetMat.SetColor("_Water", waterTint);
        wetMat.SetColor("_Outline", outlineColor);
        wetMat.SetFloat("_Caustic", canCaustics);
        wetMat.SetFloat("_Shade", canShade);
        wetMat.SetFloat("_Shine", canShine);
        SpriteRenderer wet = new GameObject("Water Light").AddComponent<SpriteRenderer>();
        wet.transform.SetParent(body.transform, false);
        wet.sprite = body.sprite;
        wet.sharedMaterial = wetMat;
        wet.sortingLayerName = sortingLayer;
        wet.sortingOrder = sortingOrder + 1;
    }

    // Lays a word round the can: each letter gets its own angle from its real advance width.
    void AddGlyphs(Band b, string s, Font font, int size, float centre)
    {
        float cpu = CanvasUnitsPerWorld();
        font.RequestCharactersInTexture(s, size);
        float[] adv = new float[s.Length];
        float total = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            adv[i] = font.GetCharacterInfo(s[i], out CharacterInfo ci, size) ? ci.advance : size * 0.6f;
            if (!b.title) adv[i] += size * (font == UIKit.PixelFont() ? 0.15f : 0.05f);   // a little tracking (more for the pixel font)
            total += adv[i];
        }
        float toAngle = Mathf.Rad2Deg / Mathf.Max(0.01f, radius * cpu);   // canvas units of arc -> degrees
        labelToAngle = toAngle;
        b.centre = centre; b.half = total * 0.5f * toAngle;   // where the label sits round the can (for the highlight)
        b.width = total; layoutCpu = cpu;

        {
            float a = centre - total * 0.5f * toAngle;
            for (int i = 0; i < s.Length; i++)
            {
                float mid = a + adv[i] * 0.5f * toAngle;
                a += adv[i] * toAngle;
                if (s[i] == ' ') continue;
                Text t = UIKit.Text("ch", canvasRect, s[i].ToString(), size, b.title ? titleColor : paintColor);
                t.font = font;
                t.rectTransform.sizeDelta = new Vector2(size * 1.6f, size * 1.6f);
                if (b.title)
                {
                    Outline o = t.gameObject.AddComponent<Outline>();
                    o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(3f, -3f);
                }
                Glyph g = new Glyph { t = t, angle = mid, offset = (mid - centre) / toAngle };
                if (!b.title)
                {
                    Shadow sh = t.gameObject.AddComponent<Shadow>();   // dark edge so pale paint reads on rust
                    sh.effectColor = paintShadow; sh.effectDistance = new Vector2(2f, -2f);
                    // hand-painted: every letter a touch crooked, a touch high or low, and worn by a different amount
                    g.rot = (Hash(i, b.option, 41) - 0.5f) * 12f * handPainted;
                    g.dy = (Hash(i, b.option, 43) - 0.5f) * size * 0.14f * handPainted;
                    g.wear = 1f - 0.3f * handPainted * Hash(i, b.option, 47);
                }
                b.glyphs.Add(g);
            }
        }
    }

    // Canvas units per world unit. Worked out from the CanvasScaler's own settings rather than read from
    // canvasRect.rect: on the very first frame the scaler hasn't run yet, so the rect is still in raw screen
    // pixels. That made the labels' spacing (and the highlight box measured from it) come out too narrow on
    // first entering the menu, until something rebuilt it (going into Options and back).
    float CanvasUnitsPerWorld()
    {
        float pxH = cam.pixelHeight, pxW = cam.pixelWidth, scale = 1f;
        CanvasScaler sc = canvasRect != null ? canvasRect.GetComponent<CanvasScaler>() : null;
        if (sc != null && sc.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && sc.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight)
        {
            float lw = Mathf.Log(pxW / sc.referenceResolution.x, 2f), lh = Mathf.Log(pxH / sc.referenceResolution.y, 2f);
            scale = Mathf.Pow(2f, Mathf.Lerp(lw, lh, sc.matchWidthOrHeight));
        }
        else if (canvasRect != null)
        {
            Canvas c = canvasRect.GetComponent<Canvas>();
            if (c != null) scale = c.scaleFactor;
        }
        return pxH / Mathf.Max(0.0001f, scale) / Mathf.Max(0.01f, cam.orthographicSize * 2f);
    }

    SpriteRenderer NewSprite(string name, Sprite s, int order)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root, false);
        SpriteRenderer r = LitSprites.Apply(g.AddComponent<SpriteRenderer>());   // lit: reacts to 2D lights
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
        // Water moves in little circles under waves: up and down, and to and fro a quarter turn behind. The can is
        // heavy at the bottom and drags in the water, so its lean follows the push a moment late.
        float swell = now * bobSpeed * Mathf.PI * 2f;
        float surge = Mathf.Cos(swell) * bobAmount * h * 0.05f;
        float lean = tilt + Mathf.Sin(swell - 0.9f) * 1.1f + Mathf.Sin(now * bobSpeed * 1.7f) * 0.5f;
        root.position = new Vector3(c.x - w * 0.5f + w * screenPosition.x + surge, c.y - h * 0.5f + h * screenPosition.y + bob, 0f);
        root.rotation = Quaternion.Euler(0f, 0f, lean);
        if (wetMat != null)
        {
            wetMat.SetVector("_CanRect", new Vector4(root.position.x, root.position.y, radius * 2f, height));
            wetMat.SetFloat("_Tilt", lean * Mathf.Deg2Rad);
        }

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
                if (hoveredBand >= 0 && (mp - lastMouse).sqrMagnitude > 0.01f) SetSelected(hoveredBand);
                if (mouse.leftButton.wasPressedThisFrame && hoveredBand >= 0) { SetSelected(hoveredBand); Choose(); }
            }
            lastMouse = mp;
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && active && n > 0)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) SetSelected((selected - 1 + n) % n);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) SetSelected((selected + 1) % n);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Choose();
        }

        // Turning: only ever towards the selected label, so it ends up in the middle of the front.
        spin = Mathf.SmoothDamp(spin, -selected * stairStep, ref spinVel, Mathf.Max(0.01f, turnTime), Mathf.Infinity, dt);
        if (float.IsNaN(paintedSpin) || Mathf.Abs(spin - paintedSpin) > 0.7f || paintedSelected != selected) PaintBody();

        // Hover glow --------------------------------------------------
        hover = Mathf.MoveTowards(hover, over && active ? 1f : 0f, dt * 4f);
        if (over && !wasOver && active) AudioManager.PlayHover();
        wasOver = over;
        glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, (0.10f + 0.22f * hover + 0.04f * Mathf.Sin(now * 1.7f)) * (1f - 0.7f * waterBlend) * canSaturation * 0.7f);   // a fainter halo when it blends in

        // Letters round the can --------------------------------------
        float cpu = CanvasUnitsPerWorld();
        if (!float.IsNaN(layoutCpu) && Mathf.Abs(cpu - layoutCpu) > layoutCpu * 0.002f) Relayout(cpu);
        boxMin = float.MaxValue; boxMax = float.MinValue; boxCenterPerp = 0f; boxCount = 0;
        float mMin = float.MaxValue, mMax = float.MinValue; int mCount = 0;
        float worldPerCanvas = canvasRect.lossyScale.x / Mathf.Max(1e-6f, root.lossyScale.x);   // canvas units -> can-local units
        foreach (Band b in bands)
        {
            bool sel = b.option == selected;
            float yMid = (b.y0 + b.y1) * 0.5f * height;
            foreach (Glyph g in b.glyphs)
            {
                float a = (g.angle + spin) * Mathf.Deg2Rad;   // everything is painted on the can, the logo too
                float cos = Mathf.Cos(a);
                if (cos <= 0.02f) { if (g.t.enabled) g.t.enabled = false; continue; }
                if (!g.t.enabled) g.t.enabled = true;
                // Bands bow down at the front of the can (we look at it slightly from above).
                float bow = cos * Ell / TexH * height;
                Vector3 world = root.TransformPoint(new Vector3(Mathf.Sin(a) * radius, yMid - bow + g.dy / cpu, 0f));
                Vector2 sp = cam.WorldToScreenPoint(world);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, cam, out Vector2 lp);   // camera-space canvas: needs the camera
                RectTransform rt = g.t.rectTransform;
                rt.anchoredPosition = lp;
                if (sel && cos > 0.3f)
                {   // track the selected label's extent along the can's tilted axis, for the box
                    Vector2 ax = (Vector2)(root.rotation * Vector3.right);
                    float along = Vector2.Dot(lp, ax);
                    boxMin = Mathf.Min(boxMin, along); boxMax = Mathf.Max(boxMax, along);
                    boxCenterPerp += Vector2.Dot(lp, new Vector2(-ax.y, ax.x)); boxCount++;
                    // where this letter really is on the can, and how wide it is drawn
                    float lx = root.InverseTransformPoint(rt.position).x;
                    float hw = g.t.preferredWidth * 0.5f * selectedScale * worldPerCanvas;
                    mMin = Mathf.Min(mMin, Mathf.Asin(Mathf.Clamp((lx - hw) / radius, -1f, 1f)) * Mathf.Rad2Deg - spin);
                    mMax = Mathf.Max(mMax, Mathf.Asin(Mathf.Clamp((lx + hw) / radius, -1f, 1f)) * Mathf.Rad2Deg - spin);
                    mCount++;
                }
                rt.localRotation = root.rotation * Quaternion.Euler(0f, 0f, g.rot);
                float big = sel ? selectedScale * (1f + 0.025f * Mathf.Sin(now * 4f)) : 1f;   // the selected option is painted bigger and breathes a little
                rt.localScale = new Vector3(cos * big, big, 1f);
                Color col = b.title ? titleColor : (sel ? paintSelectedColor : paintColor);
                if (!sel) col = Color.Lerp(col, waterTint, waterBlend * 0.3f);   // the paint is under water too; the selected option stays bright
                col.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.45f, cos)) * (active || b.title ? 1f : 0.55f)
                        * (b.title ? 1f : (sel ? 1f : 0.78f * g.wear));
                g.t.color = col;
            }
        }

        // Settled on the selected option: take the box from the measured letters (repaint if it moved).
        if (mCount > 0 && Mathf.Abs(spin + selected * stairStep) < 0.3f)
        {
            float toA = Mathf.Rad2Deg / Mathf.Max(0.01f, radius);
            float padA = paintSize * 0.8f * selectedScale * worldPerCanvas * toA, leadA = paintSize * 1.4f * worldPerCanvas * toA;
            if (measSel != selected || float.IsNaN(measA0) || Mathf.Abs(mMin - measA0) > 0.35f || Mathf.Abs(mMax - measA1) > 0.35f)
            {
                if (logBoxLayout)
                {
                    Band lb = bands[selected + 1];
                    Debug.Log($"CanisterMenu box: measured [{mMin:F2}, {mMax:F2}]  formula [{lb.centre - lb.half:F2}, {lb.centre + lb.half:F2}]  " +
                              $"cpu {cpu:F2}  canvas {canvasRect.rect.width:F0}x{canvasRect.rect.height:F0} scale {canvasRect.lossyScale.x:F5}  " +
                              $"cam {cam.pixelWidth}x{cam.pixelHeight} ortho {cam.orthographicSize:F2}  screen {Screen.width}x{Screen.height}  t {Time.unscaledTime - shownAt:F2}s");
                }
                measA0 = mMin; measA1 = mMax; measSel = selected; measPadA = padA; measLeadA = leadA;
                PaintBody();
            }
        }

        UpdateBox(dt, now, active);
        UpdateContinueCaption(dt);
        UpdateBigTitle(now);
        UpdateBubbles(dt, now);
    }

    // ------------------------------------------------------------------ big title + hover box
    Text bigTitle;
    RectTransform box, pointer, fish;
    Image fishImage;
    float boxMin, boxMax, boxCenterPerp; int boxCount;
    Vector2 boxPos, boxSize; float boxAlpha;

    void BuildBigTitle()
    {
        bigTitle = UIKit.Text("OCEANUS", canvasRect, "OCEANUS", bigTitleSize, Color.white);
        bigTitle.font = UIKit.TitleFont();
        RectTransform rt = bigTitle.rectTransform;
        rt.anchorMin = rt.anchorMax = titlePosition;
        rt.sizeDelta = new Vector2(bigTitleSize * 5f, bigTitleSize * 1.4f);
        // Same look as the original main menu title: white, heavy dark outline, soft drop shadow.
        Outline o = bigTitle.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(6f, -6f);
        Shadow sh = bigTitle.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f); sh.effectDistance = new Vector2(0f, -14f);
    }

    // "CONTINUE: STAGE 2 - CORAL REEF" under the big title while CONTINUE is the chosen option.
    Text continueCaption;
    int continueOption = -1;

    void BuildContinueCaption()
    {
        continueCaption = null; continueOption = -1;
        if (mainMenu == null || string.IsNullOrEmpty(mainMenu.ContinueCaption) || selector.labels == null) return;
        for (int i = 0; i < selector.labels.Length; i++)
            if (selector.labels[i] != null && selector.labels[i].text.Trim().ToUpperInvariant() == "CONTINUE") continueOption = i;
        if (continueOption < 0) return;
        continueCaption = UIKit.Text("Continue Caption", canvasRect, "CONTINUE: " + mainMenu.ContinueCaption, 26, new Color(1f, 0.88f, 0.55f, 0f));
        RectTransform rt = continueCaption.rectTransform;
        rt.anchorMin = rt.anchorMax = titlePosition;
        rt.sizeDelta = new Vector2(900f, 40f);
        rt.anchoredPosition = new Vector2(0f, -bigTitleSize * 0.62f);
        Outline o = continueCaption.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(3f, -3f);
    }

    void UpdateContinueCaption(float dt)
    {
        if (continueCaption == null) return;
        Color c = continueCaption.color;
        c.a = Mathf.MoveTowards(c.a, selected == continueOption ? 1f : 0f, dt * 5f);
        continueCaption.color = c;
    }

    void UpdateBigTitle(float now)
    {
        if (bigTitle == null) return;
        bigTitle.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Sin(now * 0.6f) * 8f);   // floats gently
        bigTitle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.45f) * 1.2f);
    }

    // The highlight itself is painted on the can (PaintBody). Here: the > pointer, painted-on too (placed
    // round the cylinder like the letters), and the little fish from the original menu swimming beside it.
    void BuildBox()
    {
        Text arrow = UIKit.Text(">", canvasRect, ">", paintSize, Color.white);
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(paintSize * 1.2f, paintSize * 1.4f);
        if (selector.cursorFrames != null && selector.cursorFrames.Length > 0)
        {
            fishImage = UIKit.Image("Fish Cursor", canvasRect, Color.white);
            fishImage.sprite = selector.cursorFrames[0];
            fishImage.preserveAspect = true;
            fish = fishImage.rectTransform;
            fish.sizeDelta = selector.cursor != null ? selector.cursor.rect.size : new Vector2(64f, 52f);
        }
    }

    void UpdateBox(float dt, float now, bool active)
    {
        if (pointer == null || selected + 1 >= bands.Count) return;
        boxAlpha = Mathf.MoveTowards(boxAlpha, active ? 1f : 0f, dt * 6f);
        Band b = bands[selected + 1];
        float aDeg = b.centre - b.half - paintSize * 0.8f * selectedScale * labelToAngle - paintSize * 0.7f * labelToAngle + spin;
        if (measSel == selected && !float.IsNaN(measA0)) aDeg = measA0 - measPadA - measLeadA * 0.5f + spin;   // in the box's lead, left of the text
        float a = aDeg * Mathf.Deg2Rad, cos = Mathf.Cos(a);
        float yMid = (b.y0 + b.y1) * 0.5f * height, bow = cos * Ell / TexH * height;
        Vector3 world = root.TransformPoint(new Vector3(Mathf.Sin(a) * radius, yMid - bow, 0f));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, cam.WorldToScreenPoint(world), cam, out Vector2 lp);
        pointer.anchoredPosition = lp;
        pointer.localRotation = root.rotation;
        pointer.localScale = new Vector3(Mathf.Max(0.05f, cos), 1f, 1f);
        pointer.GetComponent<Text>().color = new Color(1f, 1f, 1f, boxAlpha * Mathf.Clamp01(cos * 2f));
        if (fish != null)
        {   // swims just outside the left end of the highlight
            Vector2 ax = root.rotation * Vector3.right;
            fish.anchoredPosition = lp - ax * (fish.sizeDelta.x * 0.7f + paintSize * 0.5f + 6f + Mathf.Sin(now * 6f) * 6f);
            fish.localRotation = root.rotation;
            if (selector.cursorFrameTime > 0f)
                fishImage.sprite = selector.cursorFrames[(int)(now / selector.cursorFrameTime) % selector.cursorFrames.Length];
            fishImage.color = new Color(1f, 1f, 1f, boxAlpha);
        }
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
            SpriteRenderer r = LitSprites.Apply(g.AddComponent<SpriteRenderer>());   // lit: reacts to 2D lights
            r.sprite = bubbleSprite; r.sortingLayerName = sortingLayer; r.sortingOrder = sortingOrder + 3;
            float big = Random.value;
            float size = Mathf.Lerp(0.05f, 0.15f, big) * height / 4f;
            g.transform.localScale = Vector3.one * size;
            // from the high side of the leaning lid, where trapped air would find its way out
            g.transform.position = root.TransformPoint(new Vector3(Random.Range(0.1f, 0.85f) * radius * (tilt >= 0f ? 1f : -1f), height * 0.47f, 0f));
            bubbles.Add(new Bubble { t = g.transform, r = r, speed = Mathf.Lerp(0.45f, 1.15f, Mathf.Sqrt(big)), wobble = Random.Range(0f, 6f), size = size, big = big });
        }
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            b.life += dt;
            float rise = b.speed * (1f - Mathf.Exp(-b.life * 5f));                 // from rest to its steady speed
            float zig = Mathf.Cos(b.life * Mathf.Lerp(5f, 8f, b.big) + b.wobble) * 0.5f * b.big * b.big;
            b.t.position += new Vector3(zig * dt, rise * dt, 0f);
            b.size *= 1f + 0.035f * dt;
            float squash = 1f + 0.12f * b.big * Mathf.Sin(b.life * 11f + b.wobble);  // big ones wobble out of round
            b.t.localScale = new Vector3(b.size * squash, b.size / squash, 1f);
            b.r.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - b.life / 7f) * 0.8f);
            if (b.life > 7f) { Destroy(b.t.gameObject); bubbles.RemoveAt(i); }
        }
    }

    // ------------------------------------------------------------------ procedural sprites
    static Texture2D NewTex(int w, int h, FilterMode f = FilterMode.Point) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = f, wrapMode = TextureWrapMode.Clamp };

    // Cylinder 1 x 2 units: lid on top, bands following the curve, shading across. The colours
    // without rust are worked out once here; PaintBody adds the rust for the current turn.
    Sprite MakeBodySprite()
    {
        const int W = BodyW, H = BodyH;
        const float ell = Ell;
        bodyTex = NewTex(W, H);
        bodyPx = new Color32[W * H];
        baseCol = new Color[W * H]; baseShade = new float[W * H]; pxKind = new byte[W * H];
        pxTheta = new float[W * H]; pxV = new float[W * H];
        lidU = new float[W * H]; lidDy = new float[W * H]; pxLine = new bool[W * H];
        // Divider rings: half way between each row of text and the next.
        var lines = new List<float>();
        if (dividerLines) for (int k = logoOnCan ? 0 : 1; k + 1 < bands.Count; k++) lines.Add((bands[k].y0 + bands[k + 1].y1) * 0.5f);
        // A real tin, not a plain tube: a thick seam rim at the top and bottom that sticks out, the wall
        // tucked in beside each, raised beads (the painted rings sit on them), and a dent on one side. Its shape also
        // becomes a normal map, so the 2D lights shade it.
        Color tin = metalColor;   // grey metal; the rust is painted over it
        Color32[] nrm = new Color32[W * H];
        // Where each rim meets the wall (can-space y). The top rim hangs below the lid's front edge, the
        // bottom rim stands on the can's lowest edge.
        float rimTop = (H - 1 - ell - RimPx) / H - 0.5f, rimBottom = (ell + RimPx) / H - 0.5f;
        float px1 = 1f / H;
        float HalfW(float v, float side)
        {
            float past = v > 0f ? v - rimTop : rimBottom - v;          // > 0: on a rim
            float hw = 0.93f;
            hw -= 0.025f * Smooth(-9f * px1, -2f * px1, past);                          // the wall tucks in beside the rim
            hw = Mathf.Lerp(hw, RimOut, Smooth(-1.5f * px1, 0.5f * px1, past));             // the rim sticks out
            foreach (float lv in lines) hw += 0.028f * Mathf.Exp(-Mathf.Pow((v - lv) / 0.011f, 2f));   // beads
            hw -= 0.045f * Smooth(0.15f, 0.75f, side) * Mathf.Exp(-Mathf.Pow((v + 0.16f) / 0.07f, 2f));   // dent, easing in on the right
            return hw;
        }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                float u = (x + 0.5f) / W * 2f - 1f;
                float v0 = (y + 0.5f) / H - 0.5f;
                float hw = HalfW(v0, u);
                float uL = u / hw;                                       // across this slice of the can
                float ex = Mathf.Sqrt(Mathf.Max(0f, 1f - uL * uL));
                float top = H - 1 - ell + ex * ell, bot = ell - ex * ell;
                if (Mathf.Abs(uL) > 1f || y < bot || y > top) { pxKind[i] = 0; continue; }

                // can-space y of this pixel, with the bands bowed by the cylinder (front lower than edges)
                float v = (y + ex * ell) / H - 0.5f;
                float s = y + ex * ell;                                  // height on the unbowed can, px
                float overTop = s - (H - 1 - ell - RimPx);               // 0 at the foot of the top rim, RimPx at the lid
                float overFoot = s - ell;                                // 0 at the can's lowest edge, RimPx at the wall
                Color col = tin;
                // surface slope from the profile (for the normal): radius growing upward tilts the surface down
                float dhw = (HalfW(v + 0.004f, u) - HalfW(v - 0.004f, u)) / 0.008f;
                // A soft, wide sheen only (a narrow bright band read as a stripe running down the can).
                float shade = 0.72f + 0.28f * ex + sheenStrength * Mathf.Exp(-Mathf.Pow((uL + 0.38f) / 0.32f, 2f)) - 0.15f * Mathf.Pow(Mathf.Abs(uL), 6f);
                // (The crisp sheen line down the left side is gone: it showed as a vertical line on the can.)
                Vector3 n = new Vector3(uL, Mathf.Clamp(-dhw * 2.2f, -1f, 1f), ex * 0.9f + 0.1f);
                byte kind = 1;
                // The rims, seen from the side: a rounded band of metal, lit along its upper edge, turning
                // away underneath, with a dark seam where it meets the wall.
                bool onTop = overTop >= 0f, onFoot = overFoot < RimPx;
                if (onTop || onFoot)
                {
                    float up = Mathf.Clamp01((onTop ? overTop : overFoot) / RimPx);     // 0 its lower edge, 1 its upper
                    col = Color.Lerp(tin, Color.white, 0.12f);
                    shade += up > 0.72f ? 0.22f : (up > 0.42f ? 0.05f : -0.14f);
                    if (onTop && up < 0.17f) shade *= 0.5f;             // seam under the top rim
                    if (onFoot && up > 0.86f) shade *= 0.5f;            // seam over the bottom rim
                    n = new Vector3(uL, Mathf.Lerp(-0.7f, 0.7f, up), ex * 0.9f + 0.1f);
                }
                else if (overTop > -5f) shade -= 0.2f;                  // the top rim's shadow on the wall
                else if (overFoot < RimPx + 3f) shade -= 0.06f;

                float dy = (y - (H - 1 - ell)) / ell;   // lid
                if (uL * uL + dy * dy <= 1f)
                {
                    kind = 2;
                    col = Color.Lerp(tin, Color.white, 0.2f);
                    lidTin = tin;
                    // The top of the rim, then the sunken panel inside it. The panel sits low, so from here
                    // more of the far inner wall shows than of the near one.
                    float r2 = uL * uL + dy * dy;
                    float pu = uL / 0.86f, pd = (dy + 0.09f) / 0.72f;
                    if (r2 > 0.8f) { shade = dy < 0f ? 1.12f : 1.0f; n = new Vector3(uL * 0.4f, 0.75f + 0.2f * dy, 0.65f); }
                    else if (pu * pu + pd * pd > 1f) { shade = dy > 0f ? 0.56f : 0.68f; n = new Vector3(-uL, -dy * 0.6f, 0.6f); }
                    else { shade = 0.84f + 0.12f * dy; n = new Vector3(0f, 0.55f, 0.85f); }
                    // The pull-tab, the rivet and the lid's rust turn with the can, so they are drawn in
                    // PaintBody for the current turn; here only the plain lid and where each pixel sits on it.
                    lidU[i] = uL; lidDy[i] = dy;
                }
                if (Mathf.Abs(uL) > 0.965f || y - bot < 2.5f || top - y < 2.5f) kind |= 4;
                baseCol[i] = col; baseShade[i] = shade; pxKind[i] = kind;
                pxTheta[i] = Mathf.Asin(Mathf.Clamp(uL, -1f, 1f)) * Mathf.Rad2Deg; pxV[i] = v;
                if ((kind & 3) == 1) foreach (float lv in lines) if (Mathf.Abs(v - lv) < 1.1f / H) pxLine[i] = true;
                n.Normalize();
                nrm[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        // The rims stick out past the wall: outline the ledges that makes too (the side and end outlines miss them).
        for (int i = 0; i < pxKind.Length; i++)
        {
            if (pxKind[i] == 0) continue;
            for (int k = -2; k <= 2; k++)
            {
                int j = i + k * W;
                if (j >= 0 && j < pxKind.Length && pxKind[j] == 0) { pxKind[i] |= 4; break; }
            }
        }
        bodyNormal = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Canister Normal" };
        bodyNormal.SetPixels32(nrm); bodyNormal.Apply();
        if (rusty) BuildRust();
        PaintBody();
        return Sprite.Create(bodyTex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W, 0, SpriteMeshType.FullRect,
                             Vector4.zero, false, new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = bodyNormal } });
    }

    // The rust, unrolled: x goes once round the can, y from the bottom to the top. It covers the can
    // all the way round (Rust Coverage), a little heavier at the rolled rims and towards the bottom.
    void BuildRust()
    {
        rustMap = new float[RustW, RustH]; rustTone = new float[RustW, RustH]; rustExtra = new byte[RustW, RustH];
        float thr = Mathf.Lerp(0.9f, 0.2f, rustCoverage);
        for (int i = 0; i < RustW; i++)
        {
            float th = i / (float)RustW;
            float streak = Mathf.Pow(VNoise(th * 70f, 0.5f, 70, 91), 2f);
            for (int j = 0; j < RustH; j++)
            {
                float v = j / (float)(RustH - 1) - 0.5f, vy = v + 0.5f;
                float nse = 0.6f * VNoise(th * 6f, vy * 5f, 6, 11) + 0.3f * VNoise(th * 14f, vy * 11f, 14, 23) + 0.1f * VNoise(th * 40f, vy * 30f, 40, 5);
                // all round, a little heavier at the rolled rims and towards the bottom, with faint runs down the side
                float bias = 0.30f * Smooth(0.34f, 0.47f, Mathf.Abs(v)) + 0.12f * Mathf.Clamp01((-v - 0.1f) / 0.4f)
                           + 0.10f * streak * (1f - Smooth(0.2f, 0.47f, Mathf.Abs(v)));
                float r = Smooth(thr - 0.10f, thr + 0.14f, nse + bias);
                rustMap[i, j] = Mathf.Round(r * 4f) / 4f;              // a few flat steps: pixel art, not a blur
                rustTone[i, j] = VNoise(th * 22f, vy * 18f, 22, 57);
                if (r > 0.25f && Hash(i, j, 3) > 0.988f) rustExtra[i, j] = 4;                                   // pits
                else if (v < -0.24f && VNoise(th * 18f, vy * 22f, 18, 77) * Mathf.Clamp01((-0.24f - v) / 0.16f) > 0.42f) rustExtra[i, j] = 3;   // algae
            }
        }
        // a torn, faded paper label still stuck round part of the back (comes round as the can turns)
        for (int i = 0; i < RustW; i++)
        {
            float th = i / (float)RustW;
            if (th < 0.52f || th > 0.86f) continue;
            for (int j = 0; j < RustH; j++)
            {
                float v = j / (float)(RustH - 1) - 0.5f;
                float tear = 0.05f * VNoise(th * 40f, 1.5f, 40, 17) + 0.04f * VNoise(th * 90f, 3.5f, 90, 19);
                float edgeL = Smooth(0.52f, 0.56f + 0.03f * VNoise(v * 20f, 2f, 20, 23), th) * Smooth(0.86f, 0.82f - 0.03f * VNoise(v * 20f, 5f, 20, 29), th);
                if (v > -0.30f + tear && v < 0.06f - tear && edgeL > 0.5f && rustMap[i, j] < 0.75f)
                    rustExtra[i, j] = Mathf.Abs(v + 0.12f) < 0.025f ? (byte)8 : (byte)7;   // paper, with a faded stripe
            }
        }
        // beads of air caught under the rolled lip and the raised rings (they turn with the can)
        var ledges = new List<float> { 0.40f };    // just under the top rim
        for (int k = logoOnCan ? 0 : 1; k + 1 < bands.Count; k++) ledges.Add((bands[k].y0 + bands[k + 1].y1) * 0.5f - 0.018f);
        System.Random air = new System.Random(9);
        for (int k = 0; k < 26; k++)
        {
            float v = ledges[k % ledges.Count] - (float)air.NextDouble() * 0.008f;
            int ai = air.Next(RustW), aj = Mathf.Clamp(Mathf.RoundToInt((v + 0.5f) * (RustH - 1)), 0, RustH - 1);
            rustExtra[ai, aj] = 9;
            if (k % 5 == 0) rustExtra[(ai + 1) % RustW, aj] = 9;
        }
        // barnacles and dark mussels, crowding the rims and scattered over the sides
        System.Random rng = new System.Random(5);
        for (int k = 0; k < barnacles; k++)
        {
            float spot = (float)rng.NextDouble();
            float vv = spot < 0.4f ? Mathf.Lerp(0.86f, 0.99f, (float)rng.NextDouble())          // top rim
                     : spot < 0.8f ? Mathf.Lerp(0.01f, 0.14f, (float)rng.NextDouble())          // bottom rim
                     : Mathf.Lerp(0.14f, 0.86f, (float)rng.NextDouble());
            int ci = rng.Next(RustW), cj = (int)(RustH * vv);
            int rad = 2 + rng.Next(3);
            bool mussel = rng.Next(3) == 0;
            for (int dj = -rad; dj <= rad; dj++)
                for (int di = -rad * 2; di <= rad * 2; di++)     // the map is twice as fine round the can as up it
                {
                    float d = Mathf.Sqrt(di * di / 4f + dj * dj);
                    int jj = cj + dj; if (d > rad || jj < 0 || jj >= RustH) continue;
                    rustExtra[((ci + di) % RustW + RustW) % RustW, jj] = mussel ? (d > rad - 1.2f ? (byte)6 : (byte)5) : (d < rad * 0.4f ? (byte)2 : (byte)1);
                }
        }
    }

    // Colours the can for the current turn: base colour, rust sampled round the cylinder, then shading.
    // The window changed size since the letters were laid out (in the editor the Game view resizes after
    // the first frame, e.g. Maximize On Play): the letters keep their size on the canvas but the can's size
    // on the canvas changed, so re-space them round the can and re-measure the highlight to match.
    void Relayout(float cpu)
    {
        float toAngle = Mathf.Rad2Deg / Mathf.Max(0.01f, radius * cpu);
        labelToAngle = toAngle;
        foreach (Band b in bands)
        {
            b.half = b.width * 0.5f * toAngle;
            foreach (Glyph g in b.glyphs) g.angle = b.centre + g.offset * toAngle;
        }
        layoutCpu = cpu;
        paintedSelected = -1;   // repaint the highlight on the can
    }

    void PaintBody()
    {
        if (bodyTex == null) return;
        paintedSpin = spin; paintedSelected = selected;
        // The highlight is painted ON the can: the selected label's patch of its band (plus room for the >
        // pointer), so it bows and wraps round the cylinder and turns with it.
        Band hb = hoverBox && selected + 1 < bands.Count ? bands[selected + 1] : null;
        float hLead = paintSize * 1.4f * labelToAngle, hPad = paintSize * 0.8f * selectedScale * labelToAngle;
        float hA0 = hb != null ? hb.centre - hb.half - hPad - hLead : 0f, hA1 = hb != null ? hb.centre + hb.half + hPad : 0f;
        if (hb != null && measSel == selected && !float.IsNaN(measA0)) { hA0 = measA0 - measPadA - measLeadA; hA1 = measA1 + measPadA; }
        float hBorderA = 1.6f, hBorderV = 1.8f / BodyH;
        Color edge = outlineColor, shell = new Color(0.953f, 0.835f, 0.733f), mouth = new Color(0.69f, 0.56f, 0.42f), pit = new Color(0.29f, 0.10f, 0.05f);   // navy outline 0e2236, sand-coloured shells f3d5bb
        for (int i = 0; i < bodyPx.Length; i++)
        {
            int kind = pxKind[i] & 3;
            if (kind == 0) { bodyPx[i] = new Color32(0, 0, 0, 0); continue; }
            Color col = baseCol[i];
            float shadeHere = baseShade[i];
            bool hi = false;
            float rustHere = 0f;
            if (kind == 2 && lidU != null) LidDetail(lidU[i], lidDy[i], ref col, ref shadeHere);
            if (kind == 1 && rusty && rustMap != null)
            {
                float th = Mathf.Repeat((pxTheta[i] - spin) / 360f, 1f);
                int ri = Mathf.Min(RustW - 1, (int)(th * RustW));
                int rj = Mathf.Clamp((int)((pxV[i] + 0.5f) * (RustH - 1)), 0, RustH - 1);
                float r = rustMap[ri, rj], tone = rustTone[ri, rj];
                if (rustExtra[ri, rj] == 0 || rustExtra[ri, rj] == 4) rustHere = r;   // (shells, algae, paper and air are not rust)
                if (r > 0f) col = Color.Lerp(col, tone < 0.3f ? rustDark : (tone < 0.8f ? rustMid : rustLight), r * 0.92f);
                switch (rustExtra[ri, rj])
                {
                    case 1: col = shell; break;
                    case 2: col = mouth; break;
                    case 3: col = Color.Lerp(col, algaeColor, 0.6f); break;
                    case 4: col = pit; break;
                    case 5: col = new Color(0.10f, 0.13f, 0.20f); break;   // mussel shell
                    case 6: col = new Color(0.05f, 0.07f, 0.12f); break;   // its dark edge
                    case 7: col = Color.Lerp(new Color(0.86f, 0.82f, 0.70f), col, 0.25f); break;   // faded label paper
                    case 8: col = new Color(0.30f, 0.62f, 0.64f); break;                            // its faded stripe
                    case 9: col = Color.Lerp(col, new Color(0.88f, 0.97f, 1f), 0.8f); break;         // a bead of air
                }
            }
            if (hb != null && (pxKind[i] & 3) == 1 && pxV[i] >= hb.y0 && pxV[i] <= hb.y1)
            {
                float la = pxTheta[i] - spin;   // angle round the can in label space
                if (la >= hA0 && la <= hA1)
                {
                    bool border = la - hA0 < hBorderA || hA1 - la < hBorderA || pxV[i] - hb.y0 < hBorderV || hb.y1 - pxV[i] < hBorderV;
                    col = border ? outlineColor : Color.Lerp(col, new Color(boxFill.r, boxFill.g, boxFill.b), Mathf.Clamp01(boxFill.a + 0.25f));
                    hi = true;
                }
            }
            if (pxLine != null && pxLine[i])
            {   // painted ring, a little worn here and there
                float th = Mathf.Repeat((pxTheta[i] - spin) / 360f, 1f);
                if (Hash((int)(th * 400f), 0, 13) > 0.18f) col = Color.Lerp(col, dividerColor, dividerColor.a);
            }
            Color c = col * shadeHere;
            if (waterBlend > 0f && !hi)
            {   // under water: cooler, dimmer and hazier, a little more so towards the bottom of the can
                float low = 1f - Mathf.Clamp01(pxV[i] + 0.5f);
                float blend = waterBlend * (1f - 0.75f * rustHere);   // the rust takes on much less, so it stays red
                c = Color.Lerp(c, waterTint, blend * (0.42f + 0.18f * low));
                c *= Color.Lerp(Color.white, new Color(0.72f, 0.90f, 1f), blend);
            }
            if (!hi)
            {   // it is a thing in this water, not a sticker on it: its colours are duller and the water lies over them
                float grey = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                c = Color.Lerp(new Color(grey, grey, grey), c, canSaturation);
                c = Color.Lerp(c, waterTint, canVeil * (0.7f + 0.6f * (1f - Mathf.Clamp01(pxV[i] + 0.5f))));
            }
            c.a = 1f;
            if ((pxKind[i] & 4) != 0) c = edge;   // a solid navy outline, like the game's sprites
            bodyPx[i] = c;
        }
        bodyTex.SetPixels32(bodyPx);
        bodyTex.Apply();
    }

    // The lid's details for the current turn. A point on the lid at angle phi from the front turns with
    // the can just like the side does (a mark at angle a on the side shows at a + spin), so each lid
    // pixel looks up what sits at phi - spin. The ring shading of the rolled rim is round, so it stays.
    void LidDetail(float u, float dy, ref Color col, ref float shade)
    {
        float r = Mathf.Sqrt(u * u + dy * dy);
        float phi = Mathf.Atan2(u, -dy) - spin * Mathf.Deg2Rad;
        float ru = r * Mathf.Sin(phi), rdy = -r * Mathf.Cos(phi);          // the same spot before the can turned
        float r2 = r * r;
        Color tin = lidTin;
        // pull-tab: a little ring and its rivet, off centre
        float tu = (ru - 0.18f) / 0.22f, tv = (rdy + 0.05f) / 0.42f, tr = Mathf.Sqrt(tu * tu + tv * tv);
        if (tr < 1f && tr > 0.55f) { col = Color.Lerp(tin, Color.white, 0.35f); shade = 0.95f + 0.1f * tv; }
        if (Mathf.Abs(ru + 0.02f) < 0.06f && Mathf.Abs(rdy + 0.05f) < 0.16f) { col = Color.Lerp(tin, Color.black, 0.25f); shade = 0.8f; }
        if (rusty)
        {   // rust: a ring in the rolled edge (round, so it looks the same at any turn) and blotches that turn
            float ln = VNoise(ru * 4f + 9f, rdy * 3f + 2f, 64, 31) + (r2 > 0.6f ? 0.28f : 0f);
            float lr = Mathf.Round(Smooth(0.62f - 0.25f * rustCoverage, 0.82f - 0.25f * rustCoverage, ln) * 3f) / 3f;
            col = Color.Lerp(col, VNoise(ru * 9f, rdy * 9f, 64, 7) > 0.5f ? rustMid : rustDark, lr * 0.9f);
        }
    }

    // 0 below a, 1 above b, a smooth ramp between (Mathf.SmoothStep takes its arguments the other way round).
    static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    // Smooth noise that repeats every perX in x, so it joins up round the can.
    static float VNoise(float x, float y, int perX, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % perX) + perX) % perX, xb = (xa + 1) % perX;
        float a = Mathf.Lerp(Hash(xa, y0, seed), Hash(xb, y0, seed), fx);
        float b = Mathf.Lerp(Hash(xa, y0 + 1, seed), Hash(xb, y0 + 1, seed), fx);
        return Mathf.Lerp(a, b, fy);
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
