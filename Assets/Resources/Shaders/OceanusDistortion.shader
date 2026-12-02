// Underwater distortion: redraws the world (the copy the 2D renderer makes of everything up to the "shelter"
// layer) with a slow, wobbling shift, only below the water line. The shift is rounded to whole screen pixels in
// steps, so pixel art stays crisp instead of smearing. Drawn first on the overlay layer, under the other effects.
// Needs the 2D renderer's Camera Sorting Layer Texture (turned on in Renderer2D.asset).
Shader "Oceanus/DepthFX/Distortion"
{
    Properties
    {
        _Strength ("Strength (screen height fraction)", Float) = 0.004
        _SurfaceY ("Surface Y (set by script)", Float) = 3
        _WaveTex ("Wave Heights (set by script)", 2D) = "black" {}
        _WaveRange ("Wave X Range (set by script)", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend Off
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CameraSortingLayerTexture); SamplerState sampler_point_clamp;
            TEXTURE2D(_WaveTex); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                float _Strength; float _SurfaceY; float4 _WaveRange;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; float4 scr : TEXCOORD1; };
            V vert (A i)
            {
                V o; float3 w = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(w); o.wp = w.xy; o.scr = ComputeScreenPos(o.pos); return o;
            }
            half4 frag (V i) : SV_Target
            {
                float2 suv = i.scr.xy / i.scr.w;
                float surf = _SurfaceY;
                if (_WaveRange.z > 0.5)
                    surf = SAMPLE_TEXTURE2D_LOD(_WaveTex, sampler_linear_clamp, float2((i.wp.x - _WaveRange.x) / _WaveRange.y, 0.5), 0).r;
                float under = saturate((surf - i.wp.y) / 0.6 - 0.05);              // none above the line, full a little below it
                float t = _Time.y;
                // two slow, crossing swells; stepped in time so it shimmers rather than swims
                float ts = floor(t * 7.0) / 7.0;
                float2 off = float2(sin(i.wp.y * 5.0 + ts * 1.7) + sin(i.wp.x * 2.1 - ts * 1.2) * 0.6,
                                    cos(i.wp.x * 4.3 + ts * 1.4) * 0.8 + sin(i.wp.y * 2.7 - ts * 0.9) * 0.4);
                float px = 1.0 / _ScreenParams.y;
                off = round(off * _Strength / px) * px * under;                    // whole pixels
                return half4(SAMPLE_TEXTURE2D_LOD(_CameraSortingLayerTexture, sampler_point_clamp, suv + off, 0).rgb, 1);
            }
            ENDHLSL
        }
    }
}
