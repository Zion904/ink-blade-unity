Shader "InkBlade/InkDetonateRing"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.78, 0.23, 0.17, 1)
        _InkColor("Ink Color", Color) = (0.09, 0.10, 0.12, 1)
        _VermilionColor("Vermilion Accent", Color) = (0.85, 0.23, 0.16, 1)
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
            Name "InkDetonateRingPass"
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
                half4 _VermilionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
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
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 d = (input.uv - 0.5) * 2.0;
                float r = length(d);
                if (r > 1.0) discard;

                float angle = atan2(d.y, d.x);
                float n1 = ValueNoise(float2(angle * 4.5 + 3.1, r * 6.0));
                float n2 = ValueNoise(float2(angle * 11.0 - 1.7, r * 9.0 + 4.2));
                float brush = n1 * 0.65 + n2 * 0.35;

                // Ragged outer pine-soot ink brushstroke ring.
                float outerR = r + (brush - 0.5) * 0.14;
                float outerRing = smoothstep(0.56, 0.68, outerR) * (1.0 - smoothstep(0.80, 0.94, outerR));
                float outerGaps = smoothstep(0.22, 0.52, n1);
                float inkMask = outerRing * lerp(0.55, 1.0, outerGaps);

                // Crisp vermilion inner flame/seal shockwave.
                float innerR = r + (n2 - 0.5) * 0.08;
                float innerRing = smoothstep(0.28, 0.37, innerR) * (1.0 - smoothstep(0.45, 0.56, innerR));

                // Radial ink splatter flecks beyond outer ring.
                float fleckNoise = ValueNoise(float2(angle * 18.0 + 7.2, r * 14.0));
                float fleckBand = smoothstep(0.76, 0.84, r) * (1.0 - smoothstep(0.92, 0.99, r));
                float flecks = smoothstep(0.78, 0.88, fleckNoise) * fleckBand;

                float totalAlpha = saturate((inkMask * 0.95 + innerRing * 0.88 + flecks * 0.80) * _BaseColor.a);
                clip(totalAlpha - 0.015);

                half3 col = lerp(_InkColor.rgb, _VermilionColor.rgb, saturate(innerRing * 1.1));
                col = lerp(col, _BaseColor.rgb, 0.22h);
                return half4(col, totalAlpha);
            }
            ENDHLSL
        }
    }
}
