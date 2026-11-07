using UnityEngine;
using UnityEngine.SceneManagement;

// When the fish dies in the Reef, the music fades out (as it does in the shark chase) and the
// quiet water ambience returns under the game over screen, instead of the theme looping on at full
// volume. The death and game over sounds already play (the fish's own sound, then "lose_level").
// Not in any scene: it builds itself when the Reef loads.
public class ReefDeathAudio : MonoBehaviour
{
    [Tooltip("Seconds the music takes to fade out.")]
    public float fadeSeconds = 1.6f;

    private FishHealth health;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game) return;
        new GameObject("Reef Death Audio").AddComponent<ReefDeathAudio>();
    }

    void Awake()
    {
        health = FindAnyObjectByType<FishHealth>();
        if (health == null) { Destroy(gameObject); return; }
        health.OnDied += OnDied;
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= OnDied;
    }

    void OnDied()
    {
        AudioManager.FadeOutMusic(fadeSeconds, true);   // theme out, reef ambience back in
    }
}
