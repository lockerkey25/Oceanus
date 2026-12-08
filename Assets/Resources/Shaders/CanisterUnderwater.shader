// The light of the water on the menu's can, drawn just over its (lit) sprite and under the painted words.
//   Sun from above  : what faces up is bright, what faces down or away falls into the water's dim light.
//   Caustics        : the waves focus the light into a moving net. It belongs to the water, not to the can, so it
//                     stays put while the can turns and bobs; it is strongest on surfaces facing up and
//                     drawn out into streaks down the sides.
//   Wet metal       : under water bare metal only has a soft, weak shine (rust none), and the edges that turn
//                     away pick up the colour of the water around them.
// One pass: rgb is light added, a is how much the can underneath is darkened.
Shader "Oceanus/CanisterUnderwater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Can", 2D) = "white" {}
        _NormalMap ("Normals", 2D) = "bump" {}
        _LightColor ("Light From Above", Color) = (0.75,0.93,1,1)
        _Water ("Water Around", Color) = (0.02,0.49,0.66,1)
        _Outline ("Outline (left alone)", Color) = (0.13,0.13,0.74,1)
        _Caustic ("Caustics", Range(0,2)) = 0.6
        _Shade ("Shade Underneath", Range(0,1)) = 0.4
        _Shine ("Wet Shine", Range(0,1)) = 0.16
        _CanRect ("World centre xy, size xy (set by script)", Vector) = (0,0,1,2)
        _Tilt ("Lean, radians (set by script)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor; half4 _Water; half4 _Outline; half _Caustic; half _Shade; half _Shine; float4 _CanRect; float _Tilt;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }

            float hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + float2(1, 1)), f.x), f.y);
            }
            // The same web of light as the water's own caustics (DepthFX/Caustics), smaller.
            float web(float2 w)
            {
                float now = _Time.y;
                float2 bent = w + (float2(noise(w * 0.9 + float2(now * 0.13, 0)), noise(w * 0.9 + float2(19.1, -now * 0.11))) - 0.5) * 0.9;
                float2 p = bent * 6.2831 - 250.0;
                float2 q = p; float c = 1.0; const float inten = 0.005;
                float time = now * 0.45 + 23.0;
                [unroll] for (int n = 0; n < 4; n++)
                {
                    float t = time * (1.0 - (3.5 / (n + 1.0)));
                    q = p + float2(cos(t - q.x) + sin(t + q.y), sin(t - q.y) + cos(t + q.x));
                    c += 1.0 / length(float2(p.x / (sin(q.x + t) / inten), p.y / (cos(q.y + t) / inten)));
                }
                c /= 4.0;
                c = 1.17 - pow(abs(c), 1.4);
                return pow(abs(c), 7.0);
            }

            half4 frag (V i) : SV_Target
            {
                // everything is worked out once per pixel of the can's art, so the light is pixel art too
                const float2 art = float2(184, 256);
                float2 uv = (floor(i.uv * art) + 0.5) / art;
                half4 can = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (can.a < 0.5) return 0;
                if (distance(can.rgb, _Outline.rgb) < 0.04) return 0;

                float3 n = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv).xyz * 2 - 1;
                float s = sin(_Tilt), c = cos(_Tilt);
                n = normalize(float3(n.x * c - n.y * s, n.x * s + n.y * c, n.z));   // the can leans: up is the world's up

                float2 local = (uv - 0.5) * _CanRect.zw;
                float2 world = _CanRect.xy + float2(local.x * c - local.y * s, local.x * s + local.y * c);

                const float3 sun = normalize(float3(0.22, 0.82, 0.52));
                float direct = saturate(dot(n, sun));
                float flicker = 0.9 + 0.2 * noise(float2(_Time.y * 0.9, 3.7));       // the waves overhead

                // caustics: laid on the world from above (across = x, away from us = how far round the can)
                float2 laid = float2(world.x + world.y * 0.28, n.z * _CanRect.z * 0.5 + world.y * 0.22);
                float net = floor(saturate(web(laid * 0.85)) * 5 + 0.5) / 5;
                float faces = saturate(n.y * 0.8 + n.z * 0.3 + 0.2);
                float light = (net * _Caustic * faces + pow(direct, 3) * 0.16) * flicker;
                float3 add = _LightColor.rgb * (can.rgb * 1.3 + 0.07) * light;

                // soft wet shine on what is not rusted
                float rust = saturate((can.r - can.b) * 4);
                float3 half3v = normalize(sun + float3(0, 0, 1));
                add += _LightColor.rgb * pow(saturate(dot(n, half3v)), 20) * _Shine * (1 - rust) * (0.7 + net);

                // the edges turning away take the water's colour
                float rim = pow(1 - saturate(n.z), 3);
                add += _Water.rgb * rim * 0.22;

                // dim where the sun does not reach: underneath, away from it, and lower down
                float dark = _Shade * (1 - saturate(direct * 0.9 + n.y * 0.25 + 0.3));
                dark += 0.10 * saturate(0.55 - uv.y);
                dark = saturate(dark + rim * 0.1);
                return half4(add * can.a, dark * can.a);
            }
            ENDHLSL
        }
    }
}
