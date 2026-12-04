// Yut/Toon Prop  (12/4 Look 3D trial)
// Painted-look shader for the table props: light from every scene light is added up, then cut into
// 2-3 flat bands (teal shadow -> middle -> candle-warm lit), texture detail is blurred toward flat
// colour, and a second pass draws an inverted-hull ink outline of constant pixel width.
// Applied and reverted by Tools > Yut Duel > Look 3D. Property names _BaseMap/_BaseColor/_BumpMap/
// _EmissionColor match URP Lit so textures and colours carry over when the shader is switched.
Shader "Yut/Toon Prop"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Float) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5

        [Header(Painted surface)]
        _DetailFlatten("Flatten Texture Detail", Range(0,1)) = 0.4
        _FlattenMip("Flatten Blur (mip)", Range(0,10)) = 5
        _Saturation("Saturation", Range(0,2)) = 0.9
        _Exposure("Brightness", Range(0,3)) = 1

        [Header(Toon bands)]
        _ShadowTint("Shadow Tint (teal)", Color) = (0.36,0.5,0.52,1)
        _LitTint("Lit Tint (candle warm)", Color) = (1,0.93,0.82,1)
        _MidLevel("Middle Band", Range(0,1)) = 0.6
        _Threshold1("Shadow -> Middle", Range(0,1.5)) = 0.18
        _Threshold2("Middle -> Lit", Range(0,1.5)) = 0.55
        _BandSoftness("Band Edge Softness", Range(0.001,0.2)) = 0.03
        _LightScale("Light Scale", Range(0,4)) = 1
        _LightColorInfluence("Scene Light Colour Influence", Range(0,1)) = 0.35
        _AmbientWeight("Ambient", Range(0,1)) = 0.35

        [Header(Highlight and rim)]
        _SpecStrength("Hard Highlight", Range(0,1)) = 0
        _SpecPower("Highlight Size (higher = smaller)", Range(2,128)) = 24
        _SpecThreshold("Highlight Cut", Range(0,1)) = 0.5
        _RimColor("Rim Colour", Color) = (1,0.85,0.65,1)
        _RimStrength("Rim", Range(0,1)) = 0
        _RimWidth("Rim Width", Range(0,1)) = 0.25

        [Header(Ink outline)]
        _OutlineColor("Outline Colour", Color) = (0.09,0.06,0.05,1)
        _OutlineWidth("Outline Width (px at 1080p, 0 = off)", Range(0,6)) = 1.6
        _OutlineCenterBlend("Outline Corner Fix", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half _BumpScale;
        half4 _EmissionColor;
        half _DetailFlatten, _FlattenMip, _Saturation, _Exposure;
        half4 _ShadowTint, _LitTint;
        half _MidLevel, _Threshold1, _Threshold2, _BandSoftness, _LightScale, _LightColorInfluence, _AmbientWeight;
        half _SpecStrength, _SpecPower, _SpecThreshold;
        half4 _RimColor;
        half _RimStrength, _RimWidth;
        half4 _OutlineColor;
        half _OutlineWidth, _OutlineCenterBlend;
        CBUFFER_END

        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half   fog        : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            void AddLight(half3 n, half3 v, Light l, inout half intensity, inout half3 colour, inout half spec)
            {
                half ndl = saturate(dot(n, l.direction));
                half3 c = l.color * (l.distanceAttenuation * l.shadowAttenuation);
                half lum = dot(c, half3(0.299, 0.587, 0.114));
                intensity += lum * ndl;
                colour += c * ndl;
                half3 h = SafeNormalize(float3(l.direction) + float3(v));
                spec += pow(saturate(dot(n, h)), _SpecPower) * lum * step(0.001, ndl);
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Painted albedo: texture blurred toward its broad colours, then desaturated a touch.
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 flat = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uv, _FlattenMip);
                half3 albedo = lerp(tex.rgb, flat.rgb, _DetailFlatten) * _BaseColor.rgb;
                half grey = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = max(0, lerp(grey.xxx, albedo, _Saturation));

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 nWSv = normalize(input.normalWS);
                half3 tWS = normalize(input.tangentWS.xyz);
                half3 bWS = input.tangentWS.w * cross(nWSv, tWS);
                half3 nWS = NormalizeNormalPerPixel(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWSv)));
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half intensity = 0; half3 lightColour = 0; half specAcc = 0;
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                AddLight(nWS, viewWS, mainLight, intensity, lightColour, specAcc);
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_FORWARD_PLUS || USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                        AddLight(nWS, viewWS, light, intensity, lightColour, specAcc);
                    }
                    #endif
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                        AddLight(nWS, viewWS, light, intensity, lightColour, specAcc);
                    LIGHT_LOOP_END
                #endif

                // Flat bands: shadow / middle / lit.
                half x = intensity * _LightScale;
                half b1 = smoothstep(_Threshold1 - _BandSoftness, _Threshold1 + _BandSoftness, x);
                half b2 = smoothstep(_Threshold2 - _BandSoftness, _Threshold2 + _BandSoftness, x);
                half tone = b1 * _MidLevel + b2 * (1 - _MidLevel);
                half3 shade = lerp(_ShadowTint.rgb, _LitTint.rgb, tone);
                half3 hue = lightColour / max(max(lightColour.r, max(lightColour.g, lightColour.b)), 0.001);
                shade *= lerp(half3(1,1,1), hue, _LightColorInfluence * saturate(x * 4));

                half3 colour = albedo * shade * _Exposure;
                colour += albedo * max(0, SampleSH(nWS)) * _AmbientWeight;

                half spec = smoothstep(_SpecThreshold - _BandSoftness, _SpecThreshold + _BandSoftness, specAcc * _LightScale) * _SpecStrength;
                colour += spec * _LitTint.rgb;

                half fres = 1 - saturate(dot(nWS, viewWS));
                half rim = smoothstep(1 - _RimWidth - _BandSoftness, 1 - _RimWidth + _BandSoftness, fres) * _RimStrength * b1;
                colour += rim * _RimColor.rgb;

                colour += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
                return half4(MixFog(colour, input.fog), 1);
            }
            ENDHLSL
        }

        // Ink outline: back faces pushed out along the normal by a constant number of screen pixels.
        Pass
        {
            Name "InkOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma target 3.5
            #pragma multi_compile_fog

            struct OutlineAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct OutlineVaryings { float4 positionCS : SV_POSITION; half fog : TEXCOORD0; };

            OutlineVaryings vertOutline(OutlineAttributes v)
            {
                OutlineVaryings o;
                float4 pos = TransformObjectToHClip(v.positionOS.xyz);
                // Corner fix: lean the push direction toward "away from the object centre" so hard
                // edges (split normals) do not open gaps in the line.
                float3 fromCentre = v.positionOS.xyz / max(length(v.positionOS.xyz), 1e-5);
                float3 dirOS = lerp(v.normalOS, fromCentre, _OutlineCenterBlend);
                float3 dirWS = TransformObjectToWorldDir(dirOS, true);
                float2 dirCS = mul((float3x3)GetWorldToHClipMatrix(), dirWS).xy;
                dirCS /= max(length(dirCS), 1e-5);
                pos.xy += dirCS * _OutlineWidth * (_ScreenParams.y / 1080.0) * 2.0 / _ScreenParams.xy * pos.w;
                o.positionCS = pos;
                o.fog = ComputeFogFactor(pos.z);
                return o;
            }

            half4 fragOutline(OutlineVaryings i) : SV_Target
            {
                clip(_OutlineWidth - 0.001);
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
