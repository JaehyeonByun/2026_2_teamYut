// Yut/Character Sprite: makes a flat 2D drawing sit inside the lit 3D scene (12/4 analysis).
//  - Split tone: dark parts lean toward the scene colour (jade), bright parts toward warm candle light.
//  - White point: pure white is pulled down so the drawing is not brighter than the lighting allows.
//  - Rim: the drawing's outer edge picks up the backlight colour, like light wrapping round the silhouette.
//  - Bottom fade: the lower part sinks into shadow behind the table.
//  - Hard light: a colour laid over the drawing with Photoshop's Hard Light blend (cool room light).
//  - Ink outline: thickens the drawing's outer line by inking texels near the silhouette edge
//    (inside the sprite, so a tight sprite mesh never clips it).
//  - Blend test (12/8): scene light + auto normal map, and a blur for background layers.
// Also used for painted background layers (rim and fade off, Brightness > 1 for glowing layers).
Shader "Yut/Character Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Saturation ("Saturation", Range(0, 1.5)) = 0.85
        _ShadowTint ("Shadow tint (dark parts)", Color) = (0.55, 0.78, 0.74, 1)
        _HighlightTint ("Highlight tint (bright parts)", Color) = (1.0, 0.93, 0.82, 1)
        _TintAmount ("Tint amount", Range(0, 1)) = 0.55
        _WhitePoint ("White point", Range(0.5, 1)) = 0.86
        _Brightness ("Brightness (above 1 glows with Bloom)", Range(0, 4)) = 1
        [HDR] _RimColor ("Rim colour", Color) = (0.45, 1.1, 0.95, 1)
        _RimWidth ("Rim width (texels)", Range(0, 24)) = 7
        _RimStrength ("Rim strength", Range(0, 2)) = 0.7
        _RimTop ("Rim mostly on upper body (0 = everywhere)", Range(0, 1)) = 0.6
        _FadeColor ("Bottom fade colour", Color) = (0.03, 0.09, 0.085, 1)
        _FadeStart ("Bottom fade start (0 = bottom)", Range(0, 1)) = 0.32
        _FadeEnd ("Bottom fade end", Range(0, 1)) = 0.0
        _FadeAmount ("Bottom fade amount", Range(0, 1)) = 0.75
        _HardLightColor ("Hard light colour", Color) = (0.36, 0.52, 0.62, 1)
        _HardLightAmount ("Hard light amount (0 = off)", Range(0, 1)) = 0
        _InkColor ("Outer ink colour", Color) = (0.08, 0.06, 0.06, 1)
        _InkWidth ("Outer ink width (texels)", Range(0, 30)) = 10
        _InkAmount ("Outer ink amount (0 = off)", Range(0, 1)) = 0
        _BlurRadius ("Blur radius (texels, 0 = off)", Range(0, 24)) = 0
        [Normal][NoScaleOffset] _NormalMap ("Normal map (scene light)", 2D) = "bump" {}
        _NormalStrength ("Normal map strength", Range(0, 2)) = 1
        _LightAmount ("Scene light amount (0 = off)", Range(0, 1)) = 0
        _LightAmbient ("Scene light: ambient floor", Range(0, 1)) = 0.45
        _LightScale ("Scene light: strength", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Saturation; float4 _ShadowTint; float4 _HighlightTint; float _TintAmount;
                float _WhitePoint; float _Brightness;
                float4 _RimColor; float _RimWidth; float _RimStrength; float _RimTop;
                float4 _FadeColor; float _FadeStart; float _FadeEnd; float _FadeAmount;
                float4 _HardLightColor; float _HardLightAmount;
                float4 _InkColor; float _InkWidth; float _InkAmount;
                float _BlurRadius; float _NormalStrength; float _LightAmount; float _LightAmbient; float _LightScale;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float fog : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float AlphaAt(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; }

            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // Blur (background depth-of-field test): 12 taps on two rings around the texel.
                if (_BlurRadius > 0.01)
                {
                    float2 d = _MainTex_TexelSize.xy * _BlurRadius;
                    half4 acc = tex;
                    [unroll] for (int k = 0; k < 8; k++)
                    {
                        float a = k * 0.785398;
                        acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(cos(a), sin(a)) * d);
                    }
                    [unroll] for (int k2 = 0; k2 < 4; k2++)
                    {
                        float a2 = k2 * 1.570796 + 0.785398;
                        acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(cos(a2), sin(a2)) * d * 0.5);
                    }
                    tex = acc / 13.0;
                }
                tex *= i.color;
                clip(tex.a - 0.002);
                float3 rgb = tex.rgb;
                float lum = dot(rgb, float3(0.2126, 0.7152, 0.0722));
                rgb = lerp(lum.xxx, rgb, _Saturation);
                float3 tint = lerp(_ShadowTint.rgb, _HighlightTint.rgb, smoothstep(0.15, 0.85, lum));
                rgb = lerp(rgb, rgb * tint, _TintAmount);
                rgb *= _WhitePoint * _Brightness;

                // Hard light (Photoshop blend): blend colour below 0.5 multiplies, above 0.5 screens.
                if (_HardLightAmount > 0.001)
                {
                    float3 b = saturate(rgb), c = _HardLightColor.rgb;
                    float3 hard = lerp(2.0 * b * c, 1.0 - 2.0 * (1.0 - b) * (1.0 - c), step(0.5, c));
                    rgb = lerp(rgb, hard, _HardLightAmount);
                }

                // Scene light (blend test): the sprite takes the colour and strength of the real lights at its
                // position. The normal map (auto-generated, pillow-shaped) bends the light round the silhouette.
                if (_LightAmount > 0.001)
                {
                    float3 N = normalize(TransformObjectToWorldNormal(float3(0, 0, -1)));
                    float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    if (dot(N, V) < 0) N = -N;
                    float3 T = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                    float3 B = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv), _NormalStrength);
                    float3 n = normalize(T * nTS.x + B * nTS.y + N * nTS.z);
                    float3 diffuse = 0;
                    Light mainLight = GetMainLight();
                    diffuse += mainLight.color * mainLight.distanceAttenuation * saturate(dot(n, mainLight.direction) * 0.5 + 0.5);
                    #if defined(_ADDITIONAL_LIGHTS)
                        InputData inputData = (InputData)0;
                        inputData.positionWS = i.positionWS;
                        inputData.normalWS = n;
                        inputData.viewDirectionWS = V;
                        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                        #if USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP
                        UNITY_LOOP for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                        {
                            Light dl = GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1));
                            diffuse += dl.color * dl.distanceAttenuation * dl.shadowAttenuation * saturate(dot(n, dl.direction) * 0.5 + 0.5);
                        }
                        #endif
                        uint pixelLightCount = GetAdditionalLightsCount();
                        LIGHT_LOOP_BEGIN(pixelLightCount)
                            Light light = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                            diffuse += light.color * light.distanceAttenuation * light.shadowAttenuation * saturate(dot(n, light.direction) * 0.5 + 0.5);
                        LIGHT_LOOP_END
                    #endif
                    float3 lit = _LightAmbient + diffuse * _LightScale;
                    rgb = lerp(rgb, rgb * lit, _LightAmount);
                }

                // Rim: how much transparent space lies around this texel (8 taps at the rim width).
                if (_RimStrength > 0.001 && _RimWidth > 0.01)
                {
                    float2 d = _MainTex_TexelSize.xy * _RimWidth;
                    float around = AlphaAt(i.uv + float2(d.x, 0)) + AlphaAt(i.uv - float2(d.x, 0))
                                 + AlphaAt(i.uv + float2(0, d.y)) + AlphaAt(i.uv - float2(0, d.y))
                                 + AlphaAt(i.uv + d * 0.7071) + AlphaAt(i.uv - d * 0.7071)
                                 + AlphaAt(i.uv + float2(d.x, -d.y) * 0.7071) + AlphaAt(i.uv + float2(-d.x, d.y) * 0.7071);
                    float edge = saturate(1.0 - around / 8.0) * tex.a;
                    float upper = lerp(1.0, smoothstep(0.25, 0.85, i.uv.y), _RimTop);
                    rgb += _RimColor.rgb * edge * upper * _RimStrength;
                }

                // Outer ink: if any of 8 taps at the ink width is transparent, this texel is on the outline.
                if (_InkAmount > 0.001 && _InkWidth > 0.01)
                {
                    float2 d = _MainTex_TexelSize.xy * _InkWidth;
                    float m = min(min(min(AlphaAt(i.uv + float2(d.x, 0)), AlphaAt(i.uv - float2(d.x, 0))),
                                      min(AlphaAt(i.uv + float2(0, d.y)), AlphaAt(i.uv - float2(0, d.y)))),
                                  min(min(AlphaAt(i.uv + d * 0.7071), AlphaAt(i.uv - d * 0.7071)),
                                      min(AlphaAt(i.uv + float2(d.x, -d.y) * 0.7071), AlphaAt(i.uv + float2(-d.x, d.y) * 0.7071))));
                    float ink = smoothstep(0.6, 0.15, m) * _InkAmount;
                    rgb = lerp(rgb, _InkColor.rgb, ink);
                }

                // Bottom fade into the shadow behind the table.
                float fade = smoothstep(_FadeStart, _FadeEnd, i.uv.y) * _FadeAmount;
                rgb = lerp(rgb, _FadeColor.rgb, fade);

                rgb = MixFog(rgb, i.fog);
                return half4(rgb, tex.a);
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
