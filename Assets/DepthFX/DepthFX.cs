using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PROTOTYPE depth + atmosphere kit for 2D underwater scenes. Everything is built at runtime
// from code (no art needed yet), under this object, so it's fully reversible:
//   - untick this component (or a feature below) to turn it off,
//   - or run Oceanus > Prototype > Remove Depth FX From Open Scene to delete it.
// Added by Oceanus > Prototype > Add Depth FX To Open Scene. Nothing else in the scene is changed,
// except the Global Light 2D's intensity while playing (restored when this is disabled).
//
// Features:
//   Parallax ridges  : 3 far rock silhouettes, tinted toward the water colour (atmospheric depth).
//   Foreground kelp  : dark strands in front of the fish, moving faster than the world.
//   God rays         : light shafts from the surface, fading with depth.
//   Caustics         : rippling light in world space near the surface.
//   Depth tint       : the whole screen gets darker/bluer the deeper the camera goes.
//   Marine snow      : drifting specks at two depths.
//   Diver light      : a Light2D on the player that matters more the deeper you go (uses normal maps
//                      on sprites that have them, see Oceanus > Tools > Generate Normal Maps).
[DisallowMultipleComponent]
public class DepthFX : MonoBehaviour
{
    [Header("Shaders (assigned by the setup menu so builds include them)")]
    public Shader layerShader;
    public Shader raysShader;
    public Shader causticsShader;
    public Shader tintShader;
    public Shader particleShader;

    [Header("World")]
    [Tooltip("Water surface height. Read from WaterSurface if there is one.")]
    public float surfaceY = 3.15f;
    [Tooltip("Deepest point of the level (the depth tint is full here).")]
    public float floorY = -23f;
    public Color waterColor = new Color(0.08f, 0.42f, 0.62f, 1f);
    public Color deepColor = new Color(0.16f, 0.30f, 0.55f, 1f);

    [Header("Features")]
    public bool parallaxRidges = true;
    public bool foregroundKelp = true;
    public bool godRays = true;
    public bool caustics = true;
    public bool depthTint = true;
    public bool marineSnow = true;
    public bool diverLight = true;

    [Header("Parallax ridges (far to near)")]
    [Range(0f, 1f)] public float[] ridgeDepths = { 0.12f, 0.25f, 0.42f };
    [Tooltip("How far below the surface each ridge's top sits, in world units.")]
    public float[] ridgeTopBelowSurface = { 9f, 12f, 15f };
    [Range(0f, 1f)] public float[] ridgeFog = { 0.82f, 0.68f, 0.52f };
    [Tooltip("On: ridges sit at fixed heights on screen (for menus and the chase, where the camera barely\n" +
             "moves up/down). Off: ridges sit at world depths below the surface (for the Reef dive).")]
    public bool ridgesFollowView = false;
    [Tooltip("With ridgesFollowView: each ridge's top as a fraction of the screen height from the bottom.")]
    public float[] ridgeViewTops = { 0.62f, 0.45f, 0.28f };
    [Tooltip("Mouse moves the layers (for a still camera, e.g. the main menu). 0 = off. In world units at depth 0.")]
    public float mouseParallax = 0f;
    public string backSortingLayer = "bg";
    public int backSortingOrder = -30;

    [Header("Foreground kelp")]
    [Tooltip(">1 = closer than the fish, moves faster than the world.")]
    public float kelpDepth = 1.35f;
    public float kelpAlpha = 0.9f;
    public Color kelpColor = new Color(0.02f, 0.10f, 0.14f, 1f);

    [Header("Light")]
    [Range(0f, 2f)] public float raysIntensity = 0.35f;
    [Range(0f, 1f)] public float causticsIntensity = 0.12f;
    [Tooltip("Depth tint strength at the floor (0 at the surface).")]
    [Range(0f, 1f)] public float maxTint = 0.75f;
    [Tooltip("Global Light 2D intensity at the floor, as a fraction of its normal value.")]
    [Range(0f, 1f)] public float globalLightAtFloor = 0.55f;
    public float diverLightRadius = 4.5f;
    public float diverLightIntensityAtFloor = 1.1f;
    public string frontSortingLayer = "overlay";

    // ------------------------------------------------------------------ runtime
    Camera cam;
    readonly List<Layer> layers = new List<Layer>();
    Transform raysQuad, causticsQuad, tintQuad;
    Material raysMat, causticsMat, tintMat;
    ParticleSystem snowFar, snowNear;
    Light2D globalLight, diver;
    float globalLightBase = 1f;
    Transform player;

