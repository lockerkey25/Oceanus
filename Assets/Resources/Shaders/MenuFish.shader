// The menu aquarium's fish: shaded as round bodies from a normal map (made by MenuAquarium), lit by the sea above.
//   Sun from above : the back is bright, the belly falls into the water's dim light (in a few steps, like pixel art).
//   Wet scales     : a soft glint high on the flank, a thin bright rim on top, the water's colour underneath.
//   Caustics       : the waves overhead drag faint bands of light across whatever faces up.
// The blue outline is left as drawn. _Tint is the distance fog (far fish take on the water's colour).
Shader "Oceanus/MenuFish"
{
    Properties
    {
        [PerRendererData] _MainTex ("Fish", 2D) = "white" {}
        _BodyNormal ("Body Normals (linear)", 2D) = "bump" {}
        _Tint ("Distance Fog", Color) = (1,1,1,1)
        _LightColor ("Light From Above", Color) = (0.75,0.93,1,1)
        _Water ("Water Around", Color) = (0.02,0.49,0.66,1)
        _Outline ("Outline (left alone)", Color) = (0.13,0.13,0.74,1)
        _Strength ("Shading", Range(0,1)) = 1
        _Art ("Art pixels across, down (set by script)", Vector) = (44,27,0,0)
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
            TEXTURE2D(_BodyNormal); SAMPLER(sampler_BodyNormal);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; half4 _LightColor; half4 _Water; half4 _Outline; half _Strength; float4 _Art;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            V vert (A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                o.world = ws.xy;
                o.pos = TransformWorldToHClip(ws);
                o.uv = i.uv;
                return o;
            }

            half4 frag (V i) : SV_Target
            {
                half4 fish = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);

                // Which way the picture's right and up point in the world, from how the uv runs across the screen:
                // right for a fish that is mirrored or tipped, however the sprite was batched.
                float2 ux = ddx(i.uv), uy = ddy(i.uv), px = ddx(i.world), py = ddy(i.world);
                float det = ux.x * uy.y - uy.x * ux.y;
                det = abs(det) < 1e-12 ? 1e-12 : det;
                float2 right = normalize((px * uy.y - py * ux.y) / det);
                float2 up = normalize((py * ux.x - px * uy.x) / det);

                // the light is worked out once per pixel of the art, so it is pixel art too
                float2 uv = (floor(i.uv * _Art.xy) + 0.5) / _Art.xy;
                float3 m = SAMPLE_TEXTURE2D(_BodyNormal, sampler_BodyNormal, uv).xyz * 2 - 1;
                float3 n = normalize(float3(right * m.x + up * m.y, m.z));

                if (distance(fish.rgb, _Outline.rgb) < 0.06) return half4(fish.rgb * _Tint.rgb, fish.a);

                const float3 sun = normalize(float3(0.24, 0.82, 0.52));
                float lit = saturate(dot(n, sun) * 0.62 + 0.38);
                lit = floor(lit * 6 + 0.5) / 6;
                float3 shadow = lerp(float3(0.13, 0.20, 0.38), _Water.rgb, 0.14);
                float3 colour = fish.rgb * lerp(shadow, float3(1.22, 1.22, 1.18), lit);

                float glint = pow(saturate(dot(n, normalize(sun + float3(0, 0, 1)))), 22);
                colour += _LightColor.rgb * glint * (fish.rgb * 0.4 + 0.07);

                float turned = saturate(1 - n.z);
                colour += _LightColor.rgb * (fish.rgb + 0.05) * turned * turned * saturate(n.y) * 0.8;   // rim on the back
                colour += _Water.rgb * turned * turned * saturate(-n.y) * 0.3;           // the water's light underneath

                float t = _Time.y;
                float2 w = floor(i.world * 28.0) / 28.0;
                float wave = sin(w.x * 7.0 + t * 1.5 + sin(w.y * 5.0 - t)) * sin(w.x * 4.0 - t * 1.1 + w.y * 8.0);
                colour += _LightColor.rgb * (fish.rgb + 0.03) * smoothstep(0.45, 0.9, wave) * saturate(n.y + 0.35) * 0.22;

                colour = lerp(fish.rgb, colour, _Strength);
                return half4(colour * _Tint.rgb, fish.a);
            }
            ENDHLSL
        }
    }
}
