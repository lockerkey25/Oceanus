using System.Collections.Generic;
using UnityEngine;

// Interactive 2D water surface.
//
// The surface is a row of columns joined by springs (the technique from the
// "Interactive 2D Water" tutorial), solved as a damped wave equation so ripples
// travel outward and settle. Two gentle sine waves are added on top for idle motion.
//
// It draws three generated meshes:
//   Body  : the ocean art, scrolling like the old tiles, with its top following the wave
//   Tint  : the blue underwater overlay, also clipped to the wave
//   Line  : a thin white line along the surface
//
// Fish (player, prey, predators) make splashes when they cross the surface, and
// small wakes when they swim just under it. Other scripts read the wave height with
// WaterSurface.SurfaceY(x, fallback), e.g. so the fish leaves the water at the
// actual wave and a dead fish bobs on it.
//
// Built by "Oceanus > Scene Setup (already done) > Set Up Water Surface", which fills in all the fields below.
[ExecuteAlways]
public class WaterSurface : MonoBehaviour
{
    public static WaterSurface Active { get; private set; }

    // Fired when a fish splashes through the surface: position, velocity, fish radius, entering
    // (true = diving in), is the player. WaterFX uses it for spray, droplets and bubbles.
    public static event System.Action<Vector2, Vector2, float, bool, bool> Crossed;
    // For things the water doesn't track itself (the bird): report a crossing so WaterFX splashes.
    public static void RaiseCrossed(Vector2 pos, Vector2 vel, float radius, bool entering, bool player) =>
        Crossed?.Invoke(pos, vel, radius, entering, player);

    [Header("Shape")]
    [Tooltip("World Y of the calm surface.")]
    public float restY = 3.15f;
    [Tooltip("World X where the water starts and ends. Make it wider than the camera can ever see.")]
    public float left = -30f;
    public float right = 20f;
    [Tooltip("Distance between spring columns. Smaller = smoother but more work. 0.04 minimum.")]
    public float columnSpacing = 0.1f;
    [Tooltip("Endless levels: the water window (Left to Right) slides along with the camera.")]
    public bool followCamera = false;
    [Tooltip("What the window follows. Empty = the main camera.")]
    public Transform followTarget;

    [Header("Springs")]
    [Tooltip("How fast ripples travel along the surface (units per second).")]
    public float waveSpeed = 3f;
    [Tooltip("Pull back toward calm. Higher = tighter, faster bobbing.")]
    public float stiffness = 40f;
    [Tooltip("How quickly ripples die out. Higher = calmer water.")]
    public float damping = 2.5f;
    [Tooltip("Largest distance the springs can move the surface up or down.")]
    public float maxDisplacement = 0.3f;

    [Header("Idle Waves")]
    public float idleAmplitude1 = 0.035f;
    public float idleWavelength1 = 3.2f;
    [Tooltip("Units per second. Negative moves left.")]
    public float idleSpeed1 = 0.5f;
    public float idleAmplitude2 = 0.02f;
    public float idleWavelength2 = 1.4f;
    public float idleSpeed2 = -0.8f;

    [Header("Splashes")]
    [Tooltip("Surface push per unit of the fish's vertical speed when it crosses the surface.")]
    public float splashStrength = 0.35f;
    [Tooltip("Splashes from leaving the water are this fraction of entering ones.")]
    [Range(0f, 1f)] public float exitSplashScale = 0.6f;
    [Tooltip("Cap on how hard a single splash can push the surface.")]
    public float maxSplashVelocity = 2.5f;
    [Tooltip("Slower crossings than this make no splash (stops a fish resting at the surface from fizzing).")]
    public float minSplashSpeed = 0.5f;
    [Tooltip("Splash width as a multiple of the fish's size.")]
    public float splashWidthScale = 1.5f;
    [Tooltip("Seconds before the same fish can splash again.")]
    public float splashCooldown = 0.25f;
    [Tooltip("How far past the surface a fish must go to count as in or out (avoids flicker).")]
    public float crossingBand = 0.04f;
    [Tooltip("Ripples from swimming just under the surface. 0 = off.")]
    public float wakeStrength = 0.6f;
    [Tooltip("How deep under the surface a fish still makes a wake.")]
    public float wakeDepth = 0.15f;
    [Tooltip("Splash sound volume for fish other than the player (only when on screen). 0 = silent.")]
    [Range(0f, 1f)] public float otherFishSplashVolume = 0.3f;

