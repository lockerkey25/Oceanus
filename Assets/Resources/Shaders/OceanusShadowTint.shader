// Full-screen colour grade drawn as a UI layer over everything (see ShadowTint.cs).
// _SrcBlend / _DstBlend choose how it combines:
//   One, OneMinusSrcColor : "screen" - lifts the darks to the colour, leaves whites alone
//   DstColor, Zero        : "multiply" - leans the rest slightly towards the colour
Shader "Oceanus/ShadowTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Colour", Color) = (0.07,0.05,0.2,1)
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 6
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off ZTest Always
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float4 vert (float4 pos : POSITION) : SV_POSITION { return UnityObjectToClipPos(pos); }
            fixed4 frag () : SV_Target { return fixed4(_Color.rgb, 1); }
            ENDCG
        }
    }
}
