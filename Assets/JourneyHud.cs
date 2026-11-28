using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The journey: how far it still is to the canister in Oceanus's heart. One number that only ever counts
// down, from the first stage to 0 on reaching her, shown under the floating canister marker
// (CanisterGoal).
//   - Swimming and flying count at their real size: one world unit is about a metre (the shark is a few
//     long), so a stage you play through covers a few hundred metres.
//   - The long way is covered where the story skips ahead: the bird's flight ends in days and nights
//     swiping past (BirdStage), and the whale carries you almost all the rest.
// Show Card also puts it on a card top right with blocks for the stage's progress.
public class JourneyHud : MonoBehaviour
{
    public static bool Enabled = true;      // off: the old floating canister marker (CanisterGoal) in the fish stages
    public static bool ShowCard = false;    // the card; off: the floating marker in every stage instead

    // Metres to the canister at the start of each stage, in story order, and the least it can show by its
    // end (the next stage's start, so it never has to jump back up).
    static readonly string[] Stages = { SceneFlow.Chase, SceneFlow.Game, SceneFlow.Bird, SceneFlow.Whale, SceneFlow.Oceanus };
    static readonly int[] From = { 12000, 11650, 11400, 3600, 40 };
    static readonly int[] To = { 11650, 11400, 3600, 40, 0 };       // the last 40 m are the dive down to her
    const int Segments = 10;

    int stage;
    float shown, furthest;
    float swum, lastX = float.NaN, startX = float.NaN;
    CanvasGroup group;
    Text distance;
    Image[] blocks;

