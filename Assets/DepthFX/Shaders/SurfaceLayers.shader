// The ocean surface in perspective, built from LAYERS like a classic pixel-art ocean level, instead of
// stretching one image: the wave band of the ocean art is cut into horizontal slices, and each slice is
// a flat layer at its own distance:
//   - drawn at the art's own pixel size (never stretched),
//   - placed where perspective puts that distance (y = camY + (surface - camY) / z), so the slices crowd
//     together and get cropped as they approach the horizon,
//   - scrolling slower the farther away it is (parallax),
//   - fading toward the water colour with distance.
// The nearest slice's top edge is the LIVE wave line (the mask), so it moves with the water.
// Camera under water: the underside of the surface, from the waterline down to the horizon, then plain
// water. Camera above water: the top of the sea, from the waterline up to a hazy horizon, then the sky.
// Drawn on a screen quad; DepthFX sets the _ (set by script) values every frame.
Shader "Oceanus/DepthFX/SurfaceLayers"
{
    Properties
    {
        _MainTex ("Water Art (set by script)", 2D) = "white" {}
        _UVRect ("Art UV Rect (set by script)", Vector) = (0,0,1,1)
        _ArtSize ("Art size in pixels (set by script)", Vector) = (576,324,0,0)
        _TileW ("Art Tile Width, world (set by script)", Float) = 8.85
        _BandFrac ("Wave Band (top fraction of the art)", Range(0.1,1)) = 0.42
        _Slices ("Slices", Range(2,16)) = 8
        _Far ("Horizon (0-1, smaller = farther)", Range(0.03,0.6)) = 0.12
        _LayerFog ("Fog With Distance", Range(0,1)) = 0.55
        _FogColor ("Fog / Plain Water", Color) = (0.05,0.47,0.66,1)
        _Grade ("Art Grade: toward rgb, by a", Color) = (0,0,0,0)
        _TopTint ("Sea Top Tint (seen from above)", Color) = (0.75,0.88,0.95,1)
        _HorizonColor ("Horizon Haze", Color) = (0.70,0.86,0.95,1)
        _BelowFade ("Fade Below Horizon (0 = opaque)", Range(0,1)) = 0
        _Alpha ("Whole Sea Fade (1 = shown)", Range(0,1)) = 1
        _DepthBlur ("Depth Blur at the horizon (world, 0 = sharp)", Range(0,0.2)) = 0
        _Drift ("Drift (world/sec)", Float) = 0
        _CamPos ("Camera XY (set by script)", Vector) = (0,0,0,0)
        _SurfaceY ("Surface Y (set by script)", Float) = 3
        _WaveTex ("Wave Heights (set by script)", 2D) = "black" {}
        _WaveRange ("Wave X Range (set by script)", Vector) = (0,1,0,0)
        _MinUnderDepth ("Underside as seen from at least this deep (world)", Float) = 0.8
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
            TEXTURE2D(_MainTex); SamplerState sampler_point_clamp;
            TEXTURE2D(_WaveTex); SamplerState sampler_linear_clamp;
            CBUFFER_START(UnityPerMaterial)
                float4 _UVRect; float4 _ArtSize; float _TileW; float _BandFrac; float _Slices; float _Far; float _LayerFog;
                half4 _FogColor; half4 _TopTint; half4 _HorizonColor; float _BelowFade; float _Drift;
                float4 _CamPos; float _SurfaceY; float4 _WaveRange; float _MinUnderDepth; half4 _Grade; float _Alpha; float _DepthBlur;
            CBUFFER_END
            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float2 wp : TEXCOORD0; };
            V vert (A i) { V o; float3 w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(w); o.wp = w.xy; return o; }

            // One art pixel, exactly: column from world x (wraps every tile), row counted DOWN from the top of the art.
            half4 artPixelT(float X, float rowFromTop, float tileW)
            {
                float col = floor(frac(X / tileW) * _ArtSize.x);
                float row = clamp(floor(rowFromTop), 0, _ArtSize.y - 1);
                float2 uv = float2(_UVRect.x + (col + 0.5) / _ArtSize.x * _UVRect.z,
                                   _UVRect.y + _UVRect.w - (row + 0.5) / _ArtSize.y * _UVRect.w);
                half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_point_clamp, uv, 0);
                c.rgb = lerp(c.rgb, _Grade.rgb, _Grade.a);               // 0 = the art as drawn
                return c;
            }
            half4 artPixel(float X, float rowFromTop) { return artPixelT(X, rowFromTop, _TileW); }

            float waveAt(float x)
            {
                if (_WaveRange.z < 0.5) return _SurfaceY;
                return SAMPLE_TEXTURE2D_LOD(_WaveTex, sampler_linear_clamp, float2((x - _WaveRange.x) / _WaveRange.y, 0.5), 0).r;
            }

            half4 sea (float2 wp)
            {
                float S = _SurfaceY, camY = _CamPos.y;
                float wave = waveAt(wp.x);                                // the live wave line is the mask
                // Below the waterline it is ALWAYS the water (layered underside), even when the camera has
                // risen above the surface (otherwise the old flat ocean art behind showed through). Above the
                // waterline: the sea's top, only while the camera is above the surface; else the sky.
                bool under = wp.y <= wave;
                float sdRaw = S - camY;                                   // > 0: camera under water
                if (!under && sdRaw > -0.02) return 0;
                // Under the line, lay the slices out as seen from at least Min Under Depth below the surface
                // (a virtual eye), so a camera above the water still gets a continuous underwater look.
                float cy = under ? min(camY, S - _MinUnderDepth) : camY;
                float sd = S - cy;

                float px = _TileW / _ArtSize.x;                           // world size of one art pixel
                int K = (int)clamp(_Slices, 2, 16);
                float bandRows = _ArtSize.y * _BandFrac;
                float sliceRows = max(1, floor(bandRows / K));
                float zFar = 1 / _Far;

                // UNDER WATER: the layers overlap like a classic pixel-art ocean. Every layer reaches down past its
                // own wavy top edge and the FARTHEST one is drawn on top (nearest = backmost), so a layer's lower end
                // is simply covered by the next one's top edge. That edge is a pixel-stepped wobble, not a ruler line,
                // so no slice looks cut off. (The plain water below the last layer is the last layer of all.)
                if (under)
                {
                    float ampRows = min(sliceRows * 0.45, 5.0);
                    [loop] for (int k = K; k >= 0; k--)
                    {
                        float z0 = pow(zFar, k / (float)K);
                        float y0 = cy + sd / z0;
                        float par = 1 - 1 / z0;
                        // Near is big, far is small: the art is drawn smaller the farther the layer, and each layer
                        // is shifted, mirrored and slightly stretched on its own, so no two read as copies.
                        float sc = pow(1 / z0, 0.55) * 1.45;                    // the waves are drawn bigger
                        float hk = frac(sin(k * 12.9898 + 4.1) * 43758.5453);
                        float tileK = _TileW * sc * lerp(0.8, 1.3, frac(hk * 7.0));
                        float pxK = px * sc;
                        float X = wp.x - _CamPos.x * par + _Time.y * _Drift / z0 + hk * tileK * 3.0;
                        // two slow swells bend the layer sideways, so the same piece of art never lines up twice
                        X += sin(X * 0.21 + k * 1.7) * 1.1 + sin(X * 0.063 + k * 2.9) * 2.4;
                        if (fmod((float)k, 2.0) > 0.5) X = -X;
                        float top = y0;
                        if (k == 0) top = wave;
                        else
                        {
                            float cell = floor(X / pxK / 3.0);
                            float w = (sin(cell * 0.37 + k * 3.1) + 0.6 * sin(cell * 0.91 + k * 1.7) + 0.4 * sin(cell * 0.13 + k * 5.3)) * 0.5;
                            top = y0 + floor(w * ampRows + 0.5) * pxK;
                        }
                        if (wp.y > top) continue;
                        float fogK = (min(k, K - 1) / (float)(K - 1)) * _LayerFog;
                        if (k == K)
                        {
                            half3 plainC = artPixel(0.5 * _TileW, _ArtSize.y - 2).rgb;
                            float yH = cy + sd / zFar;
                            half al = _BelowFade > 0 ? saturate(1 - (yH - wp.y) / max(0.01, _BelowFade * 6)) : 1;
                            return half4(lerp(plainC, _FogColor.rgb, _LayerFog * 0.6), al);
                        }
                        float r = max(0, (top - wp.y)) / pxK;
                        r = (r % sliceRows) + k * sliceRows;
                        half4 c = artPixelT(X, r, tileK);
                        return half4(lerp(c.rgb, _FogColor.rgb, fogK), 1);
                    }
                    return 0;
                }

                // Deep below every slice (most of the screen when the camera is low): skip the slice search.
                bool pastAll = under && wp.y <= cy + sd / zFar;
                // Find this pixel's slice: slice k spans from its own line y_k to the next slice's line.
                [loop] for (int k = 0; k < K && !pastAll; k++)
                {
                    float z0 = pow(zFar, k / (float)K), z1 = pow(zFar, (k + 1) / (float)K);
                    float y0 = cy + sd / z0, y1 = cy + sd / z1;          // y0 is nearer the surface line
                    bool inSlice = under ? (wp.y <= (k == 0 ? wave : y0) && wp.y > y1)
                                         : (wp.y >= (k == 0 ? wave : y0) && wp.y < y1);
                    if (!inSlice) continue;

                    // Native pixel size: rows counted from the slice's own line, repeating if the slice is
                    // taller than its art (near), cropped if shorter (far). Never stretched.
                    float r = abs(wp.y - y0) / px;
                    r = (r % sliceRows) + k * sliceRows;
                    float par = 1 - 1 / z0;                               // farther = slower
                    float X = wp.x - _CamPos.x * par + _Time.y * _Drift / z0;
                    half4 c = artPixel(X, r);
                    float fogT = (k / (float)(K - 1)) * _LayerFog;
                    if (under)
                        return half4(lerp(c.rgb, _FogColor.rgb, fogT), 1);
                    half3 top = lerp(c.rgb * _TopTint.rgb, _HorizonColor.rgb, saturate(fogT * 1.2));
                    return half4(top, 1);
                }

                // Past the farthest slice.
                if (!under) return 0;                                     // above water: the sky beyond the horizon
                half3 plain = artPixel(0.5 * _TileW, _ArtSize.y - 2).rgb; // the plain water under the waves
                float yH = cy + sd / zFar;
                half a = _BelowFade > 0 ? saturate(1 - (yH - wp.y) / max(0.01, _BelowFade * 6)) : 1;
                return half4(lerp(plain, _FogColor.rgb, _LayerFog * 0.6), a);
            }

            // Depth of field, on the far layers only: sharp for most of the way to the horizon, then softening over the
            // last of it. The plain water beyond the last slice has nothing in it to soften.
            half4 frag (V i) : SV_Target
            {
                float2 wp = i.wp;
                float radius = 0;
                if (_DepthBlur > 0.001)
                {
                    float wave = waveAt(wp.x);
                    bool under = wp.y <= wave;
                    float cy = under ? min(_CamPos.y, _SurfaceY - _MinUnderDepth) : _CamPos.y;
                    float horizon = cy + (_SurfaceY - cy) * _Far;                        // where the farthest slice lies
                    float farness = (wp.y - wave) / (abs(horizon - wave) < 0.01 ? 0.01 : horizon - wave);
                    if (farness > 0.72 && farness < 1.15) radius = _DepthBlur * saturate((farness - 0.72) / 0.28);
                }
                // Nine soft taps there, one where it is sharp (one call in a loop keeps the compiled shader small).
                int taps = radius > 0 ? 9 : 1;
                half4 sum = 0;                                                           // colour weighed by its alpha
                [loop] for (int n = 0; n < taps; n++)
                {
                    float2 off = radius > 0 ? float2(n % 3 - 1, n / 3 - 1) : float2(0, 0);
                    float w = radius > 0 ? (2 - abs(off.x)) * (2 - abs(off.y)) / 16.0 : 1.0;
                    half4 tap = sea(wp + off * radius);
                    sum += half4(tap.rgb * tap.a, tap.a) * w;
                }
                half4 c = half4(sum.rgb / max(sum.a, 0.0001), sum.a);
                c.a *= _Alpha;
                return c;
            }
            ENDHLSL
        }
    }
}
