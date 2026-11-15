// Parallax silhouette layer: texture tinted toward the water colour by "fog" (far = more fog).
// _ScrollX is set from script so the layer can sit on the camera and scroll forever.
Shader "Oceanus/DepthFX/Layer"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FogColor ("Fog Colour", Color) = (0.1,0.45,0.65,1)
        _Fog ("Fog", Range(0,1)) = 0.5
        _ScrollX ("Scroll X", Float) = 0
        _Sway ("Sway", Float) = 0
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Color; half4 _FogColor; half _Fog; float _ScrollX; float _Sway;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }
            half4 frag (V i) : SV_Target
            {
                float2 uv = i.uv;
                // gentle current sway, stronger toward the top of the layer (kelp tips, ridge tops)
                uv.x += _ScrollX + sin(_Time.y * 0.8 + uv.y * 6.0 + uv.x * 3.0) * _Sway * uv.y;
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half3 c = lerp(t.rgb * _Color.rgb, _FogColor.rgb, _Fog);
                return half4(c, t.a * _Color.a);
            }
            ENDHLSL
        }
    }
}
