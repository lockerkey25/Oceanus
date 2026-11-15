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
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float x = i.uv.x + _ScrollX + (1.0 - i.uv.y) * _Slant;
                float r = 0;
                r += pow(saturate(sin(x * _Density * 6.2831 + t * 3.1) * 0.5 + 0.5), 6.0);
                r += pow(saturate(sin(x * _Density * 3.7 + 1.7 - t * 2.3) * 0.5 + 0.5), 8.0) * 0.8;
                r += pow(saturate(sin(x * _Density * 11.3 + 4.1 + t * 4.7) * 0.5 + 0.5), 10.0) * 0.5;
                r *= 0.6 + 0.4 * sin(t * 5.0 + x * 13.0);                 // shimmer
                float fade = pow(saturate(i.uv.y), _Falloff);               // strongest at the top
                float edge = smoothstep(0.0, 0.15, i.uv.x) * smoothstep(1.0, 0.85, i.uv.x);
                return half4(_Color.rgb, saturate(r * fade * edge * _Intensity));
            }
            ENDHLSL
        }
    }
}