    class Layer
    {
        public Transform t; public Material m; public float depth; public float topY; public float tileWorld; public bool foreground;
    }

    Vector2 mouseOffset;

    void OnEnable()
    {
        if (!VisualSettings.DepthFXOn) return;   // switched off project-wide (Oceanus > Prototype)
        cam = Camera.main;
        if (WaterSurface.Active != null) surfaceY = WaterSurface.Active.restY;
        Build();
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        if (globalLight != null) globalLight.intensity = globalLightBase;
        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        layers.Clear();
    }

    // ------------------------------------------------------------------ build
    void Build()
    {
        if (parallaxRidges && layerShader != null)
            for (int i = 0; i < ridgeDepths.Length; i++)
            {
                Texture2D tex = MakeRidgeTexture(512, 256, 1000 + i * 37, 0.25f + i * 0.08f);
                Material m = new Material(layerShader) { mainTexture = tex };
                m.SetColor("_Color", Color.Lerp(new Color(0.05f, 0.18f, 0.25f), Color.black, i * 0.2f));
                m.SetColor("_FogColor", waterColor);
                m.SetFloat("_Fog", i < ridgeFog.Length ? ridgeFog[i] : 0.5f);
                m.SetFloat("_Sway", 0f);
                AddLayer("Ridge " + i, m, ridgeDepths[i],
                    surfaceY - (i < ridgeTopBelowSurface.Length ? ridgeTopBelowSurface[i] : 10f),
                    28f + i * 6f, backSortingLayer, backSortingOrder + i, false);
            }

        if (foregroundKelp && layerShader != null)
        {
            Material m = new Material(layerShader) { mainTexture = MakeKelpTexture(512, 512, 77) };
            m.SetColor("_Color", new Color(kelpColor.r, kelpColor.g, kelpColor.b, kelpAlpha));
            m.SetColor("_FogColor", waterColor);
            m.SetFloat("_Fog", 0.08f);
            m.SetFloat("_Sway", 0.012f);
            AddLayer("Foreground Kelp", m, kelpDepth, floorY + 7f, 22f, frontSortingLayer, 1, true);
        }

        if (caustics && causticsShader != null)
        {
            causticsMat = new Material(causticsShader);
            causticsMat.SetFloat("_Intensity", causticsIntensity);
            causticsMat.SetFloat("_SurfaceY", surfaceY);
            causticsQuad = MakeQuad("Caustics", causticsMat, frontSortingLayer, 10);
        }
        if (godRays && raysShader != null)
        {
            raysMat = new Material(raysShader);
            raysMat.SetFloat("_Intensity", raysIntensity);
            raysQuad = MakeQuad("God Rays", raysMat, frontSortingLayer, 20);
        }
        if (depthTint && tintShader != null)
        {
            tintMat = new Material(tintShader);
            tintMat.SetColor("_Color", deepColor);
            tintQuad = MakeQuad("Depth Tint", tintMat, frontSortingLayer, 30);
        }

        if (marineSnow && particleShader != null)
        {
            snowFar = MakeSnow("Marine Snow (far)", backSortingLayer, backSortingOrder + 10, 0.05f, 0.25f, 60);
            snowNear = MakeSnow("Marine Snow (near)", frontSortingLayer, 3, 0.09f, 0.45f, 25);
        }

        foreach (Light2D l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global) { globalLight = l; globalLightBase = l.intensity; break; }

        if (diverLight)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
            if (player != null)
            {
                GameObject g = new GameObject("Diver Light");
                g.transform.SetParent(transform, false);
                diver = g.AddComponent<Light2D>();
                diver.lightType = Light2D.LightType.Point;
                diver.pointLightOuterRadius = diverLightRadius;
                diver.pointLightInnerRadius = 0.3f;
                diver.falloffIntensity = 0.7f;
                diver.color = new Color(0.85f, 0.95f, 1f);
                diver.intensity = 0f;
                int[] all = new int[SortingLayer.layers.Length];
                for (int i = 0; i < all.Length; i++) all[i] = SortingLayer.layers[i].id;
                diver.targetSortingLayers = all;
                // Use sprite normal maps (the setting is serialized-only, so set it by reflection).
                var f = typeof(Light2D).GetField("m_NormalMapQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) f.SetValue(diver, Light2D.NormalMapQuality.Accurate);
            }
        }
    }

