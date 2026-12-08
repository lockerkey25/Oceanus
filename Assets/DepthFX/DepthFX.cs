using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PROTOTYPE depth + atmosphere kit for 2D underwater scenes. Everything is built at runtime
// from code (no art needed yet), under this object, so it's fully reversible:
//   - untick this component (or a feature below) to turn it off,
//   - or run Oceanus > Scene Setup (already done) > Visual FX > Remove Depth FX From Open Scene to delete it.
// Added by Oceanus > Scene Setup (already done) > Visual FX > Add Depth FX To Open Scene. Nothing else in the scene is changed,
// except the Global Light 2D's intensity while playing (restored when this is disabled).
//
// Features:
//   Parallax ridges  : 3 far rock silhouettes, tinted toward the water colour (atmospheric depth).
//   Foreground kelp  : dark strands in front of the fish, moving faster than the world.
//   God rays         : light shafts from the surface, fading with depth.
//   Caustics         : rippling light in world space near the surface.
//   Depth tint       : the whole screen gets darker/bluer the deeper the camera goes.
//   Marine snow      : see-through bubbles drifting up at two depths (specks read as microplastics).
//   Diver light      : a Light2D on the player that matters more the deeper you go (uses normal maps
//                      on sprites that have them, see Oceanus > Art Tools > Normal Maps).
[DisallowMultipleComponent]
public class DepthFX : MonoBehaviour
{
    [Header("Shaders (assigned by the setup menu so builds include them)")]
    public Shader layerShader;
    public Shader raysShader;
    public Shader causticsShader;
    public Shader tintShader;
    public Shader particleShader;
    public Shader planeShader;
    public Shader occluderShader;
    public Shader layersShader;
    public Shader distortionShader;

    [Header("World")]
    [Tooltip("Water surface height. Read from WaterSurface if there is one.")]
    public float surfaceY = 3.15f;
    [Tooltip("Deepest point of the level (the depth tint is full here).")]
    public float floorY = -23f;
    public Color waterColor = new Color(0.08f, 0.42f, 0.62f, 1f);
    public Color deepColor = new Color(0.16f, 0.30f, 0.55f, 1f);

    [Header("Features")]
    [Tooltip("The water's surface drawn as a plane in perspective behind the play area (the main depth cue).")]
    public bool surfacePlane = true;
    [Tooltip("Old procedural rock silhouettes (blurry; off by default, kept for reference).")]
    public bool parallaxRidges = false;
    [Tooltip("Dark procedural kelp in front of the fish (prototype; off by default).")]
    public bool foregroundKelp = false;
    [Tooltip("Under the water line the picture wobbles a little, like looking through moving water (whole-pixel steps).")]
    public bool waterDistortion = true;
    [Range(0f, 0.01f)] public float distortionStrength = 0.0007f;
    public bool godRays = true;
    public bool caustics = true;
    public bool depthTint = true;
    [Tooltip("Small see-through bubbles drifting up. (Switched off everywhere for now: AmbientBubbles.)")]
    public bool marineSnow = false;
    static readonly bool AmbientBubbles = false;     // the user: no drifting particles or bubbles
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

    [Header("Surface plane (perspective)")]
    [Tooltip("How far away the horizon is: smaller = farther (the plane squeezes closer to the camera height).")]
    [Range(0.03f, 0.6f)] public float planeHorizon = 0.12f;
    [Tooltip("Underside colour seen from below; alpha = strength.")]
    public Color planeUnderColor = new Color(0.72f, 0.92f, 1f, 0.38f);
    public float planeRippleSize = 1f;
    [Tooltip("Lay the ocean pixel art (the Water Surface sprite) on the plane in perspective. Off = procedural ripples.")]
    public bool planeUsesWaterArt = true;
    [Tooltip("Sorting layer for the plane (empty = the back layer). The canister menu draws it over its backdrop's water.")]
    public string planeSortingLayer = "";
    public int planeOrder = -35;
    [Tooltip("0 = plain water fills everything below the horizon (stages). >0 = fade out below the horizon so a backdrop shows.")]
    [Range(0f, 1f)] public float planeBelowFade = 0f;
    [Tooltip("The surface art slowly drifts, world units per second (0 = still).")]
    public float planeDrift = 0f;
    [System.NonSerialized] public float planeAlpha = 1f;          // the layered sea faded out (the bird stage's ending)
    [System.NonSerialized] public float planeBlur;                // far sea softened this much (world units); 0 = sharp
    public const float StageBlur = 0.032f;                        // what the Reef and the bird stage use
    [System.NonSerialized] public Color planeGrade = Color.clear;   // surface art pulled toward rgb by a (the menu's looks)

