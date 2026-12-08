using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// A looping sound whose seam can't be heard. Used like an AudioSource (clip, volume, pitch, Play, Pause,
// Stop). Resources/AudioLoops.txt says, per clip, which stretch repeats: shortly before the end of that
// stretch a second AudioSource starts at its beginning and the two cross-fade, so tracks that fade out or
// trail off into silence still go round without a gap. Clips not listed there loop whole.
public class LoopingSource : MonoBehaviour
{
    struct Loop { public float start, end, fade, from, gain; public bool even; }
    static Dictionary<string, Loop> table;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => table = null;   // re-read the file every Play (domain reload is off)

    const double Ahead = 0.35;                    // seconds before the seam that the second voice is lined up

    readonly AudioSource[] voices = new AudioSource[2];
    AudioClip song;
    Loop loop;
    bool looped, playing, paused;
    int heard;                                    // which voice is the one playing
    double position, lastDsp, seam = -1;          // clip seconds; audio clock; when the other voice starts
    float level = 1f, speed = 1f, cutoff = 22000f, startAt;
    float trim = 1f;                              // the clip's own loudness, from the table
    [System.NonSerialized] public float duck = 1f;   // turns it down for a moment, over `volume`

    public static LoopingSource Create(string name, Transform parent, AudioMixerGroup group)
    {
        LoopingSource l = new GameObject(name).AddComponent<LoopingSource>();
        l.transform.SetParent(parent, false);
        for (int i = 0; i < 2; i++)
        {
            // Each voice on its own object, so a filter on it is its alone.
            var go = new GameObject("Voice " + (i + 1));
            go.transform.SetParent(l.transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = group;
            l.voices[i] = s;
        }
        return l;
    }

    public AudioClip clip
    {
        get => song;
        set
        {
            if (value == song) return;
            Stop();
            song = value;
            speed = 1f; startAt = 0f; Muffle(22000f);        // a new track starts as written
        }
    }

    public float volume { get => level; set { level = value; Apply(); } }

    public float pitch
    {
        get => speed;
        set { speed = Mathf.Max(0.05f, value); foreach (AudioSource s in voices) s.pitch = speed; }
    }

    public bool isPlaying => playing && !paused;

    // Going round right now (or about to): a copy started in step with it at this moment would not stay in step.
    public bool atSeam => playing && looped && (seam >= 0 || (loop.end - loop.fade - position) / speed < Ahead + 0.1);

    // Where the next Play starts, in seconds.
    public float time { get => (float)position; set => startAt = value; }

    public AudioMixerGroup outputAudioMixerGroup
    {
        set { foreach (AudioSource s in voices) s.outputAudioMixerGroup = value; }
    }

    public void Play()
    {
        if (song == null) return;
        if (playing && paused) { UnPause(); return; }
        Silence();
        bool listed = Table().TryGetValue(song.name, out loop);
        looped = listed && loop.end <= song.length + 0.1f;
        trim = listed ? loop.gain : 1f;
        heard = 0;
        AudioSource a = voices[0];
        a.clip = song; a.loop = !looped; a.pitch = speed;
        float begin = startAt > 0f || !looped ? startAt : loop.from;      // a silent opening can be skipped
        position = Mathf.Clamp(begin, 0f, Mathf.Max(0f, song.length - 0.1f));
        a.time = (float)position;
        lastDsp = AudioSettings.dspTime + 0.05;
        playing = true; paused = false;
        Apply();
        a.PlayScheduled(lastDsp);
    }

    public void Pause()
    {
        if (!playing || paused) return;
        if (seam >= 0) { if (AudioSettings.dspTime >= seam) Swap(); else CancelSeam(); }
        paused = true;
        voices[heard].Pause();
    }

    public void UnPause()
    {
        if (!playing || !paused) return;
        paused = false;
        lastDsp = AudioSettings.dspTime;
        voices[heard].UnPause();
    }

    public void Stop()
    {
        playing = paused = false;
        Silence();
        position = 0;
    }

    void Silence()
    {
        seam = -1;
        foreach (AudioSource s in voices) if (s != null) s.Stop();
    }

    // Lowers the high end (22000 = untouched). Web builds can't filter sound, so there it does nothing.
    public void Muffle(float hertz)
    {
        cutoff = hertz;
#if !UNITY_WEBGL || UNITY_EDITOR
        foreach (AudioSource s in voices)
        {
            if (s == null) continue;
            AudioLowPassFilter f = s.GetComponent<AudioLowPassFilter>();
            if (f == null)
            {
                if (cutoff >= 21000f) continue;
                f = s.gameObject.AddComponent<AudioLowPassFilter>();
            }
            f.cutoffFrequency = cutoff;
            f.enabled = cutoff < 21000f;
        }
#endif
    }

    void Update()
    {
        if (!isPlaying) return;
        double now = AudioSettings.dspTime;
        if (now > lastDsp) { position += (now - lastDsp) * speed; lastDsp = now; }
        if (!looped) { if (song != null && position > song.length) position %= song.length; Apply(); return; }
        if (seam < 0)
        {
            AudioSource a = voices[heard];
            // Trust the voice itself if the two have drifted apart (a long stall).
            if (a.isPlaying && a.time > 0f && Mathf.Abs(a.time - (float)position) > 0.3f) position = a.time;
            double until = (loop.end - loop.fade - position) / speed;
            if (until < Ahead)
            {
                AudioSource b = voices[1 - heard];
                b.Stop();
                b.clip = song; b.loop = false; b.pitch = speed; b.volume = 0f;
                b.time = Mathf.Max(0f, loop.start - loop.fade);
                seam = now + System.Math.Max(0.03, until);
                b.PlayScheduled(seam);
            }
        }
        else if (now >= seam + loop.fade / speed) Swap();
        Apply();
    }

    // The second voice takes over.
    void Swap()
    {
        voices[heard].Stop();
        heard = 1 - heard;
        double now = AudioSettings.dspTime;
        position = Mathf.Max(0f, loop.start - loop.fade) + System.Math.Max(0, now - seam) * speed;
        lastDsp = now;
        seam = -1;
    }

    void CancelSeam()
    {
        voices[1 - heard].Stop();
        seam = -1;
    }

    void Apply()
    {
        float v = level * duck * trim;
        float into = 0f;
        double now = AudioSettings.dspTime;
        if (seam >= 0 && now >= seam) into = Mathf.Clamp01((float)((now - seam) * speed) / Mathf.Max(0.01f, loop.fade));
        // Matching music adds straight; unlike sounds (waves) need an even-power curve to avoid a dip.
        float rest = loop.even ? Mathf.Cos(into * Mathf.PI * 0.5f) : 1f - into;
        float come = loop.even ? Mathf.Sin(into * Mathf.PI * 0.5f) : into;
        if (voices[heard] != null) voices[heard].volume = v * rest;
        if (voices[1 - heard] != null) voices[1 - heard].volume = v * come;
    }

    // "name  start  end  fade  [even]  [from=seconds]  [gain=0..1]" per line; # starts a comment.
    static Dictionary<string, Loop> Table()
    {
        if (table != null) return table;
        table = new Dictionary<string, Loop>();
        TextAsset file = Resources.Load<TextAsset>("AudioLoops");
        if (file == null) return table;
        foreach (string raw in file.text.Split('\n'))
        {
            string line = raw;
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line.Substring(0, hash);
            string[] part = line.Split(new[] { ' ', '\t', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (part.Length < 4) continue;
            var l = new Loop { gain = 1f };
            for (int i = 4; i < part.Length; i++)
                if (part[i] == "even") l.even = true;
                else if (part[i].StartsWith("from=")) Number(part[i].Substring(5), out l.from);
                else if (part[i].StartsWith("gain=") && Number(part[i].Substring(5), out float g)) l.gain = Mathf.Clamp01(g);
            if (Number(part[1], out l.start) && Number(part[2], out l.end) && Number(part[3], out l.fade) && l.end - l.fade > l.start)
                table[part[0]] = l;
            else Debug.LogWarning("AudioLoops: can't read the line for " + part[0]);
        }
        return table;
    }

    static bool Number(string s, out float value) =>
        float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
}
