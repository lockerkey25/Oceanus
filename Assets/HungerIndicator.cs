using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Hunger indicator at the top middle of the screen (Reef and shark chase).
//   The bar shows how long until the next hunger bite (the 5 HP drain). It empties, the fish
//   loses HP, and it refills. When it is nearly empty it blinks red and "HUNGRY!" shows, so
//   players see that hunger is why their HP is dropping. Eating food heals HP as before.
// It only reads FishHealth, so the difficulty is unchanged. Not in any scene: it builds
// itself when the Reef or the chase loads.
public class HungerIndicator : MonoBehaviour
{
    public Vector2 barSize = new Vector2(300f, 20f);
    [Tooltip("Distance from the top edge, in reference pixels (1080 tall).")]
    public float topOffset = 46f;
    [Tooltip("The warning starts when this share of the timer is left.")]
    [Range(0.05f, 0.6f)] public float warnAt = 0.3f;
    public Color fullColor = new Color(0.35f, 0.85f, 0.4f, 1f);
    public Color midColor = new Color(0.95f, 0.8f, 0.25f, 1f);
    public Color lowColor = new Color(0.95f, 0.25f, 0.2f, 1f);

    private FishHealth health;
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    private CanvasGroup group;
    private RectTransform root;
    private Image fill, back;
    private Text warning;
    private float flash;       // set to 1 on a hunger bite, fades to 0
    private float lastFraction = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;
        new GameObject("Hunger Indicator").AddComponent<HungerIndicator>();
    }

    void Awake()
    {
        health = FindAnyObjectByType<FishHealth>();
        if (health == null) { Destroy(gameObject); return; }
        reefPlayer = health.GetComponent<PlayerMovement>();
        chasePlayer = health.GetComponent<PlayerMovement_chase>();
        health.OnDamaged += OnDamaged;
        Build();
    }

    void OnDestroy()
    {
        if (health != null) health.OnDamaged -= OnDamaged;
    }

    void OnDamaged(float amount, bool fromDecay)
    {
        if (fromDecay) flash = 1f;
    }

    void Build()
    {
        Canvas canvas = UIKit.NewCanvas("Hunger", 105, transform);
        canvas.pixelPerfect = false;
        root = UIKit.Rect("Root", canvas.transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = barSize;
        root.anchoredPosition = new Vector2(0f, -topOffset);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        Image border = UIKit.Image("Border", root, Color.black);
        UIKit.Stretch(border.rectTransform);
        back = UIKit.Image("Back", root, new Color(0.05f, 0.1f, 0.2f, 0.9f));
        UIKit.Stretch(back.rectTransform, 3f);
        fill = UIKit.Image("Fill", back.rectTransform, fullColor);
        RectTransform fr = fill.rectTransform;
        fr.anchorMin = new Vector2(0f, 0f);
        fr.anchorMax = new Vector2(1f, 1f);
        fr.pivot = new Vector2(0f, 0.5f);
        fr.offsetMin = fr.offsetMax = Vector2.zero;

        // Fish-bone icon on the left end of the bar.
        Image icon = UIKit.Image("Icon", root, Color.white);
        icon.sprite = MakeBoneSprite();
        icon.preserveAspect = true;
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        icon.rectTransform.pivot = new Vector2(1f, 0.5f);
        icon.rectTransform.sizeDelta = new Vector2(56f, 28f);
        icon.rectTransform.anchoredPosition = new Vector2(-10f, 0f);

        warning = UIKit.Text("Warning", root, "HUNGRY!", 26, lowColor);
        Shadow sh = warning.gameObject.AddComponent<Shadow>();
        sh.effectColor = Color.black;
        sh.effectDistance = new Vector2(3f, -3f);
        UIKit.Center(warning.rectTransform, new Vector2(400f, 36f), new Vector2(0f, -barSize.y - 22f));
        warning.rectTransform.anchorMin = warning.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        warning.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        warning.enabled = false;
    }

    bool HasControl()
    {
        if (reefPlayer != null) return reefPlayer.inputEnabled && !reefPlayer.IsDead;
        if (chasePlayer != null) return chasePlayer.inputEnabled && !chasePlayer.IsDead;
        return true;
    }

    void Update()
    {
        if (health == null || group == null) return;
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        bool show = HasControl() && !health.IsDead && health.decayOverTime;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, 4f * dt);
        if (group.alpha <= 0.001f) return;

        float f = health.TimeToNextDecayFraction;
        flash = Mathf.MoveTowards(flash, 0f, 3f * dt);
        lastFraction = f;

        // Fill: from the left, shrinking as the next bite gets closer.
        RectTransform fr = fill.rectTransform;
        fr.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
        Color c = f > 0.5f ? Color.Lerp(midColor, fullColor, (f - 0.5f) / 0.5f) : Color.Lerp(lowColor, midColor, f / 0.5f);

        bool warn = f < warnAt || health.Fraction < 0.3f;
        if (warn)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(now * 14f);
            c = Color.Lerp(c, Color.white, blink * 0.35f);
        }
        if (flash > 0f) c = Color.Lerp(c, Color.white, flash);   // flash on the bite itself
        fill.color = c;

        // Warning word: shows while a bite is near (or HP is low), with a little shake.
        warning.enabled = warn;
        if (warn)
        {
            float shake = Mathf.Sin(now * 30f) * 2f;
            warning.rectTransform.anchoredPosition = new Vector2(shake, -26f);
            float a = 0.7f + 0.3f * Mathf.Sin(now * 10f);
            Color wc = lowColor; wc.a = a; warning.color = wc;
        }

        // The whole bar jolts when a bite lands.
        float pop = 1f + flash * 0.12f;
        root.localScale = new Vector3(pop, pop, 1f);
    }

    // Tiny pixel fish skeleton: head circle, spine, ribs, tail.
    static Sprite MakeBoneSprite()
    {
        const int w = 28, h = 14;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color clear = new Color(0, 0, 0, 0);
        Color[] px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        Color bone = new Color(0.92f, 0.95f, 1f, 1f);
        System.Action<int, int> set = (x, y) => { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = bone; };
        for (int x = 7; x <= 22; x++) set(x, 7);                       // spine
        for (int x = 9; x <= 19; x += 3) { for (int d = 1; d <= 4; d++) { set(x, 7 + d); set(x, 7 - d); } }   // ribs
        for (int y = 5; y <= 9; y++) for (int x = 1; x <= 6; x++) if ((x - 3) * (x - 3) + (y - 7) * (y - 7) <= 9) set(x, y); // head
        for (int d = 0; d < 4; d++) { set(23 + d, 7 + d); set(23 + d, 7 - d); }   // tail
        set(3, 8); // eye gap
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
