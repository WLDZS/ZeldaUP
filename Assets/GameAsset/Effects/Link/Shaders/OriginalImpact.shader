Shader "Zelda/Effects/OriginalImpact"
{
    Properties
    {
        _BaseMap("Source sampler 0", 2D) = "white" {}
        _DetailMap("Source sampler 1", 2D) = "white" {}
        _GlowMap("Source sampler 2", 2D) = "white" {}
        _CurveMap("Source color and alpha curves", 2D) = "white" {}
        _ColorMode("Source color operation", Float) = 2
        _AlphaMode("Source alpha operation", Float) = 0
        _ColorScale("Source RGB scale", Float) = 1
        _SourceLife("Source lifetime in steps", Float) = 1
        _AlphaThreshold("Source alpha test threshold", Float) = 0
        _SoftParticleDistance("Soft intersection distance", Float) = 0
        _Uv0Transform("Sampler 0 scale and scroll", Vector) = (1,1,0,0)
        _Uv1Transform("Sampler 1 scale and scroll", Vector) = (1,1,0,0)
        _Uv2Transform("Sampler 2 scale and scroll", Vector) = (1,1,0,0)
        _Uv0Velocity("Sampler 0 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv1Velocity("Sampler 1 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv2Velocity("Sampler 2 scale and scroll increments", Vector) = (0,0,0,0)
        _Uv0Random("Sampler 0 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv1Random("Sampler 1 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv2Random("Sampler 2 scale and scroll randomness", Vector) = (0,0,0,0)
        _Uv0Rotation("Sampler 0 rotation", Vector) = (0,0,0,0)
        _Uv1Rotation("Sampler 1 rotation", Vector) = (0,0,0,0)
        _Uv2Rotation("Sampler 2 rotation", Vector) = (0,0,0,0)
        _Uv0Wrap("Sampler 0 wrap modes", Vector) = (0,0,0,0)
        _Uv1Wrap("Sampler 1 wrap modes", Vector) = (0,0,0,0)
        _Uv2Wrap("Sampler 2 wrap modes", Vector) = (0,0,0,0)
        _Uv0Grid("Sampler 0 grid and repeat", Vector) = (1,1,1,1)
        _Uv1Grid("Sampler 1 grid and repeat", Vector) = (1,1,1,1)
        _Uv2Grid("Sampler 2 grid and repeat", Vector) = (1,1,1,1)
        _Uv0Pattern("Sampler 0 pattern parameters", Vector) = (1,0,1,0)
        _Uv1Pattern("Sampler 1 pattern parameters", Vector) = (1,0,1,0)
        _Uv2Pattern("Sampler 2 pattern parameters", Vector) = (1,0,1,0)
        _Uv0Frames("Sampler 0 pattern table and mirror", Vector) = (1,0,0,0)
        _Uv1Frames("Sampler 1 pattern table and mirror", Vector) = (1,0,0,0)
        _Uv2Frames("Sampler 2 pattern table and mirror", Vector) = (1,0,0,0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Toggle] _ZWrite("Depth write", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZTest [_ZTest]
            ZWrite [_ZWrite]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);
            TEXTURE2D(_CurveMap); SAMPLER(sampler_CurveMap);
            CBUFFER_START(UnityPerMaterial)
                float _ColorMode, _AlphaMode, _ColorScale, _SourceLife;
                float _AlphaThreshold, _SoftParticleDistance;
                float4 _Uv0Transform, _Uv1Transform, _Uv2Transform;
                float4 _Uv0Velocity, _Uv1Velocity, _Uv2Velocity;
                float4 _Uv0Random, _Uv1Random, _Uv2Random;
                float4 _Uv0Rotation, _Uv1Rotation, _Uv2Rotation;
                float4 _Uv0Wrap, _Uv1Wrap, _Uv2Wrap;
                float4 _Uv0Grid, _Uv1Grid, _Uv2Grid;
                float4 _Uv0Pattern, _Uv1Pattern, _Uv2Pattern;
                float4 _Uv0Frames, _Uv1Frames, _Uv2Frames;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                // UV, AgePercent and StableRandomX in the renderer's stream order.
                float4 uvAgeRandom : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uvAgeRandom : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.uvAgeRandom = input.uvAgeRandom;
                return output;
            }
            float4 RandomValues(float seed)
            {
                // View-only stable variation, not a reproduction of the source RNG.
                return frac(sin(seed * 123.4567 + float4(1, 2, 3, 4)) * 43758.5453);
            }
            float WrapUV(float value, float mode)
            {
                if (mode < 0.5) return saturate(value);
                if (mode < 1.5) return frac(value);
                return 1.0 - abs(frac(value * 0.5) * 2.0 - 1.0);
            }
            float2 SourceUV(float2 uv, float steps, float seed, float4 transform,
                float4 velocity, float4 randomness, float4 rotation, float4 wrap,
                float4 grid, float4 pattern, float4 frames)
            {
                float4 random = RandomValues(seed);
                float4 variation = random * 2.0 - 1.0;
                float2 scale = transform.xy + randomness.xy * variation.xy + velocity.xy * steps;
                float2 scroll = transform.zw + randomness.zw * variation.zw + velocity.zw * steps;
                float angle = rotation.x + rotation.y * steps + rotation.z * variation.x;
                float sine, cosine;
                sincos(angle, sine, cosine);
                if (frames.z > 0.5 && random.z < 0.5) uv.x = 1.0 - uv.x;
                if (frames.w > 0.5 && random.w < 0.5) uv.y = 1.0 - uv.y;
                float2 centered = uv - 0.5;
                float2 rotated = float2(cosine * centered.x - sine * centered.y,
                    sine * centered.x + cosine * centered.y) + 0.5;
                float2 divisions = max(grid.xy, 1.0);
                float2 ratio = grid.zw / divisions;
                // Current source tables are identity or all-zero. Keep the selected
                // random frame stable; source loop-random reseeding is not reproduced.
                float frame = pattern.y > 3.5 && frames.y > 0.5
                    ? floor(random.y * max(1.0, frames.x)) : 0.0;
                float2 tile = float2(fmod(frame, divisions.x), floor(frame / divisions.x));
                float2 result = (rotated * ratio - 0.5) * scale + tile / divisions - scroll + 0.5;
                return float2(WrapUV(result.x, wrap.x), WrapUV(result.y, wrap.y));
            }
            half3 SourceColor(half3 color0, half3 color1, half3 texture0, half3 texture1, half3 texture2)
            {
                if (_ColorMode < 0.5) return color0;
                half3 weight = texture0;
                if (_ColorMode >= 1.5) weight *= texture0;
                if (_ColorMode >= 2.5 && _ColorMode < 3.5) weight *= texture1 * texture1 * texture2 * texture2;
                if (_ColorMode >= 3.5) weight *= texture1 * texture2;
                return lerp(color1, color0, weight);
            }
            half SourceAlpha(half alpha0, half alpha1, half texture0, half texture1, half texture2)
            {
                if (_AlphaMode < 0.5) return saturate(texture0 * alpha0);
                if (_AlphaMode < 1.5) return saturate(texture0 * alpha0 * alpha1);
                half mask = texture0;
                if (_AlphaMode >= 2.5 && _AlphaMode < 4.5) mask *= texture1;
                if (_AlphaMode >= 3.5 && _AlphaMode < 4.5) mask *= texture2;
                if (_AlphaMode >= 4.5) mask = texture2 * (texture0 + texture1);
                return saturate((mask - alpha0) * alpha1);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float age = saturate(input.uvAgeRandom.z);
                float curveU = age * (127.0 / 128.0) + (0.5 / 128.0);
                half4 color0 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 0.25));
                half4 color1 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 0.75));
                float steps = age * _SourceLife;
                float seed = input.uvAgeRandom.w;
                float2 uv0 = SourceUV(input.uvAgeRandom.xy, steps, seed + 0.0 * 0.31415,
                    _Uv0Transform, _Uv0Velocity, _Uv0Random, _Uv0Rotation, _Uv0Wrap, _Uv0Grid, _Uv0Pattern, _Uv0Frames);
                float2 uv1 = SourceUV(input.uvAgeRandom.xy, steps, seed + 1.0 * 0.31415,
                    _Uv1Transform, _Uv1Velocity, _Uv1Random, _Uv1Rotation, _Uv1Wrap, _Uv1Grid, _Uv1Pattern, _Uv1Frames);
                float2 uv2 = SourceUV(input.uvAgeRandom.xy, steps, seed + 2.0 * 0.31415,
                    _Uv2Transform, _Uv2Velocity, _Uv2Random, _Uv2Rotation, _Uv2Wrap, _Uv2Grid, _Uv2Pattern, _Uv2Frames);
                half4 texture0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0);
                half4 texture1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1);
                half4 texture2 = SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, uv2);
                // Recovered BNSH fragment operations: Alpha0 is a dissolve threshold
                // in modes 2..5 and never becomes an extra RGB brightness multiplier.
                half alpha = SourceAlpha(color0.a, color1.a, texture0.a, texture1.a, texture2.a);
                // RenderGraph clears missing depth to Unity's small default texture.
                if (_SoftParticleDistance > 0.0 && _CameraDepthTexture_TexelSize.z > 4.0 && _CameraDepthTexture_TexelSize.w > 4.0)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    alpha *= saturate((sceneDepth - input.eyeDepth) / _SoftParticleDistance);
                }
                if (alpha <= _AlphaThreshold) discard;
                half3 color = SourceColor(color0.rgb, color1.rgb, texture0.rgb, texture1.rgb, texture2.rgb) * _ColorScale;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