    [Header("Light")]
    [Range(0f, 2f)] public float raysIntensity = 0.25f;
    [Tooltip("The terrain where a ray lands is lit too (a bright pool on the floor). 0 = off. Needs Ray Shadows, which draws the terrain mask.")]
    [Range(0f, 3f)] public float raysFloorGlow = 1.4f;
    [Tooltip("Tint of the shafts. Never pure white: the light has travelled through water.")]
    public Color raysColor = new Color(0.42f, 0.74f, 0.98f, 1f);
    [Tooltip("Sorting layer for the god rays. Empty = the front layer (over everything). The canister menu puts them behind the can.")]
    public string raysSortingLayer = "";
    public int raysOrder = 20;
    [Tooltip("How much the god rays fade as the camera goes deeper (0 = never).")]
    [Range(0f, 1f)] public float raysDepthFade = 0.85f;
    [Tooltip("Rays spread out from one light above the screen (dramatic) instead of falling in parallel.")]
    public bool raysFan = false;
    [Tooltip("Where the light is, as a fraction of the screen (y above 1 = above the top edge).")]
    public Vector2 raysSource = new Vector2(0.62f, 1.25f);
    [Tooltip("Half the fan's spread, in radians.")]
    public float raysFanWidth = 0.9f;
    [Range(0f, 2f)] public float raysSourceGlow = 0f;
    [Tooltip("Light focusing from the live pixel waves where each ray comes through the surface.")]
    [Range(0f, 40f)] public float raysWaveFocus = 12f;
    [Tooltip("God-ray pixel size in world units (0 = smooth). 1/30 is about the art's pixel size.")]
    public float raysPixel = 1f / 30f;
    [Tooltip("Rays are blocked by terrain (named colliders below) and by registered sprites (the menu's can), casting shadow shafts.")]
    public bool rayShadows = true;
    [Range(0f, 20f)] public float rayShadowDensity = 7f;
    [Tooltip("Shadow mask height in pixels (low = chunkier, cheaper).")]
    public int shadowMaskHeight = 180;
    public enum MaskFlip { Auto, Flip, NoFlip }
    [Tooltip("The ray-shadow mask comes out upside down on Metal / Direct3D. Auto flips it there. If shadows or the floor glow ever show a mirrored copy of the rocks, try the other setting.")]
    public MaskFlip maskFlip = MaskFlip.Auto;
    [Tooltip("GameObjects whose colliders block the light (the Reef's terrain is 'Rock Collider').")]
    public string[] occluderColliders = { "Rock Collider" };
    [Tooltip("Sprites (by object name) that block the light by their painted shape. When any is found the glow and shadows follow the art " +
             "exactly, and the collider shapes above are not used (they never matched the painted rock).")]
    public string[] occluderSprites = { "ReefMaze_Rock_0_0", "ReefMaze_Rock_1_0", "ReefMaze_Rock_2_0", "ReefMaze_Rock_L_0" };
    readonly List<Renderer> mySpriteOccluders = new List<Renderer>();
    [Tooltip("Underwater fog on the surface plane: the further away (and the deeper you are), the more it fades. 0 = none.")]
    [Range(0f, 1f)] public float planeWaterFog = 0f;
    [Tooltip("Build the surface from LAYERS (slices of the ocean art at their own pixel size, like a classic pixel-art\n" +
             "ocean level) instead of one stretched image. Off = the older stretched plane.")]
    public bool surfaceLayers = true;
    [Range(2, 16)] public int surfaceSlices = 8;
    [Tooltip("How much the far slices fade into the water colour.")]
    [Range(0f, 1f)] public float surfaceLayerFog = 0.55f;

    [Header("Layered terrain (generated pixel-art rock layers behind the play area)")]
    public bool layeredTerrain = false;
    [Tooltip("World height the rock layers stand on (the chase ground is about -1).")]
    public float terrainBaseline = -1f;
    [Tooltip("Depth of each layer, far to near (0 = stuck to the camera, 1 = moves with the world).")]
    public float[] terrainDepths = { 0.3f, 0.48f, 0.66f };
    [Tooltip("How much each layer fades into the water, far to near.")]
    public float[] terrainFog = { 0.62f, 0.42f, 0.24f };
    [Tooltip("Tallest rock in each layer, world units, far to near.")]
    public float[] terrainHeights = { 3.2f, 2.6f, 2.0f };
    public int terrainOrder = -30;
    [Tooltip("Makes the surface art undulate (playtest: waves should look wavy, not boxy). 0 = still.")]
    [Range(0f, 0.2f)] public float planeWarp = 0.06f;
    [Tooltip("Smooth (filtered) surface art instead of hard pixel blocks.")]
    public bool planeSmooth = true;
    [Tooltip("Scales the scene's Global Light 2D (lower = darker, more dramatic light).")]
    [Range(0f, 1.5f)] public float globalLightScale = 1f;
    [Tooltip("A cone of real 2D light from the ray source, lighting every lit sprite under it.")]
    public bool spotLight = false;
    [Range(0f, 4f)] public float spotIntensity = 1.4f;
    public Color spotColor = new Color(0.80f, 0.95f, 1f);
    [Tooltip("Spot half-angle in degrees.")]
    public float spotAngle = 42f;
    [Range(0f, 1f)] public float causticsIntensity = 0.12f;
    [Tooltip("Depth tint strength at the floor (0 at the surface).")]
    [Range(0f, 1f)] public float maxTint = 0.75f;
    [Tooltip("Global Light 2D intensity at the floor, as a fraction of its normal value.")]
    [Range(0f, 1f)] public float globalLightAtFloor = 0.55f;
    public float diverLightRadius = 4.5f;
    public float diverLightIntensityAtFloor = 1.1f;
    [Tooltip("The god rays light the player fish when it swims through one (uses its normal maps).")]
    public bool raysLightFish = true;
    [Range(0f, 4f)] public float raysFishLight = 1.6f;
    public Color raysFishColor = new Color(0.85f, 0.97f, 1f);
    [Tooltip("Always-on light from above on the player fish, so its normal maps give it shape even between rays.")]
    [Range(0f, 2f)] public float fishKeyLight = 0.7f;
    [Tooltip("How high the fish light sits over the sprite. Lower = more raking, more visible shape.")]
    [Range(0.1f, 3f)] public float fishLightHeight = 0.5f;
    public string frontSortingLayer = "overlay";
    [System.NonSerialized] public Vector2 causticsDrift;      // set by a scene whose water goes by (the whale's)

