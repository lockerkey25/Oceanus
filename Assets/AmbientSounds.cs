using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Quiet water ambience that runs through the whole game (menu, chase, reef):
//   - two soft looping layers (bubbles, low rumble) that fade in and carry across scenes;
//   - now and then a random quiet one-shot (bubbles, a swirl, a fish flitting by) placed
//     left or right in the stereo field, and a very rare, faint whale call.
// It follows the Sound effects volume in Options. It is not in any scene: it creates itself
// when the game starts. Sounds live in Assets/Resources/Ambient. Names starting with
//   loop_  = looping layers,  shot_ = random one-shots,  whale_ = rare calls.
// Drop more files in with those prefixes and they are used automatically.
// reefloop_ = looping layers that only play in the coral (Reef) stage (the water ambience overlay).
public class AmbientSounds : MonoBehaviour
{
    [Header("Loops")]
    [Range(0f, 1f)] public float loopVolume = 0.4f;   // was 0.22: hard to hear in the stages
    [Tooltip("Loop name (without .wav) -> how loud it is compared to Loop Volume.")]
    public float bubblesShare = 1f;
    public float rumbleShare = 0.6f;
    [Tooltip("Volume of the Reef-only water ambience overlay (reefloop_ files), relative to the other loops.")]
    public float reefOverlayShare = 1.4f;
    private bool inReef, randomCalls = true;
    public float fadeSeconds = 3f;
    [Header("Per scene loudness")]
    public float menuLevel = 0.8f;
    public float chaseLevel = 0.75f;   // the chase is busy, a little lower than the Reef
    public float reefLevel = 1f;
    [Header("One-shots")]
    public Vector2 shotEvery = new Vector2(6f, 14f);
    public Vector2 shotVolume = new Vector2(0.12f, 0.26f);
    [Header("Whale calls")]
    public Vector2 whaleEvery = new Vector2(40f, 90f);
    public float whaleVolume = 0.1f;
    [Header("Deep water (Reef): deep_ files, now and then")]
    [Tooltip("How far below the surface counts as deep (the Reef's floor is about 26 down).")]
    public float deepBelow = 11f;
    public Vector2 deepEvery = new Vector2(18f, 35f);
    [Range(0f, 1f)] public float deepVolume = 0.7f;
    private readonly List<AudioClip> deeps = new List<AudioClip>();
    private AudioSource deepSource;
    private PlayerMovement diver;
    private float deepWait = 3f, diverSearch;

    private static AmbientSounds instance;
    private readonly List<AudioClip> shots = new List<AudioClip>();
    private readonly List<AudioClip> whales = new List<AudioClip>();
    private AudioSource[] loops;
    private float[] loopShare;
    private AudioSource shotSource;
    private float level, levelTarget;
    private float nextShot, nextWhale;

