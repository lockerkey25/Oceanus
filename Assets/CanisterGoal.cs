using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// The Reef's end goal: a canister somewhere deep in the maze, and a quest marker that is
// always on screen pointing to it.
//   - The marker is the canister picture, tilted 45 degrees, in a round frame. While the
//     canister is off screen the marker sticks to the screen edge and a small pointer shows
//     the way. Once the canister is on screen the marker floats above it.
//   - A distance number sits under the marker.
//   - Swim into the canister to finish the stage (placeholder ending: "FOUND IT!", bubble wipe,
//     back to the main menu, and Reef ENDLESS unlocks).
// Not in any scene: it builds itself when the Reef loads (story mode only, not Endless).
// The picture is Assets/Resources/Goal/canister.png (swap the file to change it).
public class CanisterGoal : MonoBehaviour
{
    [Header("Canister")]
    [Tooltip("Where the canister sits. If that spot is inside rock, the nearest open water is used.")]
    public Vector2 canisterPosition = new Vector2(21f, -17f);
    [Tooltip("Height of the canister in world units.")]
    public float worldHeight = 1.2f;
    [Tooltip("Lean of the canister and the marker icon, in degrees.")]
    public float tiltDegrees = 45f;
    [Tooltip("How close the fish must get to finish.")]
    public float reachRadius = 1.1f;
    public Color glowColor = new Color(0.7f, 0.75f, 1f, 0.35f);

    [Header("Quest marker")]
    public float markerSize = 104f;      // reference pixels (1080 tall)
    public float iconHeight = 74f;
    public float sideMargin = 80f;
    [Tooltip("Keep the marker below the hunger bar at the top of the screen.")]
    public float topMargin = 120f;
    public float bottomMargin = 80f;
    public bool showDistance = true;
    [Tooltip("Pixels the marker floats above the canister once it is on screen.")]
    public float onScreenLift = 110f;

    private PlayerMovement player;
    private Camera cam;
    private Sprite sprite;
    private Transform canister;
    private SpriteRenderer canisterRenderer, glow;
    private Vector2 basePos;

    private Canvas canvas;
    private RectTransform canvasRect, marker, pointer, icon;
    private Image ring;
    private CanvasGroup group;
    private Text distanceText;
    private bool finished;

