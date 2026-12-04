// Yut/Character Sprite: makes a flat 2D drawing sit inside the lit 3D scene (12/4 analysis).
//  - Split tone: dark parts lean toward the scene colour (jade), bright parts toward warm candle light.
//  - White point: pure white is pulled down so the drawing is not brighter than the lighting allows.
//  - Rim: the drawing's outer edge picks up the backlight colour, like light wrapping round the silhouette.
//  - Bottom fade: the lower part sinks into shadow behind the table.
//  - Hard light: a colour laid over the drawing with Photoshop's Hard Light blend (cool room light).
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Saturation; float4 _ShadowTint; float4 _HighlightTint; float _TintAmount;
                float _WhitePoint; float _Brightness;
                float4 _RimColor; float _RimWidth; float _RimStrength; float _RimTop;
                float4 _FadeColor; float _FadeStart; float _FadeEnd; float _FadeAmount;
                float4 _HardLightColor; float _HardLightAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float fog : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float AlphaAt(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; }

            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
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
