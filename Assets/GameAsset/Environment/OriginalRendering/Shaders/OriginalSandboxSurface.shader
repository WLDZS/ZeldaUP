Shader "Zelda/Original/Sandbox Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Base color", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = .08
        _SpecularHighlights("Specular highlights", Float) = 1
        _ReceiveShadows("Receive shadows", Float) = 1
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _AlphaClip("Alpha clip", Float) = 0
        _Cutoff("Alpha cutoff", Range(0,1)) = .5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _EnvironmentCube("Original scene environment carrier", Cube) = "black" {}
        _EnvironmentFactors("SceneShadingInfo24/25/26", Vector) = (0,.5,1,0)
        _HemiTop("SceneShadingInfo28..30", Vector) = (0,0,0,0)
        _HemiBottom("SceneShadingInfo32..34", Vector) = (0,0,0,0)
        _SourceLightPrepassDiffuse("Original light prepass layer 0 carrier", Vector) = (0,0,0,0)
        _SourceLightPrepassSpecular("Original light prepass layer 1 carrier", Vector) = (0,0,0,0)
        _SourceCubeResponse("SceneShadingInfo72..75 constructor state", Vector) = (0,0,0,0)
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        ZWrite [_ZWrite]
        Pass
        {
            Name "SourceEnvironmentForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURECUBE(_EnvironmentCube); SAMPLER(sampler_EnvironmentCube);
            float4 _OriginalMainLightColor;
            float _OriginalCharacterBaseLightRatio;
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor;
                float4 _EnvironmentFactors, _HemiTop, _HemiBottom;
                float4 _SourceLightPrepassDiffuse, _SourceLightPrepassSpecular, _SourceCubeResponse;
                half _BumpScale, _Metallic, _Smoothness, _SpecularHighlights, _ReceiveShadows;
                half _AlphaClip, _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = normal.normalWS;
                output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float3 SourceEnvironment(float3 normalWS, float eyeDistance)
            {
                // Corrected AGL environment_renderer_env: source cubemap axes
                // mirror world Z. The old translator dropped normalWS.z here.
                float scale = rcp(max(abs(normalWS.x), max(abs(normalWS.y), abs(normalWS.z))));
                float3 cubeDirection = float3(normalWS.x, normalWS.y, -normalWS.z) * scale;
                float3 cube = SAMPLE_TEXTURECUBE_LOD(_EnvironmentCube, sampler_EnvironmentCube, cubeDirection, 3).rgb;
                float maximum = max(cube.r, max(cube.g, cube.b));
                float minimum = min(cube.r, min(cube.g, cube.b));
                float saturation = max(1 - minimum / (maximum + 1e-10), 1e-10);
                // Keep float: the original -.5 exponent reaches1e5 at gray,
                // which would overflow a half-precision intermediate.
                float chroma = _EnvironmentFactors.z * pow(saturation, _EnvironmentFactors.y - 1);
                float3 environment = (maximum + (cube - maximum) * chroma) * _EnvironmentFactors.x;
                float3 hemisphere = lerp(_HemiBottom.rgb, _HemiTop.rgb, normalWS.y * .5 + .5);
                // Original .0125 constant: cube near, hemisphere at80..160m.
                // The two original environment masks use neutral gain1 here.
                return lerp(environment, hemisphere, saturate(eyeDistance * .0125 - 1));
            }

            float3 SourceFieldLighting(float3 albedo, float3 normal, float3 viewDirection,
                float3 lightDirection, float shadow, float3 environment)
            {
                // Product system_shading program30 (field_hybrid), ordinary
                // non-SSS material. Match source truncation/masks before BRDF.
                float smoothness = float(uint(trunc(_Smoothness * 255.0)) & 252u) / 252.0;
                float metal = float(uint(trunc(_Metallic * 255.0)) & 248u) / 248.0;
                float roughness = 1.0 - smoothness;
                float ratio = _OriginalCharacterBaseLightRatio;
                float3 halfDirection = normalize(viewDirection + lightDirection);
                float nl = saturate(dot(normal, lightDirection * ratio));
                float nv = saturate(dot(normal, viewDirection));
                float nh = saturate(dot(normal, halfDirection * ratio));
                float alphaSquared = saturate(roughness * roughness + .01);
                alphaSquared *= alphaSquared;
                float k = (roughness + 1.0) * (roughness + 1.0) * .125;
                float distribution = 1.0 + (alphaSquared - 1.0) * nh * nh;
                float visibility = (nv * (1.0 - k) + k) * (nl * (1.0 - k) + k);
                float sourceSpec = alphaSquared * nl * shadow
                    / (distribution * distribution * visibility);
                sourceSpec *= ratio * ratio * ratio * ratio;
                float fresnel = pow(1.0 - saturate(dot(halfDirection * ratio,
                    lightDirection * ratio)), 5.0);
                float3 f0 = lerp(float3(.04,.04,.04), albedo, metal);
                float3 directSpec = sourceSpec * lerp(f0, float3(1,1,1), fresnel)
                    * _OriginalMainLightColor.rgb * .25;

                float3 reflected = reflect(-viewDirection, normal);
                float3 cubeDirection = float3(reflected.x, reflected.y, -reflected.z);
                float3 cube = SAMPLE_TEXTURECUBE_LOD(_EnvironmentCube,
                    sampler_EnvironmentCube, cubeDirection, roughness * 3.0).rgb;
                float ambientFresnel = pow(1.0 - nv, 5.0) / (4.0 - 3.0 * smoothness);
                // Ordinary prototype AO=1. The four source inputs are the
                // constructor state until the original GPU analysis is supplied.
                float ao = 1.0;
                float response = .15 + .85 * (1.0 + _SourceCubeResponse.x
                    * saturate(_SourceCubeResponse.y * ao + _SourceCubeResponse.w)
                    - pow(ao, _SourceCubeResponse.z));
                float3 cubeSpec = cube * lerp(f0, float3(1,1,1), ambientFresnel) * response;
                float specEnabled = _SpecularHighlights > .5 ? 1.0 : 0.0;

                // Existing analytic environment_renderer port supplies scene
                // ambient. The separately exposed prepass layers remain inputs;
                // their native render-target phase is not inferred from names.
                float3 diffuse = albedo * (1.0 - metal) *
                    (shadow * nl * _OriginalMainLightColor.rgb + environment
                        + _SourceLightPrepassDiffuse.rgb);
                return diffuse + (directSpec + cubeSpec) * specEnabled
                    + _SourceLightPrepassSpecular.rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                if (_AlphaClip > .5) clip(albedo.a - _Cutoff);
                half3 tangentNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 normal = normalize(input.normalWS);
                half3 tangent = normalize(input.tangentWS.xyz);
                half3 bitangent = cross(normal, tangent) * input.tangentWS.w;
                normal = NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal, half3x3(tangent, bitangent, normal)));
                half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 environment = SourceEnvironment(normal,
                    distance(input.positionWS, GetCameraPositionWS()));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord, input.positionWS,
                    half4(1,1,1,1), true, false);
                if (_ReceiveShadows < .5) sun.shadowAttenuation = 1;
                float3 color = SourceFieldLighting(albedo.rgb, normal, viewDirection,
                    sun.direction, sun.shadowAttenuation, environment);
                // Opaque non-emissive source G1 bit0=0: One/SrcAlpha resolves
                // to source RGB. User-authored emission is an explicit carrier.
                return half4(MixFog(color + _EmissionColor.rgb, input.fog), albedo.a);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _PARALLAXMAP
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SCREENSPACEREFLECTIONS_OFF
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
