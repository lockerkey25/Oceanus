// Drawn as a strip hanging from the wave line, on top of the masked pixel-art water:
//   foam      : a bright, slightly pixelated band right on the surface; thicker where WaterFX says
//               the water is churned (vertex colour R) and on steep wave slopes (vertex colour G)
//   scatter   : soft light just under the surface, fading with depth
//   refraction: what's behind wobbles near the surface (needs the 2D Renderer's Camera Sorting Layer
//               Texture; WaterFX sets _Refraction to 0 when it isn't available)
// uv.y = 0 at the surface, 1 at the bottom of the strip. Premultiplied alpha.
Shader "Oceanus/Water/SurfaceFX"
{
    Properties
    {
        _FoamColor ("Foam", Color) = (0.92,0.98,1,1)
        _FoamWidth ("Foam Width (world)", Float) = 0.06
        _FoamPixel ("Foam Pixel Size (world, 0 = smooth)", Float) = 0.0333
        _ScatterColor ("Scatter", Color) = (0.55,0.9,1,1)
        _Scatter ("Scatter Strength", Range(0,1)) = 0.22
        _ScatterDepth ("Scatter Depth (0-1 of strip)", Range(0.05,1)) = 0.35
        _Refraction ("Refraction (UV)", Range(0,0.02)) = 0.004
        _RefractionDepth ("Refraction Depth (0-1 of strip)", Range(0.05,1)) = 0.5
        _StripHeight ("Strip Height (world)", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CameraSortingLayerTexture); SAMPLER(sampler_CameraSortingLayerTexture);
            CBUFFER_START(UnityPerMaterial)
                half4 _FoamColor; float _FoamWidth; float _FoamPixel;
                half4 _ScatterColor; half _Scatter; half _ScatterDepth;
                float _Refraction; float _RefractionDepth; float _StripHeight;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; float4 scr : TEXCOORD1; float2 wp : TEXCOORD2; };
            V vert (A i)
            {
                V o; float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.uv = i.uv; o.col = i.col; o.scr = ComputeScreenPos(o.pos); o.wp = w.xy;
                return o;
            }
            float hash(float n) { return frac(sin(n) * 43758.5453); }
            half4 frag (V i) : SV_Target
            {
                float depthW = i.uv.y * _StripHeight;                       // world units below the surface
                float x = _FoamPixel > 0 ? floor(i.wp.x / _FoamPixel) * _FoamPixel : i.wp.x;
                float d = _FoamPixel > 0 ? floor(depthW / _FoamPixel) * _FoamPixel : depthW;

                // ---- refraction (bottom layer)
                half3 col = 0; half a = 0;
                if (_Refraction > 0)
                {
                    float2 suv = i.scr.xy / i.scr.w;
                    float k = saturate(1 - i.uv.y / _RefractionDepth);
                    float2 off = float2(sin(i.wp.y * 9 + _Time.y * 2.1) + sin(i.wp.x * 3.1 - _Time.y * 1.3),
                                        cos(i.wp.x * 7 + _Time.y * 1.7)) * _Refraction * k;
                    half3 behind = SAMPLE_TEXTURE2D(_CameraSortingLayerTexture, sampler_CameraSortingLayerTexture, suv + off).rgb;
                    col = behind * k; a = k;                                // premultiplied
                }
                // ---- light scattering just under the surface (additive)
                half sc = _Scatter * exp(-i.uv.y / _ScatterDepth);
                col += _ScatterColor.rgb * sc;
                // ---- foam on the line
                float churn = saturate(i.col.r + i.col.g);
                float width = _FoamWidth * (0.6 + 1.8 * churn);
                // Pixel mode: a flickery broken edge. Smooth mode (_FoamPixel = 0): soft rolling waves along the line.
                float n = _FoamPixel > 0
                    ? hash(floor(x * 20) + floor(_Time.y * 6)) * 0.5 + 0.5
                    : 0.55 + 0.25 * sin(x * 6.3 + _Time.y * 1.4) + 0.2 * sin(x * 13.7 - _Time.y * 2.1);
                float foam = step(d, width * n) + step(d, _FoamWidth * 0.35);
                foam = saturate(foam) * saturate(1.2 - i.uv.y * 4);
                half fa = foam * _FoamColor.a * (0.75 + 0.25 * churn);
                col = col * (1 - fa) + _FoamColor.rgb * fa;
                a = a * (1 - fa) + fa;
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
