// Rippling caustic light in WORLD space (so it stays put as the camera moves), fading
// with depth below the surface. Additive overlay.
Shader "Oceanus/DepthFX/Caustics"
{
    Properties
    {
        _Color ("Colour", Color) = (0.75,0.95,1,1)
        _Intensity ("Intensity", Range(0,1)) = 0.12
        _Scale ("Scale", Float) = 0.35
        _Speed ("Speed", Float) = 0.35
        _SurfaceY ("Surface Y", Float) = 3
        _FadeDepth ("Fade Depth", Float) = 18
        _WaveTex ("Wave Heights (set by script)", 2D) = "black" {}
        _WaveRange ("Wave X Range (set by script)", Vector) = (0,1,0,0)
        _Drift ("Drift, world (set by script)", Vector) = (0,0,0,0)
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
            TEXTURE2D(_WaveTex); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity; float _Scale; float _Speed; float _SurfaceY; float _FadeDepth; float4 _WaveRange; float4 _Drift;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; };
            V vert (A i) { V o; float3 w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(w); o.wp = w.xy; return o; }
            float hash2 (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x),
                            lerp(hash2(i + float2(0, 1)), hash2(i + float2(1, 1)), f.x), f.y);
            }
            half4 frag (V i) : SV_Target
            {
                // Below the fade depth there are no caustics: skip the work (deep in the Reef this covers the screen).
                // Metres below the live wave line (the flat surface if there is no water), so the light
                // never shows above the waves.
                float surface = _SurfaceY;
                if (_WaveRange.z > 0.5) surface = SAMPLE_TEXTURE2D_LOD(_WaveTex, sampler_linear_clamp, float2((i.wp.x - _WaveRange.x) / _WaveRange.y, 0.5), 0).r;
                float depth = surface - i.wp.y;
                float mask = saturate(depth / max(fwidth(i.wp.y), 1e-5) + 0.5) * saturate(1.0 - depth / _FadeDepth);
                if (mask <= 0.0) return half4(_Color.rgb, 0);
                // The web below repeats every 1 / _Scale units, which showed as a plain grid. So it is bent out of
                // shape by slow noise, and comes and goes in patches. (_Drift slides it all, for water going by.)
                float now = _Time.y;
                float2 w = (i.wp + _Drift.xy) * (_Scale / 0.35);
                float2 bent = w + (float2(noise(w * 0.21 + float2(now * 0.03, 0)), noise(w * 0.21 + float2(19.1, -now * 0.02))) - 0.5) * 3.2
                                + (float2(noise(w * 0.67 + float2(0, -now * 0.05)), noise(w * 0.67 + float2(7.7, now * 0.04))) - 0.5) * 0.9;
                float clump = saturate((noise(float2(w.x * 0.33 - now * 0.04 + 3.1, w.y * 0.47 + 8.4)) - 0.18) * 1.9 / 1.35) * 1.35;
                float2 p = bent * 0.35 * 6.2831 - 250.0;
                float2 q = p; float c = 1.0; const float inten = 0.005;
                float time = _Time.y * _Speed + 23.0;
                [unroll] for (int n = 0; n < 4; n++)
                {
                    float t = time * (1.0 - (3.5 / (n + 1.0)));
                    q = p + float2(cos(t - q.x) + sin(t + q.y), sin(t - q.y) + cos(t + q.x));
                    c += 1.0 / length(float2(p.x / (sin(q.x + t) / inten), p.y / (cos(q.y + t) / inten)));
                }
                c /= 4.0;
                c = 1.17 - pow(abs(c), 1.4);
                float v = pow(abs(c), 8.0);
                return half4(_Color.rgb, saturate(v * clump * mask * _Intensity));
            }
            ENDHLSL
        }
    }
}