    [Header("Water Body (ocean art)")]
    [Tooltip("Off (default): the art stays still in the world and the wave works as a MASK over it, so the\n" +
             "pixel art isn't stretched or scrolled. On: the old look, where the art rides the wave and scrolls.")]
    public bool artFollowsWave = false;
    [Tooltip("The ocean background sprite, tiled along the water.")]
    public Sprite waterSprite;
    [Tooltip("World size of one tile of the art.")]
    public Vector2 tileSize = new Vector2(8.85f, 4.98f);
    [Tooltip("World X of the left edge of one tile when the game starts.")]
    public float tilePhase = 0f;
    [Tooltip("How fast the art scrolls. Positive = right.")]
    public float scrollSpeed = 0.1f;
    [Tooltip("World units cut off the top of the art, matching what the sky used to cover.")]
    public float trimTop = 0.04f;
    public string bodySortingLayer = "bg";
    public int bodySortingOrder = -40;

    [Header("Underwater Tint")]
    public bool showTint = true;
    public Color tintColor = new Color(0.012f, 0.325f, 0.773f, 0.298f);
    [Tooltip("World Y where the tint ends at the bottom.")]
    public float tintBottomY = -1.77f;
    public string tintSortingLayer = "overlay";
    public int tintSortingOrder = 0;

    [Header("Surface Line")]
    public Color lineColor = new Color(1f, 1f, 1f, 0.85f);
    [Tooltip("Thickness of the white line in world units (whole pixels, see Pixel Size). 0 = no line.")]
    public float lineWidth = 0.03f;
    [Tooltip("The surface is drawn in steps this big, so its edge is made of the same pixels as the fish (the fish's " +
             "art is 60 to a unit). Sharp edges, no smooth slopes. 0 = the old smooth curve.")]
    public float pixelSize = 1f / 60f;
    public string lineSortingLayer = "overlay";
    public int lineSortingOrder = 1;

    [Header("Rendering")]
    public Shader shader;

    // --- simulation ---
    private int count;
    private float spacing;
    private float[] displacement;
    private float[] velocity;
    private float[] acceleration;
    private float simTime;
    private float accumulator;
    private float scrollOffset;

    // --- rendering ---
    private MeshPart body, tint, line;
    private Material texturedMaterial, plainMaterial;

    // --- fish ---
    private class Body
    {
        public Transform transform;
        public Vector2 lastPosition;
        public bool inside;
        public float cooldown;
        public float radius;
    }
    private readonly List<Body> bodies = new List<Body>();
    private float refreshTimer;

    // ------------------------------------------------------------------ API

    // Wave height at x if a water surface exists, otherwise the fallback.
    public static float SurfaceY(float x, float fallback)
    {
        return Active != null ? Active.HeightAt(x) : fallback;
    }

    public float HeightAt(float x)
    {
        return restY + IdleAt(x) + DisplacementAt(x);
    }

    // Push the surface around x. Positive velocity lifts it, negative pushes it down.
    public void Splash(float x, float pushVelocity, float width)
    {
        if (displacement == null) return;

        pushVelocity = Mathf.Clamp(pushVelocity, -maxSplashVelocity, maxSplashVelocity);
        width = Mathf.Max(width, spacing);

        int from = Mathf.Max(0, Mathf.FloorToInt((x - width * 2f - left) / spacing));
        int to = Mathf.Min(count - 1, Mathf.CeilToInt((x + width * 2f - left) / spacing));
        for (int i = from; i <= to; i++)
        {
            float d = (left + i * spacing - x) / width;
            velocity[i] += pushVelocity * Mathf.Exp(-d * d * 2f);  // smooth bell shape, no sharp edges
        }
    }

    // ------------------------------------------------------------------ lifecycle

    void OnEnable()
    {
        Active = this;
        Setup();
    }

    void OnDisable()
    {
        if (Active == this) Active = null;
        Teardown();
    }

