using UnityEngine;
using UnityEngine.SceneManagement;

// The Oceanus fight goes easier on a player who keeps dying. Nothing says so on screen.
// The first death changes nothing; each one after it is a step, up to `steps`: hits hurt less, her
// attacks come further apart, slower and with longer warnings, bubbles break sooner, words allow more
// time and more of what drifts by is jellyfish. Forgotten once the fight is won, or back at the main menu.
public static class BossAssist
{
    public static bool enabled = true;
    public static int freeDeaths = 1;      // deaths before anything eases
    public static int steps = 3;           // deaths after that to reach the easiest

    // At the easiest. Each runs from 1 (normal) towards these.
    public static float damage = 0.65f;        // share of damage taken
    public static float spacing = 1.45f;       // time between attacks
    public static float pace = 0.82f;          // speed of fish, bubbles and shark
    public static float warning = 1.35f;       // warning time before the shark and her hair
    public static float presses = 0.6f;        // SPACE presses to break out of a bubble
    public static float typing = 1.35f;        // time to type a word
    public static float grace = 1.25f;         // seconds safe after a hit
    public static float snackSpacing = 0.7f;   // time between pickups
    public static float bagShare = 0.55f;      // how often a pickup is a bag (scales the normal chance)

    public static int Deaths { get; private set; }

    // 0 = the fight as designed, 1 = as easy as it gets.
    public static float Help => enabled ? Mathf.Clamp01((Deaths - freeDeaths) / (float)Mathf.Max(1, steps)) : 0f;

    // A multiplier on its way from 1 to `atEasiest`.
    public static float Ease(float atEasiest) => Mathf.Lerp(1f, atEasiest, Help);

    public static void Died() => Deaths++;
    public static void Clear() => Deaths = 0;

    // Domain reload is off, so reset on every Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        Deaths = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneFlow.IsMainMenu(scene.name)) Clear();
    }
}
