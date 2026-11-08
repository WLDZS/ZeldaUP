Shader "Zelda/GreatSkyIsland/OriginalWaterfall"
{
    Properties
    {
        _BaseMap ("Original CmnWaterFall B", 2D) = "white" {}
        _SecondMap ("Original B pattern, second UV", 2D) = "white" {}
        _FoamMap ("Original CmnWaterFall A", 2D) = "white" {}
        _EdgeMap ("Original EdgeOut Gn3", 2D) = "white" {}
        _BumpMap ("Original TerraWater normal", 2D) = "bump" {}
        _BumpScale ("Original normal amplitude", Float) = 1
        _F0 ("Original NVN dielectric reflectance", Float) = 0.02
        _SpecularMask ("Original NVN specular mask", Float) = 1
        _PatternBlend ("Original constant value 0", Float) = 0.25
        _FoamPower ("Original constant value 1", Float) = 5
        _MaskPower ("Original constant value 2", Float) = 0.25
        _MaskDensity ("Original constant value 3", Float) = 0.3
        _MaskSpan ("Original constant value 4", Float) = 0.05
        _FirstIsland ("Original FirstIsland expression", Float) = 0
        _MaskRedSpan ("Original constant value 5", Float) = 0.5
        _EdgeStart ("Original constant value 6", Float) = 0.55
        _EndPosition ("Original constant value 7", Float) = 1
        _PatternColor ("Original constant color 1", Color) = (0.5,0.5,0.5,1)
        _FoamColor ("Original constant color 2", Color) = (0.6,0.6,0.6,1)
        _DarkColor ("Original constant color 3", Color) = (0.005,0.015,0.015,1)
        _RefractionColor ("Original constant color 0", Color) = (0.01,0.0475,0.075,1)
        _EndRefractionColor ("Original constant color 4", Color) = (0,0,0,1)
        _EndDarkColor ("Original constant color 5", Color) = (0,0,0,1)
        _RefractionStrength ("URP refraction carrier scale", Float) = 0.01
        _Cutoff ("Original alpha reference", Float) = 0.05
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Original face culling", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Original RGB source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Original RGB destination blend", Float) = 10
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlendAlpha ("Original alpha source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlendAlpha ("Original alpha destination blend", Float) = 0
        [Toggle] _ZWrite ("Original depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "OriginalWaterfall"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "OriginalFog.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SecondMap); SAMPLER(sampler_SecondMap);
            TEXTURE2D(_FoamMap); SAMPLER(sampler_FoamMap);
            TEXTURE2D(_EdgeMap); SAMPLER(sampler_EdgeMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _SecondMap_ST, _FoamMap_ST, _EdgeMap_ST, _BumpMap_ST;
            half4 _PatternColor, _FoamColor, _DarkColor, _RefractionColor, _EndRefractionColor, _EndDarkColor;
            half _BumpScale, _PatternBlend, _FoamPower, _MaskPower, _MaskDensity, _MaskSpan, _RefractionStrength, _Cutoff;
            half _FirstIsland, _MaskRedSpan, _EdgeStart, _EndPosition;
            half _F0, _SpecularMask;
            CBUFFER_END

            struct A
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 edgeUV : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 color : TEXCOORD4;
                float2 edgeUV : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A input)
            {
                V output = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.position.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.normal, input.tangent);
                output.position = p.positionCS;
                output.world = p.positionWS;
                output.normal = n.normalWS;
                output.tangent = half4(n.tangentWS, input.tangent.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.edgeUV = input.edgeUV;
                output.color = input.color;
                return output;
            }
            half4 Frag(V input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv0 = input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                float2 uv1 = input.uv * _SecondMap_ST.xy + _SecondMap_ST.zw;
                float2 uv2 = input.uv * _FoamMap_ST.xy + _FoamMap_ST.zw;
                float2 edgeSourceUV = _FirstIsland > 0.5 ? input.edgeUV : input.uv;
                float2 uv3 = edgeSourceUV * _EdgeMap_ST.xy + _EdgeMap_ST.zw;
                half4 a0 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0);
                half3 second = SAMPLE_TEXTURE2D(_SecondMap, sampler_SecondMap, uv1).rgb;
                half3 a1 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, uv2).rgb;
                half gn = SAMPLE_TEXTURE2D(_EdgeMap, sampler_EdgeMap, uv3).r;

                // Both original 201 programs were recovered from NVN. Their
                // vertex-channel meanings differ, so retain the separate cases.
                half core = (pow(abs(gn), _MaskPower) - a0.a * _MaskDensity)
                          * saturate(input.color.g / _MaskSpan);
                half q = core + input.color.b;
                half opacity = input.color.a;
                half endFade = 0;
                half foamWeight = 1;
                if (_FirstIsland > 0.5)
                {
                    half edge = saturate((input.color.g - _EdgeStart) / (1 - _EdgeStart));
                    q = lerp(core, core * saturate(input.color.r / _MaskRedSpan), edge);
                    opacity = input.color.b;
                    endFade = saturate((input.color.g - (_EndPosition - 0.1)) * 10);
                    foamWeight = input.color.b;
                }
                clip(q - 0.5);
                half alpha = saturate(q + 1) * opacity;
                clip(alpha - _Cutoff);
                half3 pattern = lerp(a0.rgb, second, _PatternBlend);
                half3 dark = lerp(_DarkColor.rgb, _EndDarkColor.rgb, endFade);
                half3 albedo = lerp(dark, _PatternColor.rgb, pattern)
                    + a1 * pow(abs(1 - input.color.g), _FoamPower) * _FoamColor.rgb * foamWeight;

                // Source material expression above is retained. Lighting and
                // screen-color access below use Unity's rendering interfaces.
                half2 normal0 = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap,
                    input.uv * _BumpMap_ST.xy + _BumpMap_ST.zw).rg * 2.007874 - 1.007874;
                half2 normal1 = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1).rg * 2.007874 - 1.007874;
                normal0 *= _BumpScale;
                normal1 *= _BumpScale;
                half3 tangentNormal = normalize(lerp(
                    half3(normal0, sqrt(saturate(1 - dot(normal0, normal0)))),
                    half3(normal1, sqrt(saturate(1 - dot(normal1, normal1)))), 0.5));
                half3 geometricNormal = normalize(input.normal);
                half3 tangent = normalize(input.tangent.xyz);
                half3 bitangent = cross(geometricNormal, tangent) * input.tangent.w;
                half3 normalWS = normalize(TransformTangentToWorld(tangentNormal, half3x3(tangent, bitangent, geometricNormal)));
                // Original NVN backface modification reflects only the
                // geometric-normal component; tangent-plane detail is kept.
                normalWS -= IS_FRONT_VFACE(face, 0, 2) * dot(normalWS, geometricNormal) * geometricNormal;
                Light sun = GetMainLight();
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float2 screen = GetNormalizedScreenSpaceUV(input.position);
                half3 refracted = SampleSceneColor(screen + tangentNormal.xy * _RefractionStrength);
                half3 refractionTint = lerp(_RefractionColor.rgb, _EndRefractionColor.rgb, endFade);
                // Source spec=1 and damage-alpha=0 give roughness=0. The
                // original constant pool contains F0=.02, and its environment
                // Fresnel polynomial is exactly (1-NdotV)^5.
                half smoothness = saturate(_SpecularMask);
                BRDFData brdf = InitializeBRDFData(albedo, 0, half3(_F0,_F0,_F0), smoothness, alpha, true, false);
                half3 color = SampleSH(normalWS) * brdf.diffuse
                    + LightingPhysicallyBased(brdf, sun, normalWS, view, true, false)
                    + refracted * refractionTint;
                half3 reflection = GlossyEnvironmentReflection(reflect(-view, normalWS), input.world,
                    brdf.perceptualRoughness, 1, screen, true);
                half fresnelBase = 1 - saturate(dot(normalWS, view));
                half fresnel = fresnelBase * fresnelBase * fresnelBase * fresnelBase * fresnelBase;
                color += reflection * EnvironmentBRDFSpecular(brdf, fresnel);
                return half4(OriginalIslandApplyFog(color, input.world), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
