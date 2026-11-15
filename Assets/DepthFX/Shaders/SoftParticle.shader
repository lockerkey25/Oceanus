// Marine snow / bubbles: a soft round dot coloured by the particle's vertex colour. No texture needed.
Shader "Oceanus/DepthFX/SoftParticle"
{
    Properties { _Softness ("Softness", Range(0.05,1)) = 0.6 }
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
            CBUFFER_START(UnityPerMaterial) half _Softness; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; return o; }
            half4 frag (V i) : SV_Target
            {
                float d = length(i.uv - 0.5) * 2.0;
                half a = 1.0 - smoothstep(1.0 - _Softness, 1.0, d);
                return half4(i.col.rgb, i.col.a * a);
            }
            ENDHLSL
        }
    }
}
