using System.Collections.Generic;
using UnityEngine;

// PROTOTYPE water effects on top of WaterSurface (whose pixel-art body is now a still image masked by
// the wave). Built at runtime under this object, so it's fully reversible: untick it, switch it off
// project-wide with Oceanus > Visual Effects > Water FX On, or remove it with Oceanus > Scene Setup (already done) > Visual FX >
// Remove Water FX From All Scenes.
//   Surface strip : foam on the wave line (thicker where it's churned or steep), light scattering just
//                   under the surface, and refraction of what's behind (if enabled in the 2D renderer).
//   Splashes      : when anything crosses the surface -> spray squares, a burst of bubbles (diving in),
//                   foam puffs on the surface. Spray that falls back in makes tiny ripples + foam.
[DisallowMultipleComponent]
public class WaterFX : MonoBehaviour
{
    [Header("Shaders (assigned by the setup menu so builds include them)")]
    public Shader surfaceShader;
    public Shader particleShader;

    [Header("Surface strip")]
    public float stripHeight = 1.5f;
    [Tooltip("Horizontal resolution of the strip, world units.")]
    public float resolution = 0.05f;
    [Range(0f, 1f)] public float scatter = 0.22f;
    public float foamWidth = 0.06f;
    [Tooltip("Foam edge pixel size in world units (0 = smooth).")]
    public float foamPixel = 1f / 30f;
    [Tooltip("Smooth, wavy foam line instead of pixel steps (playtest: waves should look wavy, not boxy). Overrides Foam Pixel.")]
    public bool smoothWaves = true;
    [Tooltip("Needs the 2D Renderer's 'Camera Sorting Layer Texture' (set by the setup menu). 0 = off.")]
    [Range(0f, 0.02f)] public float refraction = 0.004f;
    public bool refractionAvailable = false;
    public string sortingLayer = "overlay";
    public int sortingOrder = 2;

    [Header("Splashes")]
    public float splashScale = 1f;
    public Color sprayColor = new Color(0.9f, 0.97f, 1f, 0.95f);
    public Color bubbleColor = new Color(0.85f, 0.96f, 1f, 0.85f);
    [Tooltip("Spray that lands back in the water makes a tiny ripple.")]
    public bool dropletRipples = true;

    // ------------------------------------------------------------------ runtime
    Camera cam;
    WaterSurface water;
    Mesh mesh;
    Material surfaceMat;
    ParticleSystem spray, bubbles, foam, plumeFx;
    // The column of air a fall drags under the surface: a small cone, then a widening plume that follows
    // the sinking thing and billows into clouds, then thins out.
    class Plume { public float x, head, vy, age, width, strength; }
    readonly List<Plume> plumes = new List<Plume>();
    const float PlumeSeconds = 0.7f;
    readonly Dictionary<int, float> churn = new Dictionary<int, float>();
    readonly List<int> keys = new List<int>();
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Color> cols = new List<Color>();
    readonly List<int> tris = new List<int>();
    ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[512];
    const float ChurnCell = 0.1f;

