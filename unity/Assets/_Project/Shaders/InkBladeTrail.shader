Shader "InkBlade/InkBladeTrail"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _InkColor("Ink Body Color", Color) = (0.09, 0.10, 0.12, 1)
        _EdgeGlowColor("Blade Edge Highlight", Color) = (0.97, 0.94, 0.85, 1)
        _BrushFreqU("Brush Length Frequency", Float) = 7.0
        _BrushFreqV("Brush Bristle Frequency", Float) = 26.0
        _DryBrushStrength("Dry Brush Strength", Range(0.0, 1.0)) = 0.65
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "InkBladeTrailPass"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _InkColor;
                half4 _EdgeGlowColor;
                float _BrushFreqU;
                float _BrushFreqV;
                half _DryBrushStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = saturate(input.uv.x);
                float v = saturate(input.uv.y);

                // Taper head (u=0) and tail (u=1) into a bold calligraphic brush-tip arc.
                float headTaper = smoothstep(0.0, 0.08, u);
                float tailTaper = pow(saturate(1.0 - u), 1.15);
                float halfWidth = max(0.03, 0.49 * headTaper * tailTaper + 0.05 * (1.0 - u));
                float distFromCenter = abs(v - 0.5);
                float bodyMask = 1.0 - smoothstep(halfWidth * 0.68, halfWidth, distFromCenter);

                // Keep leading 42% rich solid ink; concentrate flying-white dry-brush streaks in tail & outer edges.
                float bristle1 = ValueNoise(float2(u * _BrushFreqU, v * _BrushFreqV));
                float bristle2 = ValueNoise(float2(u * _BrushFreqU * 2.15 + 3.7, v * _BrushFreqV * 1.9 + 11.3));
                float streaks = bristle1 * 0.65 + bristle2 * 0.35;

                float tailDry = smoothstep(0.42, 0.98, u) * 0.72 * _DryBrushStrength;
                float edgeDry = smoothstep(0.55, 1.0, distFromCenter / max(halfWidth, 0.01)) * 0.30 * _DryBrushStrength;
                float flyingWhite = smoothstep(tailDry + edgeDry - 0.14, tailDry + edgeDry + 0.14, streaks);
                float solidHead = 1.0 - smoothstep(0.18, 0.48, u);
                float inkCoverage = max(solidHead * 0.95, flyingWhite);

                float alpha = bodyMask * inkCoverage * input.color.a * _BaseColor.a;
                clip(alpha - 0.015);

                // Crisp Xuan-paper / gold-white filament along the leading blade edge.
                float edgeFilament = exp(-pow((v - 0.78) / 0.11, 2.0)) * smoothstep(0.92, 0.08, u);
                float coreInk = smoothstep(0.0, 0.28, u);
                half3 vertexTint = input.color.rgb * _BaseColor.rgb;
                half3 inkRgb = lerp(vertexTint, _InkColor.rgb, coreInk * 0.85);
                half3 finalRgb = lerp(inkRgb, _EdgeGlowColor.rgb * max(vertexTint, half3(0.90h, 0.86h, 0.78h)), edgeFilament * 0.92);

                return half4(finalRgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
