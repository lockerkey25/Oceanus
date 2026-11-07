// Draws a sprite as one flat colour: the sprite's shape (its alpha) in the renderer's colour.
// Used by ItemOutlines. The ordinary sprite shader multiplies the colour into the sprite's own
// picture, so a dark bag got a nearly black "outline" and a white bag a bright one. This one
// ignores the picture's colours, so every outline is exactly the colour it is told to be.
// It is built the same way as Unity's own 2D unlit sprite shader (so the SpriteRenderer's colour
// and flip settings reach it), and it is unlit, so the water's light never changes it.
Shader "Oceanus/FlatSprite"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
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
            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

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
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);

                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;   // unity_SpriteColor is the SpriteRenderer's colour
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                // The sprite's alpha gives the shape; the colour is only the renderer's colour.
                half4 tex = CommonUnlitFragment(input, half4(1, 1, 1, 1));
                return half4(input.color.rgb, tex.a * input.color.a);
            }
            ENDHLSL
        }
    }
}
