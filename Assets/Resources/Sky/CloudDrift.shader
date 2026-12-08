// A cloud layer of CloudSky: drawn unlit (underwater lights must not paint a cone on the sky), with its
// outline slowly billowing. The picture is pushed about by drifting noise in blocks of the art's own stair
// size, so the lumps swell and shrink and stay pixel art.
Shader "Oceanus/CloudDrift"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        _Size ("Picture Size (pixels)", Vector) = (1472,828,0,0)
        _Billow ("Billow (picture pixels)", Float) = 3
        _Speed ("Billow Speed", Float) = 0.1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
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
                float4 _Size; float _Billow; float _Speed;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.uv = i.uv;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // repeats every `around` cells across, so the billow joins where one copy of the picture meets the next
            float noise(float2 p, float around)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                float x0 = i.x - around * floor(i.x / around), x1 = (x0 + 1) - around * floor((x0 + 1) / around);
                return lerp(lerp(hash(float2(x0, i.y)), hash(float2(x1, i.y)), f.x), lerp(hash(float2(x0, i.y + 1)), hash(float2(x1, i.y + 1)), f.x), f.y);
            }
            half4 frag (V i) : SV_Target
            {
                float2 px = i.uv * _Size.xy;
                float2 block = (floor(px / 4) + 0.5) * 4;
                float t = _Time.y * _Speed;
                const float around = 21;                 // lumps of noise across one picture
                float2 p = float2(block.x / _Size.x * around, block.y / 70);
                float2 push = float2(noise(p + float2(t, 0), around), noise(p + float2(7.4, 17.3 - t * 0.8), around)) - 0.5;
                float hold = saturate(px.y / 60);        // the foot stays put (it meets the sea)
                float2 uv = i.uv + push * 2 * _Billow * hold / _Size.xy;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
            }
            ENDHLSL
        }
    }
}
