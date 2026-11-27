using UnityEngine;

// The player fish's swimming: a soft water stroke every so often while it's being steered underwater
// (quicker and a little louder at full speed). Files: Resources/SFX/swim_stroke_1..3.
public static class SwimSounds
{
    public static float volume = 0.75f;
    public static float slowEvery = 0.62f, fastEvery = 0.44f;   // seconds between strokes
    static float lastStroke = -10f;
    static int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { lastStroke = -10f; next = 0; }

    // Call every frame. speed01 = current swim speed as a share of full speed.
    public static void Tick(bool swimming, float speed01)
    {
        if (!swimming || Time.timeScale <= 0f) return;
        float s = Mathf.Clamp01(speed01);
        if (Time.time - lastStroke < Mathf.Lerp(slowEvery, fastEvery, s)) return;
        lastStroke = Time.time;
        next = (next + 1 + (Random.value < 0.5f ? 1 : 0)) % 3;
        AudioManager.Sfx("swim_stroke_" + (next + 1), volume * Mathf.Lerp(0.7f, 1f, s), 0.1f, 0.1f);
    }
}
