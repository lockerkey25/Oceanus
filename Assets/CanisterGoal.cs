using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// The quest marker (Genshin style): the canister picture, tilted 45 degrees, in a small round
// frame. It tracks the goal as you move:
//   - while the goal is off screen the marker sits on the screen edge, slides along it as you swim,
//     and a pointer outside the frame shows the direction; the distance is written under it;
//   - if the goal ever comes on screen, the marker floats just above it with the pointer aimed down.
// The canister is in Oceanus's heart at the end of the game, so for now the goal is far below the
// map (Reef) or far ahead (chase). Not in any scene: it builds itself in every story stage, with the
// journey's distance under it (JourneyHud). In the bird stage, the whale conversation and the dive it
// stays parked on the right edge.
// The picture is Assets/Resources/Goal/canister.png (swap the file to change it).
public class CanisterGoal : MonoBehaviour
{
    [Header("Where the goal is")]
    [Tooltip("Reef: the goal's position in the world. Default: far off to the right of the map and a little below it, so the marker sits on the right edge of the screen.")]
    public Vector2 reefGoal = new Vector2(5950f, -24f);   // about 6000 m from the Reef start (x -50); was (150, -24)
    [Tooltip("Chase: the goal is this far ahead of the fish (right and down).")]
    public Vector2 chaseGoalOffset = new Vector2(90f, -30f);

    [Tooltip("Reef: keep the marker at one fixed spot on the right edge of the screen instead of letting it slide along the edge.")]
    public bool reefPinned = true;
    [Tooltip("Reef, when pinned: how far up the screen the marker sits (0 = bottom, 1 = top). 0.25 = a quarter of the way up from the bottom right corner.")]
    [Range(0f, 1f)] public float reefPinnedHeight = 0.25f;

    [Header("Look")]
    [Tooltip("Lean of the canister icon, in degrees.")]
    public float tiltDegrees = 45f;
    public float markerSize = 78f;       // reference pixels (1080 tall)
    public float iconHeight = 60f;
    public Color frameColor = new Color(0.08f, 0.16f, 0.32f, 0.96f);
    public Color pointerColor = new Color(1f, 0.88f, 0.3f, 1f);
    [Tooltip("Soft golden glow round the marker so it stands out from the water.")]
    public Color glowColor = new Color(1f, 0.9f, 0.4f, 0.5f);
    public bool showDistance = true;
    [Tooltip("Reef: shown metres per world unit. Keep 1: the number counts down at the fish's real speed.")]
    public float reefMetresPerUnit = 1f;

    [Header("Screen edge")]
    public float sideMargin = 70f;
    [Tooltip("Keeps the marker below the hunger bar.")]
    public float topMargin = 130f;
    public float bottomMargin = 70f;
    [Tooltip("When the goal is on screen, how far above it the marker floats.")]
    public float onScreenLift = 70f;