    // ------------------------------------------------------------------ runtime
    Camera cam;
    readonly List<Layer> layers = new List<Layer>();
    Transform raysQuad, causticsQuad, tintQuad, planeQuad, distortQuad;
    Material distortMat;
    Transform floorLightQuad;      // the rays' light on sand and rock, on its own quad behind the corals
    Material floorLightMat;
    Material raysMat, causticsMat, tintMat, planeMat;
    ParticleSystem snowFar, snowNear;
    Light2D globalLight, diver, spot;

    // ---- ray shadows: sprites that block the light (e.g. the menu's can) register here
    static readonly List<Renderer> extraOccluders = new List<Renderer>();
    public static void AddOccluder(Renderer r) { if (r != null && !extraOccluders.Contains(r)) extraOccluders.Add(r); }
    public static void RemoveOccluder(Renderer r) { extraOccluders.Remove(r); }
    readonly List<Mesh> occluderMeshes = new List<Mesh>();
    Material occMat;
    RenderTexture shadowRT;
    CommandBuffer occCmd;
    float globalLightBase = 1f;
    Transform player;

    class Layer
    {
        public Transform t; public Material m; public float depth; public float topY; public float tileWorld; public bool foreground;
        public bool terrain; public float heightWorld;
    }

    Vector2 mouseOffset;

