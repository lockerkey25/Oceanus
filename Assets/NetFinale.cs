using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The end of the Reef (story): after the fish has explored far enough, a fishing net drops over the
// screen and hauls it away. The Reef can't be won; this is how the fish moves on.
//   - "Far enough" is distance swum (Distance To Net), not time, so a slow explorer isn't punished.
//   - The net art is Resources/Net/net.png if it exists (use a PNG with a transparent background),
//     otherwise a pixel net is drawn in code, so it works with no art.
//   - Ending is a placeholder cutscene: black, a line of text, then the Overfishing (bird) stage, or the
//     main menu if that scene isn't in Build Settings. The Reef is marked complete (Reef ENDLESS unlocks).
// Not in any scene: it builds itself when the Reef loads (story mode only, not Endless).
public class NetFinale : MonoBehaviour
{
    [Header("When")]
    [Tooltip("How far the fish has to swim in total (world units) before the net comes. Dashes count too.")]
    public float distanceToNet = 140f;
    [Tooltip("The net also comes as soon as the fish gets this close to the right edge of the map (the right side of CameraBounds), however little it has swum. 0 = off.")]
    public float rightEdgeTrigger = 4f;
    [Header("The net")]
    public float dropSeconds = 3.2f;
    public Color netTint = new Color(1f, 1f, 1f, 0.92f);
    [Tooltip("How many times the drawn net repeats across the screen (ignored when Resources/Net/net.png is used).")]
    public Vector2 tiling = new Vector2(6f, 3.75f);
    [Header("Ending")]
    public string endText = "The main character turns into a bird.";   // placeholder for a cutscene

    private PlayerMovement player;
    private Vector2 last;
    private bool haveLast;
    private float travelled;
    private bool triggered;
    private float rightEdge = float.PositiveInfinity;   // world X of the map's right edge

