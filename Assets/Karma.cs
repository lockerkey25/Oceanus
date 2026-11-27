using System;
using System.Collections.Generic;
using UnityEngine;

// Karma: a running score of the good (and bad) the fish does to the ocean in one story run.
// Freeing fish from nets adds to it now; later stages and dialogue can read it.
//
//   Karma.Add(1, "Freed fish");          // +1, with a reason (also counted per reason)
//   int k = Karma.Value;                 // current total
//   int freed = Karma.CountOf("Freed fish");
//   Karma.Changed += (delta, reason) => { ... };
//
// It is reset when a new story starts (SceneFlow.StartGame) and kept in PlayerPrefs, so it
// survives scene loads and quitting mid-run.
public static class Karma
{
    const string Key = "Oceanus.Karma";
    const string CountPrefix = "Oceanus.Karma.Count.";
    const string ReasonsKey = "Oceanus.Karma.Reasons";

    // (amount added, reason)
    public static event Action<int, string> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { Changed = null; }   // domain reload is off: drop old listeners

    public static int Value => PlayerPrefs.GetInt(Key, 0);

    // How many times karma was added for this reason (e.g. fish freed) this run.
    public static int CountOf(string reason) => PlayerPrefs.GetInt(CountPrefix + reason, 0);

    public static void Add(int amount, string reason = "")
    {
        if (amount == 0) return;
        PlayerPrefs.SetInt(Key, Value + amount);
        if (!string.IsNullOrEmpty(reason))
        {
            PlayerPrefs.SetInt(CountPrefix + reason, CountOf(reason) + 1);
            List<string> reasons = Reasons();
            if (!reasons.Contains(reason))
            {
                reasons.Add(reason);
                PlayerPrefs.SetString(ReasonsKey, string.Join("|", reasons));
            }
        }
        PlayerPrefs.Save();
        Changed?.Invoke(amount, reason);
    }

    // Takes back everything added for this reason (one point each), e.g. before replaying a conversation.
    public static void Forget(string reason)
    {
        int count = CountOf(reason);
        if (count == 0) return;
        PlayerPrefs.SetInt(Key, Value - count);
        PlayerPrefs.DeleteKey(CountPrefix + reason);
        PlayerPrefs.Save();
        Changed?.Invoke(-count, reason);
    }

    // A fresh story: karma back to 0.
    public static void ResetRun()
    {
        foreach (string r in Reasons()) PlayerPrefs.DeleteKey(CountPrefix + r);
        PlayerPrefs.DeleteKey(ReasonsKey);
        PlayerPrefs.SetInt(Key, 0);
        PlayerPrefs.Save();
        Changed?.Invoke(0, "");
    }

    static List<string> Reasons()
    {
        string s = PlayerPrefs.GetString(ReasonsKey, "");
        return string.IsNullOrEmpty(s) ? new List<string>() : new List<string>(s.Split('|'));
    }
}