    void OnEnable()
    {
        if (!VisualSettings.WaterFXOn) return;
        cam = Camera.main;
        if (surfaceShader != null)
        {
            surfaceMat = new Material(surfaceShader);
            GameObject g = new GameObject("Water Surface FX");
            g.transform.SetParent(transform, false);
            mesh = new Mesh { name = "Water Surface FX" };
            mesh.MarkDynamic();
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = surfaceMat;
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (particleShader != null)
        {
            spray = MakeSystem("Spray", 0f, 2.2f, 400, sortingOrder + 1);
            bubbles = MakeSystem("Bubbles", 1f, -0.18f, 300, sortingOrder - 3);
            foam = MakeSystem("Foam", 0f, 0f, 300, sortingOrder + 1);
            plumeFx = MakeSystem("Plume", 1f, -0.04f, 900, sortingOrder - 2);
            var noise = bubbles.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 1.2f; noise.scrollSpeed = 0.6f;
        }
        WaterSurface.Crossed += OnCrossed;
    }

    void OnDisable()
    {
        WaterSurface.Crossed -= OnCrossed;
        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        if (surfaceMat != null) Destroy(surfaceMat);
        if (mesh != null) Destroy(mesh);
        churn.Clear();
        spray = bubbles = foam = plumeFx = null; mesh = null;
        plumes.Clear();
    }

    ParticleSystem MakeSystem(string name, float shape, float gravity, int max, int order)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.startSpeed = 0f;
        var em = ps.emission; em.enabled = false;
        var shapeM = ps.shape; shapeM.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        Material m = new Material(particleShader);
        m.SetFloat("_Shape", shape);
        r.sharedMaterial = m;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ splashes
    void OnCrossed(Vector2 pos, Vector2 vel, float radius, bool entering, bool player)
    {
        if (water == null) water = WaterSurface.Active;
        if (water == null) return;
        float strength = Mathf.Clamp01(Mathf.Abs(vel.y) / 6f) * splashScale * (player ? 1.3f : 0.8f);
        float surf = water.HeightAt(pos.x);
        float spread = Mathf.Max(0.1f, radius);

        if (spray != null)
        {
            int n = Mathf.RoundToInt(4 + 16 * strength);
            for (int i = 0; i < n; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector2 p = new Vector2(pos.x + Random.Range(-spread, spread), surf + 0.02f);
                Vector2 v = entering
                    ? new Vector2(side * Random.Range(0.4f, 1.8f), Random.Range(1.2f, 3.2f)) * (0.5f + strength)     // crown
                    : new Vector2(vel.x * 0.3f + Random.Range(-0.6f, 0.6f), Random.Range(0.8f, 2.6f) + vel.y * 0.25f); // trailing sheet
                Emit(spray, p, v, Random.Range(0.035f, 0.075f), Random.Range(0.5f, 1.0f), sprayColor);
            }
        }
        if (entering && bubbles != null)
        {
            int n = Mathf.RoundToInt(4 + 12 * strength);
            for (int i = 0; i < n; i++)
            {
                Vector2 p = pos + new Vector2(Random.Range(-spread, spread), Random.Range(-spread, 0.05f));
                Vector2 v = new Vector2(vel.x * 0.15f + Random.Range(-0.3f, 0.3f), vel.y * Random.Range(0.05f, 0.2f));
                Emit(bubbles, p, v, Random.Range(0.06f, 0.14f), Random.Range(0.8f, 1.5f), bubbleColor);
            }
        }
        if (entering && plumeFx != null && vel.y < -1.2f)
            plumes.Add(new Plume { x = pos.x, head = Mathf.Min(pos.y, surf), vy = Mathf.Clamp(vel.y, -9f, -1.5f) * 0.55f, width = spread * (0.7f + strength), strength = strength });
        AddChurn(pos.x, spread * 3f, 0.6f + strength);
        PuffFoam(pos.x, spread * 2f, Mathf.RoundToInt(3 + 6 * strength));
    }

    void PuffFoam(float x, float width, int n)
    {
        if (foam == null || water == null) return;
        for (int i = 0; i < n; i++)
        {
            float px = x + Random.Range(-width, width);
            Emit(foam, new Vector2(px, water.HeightAt(px) + 0.01f), new Vector2(Random.Range(-0.35f, 0.35f), 0f),
                 Random.Range(0.03f, 0.06f), Random.Range(0.4f, 1.1f), sprayColor);
        }
    }

    static void Emit(ParticleSystem ps, Vector2 p, Vector2 v, float size, float life, Color c)
    {
        var e = new ParticleSystem.EmitParams
        {
            position = new Vector3(p.x, p.y, 0f), velocity = new Vector3(v.x, v.y, 0f),
            startSize = size, startLifetime = life, startColor = c, applyShapeToPosition = false,
        };
        ps.Emit(e, 1);
    }

    void AddChurn(float x, float width, float amount)
    {
        int a = Mathf.FloorToInt((x - width) / ChurnCell), b = Mathf.FloorToInt((x + width) / ChurnCell);
        for (int k = a; k <= b; k++)
        {
            float f = 1f - Mathf.Abs((k + 0.5f) * ChurnCell - x) / Mathf.Max(0.01f, width);
            if (f <= 0f) continue;
            churn.TryGetValue(k, out float cur);
            churn[k] = Mathf.Min(1.5f, cur + amount * f);
        }
    }

    // ------------------------------------------------------------------ per frame
    void LateUpdate()
    {
        if (mesh == null && spray == null) return;
        if (water == null) water = WaterSurface.Active;
        if (cam == null) cam = Camera.main;
        if (water == null || cam == null) return;
        float dt = Time.deltaTime;

        // churn decays
        keys.Clear(); keys.AddRange(churn.Keys);
        foreach (int k in keys) { float v = churn[k] - dt * 0.6f; if (v <= 0f) churn.Remove(k); else churn[k] = v; }

        // spray falling back in: kill it at the surface, ripple + foam where it lands
        if (spray != null && spray.particleCount > 0)
        {
            if (buffer.Length < spray.main.maxParticles) buffer = new ParticleSystem.Particle[spray.main.maxParticles];
            int n = spray.GetParticles(buffer);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = buffer[i].position;
                if (buffer[i].velocity.y < 0f && p.y < water.HeightAt(p.x))
                {
                    buffer[i].remainingLifetime = 0f;
                    if (dropletRipples) water.Splash(p.x, buffer[i].velocity.y * 0.04f, 0.08f);
                    AddChurn(p.x, 0.15f, 0.25f);
                }
            }
            spray.SetParticles(buffer, n);
        }
        // bubbles pop at the surface
        if (bubbles != null && bubbles.particleCount > 0)
        {
            if (buffer.Length < bubbles.main.maxParticles) buffer = new ParticleSystem.Particle[bubbles.main.maxParticles];
            int n = bubbles.GetParticles(buffer);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = buffer[i].position;
                if (p.y > water.HeightAt(p.x) - 0.03f) { buffer[i].remainingLifetime = 0f; AddChurn(p.x, 0.1f, 0.15f); }
            }
            bubbles.SetParticles(buffer, n);
        }

