using UnityEngine;

// A ship's horn, heard through the water or through the air. The two takes play in step and are blended by how
// deep whoever is listening is, so it opens up as they break the surface. (Web builds can't filter sound while it
// plays, so the muffled and far-off takes are made beforehand: SFX/ship_horn, ship_horn_under, ship_horn_far.)
public class ShipHorn : MonoBehaviour
{
    AudioSource air, under;
    System.Func<Transform> listener;
    float airVolume, underVolume, wet;
    System.Func<float> gain;                                  // asked as it sounds, so a long blast can swell

    // listener: whose ears (the fish, the bird). far: heard from a long way off when in the air.
    public static void Blow(System.Func<Transform> listener, float airVolume, float underVolume, bool far = false,
                            System.Func<float> gain = null)
    {
        AudioClip a = Resources.Load<AudioClip>(far ? "SFX/ship_horn_far" : "SFX/ship_horn");
        AudioClip u = Resources.Load<AudioClip>("SFX/ship_horn_under");
        if (a == null || u == null || AudioManager.Instance == null) return;
        ShipHorn h = new GameObject("Ship Horn").AddComponent<ShipHorn>();
        h.listener = listener;
        h.gain = gain;
        h.airVolume = airVolume;
        h.underVolume = underVolume;
        h.wet = h.Wet();
        h.air = h.Voice(a);
        h.under = h.Voice(u);
        h.Mix();
        double at = AudioSettings.dspTime + 0.05;              // together to the sample, so they blend
        h.air.PlayScheduled(at);
        h.under.PlayScheduled(at);
        Destroy(h.gameObject, a.length + 0.5f);
    }

    AudioSource Voice(AudioClip clip)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.outputAudioMixerGroup = AudioManager.Instance.SfxGroup;
        return s;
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
        wet = Mathf.MoveTowards(wet, Wet(), Time.unscaledDeltaTime * 5f);
        Mix();
    }

    void Mix()
    {
        float master = AudioManager.Instance != null ? AudioManager.Instance.SfxBaseVolume : 0f;
        if (gain != null) master *= Mathf.Clamp01(gain());
        air.volume = airVolume * master * Mathf.Sqrt(1f - wet);
        under.volume = underVolume * master * Mathf.Sqrt(wet);
    }
}
