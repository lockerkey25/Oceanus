using UnityEngine;

// Saved progress, kept in PlayerPrefs like the audio settings and the intro flag:
//   Completed.<region> : the player finished that stage once in story mode.
//                        That is what unlocks its Endless mode.
//   Best.<region>      : best Endless distance in metres.
// Regions use the scene names from SceneFlow (SharkChase, Reef, ...).
public static class Progress
{
    const string Prefix = "Oceanus.Progress.";
    public const string DevUnlockAllKey = "Oceanus.Dev.UnlockAll";  // EditorPrefs, editor only

    // Editor-only testing switch: every region and every catalog entry counts as unlocked.
    public static bool DevUnlockAll
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetBool(DevUnlockAllKey, false);
#else
            return false;
#endif
        }
    }

    public static bool IsCompleted(string region) => DevUnlockAll || IsCompletedSaved(region);

    public static bool IsCompletedSaved(string region) => PlayerPrefs.GetInt(Prefix + "Completed." + region, 0) == 1;

    public static void Complete(string region)
    {
        if (string.IsNullOrEmpty(region) || IsCompletedSaved(region)) return;
        PlayerPrefs.SetInt(Prefix + "Completed." + region, 1);
        PlayerPrefs.Save();
    }

    // Endless mode for a region opens once its story stage has been completed.
    public static bool EndlessUnlocked(string region) => IsCompleted(region);

    public static int BestDistance(string region) => PlayerPrefs.GetInt(Prefix + "Best." + region, 0);

    // Saves the distance if it beats the old best. Returns true for a new record.
    public static bool SubmitDistance(string region, int metres)
    {
        if (metres <= BestDistance(region)) return false;
        PlayerPrefs.SetInt(Prefix + "Best." + region, metres);
        PlayerPrefs.Save();
        return true;
    }

    public static void ResetAll(params string[] regions)
    {
        foreach (string r in regions)
        {
            PlayerPrefs.DeleteKey(Prefix + "Completed." + r);
            PlayerPrefs.DeleteKey(Prefix + "Best." + r);
        }
        PlayerPrefs.Save();
    }
}