    // Domain reload is off in this project, so reset the statics and re-subscribe each Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("Ambient Sounds");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AmbientSounds>();
        }
        instance.SetScene(scene.name);
    }

    void Awake()
    {
        List<AudioClip> loopClips = new List<AudioClip>();
        List<float> shares = new List<float>();
        foreach (AudioClip c in Resources.LoadAll<AudioClip>("Ambient"))
        {
            if (c.name.StartsWith("loop_"))
            {
                loopClips.Add(c);
                shares.Add(c.name.Contains("rumble") ? rumbleShare : bubblesShare);
            }
            else if (c.name.StartsWith("reefloop_"))
            {
                loopClips.Add(c);
                shares.Add(-reefOverlayShare);   // negative = Reef only (see Update)
            }
            else if (c.name.StartsWith("whale_")) whales.Add(c);
            else if (c.name.StartsWith("shot_")) shots.Add(c);
            else if (c.name.StartsWith("deep_")) deeps.Add(c);
        }
        foreach (string call in new[] { "whale_high", "whale_low" })   // the newer calls join the rare ones
        {
            AudioClip c = Resources.Load<AudioClip>("SFX/" + call);
            if (c != null) whales.Add(c);
        }
        loops = new AudioSource[loopClips.Count];
        loopShare = shares.ToArray();
        for (int i = 0; i < loops.Length; i++)
        {
            loops[i] = gameObject.AddComponent<AudioSource>();
            loops[i].clip = loopClips[i];
            loops[i].loop = true;
            loops[i].playOnAwake = false;
            loops[i].volume = 0f;
        }
        shotSource = gameObject.AddComponent<AudioSource>();
        shotSource.playOnAwake = false;
        deepSource = gameObject.AddComponent<AudioSource>();
        deepSource.playOnAwake = false;
        nextShot = Time.unscaledTime + Random.Range(shotEvery.x, shotEvery.y) * 0.5f;
        nextWhale = Time.unscaledTime + Random.Range(whaleEvery.x, whaleEvery.y);
    }

    void SetScene(string sceneName)
    {
        inReef = sceneName == SceneFlow.Game;
        // The Whale and Oceanus scenes call their own whales.
        randomCalls = sceneName != SceneFlow.Whale && sceneName != SceneFlow.Oceanus;
        if (sceneName == SceneFlow.Intro) levelTarget = 0f;            // the cutscene has its own sound
        else if (sceneName == SceneFlow.Chase) levelTarget = chaseLevel;
        else if (SceneFlow.IsMainMenu(sceneName)) levelTarget = menuLevel;
        else levelTarget = reefLevel;
    }

    void Update()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null || loops == null) return;

        // Follow the Options volume (routed through the same mixer group as sound effects).
        foreach (AudioSource s in loops) s.outputAudioMixerGroup = am.SfxGroup;
        shotSource.outputAudioMixerGroup = am.SfxGroup;

        level = Mathf.MoveTowards(level, levelTarget, Time.unscaledDeltaTime / Mathf.Max(0.1f, fadeSeconds));
        float baseVol = am.SfxBaseVolume * level * loopVolume;
        for (int i = 0; i < loops.Length; i++)
        {
            float share = loopShare[i] >= 0f ? loopShare[i] : (inReef ? -loopShare[i] : 0f);   // Reef-only layers
            loops[i].volume = baseVol * share;
            if (level > 0f && !loops[i].isPlaying)
            {
                loops[i].time = Random.value * loops[i].clip.length;   // different start each time
                loops[i].Play();
            }
            else if (level <= 0f && loops[i].isPlaying) loops[i].Pause();
        }

        if (level < 0.3f) return;
        UpdateDeep(am);
        float now = Time.unscaledTime;
        if (now >= nextShot && shots.Count > 0)
        {
            nextShot = now + Random.Range(shotEvery.x, shotEvery.y);
            PlayOne(shots[Random.Range(0, shots.Count)], Random.Range(shotVolume.x, shotVolume.y), 0.08f);
        }
        if (now >= nextWhale && whales.Count > 0)
        {
            nextWhale = now + Random.Range(whaleEvery.x, whaleEvery.y);
            AudioClip call = whales[Random.Range(0, whales.Count)];
            // The newer calls are recorded louder; they go through the whale's single voice.
            if (randomCalls && !WhaleCry.Playing)
            {
                if (call.name == "whale_high" || call.name == "whale_low")
                    WhaleCry.Play(call.name, whaleVolume * levelTarget, Random.Range(-0.8f, 0.8f), true);
                else PlayOne(call, whaleVolume, 0.04f);
            }
        }
    }

    // The underwater rumble: a few seconds after the fish goes deep, then every so often while it stays.
    void UpdateDeep(AudioManager am)
    {
        deepSource.outputAudioMixerGroup = am.SfxGroup;
        if (!inReef || deeps.Count == 0 || Time.timeScale <= 0f) return;
        if (diver == null)
        {
            if (Time.unscaledTime < diverSearch) return;
            diverSearch = Time.unscaledTime + 1f;
            diver = FindAnyObjectByType<PlayerMovement>();
            if (diver == null) return;
        }
        float surface = WaterSurface.Active != null ? WaterSurface.Active.restY : 3.15f;
        bool deep = !diver.IsDead && diver.transform.position.y < surface - deepBelow;
        if (!deep) { deepWait = Mathf.Max(deepWait, 3f); return; }
        deepWait -= Time.deltaTime;
        if (deepWait > 0f) return;
        deepWait = Random.Range(deepEvery.x, deepEvery.y);
        deepSource.PlayOneShot(deeps[Random.Range(0, deeps.Count)], deepVolume * am.SfxBaseVolume * levelTarget);
    }

    void PlayOne(AudioClip clip, float volume, float pitchJitter)
    {
        AudioManager am = AudioManager.Instance;
        shotSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        shotSource.panStereo = Random.Range(-0.8f, 0.8f);
        shotSource.PlayOneShot(clip, volume * am.SfxBaseVolume * levelTarget);
    }
}
