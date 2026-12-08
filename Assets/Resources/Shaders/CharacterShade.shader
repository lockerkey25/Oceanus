// A character given a body by its own normal map (the sprite's _NormalMap secondary texture): brighter where it
// turns up toward the light from the surface, darker and bluer where it turns away, with a blue rim from below and
// behind. A face looking straight at the viewer keeps exactly its painted colour.
// It does its own lighting instead of using 2D lights, which would also light everything round the character
// and, held far enough off to model it, barely reached it. CharacterLight feeds it each frame.
Shader "Oceanus/CharacterShade"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _Axes ("Sprite right (xy) and up (zw) in the world", Vector) = (1,0,0,1)
        _Light ("Key strength", Float) = 0.9
        _Shade ("Shadow strength", Float) = 0.9
        _RimStrength ("Rim strength", Float) = 0.4
        _Bump ("Normal strength", Float) = 1
        _Ambient ("Scene light", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]
        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #pragma vertex ShadeVertex
            #pragma fragment ShadeFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                half2 flip : TEXCOORD5;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Axes;
                half _Light;
                half _Shade;
                half _RimStrength;
                half _Bump;
                half4 _Ambient;
            CBUFFER_END

            Varyings ShadeVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);

                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.flip = unity_SpriteProps.xy;
                return o;
            }

            half4 ShadeFragment(Varyings input) : SV_Target
            {
                half4 tex = CommonUnlitFragment(input, input.color);

                half3 local = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                local.xy *= input.flip * _Bump;
                half3 n = normalize(half3(_Axes.xy * local.x + _Axes.zw * local.y, max(local.z, 0.01)));

                // How much more (or less) it faces each light than a flat face would.
                const half3 key = half3(0.348, 0.795, 0.497);       // up, a little to the right, toward the viewer
                const half3 rim = half3(-0.551, -0.752, 0.361);     // below and behind
                half facing = dot(n, key) - key.z;
                half up = max(facing, 0);
                half down = saturate(-facing);
                half edge = max(dot(n, rim) - rim.z, 0);

                half3 lit = tex.rgb * (1 + _Light * up * half3(0.92, 0.98, 1.0));
                lit *= 1 - _Shade * down * (1 - half3(0.34, 0.46, 0.78));
                lit += _RimStrength * edge * half3(0.07, 0.34, 1.0) * (0.25 + tex.rgb * 0.75);
                return half4(lit * _Ambient.rgb, tex.a);
            }
            ENDHLSL
        }
    }
}
