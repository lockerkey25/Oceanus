using UnityEngine;
using UnityEngine.Audio;

// One persistent audio hub for the whole game. It survives scene loads, routes music
// and sound effects through an AudioMixer, and remembers the player's volume and
// on/off choices in PlayerPrefs (same approach SceneFlow uses for the intro flag).
//
// Nothing in the scenes needs its own AudioSource: call the static helpers from code,
//   AudioManager.PlayDash();      AudioManager.PlayDied();
//   AudioManager.PlayHover();     AudioManager.PlaySelect();
//   AudioManager.PlayAmbience();  // loops the underwater track, ignores repeat calls
// and drive the Options menu through MusicEnabled / SfxEnabled / MusicVolume / SfxVolume.
//
// The AudioManager prefab (with clips and the mixer assigned) and the mixer asset are
// created by "Oceanus > Scene Setup (already done) > Set Up Audio". That setup also drops the prefab into the
// MainMenu and game scenes so it exists from the first frame.
[DisallowMultipleComponent]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Mixer")]
    [Tooltip("Mixer with exposed parameters 'MusicVolume' and 'SfxVolume' (in dB). " +
             "Created by Oceanus > Scene Setup (already done) > Set Up Audio.")]
    public AudioMixer mixer;
    public AudioMixerGroup musicGroup;
    public AudioMixerGroup sfxGroup;

    [Header("Music")]
    public AudioClip underwaterAmbience;

    [Header("Sound Effects")]
    public AudioClip dash;
    public AudioClip died;
    public AudioClip hover;
    public AudioClip select;

    [Header("Defaults")]
    [Range(0f, 1f)] public float defaultMusicVolume = 0.8f;
    [Range(0f, 1f)] public float defaultSfxVolume = 1f;

    [Tooltip("How many sound effects can overlap at once.")]
    public int sfxVoices = 6;

    // The exposed mixer parameter names. Must match what Oceanus > Scene Setup (already done) > Set Up Audio exposes.
    public const string MusicParam = "MusicVolume";
    public const string SfxParam = "SfxVolume";

    // PlayerPrefs keys.
    const string MusicVolKey = "Oceanus.Audio.MusicVolume";
    const string SfxVolKey = "Oceanus.Audio.SfxVolume";
    const string MusicOnKey = "Oceanus.Audio.MusicEnabled";
    const string SfxOnKey = "Oceanus.Audio.SfxEnabled";

    // Below this slider value we treat the channel as fully off (-80 dB = silent).
    const float MinVolume = 0.0001f;

    private LoopingSource musicSource;     // one track at a time, looped without an audible seam
    private AudioSource[] sfxSources;
    private int nextVoice;

    private float musicVolume;
    private float sfxVolume;
    private bool musicEnabled;
    private bool sfxEnabled;

    // Any scene can be started on its own in the editor (e.g. Oceanus > Play > Bird Stage, or the Intro);
    // scenes without the AudioManager prefab used to have no sound at all. Make sure one exists before
    // the first scene loads; a copy inside the scene then removes itself (see Awake).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject prefab = Resources.Load<GameObject>("AudioManager");
        if (prefab == null) { Debug.LogWarning("AudioManager: Resources/AudioManager.prefab is missing, so there is no sound."); return; }
        GameObject go = Instantiate(prefab);
        go.name = "AudioManager";
    }

    void Awake()
    {
        // Classic persistent singleton: the first one lives forever, later copies
        // (e.g. when a scene that also contains the prefab loads) delete themselves.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null);          // DontDestroyOnLoad needs a root object
        DontDestroyOnLoad(gameObject);

        BuildSources();
        LoadSettings();
        ApplyToMixer();
        Preload();
    }

    void BuildSources()
    {
        // One looping source for music (see LoopingSource: loop points are in Resources/AudioLoops.txt).
        musicSource = LoopingSource.Create("Music", transform, musicGroup);

        // A small pool of one-shot sources so overlapping effects don't cut each other off.
        int voices = Mathf.Max(10, sfxVoices);   // at least 10: combo dings, hits and dashes overlap
        sfxSources = new AudioSource[voices];
        for (int i = 0; i < voices; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.loop = false;
            s.playOnAwake = false;
            s.outputAudioMixerGroup = sfxGroup;
            sfxSources[i] = s;
        }
    }

    // --------------------------------------------------------------- settings

    void LoadSettings()
    {
        musicVolume = PlayerPrefs.GetFloat(MusicVolKey, defaultMusicVolume);
        sfxVolume = PlayerPrefs.GetFloat(SfxVolKey, defaultSfxVolume);
        musicEnabled = PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
        sfxEnabled = PlayerPrefs.GetInt(SfxOnKey, 1) == 1;
    }

    void SaveSettings()
    {
        PlayerPrefs.SetFloat(MusicVolKey, musicVolume);
        PlayerPrefs.SetFloat(SfxVolKey, sfxVolume);
        PlayerPrefs.SetInt(MusicOnKey, musicEnabled ? 1 : 0);
        PlayerPrefs.SetInt(SfxOnKey, sfxEnabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    // Pushes the current volumes (or silence, when disabled) to the mixer. If no mixer
    // is assigned, falls back to setting the AudioSource volumes directly, so audio and
    // the Options menu still work without one.
    void ApplyToMixer()
    {
        float music = musicEnabled ? musicVolume : 0f;
        float sfx = sfxEnabled ? sfxVolume : 0f;

        if (mixer != null)
        {
            SetMixer(MusicParam, music);
            SetMixer(SfxParam, sfx);
        }
        else
        {
            if (musicSource != null) musicSource.volume = music;
            if (sfxSources != null)
                foreach (AudioSource s in sfxSources)
                    if (s != null) s.volume = sfx;
        }
    }

    // Converts a 0..1 slider value to decibels. Perceived loudness is logarithmic, so a
    // linear slider feels wrong; 20*log10 maps it the way ears expect, and anything at or
    // below MinVolume becomes -80 dB, which Unity treats as fully silent.
    void SetMixer(string param, float linear)
    {
        if (mixer == null) return;
        float dB = linear <= MinVolume ? -80f : Mathf.Log10(Mathf.Clamp01(linear)) * 20f;
        mixer.SetFloat(param, dB);
    }

    // --------------------------------------------------------------- public settings API

    public float MusicVolume
    {
        get => musicVolume;
        set { musicVolume = Mathf.Clamp01(value); ApplyToMixer(); SaveSettings(); }
    }

    public float SfxVolume
    {
        get => sfxVolume;
        set { sfxVolume = Mathf.Clamp01(value); ApplyToMixer(); SaveSettings(); }
    }

    public bool MusicEnabled
    {
        get => musicEnabled;
        set { musicEnabled = value; ApplyToMixer(); SaveSettings(); }
    }

    public bool SfxEnabled
    {
        get => sfxEnabled;
        set { sfxEnabled = value; ApplyToMixer(); SaveSettings(); }
    }

    // --------------------------------------------------------------- playback

    // Starts (or keeps) the given looping track. Calling it again with the same clip
    // does nothing, so moving from the menu to the game doesn't restart the ambience.
    public void PlayMusic(AudioClip clip)
    {
        if (MusicLocked) return;
        if (clip == null || musicSource == null) return;
        if (musicFade != null)   // a fade must not keep running over a new track
        {
            StopCoroutine(musicFade);
            musicFade = null;
            musicSource.volume = BaseMusicVolume;
        }
        if (musicSource.isPlaying && musicSource.clip == clip) return;

        musicSource.clip = clip;
        musicSource.volume = BaseMusicVolume;
        musicSource.Play();
    }

    // While true, PlayMusic / PlayAmbience are ignored. The title card uses this so the
    // Reef's own MusicStarter can't cut the theme off. FadeMusicTo still works.
    public static bool MusicLocked;
    private Coroutine musicFade;
    // The Options slider only: how loud each track is by itself is "gain=" in Resources/AudioLoops.txt.
    private float BaseMusicVolume => mixer != null ? 1f : (musicEnabled ? musicVolume : 0f);
    // Fades the current music out, then the given track in (looping). Ignores MusicLocked.
    public static void FadeMusicTo(AudioClip clip, float outSeconds, float inSeconds)
    {
        if (Instance == null || clip == null || Instance.musicSource == null) return;
        if (Instance.musicFade != null) Instance.StopCoroutine(Instance.musicFade);
        Instance.musicFade = Instance.StartCoroutine(Instance.FadeMusicRoutine(clip, outSeconds, inSeconds));
    }
    // Like FadeMusicTo, but does nothing if that track is already playing (no dip on reloads).
    public static void EnsureMusic(AudioClip clip, float outSeconds, float inSeconds)
    {
        if (Instance == null || clip == null || Instance.musicSource == null) return;
        if (Instance.musicSource.isPlaying && Instance.musicSource.clip == clip) return;
        FadeMusicTo(clip, outSeconds, inSeconds);
    }
    public static void FadeToAmbience(float outSeconds, float inSeconds)
    {
        if (Instance != null) FadeMusicTo(Instance.underwaterAmbience, outSeconds, inSeconds);
    }
    // Shark chase music (Resources/Music/chase_theme.mp3). Preload it early so starting it is instant.
    // What a sound-effect AudioSource volume of 1 should be right now. 1 with a mixer (the mixer
    // applies the Options slider), otherwise the slider value itself.
    public float SfxBaseVolume => mixer != null ? 1f : (sfxEnabled ? sfxVolume : 0f);
    public AudioMixerGroup SfxGroup => sfxGroup;
    public static AudioClip ChaseTheme => Resources.Load<AudioClip>("Music/chase_theme");
    public static void PreloadChaseTheme()
    {
        AudioClip c = ChaseTheme;
        if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
    }
    // Starts the chase music right now, no fade, replacing whatever is playing.
    public static void PlayChaseMusic()
    {
        if (Instance == null || Instance.musicSource == null) return;
        AudioClip c = ChaseTheme;
        if (c == null) return;
        if (Instance.musicFade != null) { Instance.StopCoroutine(Instance.musicFade); Instance.musicFade = null; }
        Instance.musicSource.clip = c;
        Instance.musicSource.volume = Instance.BaseMusicVolume;
        Instance.musicSource.Play();
    }
    // Fades the music out and stops it. With thenAmbience, the reef ambience fades in afterwards.
    public static void FadeOutMusic(float seconds, bool thenAmbience)
    {
        if (Instance == null || Instance.musicSource == null) return;
        if (thenAmbience && Instance.underwaterAmbience != null) { FadeMusicTo(Instance.underwaterAmbience, seconds, 1.5f); return; }
        if (Instance.musicFade != null) Instance.StopCoroutine(Instance.musicFade);
        Instance.musicFade = Instance.StartCoroutine(Instance.FadeOutRoutine(seconds));
    }
    System.Collections.IEnumerator FadeOutRoutine(float seconds)
    {
        float from = musicSource.volume;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            // Ease-out curve so the tail dies away smoothly instead of dropping linearly.
            float k = t / seconds;
            musicSource.volume = Mathf.Lerp(from, 0f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        musicSource.Stop();
        musicSource.volume = BaseMusicVolume;
        musicFade = null;
    }
    // A track in Resources/Music, by file name.
    public static AudioClip Track(string name) => Resources.Load<AudioClip>("Music/" + name);

    // The Oceanus dive: the music sinks with you, a little lower and slower, and muffled by the water.
    // 0 = as written, 1 = the bottom. Cleared by itself when the track changes.
    public static void SetMusicDepth(float depth)
    {
        if (Instance == null || Instance.musicSource == null) return;
        float d = Mathf.Clamp01(depth);
        Instance.musicSource.pitch = Mathf.Lerp(1f, DeepPitch, d);
        Instance.musicSource.Muffle(d <= 0f ? 22000f : Mathf.Exp(Mathf.Lerp(Mathf.Log(14000f), Mathf.Log(DeepCutoff), d)));
    }
    // (DeepCutoff was 1100 Hz: by the bottom of the dive the music was muffled to a rumble and sounded like it
    // had faded out before Oceanus appeared. At 2600 Hz it is clearly underwater but still there.)
    public static float DeepPitch = 0.93f, DeepCutoff = 2600f;

    // Turns the music down for a moment (a whale calling). 1 = normal; eases there.
    private float duckTarget = 1f;
    private int duckFrame = -1;
    public void DuckMusic(float to) { duckTarget = to; duckFrame = Time.frameCount; }
    private float ducked = 1f;
    void Update()
    {
        if (musicSource == null) return;
        if (Time.frameCount - duckFrame > 2) duckTarget = 1f;
        ducked = Mathf.MoveTowards(ducked, duckTarget, Time.unscaledDeltaTime * 1.2f);
        float spoiled = UpdateOilMusic();
        musicSource.duck = ducked * (1f - spoiled);
    }

    // The bird stage's end: the music goes bad as the oil takes the sea. A distorted copy of the track playing
    // (Resources/Music/<name>_oiled) is blended over it, in step with it, and both start to waver and sag in pitch.
    // Ask every frame with 0..1; it clears by itself when the asking stops or the track changes. A track with no
    // such copy is left alone. (A made copy, because web builds can't filter sound.)
    private LoopingSource oiledSource;
    private AudioClip oiledOf, oiledClip;
    private float oilWant, oilNow;
    private int oilFrame = -1;
    private bool oilBent;                 // the pitch was moved here, so it is put back here
    private bool oiledLooked;             // the copy has been looked for (once per track)
    public void OilMusic(float amount) { oilWant = Mathf.Clamp01(amount); oilFrame = Time.frameCount; }

    // Returns how much of the clean track to take away.
    float UpdateOilMusic()
    {
        if (Time.frameCount - oilFrame > 2) oilWant = 0f;
        if (musicSource.clip != oiledOf) { StopOilMusic(); oiledOf = musicSource.clip; oiledClip = null; oiledLooked = false; }
        if (oiledOf == null || !musicSource.isPlaying || (oilWant <= 0f && oilNow <= 0f)) { StopOilMusic(); return 0f; }
        if (!oiledLooked) { oiledClip = Track(oiledOf.name + "_oiled"); oiledLooked = true; }
        if (oiledClip == null) return 0f;
        if ((oiledSource == null || !oiledSource.isPlaying) && musicSource.atSeam) return 0f;   // start it a moment later

        oilNow = Mathf.MoveTowards(oilNow, oilWant, Time.unscaledDeltaTime * 0.5f);
        if (oiledSource == null) oiledSource = LoopingSource.Create("Music Oiled", transform, musicGroup);
        if (!oiledSource.isPlaying)
        {
            oiledSource.clip = oiledClip;
            oiledSource.time = musicSource.time + 0.05f;      // Play starts 0.05 s from now: the clean one will be there
            oiledSource.volume = 0f;
            oiledSource.Play();
        }
        float waver = (Mathf.PerlinNoise(Time.unscaledTime * 2.5f, 0.3f) - 0.5f) * 2f;
        float pitch = 1f - 0.04f * oilNow + 0.035f * oilNow * oilNow * waver;
        musicSource.pitch = pitch;
        oiledSource.pitch = pitch;
        oilBent = true;
        float mix = 0.9f * Mathf.SmoothStep(0f, 1f, oilNow);   // a thread of the clean tune stays under it
        oiledSource.volume = musicSource.volume * ducked * mix;
        return mix;
    }

    void StopOilMusic()
    {
        oilNow = 0f;
        if (oiledSource != null) oiledSource.Stop();
        if (oilBent) { oilBent = false; musicSource.pitch = 1f; }
    }

    // The theme used for the title card (same track as the main menu for now).
    public static AudioClip TitleTheme => Resources.Load<AudioClip>("Music/menu_theme");
    System.Collections.IEnumerator FadeMusicRoutine(AudioClip clip, float outSeconds, float inSeconds)
    {
        float from = musicSource.isPlaying ? musicSource.volume : 0f;
        for (float t = 0f; t < outSeconds; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(from, 0f, t / outSeconds);
            yield return null;
        }
        musicSource.volume = 0f;
        if (!musicSource.isPlaying || musicSource.clip != clip)
        {
            musicSource.clip = clip;
            musicSource.Play();
        }
        for (float t = 0f; t < inSeconds; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(0f, BaseMusicVolume, t / inSeconds);
            yield return null;
        }
        musicSource.volume = BaseMusicVolume;
        musicFade = null;
    }
    public void StopMusic()
    {
        if (musicSource != null) musicSource.Stop();
    }

    // Plays a one-shot through the next free voice in the pool (round-robin).
    public void PlaySfx(AudioClip clip, float volumeScale = 1f, float pitch = 1f)
    {
        if (clip == null || sfxSources == null || sfxSources.Length == 0) return;

        // Prefer a source that's idle; otherwise reuse the oldest in rotation.
        AudioSource source = null;
        for (int i = 0; i < sfxSources.Length; i++)
        {
            int idx = (nextVoice + i) % sfxSources.Length;
            if (!sfxSources[idx].isPlaying) { source = sfxSources[idx]; nextVoice = (idx + 1) % sfxSources.Length; break; }
        }
        if (source == null) { source = sfxSources[nextVoice]; nextVoice = (nextVoice + 1) % sfxSources.Length; }

        source.pitch = pitch;
        source.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    // --------------------------------------------------------------- static convenience

    // These no-op safely if there's no AudioManager yet, so callers never need null checks.
    public static void PlayAmbience()
    {
        if (Instance != null) Instance.PlayMusic(Instance.underwaterAmbience);
    }

    // Dash uses SFX/dash.wav (a quick splash); falls back to the old dash clip if it's gone.
    public static void PlayDash()
    {
        if (Instance == null) return;
        if (!Sfx("dash", 1f, 0.1f)) Instance.PlaySfx(Instance.dash);   // (the file itself was also made louder)
    }

    // The player fish's dash (Reef and shark chase): SFX/fish_dash.wav, an underwater whoosh with bubbles
    // (made by Tools/make_fish_dash.py). Played at full volume so the feedback is clear. Falls back to PlayDash.
    static int lastDashPick;
    static readonly string[] DashSounds = { "fish_dash_2", "fish_dash_3", "fish_dash_4" };
    public static void PlayFishDash()
    {
        if (Instance == null) return;
        // Underwater whooshes, never the same one twice in a row: 2 and 3 from the ocean pack
        // (Tools/import_ocean_sfx.py), 4 the user's own (a swift water whoosh, trimmed and made louder).
        int pick = Random.Range(0, DashSounds.Length);
        if (pick == lastDashPick) pick = (pick + 1) % DashSounds.Length;
        lastDashPick = pick;
        if (Sfx(DashSounds[pick], 1f, 0.05f, 0.04f)) return;
        if (!Sfx("fish_dash", 1f, 0.07f, 0.04f)) PlayDash();
    }

    public static void PlayDied()
    {
        if (Instance != null) Instance.PlaySfx(Instance.died);
    }

    // The pixel menu blips are recorded far hotter than the rest, so they are turned down here (the files and the
    // Options slider are left alone). MenuBlip: hover/select_menu.mp3; UiBlip: SFX/ui_hover and ui_select.
    const float MenuBlip = 0.4f, UiBlip = 0.6f;

    public static void PlayHover()
    {
        if (Instance != null) Instance.PlaySfx(Instance.hover, MenuBlip);
    }

    public static void PlaySelect()
    {
        if (Instance != null) Instance.PlaySfx(Instance.select, MenuBlip);
    }

    // Load every sound effect's audio up front. Without this, the first play of a clip
    // only starts loading it and makes no sound (why the menu hover was silent at first).
    void Preload()
    {
        foreach (AudioClip c in new[] { dash, died, hover, select })
            if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        foreach (AudioClip c in Resources.LoadAll<AudioClip>("SFX"))
        {
            bank[c.name] = c;
            if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }
    }

    // --------------------------------------------------------------- music

    // Main menu only: Assets/Resources/Music/menu_theme.mp3 on loop. Every other scene
    // switches back to the underwater ambience (MusicStarter / intro).
    private AudioClip menuTheme;
    public static void PlayMenuMusic()
    {
        if (Instance == null) return;
        if (Instance.menuTheme == null) Instance.menuTheme = Resources.Load<AudioClip>("Music/menu_theme");
        if (Instance.menuTheme != null) Instance.PlayMusic(Instance.menuTheme);
        else PlayAmbience();
    }

    // --------------------------------------------------------------- sound bank

    // Extra sound effects live in Assets/Resources/SFX and are loaded by file name, so
    // adding one is just dropping a .wav in that folder and calling Sfx("its_name").
    //   name        : file name without .wav
    //   volume      : 0..1
    //   pitchJitter : random pitch change, e.g. 0.08 = +-8% (stops repeats sounding robotic)
    //   minGap      : seconds before the same sound can play again (stops stacking)
    // Returns false if the file isn't there.
    static readonly System.Collections.Generic.Dictionary<string, AudioClip> bank =
        new System.Collections.Generic.Dictionary<string, AudioClip>();
    static readonly System.Collections.Generic.Dictionary<string, float> lastPlayed =
        new System.Collections.Generic.Dictionary<string, float>();

    // Domain reload is off in this project, so statics survive pressing Stop. Clear them
    // on every Play, or "last played" times from the previous session block sounds.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        bank.Clear();
        lastPlayed.Clear();
        MusicLocked = false;
        Instance = null;
    }

    public static bool Sfx(string name, float volume = 1f, float pitchJitter = 0.06f, float minGap = 0.05f)
    {
        if (Instance == null || string.IsNullOrEmpty(name)) return false;
        if (!bank.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>("SFX/" + name);
            bank[name] = clip;  // cache misses too
        }
        if (clip == null) return false;

        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(name, out float last) && now >= last && now - last < minGap) return true;
        lastPlayed[name] = now;
        if (name == "ui_hover" || name == "ui_select") volume *= UiBlip;

        float pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        Instance.PlaySfx(clip, volume, pitch);
        return true;
    }

    // Like Sfx, but at an exact pitch (1 = as recorded). Combos use it to step up a scale with each hit.
    public static bool SfxPitched(string name, float volume, float pitch, float minGap = 0.02f)
    {
        if (Instance == null || string.IsNullOrEmpty(name)) return false;
        if (!bank.TryGetValue(name, out AudioClip clip))
        {
            clip = Resources.Load<AudioClip>("SFX/" + name);
            bank[name] = clip;
        }
        if (clip == null) return false;
        float now = Time.unscaledTime;
        string key = name + "@pitched";
        if (lastPlayed.TryGetValue(key, out float last) && now >= last && now - last < minGap) return true;
        lastPlayed[key] = now;
        Instance.PlaySfx(clip, volume, Mathf.Clamp(pitch, 0.3f, 3f));
        return true;
    }

    // Like Sfx, but only if something at these bounds is on screen (inside the main camera's view, plus a
    // small margin), so sounds from far-off parts of the map (corals breaking elsewhere) aren't heard.
    public static bool SfxIfVisible(string name, Bounds where, float volume = 1f, float pitchJitter = 0.06f, float minGap = 0.05f, float margin = 0.3f)
    {
        if (!IsOnScreen(where, margin)) return false;
        return Sfx(name, volume, pitchJitter, minGap);
    }

    public static bool IsOnScreen(Bounds where, float margin = 0.3f)
    {
        Camera cam = Camera.main;
        if (cam == null) return true;   // no camera to judge by: play it
        float h = cam.orthographic ? cam.orthographicSize : Mathf.Abs(cam.transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        return where.max.x >= c.x - w - margin && where.min.x <= c.x + w + margin &&
               where.max.y >= c.y - h - margin && where.min.y <= c.y + h + margin;
    }

    // Plays one of several sounds at random (e.g. two eating sounds for variety).
    public static void SfxRandom(float volume, params string[] names)
    {
        if (names == null || names.Length == 0) return;
        Sfx(names[Random.Range(0, names.Length)], volume);
    }
}