    ChaseDirector chase;
    NetFinale reef;
    BirdStage bird;
    WhaleStage whale;
    OceanusPhase1 boss;
    OceanusDescent dive;
    PlayerMovement reefFish;
    PlayerMovement_chase chaseFish;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        int i = System.Array.IndexOf(Stages, scene.name);
        if (!Enabled || i < 0 || SceneFlow.Endless) return;
        new GameObject("Journey Card").AddComponent<JourneyHud>().stage = i;
    }

    // The distance showing now, for the floating canister marker (CanisterGoal).
    public static int Metres { get; private set; }
    public static string MetresText => Metres.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " m";

    void Start()
    {
        shown = From[stage];
        Metres = From[stage];
        // The bird stage has its own progress track and shows the canister as a floating marker, so no card.
        if (!ShowCard || Stages[stage] == SceneFlow.Bird) return;
        Canvas canvas = UIKit.NewCanvas("Journey", 100, transform);
        RectTransform root = UIKit.Rect("Card", canvas.transform);
        root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
        root.sizeDelta = new Vector2(300f, 118f);
        root.anchoredPosition = new Vector2(-30f, -28f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image edge = UIKit.Image("Edge", root, UIKit.Ink);
        UIKit.Stretch(edge.rectTransform);
        Image face = UIKit.Image("Face", root, new Color(0.05f, 0.07f, 0.28f, 0.88f));
        UIKit.Stretch(face.rectTransform, 4f);

        Sprite canister = Resources.Load<Sprite>("Goal/canister");
        if (canister != null)
        {
            Image icon = UIKit.Image("Canister", root, Color.white);
            icon.sprite = canister;
            icon.preserveAspect = true;
            RectTransform r = icon.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2(56f, 56f);
            r.anchoredPosition = new Vector2(46f, -41f);
            r.localRotation = Quaternion.Euler(0f, 0f, -45f);
        }
        distance = UIKit.Text("Distance", root, "", 26, Color.white, TextAnchor.MiddleRight);
        RectTransform d = distance.rectTransform;
        d.anchorMin = d.anchorMax = d.pivot = Vector2.one;
        d.sizeDelta = new Vector2(200f, 56f);
        d.anchoredPosition = new Vector2(-22f, -13f);

        Text label = UIKit.Text("Stage", root, "STAGE " + (stage + 1), 14, UIKit.LightBlue, TextAnchor.MiddleLeft);
        RectTransform l = label.rectTransform;
        l.anchorMin = l.anchorMax = l.pivot = Vector2.zero;
        l.sizeDelta = new Vector2(120f, 24f);
        l.anchoredPosition = new Vector2(20f, 18f);
        blocks = new Image[Segments];
        for (int i = 0; i < Segments; i++)
        {
            blocks[i] = UIKit.Image("Block", root, Color.white);
            RectTransform b = blocks[i].rectTransform;
            b.anchorMin = b.anchorMax = b.pivot = Vector2.zero;
            b.sizeDelta = new Vector2(11f, 18f);
            b.anchoredPosition = new Vector2(135f + i * 15f, 21f);
        }
    }

    // This stage's progress, and whether the player is playing right now.
    float Progress(out bool playing)
    {
        playing = true;
        switch (stage)
        {
            case 0:
                if (chase == null) chase = FindAnyObjectByType<ChaseDirector>();
                if (chaseFish == null) chaseFish = FindAnyObjectByType<PlayerMovement_chase>();
                playing = chaseFish != null && chaseFish.inputEnabled && !chaseFish.IsDead;
                return chase != null ? chase.StoryProgress : 0f;
            case 1:
                if (reef == null) reef = FindAnyObjectByType<NetFinale>();
                if (reefFish == null) reefFish = FindAnyObjectByType<PlayerMovement>();
                playing = reefFish != null && reefFish.inputEnabled && !reefFish.IsDead;
                return reef != null ? reef.StageProgress : 0f;
            case 2:
                if (bird == null) bird = FindAnyObjectByType<BirdStage>();
                return bird != null ? bird.StoryProgress : 0f;
            case 3:
                if (whale == null) whale = FindAnyObjectByType<WhaleStage>();
                return whale != null ? whale.StoryProgress : 0f;
            default:
                if (dive == null) dive = FindAnyObjectByType<OceanusDescent>();
                if (boss == null) boss = FindAnyObjectByType<OceanusPhase1>();
                // Shown on the way down and in the fight, not over the cutscene and conversation.
                playing = (boss != null && boss.Started) || (dive != null && dive.Progress < 1f);
                return boss != null ? boss.StoryProgress : 0f;
        }
    }

    // Metres covered in this stage so far.
    float Covered(bool playing)
    {
        switch (stage)
        {
            case 0:                                   // the chase: every metre the swim carries you on
                Camera view = Camera.main;            // (the screen scrolls along with the fish)
                if (view == null || chaseFish == null || chaseFish.IsDead) return swum;
                float x = view.transform.position.x;
                if (!float.IsNaN(lastX) && x > lastX && x - lastX < 1.5f) swum += x - lastX;
                lastX = x;                            // (a bigger jump is the level starting over)
                return swum;
            case 1:                                   // the reef: the furthest you have got to the right
                if (reefFish == null) return swum;
                if (float.IsNaN(startX)) { if (!playing) return 0f; startX = reefFish.transform.position.x; }
                swum = Mathf.Max(swum, reefFish.transform.position.x - startX);
                return swum;
            case 2: return bird != null ? bird.Travelled : 0f;
            case 3: return (From[stage] - To[stage]) * furthest;      // the whale carries you as you talk
            default: return 0f;
        }
    }

    void Update()
    {
        float progress = Progress(out bool playing);
        furthest = Mathf.Max(furthest, progress);            // swimming back doesn't add distance
        float target = Mathf.Max(To[stage], From[stage] - Covered(playing));
        // At Oceanus the distance is the dive's: it reaches 0 as you reach her, and stays there.
        if (Stages[stage] == SceneFlow.Oceanus)
            target = shown = dive != null ? Mathf.Lerp(From[stage], 0f, dive.Progress) : boss != null ? 0f : From[stage];
        if (bird != null && bird.Skipping) shown = target;                        // the time skip rolls it itself
        shown = Mathf.MoveTowards(shown, target, Mathf.Max(60f, Mathf.Abs(shown - target) * 2f) * Time.unscaledDeltaTime);
        Metres = Mathf.RoundToInt(shown);
        if (group == null) return;
        group.alpha = Mathf.MoveTowards(group.alpha, playing && Time.timeScale > 0f ? 1f : 0f, 3f * Time.unscaledDeltaTime);
        distance.text = MetresText;
        if (blocks == null) return;
        for (int i = 0; i < Segments; i++)
        {
            float fill = Mathf.Clamp01(furthest * Segments - i);
            blocks[i].color = Color.Lerp(new Color(0.18f, 0.2f, 0.46f, 1f), new Color(0.55f, 0.95f, 0.85f, 1f), fill);
        }
    }
}
