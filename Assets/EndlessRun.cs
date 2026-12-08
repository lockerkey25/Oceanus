using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// What one Endless run did, and the best of each ever (PlayerPrefs). The records screen (RecordsPanel) shows it.
//   Distance is the stage's old Endless record (Progress.BestDistance); the rest are Progress keys "Record.<stage>.<what>".
// Made by itself when a stage is loaded in Endless: it counts time, seaweed, nets, corals and distance swum.
// The stages add what only they know (chase / bird distance, close calls, fish, words).
public class EndlessRun : MonoBehaviour
{
    public struct Row
    {
        public string label, unit;
        public int value, oldBest;
        public bool time;                              // shown as minutes:seconds
        public bool IsNew => value > oldBest;
        public int Best => Mathf.Max(value, oldBest);
        public string Format(int v) => time ? v / 60 + ":" + (v % 60).ToString("00") : v + unit;
    }

    public static bool Active => SceneFlow.Endless && SceneFlow.EndlessRegion == SceneManager.GetActiveScene().name;

    static readonly Dictionary<string, float> counts = new Dictionary<string, float>();
    static List<Row> finished;                          // worked out (and saved) once a run

    public static void Add(string key, float amount = 1f) { counts.TryGetValue(key, out float v); counts[key] = v + amount; }
    public static void Set(string key, float value) => counts[key] = value;
    public static void Max(string key, float value) { counts.TryGetValue(key, out float v); counts[key] = Mathf.Max(v, value); }
    public static int Get(string key) { counts.TryGetValue(key, out float v); return Mathf.FloorToInt(v); }

    // ------------------------------------------------------------------ the records of each stage
    static readonly (string stage, string[] keys)[] Shown =
    {
        (SceneFlow.Chase, new[] { "distance", "time", "food", "close", "nets" }),
        (SceneFlow.Game, new[] { "time", "distance", "corals", "food", "nets" }),
        (SceneFlow.Bird, new[] { "distance", "time", "fish", "chain" }),
        (SceneFlow.Oceanus, new[] { "time", "words", "letters", "longest" }),
    };

    static string Label(string key, string stage)
    {
        switch (key)
        {
            case "time": return "TIME";
            case "distance": return stage == SceneFlow.Game ? "DISTANCE SWUM" : "DISTANCE";
            case "food": return "SEAWEED EATEN";
            case "close": return "CLOSE CALLS";
            case "nets": return "NETS ESCAPED";
            case "corals": return "CORALS FOUND";
            case "fish": return "FISH CAUGHT";
            case "chain": return "BEST CHAIN";
            case "words": return "TRASH FREED";
            case "letters": return "LETTERS TYPED";
            case "longest": return "LONGEST (LETTERS)";
        }
        return key.ToUpperInvariant();
    }

    static string PrefKey(string stage, string key) => "Oceanus.Progress.Record." + stage + "." + key;

    // The rows of the run just ended; new bests are saved the first time this is asked.
    public static List<Row> Finish(string stage)
    {
        if (finished != null) return finished;
        finished = new List<Row>();
        foreach ((string s, string[] keys) in Shown)
        {
            if (s != stage) continue;
            foreach (string key in keys)
            {
                Row row = new Row { label = Label(key, stage), value = Get(key), time = key == "time",
                                    unit = key == "distance" ? " m" : "" };
                if (key == "distance")
                {
                    row.oldBest = Progress.BestDistance(stage);
                    Progress.SubmitDistance(stage, row.value);
                }
                else
                {
                    row.oldBest = PlayerPrefs.GetInt(PrefKey(stage, key), 0);
                    if (row.IsNew) PlayerPrefs.SetInt(PrefKey(stage, key), row.value);
                }
                finished.Add(row);
            }
        }
        PlayerPrefs.Save();
        return finished;
    }

    public static void Forget(string stage)
    {
        foreach ((string s, string[] keys) in Shown)
            if (s == stage) foreach (string key in keys) PlayerPrefs.DeleteKey(PrefKey(stage, key));
    }

    // ------------------------------------------------------------------ counting
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()                                  // domain reload is off
    {
        counts.Clear();
        finished = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!SceneFlow.Endless || SceneFlow.EndlessRegion != scene.name) return;
        counts.Clear();
        finished = null;
        new GameObject("Endless Run").AddComponent<EndlessRun>();
    }

    FishHealth health;
    Transform swimmer;                  // the Reef fish: its swimming and the corals it reaches are counted
    ReefCoralGuide corals;
    PlayerMovement reef;
    PlayerMovement_chase chase;
    readonly HashSet<int> found = new HashSet<int>();
    Vector2 last;

    void Start()
    {
        reef = FindAnyObjectByType<PlayerMovement>();
        chase = FindAnyObjectByType<PlayerMovement_chase>();
        if (reef != null) { reef.Ate += Ate; swimmer = reef.transform; last = swimmer.position; }
        if (chase != null) chase.Ate += Ate;
        NetTrap.AnyEscaped += Escaped;
        NetTrap.AnyDashedThrough += Dashed;
    }

    void OnDestroy()
    {
        if (reef != null) reef.Ate -= Ate;
        if (chase != null) chase.Ate -= Ate;
        NetTrap.AnyEscaped -= Escaped;
        NetTrap.AnyDashedThrough -= Dashed;
    }

    void Ate(Vector2 at, bool food) { if (food) Add("food"); }
    void Escaped(NetTrap net) => Add("nets");
    void Dashed(NetTrap net, Vector2 at, bool rips) => Add("nets");

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        if (health == null) { health = FindAnyObjectByType<FishHealth>(); return; }     // (the bird and turtle come later)
        if (health.IsDead) return;
        Add("time", Time.deltaTime);

        if (swimmer == null || SceneManager.GetActiveScene().name != SceneFlow.Game) return;
        Vector2 now = swimmer.position;
        float step = Vector2.Distance(now, last);
        if (step < 1f) Add("distance", step);                    // (a jump that big is the fish being moved, not swimming)
        last = now;
        if (corals == null) corals = FindAnyObjectByType<ReefCoralGuide>();
        int spot = corals != null ? corals.SpotAt(now) : -1;
        if (spot >= 0 && found.Add(spot)) Set("corals", found.Count);
    }
}
