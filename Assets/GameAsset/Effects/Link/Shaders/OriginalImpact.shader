Shader "Zelda/Effects/OriginalImpact"
{
    Properties
    {
        _BaseMap("Original primary mask", 2D) = "white" {}
        _DetailMap("Original detail mask", 2D) = "white" {}
        _GlowMap("Original glow mask", 2D) = "white" {}
        _CurveMap("Source HDR color and alpha curves", 2D) = "white" {}
        _TextureCount("Source sampler count", Float) = 1
        _UseColor1("Secondary source color enabled", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha [_DstBlend]
            ZTest [_ZTest]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);
            TEXTURE2D(_CurveMap); SAMPLER(sampler_CurveMap);
            CBUFFER_START(UnityPerMaterial)
                float _TextureCount;
                float _UseColor1;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                // UV + Custom1.x (normalized particle age), configured by the builder.
                float3 uvAge : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvAge : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uvAge = input.uvAge;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float age = saturate(input.uvAge.z) * (127.0 / 128.0) + (0.5 / 128.0);
                half4 color0 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(age, 0.25));
                half4 color1 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(age, 0.75));
                half mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvAge.xy).a;
                half detail = _TextureCount > 1.5 ? SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, input.uvAge.xy).a : 1;
                half glow = _TextureCount > 2.5 ? SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, input.uvAge.xy).a : 0;
                // Explicit Unity approximation of the NVN combiner: primary coverage,
                // detail modulation and secondary-colored glow; source curves remain HDR.
                half alpha = max(0, color0.a * color1.a);
                half coverage = saturate(mask * detail + glow);
                half3 color = lerp(color0.rgb, lerp(color1.rgb, color0.rgb, mask), _UseColor1) + color1.rgb * glow;
                // Alpha above one represents brightness, rather than invalid blend opacity.
                color *= max(1, alpha);
                return half4(color, coverage * saturate(alpha));
            }
            ENDHLSL
        }
    }
}
