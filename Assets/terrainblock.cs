using UnityEngine;

public static class TerrainBlocker
{
    const float skin = 0.02f; // small gap kept between objects and terrain

    // Returns how far the object can actually move without entering terrain.
    // wallNormal is the direction pointing out of the wall it hit (zero if it hit nothing).
    public static Vector2 Move(Vector2 position, Vector2 delta, float radius, string terrainTag, out Vector2 wallNormal)
    {
        wallNormal = Vector2.zero;
        Vector2 total = Vector2.zero;

        for (int i = 0; i < 3; i++)
        {
            float distance = delta.magnitude;
            if (distance < 1e-6f) break;
            Vector2 direction = delta / distance;

            RaycastHit2D hit = FindHit(position + total, direction, distance + skin, radius, terrainTag);
            if (hit.collider == null)
            {
                total += delta; // path is clear, move the full amount
                break;
            }

            // Move up to the wall, stopping just short by the skin width
            float allowed = Mathf.Max(hit.distance - skin, 0f);
            total += direction * allowed;

            // Take what's left of the move and keep only the part sliding along the wall
            Vector2 remaining = delta - direction * allowed;
            wallNormal = hit.normal;
            delta = remaining - Vector2.Dot(remaining, hit.normal) * hit.normal;
        }

        return total;
    }

    // Rough size of an object, taken from its Collider2D
    public static float RadiusOf(Component c)
    {
        Collider2D col = c.GetComponent<Collider2D>();
        if (col == null) return 0.1f;

        Vector3 extents = col.bounds.extents;
        return Mathf.Min(extents.x, extents.y);
    }

    static RaycastHit2D FindHit(Vector2 origin, Vector2 direction, float distance, float radius, string terrainTag)
    {
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, radius, direction, distance);

        foreach (RaycastHit2D h in hits)
        {
            if (!h.collider.CompareTag(terrainTag)) continue;       // only terrain blocks movement
            if (Vector2.Dot(direction, h.normal) >= 0f) continue;   // moving away from the wall is fine
            return h;
        }

        return default;
    }
}