    // ------------------------------------------------------------------ hook
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game || SceneFlow.Endless) return;
        new GameObject("Canister Goal").AddComponent<CanisterGoal>();
    }

    // ------------------------------------------------------------------ setup
    void Awake()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        sprite = Resources.Load<Sprite>("Goal/canister");
        if (player == null || cam == null || sprite == null) { Destroy(gameObject); return; }
        basePos = FindOpenWater(canisterPosition);
        BuildCanister();
        BuildMarker();
    }

    // The nearest spot to 'wanted' that is not inside rock (rings outward, half a unit apart).
    Vector2 FindOpenWater(Vector2 wanted)
    {
        float clearance = worldHeight * 0.6f;
        for (float r = 0f; r <= 8f; r += 0.5f)
        {
            int steps = r < 0.01f ? 1 : Mathf.CeilToInt(r * 8f);
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                Vector2 p = wanted + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!TouchesRock(p, clearance)) return p;
            }
        }
        return wanted;
    }

    static bool TouchesRock(Vector2 p, float radius)
    {
        foreach (Collider2D c in Physics2D.OverlapCircleAll(p, radius))
            if (c != null && c.CompareTag("terrain")) return true;
        return false;
    }

    void BuildCanister()
    {
        GameObject go = new GameObject("Canister");
        go.transform.SetParent(transform, false);
        canister = go.transform;
        canister.position = basePos;
        canister.rotation = Quaternion.Euler(0f, 0f, -tiltDegrees);
        float scale = worldHeight / Mathf.Max(0.01f, sprite.bounds.size.y);
        canister.localScale = new Vector3(scale, scale, 1f);
        canisterRenderer = go.AddComponent<SpriteRenderer>();
        canisterRenderer.sprite = sprite;
        canisterRenderer.sortingOrder = 6;

        // Soft pulsing glow behind it so it can be spotted from far away.
        GameObject g = new GameObject("Glow");
        g.transform.SetParent(transform, false);
        g.transform.position = basePos;
        float gs = worldHeight * 2.2f;
        g.transform.localScale = new Vector3(gs, gs, 1f);
        glow = g.AddComponent<SpriteRenderer>();
        glow.sprite = BubbleWipe.MakeBubbleSprite();
        glow.sortingOrder = 5;
        glow.color = glowColor;
    }

    void BuildMarker()
    {
        canvas = UIKit.NewCanvas("Quest Marker", 100, transform);
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;

        marker = UIKit.Rect("Marker", canvas.transform);
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;
        group = marker.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        ring = UIKit.Image("Ring", marker, new Color(0.03f, 0.09f, 0.19f, 0.9f));
        ring.sprite = BubbleWipe.MakeBubbleSprite();
        ring.rectTransform.sizeDelta = new Vector2(markerSize, markerSize);

        icon = UIKit.Image("Icon", marker, Color.white).rectTransform;
        Image iconImage = icon.GetComponent<Image>();
        iconImage.sprite = sprite;
        iconImage.preserveAspect = true;
        icon.sizeDelta = new Vector2(iconHeight, iconHeight);
        icon.localRotation = Quaternion.Euler(0f, 0f, -tiltDegrees);

        // A small diamond that points toward the canister when it is off screen.
        Image p = UIKit.Image("Pointer", marker, UIKit.LightBlue);
        pointer = p.rectTransform;
        pointer.sizeDelta = new Vector2(22f, 22f);

        distanceText = UIKit.Text("Distance", marker, "", 18, Color.white);
        UIKit.Center(distanceText.rectTransform, new Vector2(200f, 26f), new Vector2(0f, -markerSize * 0.5f - 18f));
        Shadow sh = distanceText.gameObject.AddComponent<Shadow>();
        sh.effectColor = Color.black;
        sh.effectDistance = new Vector2(2f, -2f);
        distanceText.gameObject.SetActive(showDistance);
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (cam == null || player == null || canister == null) return;
        float now = Time.unscaledTime;

        // Gentle bob and glow pulse.
        canister.position = basePos + new Vector2(0f, Mathf.Sin(now * 1.6f) * 0.08f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2.4f);
        glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * (0.6f + 0.6f * pulse));

        if (finished) { group.alpha = Mathf.MoveTowards(group.alpha, 0f, 3f * Time.unscaledDeltaTime); return; }

        Vector2 p = player.transform.position;
        float dist = Vector2.Distance(p, basePos);
        if (dist <= reachRadius && player.inputEnabled && !player.IsDead)
        {
            StartCoroutine(Finish());
            return;
        }
        UpdateMarker(dist, now);
    }

    void UpdateMarker(float dist, float now)
    {
        // Hidden while the player has no control (title card) or is dead; otherwise always there.
        bool show = player.inputEnabled && !player.IsDead;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        if (group.alpha <= 0.001f) return;

        float k = Screen.height / 1080f;                       // reference pixels -> screen pixels
        Vector3 sp = cam.WorldToScreenPoint(new Vector3(basePos.x, basePos.y, 0f));
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        bool behind = sp.z < 0f;
        Vector2 target = new Vector2(sp.x, sp.y);

        float left = sideMargin * k, right = Screen.width - sideMargin * k;
        float bottom = bottomMargin * k, top = Screen.height - topMargin * k;
        // On screen, with room for the lift above it?
        Vector2 lifted = target + new Vector2(0f, onScreenLift * k);
        bool onScreen = !behind && lifted.x > left && lifted.x < right && lifted.y > bottom && lifted.y < top;

        Vector2 pos;
        if (onScreen)
        {
            pos = lifted;
        }
        else
        {
            Vector2 dir = target - center;
            if (behind) dir = -dir;
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            float tx = Mathf.Abs(dir.x) > 0.001f ? ((dir.x > 0f ? right : left) - center.x) / dir.x : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.001f ? ((dir.y > 0f ? top : bottom) - center.y) / dir.y : float.MaxValue;
            pos = center + dir * Mathf.Min(tx, ty);
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pos, null, out Vector2 local);
        marker.anchoredPosition = local;

        // Pointer: shown only while the canister is off screen.
        pointer.gameObject.SetActive(!onScreen);
        if (!onScreen)
        {
            Vector2 dir = target - pos;
            if (behind) dir = pos - target;
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            dir.Normalize();
            pointer.anchoredPosition = dir * (markerSize * 0.5f + 8f);
            pointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // Breathe, and throb faster when close.
        float close = Mathf.Clamp01(1f - dist / 10f);
        float speed = Mathf.Lerp(2.4f, 7f, close);
        float s = 1f + Mathf.Sin(now * speed) * (0.05f + 0.05f * close);
        marker.localScale = Vector3.one * s * (onScreen ? 0.85f : 1f);
        ring.color = Color.Lerp(new Color(0.03f, 0.09f, 0.19f, 0.9f), new Color(0.25f, 0.5f, 0.85f, 0.95f), close);

        if (showDistance) distanceText.text = Mathf.RoundToInt(dist) + " m";
    }

    // ------------------------------------------------------------------ the ending (placeholder)
    IEnumerator Finish()
    {
        finished = true;
        player.inputEnabled = false;
        FishHealth health = player.GetComponent<FishHealth>();
        if (health != null) health.decayOverTime = false;
        AudioManager.Sfx("level_clear", 1f, 0f);
        AudioManager.FadeOutMusic(3f, false);

        // Pop the canister.
        Vector3 from = canister.localScale;
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.5f;
            canister.localScale = from * (1f + 0.5f * Mathf.Sin(k * Mathf.PI * 0.5f));
            canisterRenderer.color = new Color(1f, 1f, 1f, 1f - k * k);
            yield return null;
        }
        canisterRenderer.enabled = false;

        // Big word on screen.
        Text word = UIKit.Text("Found", canvas.transform, "FOUND IT!", 84, Color.white);
        Shadow sh = word.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0.02f, 0.12f, 0.3f, 1f);
        sh.effectDistance = new Vector2(6f, -6f);
        UIKit.Center(word.rectTransform, new Vector2(1500f, 140f), Vector2.zero);
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.35f;
            word.rectTransform.localScale = Vector3.one * Mathf.Lerp(2f, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        word.rectTransform.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(2.2f);

        Progress.Complete(SceneFlow.Game);   // unlocks Reef ENDLESS
        yield return BubbleWipe.Get().Cover(1.0f);
        yield return new WaitForSecondsRealtime(0.2f);
        Time.timeScale = 1f;
        SceneFlow.LoadMainMenu();
    }
}
