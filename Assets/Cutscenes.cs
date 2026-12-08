using UnityEngine;

// Which cutscenes the player has watched right through, kept in PlayerPrefs like the tutorials. The first time a
// cutscene plays it cannot be skipped; once it has been seen to its end, the same SKIP >> button the other cutscenes
// use is offered on it (and always while "Unlock Everything" is on in the dev menu).
//
//   CutsceneRun run = Cutscenes.Begin("whale.talk", transform);      // the button, if it has been seen
//   ...the cutscene, as it always was...
//   run.End();                                                        // seen now; the button goes
//
// SKIP fast-forwards what is left (CutsceneRun): the same code runs, only quicker and silent, so everything the
// cutscene sets up and leaves behind is exactly as when it plays out. Dialogue lines flick past; a choice still
// stops it, at normal speed, so what the player answers is never decided for them. "Reset To First Run" (the dev
// menu) wipes the lot with the rest of the saved data.
public static class Cutscenes
{
    const string Prefix = "Oceanus.Cutscene.";

    public static bool Seen(string id) => Progress.DevUnlockAll || PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static void Mark(string id)
    {
        if (PlayerPrefs.GetInt(Prefix + id, 0) == 1) return;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
    }

    public static void Forget(params string[] ids)
    {
        foreach (string id in ids) PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
    }

    // Every cutscene that can be skipped once seen (talks and cutscenes that always had a SKIP are not in it).
    public static readonly string[] All =
    {
        "chase.escape", "reef.net", "whale.talk", "oceanus.arrive", "oceanus.reveal", "oceanus.culmination", "ending.good",
    };

    public static void ForgetAll() => Forget(All);

    // Starts a cutscene. The SKIP button shows (after `delay`) only if it has been seen right through before.
    public static CutsceneRun Begin(string id, Transform owner, float delay = 1f, int order = 580)
    {
        var go = new GameObject("Cutscene " + id);
        if (owner != null) go.transform.SetParent(owner, false);
        CutsceneRun run = go.AddComponent<CutsceneRun>();
        run.Setup(id, delay, order);
        return run;
    }
}

// One cutscene being played. While it is skipped it runs at CutsceneRun.Speed, with the sound off, and dialogue
// boxes do not wait (DialogueUI). It restores speed and sound when the cutscene ends, is stopped, or its scene goes.
public class CutsceneRun : MonoBehaviour
{
    public const float Speed = 8f;

    public static CutsceneRun Current;           // the one that is playing (nothing nests)
    static int holds;                            // a choice menu is up: it plays at normal speed meanwhile

    // Being skipped and nothing is holding it: boxes of text do not wait, timers run quick.
    public static bool Fast => Current != null && Current.skipping && holds == 0;
    // Being skipped at all (the choice menu's pauses included): a talk inside it has no skip button of its own.
    public static bool Skipping => Current != null && Current.skipping;

    public static void Hold(bool on) => holds = Mathf.Max(0, holds + (on ? 1 : -1));

    string id;
    SkipButton button;
    bool skipping, applied, ended;
    float speedBefore = 1f, volumeBefore = 1f;

    public void Setup(string cutsceneId, float delay, int order)
    {
        id = cutsceneId;
        Current = this;
        holds = 0;
        if (Cutscenes.Seen(id)) button = SkipButton.Create(transform, Skip, delay, order);
    }

    void Skip()
    {
        if (skipping || ended) return;
        skipping = true;
        if (button != null) button.Remove();
        button = null;
    }

    // The cutscene reached its end (or is about to load whatever comes next).
    public void End()
    {
        if (ended) return;
        ended = true;
        Cutscenes.Mark(id);
        if (button != null) button.Remove();
        button = null;
        Restore();
        if (Current == this) Current = null;
        holds = 0;
        Destroy(gameObject);
    }

    // After everything else this frame, so it wins over a cutscene that sets the time scale itself.
    void LateUpdate()
    {
        bool want = skipping && holds == 0 && !ended;
        if (want)
        {
            if (!applied)
            {
                applied = true;
                speedBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
                volumeBefore = AudioListener.volume;
            }
            AudioListener.volume = 0f;
            if (Time.timeScale > 0f) Time.timeScale = Speed;       // 0 is the pause menu: left alone
        }
        else if (applied) Restore();
    }

    void Restore()
    {
        if (!applied) return;
        applied = false;
        AudioListener.volume = volumeBefore;
        if (Time.timeScale > 0f) Time.timeScale = speedBefore;
    }

    void OnDestroy()
    {
        Restore();
        if (Current == this) { Current = null; holds = 0; }
    }
}