    void OnValidate()
    {
        columnSpacing = Mathf.Max(0.04f, columnSpacing);
        waveSpeed = Mathf.Max(0.1f, waveSpeed);
        maxDisplacement = Mathf.Max(0f, maxDisplacement);
        if (right < left + 1f) right = left + 1f;

        // Rebuild with the new settings (deferred: OnValidate can't create objects).
        if (isActiveAndEnabled) needsSetup = true;
    }
    private bool needsSetup;

    void Setup()
    {
        spacing = columnSpacing;
        count = Mathf.Max(2, Mathf.CeilToInt((right - left) / spacing) + 1);
        spacing = (right - left) / (count - 1);
        displacement = new float[count];
        velocity = new float[count];
        acceleration = new float[count];
        simTime = 0f;
        accumulator = 0f;
        scrollOffset = 0f;

        if (shader == null) shader = Shader.Find("Oceanus/Water");
        if (shader == null)
        {
            Debug.LogWarning("WaterSurface: the 'Oceanus/Water' shader is missing, so the water can't be drawn.");
            return;
        }

        texturedMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        if (waterSprite != null) texturedMaterial.mainTexture = waterSprite.texture;
        plainMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        body = new MeshPart("Water Body", transform, texturedMaterial, bodySortingLayer, bodySortingOrder);
        tint = new MeshPart("Water Tint", transform, plainMaterial, tintSortingLayer, tintSortingOrder);
        line = new MeshPart("Water Line", transform, plainMaterial, lineSortingLayer, lineSortingOrder);

        bodies.Clear();
        refreshTimer = 0f;
        Rebuild();
    }

    void Teardown()
    {
        body?.Destroy(); tint?.Destroy(); line?.Destroy();
        body = tint = line = null;
        DestroySafe(texturedMaterial);
        DestroySafe(plainMaterial);
        texturedMaterial = plainMaterial = null;
    }

    void Update()
    {
        if (needsSetup)
        {
            needsSetup = false;
            Teardown();
            Setup();
        }
        if (displacement == null) return;

        if (Application.isPlaying)
        {
            float dt = Time.deltaTime;
            if (followCamera) FollowCamera();
            scrollOffset = Mathf.Repeat(scrollOffset + scrollSpeed * dt, tileSize.x);
            TrackBodies(dt);
            Simulate(dt);
        }

        Rebuild();
    }

    // Endless levels: keep the water window centered on the camera. The springs live in
    // world space, so the window slides by whole columns, dropping the ones that leave on
    // one side and adding calm ones on the other. Ripples stay exactly where they were.
    void FollowCamera()
    {
        if (followTarget == null && Camera.main != null) followTarget = Camera.main.transform;
        if (followTarget == null) return;

        float width = right - left;
        float wantLeft = followTarget.position.x - width * 0.5f;
        int shift = Mathf.RoundToInt((wantLeft - left) / spacing);
        if (shift == 0) return;

        if (Mathf.Abs(shift) >= count)
        {
            System.Array.Clear(displacement, 0, count);  // jumped far: start calm
            System.Array.Clear(velocity, 0, count);
        }
        else if (shift > 0)
        {
            System.Array.Copy(displacement, shift, displacement, 0, count - shift);
            System.Array.Copy(velocity, shift, velocity, 0, count - shift);
            System.Array.Clear(displacement, count - shift, shift);
            System.Array.Clear(velocity, count - shift, shift);
        }
        else
        {
            int s = -shift;
            System.Array.Copy(displacement, 0, displacement, s, count - s);
            System.Array.Copy(velocity, 0, velocity, s, count - s);
            System.Array.Clear(displacement, 0, s);
            System.Array.Clear(velocity, 0, s);
        }

        left += shift * spacing;
        right = left + (count - 1) * spacing;
    }

    // ------------------------------------------------------------------ simulation

