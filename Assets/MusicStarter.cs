using UnityEngine;

// Tiny per-scene helper: tells the AudioManager to start the underwater ambience when
// the scene loads. The AudioManager ignores the call if that track is already playing,
// so moving between scenes that both have a MusicStarter won't restart the music.
// Added to the MainMenu and game scenes by "Oceanus > Scene Setup (already done) > Set Up Audio".
public class MusicStarter : MonoBehaviour
{
    void Start()
    {
        AudioManager.PlayAmbience();
    }
}
