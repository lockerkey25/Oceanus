// The water's surface as a flat plane seen in PERSPECTIVE behind the play area.
// For a camera at height camY and a plane at height S, a point of the plane at distance z appears at
//   y = camY + (S - camY) / z
// so the plane runs from the play-area surface line (z = 1) toward the horizon (z -> far), squeezing
// together as it goes. Its ripples are laid out on the plane (x scaled by z), so when the camera moves
// they slide less the further away they are: real parallax, and the band grows/shrinks as you rise/dive.
//   Camera underwater : you see the bright, rippled UNDERSIDE of the surface receding above you.
//   Camera above water: you see the sea's top receding to a hazy horizon.
// Drawn on a screen quad; DepthFX feeds it the camera and surface heights.
Shader "Oceanus/DepthFX/SurfacePlane"
{
    Properties
    {
        _UnderColor ("Underside (from below)", Color) = (0.72,0.92,1,0.38)
        _TopColor ("Sea Top (from above)", Color) = (0.16,0.44,0.66,1)
        _HorizonColor ("Horizon Haze", Color) = (0.70,0.86,0.95,1)
        _Far ("Horizon (0-1, smaller = farther)", Range(0.03,0.6)) = 0.12
        _Ripple ("Ripple Size", Float) = 1.0
        _RippleSpeed ("Ripple Speed", Float) = 0.4
        _Pixel ("Pixel Size (world, 0 = smooth)", Float) = 0.0333
        _MainTex ("Water Art (set by script)", 2D) = "white" {}
        _UVRect ("Art UV Rect (set by script)", Vector) = (0,0,1,1)
        _HasTex ("Has Art", Float) = 0
        _BandFrac ("Wave Band (top fraction of the art)", Range(0.1,1)) = 0.42
        _TileW ("Art Tile Width (world)", Float) = 8.85
        _BandCurve ("Band Squeeze", Range(0.3,3)) = 1.0
        _CamPos ("Camera XY (set by script)", Vector) = (0,0,0,0)
        _SurfaceY ("Surface Y (set by script)", Float) = 3
        _WaveTex ("Wave Heights (set by script)", 2D) = "black" {}
        _WaveRange ("Wave X Range: left, width, has (set by script)", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SamplerState sampler_point_clamp;
            TEXTURE2D(_WaveTex); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                float4 _UVRect; float _HasTex; float _BandFrac; float _TileW; float _BandCurve;
                half4 _UnderColor; half4 _TopColor; half4 _HorizonColor;
                float _Far; float _Ripple; float _RippleSpeed; float _Pixel; float4 _CamPos; float _SurfaceY; float4 _WaveRange;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; };
            V vert (A i) { V o; float3 w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(w); o.wp = w.xy; return o; }

            float ripples(float2 q, float t)
            {
                float r = sin(q.x * 1.7 + sin(q.y * 1.3 + t) * 1.5 + t * 0.7);
                r += sin(q.x * 0.9 - q.y * 2.3 - t * 0.9) * 0.7;
                r += sin(q.x * 3.1 + q.y * 0.6 + t * 1.6) * 0.35;
                return r / 2.05;                                             // ~ -1..1
            }

            // Sample the pixel-art water: u wraps across one tile, v walks DOWN the wave band from the
            // bright top (right at the surface) to the plain water under it (t = 0 near .. 1 far).
            half4 art(float X, float t)
            {
                float u = _UVRect.x + frac(X / _TileW) * _UVRect.z;
                float vTop = _UVRect.y + _UVRect.w;
                float v = vTop - saturate(t) * _UVRect.w * _BandFrac;
                v = clamp(v, _UVRect.y + 0.5 / 1024, vTop - 0.5 / 1024);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_point_clamp, float2(u, v));
            }

            half4 frag (V i) : SV_Target
            {
                float2 wp = i.wp;
                if (_Pixel > 0 && _HasTex < 0.5) wp = floor(wp / _Pixel) * _Pixel + _Pixel * 0.5;
                float sd = _SurfaceY - _CamPos.y;                             // + : camera below the surface
                if (abs(sd) < 0.02) return 0;
                float p = (wp.y - _CamPos.y) / sd;                            // 1 at the surface line, -> 0 at the horizon
                // Clip to the LIVE wave line (same heights the water and foam use), not the flat rest line:
                // under water, nothing above the wave; above water, nothing below it.
                float wave = _SurfaceY;
                if (_WaveRange.z > 0.5)
                    wave = SAMPLE_TEXTURE2D_LOD(_WaveTex, sampler_linear_clamp, float2((i.wp.x - _WaveRange.x) / _WaveRange.y, 0.5), 0).r;
                if (sd > 0 ? i.wp.y > wave : i.wp.y < wave) return 0;
                p = min(p, 0.9999);                                           // between rest line and a crest: the nearest row
                float z = 1 / max(p, 1e-4);                                   // distance along the plane (1 = play area)
                float X = _CamPos.x + (wp.x - _CamPos.x) * z;                 // where on the plane this pixel looks
                float farT = p <= _Far ? 1 : saturate((z - 1) / (1 / _Far - 1));   // 0 near .. 1 at the horizon

                if (_HasTex > 0.5)
                {
                    // The ocean art itself, laid on the plane: big at the waterline, squeezed toward the
                    // horizon, then the plain water from the bottom of the band all the way down.
                    half4 c = art(X, pow(farT, _BandCurve));
                    if (sd > 0) return half4(c.rgb * lerp(_UnderColor.rgb * 1.15, 1, farT), 1);
                    if (p <= _Far) return 0;                                  // above water: sky beyond the horizon
                    half3 top = lerp(c.rgb * _TopColor.rgb * 1.6, _HorizonColor.rgb, pow(farT, 0.7));
                    return half4(top, _TopColor.a * smoothstep(_Far, _Far + 0.04, p));
                }

                if (p <= _Far) return 0;
                float2 q = float2(X, z * 3) / max(0.05, _Ripple);
                float r = ripples(q, _Time.y * _RippleSpeed);
                float edgeNear = smoothstep(1.0, 0.93, p);
                float edgeFar = smoothstep(_Far, _Far + 0.08, p);
                if (sd > 0)
                {
                    float streak = smoothstep(0.25, 0.85, r);
                    return half4(_UnderColor.rgb * (0.85 + 0.35 * streak), _UnderColor.a * (0.45 + 0.55 * streak) * (1 - farT * 0.8) * edgeNear * edgeFar);
                }
                half3 c2 = lerp(_TopColor.rgb, _HorizonColor.rgb, pow(farT, 0.6)) + smoothstep(0.7, 0.95, r) * 0.18 * (1 - farT);
                return half4(c2, _TopColor.a * edgeFar * smoothstep(1.0, 0.985, p));
            }
            ENDHLSL
        }
    }
}
