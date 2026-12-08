// A soft blur of the whole picture, for a moment when someone's sight goes ("my vision was blurring").
// Redraws the copy the 2D renderer makes of everything up to the "shelter" layer (as the underwater
// distortion does), each pixel averaged with two rings of its neighbours. Put it on a full-screen quad on
// the "overlay" layer. _Amount 0 = nothing, 1 = fully blurred.
Shader "Oceanus/ScreenBlur"
{
    Properties
    {
        _Amount ("Amount", Range(0,1)) = 0
        _Radius ("Radius (screen height fraction)", Float) = 0.012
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
            TEXTURE2D(_CameraSortingLayerTexture); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                float _Amount; float _Radius;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float4 scr : TEXCOORD0; };
            V vert (A i)
            {
                V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.scr = ComputeScreenPos(o.pos); return o;
            }
            half4 frag (V i) : SV_Target
            {
                float2 uv = i.scr.xy / i.scr.w;
                float2 r = _Radius * _Amount * float2(_ScreenParams.y / _ScreenParams.x, 1.0);
                half3 sum = SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_linear_clamp, uv, 0).rgb;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 0.7853982;
                    float2 outer = float2(cos(a), sin(a));
                    float2 inner = float2(cos(a + 0.3926991), sin(a + 0.3926991)) * 0.5;
                    sum += SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_linear_clamp, uv + outer * r, 0).rgb;
                    sum += SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_linear_clamp, uv + inner * r, 0).rgb;
                }
                return half4(sum / 17.0, saturate(_Amount * 3.0));
            }
            ENDHLSL
        }
    }
}