        TickPlumes(dt);
        BuildStrip();
    }

    void TickPlumes(float dt)
    {
        if (plumeFx == null) return;
        Color soft = new Color(0.9f, 0.98f, 1f, 0.5f);
        for (int i = plumes.Count - 1; i >= 0; i--)
        {
            Plume p = plumes[i];
            p.age += dt;
            if (p.age > PlumeSeconds) { plumes.RemoveAt(i); continue; }
            p.head += p.vy * dt;
            p.vy *= Mathf.Exp(-1.7f * dt);                     // it slows as it sinks
            float surf = water.HeightAt(p.x);
            float depth = Mathf.Max(0.05f, surf - p.head);
            float fade = 1f - p.age / PlumeSeconds;
            int n = Mathf.Max(1, Mathf.RoundToInt((1.5f + 3.5f * p.strength) * fade * Mathf.Min(1.5f, dt * 60f)));
            for (int k = 0; k < n; k++)
            {
                float f = 1f - Mathf.Pow(Random.value, 2f);   // more toward the head: the billowing front
                float y = Mathf.Lerp(surf - 0.05f, p.head, f);
                float spread = p.width * (0.35f + 1.5f * f * Mathf.Min(1f, depth / 2f));
                Vector2 at = new Vector2(p.x + Random.Range(-spread, spread), y);
                float size = Random.Range(0.06f, 0.1f + 0.1f * f * p.strength);
                Vector2 v = new Vector2(Random.Range(-0.25f, 0.25f) * (0.4f + f), Random.Range(-0.05f, 0.25f));
                Emit(plumeFx, at, v, size, Random.Range(0.4f, 0.85f), soft);
            }
        }
        if (plumeFx.particleCount > 0)
        {
            if (buffer.Length < plumeFx.main.maxParticles) buffer = new ParticleSystem.Particle[plumeFx.main.maxParticles];
            int c = plumeFx.GetParticles(buffer);
            for (int i = 0; i < c; i++)
                if (buffer[i].position.y > water.HeightAt(buffer[i].position.x) - 0.04f) buffer[i].remainingLifetime = 0f;
            plumeFx.SetParticles(buffer, c);
        }
    }

    void BuildStrip()
    {
        if (mesh == null) return;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        float left = c.x - w * 0.55f, right = c.x + w * 0.55f;

        verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear();
        // Only draw when the surface is near the view.
        float surfMid = water.HeightAt(c.x);
        if (surfMid < c.y - h * 0.5f - 1f || surfMid - stripHeight > c.y + h * 0.5f + 1f) { mesh.Clear(); return; }

        int steps = Mathf.Max(2, Mathf.CeilToInt((right - left) / Mathf.Max(0.01f, resolution)));
        float step = (right - left) / steps;
        float prev = water.HeightAt(left - step);
        for (int i = 0; i <= steps; i++)
        {
            float x = left + i * step;
            float top = water.HeightAt(x);
            float next = water.HeightAt(x + step);
            float slope = Mathf.Abs(next - prev) / (2f * step);
            prev = top;
            churn.TryGetValue(Mathf.FloorToInt(x / ChurnCell), out float ch);
            Color col = new Color(Mathf.Clamp01(ch), Mathf.Clamp01(slope * 1.5f), 0f, 1f);

            int idx = verts.Count;
            verts.Add(transform.InverseTransformPoint(new Vector3(x, top, 0f)));
            verts.Add(transform.InverseTransformPoint(new Vector3(x, top - stripHeight, 0f)));
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
            cols.Add(col); cols.Add(col);
            if (i > 0) { tris.Add(idx - 2); tris.Add(idx); tris.Add(idx - 1); tris.Add(idx - 1); tris.Add(idx); tris.Add(idx + 1); }
        }
        mesh.Clear();
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(transform.InverseTransformPoint(c), new Vector3(w * 2f, h * 4f, 10f));

        surfaceMat.SetFloat("_StripHeight", stripHeight);
        surfaceMat.SetFloat("_Scatter", scatter);
        surfaceMat.SetFloat("_FoamWidth", foamWidth);
        surfaceMat.SetFloat("_FoamPixel", smoothWaves ? 0f : foamPixel);
        surfaceMat.SetFloat("_Refraction", refractionAvailable ? refraction : 0f);
    }
}
