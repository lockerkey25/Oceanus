using UnityEngine;

// The background noise of ships: engines and a hull working through the sea, each looping with a muffled take
// beside it for under the water (SFX/ship_engine, ship_sea, ship_big and their _under versions; made beforehand, as web builds
// can't filter sound). Whoever owns it sets `level`; it eases there and follows the Options sound volume.
public class ShipAmbience : MonoBehaviour
{
    const float EngineVolume = 0.5f, SeaVolume = 0.35f, BigVolume = 0.8f, Engine2Volume = 0.55f;      // BigVolume: the big stationary ship laid over them, the loudest layer

    [System.NonSerialized] public float level;                 // 0 silent, 1 right beside a big ship
    [System.NonSerialized] public float gain = 1f;             // above 1: it is made louder (a talk right beside the ship); eases there
    float gainShown = 1f;
    System.Func<Transform> listener;
    AudioSource engine, engineUnder, sea, seaUnder, big, bigUnder, engine2, engine2Under;
    float shown, wet;
    bool begun;

    public static ShipAmbience Create(Transform owner, System.Func<Transform> listener)
    {
        ShipAmbience a = new GameObject("Ship Ambience").AddComponent<ShipAmbience>();
        a.transform.SetParent(owner, false);
        a.listener = listener;
        a.wet = a.Wet();
        return a;
    }

    AudioSource Voice(string name)
    {
        AudioClip clip = Resources.Load<AudioClip>("SFX/" + name);
        if (clip == null) return null;
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
        return s;
    }

    void Begin()
    {
        begun = true;
        engine = Voice("ship_engine");
        engineUnder = Voice("ship_engine_under");
        sea = Voice("ship_sea");
        seaUnder = Voice("ship_sea_under");
        engine2 = Voice("ship_engine2");                 // a second engine recording, laid over the first
        engine2Under = Voice("ship_engine2_under");
        big = Voice("ship_big");
        bigUnder = Voice("ship_big_under");
        double at = AudioSettings.dspTime + 0.05;              // each pair in step, so they blend
        foreach (AudioSource s in new[] { engine, engineUnder, sea, seaUnder, big, bigUnder, engine2, engine2Under })
            if (s != null) s.PlayScheduled(at);
    }

    // 0 in the air, 1 under the water.
    float Wet()
    {
        Transform ears = listener != null ? listener() : null;
        WaterSurface water = WaterSurface.Active;
        if (ears == null || water == null) return wet;
        return Mathf.InverseLerp(0.35f, -0.65f, ears.position.y - water.restY);
    }

    void Update()
    {
        if (AudioManager.Instance == null) return;
        float dt = Time.unscaledDeltaTime;
        // Made louder (gain above 1: a talk held right beside the ship) it is also never quieter than nearly full.
        float want = gain > 1f ? Mathf.Max(Mathf.Clamp01(level), 0.9f) : Mathf.Clamp01(level);
        shown = Mathf.MoveTowards(shown, want, dt * (gain > 1f ? 1.2f : 0.5f));
        if (!begun && shown > 0f) Begin();
        if (!begun) return;
        wet = Mathf.MoveTowards(wet, Wet(), dt * 4f);
        gainShown = Mathf.MoveTowards(gainShown, gain, dt * 1.2f);
        float v = shown * gainShown * AudioManager.Instance.SfxBaseVolume;
        float dry = Mathf.Sqrt(1f - wet), drowned = Mathf.Sqrt(wet);
        if (engine != null) engine.volume = Mathf.Clamp01(EngineVolume * v * dry);
        if (engineUnder != null) engineUnder.volume = Mathf.Clamp01(EngineVolume * v * drowned);
        if (sea != null) sea.volume = Mathf.Clamp01(SeaVolume * v * dry);
        if (seaUnder != null) seaUnder.volume = Mathf.Clamp01(SeaVolume * v * drowned * 0.7f);
        if (engine2 != null) engine2.volume = Mathf.Clamp01(Engine2Volume * v * dry);
        if (engine2Under != null) engine2Under.volume = Mathf.Clamp01(Engine2Volume * v * drowned);
        if (big != null) big.volume = Mathf.Clamp01(BigVolume * v * dry);
        if (bigUnder != null) bigUnder.volume = Mathf.Clamp01(BigVolume * v * drowned);
    }
}
