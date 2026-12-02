using UnityEngine;

// The sound of the player fish knocking into something solid (walls, rock, the sea floor): a tick when
// swimming into it, a burst of bubbles when dashing into it. Resting or sliding against it is silent:
// it only sounds on a fresh hit. (Bumping into other fish is in FishCollisions.)
public static class PlayerBumps
{
    const float HitSpeed = 0.7f;   // slower than this into the surface is just touching it
    static float lastTouch = -10f, lastSound = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { lastTouch = lastSound = -10f; }

    // Call every frame the fish is pressed against something. normal points out of the surface.
    public static void Wall(Vector2 normal, Vector2 velocity, bool dashing)
    {
        float now = Time.time;
        bool fresh = now - lastTouch > 0.25f;
        lastTouch = now;
        if (!fresh && !(dashing && now - lastSound > 0.6f)) return;
        if (-Vector2.Dot(velocity, normal.normalized) < HitSpeed || now - lastSound < 0.35f) return;
        lastSound = now;
        if (dashing) { AudioManager.Sfx("bump_dash", 1f, 0.06f, 0.3f); GameFeel.Shake(0.06f, 0.15f); }
        else AudioManager.Sfx("bump_tick", 0.8f, 0.08f, 0.3f);
    }
}
