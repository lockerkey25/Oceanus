// Faint shafts of light far behind her in the finale: uneven widths with soft edges, bent a little and streaked
// along their length so they read as light in moving water, fading with depth. Drawn on the picture's own pixel
// grid and stepped with an ordered dither, which gives them the same dotted texture as the art. Additive.
// (Tools preview: the same maths was checked outside Unity before it went in.)
Shader "Oceanus/Finale/Rays"
{
    Properties
    {
        _Color ("Colour", Color) = (0.45,0.72,1,1)
        _Intensity ("Intensity", Range(0,0.3)) = 0.045
        _Pixel ("Pixel Size, world (set by script)", Float) = 0.04
        _Top ("Top Y, world (set by script)", Float) = 6.5
        _Height ("Height, world (set by script)", Float) = 13
        _Shift ("Sideways drift, world (set by script)", Float) = 0
        _Zoom ("Pattern size", Float) = 1
        _Vary ("Unevenness, 0..1", Float) = 0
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Intensity; float _Pixel; float _Top; float _Height; float _Shift; float _Zoom; float _Vary;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; };
            V vert (A i)
            {
                V o; float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = w.xy; return o;
            }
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
                // Faded right out (the dive does this deep down): draw nothing. The stepping below divides by the
                // intensity, and 0/0 added over the picture turned the whole screen black.
                if (_Intensity <= 0.0001) return half4(0, 0, 0, 0);
                float2 cell = floor(i.wp / _Pixel);
                float2 wp = (cell + 0.5) * _Pixel;
                float t = _Time.y;
                float depth = saturate((_Top - wp.y) / _Height);
                // across the shafts: they lean, and wander a little on the way down
                float2 q = wp / _Zoom;                      // a wider view (the dive) keeps the same look on screen
                float along = q.x + _Shift;
                float u = along + q.y * 0.26 + (noise(float2(q.y * 0.22, t * 0.12)) - 0.5) * 0.5
                        + (noise(float2(along * 0.29, 4.2)) - 0.5) * 2.6 * _Vary;       // uneven spacing
                float s = pow(saturate(sin(u * 0.93 + t * 0.11) * 0.5 + 0.5), 5)
                        + 0.7 * pow(saturate(sin(u * 1.71 - t * 0.08 + 2.1) * 0.5 + 0.5), 8)
                        + 0.4 * pow(saturate(sin(u * 3.7 + t * 0.17 + 4.0) * 0.5 + 0.5), 10);
                // the texture: long streaks drifting down, and a finer grain over them
                float streak = noise(float2(u * 5.0, q.y * 0.3 - t * 0.22));
                float grain = noise(float2(u * 14.0, q.y * 1.3 - t * 0.5));
                s *= (0.35 + 1.1 * streak) * (0.7 + 0.6 * grain);
                s *= lerp(1, 0.15 + 1.7 * noise(float2(along * 0.47 + 11, t * 0.05)), _Vary);   // and uneven strength
                float a = s * pow(1 - depth, 1.5) * _Intensity;
                // 4x4 ordered dither into a few steps
                static const float bayer[16] = { 0,8,2,10, 12,4,14,6, 3,11,1,9, 15,7,13,5 };
                int2 c = int2(fmod(fmod(cell, 4) + 4, 4));
                float threshold = (bayer[c.y * 4 + c.x] + 0.5) / 16.0;
                float level = _Intensity / 5.0;
                a = floor(a / level + threshold) * level;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
