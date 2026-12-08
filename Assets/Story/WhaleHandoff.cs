using UnityEngine;

// The bird stage's ending runs on into the whale's scene: it fades to black and the whale's scene fades up with the
// whale and the spirit where they were; this tells WhaleStage it came that way (no whale cry in the dark first).
public static class WhaleHandoff
{
    public static bool Active;
    public static bool Skipped;                // SKIP >> was clicked on the way here: straight to the talk
    public const float PoseOffX = -1.0f;       // and a little to the left, so its nose clears the spirit's place on the right
    public const float PoseOffY = -1.3f;       // the whale sits low in the talk: room above its back for the spirit, the box below

    // Where the spirit rides: over the whale's back, ahead of its highest point, and never so near the top of the
    // screen that its "..." bubble runs out of frame. (The ending and the talk both use this, so it never jumps.)
    public static Vector3 SpiritRest(Vector3 whaleBack, float screenTop)
    {
        Vector3 p = whaleBack + new Vector3(2.1f, 0.4f, 0f);
        p.y = Mathf.Min(p.y, screenTop - 1.9f);
        return p;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; Skipped = false; }

    // The water of the dialogue scene, top and bottom: the old scene's gradient in the dark of the turtle's dive.
    public static readonly Color Top = new Color(0.27f, 0.47f, 0.77f, 1f);       // the colour the turtle's dive starts in (OceanusDescent.surfaceWater),
    public static readonly Color Bottom = new Color(0.18f, 0.34f, 0.63f, 1f);   // a little darker below: the dive carries on from here

    public static Texture2D MakeGradient()
    {
        const int h = 64;
        Texture2D t = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(Bottom, Top, y / (float)(h - 1));
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        return t;
    }
}

// The whale's scene runs on into the dive without a break: the spirit flows out of the whale to the top of the screen
// (where the turtle starts), and the dive begins with it still a spirit; it turns into the turtle as it sinks.
public static class SpiritHandoff
{
    public static bool Active;
    public static Vector2 At = Vector2.zero;                // the middle; where it is on the screen, as parts of half the view (-1..1)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; }
}