    // Fixed small steps keep the springs stable and identical at any frame rate.
    void Simulate(float dt)
    {
        if (dt <= 0f) return;

        // Step small enough that a ripple never crosses more than half a column per step.
        float step = Mathf.Min(1f / 120f, 0.5f * spacing / waveSpeed);
        accumulator = Mathf.Min(accumulator + dt, step * 12f);  // after a long hitch, skip ahead instead of stalling

        float c2 = waveSpeed * waveSpeed / (spacing * spacing);
        while (accumulator >= step)
        {
            accumulator -= step;
            simTime += step;

            for (int i = 0; i < count; i++)
            {
                // Ends are held flat; they're far off screen.
                float l = i > 0 ? displacement[i - 1] : 0f;
                float r = i < count - 1 ? displacement[i + 1] : 0f;
                float neighbors = l + r - 2f * displacement[i];
                acceleration[i] = c2 * neighbors - stiffness * displacement[i] - damping * velocity[i];
            }
            for (int i = 0; i < count; i++)
            {
                velocity[i] += acceleration[i] * step;
                displacement[i] = Mathf.Clamp(displacement[i] + velocity[i] * step, -maxDisplacement, maxDisplacement);
            }
        }
    }

    float IdleAt(float x)
    {
        float t = simTime;
        float w1 = idleWavelength1 > 0.01f ? Mathf.Sin(2f * Mathf.PI * (x - idleSpeed1 * t) / idleWavelength1) : 0f;
        float w2 = idleWavelength2 > 0.01f ? Mathf.Sin(2f * Mathf.PI * (x - idleSpeed2 * t) / idleWavelength2) : 0f;
        return idleAmplitude1 * w1 + idleAmplitude2 * w2;
    }

    float DisplacementAt(float x)
    {
        if (displacement == null) return 0f;
        float f = (x - left) / spacing;
        if (f <= 0f || f >= count - 1) return 0f;
        int i = (int)f;
        return Mathf.Lerp(displacement[i], displacement[i + 1], f - i);
    }

    // ------------------------------------------------------------------ fish

    void TrackBodies(float dt)
    {
        refreshTimer -= dt;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 1f;
            RefreshBodies();
        }
        if (dt <= 0f) return;

