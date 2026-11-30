using UnityEngine;

// The whale's calls (Resources/SFX/whale_*). One voice only, so two calls never sound on top of each
// other: a new one fades the last out first, or (an optional, background one) is simply skipped. While a
// call sounds the music steps back a little, and the call itself steps back under a talking voice.
// It carries across scenes.
public class WhaleCry : MonoBehaviour
{
    public static float musicDuck = 0.65f, underSpeech = 0.35f;

    static WhaleCry instance;
    AudioSource source;
    AudioClip next;
    float nextVolume, nextPan, volume, fade = 1f, duck = 1f, speakingUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    static WhaleCry Get()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("Whale Cry");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WhaleCry>();
        instance.source = go.AddComponent<AudioSource>();
        instance.source.playOnAwake = false;
        return instance;
    }

    public static bool Playing => instance != null && (instance.source.isPlaying || instance.next != null);

    // name: the file in Resources/SFX. optional: only if no call is sounding. pan: -1 left, 1 right.
    public static bool Play(string name, float volume = 1f, float pan = 0f, bool optional = false)
    {
        if (optional && Playing) return false;
        AudioClip clip = Resources.Load<AudioClip>("SFX/" + name);
        if (clip == null) return false;
        WhaleCry c = Get();
        c.next = clip; c.nextVolume = volume; c.nextPan = pan;
        return true;
    }

    // Called by the dialogue as each syllable sounds.
    public static void Speaking()
    {
        if (instance != null) instance.speakingUntil = Time.unscaledTime + 0.25f;
    }

    void Update()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return;
        float dt = Time.unscaledDeltaTime;
        if (next != null)
        {
            if (source.isPlaying) fade = Mathf.MoveTowards(fade, 0f, dt / 0.25f);
            if (!source.isPlaying || fade <= 0f)
            {
                source.Stop();
                source.outputAudioMixerGroup = am.SfxGroup;
                source.clip = next; volume = nextVolume; source.panStereo = nextPan;
                next = null; fade = 1f;
                source.volume = volume * am.SfxBaseVolume * duck;
                source.Play();
            }
        }
        duck = Mathf.MoveTowards(duck, Time.unscaledTime < speakingUntil ? underSpeech : 1f, dt / 0.2f);
        source.volume = volume * fade * duck * am.SfxBaseVolume;
        am.DuckMusic(source.isPlaying && fade > 0.5f && volume > 0.4f ? musicDuck : 1f);
    }
}
