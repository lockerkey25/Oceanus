// God rays, in WORLD space, following what the pixel water does:
//   - Each ray is traced back to where it crosses the surface. The live wave heights there decide its
//     brightness (a crest focuses light, a trough spreads it), so the rays move with the pixel waves.
//   - Fan mode: rays spread from one light above the surface. Parallel mode: they fall at a slant.
//   - Shadows: every pixel marches toward the light through an occlusion mask (terrain colliders and
//     marked sprites like the menu's can, drawn by DepthFX), so anything in the way casts a shadow shaft.
//   - Pixelated on a world grid, so the light matches the pixel art.
// Additive. All the _Set by script values come from DepthFX every frame.
Shader "Oceanus/DepthFX/GodRays"
{
    Properties
    {
        _Color ("Colour", Color) = (0.8,0.95,1,1)
        _Intensity ("Intensity", Range(0,2)) = 0.35
        _Slant ("Slant (parallel mode)", Range(-1,1)) = 0.25
        _Density ("Ray Density", Float) = 7
        _Speed ("Sway Speed", Float) = 0.15
        _Falloff ("Fade With Depth", Float) = 1.6
        _ScrollX ("Scroll X", Float) = 0
        _PatternWidth ("Width the ray pattern is measured in (set by script, 0 = the quad)", Float) = 0
        _Fan ("Fan From A Source (0/1)", Float) = 0
        _FanWidth ("Fan Half Angle (radians)", Float) = 0.9
        _SourceGlow ("Source Glow", Range(0,2)) = 0
        _WaveFocus ("Wave Focusing", Range(0,40)) = 12
        _PixelWorld ("Pixel Size (world, 0 = smooth)", Float) = 0.04
        _ShadowDensity ("Shadow Density", Range(0,20)) = 7
        _ShadowMask ("Occlusion Mask (set by script)", 2D) = "black" {}
        _WaveTex ("Wave Heights (set by script)", 2D) = "black" {}
        _WaveRange ("Wave X Range (set by script)", Vector) = (0,1,0,0)
        _SourceW ("Light Source, world (set by script)", Vector) = (0,10,0,0)
        _SourceS ("Light Source, screen uv (set by script)", Vector) = (0.5,1.3,0,0)
        _QuadRect ("Quad min xy, size xy (set by script)", Vector) = (0,0,1,1)
        _SurfaceY ("Surface Y (set by script)", Float) = 3
        _ShadowOn ("Shadows On (set by script)", Float) = 0
        _FloorGlow ("Floor Glow (set by script)", Float) = 0
        _MaskRect ("World rect of the occlusion mask: min xy, size xy (set by script)", Vector) = (0,0,1,1)
        _MaskFlip ("Mask stored upside down (set by script)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ShadowMask); SamplerState sampler_point_clamp;
            TEXTURE2D(_WaveTex); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity; half _Slant; half _Density; half _Speed; half _Falloff; float _ScrollX;
                float _Fan; float _FanWidth; half _SourceGlow; float _WaveFocus; float _PixelWorld; float _ShadowDensity;
                float4 _WaveRange; float4 _SourceW; float4 _SourceS; float4 _QuadRect; float _SurfaceY; float _ShadowOn; float _FloorGlow; float4 _MaskRect;
                float _MaskFlip; float _PatternWidth;
            CBUFFER_END
            // The occlusion mask is drawn upside down on graphics APIs whose texture rows start at the top
            // (Metal, Direct3D). Read it the right way up, or the shadows and the floor glow show a mirrored,
            // pale copy of the rocks (seen in the Reef). _MaskFlip is set by DepthFX.
            float MaskAt(float2 uv)
            {
                uv.y = _MaskFlip > 0.5 ? 1.0 - uv.y : uv.y;
                return SAMPLE_TEXTURE2D_LOD(_ShadowMask, sampler_linear_clamp, uv, 0).r;
            }
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; float4 scr : TEXCOORD1; };
            V vert (A i)
            {
                V o; float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = w.xy; o.scr = ComputeScreenPos(o.pos); return o;
            }
            float waveAt(float x)
            {
                if (_WaveRange.z < 0.5) return _SurfaceY;
                return SAMPLE_TEXTURE2D_LOD(_WaveTex, sampler_linear_clamp, float2((x - _WaveRange.x) / _WaveRange.y, 0.5), 0).r;
            }
            half4 frag (V i) : SV_Target
            {
                // Nothing above the live wave line: the quad is flat, so without this the light spilled over
                // into the air wherever the wave dipped. (Uses the unsnapped position for a clean edge.)
                float under = saturate((waveAt(i.wp.x) - i.wp.y) / max(fwidth(i.wp.y), 1e-5) + 0.5);
                if (under <= 0) return half4(_Color.rgb, 0);
                float2 wp = i.wp;
                float2 suv = i.scr.xy / i.scr.w;
                if (_PixelWorld > 0)
                {
                    float2 q = (floor(wp / _PixelWorld) + 0.5) * _PixelWorld;
                    suv += (q - wp) / _QuadRect.zw * float2(1.2, 1.1);   // move the screen uv with the snap (quad = 1.2 x 1.1 views)
                    wp = q;
                }
                float2 uv = (wp - _QuadRect.xy) / _QuadRect.zw;
                // Where this pixel is in the occlusion mask, worked out from the world position (not the screen
                // position), so it does not matter whether the camera draws to the screen or to a texture: the
                // mask used to come out upside down in one of the two (a ghost of the can tilted the wrong way).
                float2 muv = (wp - _MaskRect.xy) / _MaskRect.zw;
                float t = _Time.y * _Speed;

                // Where this ray came through the surface.
                float S = _SurfaceY, xs, ang = 0;
                float fanMask = 1, glow = 0;
                if (_Fan > 0.5)
                {
                    float2 d = wp - _SourceW.xy;
                    // the line from this pixel through the light, carried on to the surface (works whether
                    // the light sits above or below the surface line)
                    float dyv = min(d.y, -1e-3);
                    xs = _SourceW.x + d.x / dyv * (S - _SourceW.y);
                    ang = atan2(d.x, -d.y);
                    fanMask = smoothstep(_FanWidth, _FanWidth * 0.55, abs(ang));
                    glow = _SourceGlow * exp(-length(d) / max(0.5, _QuadRect.w * 0.35));
                }
                else xs = wp.x + (S - wp.y) * _Slant;

                // pattern: by angle round the light (fan), or by where it crossed the surface (parallel)
                // (not by the quad's own width: that follows the zoom, and far along the world even a slight zoom
                // reshuffled every ray)
                float x = (_Fan > 0.5 ? ang * 0.55 : xs / (_PatternWidth > 0 ? _PatternWidth : _QuadRect.z)) + _ScrollX;
                float r = 0;
                r += pow(saturate(sin(x * _Density * 6.2831 + t * 3.1) * 0.5 + 0.5), 6.0);
                r += pow(saturate(sin(x * _Density * 3.7 + 1.7 - t * 2.3) * 0.5 + 0.5), 8.0) * 0.8;
                r += pow(saturate(sin(x * _Density * 11.3 + 4.1 + t * 4.7) * 0.5 + 0.5), 10.0) * 0.5;
                r *= 0.6 + 0.4 * sin(t * 5.0 + x * 13.0);

                // Wave focusing: curvature of the live surface where the ray came in.
                float e = 0.15, h0 = waveAt(xs), curv = waveAt(xs - e) + waveAt(xs + e) - 2 * h0;
                r *= clamp(1 - curv / (e * e) * _WaveFocus * 0.01, 0.15, 2.0);   // crest (curv < 0) brighter

                float fade = pow(saturate(uv.y), _Falloff);
                float edge = _Fan > 0.5 ? fanMask : smoothstep(0.0, 0.15, uv.x) * smoothstep(1.0, 0.85, uv.x);

                // Performance: most pixels sit between the bright bands (or deep, where the rays are faded),
                // so skip the shadow march when the ray here would be invisible anyway. (Deep in the Reef this
                // quad covers the whole screen, and the march was the expensive part.)
                float lit = r * fade * edge * _Intensity;
                // The floor: terrain the light reaches is lit where a ray lands, strongest right at its top edge
                // (a pool of light on the sand and rock). Uses the terrain mask the shadows draw.
                float floorLit = 0;
                if (_ShadowOn > 0.5 && _FloorGlow > 0)
                {
                    float onFloor = MaskAt(muv);
                    if (onFloor > 0.02)
                    {
                        float a1 = 1 - MaskAt(muv + float2(0, 0.012));
                        float a2 = 1 - MaskAt(muv + float2(0, 0.03));
                        float a3 = 1 - MaskAt(muv + float2(0, 0.06));
                        float exposure = a1 * 0.45 + a2 * 0.35 + a3 * 0.2;
                        float rr = saturate(r * 0.9 + 0.35) * edge;
                        floorLit = onFloor * exposure * rr * _FloorGlow;
                    }
                }
                // No beam here: only the light on the floor (if any), which needs no shadow march.
                if (lit < 0.004 && glow < 0.004) return half4(_Color.rgb, saturate(floorLit) * under);

                // Shadows: march toward the light through the occlusion mask.
                float trans = 1;
                if (_ShadowOn > 0.5)
                {
                    float2 target = _Fan > 0.5 ? (_SourceW.xy - _MaskRect.xy) / _MaskRect.zw : muv + normalize(float2(_Slant * 0.6, 1)) * 1.5;
                    float occ = 0;
                    const int N = 15;   // was 32, then 20 (user: 15 for speed); the jitter hides the coarser steps
                    float jitter = frac(sin(dot(floor(suv * 400), float2(12.9898, 78.233))) * 43758.5453);   // breaks up banding
                    for (int s = 1; s <= N; s++)
                    {
                        float2 p = lerp(muv, target, (s - jitter) / (float)N);
                        occ += MaskAt(p) * step(p.y, 1.0);
                    }
                    trans = exp(-occ / N * _ShadowDensity);
                    trans *= 1 - 0.35 * MaskAt(muv);   // on the object itself
                }
                return half4(_Color.rgb, saturate(lit * trans + glow * trans + floorLit) * under);
            }
            ENDHLSL
        }
    }
}
