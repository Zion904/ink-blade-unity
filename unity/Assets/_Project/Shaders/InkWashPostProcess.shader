Shader "InkBlade/InkWashPostProcess"
{
    Properties
    {
        _OutlineColor("Outline Ink Color", Color) = (0.098, 0.110, 0.129, 1)
        _OutlineThickness("Outline Thickness", Range(0.5, 3.0)) = 1.15
        _DepthSensitivity("Depth Sensitivity", Range(0.1, 4.0)) = 1.2
        _NormalSensitivity("Normal Sensitivity", Range(0.1, 3.0)) = 0.55
        _OutlineFadeStart("Outline Fade Start", Float) = 14.0
        _OutlineFadeEnd("Outline Fade End", Float) = 38.0
        _PaperTint("Xuan Paper Tint", Color) = (0.949, 0.925, 0.878, 1)
        _PaperGrainStrength("Paper Grain Strength", Range(0.0, 0.2)) = 0.055
        _VignetteStrength("Ink Vignette Strength", Range(0.0, 0.5)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "InkWashPostProcessPass"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineThickness;
                float _DepthSensitivity;
                float _NormalSensitivity;
                float _OutlineFadeStart;
                float _OutlineFadeEnd;
                half4 _PaperTint;
                half _PaperGrainStrength;
                half _VignetteStrength;
            CBUFFER_END

            // Global parameter pushed by SamuraiCombatController; stays outside UnityPerMaterial for SRP Batcher safety.
            float _InkIssenWhiteout;

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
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

            float SampleLinearDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(saturate(uv)), _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half3 sceneCol = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;

                float issen = saturate(_InkIssenWhiteout);
                float2 texel = (_ScreenParams.zw - 1.0) * (_OutlineThickness + issen * 0.45);
                float2 uv0 = uv + float2(-texel.x, -texel.y);
                float2 uv1 = uv + float2( texel.x,  texel.y);
                float2 uv2 = uv + float2( texel.x, -texel.y);
                float2 uv3 = uv + float2(-texel.x,  texel.y);

                // 4-tap Roberts Cross on linear eye depth and normals.
                float d0 = SampleLinearDepth(uv0);
                float d1 = SampleLinearDepth(uv1);
                float d2 = SampleLinearDepth(uv2);
                float d3 = SampleLinearDepth(uv3);
                float minDepth = min(min(d0, d1), min(d2, d3));
                float depthDiff = sqrt((d0 - d1) * (d0 - d1) + (d2 - d3) * (d2 - d3));
                float depthThreshold = 0.25 + minDepth * 0.035;
                float edgeDepth = smoothstep(depthThreshold, depthThreshold + 0.35, depthDiff * _DepthSensitivity);

                float3 n0 = SampleSceneNormals(saturate(uv0));
                float3 n1 = SampleSceneNormals(saturate(uv1));
                float3 n2 = SampleSceneNormals(saturate(uv2));
                float3 n3 = SampleSceneNormals(saturate(uv3));
                float3 nd0 = n0 - n1;
                float3 nd1 = n2 - n3;
                float normalDiff = sqrt(dot(nd0, nd0) + dot(nd1, nd1));
                float edgeNormal = smoothstep(0.45, 0.90, normalDiff * _NormalSensitivity);

                float skyMask = step(minDepth, _ProjectionParams.z * 0.95);
                float distFade = 1.0 - smoothstep(_OutlineFadeStart, max(_OutlineFadeEnd, _OutlineFadeStart + 0.1), minDepth);
                float edge = max(edgeDepth, edgeNormal) * skyMask * distFade;

                half3 color = lerp(sceneCol, _OutlineColor.rgb, saturate(edge * (0.90 + issen * 0.10)));

                // Static (zero-flicker) procedural Xuan-paper mulberry fiber grain.
                float2 grainUv = uv * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                float fiberH = ValueNoise(grainUv * float2(22.0, 140.0));
                float fiberV = ValueNoise(grainUv * float2(130.0, 18.0) + 7.13);
                float wash = ValueNoise(grainUv * 7.5 + 2.4);
                float paperMask = ((fiberH * 0.38 + fiberV * 0.32 + wash * 0.30) - 0.5) * 2.0;
                color = lerp(color, color * lerp(half3(1.0h, 1.0h, 1.0h), _PaperTint.rgb, 0.65h) + _PaperTint.rgb * (paperMask * 0.09h), _PaperGrainStrength);

                // Soft ink-wash vignette around frame corners.
                float2 centered = (uv - 0.5) * 2.0;
                float vignette = smoothstep(0.65, 1.55, dot(centered, centered));
                color = lerp(color, _OutlineColor.rgb, vignette * _VignetteStrength);

                // Issen whiteout: crisp high-contrast ink-wash silhouette while preserving vermilion/gold accents.
                if (issen > 0.001)
                {
                    half luma = dot(color, half3(0.299h, 0.587h, 0.114h));
                    half maxC = max(color.r, max(color.g, color.b));
                    half minC = min(color.r, min(color.g, color.b));
                    half chroma = (maxC - minC) * step(color.b, color.r);
                    half keepAccent = smoothstep(0.18h, 0.42h, chroma);

                    half bw = smoothstep(0.22h, 0.58h, luma);
                    half3 silhouette = lerp(_OutlineColor.rgb * 0.72h, _PaperTint.rgb * 1.04h, bw);
                    silhouette = lerp(silhouette, _OutlineColor.rgb * 0.55h, saturate(edge * 1.25));
                    half3 targetCol = lerp(silhouette, color * 1.15h, keepAccent);
                    color = lerp(color, targetCol, issen);
                }

                return half4(saturate(color), 1.0h);
            }
            ENDHLSL
        }
    }
}
