using System.Collections;
using UnityEngine;

// Small "game feel" helpers every stage can call. Nothing to set up in a scene.
//   GameFeel.HitStop(0.06f);         // freeze the action for a split second on a big hit
//   GameFeel.Shake(0.15f, 0.25f);    // shake the camera (the chase camera's own shake, or a generic one)
public static class GameFeel
{
    // Master switch for hit pauses (handy while testing).
    public static bool HitStopsOn = true;
    const float StopScale = 0.03f;

    static Runner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { runner = null; HitStopsOn = true; }

    // Near-freezes time for a moment, then puts it back. Only when the game runs at normal speed, so it
    // never fights a tutorial slow-motion, a card or the pause menu (those set their own time scale and
    // win: time is only put back if nobody changed it in between).
    public static void HitStop(float seconds)
    {
        if (!HitStopsOn || seconds <= 0f || Time.timeScale < 0.99f) return;
        Runner r = Get();
        if (r == null) return;
        r.StartCoroutine(r.Stop(seconds));
    }

    // Shakes the camera. In the shark chase this is the chase camera's own shake; anywhere else a small
    // offset is put on the main camera after everything else has placed it (Cinemachine, CameraFollow, a stage).
    public static void Shake(float strength, float duration)
    {
        ChaseCamera chase = Object.FindAnyObjectByType<ChaseCamera>();
        if (chase != null) { chase.Shake(strength, duration); return; }
        Camera cam = Camera.main;
        if (cam == null) return;
        CameraShakeOffset s = cam.GetComponent<CameraShakeOffset>();
        if (s == null) s = cam.gameObject.AddComponent<CameraShakeOffset>();
        s.Kick(strength, duration);
    }

    static Runner Get()
    {
        if (runner != null) return runner;
        runner = new GameObject("Game Feel").AddComponent<Runner>();
        return runner;
    }

    class Runner : MonoBehaviour
    {
        public IEnumerator Stop(float seconds)
        {
            Time.timeScale = StopScale;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
            if (Mathf.Approximately(Time.timeScale, StopScale)) Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Mathf.Approximately(Time.timeScale, StopScale)) Time.timeScale = 1f;   // a scene change mid-stop
            if (runner == this) runner = null;
        }
    }
}

// The generic camera shake: added to the main camera on first use. Runs after every other script has placed
// the camera this frame and nudges it; the next frame's placement starts from the real position again.
[DefaultExecutionOrder(10000)]
public class CameraShakeOffset : MonoBehaviour
{
    float strength, timeLeft, duration, seed;
    Vector3 applied, placedAt;

    public void Kick(float s, float d)
    {
        float current = timeLeft > 0f ? strength * Mathf.Pow(timeLeft / duration, 2f) : 0f;
        if (s < current) return;
        strength = s;
        duration = Mathf.Max(0.01f, d);
        timeLeft = duration;
        seed = Random.value * 100f;
    }

    void LateUpdate()
    {
        // Nothing else placed the camera since last frame: take last frame's nudge back off first.
        if (applied != Vector3.zero && transform.position == placedAt) transform.position -= applied;
        applied = Vector3.zero;
        if (timeLeft <= 0f) return;
        timeLeft -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(timeLeft / duration);
        float amount = strength * k * k;
        float t = Time.unscaledTime * 30f;
        applied = new Vector3(Mathf.PerlinNoise(seed, t) - 0.5f, Mathf.PerlinNoise(seed + 9.1f, t) - 0.5f, 0f) * (2f * amount);
        transform.position += applied;
        placedAt = transform.position;
    }
}
