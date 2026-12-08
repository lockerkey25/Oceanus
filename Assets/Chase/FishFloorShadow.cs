using UnityEngine;

// The fish's shadow on the shark chase's sea floor: its own shape, laid flat along the sand under it. Dark and
// full-sized when it swims low, fainter and smaller the higher it is.
[DefaultExecutionOrder(500)]   // after the fish has moved and picked its frame
public class FishFloorShadow : MonoBehaviour
{
    const float Near = 0.35f, Far = 3.2f;          // heights over the floor: darkest at or below, faintest at or above
    const float NearAlpha = 0.6f, FarAlpha = 0.14f;
    const float Flat = 0.34f;                      // how much of its height is left, laid on the floor
    const float Sink = 0.09f;                      // below the floor's top line, on the sand

    ChaseLevel level;
    SpriteRenderer fish, core, soft;

    public static void Create(ChaseLevel level, PlayerMovement_chase player)
    {
        if (level == null || player == null) return;
        SpriteRenderer fish = player.GetComponentInChildren<SpriteRenderer>();
        if (fish == null) return;
        FishFloorShadow s = new GameObject("Fish Floor Shadow").AddComponent<FishFloorShadow>();
        s.level = level;
        s.fish = fish;
        s.soft = s.Layer("Soft", 3);
        s.core = s.Layer("Core", 4);
    }

    SpriteRenderer Layer(string name, int above)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();     // plain sprite material: black is black
        r.transform.SetParent(transform, false);
        r.sortingLayerName = level.groundSortingLayer;
        r.sortingOrder = level.groundSortingOrder + above;                          // over the floor, mounds and weeds behind
        r.enabled = false;
        return r;
    }

    void LateUpdate()
    {
        if (core == null) return;
        bool shown = fish != null && fish.enabled && fish.gameObject.activeInHierarchy && fish.sprite != null;
        core.enabled = soft.enabled = shown;
        if (!shown) return;
        Transform body = fish.transform;
        float x = body.position.x;
        float floor = level.FloorY(x);
        float far = Mathf.InverseLerp(Near, Far, body.position.y - floor);
        float alpha = Mathf.Lerp(NearAlpha, FarAlpha, Mathf.Sqrt(far)) * fish.color.a;     // it darkens most just above the sand
        float size = Mathf.Lerp(1.1f, 0.7f, far);
        float slope = Mathf.Atan2(level.FloorY(x + 0.4f) - level.FloorY(x - 0.4f), 0.8f) * Mathf.Rad2Deg;
        Vector3 scale = body.lossyScale;
        Place(core, new Vector3(x, floor - Sink, 0f), slope, new Vector3(scale.x * size, scale.y * size * Flat, 1f), alpha);
        Place(soft, new Vector3(x, floor - Sink, 0f), slope, new Vector3(scale.x * size * 1.3f, scale.y * size * Flat * 1.45f, 1f), alpha * 0.4f);
    }

    // The picture's middle (not its pivot) goes on the spot.
    void Place(SpriteRenderer r, Vector3 at, float slope, Vector3 scale, float alpha)
    {
        r.sprite = fish.sprite;
        r.flipX = fish.flipX;
        r.color = new Color(0f, 0.01f, 0.07f, alpha);
        r.transform.localScale = scale;
        r.transform.rotation = Quaternion.Euler(0f, 0f, slope);
        Vector3 middle = Vector3.Scale(r.sprite.bounds.center, scale);
        r.transform.position = at - r.transform.rotation * middle;
    }
}
