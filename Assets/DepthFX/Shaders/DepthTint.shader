// Screen overlay that MULTIPLIES the scene: darker and bluer the deeper the camera is,
// plus a slight vignette and a top-to-bottom gradient. Values driven from DepthFX.
Shader "Oceanus/DepthFX/DepthTint"
{
    Properties
    {
        _Color ("Deep Colour", Color) = (0.25,0.45,0.7,1)
        _Amount ("Amount", Range(0,1)) = 0
        _Gradient ("Bottom Darkening", Range(0,1)) = 0.25
        _Vignette ("Vignette", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend DstColor Zero
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Amount; half _Gradient; half _Vignette;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                half3 tint = lerp(half3(1,1,1), _Color.rgb, _Amount);
                half grad = 1.0 - _Gradient * (1.0 - i.uv.y);
                float2 d = i.uv - 0.5; d.x *= 1.6;
                half vig = 1.0 - _Vignette * smoothstep(0.35, 0.95, length(d) * 1.4);
                return half4(tint * grad * vig, 1);
            }
            ENDHLSL
        }
    }
}
