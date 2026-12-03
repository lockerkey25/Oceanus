using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Karma: a score of the good (and bad) the player does to the ocean in the story. Freeing fish from nets (Reef), the
// answers given to the whale (Whale) and to Oceanus add to it; the ending reads it.
//
//   Karma.Add(1, "Freed fish");          // +1 for the stage being played, with a reason
//   int k = Karma.Value;                 // the total as it stands now
//   Karma.Changed += (delta, reason) => { ... };
//
// Only a run the player SURVIVES counts. Each stage keeps its own karma:
//   - while a stage is being played, what is earned in it is only provisional (it counts towards Value, so the
//     popups and the ending work as before);
//   - when the stage is finished (Commit) the provisional karma replaces what that stage had before, and is saved;
//   - if the player dies or leaves, the provisional karma is thrown away and the stage's saved karma stays as it was.
// So coming back later finds the karma where it was, until a new, survived play of that stage overwrites it.
// A new story (SceneFlow.StartGame) wipes everything. Endless mode never counts.
public static class Karma
{
    const string StagesKey = "Oceanus.Karma.Stages";
    const string StagePrefix = "Oceanus.Karma.S.";

    // (amount added, reason)
    public static event Action<int, string> Changed;

    static readonly Dictionary<string, Dictionary<string, int>> pending = new Dictionary<string, Dictionary<string, int>>();   // stages being played now
    static string current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        Changed = null;                    // domain reload is off: drop old listeners and state
        pending.Clear(); current = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Stages that begin themselves in code (Whale, Oceanus) call BeginAttempt; the Reef is begun here every time it loads
    // (so a retry after dying starts it over); any other scene (menu, chase, bird) ends whatever was unfinished.
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneFlow.Game) { if (!SceneFlow.Endless) BeginAttempt(SceneFlow.Game); else DiscardPending(); }
        else if (scene.name != SceneFlow.Whale && scene.name != SceneFlow.Oceanus) DiscardPending();
    }

    // ------------------------------------------------------------------ reading
    public static int Value
    {
        get
        {
            int total = 0;
            foreach (string stage in Stages()) total += Sum(Of(stage));
            foreach (string stage in pending.Keys) if (!Stages().Contains(stage)) total += Sum(pending[stage]);
            return total;
        }
    }

    // How much karma was earned for this reason (e.g. fish freed), as it stands now.
    public static int CountOf(string reason)
    {
        int n = 0;
        foreach (string stage in AllStages()) if (Of(stage).TryGetValue(reason, out int c)) n += c;
        return n;
    }

    // ------------------------------------------------------------------ playing a stage
    // A stage is starting (again): whatever an earlier unfinished play of it, or of any other stage, earned is dropped.
    public static void BeginAttempt(string stage)
    {
        pending.Clear();
        pending[stage] = new Dictionary<string, int>();
        current = stage;
        Changed?.Invoke(0, "");
    }

    public static void Add(int amount, string reason = "")
    {
        if (amount == 0 || SceneFlow.Endless) return;
        if (current == null || !pending.ContainsKey(current)) BeginAttempt(current ?? "run");
        Dictionary<string, int> mine = pending[current];
        string key = string.IsNullOrEmpty(reason) ? "-" : reason;
        mine[key] = (mine.TryGetValue(key, out int have) ? have : 0) + amount;
        Changed?.Invoke(amount, reason);
    }

    // Takes back what this play of the stage added for this reason.
    public static void Forget(string reason)
    {
        if (current == null || !pending.TryGetValue(current, out Dictionary<string, int> mine) || !mine.TryGetValue(reason, out int count)) return;
        mine.Remove(reason);
        Changed?.Invoke(-count, reason);
    }

    // The stage was survived: what was earned now replaces that stage's saved karma.
    public static void Commit(string stage)
    {
        if (SceneFlow.Endless || !pending.TryGetValue(stage, out Dictionary<string, int> mine)) return;
        Save(stage, mine);
        pending.Remove(stage);
        PlayerPrefs.Save();
    }

    // Died, or left: the unfinished play counts for nothing.
    public static void DiscardPending()
    {
        if (pending.Count == 0) return;
        pending.Clear(); current = null;
        Changed?.Invoke(0, "");
    }

    // A fresh story: karma back to 0.
    public static void ResetRun()
    {
        foreach (string stage in Stages()) PlayerPrefs.DeleteKey(StagePrefix + stage);
        PlayerPrefs.DeleteKey(StagesKey);
        GameTips.ResetOnce();
        pending.Clear(); current = null;
        PlayerPrefs.Save();
        Changed?.Invoke(0, "");
    }

    // ------------------------------------------------------------------ testing (Oceanus > Save Data > Karma)
    // The boost is kept as its own saved "stage", so real stages committing later don't overwrite it, and a new
    // story (START GAME) wipes it like any other karma. Works in and out of Play.
    const string DevStage = "dev", DevReason = "Dev boost";

    // Tops the karma up to exactly what the good ending needs (nothing, if it already has enough).
    public static int DevGiveEnoughForGoodEnding()
    {
        int boostBefore = Sum(Of(DevStage));
        int without = Value - boostBefore;
        int boost = Mathf.Max(0, StoryEndings.goodEndingKarma - without);
        var d = new Dictionary<string, int>();
        if (boost > 0) d[DevReason] = boost;
        Save(DevStage, d);
        PlayerPrefs.Save();
        Changed?.Invoke(boost - boostBefore, DevReason);
        return boost;
    }

    // Karma back to 0 (saved stages, the boost, and whatever the stage being played has earned so far).
    // Unlike ResetRun it leaves everything else (one-time tips) alone.
    public static void DevResetToZero()
    {
        foreach (string stage in Stages()) PlayerPrefs.DeleteKey(StagePrefix + stage);
        PlayerPrefs.DeleteKey(StagesKey);
        PlayerPrefs.Save();
        string playing = current;
        pending.Clear();
        if (playing != null) pending[playing] = new Dictionary<string, int>();   // the stage keeps going, from 0
        Changed?.Invoke(0, "");
    }

    // ------------------------------------------------------------------ storage
    static List<string> Stages()
    {
        string s = PlayerPrefs.GetString(StagesKey, "");
        return string.IsNullOrEmpty(s) ? new List<string>() : new List<string>(s.Split('|'));
    }

    static IEnumerable<string> AllStages()
    {
        var all = new HashSet<string>(Stages());
        foreach (string s in pending.Keys) all.Add(s);
        return all;
    }

    // The karma a stage counts for now: this play's, while it is being played, otherwise the saved one.
    static Dictionary<string, int> Of(string stage)
    {
        if (pending.TryGetValue(stage, out Dictionary<string, int> mine)) return mine;
        var saved = new Dictionary<string, int>();
        foreach (string part in PlayerPrefs.GetString(StagePrefix + stage, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.LastIndexOf('=');
            if (eq > 0 && int.TryParse(part.Substring(eq + 1), out int n)) saved[part.Substring(0, eq)] = n;
        }
        return saved;
    }

    static int Sum(Dictionary<string, int> d)
    {
        int total = 0;
        foreach (int n in d.Values) total += n;
        return total;
    }

    static void Save(string stage, Dictionary<string, int> mine)
    {
        var parts = new List<string>();
        foreach (KeyValuePair<string, int> kv in mine) parts.Add(kv.Key.Replace(";", ",").Replace("=", "-") + "=" + kv.Value);
        PlayerPrefs.SetString(StagePrefix + stage, string.Join(";", parts));
        List<string> stages = Stages();
        if (!stages.Contains(stage)) { stages.Add(stage); PlayerPrefs.SetString(StagesKey, string.Join("|", stages)); }
    }
}