    private Camera cam;
    private Sprite sprite;
    private Canvas canvas;
    private RectTransform canvasRect, marker, pointer;
    private Text distanceText;
    private CanvasGroup group;
    private Image glowImage;
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    private Transform playerT;
    [Header("Bird stage")]
    [Tooltip("How far up the right edge the marker sits (0 = bottom, 1 = top).")]
    [Range(0f, 1f)] public float birdPinnedHeight = 0.74f;
    [Tooltip("The same for the whale conversation, and for the dive down to Oceanus (where it points down).")]
    [Range(0f, 1f)] public float whalePinnedHeight = 0.74f;
    [Range(0f, 1f)] public float divePinnedHeight = 0.3f;
    private bool birdStage, whaleStage, diveStage;
    private BirdController bird;
    private WhaleStage whale;
    private OceanusDescent dive;
    private bool Parked => birdStage || whaleStage || diveStage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneFlow.Endless) return;   // Endless mode has no canister to find: no marker, no distance
        // With the journey card on, the other stages show the canister on the card; the bird stage keeps this
        // floating marker. Card off: the marker in every story stage. Journey off: the fish stages, as it used to be.
        bool fishStage = scene.name == SceneFlow.Game || scene.name == SceneFlow.Chase;
        bool storyStage = fishStage || scene.name == SceneFlow.Bird || scene.name == SceneFlow.Whale || scene.name == SceneFlow.Oceanus;
        if (!JourneyHud.Enabled) { if (!fishStage) return; }
        else if (JourneyHud.ShowCard) { if (scene.name != SceneFlow.Bird) return; }
        else if (!storyStage) return;
        new GameObject("Quest Marker").AddComponent<CanisterGoal>();
    }

    void Awake()
    {
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        sprite = Resources.Load<Sprite>("Goal/canister");
        reefPlayer = FindAnyObjectByType<PlayerMovement>();
        chasePlayer = FindAnyObjectByType<PlayerMovement_chase>();
        playerT = reefPlayer != null ? reefPlayer.transform : chasePlayer != null ? chasePlayer.transform : null;
        string scene = SceneManager.GetActiveScene().name;
        birdStage = scene == SceneFlow.Bird;
        whaleStage = scene == SceneFlow.Whale;
        diveStage = scene == SceneFlow.Oceanus;
        if (sprite == null || (!Parked && (cam == null || playerT == null))) { Destroy(gameObject); return; }
        Build();
    }

    void Build()
    {
        canvas = UIKit.NewCanvas("Quest Marker", 100, transform);
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;

        marker = UIKit.Rect("Marker", canvas.transform);
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;
        group = marker.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        glowImage = UIKit.Image("Glow", marker, glowColor);
        glowImage.sprite = MakeDisc(true);
        UIKit.Center(glowImage.rectTransform, new Vector2(markerSize * 1.55f, markerSize * 1.55f), Vector2.zero);
        Image ring = UIKit.Image("Ring", marker, frameColor);
        ring.sprite = MakeDisc(false);
        UIKit.Center(ring.rectTransform, new Vector2(markerSize, markerSize), Vector2.zero);

        Image iconImage = UIKit.Image("Icon", marker, Color.white);
        iconImage.sprite = sprite;
        iconImage.preserveAspect = true;
        UIKit.Center(iconImage.rectTransform, new Vector2(iconHeight, iconHeight), Vector2.zero);
        iconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -tiltDegrees);

        // Pointer: a small pixel triangle that turns to face the goal.
        Image p = UIKit.Image("Pointer", marker, pointerColor);
        p.sprite = MakeTriangle();
        pointer = p.rectTransform;
        pointer.anchorMin = pointer.anchorMax = new Vector2(0.5f, 0.5f);
        pointer.sizeDelta = new Vector2(30f, 25f);

        distanceText = UIKit.Text("Distance", marker, "", 22, Color.white);
        UIKit.Center(distanceText.rectTransform, new Vector2(200f, 24f), new Vector2(0f, -markerSize * 0.5f - 16f));
        Shadow sh = distanceText.gameObject.AddComponent<Shadow>();
        sh.effectColor = UIKit.Ink;
        sh.effectDistance = new Vector2(2f, -2f);
        distanceText.gameObject.SetActive(showDistance);
    }

    public static bool Hidden;      // set while a conversation is on
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetHidden() { Hidden = false; }

    bool HasControl()
    {
        if (Hidden) return false;
        if (reefPlayer != null) return reefPlayer.inputEnabled && !reefPlayer.IsDead;
        if (chasePlayer != null) return chasePlayer.inputEnabled && !chasePlayer.IsDead;
        if (birdStage) return bird != null && !bird.IsDead && bird.inputEnabled && Time.timeScale > 0f;
        if (whaleStage) return whale != null && Time.timeScale > 0f;
        if (diveStage) return dive != null && dive.Progress < 1f && Time.timeScale > 0f;
        return true;
    }

    Vector2 GoalPosition()
    {
        if (reefPlayer != null) return reefGoal;
        if (birdStage || whaleStage) return (Vector2)cam.transform.position + chaseGoalOffset;     // far ahead and below
        if (diveStage) return (Vector2)cam.transform.position + new Vector2(4f, -60f);             // straight down
        return (Vector2)playerT.position + chaseGoalOffset;     // the chase has no fixed place to point at
    }

    void Update()
    {
        if (group == null) return;
        if (birdStage && (bird == null || cam == null))
        {   // the bird and camera are built by the stage as it starts
            bird = FindAnyObjectByType<BirdController>();
            cam = Camera.main;
            if (bird == null || cam == null) return;
            playerT = bird.transform;
        }
        if (whaleStage && whale == null) whale = FindAnyObjectByType<WhaleStage>();    // built as the scene starts
        if (diveStage && dive == null) dive = FindAnyObjectByType<OceanusDescent>();
        if (Parked && cam == null) cam = Camera.main;
        if (cam == null) return;
        float now = Time.unscaledTime;
        group.alpha = Mathf.MoveTowards(group.alpha, HasControl() ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        if (group.alpha <= 0.001f) return;

        float k = Screen.height / 1080f;                       // reference pixels -> screen pixels
        Vector2 goal = GoalPosition();
        Vector3 sp3 = cam.WorldToScreenPoint(new Vector3(goal.x, goal.y, 0f));
        bool behind = sp3.z < 0f;
        Vector2 target = new Vector2(sp3.x, sp3.y);
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float left = sideMargin * k, right = Screen.width - sideMargin * k;
        float bottom = bottomMargin * k, top = Screen.height - topMargin * k;

        Vector2 lifted = target + new Vector2(0f, onScreenLift * k);
        bool onScreen = !behind && lifted.x > left && lifted.x < right && lifted.y > bottom && lifted.y < top;

        Vector2 pos, aim;
        if (onScreen)
        {
            pos = lifted;
            aim = Vector2.down;                                 // hovering over the goal, pointing at it
        }
        else
        {
            Vector2 dir = target - center;
            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.down;
            float tx = Mathf.Abs(dir.x) > 0.001f ? ((dir.x > 0f ? right : left) - center.x) / dir.x : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.001f ? ((dir.y > 0f ? top : bottom) - center.y) / dir.y : float.MaxValue;
            pos = center + dir * Mathf.Min(tx, ty);
            aim = dir.normalized;                               // pointing out toward the goal
            if (reefPinned && reefPlayer != null)
            {   // Reef: parked on the right edge, a quarter of the way up; the pointer still shows the way
                pos = new Vector2(right, Mathf.Clamp(Screen.height * reefPinnedHeight, bottom, top));
                Vector2 toGoal = target - pos;
                if (behind) toGoal = -toGoal;
                if (toGoal.sqrMagnitude > 1f) aim = toGoal.normalized;
            }
        }

        if (Parked)
        {   // parked on the right edge: in the bird stage clear of the progress track above and the sea below
            float height = birdStage ? birdPinnedHeight : whaleStage ? whalePinnedHeight : divePinnedHeight;
            pos = new Vector2(right - 40f * k, Screen.height * height);
            aim = (target - pos).normalized;
            if (diveStage)
            {   // on the dive it sits right under "HOLD S TO DIVE", its pointer straight down: that is the way
                pos = new Vector2(Screen.width * 0.5f, 118f * k);
                aim = Vector2.down;
            }
        }
        if (showDistance && !diveStage) pos.x = Mathf.Min(pos.x, Screen.width - 105f * k);   // room for the distance under it
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pos, null, out Vector2 local);
        marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

        // Pointer sits just outside the frame and bobs a little along its direction.
        float bob = 3f + Mathf.Sin(now * 5f) * 3f;
        pointer.anchoredPosition = aim * (markerSize * 0.5f + 8f + bob);
        pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);

        float glowPulse = 0.65f + 0.35f * Mathf.Sin(now * 3f);
        glowImage.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * glowPulse);
        float s = 1f + Mathf.Sin(now * 2.2f) * 0.05f;
        marker.localScale = new Vector3(s, s, 1f);

        if (showDistance)
        {
            // The journey's own distance. Without it: to the spot in the Reef; the chase has nowhere to measure to.
            bool chase = reefPlayer == null && !Parked;
            distanceText.enabled = JourneyHud.Enabled || !chase;
            if (JourneyHud.Enabled) distanceText.text = JourneyHud.MetresText;
            else if (!chase) distanceText.text = Mathf.RoundToInt(Vector2.Distance(playerT.position, goal) * reefMetresPerUnit) + " m";
        }
    }

    // White round sprites (so the colours set above show as they are): a frame disc with a lighter
    // rim, and a soft halo made of a few flat rings.
    static Sprite disc, halo;
    static Sprite MakeDisc(bool soft)
    {
        if (soft && halo != null) return halo;
        if (!soft && disc != null) return disc;
        const int n = 40;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                byte v = 255, a = 0;
                if (soft) a = d < 0.55f ? (byte)255 : d < 0.7f ? (byte)150 : d < 0.85f ? (byte)75 : d < 1f ? (byte)30 : (byte)0;
                else { a = d <= 1f ? (byte)255 : (byte)0; v = d > 0.88f ? (byte)255 : (byte)150; }
                px[y * n + x] = new Color32(v, v, v, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        Sprite s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        if (soft) halo = s; else disc = s;
        return s;
    }

    // Pixel triangle pointing up (rotated to face the goal).
    static Sprite triangle;
    static Sprite MakeTriangle()
    {
        if (triangle != null) return triangle;
        const int w = 11, h = 9;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int half = (h - 1 - y) / 1;               // widest at the bottom row
                bool on = Mathf.Abs(x - w / 2) <= (h - 1 - y) * (w / 2) / (h - 1);
                px[y * w + x] = new Color32(255, 255, 255, on ? (byte)255 : (byte)0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        triangle = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return triangle;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { triangle = null; disc = null; halo = null; }
}
