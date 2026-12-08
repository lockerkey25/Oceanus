using UnityEngine;

// Floating seaweed (playtest: players hugged the seabed because all the food grew on the floor).
// FloatingFood.Make turns a spawned seaweed into a drifting clump cut from the original seaweed art:
// the rightmost 2 strands (Resources/Food/seaweed_float_2) or the rightmost 3 (seaweed_float_3), a
// collider refitted to it, a gentle bob and sway, and a FoodValue so the bigger clump heals more.
// The older single floating sprite (Resources/Food/seaweed_float) is kept, used only if the new ones are missing.
public static class FloatingFood
{
    // Heal per clump, as a share of the player's Heal Per Food (15): 2 strands = 10 HP, 3 strands = 15 HP.
    public static float twoStrandHeal = 10f / 15f;
    public static float threeStrandHeal = 1f;
    public static float threeStrandChance = 0.4f;

    static Sprite sprite, two, three;
    public static Sprite Sprite
    {
        get
        {
            if (sprite == null) sprite = Resources.Load<Sprite>("Food/seaweed_float");
            if (sprite == null) { Sprite[] all = Resources.LoadAll<Sprite>("Food/seaweed_float"); if (all.Length > 0) sprite = all[0]; }
            return sprite;
        }
    }
    public static bool Available => TwoStrands != null || ThreeStrands != null || Sprite != null;
    public static Sprite TwoStrands => two != null ? two : (two = Resources.Load<Sprite>("Food/seaweed_float_2"));
    public static Sprite ThreeStrands => three != null ? three : (three = Resources.Load<Sprite>("Food/seaweed_float_3"));

    public static void Make(GameObject go)
    {
        if (go == null) return;
        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr == null) return;
        bool big = Random.value < threeStrandChance;
        Sprite pick = big ? ThreeStrands : TwoStrands;
        float heal = big ? threeStrandHeal : twoStrandHeal;
        if (pick == null) { pick = Sprite; heal = 1f; }
        if (pick == null) return;
        sr.sprite = pick;
        FoodValue value = go.GetComponent<FoodValue>();
        if (value == null) value = go.AddComponent<FoodValue>();
        value.healMultiplier = heal;
        // Refit the collider to the floating shape (the rooted one was a different outline).
        PolygonCollider2D old = sr.GetComponent<PolygonCollider2D>();
        if (old != null)
        {
            bool trigger = old.isTrigger;
            Object.DestroyImmediate(old);
            PolygonCollider2D fresh = sr.gameObject.AddComponent<PolygonCollider2D>();
            fresh.isTrigger = trigger;
        }
        if (go.GetComponent<FloatBob>() == null) go.AddComponent<FloatBob>();
        if (go.GetComponent<SeaweedSway>() == null) SeaweedSway.Add(go, SeaweedSway.FloatingBend);   // sways at once (the seaweed keeper no longer has to find it)
    }
}

// Drifts up and down and sways a little, so it reads as floating in the water.
public class FloatBob : MonoBehaviour
{
    public float bob = 0.12f, sway = 6f, speed = 0.8f;
    Vector3 home, lastSet; float phase; bool started;

    void Start() { home = lastSet = transform.position; phase = Random.value * 6.28f; started = true; }

    void Update()
    {
        if (!started) return;
        // Something else moved it (a spawner relocating it): follow, don't snap back.
        if ((transform.position - lastSet).sqrMagnitude > 1e-6f) home += transform.position - lastSet;
        float t = Time.time * speed + phase;
        lastSet = home + new Vector3(Mathf.Sin(t * 0.6f) * bob * 0.5f, Mathf.Sin(t) * bob, 0f);
        transform.position = lastSet;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * sway);
    }
}

// How much a piece of food heals, as a share of the player's Heal Per Food. No component = 1.
public class FoodValue : MonoBehaviour
{
    public float healMultiplier = 1f;

    public static float Of(GameObject food)
    {
        FoodValue v = food != null ? food.GetComponentInParent<FoodValue>() : null;
        return v != null ? v.healMultiplier : 1f;
    }
}
