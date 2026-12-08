using UnityEngine;

// The canister menu's water comes in three versions, one per part of the story. Which one shows follows
// where CONTINUE would go:
//   Chase : new players and the shark chase. A light, saturated blue.
//   Coral : the reef and the bird stage. The menu's original look (nothing is changed for it).
//   Deep  : the whale and Oceanus. A deep blue, the colour of the turtle's dive.
// To look at one: CanisterMenu's Preview Look (editor), or "Main menu colours" in the dev tools.
public static class MenuLook
{
    public enum Kind { Auto, Chase, Coral, Deep }

    // Everything a version changes. (The water bands are the backdrop's, light at the top to dark.)
    public class Palette
    {
        public Color[] bands;
        public Color rays, spot;            // god rays and the light from above
        public Color surfaceWater;          // the plain water the rippling surface fades into
        public Color surfaceGrade;          // the surface art is pulled toward rgb by a
        public Color fishFog;               // far fish and trash fade into this
        public Color canWater;              // the colour the can picks up from the water
        public Color glow;                  // halo round the can
        public float caustics;
    }

    static readonly Palette ChaseLook = new Palette
    {
        bands = Bands(0x4cd2ff, 0x3ec8fd, 0x31bdfa, 0x26b1f6, 0x1da5f1, 0x1699ea, 0x108ee2, 0x0c82d8, 0x0a76cc, 0x086abf),
        rays = Hex(0xa6eaff), spot = Hex(0xd9f7ff),
        surfaceWater = Hex(0x1ca6f2), surfaceGrade = new Color(0.20f, 0.78f, 1f, 0.40f),
        fishFog = Hex(0x28b0f2), canWater = Hex(0x14a0e6), glow = new Color(0.72f, 0.95f, 1f),
        caustics = 0.14f,
    };

    static readonly Palette DeepLook = new Palette
    {
        bands = Bands(0x3a6cc4, 0x325fb6, 0x2a52a6, 0x234695, 0x1c3b84, 0x163172, 0x112861, 0x0d2050, 0x0a1940, 0x071331),
        rays = Hex(0x5a86f4), spot = Hex(0xaec6ff),
        surfaceWater = Hex(0x1f3f82), surfaceGrade = new Color(0.10f, 0.20f, 0.52f, 0.60f),
        fishFog = Hex(0x1f3f86), canWater = Hex(0x1a3580), glow = new Color(0.52f, 0.68f, 1f),
        caustics = 0.07f,
    };

    static Kind devForced = Kind.Auto;   // the dev tools' preview

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => devForced = Kind.Auto;   // domain reload is off

    public static void DevForce(Kind kind) => devForced = kind;   // Auto = follow the story again
    public static Kind DevForced => devForced;

    // The version to show. preview: the Inspector's choice, Auto to leave it to the game.
    public static Kind Resolve(Kind preview)
    {
        if (preview != Kind.Auto) return preview;
        if (devForced != Kind.Auto) return devForced;
        string stage = SceneFlow.ContinueStage;
        if (stage == SceneFlow.Chase) return Kind.Chase;
        return stage == SceneFlow.Whale || stage == SceneFlow.Oceanus ? Kind.Deep : Kind.Coral;
    }

    // Null for Coral: the menu is left exactly as it is set up.
    public static Palette For(Kind kind) => kind == Kind.Chase ? ChaseLook : kind == Kind.Deep ? DeepLook : null;

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

    static Color[] Bands(params int[] rgb)
    {
        Color[] c = new Color[rgb.Length];
        for (int i = 0; i < c.Length; i++) c[i] = Hex(rgb[i]);
        return c;
    }
}
