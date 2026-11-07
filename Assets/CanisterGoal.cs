using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

// The quest marker (Genshin style): the canister picture, tilted 45 degrees, in a small round
// frame. It tracks the goal as you move:
//   - while the goal is off screen the marker sits on the screen edge, slides along it as you swim,
//     and a pointer outside the frame shows the direction; the distance is written under it;
//   - if the goal ever comes on screen, the marker floats just above it with the pointer aimed down.
// The canister is in Oceanus's heart at the end of the game, so for now the goal is far below the
// map (Reef) or far ahead (chase). Not in any scene: it builds itself when the chase or Reef loads.
// The picture is Assets/Resources/Goal/canister.png (swap the file to change it).
public class CanisterGoal : MonoBehaviour
{
    [Header("Where the goal is")]
    [Tooltip("Reef: the goal's position in the world. Default: deep below the bottom right of the map.")]
    public Vector2 reefGoal = new Vector2(22f, -62f);
    [Tooltip("Chase: the goal is this far ahead of the fish (right and down).")]
    public Vector2 chaseGoalOffset = new Vector2(90f, -30f);

    [Header("Look")]
    [Tooltip("Lean of the canister icon, in degrees.")]
    public float tiltDegrees = 45f;
    public float markerSize = 60f;       // reference pixels (1080 tall)
    public float iconHeight = 44f;
    public Color frameColor = new Color(0.03f, 0.09f, 0.19f, 0.92f);
    public Color pointerColor = new Color(1f, 0.9f, 0.45f, 1f);
    public bool showDistance = true;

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
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    private Transform playerT;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;
        new GameObject("Quest Marker").AddComponent<CanisterGoal>();
    }

    void Awake()
    {
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        sprite = Resources.Load<Sprite>("Goal/canister");
        reefPlayer = FindAnyObjectByType<PlayerMovement>();
        chasePlayer = FindAnyObjectByType<PlayerMovement_chase>();
        playerT = reefPlayer != null ? reefPlayer.transform : chasePlayer != null ? chasePlayer.transform : null;
        if (cam == null || sprite == null || playerT == null) { Destroy(gameObject); return; }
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

        Image ring = UIKit.Image("Ring", marker, frameColor);
        ring.sprite = BubbleWipe.MakeBubbleSprite();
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
        pointer.sizeDelta = new Vector2(22f, 18f);

        distanceText = UIKit.Text("Distance", marker, "", 16, Color.white);
        UIKit.Center(distanceText.rectTransform, new Vector2(200f, 24f), new Vector2(0f, -markerSize * 0.5f - 16f));
        Shadow sh = distanceText.gameObject.AddComponent<Shadow>();
        sh.effectColor = Color.black;
        sh.effectDistance = new Vector2(2f, -2f);
        distanceText.gameObject.SetActive(showDistance);
    }

    bool HasControl()
    {
        if (reefPlayer != null) return reefPlayer.inputEnabled && !reefPlayer.IsDead;
        if (chasePlayer != null) return chasePlayer.inputEnabled && !chasePlayer.IsDead;
        return true;
    }

    Vector2 GoalPosition()
    {
        if (reefPlayer != null) return reefGoal;
        return (Vector2)playerT.position + chaseGoalOffset;     // the chase has no fixed place to point at
    }

    void Update()
    {
        if (group == null) return;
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
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, pos, null, out Vector2 local);
        marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

        // Pointer sits just outside the frame and bobs a little along its direction.
        float bob = 3f + Mathf.Sin(now * 5f) * 3f;
        pointer.anchoredPosition = aim * (markerSize * 0.5f + 8f + bob);
        pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);

        float s = 1f + Mathf.Sin(now * 2.2f) * 0.04f;
        marker.localScale = new Vector3(s, s, 1f);

        if (showDistance)
        {
            bool chase = reefPlayer == null;
            distanceText.enabled = !chase;                      // a fixed offset has no meaningful distance
            if (!chase) distanceText.text = Mathf.RoundToInt(Vector2.Distance(playerT.position, goal)) + " m";
        }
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
    static void ResetStatics() { triangle = null; }
}
