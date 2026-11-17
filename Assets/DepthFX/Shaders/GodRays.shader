// Soft light shafts from the surface. Procedural, no texture. Additive.
Shader "Oceanus/DepthFX/GodRays"
{
    Properties
    {
        _Color ("Colour", Color) = (0.8,0.95,1,1)
        _Intensity ("Intensity", Range(0,2)) = 0.35
        _Slant ("Slant", Range(-1,1)) = 0.25
        _Density ("Ray Density", Float) = 7
        _Speed ("Sway Speed", Float) = 0.15
        _Falloff ("Fade With Depth", Float) = 1.6
        _ScrollX ("Scroll X", Float) = 0
        _Fan ("Fan From A Source (0/1)", Float) = 0
        _Source ("Fan Source (uv, can be above 1)", Vector) = (0.62,1.3,0,0)
        _FanWidth ("Fan Half Angle (radians)", Float) = 0.9
        _Aspect ("Quad Aspect (w/h, set by script)", Float) = 1.9
        _SourceGlow ("Source Glow", Range(0,2)) = 0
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
                half4 _Color; half _Intensity; half _Slant; half _Density; half _Speed; half _Falloff; float _ScrollX;
                float _Fan; float4 _Source; float _FanWidth; float _Aspect; half _SourceGlow;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float x = i.uv.x + _ScrollX + (1.0 - i.uv.y) * _Slant;
                float fanMask = 1, glow = 0;
                if (_Fan > 0.5)
                {
                    // Beams spreading out from a light above the screen: the pattern runs round the source.
                    float2 d = float2((i.uv.x - _Source.x) * _Aspect, i.uv.y - _Source.y);
                    float ang = atan2(d.x, -d.y);                            // 0 = straight down
                    x = ang * 0.55 + _ScrollX;
                    fanMask = smoothstep(_FanWidth, _FanWidth * 0.55, abs(ang));
                    glow = _SourceGlow * exp(-length(d) * 3.2);
                }
                float r = 0;
                r += pow(saturate(sin(x * _Density * 6.2831 + t * 3.1) * 0.5 + 0.5), 6.0);
                r += pow(saturate(sin(x * _Density * 3.7 + 1.7 - t * 2.3) * 0.5 + 0.5), 8.0) * 0.8;
                r += pow(saturate(sin(x * _Density * 11.3 + 4.1 + t * 4.7) * 0.5 + 0.5), 10.0) * 0.5;
                r *= 0.6 + 0.4 * sin(t * 5.0 + x * 13.0);                 // shimmer
                float fade = pow(saturate(i.uv.y), _Falloff);               // strongest at the top
                float edge = _Fan > 0.5 ? fanMask : smoothstep(0.0, 0.15, i.uv.x) * smoothstep(1.0, 0.85, i.uv.x);
                return half4(_Color.rgb, saturate(r * fade * edge * _Intensity + glow));
            }
            ENDHLSL
        }
    }
}
