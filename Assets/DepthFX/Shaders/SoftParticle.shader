// A particle coloured by its vertex colour, no texture needed: a soft round dot, or with _Bubble = 1 a see-through
// bubble (thin rim, faint inside, one glint). Nothing is drawn above _SurfaceY (bubbles stop at the water's top).
Shader "Oceanus/DepthFX/SoftParticle"
{
    Properties
    {
        _Softness ("Softness", Range(0.05,1)) = 0.6
        _Bubble ("Bubble", Range(0,1)) = 0
        _SurfaceY ("Water surface (world y)", Float) = 100000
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
            CBUFFER_START(UnityPerMaterial) half _Softness; half _Bubble; float _SurfaceY; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float height : TEXCOORD1; half4 col : COLOR; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.height = TransformObjectToWorld(i.pos.xyz).y; o.col = i.col; return o; }
            half4 frag (V i) : SV_Target
            {
                float d = length(i.uv - 0.5) * 2.0;
                half a = 1.0 - smoothstep(1.0 - _Softness, 1.0, d);
                half3 rgb = i.col.rgb;
                if (_Bubble > 0.5)
                {
                    half inside = 1.0 - smoothstep(0.9, 1.0, d);
                    half rim = smoothstep(0.62, 0.8, d);
                    half glint = 1.0 - smoothstep(0.1, 0.24, length(i.uv - half2(0.36, 0.64)) * 2.0);
                    a = inside * max(lerp(0.16, 1.0, rim), glint);
                    rgb = lerp(rgb, half3(1, 1, 1), glint);
                }
                a *= step(i.height, _SurfaceY);
                return half4(rgb, i.col.a * a);
            }
            ENDHLSL
        }
    }
}