    float steadySize;     // the zoom the god rays' pattern is measured at
    void OnEnable()
    {
        if (!VisualSettings.DepthFXOn) return;   // switched off project-wide (Oceanus > Visual Effects)
        if (gameObject.scene.name == SceneFlow.Game) planeBlur = StageBlur;     // the Reef's distance is soft
        cam = Camera.main;
        steadySize = cam != null ? cam.orthographicSize : 0f;     // the scene's own zoom, before anything moves it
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
        foreach (Mesh m in occluderMeshes) if (m != null) Destroy(m);
        occluderMeshes.Clear();
        foreach (Renderer r in mySpriteOccluders) RemoveOccluder(r);
        mySpriteOccluders.Clear();
        if (shadowRT != null) { shadowRT.Release(); shadowRT = null; }
        occCmd?.Release(); occCmd = null;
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

        if (layeredTerrain && layerShader != null)
            for (int i = 0; i < terrainDepths.Length; i++)
            {
                float hW = i < terrainHeights.Length ? terrainHeights[i] : 2.5f;
                const float px = 1f / 30f;                                   // art pixel, world units
                int texH = Mathf.Max(16, Mathf.RoundToInt(hW / px)), texW = 1024;
                Texture2D tex = MakeTerrainTexture(texW, texH, 300 + i * 53, i, terrainDepths.Length);
                Material m = new Material(layerShader) { mainTexture = tex };
                m.SetColor("_Color", Color.white);
                m.SetColor("_FogColor", waterColor);
                m.SetFloat("_Fog", i < terrainFog.Length ? terrainFog[i] : 0.4f);
                m.SetFloat("_Sway", 0f);
                Transform t = MakeQuad("Rock Layer " + i, m, backSortingLayer, terrainOrder + i);
                layers.Add(new Layer { t = t, m = m, depth = terrainDepths[i], tileWorld = texW * px, terrain = true, heightWorld = texH * px });
            }

        if (surfaceLayers && layersShader == null) layersShader = Shader.Find("Oceanus/DepthFX/SurfaceLayers");
        Shader surfShader = surfaceLayers && layersShader != null ? layersShader : planeShader;
        if (surfacePlane && surfShader != null)
        {
            planeMat = new Material(surfShader);
            // Behind the fish and terrain, in front of the sky (bg -50) and the water art (bg -40).
            planeQuad = MakeQuad("Surface Plane", planeMat, string.IsNullOrEmpty(planeSortingLayer) ? backSortingLayer : planeSortingLayer, planeOrder);
        }

        if (caustics && causticsShader != null)
        {
            causticsMat = new Material(causticsShader);
            causticsMat.SetFloat("_Intensity", causticsIntensity);
            causticsMat.SetFloat("_SurfaceY", surfaceY);
            causticsQuad = MakeQuad("Caustics", causticsMat, frontSortingLayer, 10);
        }
        if (waterDistortion && VisualSettings.WaterFXOn)
        {
            if (distortionShader == null) distortionShader = Resources.Load<Shader>("Shaders/OceanusDistortion") ?? Shader.Find("Oceanus/DepthFX/Distortion");
            if (distortionShader != null)
            {
                distortMat = new Material(distortionShader);
                distortQuad = MakeQuad("Water Distortion", distortMat, frontSortingLayer, -2000);   // first on the overlay layer
            }
        }
        if (godRays && raysShader != null)
        {
            raysMat = new Material(raysShader);
            raysMat.SetFloat("_Intensity", raysIntensity);
            raysMat.SetColor("_Color", raysColor);
            raysQuad = MakeQuad("God Rays", raysMat, string.IsNullOrEmpty(raysSortingLayer) ? frontSortingLayer : raysSortingLayer, raysOrder);
            // In the swimming stages the pool of light on the ground is drawn just above the ground's own
            // art, so corals, plants and fish stand in front of it instead of being washed over.
            floorLightMat = null; floorLightQuad = null;
            bool hasGround = gameObject.scene.name == SceneFlow.Game || gameObject.scene.name == SceneFlow.Chase;
            if (rayShadows && raysFloorGlow > 0f && hasGround && string.IsNullOrEmpty(raysSortingLayer))
            {
                floorLightMat = new Material(raysShader);
                floorLightQuad = MakeQuad("God Rays Floor Light", floorLightMat, "terrain", 1);
            }
            if (rayShadows)
            {
                if (occluderShader == null) occluderShader = Shader.Find("Oceanus/DepthFX/Occluder");
                if (occluderShader != null) occMat = new Material(occluderShader);
                occCmd = new CommandBuffer { name = "DepthFX ray shadows" };
                foreach (string n in occluderSprites)
                {
                    GameObject go = string.IsNullOrEmpty(n) ? null : GameObject.Find(n);
                    SpriteRenderer sr = go != null ? go.GetComponent<SpriteRenderer>() : null;
                    if (sr == null || sr.sprite == null) continue;
                    mySpriteOccluders.Add(sr);
                    AddOccluder(sr);
                }
                foreach (string n in mySpriteOccluders.Count > 0 ? new string[0] : occluderColliders)
                {
                    GameObject go = string.IsNullOrEmpty(n) ? null : GameObject.Find(n);
                    if (go == null) continue;
                    foreach (Collider2D col in go.GetComponents<Collider2D>())
                    {
                        Mesh m = col.CreateMesh(false, false);   // world space
                        if (m != null) occluderMeshes.Add(m);
                    }
                }
            }
        }
        if (depthTint && tintShader != null)
        {
            tintMat = new Material(tintShader);
            tintMat.SetColor("_Color", deepColor);
            tintQuad = MakeQuad("Depth Tint", tintMat, frontSortingLayer, 30);
        }

        if (marineSnow && AmbientBubbles && particleShader != null)
        {
            snowFar = MakeBubbles("Bubbles (far)", backSortingLayer, backSortingOrder + 10, 0.1f, 0.3f, 4f);
            snowNear = MakeBubbles("Bubbles (near)", frontSortingLayer, 3, 0.16f, 0.4f, 1.4f);
        }

        if (spotLight)
        {
            GameObject sg = new GameObject("Spot Light (rays)");
            sg.transform.SetParent(transform, false);
            spot = sg.AddComponent<Light2D>();
            spot.lightType = Light2D.LightType.Point;
            spot.pointLightInnerAngle = spotAngle * 0.8f;
            spot.pointLightOuterAngle = spotAngle * 2f;
            spot.pointLightInnerRadius = 0.5f;
            spot.falloffIntensity = 0.6f;
            spot.color = spotColor;
            spot.intensity = spotIntensity;
            int[] allLayers = new int[SortingLayer.layers.Length];
            for (int i = 0; i < allLayers.Length; i++) allLayers[i] = SortingLayer.layers[i].id;
            spot.targetSortingLayers = allLayers;
            var nf = typeof(Light2D).GetField("m_NormalMapQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (nf != null) nf.SetValue(spot, Light2D.NormalMapQuality.Accurate);
            var nd = typeof(Light2D).GetField("m_NormalMapDistance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (nd != null) nd.SetValue(spot, 1.5f);
        }

        foreach (Light2D l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global) { globalLight = l; globalLightBase = l.intensity; break; }

        if (diverLight || raysLightFish)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
            else { PlayerMovement_chase pc = FindAnyObjectByType<PlayerMovement_chase>(); if (pc != null) player = pc.transform; }
            if (player != null)
            {
                GameObject g = new GameObject("Diver Light");
                g.transform.SetParent(transform, false);
                diver = g.AddComponent<Light2D>();
                diver.lightType = Light2D.LightType.Point;
                diver.pointLightOuterRadius = diverLight ? diverLightRadius : 1.8f;   // rays only: a small, local light
                diver.pointLightInnerRadius = 0.3f;
                diver.falloffIntensity = 0.7f;
                diver.color = new Color(0.85f, 0.95f, 1f);
                diver.intensity = 0f;
                int[] all = new int[SortingLayer.layers.Length];
                for (int i = 0; i < all.Length; i++) all[i] = SortingLayer.layers[i].id;
                // Only the fish's own sorting layer: lighting every layer made a glowing halo on the sky
                // behind the fish whenever it jumped out of the water.
                SpriteRenderer psr = player.GetComponentInChildren<SpriteRenderer>();
                diver.targetSortingLayers = psr != null ? new[] { psr.sortingLayerID } : all;
                // Use sprite normal maps (the setting is serialized-only, so set it by reflection).
                var f = typeof(Light2D).GetField("m_NormalMapQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) f.SetValue(diver, Light2D.NormalMapQuality.Accurate);
                // Keep the light low over the sprite (default 3 = almost straight on, which reads flat),
                // so it rakes across the fish and the normal map's shape shows.
                var fd = typeof(Light2D).GetField("m_NormalMapDistance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fd != null) fd.SetValue(diver, fishLightHeight);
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

    ParticleSystem MakeBubbles(string name, string sortLayer, int order, float size, float alpha, float rate)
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
        vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f); vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.28f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 0.3f; noise.scrollSpeed = 0.2f;
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = new Material(particleShader);
        r.sharedMaterial.SetFloat("_Bubble", 1f);
        r.sortingLayerName = sortLayer;
        r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    static void Follow(ParticleSystem bubbles, Vector3 cp, float surface)
    {
        if (bubbles == null) return;
        bubbles.transform.position = new Vector3(cp.x, cp.y, 0f);
        bubbles.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_SurfaceY", surface);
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
            if (l.terrain)
            {
                // Native pixel size (quad = texture size), standing on the baseline; far layers move less.
                float lh = l.heightWorld;
                float yC = Mathf.LerpUnclamped(cp.y, terrainBaseline + lh * 0.5f, l.depth);
                yC = Mathf.Min(yC, surfaceY - 0.4f - lh * 0.5f);
                float mpT = mouseParallax * Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(l.depth));
                l.t.position = new Vector3(cp.x, yC - mouseOffset.y * mpT * 0.5f, 0f);
                l.t.localScale = new Vector3(w * 1.1f, lh, 1f);
                l.m.mainTextureScale = new Vector2(w * 1.1f / l.tileWorld, 1f);
                l.m.SetFloat("_ScrollX", (cp.x * l.depth + mouseOffset.x * mpT) / l.tileWorld);
                continue;
            }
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

        if (distortQuad != null)
        {
            distortQuad.position = new Vector3(cp.x, cp.y, 0f); distortQuad.localScale = new Vector3(w * 1.02f, h * 1.02f, 1f);
            distortMat.SetFloat("_Strength", distortionStrength);
            distortMat.SetFloat("_SurfaceY", surfaceY);
        }
        if (causticsQuad != null)
        {
            causticsMat.SetVector("_Drift", causticsDrift);
            causticsQuad.position = new Vector3(cp.x, cp.y, 0f); causticsQuad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f);
            if (raysQuad == null && planeQuad == null) UpdateWaveTexture(cp.x - w * 1.5f, w * 3f);   // else done below
        }
        if (raysQuad != null)
        {
            // Anchored to the surface; visible while the surface region is near the view.
            // A little above the calm surface, so wave crests get light too (the shader cuts it at the wave).
            float top = Mathf.Min(surfaceY + 0.6f, cp.y + h * 0.5f);
            float rh = h * 1.1f;
            raysQuad.position = new Vector3(cp.x, top - rh * 0.5f, 0f);
            raysQuad.localScale = new Vector3(w * 1.2f, rh, 1f);
            raysMat.SetFloat("_ScrollX", 0f);
            if (steadySize <= 0f) steadySize = cam.orthographicSize;
            raysMat.SetFloat("_PatternWidth", steadySize * 2f * cam.aspect * 1.2f);     // the rays hold still through zooms
            raysMat.SetColor("_Color", raysColor);
            raysMat.SetFloat("_Intensity", raysIntensity * (1f - depth01 * raysDepthFade));
            raysMat.SetFloat("_Fan", raysFan ? 1f : 0f);
            raysMat.SetVector("_Source", new Vector4(raysSource.x, raysSource.y, 0f, 0f));
            raysMat.SetFloat("_FanWidth", raysFanWidth);
            raysMat.SetFloat("_Aspect", (w * 1.2f) / rh);
            raysMat.SetFloat("_SourceGlow", raysSourceGlow);
            float sx = cp.x - w * 0.6f + w * 1.2f * raysSource.x, sy = (top - rh) + rh * raysSource.y;
            Vector3 svp = cam.WorldToViewportPoint(new Vector3(sx, sy, 0f));
            raysMat.SetVector("_SourceW", new Vector4(sx, sy, 0f, 0f));
            raysMat.SetVector("_SourceS", new Vector4(svp.x, svp.y, 0f, 0f));
            raysMat.SetVector("_QuadRect", new Vector4(cp.x - w * 0.6f, top - rh, w * 1.2f, rh));
            raysMat.SetFloat("_SurfaceY", surfaceY);
            raysMat.SetFloat("_PixelWorld", raysPixel);
            raysMat.SetFloat("_WaveFocus", raysWaveFocus);
            raysMat.SetFloat("_ShadowDensity", rayShadowDensity);
            raysMat.SetFloat("_FloorGlow", raysFloorGlow * 0.32f);   // not faded by depth: the floor is always deep
            bool shadows = rayShadows && occMat != null && RenderShadowMask(w, h);
            raysMat.SetFloat("_ShadowOn", shadows ? 1f : 0f);
            if (shadows) raysMat.SetTexture("_ShadowMask", shadowRT);
            raysMat.SetFloat("_MaskFlip", maskFlip == MaskFlip.Auto ? (SystemInfo.graphicsUVStartsAtTop ? 1f : 0f) : (maskFlip == MaskFlip.Flip ? 1f : 0f));
            raysMat.SetVector("_MaskRect", new Vector4(cp.x - w * 0.5f, cp.y - h * 0.5f, w, h));
            UpdateWaveTexture(cp.x - w * 1.5f, w * 3f);
            if (floorLightMat != null)
            {
                // The same light, split in two: the ground pool only here, everything else in front.
                floorLightMat.CopyPropertiesFromMaterial(raysMat);
                floorLightMat.SetFloat("_Intensity", 0f);
                floorLightMat.SetFloat("_SourceGlow", 0f);
                raysMat.SetFloat("_FloorGlow", 0f);
                floorLightQuad.position = raysQuad.position;
                floorLightQuad.localScale = raysQuad.localScale;
            }
            if (spot != null)
            {
                // Sit at the ray source, pointing straight down (a point light shines along its up axis).
                spot.transform.position = new Vector3(sx, sy, 0f);
                spot.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
                spot.pointLightOuterRadius = (sy - (cp.y - h * 0.5f)) * 1.15f;
                spot.intensity = spotIntensity * (0.92f + 0.08f * Mathf.Sin(Time.time * 0.9f));   // breathes with the rays
            }
        }
        if (planeQuad != null)
        {
            planeQuad.position = new Vector3(cp.x, cp.y, 0f);
            planeQuad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f);
            // A still camera (menus) still gets a little perspective shift from the mouse.
            Vector2 look = mouseOffset * mouseParallax * 0.6f;
            planeMat.SetVector("_CamPos", new Vector4(cp.x + look.x, cp.y + look.y, 0f, 0f));
            planeMat.SetFloat("_SurfaceY", surfaceY);
            if (raysQuad == null) UpdateWaveTexture(cp.x - w * 1.5f, w * 3f);
            planeMat.SetFloat("_WaterFog", planeWaterFog);
            planeMat.SetFloat("_Warp", planeWarp);
            planeMat.SetFloat("_Smooth", planeSmooth ? 1f : 0f);
            planeMat.SetFloat("_Far", planeHorizon);
            planeMat.SetColor("_UnderColor", planeUnderColor);
            planeMat.SetFloat("_Ripple", planeRippleSize);
            planeMat.SetFloat("_BelowFade", planeBelowFade);
            planeMat.SetFloat("_Alpha", planeAlpha);
            planeMat.SetFloat("_DepthBlur", planeBlur);
            planeMat.SetFloat("_Drift", planeDrift);
            // Use the ocean pixel art (WaterSurface's sprite) as the plane's texture when there is one.
            WaterSurface ws = WaterSurface.Active;
            planeMat.SetFloat("_Slices", surfaceSlices);
            planeMat.SetFloat("_LayerFog", surfaceLayerFog);
            planeMat.SetColor("_FogColor", waterColor);
            planeMat.SetColor("_Grade", planeGrade);
            if (ws != null && ws.waterSprite != null)
                planeMat.SetVector("_ArtSize", new Vector4(ws.waterSprite.textureRect.width, ws.waterSprite.textureRect.height, 0f, 0f));
            // The layered surface needs the ocean art; without it, hide it rather than draw white slices.
            bool layered = planeMat.shader == layersShader;
            planeQuad.gameObject.SetActive(!layered || (ws != null && ws.waterSprite != null));
            if ((planeUsesWaterArt || layered) && ws != null && ws.waterSprite != null)
            {
                Sprite sp = ws.waterSprite; Texture2D tex = sp.texture; Rect r = sp.textureRect;
                planeMat.SetTexture("_MainTex", tex);
                planeMat.SetVector("_UVRect", new Vector4(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
                planeMat.SetFloat("_TileW", ws.tileSize.x);
                planeMat.SetFloat("_HasTex", 1f);
            }
            else planeMat.SetFloat("_HasTex", 0f);
        }
        if (tintQuad != null)
        {
            tintQuad.position = new Vector3(cp.x, cp.y, 0f);
            tintQuad.localScale = new Vector3(w * 1.05f, h * 1.05f, 1f);
            tintMat.SetFloat("_Amount", depth01 * maxTint);
        }
        float bubbleTop = WaterSurface.Active != null ? surfaceY : 100000f;      // no bubbles in the air
        Follow(snowFar, cp, bubbleTop);
        Follow(snowNear, cp, bubbleTop);

        if (globalLight != null) globalLight.intensity = globalLightBase * globalLightScale * Mathf.Lerp(1f, globalLightAtFloor, depth01);
        if (diver != null && player != null)
        {
            float deep = diverLight ? Mathf.Lerp(0.15f, diverLightIntensityAtFloor, depth01) : 0f;
            float ray = raysLightFish && raysQuad != null ? RayAt(player.position, cp, w, h) * raysFishLight : 0f;
            // Light comes down the rays: sit it up and against the slant, so normal maps catch the top edge.
            diver.transform.position = player.position + new Vector3(-0.35f, 0.7f, 0f);
            // Above the water there are no rays and no deep dark: fade the fish light out.
            float wet = Mathf.Clamp01((surfaceY + 0.2f - player.position.y) / 0.4f);
            diver.intensity = (fishKeyLight + deep + ray) * wet;
            diver.color = Color.Lerp(new Color(0.85f, 0.95f, 1f), raysFishColor, ray / Mathf.Max(0.001f, fishKeyLight + deep + ray));
        }
    }

    // Live wave heights across the view, so the surface plane is clipped exactly at the moving water line.
    Texture2D waveTex;
    ushort[] waveRow;   // half floats: WebGL can filter those (32-bit float textures often can't be filtered there)
    void UpdateWaveTexture(float left, float width)
    {
        WaterSurface ws = WaterSurface.Active;
        if (ws == null)
        {
            if (planeMat != null) planeMat.SetVector("_WaveRange", new Vector4(left, width, 0f, 0f));
            if (raysMat != null) raysMat.SetVector("_WaveRange", new Vector4(left, width, 0f, 0f));
            if (causticsMat != null) causticsMat.SetVector("_WaveRange", new Vector4(left, width, 0f, 0f));
            return;
        }
        const int N = 512;
        if (waveTex == null)
        {
            waveTex = new Texture2D(N, 1, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            waveRow = new ushort[N];
        }
        for (int i = 0; i < N; i++) waveRow[i] = Mathf.FloatToHalf(ws.HeightAt(left + width * (i + 0.5f) / N));
        waveTex.SetPixelData(waveRow, 0);
        waveTex.Apply(false);
        foreach (Material m in new[] { planeMat, raysMat, causticsMat, distortMat })
        {
            if (m == null) continue;
            m.SetTexture("_WaveTex", waveTex);
            m.SetVector("_WaveRange", new Vector4(left, width, 1f, 0f));
        }
    }

    // Draws everything that blocks the light (terrain collider shapes + registered sprites) white into a
    // small mask the size of the screen. The god-ray shader marches toward the light through it.
    bool RenderShadowMask(float w, float h)
    {
        int mh = Mathf.Max(32, shadowMaskHeight), mw = Mathf.Max(32, Mathf.RoundToInt(mh * cam.aspect));
        if (shadowRT == null || shadowRT.width != mw || shadowRT.height != mh)
        {
            if (shadowRT != null) shadowRT.Release();
            shadowRT = new RenderTexture(mw, mh, 0, RenderTextureFormat.R8) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "DepthFX Ray Shadow Mask" };
        }
        if (occluderMeshes.Count == 0 && extraOccluders.Count == 0) return false;
        occCmd.Clear();
        occCmd.SetRenderTarget(shadowRT);
        occCmd.ClearRenderTarget(false, true, Color.black);
        occCmd.SetViewProjectionMatrices(cam.worldToCameraMatrix, GL.GetGPUProjectionMatrix(cam.projectionMatrix, true));
        foreach (Mesh m in occluderMeshes) occCmd.DrawMesh(m, Matrix4x4.identity, occMat);
        for (int i = extraOccluders.Count - 1; i >= 0; i--)
        {
            Renderer r = extraOccluders[i];
            if (r == null) { extraOccluders.RemoveAt(i); continue; }
            if (r.enabled && r.gameObject.activeInHierarchy) occCmd.DrawRenderer(r, occMat);
        }
        Graphics.ExecuteCommandBuffer(occCmd);
        return true;
    }

    // Same maths as GodRays.shader (defaults: slant 0.25, density 7, speed 0.15, falloff 1.6), so the
    // light on the fish matches the ray it's swimming through. Returns 0..~1.
    float RayAt(Vector3 p, Vector3 cp, float w, float h)
    {
        float top = Mathf.Min(surfaceY + 0.6f, cp.y + h * 0.5f), rh = h * 1.1f, qw = w * 1.2f;
        float u = (p.x - (cp.x - qw * 0.5f)) / qw, v = (p.y - (top - rh)) / rh;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return 0f;
        float t = Time.timeSinceLevelLoad * 0.15f;
        float x = u + cp.x * 0.02f + (1f - v) * 0.25f, d = 7f;
        float S(float a) => Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.5f);
        float r = Mathf.Pow(S(x * d * 6.2831f + t * 3.1f), 6f)
                + Mathf.Pow(S(x * d * 3.7f + 1.7f - t * 2.3f), 8f) * 0.8f
                + Mathf.Pow(S(x * d * 11.3f + 4.1f + t * 4.7f), 10f) * 0.5f;
        r *= 0.6f + 0.4f * Mathf.Sin(t * 5f + x * 13f);
        float fade = Mathf.Pow(Mathf.Clamp01(v), 1.6f);
        float edge = Mathf.SmoothStep(0f, 1f, u / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.15f);
        return Mathf.Max(0f, r * fade * edge) * (raysIntensity / 0.35f);
    }

    // ------------------------------------------------------------------ procedural art
    // A horizontally seamless rocky ridge: solid below, soft edge, a few spires.
    // Pixel-art rock for one terrain layer, seamless left to right, in the Reef's palette: navy outline,
    // a bright top edge where the light from the surface catches it, teal body with darker vertical
    // fissures and lit left faces, plus pillars and the odd arch. Far layers are simpler and lower.
    static Texture2D MakeTerrainTexture(int w, int h, int seed, int layer, int layers)
    {
        System.Random rng = new System.Random(seed);
        Color outline = UIKit.Ink, body = new Color(0.137f, 0.365f, 0.447f);
        Color dark = new Color(0.110f, 0.263f, 0.325f), lit = new Color(0.196f, 0.424f, 0.506f), rim = new Color(0.62f, 0.89f, 0.99f);
        float near = layers > 1 ? layer / (float)(layers - 1) : 1f;                 // 0 far .. 1 near
        // height profile: rolling base + pillars (all periodic, so it tiles)
        float[] hgt = new float[w];
        float[] ph = new float[6]; for (int k = 0; k < 6; k++) ph[k] = (float)rng.NextDouble() * 6.283f;
        int pillars = 3 + rng.Next(3);
        float[] pc = new float[pillars], pw = new float[pillars], phh = new float[pillars];
        for (int p = 0; p < pillars; p++) { pc[p] = (float)rng.NextDouble(); pw[p] = Mathf.Lerp(0.015f, 0.045f, (float)rng.NextDouble()); phh[p] = Mathf.Lerp(0.55f, 1f, (float)rng.NextDouble()); }
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, b = 0.22f;
            for (int k = 0; k < 6; k++) b += Mathf.Sin(6.283f * (k + 1) * u + ph[k]) * 0.06f / (k + 1);
            for (int p = 0; p < pillars; p++)
            {
                float d = Mathf.Abs(Mathf.Repeat(u - pc[p] + 0.5f, 1f) - 0.5f) / pw[p];
                if (d < 1.6f) b = Mathf.Max(b, phh[p] * (1f - Mathf.Pow(Mathf.Clamp01(d - 0.6f), 2f)) + 0.04f * (Mathf.PerlinNoise(u * 90f, seed * 0.13f) - 0.5f));   // rough, broken tops
            }
            hgt[x] = Mathf.Clamp01(b) * (h - 2);
        }
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
        Color32[] px = new Color32[w * h];
        bool Solid(int x, int y) { x = (x % w + w) % w; return y >= 0 && y < h && y < hgt[x]; }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Solid(x, y)) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = body;
                float fis = Mathf.PerlinNoise(x * 0.09f + seed, y * 0.015f);
                if (fis > 0.62f) c = dark;                                          // vertical fissures
                float slope = hgt[((x + 1) % w)] - hgt[((x - 1 + w) % w)];
                if (slope > 0.6f && near > 0.3f) c = lit;                            // faces turned toward the light
                if (Mathf.PerlinNoise(x * 0.05f, y * 0.05f + seed) > 0.7f) c = Color.Lerp(c, lit, 0.5f);
                if (!Solid(x, y + 2) || !Solid(x, y + 1)) c = rim;                  // bright top edge (light from above)
                if (!Solid(x + 1, y) || !Solid(x - 1, y) || !Solid(x, y + 1) || (y > 0 && !Solid(x, y - 1))) c = outline;
                px[y * w + x] = c;
            }
        t.SetPixels32(px); t.Apply(false, true);
        return t;
    }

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
