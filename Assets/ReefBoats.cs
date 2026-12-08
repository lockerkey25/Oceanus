using UnityEngine;
using UnityEngine.SceneManagement;

// Boats far out on the Reef's horizon: small ones where the fish sets out, bigger and bigger toward the open sea.
// Scenery only. They slide past slowly, as distant things do, and stand behind the waves. Their engines are heard
// when the fish is abreast of them, and now and then one sounds its horn. In the story the horns come from the
// way of the trawler at the end of the map: louder and more often the nearer the fish gets to it.
public class ReefBoats : MonoBehaviour
{
    // The spot on the reef each is abreast of, which boat, how long it looks (world units), how far off, facing left.
    static readonly (float x, int boat, float length, float far, bool left)[] Fleet =
    {
        (-44f, 0, 0.9f, 3f, false), (-22f, 1, 1.7f, 3.4f, true), (-2f, 1, 2.1f, 3.4f, false),
        (21f, 2, 3.8f, 3.8f, true), (46f, 3, 7f, 4.4f, false),
    };
    static readonly float[] Loud = { 0.25f, 0.45f, 0.7f, 0.9f };

    SpriteRenderer[] views;
    float[] alpha;
    PlayerMovement player;
    ShipAmbience noise;
    float hornIn = 12f;
    float setOut = float.NaN;                                 // where along the sea the fish was when first seen

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneFlow.Game) new GameObject("Reef Boats").AddComponent<ReefBoats>();
    }

    void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        views = new SpriteRenderer[Fleet.Length];
        alpha = new float[Fleet.Length];
        for (int i = 0; i < Fleet.Length; i++)
        {
            SpriteRenderer r = new GameObject("Boat").AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            // Only the farthest are out of focus, and only a little.
            float soft = Fleet[i].far > 3.5f ? 0.014f : 0f;                // world units
            r.sprite = BoatArt.Get(Fleet[i].boat, soft * BoatArt.Width(Fleet[i].boat) / Fleet[i].length);
            r.flipX = Fleet[i].left;
            r.sortingLayerName = "bg";
            r.sortingOrder = -42;                         // before the sky (-50..-46), behind the sea (-40): the waves cover their feet
            r.transform.localScale = new Vector3(Fleet[i].length, Fleet[i].length, 1f);
            views[i] = r;
            alpha[i] = 1f;
        }
        noise = ShipAmbience.Create(transform, Ears);
    }

    Transform Ears() => player != null ? player.transform : null;

    // How far the fish has come toward the trawler: 0 where it set out (or farther off), 1 alongside.
    float Nearness()
    {
        FishingShip ship = FishingShip.Current;
        if (ship == null || player == null || float.IsNaN(setOut)) return 0f;
        float x = player.transform.position.x;
        return 1f - Mathf.Clamp01((ship.Stern - x) / Mathf.Max(10f, ship.Stern - setOut));
    }

    // Even steps in loudness for even steps of the way: from a faint call to full.
    float HornGain() => Mathf.Pow(0.15f, 1f - Nearness());

    void Update()
    {
        WaterSurface water = WaterSurface.Active;
        Camera cam = Camera.main;
        if (water == null || cam == null || views == null) return;
        bool big = FishingShip.Hauling;
        float loud = 0f, eye = cam.transform.position.x;
        for (int i = 0; i < Fleet.Length; i++)
        {
            var b = Fleet[i];
            float home = b.x + Mathf.Sin(Time.time * 0.045f + i * 2.3f) * 1.8f;     // riding to and fro
            // In perspective: it crosses the view `far` times slower than the reef does.
            float x = eye + (home - eye) / b.far;
            float y = water.restY - 0.08f + Mathf.Sin(Time.time * 0.9f + i * 1.7f) * 0.025f;
            views[i].transform.position = new Vector3(x, y, 0f);
            views[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.1f + i * 1.7f) * (b.boat == 0 ? 2f : b.boat == 1 ? 0.8f : 0.15f));
            // The ship that takes the fish has the stage to itself (and the view that passes on to the bird is clear sea).
            alpha[i] = Mathf.MoveTowards(alpha[i], big ? 0f : 1f, Time.deltaTime * 0.7f);
            views[i].color = new Color(1f, 1f, 1f, alpha[i]);
            if (player != null)
            {
                float away = Mathf.Abs(player.transform.position.x - home) - b.length * b.far * 0.5f;
                loud = Mathf.Max(loud, Loud[b.boat] * (1f - Mathf.Clamp01(away / 12f)));
            }
        }
        if (player == null) return;
        // Fainter the deeper the fish goes.
        float deep = Mathf.InverseLerp(0f, 14f, water.restY - player.transform.position.y);
        noise.level = big ? 0f : loud * 0.6f * Mathf.Lerp(1f, 0.35f, deep);

        if (big || !player.inputEnabled || player.IsDead) return;
        if (float.IsNaN(setOut)) setOut = player.transform.position.x;
        float near = Nearness();
        hornIn -= Time.deltaTime * Mathf.Lerp(1f, 2.2f, near);        // oftener close by
        if (hornIn > 0f) return;
        hornIn = Random.Range(28f, 40f);
        if (FishingShip.Current == null) ShipHorn.Blow(Ears, 0.5f, 0.45f, true);       // Endless: only the far boats
        else ShipHorn.Blow(Ears, 0.9f, 0.85f, near < 0.65f, HornGain);
    }
}
