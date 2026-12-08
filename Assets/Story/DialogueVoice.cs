using System.Collections.Generic;
using UnityEngine;

// A character's voice in the dialogue box, the Undertale / Deltarune way: no recorded lines, just one very
// short sound repeated as the letters type out.
//   - Sounds: Resources/Voice/<speaker>_<number> (whale_0; mc_0, mc_1, mc_2; spirit_0..2). A speaker with no file is
//     silent, so adding a voice is just adding a file (e.g. oceanus_0).
//   - Spaces and punctuation are silent, and so is anything *between asterisks* (stage directions).
//   - Each syllable cuts the last one off, so they stay crisp; a little random pitch keeps them alive.
//   - The text rests briefly at commas and the ends of sentences.
public class DialogueVoice
{
    public class Style
    {
        public float charsPerSecond = 36f;     // how fast this character's text types
        public float every = 0.08f;            // the shortest time between two syllables, seconds
        public float volume = 0.5f;
        public float pitch = 1f, jitter = 0.05f;
        public float stop = 0.22f, comma = 0.11f;   // rests, seconds
    }

    public static readonly Dictionary<string, Style> styles = new Dictionary<string, Style>
    {
        // The whale: slow and heavy.
        { "whale", new Style { charsPerSecond = 28f, every = 0.095f, volume = 1f, jitter = 0.035f, stop = 0.28f, comma = 0.14f } },
        // Oceanus: unhurried, a soft low murmur (her sounds are 0.13 s, so each ends before the next).
        { "oceanus", new Style { charsPerSecond = 23f, every = 0.13f, volume = 0.95f, jitter = 0.025f, stop = 0.4f, comma = 0.2f } },
        // The main character: quick little bubbles, "blu blu blu".
        { "mc", new Style { charsPerSecond = 34f, every = 0.075f, volume = 0.7f, jitter = 0.11f } },
        // The water spirit: a wavering hum, cut from the sound of its own clip.
        { "spirit", new Style { charsPerSecond = 30f, every = 0.1f, volume = 0.85f, jitter = 0.06f } },
    };

    public readonly Style style;
    readonly AudioClip[] clips;
    float last = -10f;
    int next;

    DialogueVoice(Style style, AudioClip[] clips) { this.style = style; this.clips = clips; }

    // Null when this speaker has no voice.
    public static DialogueVoice For(string speaker)
    {
        if (string.IsNullOrEmpty(speaker)) return null;
        string id = speaker.ToLowerInvariant();
        var found = new List<AudioClip>();
        foreach (AudioClip c in Resources.LoadAll<AudioClip>("Voice"))
            if (c.name.StartsWith(id + "_")) found.Add(c);
        if (found.Count == 0) return null;
        return new DialogueVoice(styles.TryGetValue(id, out Style s) ? s : new Style(), found.ToArray());
    }

    AudioSource shout;                                   // the second blip of a doubled line

    // The letter just typed. loud: an ALL CAPS line, said a little louder. doubled (the script's @yell): as loud as
    // it can be, with a second, lower blip laid under it.
    public void Speak(AudioSource mouth, bool loud = false, bool doubled = false)
    {
        AudioManager am = AudioManager.Instance;
        if (mouth == null || am == null || Time.unscaledTime - last < style.every) return;
        last = Time.unscaledTime;
        // Mostly in turn, sometimes skipping one, so a few sounds don't make a tune.
        next = (next + (clips.Length > 2 && Random.value < 0.35f ? 2 : 1)) % clips.Length;
        mouth.Stop();
        mouth.outputAudioMixerGroup = am.SfxGroup;
        mouth.clip = clips[next];
        mouth.pitch = style.pitch * (1f + Random.Range(-style.jitter, style.jitter));
        mouth.volume = Mathf.Min(1f, style.volume * (doubled ? 1.4f : loud ? 1.15f : 1f)) * am.SfxBaseVolume;
        mouth.Play();
        if (doubled)
        {
            if (shout == null || shout.gameObject != mouth.gameObject) shout = mouth.gameObject.AddComponent<AudioSource>();
            shout.playOnAwake = false;
            shout.outputAudioMixerGroup = am.SfxGroup;
            shout.clip = clips[next];
            shout.pitch = mouth.pitch * 0.82f;
            shout.volume = Mathf.Min(1f, style.volume * 1.1f) * am.SfxBaseVolume;
            shout.Play();
        }
        else if (shout != null && shout.isPlaying) shout.Stop();
        WhaleCry.Speaking();     // a call still sounding steps back under the words
    }

    // How long the text rests after the character at i.
    public float RestAfter(string text, int i)
    {
        if (i >= text.Length - 1 || !char.IsWhiteSpace(text[i + 1])) return 0f;   // not at the very end, or inside "..."
        char c = text[i];
        if (c == '.' || c == '!' || c == '?') return style.stop;
        return c == ',' || c == ';' || c == ':' ? style.comma : 0f;
    }
}