    private Canvas canvas;
    private RectTransform netRect;
    private RawImage netImage;
    private Image dark, black;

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
        new GameObject("Net Finale").AddComponent<NetFinale>();
    }

    void Awake()
    {
        if (SceneFlow.DevQuickNet) distanceToNet = 8f;   // editor test switch
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null) { Destroy(gameObject); return; }
        GameObject boundsObject = GameObject.Find("CameraBounds");
        Collider2D bounds = boundsObject != null ? boundsObject.GetComponent<Collider2D>() : null;
        if (bounds != null) rightEdge = bounds.bounds.max.x;
    }

    // ------------------------------------------------------------------ watching the fish
    void Update()
    {
        if (player == null || triggered) return;
        if (!player.inputEnabled || player.IsDead) { haveLast = false; return; }   // title card, pauses, death
        Vector2 p = player.transform.position;
        if (haveLast)
        {
            float d = Vector2.Distance(p, last);
            if (d < 1.5f) travelled += d;                  // a big jump is a teleport, not swimming
        }
        last = p;
        haveLast = true;
        bool atRightEdge = rightEdgeTrigger > 0f && p.x >= rightEdge - rightEdgeTrigger;   // reached the end of the map
        if (travelled >= distanceToNet || atRightEdge) StartCoroutine(Sequence());
    }

    // ------------------------------------------------------------------ the net
    IEnumerator Sequence()
    {
        triggered = true;
        BuildUi();
        FishHealth health = player.GetComponent<FishHealth>();
        AudioManager.Sfx("chase_start", 0.9f, 0f);
        AudioManager.Sfx("splash_in", 0.8f, 0.04f);

        // The net drops from above the screen. Once it is half down, the fish can't act any more.
        float startY = 1900f;
        bool caught = false;
        for (float t = 0f; t < dropSeconds; t += Time.deltaTime)
        {
            float k = t / dropSeconds;
            float e = k * k * (3f - 2f * k);
            netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 9f) * 6f * k, Mathf.Lerp(startY, 0f, e));
            dark.color = new Color(0f, 0.04f, 0.1f, 0.35f * e);
            if (!caught && k > 0.55f)
            {
                caught = true;
                player.inputEnabled = false;
                if (health != null) health.decayOverTime = false;
                // The fish is dragged up with the net.
                player.constrainPosition = pos => pos + Vector2.up * 1.4f * Time.deltaTime;
            }
            yield return null;
        }
        netRect.anchoredPosition = Vector2.zero;
        AudioManager.Sfx("predator_bite", 0.9f, 0f);
        HurtFlash.Play();
        AudioManager.FadeOutMusic(3f, false);

        // The net shudders, then everything fades to black.
        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            float k = t / 1.8f;
            netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 30f) * 8f * (1f - k), Mathf.Lerp(0f, 160f, k * k));
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01((k - 0.25f) / 0.75f));
            yield return null;
        }
        black.color = Color.black;

        Text word = UIKit.Text("End", canvas.transform, endText, 44, Color.white);
        UIKit.Center(word.rectTransform, new Vector2(1500f, 80f), Vector2.zero);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            word.color = new Color(1f, 1f, 1f, t);
            yield return null;
        }
        word.color = Color.white;
        yield return new WaitForSecondsRealtime(2.6f);

        Progress.Complete(SceneFlow.Game);   // unlocks Reef ENDLESS
        Time.timeScale = 1f;
        if (SceneFlow.CanLoad(SceneFlow.Bird))
        {
            BubbleWipe wipe = BubbleWipe.Get();
            yield return wipe.Cover(0.9f);
            SceneManager.LoadScene(SceneFlow.Bird);
        }
        else SceneFlow.LoadMainMenu();
    }

    void BuildUi()
    {
        canvas = UIKit.NewCanvas("Net Finale", 400, transform);
        canvas.pixelPerfect = false;

        dark = UIKit.Image("Dark", canvas.transform, new Color(0f, 0.04f, 0.1f, 0f));
        UIKit.Stretch(dark.rectTransform);

        GameObject go = new GameObject("Net", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(canvas.transform, false);
        netRect = (RectTransform)go.transform;
        netRect.anchorMin = netRect.anchorMax = new Vector2(0.5f, 0.5f);
        netImage = go.GetComponent<RawImage>();
        netImage.raycastTarget = false;
        netImage.color = netTint;

        Texture2D art = Resources.Load<Texture2D>("Net/net");
        if (art != null)
        {
            netImage.texture = art;
            netRect.sizeDelta = new Vector2(2500f, 2500f);
        }
        else
        {
            netImage.texture = MakeNetTexture();
            netImage.uvRect = new Rect(0f, 0f, tiling.x, tiling.y);
            netRect.sizeDelta = new Vector2(2500f, 1560f);
        }
        netRect.anchoredPosition = new Vector2(0f, 1900f);

        black = UIKit.Image("Black", canvas.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
    }

    // A seamless pixel net: a slightly wobbly 6 x 6 mesh of cords with knots where they cross.
    static Texture2D MakeNetTexture()
    {
        const int n = 240, cells = 6, cell = n / cells;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color32[] px = new Color32[n * n];
        System.Random rng = new System.Random(11);
        Vector2[,] node = new Vector2[cells, cells];
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
                node[i, j] = new Vector2(i * cell + rng.Next(-7, 8), j * cell + rng.Next(-7, 8));

        Color32 cord = new Color32(40, 110, 135, 255), knot = new Color32(70, 150, 175, 255);
        System.Action<Vector2, Vector2> line = (a, b) =>
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int x = ((Mathf.RoundToInt(p.x) + dx) % n + n) % n;
                        int y = ((Mathf.RoundToInt(p.y) + dy) % n + n) % n;
                        px[y * n + x] = cord;
                    }
            }
        };
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
            {
                Vector2 a = node[i, j];
                Vector2 right = node[(i + 1) % cells, j] + (i == cells - 1 ? new Vector2(n, 0f) : Vector2.zero);
                Vector2 up = node[i, (j + 1) % cells] + (j == cells - 1 ? new Vector2(0f, n) : Vector2.zero);
                line(a, right);
                line(a, up);
            }
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
                for (int dx = -3; dx <= 3; dx++)
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        if (dx * dx + dy * dy > 10) continue;
                        int x = ((Mathf.RoundToInt(node[i, j].x) + dx) % n + n) % n;
                        int y = ((Mathf.RoundToInt(node[i, j].y) + dy) % n + n) % n;
                        px[y * n + x] = knot;
                    }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