    void AddLayer(string name, Material m, float depth, float topY, float tileWorld, string sortLayer, int order, bool fg)
    {
        Transform t = MakeQuad(name, m, sortLayer, order);
        layers.Add(new Layer { t = t, m = m, depth = depth, topY = topY, tileWorld = tileWorld, foreground = fg });
    }

    Transform MakeQuad(string name, Material m, string sortLayer, int order)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        g.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.sortingLayerName = sortLayer;
        r.sortingOrder = order;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    static Mesh quad;
    static Mesh QuadMesh()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "DepthFX Quad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateBounds();
        quad.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);   // never culled
        return quad;
    }

    ParticleSystem MakeSnow(string name, string sortLayer, int order, float size, float alpha, float rate)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 1.4f);
        main.startColor = new Color(0.85f, 0.95f, 1f, alpha);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.prewarm = true;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(30f, 20f, 0.1f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f); vel.y = new ParticleSystem.MinMaxCurve(-0.12f, -0.03f); vel.z = 0f;
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 0.3f; noise.scrollSpeed = 0.2f;
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = new Material(particleShader);
        r.sortingLayerName = sortLayer;
        r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    // ------------------------------------------------------------------ per frame
    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam && !(cam == null && c == Camera.main)) return;
        if (cam == null) cam = c;
        if (!cam.orthographic) return;   // prototype: orthographic only

        if (WaterSurface.Active != null && !Mathf.Approximately(surfaceY, WaterSurface.Active.restY))
        {
            surfaceY = WaterSurface.Active.restY;
            if (causticsMat != null) causticsMat.SetFloat("_SurfaceY", surfaceY);
        }
        Vector3 cp = cam.transform.position;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;

        // Mouse parallax: ease toward the pointer's offset from screen centre (-1..1).
        if (mouseParallax > 0f && UnityEngine.InputSystem.Mouse.current != null)
        {
            Vector2 m = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            Vector2 n = new Vector2(m.x / Mathf.Max(1, Screen.width) * 2f - 1f, m.y / Mathf.Max(1, Screen.height) * 2f - 1f);
            n = Vector2.ClampMagnitude(n, 1.4f);
            mouseOffset = Vector2.Lerp(mouseOffset, n, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        }
        float depth01 = Mathf.Clamp01((surfaceY - cp.y) / Mathf.Max(0.01f, surfaceY - floorY));

        for (int li = 0; li < layers.Count; li++)
        {
            Layer l = layers[li];
            // Quad rides on the camera horizontally; the texture scrolls to fake depth.
            float layerH = l.foreground ? h * 1.2f : h * 1.6f;
            float baseY = l.topY - layerH * 0.5f;
            float y = Mathf.LerpUnclamped(cp.y, baseY, l.depth);                 // depth 0 = glued to camera, 1 = world
            if (ridgesFollowView && !l.foreground)
            {
                // Ridge texture: solid up to ~70% of its height, so put that line at the wanted screen height.
                float topFrac = li < ridgeViewTops.Length ? ridgeViewTops[li] : 0.4f;
                float ridgeLine = cp.y - h * 0.5f + h * topFrac;
                y = ridgeLine - layerH * (0.7f - 0.5f);
            }
            if (!l.foreground) y = Mathf.Min(y, surfaceY - 0.6f - layerH * 0.2f);
            // Mouse: near layers shift more than far ones (opposite the pointer, like looking around).
            float mp = mouseParallax * Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(l.depth));
            float mx = -mouseOffset.x * mp, my = -mouseOffset.y * mp * 0.5f;
            l.t.position = new Vector3(cp.x, y + my, 0f);
            l.t.localScale = new Vector3(w * 1.1f, layerH, 1f);
            l.m.mainTextureScale = new Vector2(w * 1.1f / l.tileWorld, 1f);
            l.m.SetFloat("_ScrollX", (cp.x * l.depth - mx) / l.tileWorld);
        }

        if (causticsQuad != null) { causticsQuad.position = new Vector3(cp.x, cp.y, 0f); causticsQuad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f); }
        if (raysQuad != null)
        {
            // Anchored to the surface; visible while the surface region is near the view.
            float top = Mathf.Min(surfaceY, cp.y + h * 0.5f);
            float rh = h * 1.1f;
            raysQuad.position = new Vector3(cp.x, top - rh * 0.5f, 0f);
            raysQuad.localScale = new Vector3(w * 1.2f, rh, 1f);
            raysMat.SetFloat("_ScrollX", cp.x * 0.02f);
            raysMat.SetFloat("_Intensity", raysIntensity * (1f - depth01 * 0.85f));
        }
        if (tintQuad != null)
        {
            tintQuad.position = new Vector3(cp.x, cp.y, 0f);
            tintQuad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f);
            tintMat.SetFloat("_Amount", depth01 * maxTint);
        }
        if (snowFar != null) snowFar.transform.position = new Vector3(cp.x, cp.y, 0f);
        if (snowNear != null) snowNear.transform.position = new Vector3(cp.x, cp.y, 0f);

        if (globalLight != null) globalLight.intensity = globalLightBase * Mathf.Lerp(1f, globalLightAtFloor, depth01);
        if (diver != null && player != null)
        {
            diver.transform.position = player.position;
            diver.intensity = Mathf.Lerp(0.15f, diverLightIntensityAtFloor, depth01);
        }
    }

    // ------------------------------------------------------------------ procedural art
    // A horizontally seamless rocky ridge: solid below, soft edge, a few spires.
    static Texture2D MakeRidgeTexture(int w, int h, int seed, float topFrac)
    {
        System.Random rng = new System.Random(seed);
        float[] amp = new float[8], ph = new float[8];
        for (int k = 0; k < 8; k++) { amp[k] = (float)rng.NextDouble() / (k + 1); ph[k] = (float)rng.NextDouble() * 6.283f; }
        int spires = 3 + rng.Next(3);
        float[] sx = new float[spires], sw = new float[spires], sh = new float[spires];
        for (int s = 0; s < spires; s++) { sx[s] = (float)rng.NextDouble(); sw[s] = 0.01f + (float)rng.NextDouble() * 0.03f; sh[s] = 0.08f + (float)rng.NextDouble() * 0.15f; }

        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, n = 0f;
            for (int k = 0; k < 8; k++) n += amp[k] * Mathf.Sin(6.283f * (k + 1) * u + ph[k]);
            float ridge = 1f - topFrac + n * 0.12f;
            for (int s = 0; s < spires; s++)
            {
                float d = Mathf.Abs(Mathf.Repeat(u - sx[s] + 0.5f, 1f) - 0.5f);
                ridge += sh[s] * Mathf.Clamp01(1f - d / sw[s]);
            }
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                float a = Mathf.Clamp01((ridge - v) * h / 3f);
                byte shade = (byte)(200 + 55 * Mathf.Clamp01(v / ridge));   // slightly lighter near the top
                px[y * w + x] = new Color32(shade, shade, shade, (byte)(a * 255));
            }
        }
        t.SetPixels32(px); t.Apply(false, true);
        return t;
    }

    // Seamless strip of kelp strands rising from the bottom.
    static Texture2D MakeKelpTexture(int w, int h, int seed)
    {
        System.Random rng = new System.Random(seed);
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[w * h];
        int strands = 5;
        for (int s = 0; s < strands; s++)
        {
            float x0 = (s + (float)rng.NextDouble() * 0.6f) / strands * w;
            float height = h * (0.45f + (float)rng.NextDouble() * 0.5f);
            float ph = (float)rng.NextDouble() * 6.283f, thick = 3f + (float)rng.NextDouble() * 3f;
            for (int y = 0; y < height; y++)
            {
                float k = y / height;
                float cx = x0 + Mathf.Sin(k * 5f + ph) * 10f * k;
                float half = thick * (1f - k * 0.6f);
                bool leaf = (y % 22) < 9;
                float leafW = leaf ? half + 7f * Mathf.Sin((y % 22) / 9f * Mathf.PI) * (1f - k * 0.3f) : half;
                for (int dx = -(int)leafW - 1; dx <= (int)leafW + 1; dx++)
                {
                    int x = ((int)cx + dx) % w; if (x < 0) x += w;
                    float a = Mathf.Clamp01(leafW + 0.5f - Mathf.Abs(dx));
                    int i = y * w + x;
                    byte na = (byte)Mathf.Max(px[i].a, a * 255);
                    px[i] = new Color32(255, 255, 255, na);
                }
            }
        }
        t.SetPixels32(px); t.Apply(false, true);
        return t;
    }
}
