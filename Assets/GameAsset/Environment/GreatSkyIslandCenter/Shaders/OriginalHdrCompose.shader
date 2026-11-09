Shader "Zelda/Original/Island HDR Compose"
{
    Properties
    {
        _Saturation ("Native saturation bottom, top", Vector) = (0.99,1.17,0,0)
        _ExposureCompensation ("Unity brightness adjustment (EV)", Range(-4,4)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "OriginalHdrCompose"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _Saturation;
            float _ExposureCompensation;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 color = max(min(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp,
                    input.texcoord, 0).rgb, 10000.0), 0.0);
                // Explicit Unity visual calibration, before the native nonlinear
                // compose. Zero preserves the original equation and inputs.
                color *= exp2(_ExposureCompensation);
                // Original game AglShader.sharcb hdr_compose permutation0.
                // Constants come from the shipped NVN constant buffer, not ACES.
                float luminance = dot(color, float3(0.298900008, 0.586600006, 0.114399999));
                float mappedLuminance = 1.0 - exp2(luminance * -1.44269502);
                // The native division's continuous limit is1 at black.
                float ratio = luminance > 1e-6 ? mappedLuminance / luminance : 1.0;
                float3 mapped = saturate(lerp(color * ratio, 1.0 - exp2(color * -1.44269502),
                    mappedLuminance * mappedLuminance));
                float twiceAverage = dot(mapped, float3(0.666666687, 0.666666687, 0.666666687));
                float saturation = _Saturation.x + (_Saturation.y - _Saturation.x)
                    * (1.0 - (twiceAverage - 1.0) * (twiceAverage - 1.0));
                float largest = max(mapped.r, max(mapped.g, mapped.b));
                return float4(largest + (mapped - largest) * saturation, 1.0);
            }
            ENDHLSL
        }
    }
}
