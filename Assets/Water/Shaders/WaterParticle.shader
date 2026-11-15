// Splash particles: _Shape 0 = solid pixel square (spray, droplets, foam), 1 = ring (bubble).
// Coloured by the particle's vertex colour.
Shader "Oceanus/Water/Particle"
{
    Properties { _Shape ("Shape (0 square, 1 ring)", Float) = 0 }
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
            CBUFFER_START(UnityPerMaterial) float _Shape; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; return o; }
            half4 frag (V i) : SV_Target
            {
                if (_Shape < 0.5) return i.col;
                // pixel ring on an 8x8 grid, with a highlight pixel
                float2 g = floor(i.uv * 8) + 0.5;
                float r = length(g - 4);
                half a = (r > 2.4 && r < 3.7) ? 1 : (r <= 2.4 ? 0.18 : 0);
                if (abs(g.x - 2.5) < 0.6 && abs(g.y - 5.5) < 0.6) a = 1;
                return half4(i.col.rgb, i.col.a * a);
            }
            ENDHLSL
        }
    }
}
