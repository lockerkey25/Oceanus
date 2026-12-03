using System.Collections.Generic;
using UnityEngine;

// Where the hiding corals (tag "shelter") are. Corals are a safe space, so predators stay out of
// them and trash and microplastics are never spawned inside them. Reads the shelters in the scene
// (and re-reads twice a second, since they break apart and new ones appear).
public static class ShelterZones
{
    private static readonly List<Bounds> zones = new List<Bounds>();
    private static float nextRefresh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { zones.Clear(); nextRefresh = 0f; }

    static void Refresh()
    {
        float now = Time.unscaledTime;
        if (now < nextRefresh && zones.Count > 0) return;
        nextRefresh = now + 0.5f;
        zones.Clear();
        GameObject[] shelters;
        try { shelters = GameObject.FindGameObjectsWithTag("shelter"); }
        catch (UnityException) { return; }
        foreach (PaintedCoralLife painted in PaintedCoralLife.All)     // the corals painted into the map hide things too
            if (painted != null && !painted.Dead) zones.Add(painted.Zone);
        foreach (GameObject g in shelters)
        {
            SpriteRenderer sr = g.GetComponent<SpriteRenderer>();
            if (sr != null && sr.enabled)
            {
                // The sprite has empty margins; use the painted part (measured from shelter.png).
                Bounds b = sr.bounds;
                Vector3 size = new Vector3(b.size.x * 0.8f, b.size.y * 0.79f, 1f);
                Vector3 center = new Vector3(b.min.x + b.size.x * 0.5f, b.min.y + b.size.y * 0.5057f, 0f);
                zones.Add(new Bounds(center, size));
            }
            else
            {
                Collider2D c = g.GetComponent<Collider2D>();
                if (c != null) zones.Add(c.bounds);
            }
        }
    }

    // True if the point is inside (or within 'pad' of) a hiding coral.
    public static bool Contains(Vector2 p, float pad = 0f)
    {
        Refresh();
        foreach (Bounds b in zones)
        {
            float hx = b.extents.x + pad, hy = b.extents.y + pad;
            float nx = (p.x - b.center.x) / hx, ny = (p.y - b.center.y) / hy;
            if (nx * nx + ny * ny <= 1f) return true;
        }
        return false;
    }

    // True if a hiding coral stands between the two points (the line from a to b passes through one): the fish is behind it.
    // The painted corals have no colliders, so a physics line test alone never sees them.
    public static bool Blocks(Vector2 a, Vector2 b, float pad = 0.1f)
    {
        Refresh();
        foreach (Bounds z in zones)
        {
            float hx = z.extents.x + pad, hy = z.extents.y + pad;
            // the segment in the ellipse's own units (a unit circle), then the nearest point of it to the centre
            Vector2 p = new Vector2((a.x - z.center.x) / hx, (a.y - z.center.y) / hy);
            Vector2 q = new Vector2((b.x - z.center.x) / hx, (b.y - z.center.y) / hy);
            Vector2 d = q - p;
            float len2 = d.sqrMagnitude;
            float t = len2 > 0.000001f ? Mathf.Clamp01(-Vector2.Dot(p, d) / len2) : 0f;
            if ((p + d * t).sqrMagnitude <= 1f) return true;
        }
        return false;
    }

    // The direction pointing out of the hiding coral nearest to the point.
    public static Vector2 AwayFrom(Vector2 p)
    {
        Refresh();
        float best = float.MaxValue;
        Vector2 dir = Vector2.up;
        foreach (Bounds b in zones)
        {
            Vector2 d = p - (Vector2)b.center;
            float dist = d.sqrMagnitude;
            if (dist < best) { best = dist; dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.up; }
        }
        return dir;
    }
}
