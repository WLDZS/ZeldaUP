Shader "Zelda/Effects/OriginalBlade"
{
    Properties
    {
        _BaseMap("Original sampler 0 RGBA", 2D) = "white" {}
        _DetailMap("Original sampler 1 RGBA", 2D) = "white" {}
        _MaskMap("Original sampler 2 RGBA", 2D) = "white" {}
        [HDR] _Color0("Source color / alpha 0", Color) = (1,1,1,1)
        [HDR] _Color1("Source color / alpha 1", Color) = (1,1,1,1)
        _ColorScale("Source HDR scale", Float) = 1
        _Mode("Original shader variation", Float) = 1504
        _AlphaThreshold("Source alpha threshold", Float) = 0
        _SoftDistance("Soft intersection distance", Float) = 0
        _FacingRange("Source facing fade range", Vector) = (0,0.5,0,0)
        _EnvironmentColor("Unresolved original environment factor", Color) = (1,1,1,1)
        _DistortionPixels("Source screen distortion amplitude", Float) = 50
        _Uv0Transform("Sampler 0 scale / scroll", Vector) = (1,1,0,0)
        _Uv1Transform("Sampler 1 scale / scroll", Vector) = (1,1,0,0)
        _Uv2Transform("Sampler 2 scale / scroll", Vector) = (1,1,0,0)
        _Uv0Grid("Sampler 0 divisions / repeat", Vector) = (1,1,1,1)
        _Uv1Grid("Sampler 1 divisions / repeat", Vector) = (1,1,1,1)
        _Uv2Grid("Sampler 2 divisions / repeat", Vector) = (1,1,1,1)
        _Uv0Wrap("Sampler 0 wrap", Vector) = (0,0,0,0)
        _Uv1Wrap("Sampler 1 wrap", Vector) = (0,0,0,0)
        _Uv2Wrap("Sampler 2 wrap", Vector) = (0,0,0,0)
        _Uv0Random("Sampler 0 random scroll", Vector) = (0,0,0,0)
        _Uv1Random("Sampler 1 random scroll", Vector) = (0,0,0,0)
        _Uv2Random("Sampler 2 random scroll", Vector) = (0,0,0,0)
        _UvRotation("Sampler rotations", Vector) = (0,0,0,0)
        _TrailRandom("Per-trail UV random sample", Vector) = (0.5,0.5,0,0)
        [HideInInspector] _SwordBlurParams("Source width / window frames / offset frames", Vector) = (1.3,3,0.2,0)
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color0, _Color1, _EnvironmentColor, _FacingRange;
                float4 _Uv0Transform, _Uv1Transform, _Uv2Transform;
                float4 _Uv0Grid, _Uv1Grid, _Uv2Grid;
                float4 _Uv0Wrap, _Uv1Wrap, _Uv2Wrap;
                float4 _Uv0Random, _Uv1Random, _Uv2Random, _UvRotation, _TrailRandom;
                float _Mode, _ColorScale, _AlphaThreshold, _SoftDistance, _DistortionPixels;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half4 color : COLOR;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            float Wrap(float value, float mode)
            {
                if (mode < 0.5) return saturate(value);
                if (mode < 1.5) return frac(value);
                return 1.0 - abs(frac(value * 0.5) * 2.0 - 1.0);
            }
            float2 SourceUV(float2 uv, float4 transform, float4 grid, float4 wrap, float rotation, float2 randomScroll)
            {
                float2 centered = uv * grid.zw / max(grid.xy, 1.0) - 0.5;
                float sine, cosine; sincos(rotation, sine, cosine);
                centered = float2(centered.x * cosine - centered.y * sine,
                    centered.x * sine + centered.y * cosine);
                float2 result = centered * transform.xy - transform.zw
                    + (1.0 - 2.0 * _TrailRandom.xy) * randomScroll + 0.5;
                // 源线性像素行直接写入 PNG；在完成原寻址后转换 Unity PNG 的 V 方向。
                return float2(Wrap(result.x, wrap.x), 1.0 - Wrap(result.y, wrap.y));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv0 = SourceUV(input.uv, _Uv0Transform, _Uv0Grid, _Uv0Wrap, _UvRotation.x, _Uv0Random.xy);
                float2 uv1 = SourceUV(input.uv, _Uv1Transform, _Uv1Grid, _Uv1Wrap, _UvRotation.y, _Uv1Random.xy);
                float2 uv2 = SourceUV(input.uv, _Uv2Transform, _Uv2Grid, _Uv2Wrap, _UvRotation.z, _Uv2Random.xy);
                half4 t0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0);
                half4 t1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv1);
                half4 t2 = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv2);
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float soft = 1.0;
                if (_SoftDistance > 0.0 && _CameraDepthTexture_TexelSize.z > 4.0 && _CameraDepthTexture_TexelSize.w > 4.0)
                {
                    float depth = SampleSceneDepth(screenUV);
                    float sceneDepth = IsPerspectiveProjection() ? LinearEyeDepth(depth, _ZBufferParams) : LinearDepthToEyeDepth(depth);
                    float eyeDepth = -TransformWorldToView(input.positionWS).z;
                    soft = saturate((sceneDepth - eyeDepth) / _SoftDistance);
                }
                half3 rgb;
                half alpha;
                if (_Mode == 8.0)
                {
                    // Original Dist samples the scene; missing opaque input disables only this layer.
                    if (_CameraOpaqueTexture_TexelSize.z <= 4.0 || _CameraOpaqueTexture_TexelSize.w <= 4.0) discard;
                    float clipW = IsPerspectiveProjection() ? max(0.0001, -TransformWorldToView(input.positionWS).z) : 1.0;
                    float2 distortion = (t0.rg * t0.rg - 0.5) * _DistortionPixels
                        * _CameraOpaqueTexture_TexelSize.xy / clipW;
                    rgb = SampleSceneColor(screenUV + distortion) * _Color0.rgb;
                    alpha = soft * saturate(t1.a * t2.a * _Color0.a);
                }
                else if (_Mode == 7.0)
                {
                    rgb = _Color0.rgb;
                    alpha = soft * saturate(t0.a * t1.a * _Color0.a);
                }
                else if (_Mode == 9.0)
                {
                    rgb = _Color0.rgb;
                    alpha = saturate(t0.a * _Color0.a);
                }
                else if (_Mode == 10.0)
                {
                    rgb = _Color0.rgb;
                    alpha = saturate(t0.a * t1.a * t2.a * _Color0.a);
                }
                else if (_Mode == 11.0)
                {
                    rgb = _Color0.rgb;
                    alpha = saturate((t0.a * t1.a - _Color0.a) * _Color1.a);
                }
                else
                {
                    bool singleTexture = _Mode == 1503.0 || _Mode == 1504.0;
                    half3 product = singleTexture ? t0.rgb : t0.rgb * t1.rgb * t2.rgb;
                    rgb = lerp(_Color1.rgb, _Color0.rgb, product * product);
                    alpha = soft * saturate((singleTexture ? t0.a : t2.a * (t0.a + t1.a)) * _Color0.a * _Color1.a);
                    if (_Mode == 0.0)
                    {
                        float facing = abs(dot(normalize(input.normalWS), normalize(GetWorldSpaceViewDir(input.positionWS))));
                        alpha *= smoothstep(_FacingRange.x, _FacingRange.y, facing);
                    }
                    // Native 1504 also combines environment-cube/fog uniforms; neutral until supplied.
                    if (singleTexture) rgb *= _EnvironmentColor.rgb;
                }
                alpha = saturate(alpha * input.color.a);
                if (alpha <= _AlphaThreshold) discard;
                return half4(rgb * input.color.rgb * _ColorScale, alpha);
            }
            ENDHLSL
        }
    }
}