        for (int b = bodies.Count - 1; b >= 0; b--)
        {
            Body fish = bodies[b];
            if (fish.transform == null) { bodies.RemoveAt(b); continue; }

            Vector2 pos = fish.transform.position;
            Vector2 moved = pos - fish.lastPosition;
            fish.lastPosition = pos;
            fish.cooldown -= dt;

            if (moved.sqrMagnitude > 4f) continue;  // teleported (respawn/reload): no splash
            Vector2 vel = moved / dt;

            float relative = pos.y - HeightAt(pos.x);
            float width = fish.radius * splashWidthScale;

            if (fish.inside && relative > crossingBand)
            {
                fish.inside = false;  // leaving the water
                if (vel.y > minSplashSpeed && fish.cooldown <= 0f)
                {
                    Splash(pos.x, vel.y * splashStrength * exitSplashScale, width);
                    bool player = IsPlayer(fish.transform);
                    if (player) AudioManager.SfxRandom(Mathf.Clamp(0.4f + vel.y * 0.12f, 0.4f, 0.85f), "surface_out_1", "surface_out_2", "surface_out_3");
                    else if (otherFishSplashVolume > 0f && OnScreen(pos)) AudioManager.Sfx("splash_out", otherFishSplashVolume, 0.15f, 0.15f);
                    Crossed?.Invoke(pos, vel, fish.radius, false, player);
                    fish.cooldown = splashCooldown;
                }
            }
            else if (!fish.inside && relative < -crossingBand)
            {
                fish.inside = true;  // diving in
                if (vel.y < -minSplashSpeed && fish.cooldown <= 0f)
                {
                    Splash(pos.x, vel.y * splashStrength, width);
                    bool player = IsPlayer(fish.transform);
                    if (player) AudioManager.Sfx("surface_in", Mathf.Clamp(0.4f - vel.y * 0.12f, 0.4f, 0.85f), 0.08f, 0.2f);
                    else if (otherFishSplashVolume > 0f && OnScreen(pos)) AudioManager.Sfx("splash_in", otherFishSplashVolume, 0.15f, 0.15f);
                    Crossed?.Invoke(pos, vel, fish.radius, true, player);
                    fish.cooldown = splashCooldown;
                }
            }

            // Wake: swimming just under the surface drags it down a little behind the fish.
            if (fish.inside && wakeStrength > 0f)
            {
                float depth = -relative - fish.radius;
                if (depth < wakeDepth)
                {
                    float closeness = 1f - Mathf.Clamp01(depth / wakeDepth);
                    Splash(pos.x, -Mathf.Abs(vel.x) * wakeStrength * closeness * dt, width);
                }
            }
        }
    }

    static bool OnScreen(Vector2 p)
    {
        Camera c = Camera.main;
        if (c == null) return false;
        Vector3 v = c.WorldToViewportPoint(p);
        return v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    static bool IsPlayer(Transform t) => t != null && (t.GetComponent<PlayerMovement>() != null || t.GetComponent<PlayerMovement_chase>() != null);

    void RefreshBodies()
    {
        foreach (Component c in FindObjectsByType<PlayerMovement>()) AddBody(c);
        foreach (Component c in FindObjectsByType<PlayerMovement_chase>()) AddBody(c);  // NEW: the chase scene's player
        foreach (Component c in FindObjectsByType<Prey>()) AddBody(c);
        foreach (Component c in FindObjectsByType<Pred>()) AddBody(c);
    }

    void AddBody(Component c)
    {
        Transform t = c.transform;
        for (int i = 0; i < bodies.Count; i++)
            if (bodies[i].transform == t) return;

        Vector2 pos = t.position;
        bodies.Add(new Body
        {
            transform = t,
            lastPosition = pos,
            inside = pos.y < HeightAt(pos.x),
            radius = Mathf.Max(0.05f, TerrainBlocker.RadiusOf(c)),
        });
    }

    // ------------------------------------------------------------------ meshes

    // The columns the three meshes are drawn from: the smooth curve, or (Pixel Size) its heights rounded to
    // whole pixels, as long level runs joined by upright steps.
    readonly List<float> renderX = new List<float>(), renderH = new List<float>();
    float[] blockH = new float[0];
    float blockOrigin;
    int blockCount;

    void PrepareRender()
    {
        renderX.Clear(); renderH.Clear();
        float p = pixelSize;
        if (p <= 0f)
        {
            for (int i = 0; i < count; i++) { float x = left + i * spacing; renderX.Add(x); renderH.Add(HeightAt(x)); }
            return;
        }
        // The grid belongs to the world, not to the window that slides along in endless levels.
        blockOrigin = Mathf.Floor(left / p) * p;
        int n = Mathf.Max(1, Mathf.CeilToInt((right - blockOrigin) / p));
        blockCount = n;
        if (blockH.Length < n) blockH = new float[n];
        for (int b = 0; b < n; b++)
            blockH[b] = restY + Mathf.Round((HeightAt(blockOrigin + (b + 0.5f) * p) - restY) / p) * p;
        int start = 0;
        for (int b = 1; b <= n; b++)
        {
            if (b < n && blockH[b] == blockH[start]) continue;
            renderX.Add(blockOrigin + start * p); renderH.Add(blockH[start]);
            renderX.Add(blockOrigin + b * p); renderH.Add(blockH[start]);
            start = b;
        }
    }

    // The height the meshes use at x (the same stepped surface).
    float RenderHeightAt(float x)
    {
        if (pixelSize <= 0f || blockH.Length == 0) return HeightAt(x);
        return blockH[Mathf.Clamp(Mathf.FloorToInt((x - blockOrigin) / pixelSize), 0, blockCount - 1)];
    }

    float LineThickness => pixelSize > 0f ? Mathf.Max(1, Mathf.Round(lineWidth / pixelSize)) * pixelSize : lineWidth;

    void Rebuild()
    {
        if (body == null) return;
        PrepareRender();
        BuildBody();
        if (showTint) BuildStrip(tint, tintColor, y => tintBottomY);
        else tint.Clear();
        if (lineWidth > 0f) BuildStrip(line, lineColor, y => y - LineThickness);
        else line.Clear();
    }

    // Ocean art: tiles laid edge to edge and scrolling. The art's top is pinned to the
    // wave and its bottom stays put, so the drawn waves ride the surface. Columns are
    // split at tile edges so each tile maps to the full sprite (no texture repeat needed).
    void BuildBody()
    {
        body.Begin();
        if (waterSprite == null || tileSize.x <= 0f || tileSize.y <= trimTop) { body.End(); return; }

        Vector2[] uvs = waterSprite.uv;
        float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
        foreach (Vector2 uv in uvs)
        {
            uMin = Mathf.Min(uMin, uv.x); uMax = Mathf.Max(uMax, uv.x);
            vMin = Mathf.Min(vMin, uv.y); vMax = Mathf.Max(vMax, uv.y);
        }
        float visible = (tileSize.y - trimTop) / tileSize.y;
        float vTop = vMin + (vMax - vMin) * visible;
        float bottomY = restY - (tileSize.y - trimTop);

        float tileW = tileSize.x;
        float phase = tilePhase + (artFollowsWave ? scrollOffset : 0f);
        float visibleH = tileSize.y - trimTop;
        // Mask mode: texture V comes from the world height, so a wave only reveals/hides art.
        float VFor(float topY) => artFollowsWave ? vTop
            : Mathf.Clamp(Mathf.LerpUnclamped(vMin, vTop, (topY - bottomY) / visibleH), vMin, vMax);
        float nextEdge = phase + Mathf.Ceil((left - phase) / tileW) * tileW;

        for (int i = 0; i < renderX.Count; i++)
        {
            float x = renderX[i];

            // Tile edges between this column and the previous one get two columns at the
            // same spot: one ending the left tile, one starting the right tile.
            while (nextEdge <= x)
            {
                if (nextEdge > left)
                {
                    float h = RenderHeightAt(nextEdge);
                    body.AddColumn(nextEdge, h, bottomY, uMax, VFor(h), vMin, Color.white);
                    body.AddColumn(nextEdge, h, bottomY, uMin, VFor(h), vMin, Color.white);
                }
                nextEdge += tileW;
            }

            // Measured from the tile edge placed above (not a separate Floor), so a rounding difference can never
            // put a column just past an edge on the wrong tile: that squeezed a whole tile into a sliver and
            // flashed as lines now and then (Reef and bird stage).
            float local = Mathf.Clamp01((x - (nextEdge - tileW)) / tileW);
            float u = Mathf.Lerp(uMin, uMax, local);
            float hx = renderH[i];
            body.AddColumn(x, hx, bottomY, u, VFor(hx), vMin, Color.white);
        }
        body.End();
    }

    void BuildStrip(MeshPart part, Color color, System.Func<float, float> bottomFor)
    {
        part.Begin();
        for (int i = 0; i < renderX.Count; i++)
        {
            float top = renderH[i];
            part.AddColumn(renderX[i], top, bottomFor(top), 0.5f, 1f, 0f, color);
        }
        part.End();
    }

    static void DestroySafe(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }

    // One generated mesh, rebuilt every frame from columns (top + bottom vertex each).
    private class MeshPart
    {
        readonly GameObject go;
        readonly Transform owner;
        readonly Mesh mesh;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();

        public MeshPart(string name, Transform owner, Material material, string sortingLayer, int sortingOrder)
        {
            this.owner = owner;

            // Not saved with the scene: it's regenerated whenever the water turns on.
            go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(owner, false);

            mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Begin()
        {
            vertices.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear();
        }

        public void AddColumn(float x, float topY, float bottomY, float u, float vTop, float vBottom, Color color)
        {
            int index = vertices.Count;
            vertices.Add(owner.InverseTransformPoint(new Vector3(x, topY, 0f)));
            vertices.Add(owner.InverseTransformPoint(new Vector3(x, bottomY, 0f)));
            uvs.Add(new Vector2(u, vTop));
            uvs.Add(new Vector2(u, vBottom));
            colors.Add(color);
            colors.Add(color);

            if (index >= 2)  // quad joining this column to the previous one
            {
                triangles.Add(index - 2); triangles.Add(index); triangles.Add(index - 1);
                triangles.Add(index - 1); triangles.Add(index); triangles.Add(index + 1);
            }
        }

        public void End()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
        }

        public void Clear()
        {
            Begin();
            End();
        }

        public void Destroy()
        {
            DestroySafe(mesh);
            DestroySafe(go);
        }
    }
}