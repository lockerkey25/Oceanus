using System.Collections;
using UnityEngine;

// The sound of going down (OceanusDescent), over the usual underwater ambience and under the music:
//   - the weight of the water, a low drone that grows with depth;
//   - water streaming past, louder the faster you sink, with bubbles when you swim down hard;
//   - lower down, the pressure groaning now and then, and one far-off whale call.
// The music itself sinks too (AudioManager.SetMusicDepth). Sounds: Resources/Ambient/dive_*.
public class DiveAmbience : MonoBehaviour
{
    public float pressureVolume = 0.8f, rushVolume = 0.5f, bubbleVolume = 0.3f, groanVolume = 0.55f;

    LoopingSource pressure, rush;
    AudioSource once;
    AudioClip[] bubbles, groans;
    float depth, speed, heardSpeed, level, target = 1f, fadeSeconds = 2f;
    float nextBubble, nextGroan;
    bool called;

    public static DiveAmbience Create()
    {
        DiveAmbience d = new GameObject("Dive Ambience").AddComponent<DiveAmbience>();
        d.Build();
        return d;
    }

    void Build()
    {
        pressure = Loop("dive_pressure");
        rush = Loop("dive_rush");
        once = gameObject.AddComponent<AudioSource>();
        once.playOnAwake = false;
        bubbles = new[] { Load("shot_bubbles_1"), Load("shot_bubbles_2"), Load("shot_swirl_1") };
        groans = new[] { Load("dive_groan_0"), Load("dive_groan_1") };
        nextGroan = 1.5f;
    }

    static AudioClip Load(string name) => Resources.Load<AudioClip>("Ambient/" + name);

    LoopingSource Loop(string name)
    {
        AudioClip clip = Load(name);
        if (clip == null) return null;
        LoopingSource l = LoopingSource.Create(name, transform, AudioManager.Instance != null ? AudioManager.Instance.SfxGroup : null);
        l.clip = clip; l.volume = 0f;
        l.Play();
        return l;
    }

    // depth01: how far down. speed01: how fast the water is going by.
    public void Set(float depth01, float speed01)
    {
        depth = Mathf.Clamp01(depth01);
        speed = Mathf.Clamp01(speed01);
    }

    // Dies away and removes itself.
    public void FadeOut(float seconds)
    {
        target = 0f;
        fadeSeconds = Mathf.Max(0.1f, seconds);
    }

    void Update()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return;
        float dt = Time.deltaTime;
        level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / fadeSeconds);
        if (target <= 0f && level <= 0f) { Destroy(gameObject); return; }
        heardSpeed = Mathf.MoveTowards(heardSpeed, speed, dt * 1.5f);
        float v = level * am.SfxBaseVolume;
        if (pressure != null) pressure.volume = v * pressureVolume * Mathf.Lerp(0.1f, 1f, depth);
        if (rush != null)
        {
            rush.volume = v * rushVolume * heardSpeed;
            rush.pitch = Mathf.Lerp(1.15f, 0.75f, depth);       // heavier water lower down
        }
        once.outputAudioMixerGroup = am.SfxGroup;
        if (target <= 0f || dt <= 0f) return;

        nextBubble -= dt;
        if (speed > 0.6f && nextBubble <= 0f)
        {
            nextBubble = Random.Range(0.8f, 1.8f);
            Once(bubbles, v * bubbleVolume * (1f - depth * 0.5f), Mathf.Lerp(1.1f, 0.75f, depth));
        }
        if (depth > 0.4f) nextGroan -= dt;
        if (depth > 0.4f && nextGroan <= 0f)
        {
            nextGroan = Random.Range(4f, 7.5f);
            Once(groans, v * groanVolume * depth, Random.Range(0.85f, 1.05f));
        }
        if (!called && depth > 0.28f)
        {
            called = true;
            WhaleCry.Play("whale_low", 0.35f, -0.5f, true);
        }
    }

    void Once(AudioClip[] from, float volume, float pitch)
    {
        AudioClip clip = from[Random.Range(0, from.Length)];
        if (clip == null) return;
        once.pitch = pitch;
        once.panStereo = Random.Range(-0.7f, 0.7f);
        once.PlayOneShot(clip, volume);
    }
}
