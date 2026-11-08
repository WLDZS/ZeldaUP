Shader "Zelda/GreatSkyIsland/OriginalSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Original albedo / material-array slice", 2D) = "white" {}
        [MainColor] _BaseColor ("Original constant color", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Original normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0,2)) = 1
        _UseNormal ("Use normal", Float) = 0
        _NormalPacked ("Unity packed normal encoding", Float) = 1
        _NormalY ("Normal Y direction", Float) = 1
        _DetailMap ("Original second albedo", 2D) = "white" {}
        [Normal] _DetailBumpMap ("Original second normal", 2D) = "bump" {}
        _UseDetailBlend ("Use original verified layer expression", Float) = 0
        _UseDetailNormal ("Blend original second normal", Float) = 0
        _DetailSpecularFromNormal ("Blend original normal B specular masks", Float) = 0
        _DetailUVSet ("Second albedo UV set", Float) = 1
        _DetailNormalUVSet ("Second normal UV set", Float) = 1
        _OpacityMap ("Original separate opacity mask", 2D) = "white" {}
        _OpacityChannel ("Opacity RGBA channel", Vector) = (1,0,0,0)
        _UseOpacityMask ("Use separate opacity mask", Float) = 0
        _AlphaClip ("Original alpha test", Float) = 0
        _Cutoff ("Original alpha-test reference", Range(0,1)) = 0.5
        _MaterialMap ("Original packed material map", 2D) = "white" {}
        _UseMaterialMap ("Use packed material map", Float) = 0
        _MetallicChannel ("Metallic RGBA channel (zero: constant)", Vector) = (0,0,0,0)
        _SmoothnessChannel ("Smoothness RGBA channel (zero: constant)", Vector) = (0,0,0,0)
        _OcclusionChannel ("Occlusion RGBA channel (zero: constant)", Vector) = (0,0,0,0)
        _Metallic ("Metallic constant", Range(0,1)) = 0
        _Smoothness ("Smoothness constant", Range(0,1)) = 0.25
        _OcclusionStrength ("Occlusion strength", Range(0,1)) = 1
        _SpecularMap ("Original specular mask", 2D) = "white" {}
        _SpecularChannel ("Specular RGBA channel", Vector) = (1,0,0,0)
        _UseSpecularMap ("Use specular mask", Float) = 0
        _SpecularScale ("Specular scalar", Range(0,2)) = 1
        _EmissionMap ("Original emission", 2D) = "white" {}
        [HDR] _EmissionColor ("Original emission color", Color) = (0,0,0,0)
        _UseEmission ("Use emission texture", Float) = 0
        _TransmissionMap ("Original leaf transmission", 2D) = "white" {}
        _TransmissionColor ("Leaf transmission color", Color) = (1,1,1,1)
        _Transmission ("Leaf transmission strength", Range(0,1)) = 0
        _VertexColorWeight ("Original vertex RGB contribution", Range(0,1)) = 0
        _VertexAlphaWeight ("Original vertex alpha contribution", Range(0,1)) = 0
        _BaseUVSet ("Albedo UV set", Float) = 0
        _NormalUVSet ("Normal UV set", Float) = 0
        _MaskUVSet ("Mask UV set", Float) = 0
        _EmissionUVSet ("Emission UV set", Float) = 0
        _UVRotation ("UV rotation (radians)", Float) = 0
        _Triplanar ("Use source-world triplanar projection", Float) = 0
        _WorldScale ("Source-world texture repetitions per meter", Float) = 0.25
        _SourceOrigin ("Source-world origin", Vector) = (375,1500,1325,0)
        _SourceMirrorX ("Source-world X handedness", Float) = -1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Original face culling", Float) = 2
        [HideInInspector] _Surface ("Original transparent surface", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Original RGB source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Original RGB destination blend", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlendAlpha ("Original alpha source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlendAlpha ("Original alpha destination blend", Float) = 0
        [Toggle] _ZWrite ("Original depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
        ZWrite [_ZWrite]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BumpMap_ST, _DetailMap_ST, _DetailBumpMap_ST, _OpacityMap_ST, _MaterialMap_ST, _SpecularMap_ST, _EmissionMap_ST, _TransmissionMap_ST;
        half4 _BaseColor, _EmissionColor, _TransmissionColor;
        float4 _SourceOrigin;
        half4 _OpacityChannel, _MetallicChannel, _SmoothnessChannel, _OcclusionChannel, _SpecularChannel;
        half _BumpScale, _UseNormal, _NormalPacked, _NormalY, _UseOpacityMask, _AlphaClip, _Cutoff;
        half _UseDetailBlend, _UseDetailNormal, _DetailSpecularFromNormal;
        half _UseMaterialMap, _Metallic, _Smoothness, _OcclusionStrength, _UseSpecularMap, _SpecularScale;
        half _UseEmission, _Transmission, _VertexColorWeight, _VertexAlphaWeight, _Surface;
        float _BaseUVSet, _NormalUVSet, _MaskUVSet, _EmissionUVSet, _UVRotation, _Triplanar, _WorldScale, _SourceMirrorX;
        float _DetailUVSet, _DetailNormalUVSet;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        TEXTURE2D(_DetailBumpMap); SAMPLER(sampler_DetailBumpMap);
        TEXTURE2D(_OpacityMap); SAMPLER(sampler_OpacityMap);
        TEXTURE2D(_MaterialMap); SAMPLER(sampler_MaterialMap);
        TEXTURE2D(_SpecularMap); SAMPLER(sampler_SpecularMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_TransmissionMap); SAMPLER(sampler_TransmissionMap);
        float3 _LightDirection;
        float3 _LightPosition;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            half4 color : COLOR;
            float2 uv0 : TEXCOORD0;
            float2 uv1 : TEXCOORD1;
            float2 uv2 : TEXCOORD2;
            float2 uv3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float4 uv01 : TEXCOORD3;
            float4 uv23 : TEXCOORD4;
            half4 color : TEXCOORD5;
            half fog : TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
            VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
            output.positionCS = pos.positionCS;
            output.positionWS = pos.positionWS;
            output.normalWS = normal.normalWS;
            output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
            output.uv01 = float4(input.uv0, input.uv1);
            output.uv23 = float4(input.uv2, input.uv3);
            output.color = input.color;
            output.fog = ComputeFogFactor(pos.positionCS.z);
            return output;
        }

        Varyings ShadowVert(Attributes input)
        {
            Varyings output = Vert(input);
            float3 direction = _LightDirection;
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                direction = normalize(_LightPosition - output.positionWS);
            #endif
            output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, normalize(output.normalWS), direction));
            #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #else
                output.positionCS.z = max(output.positionCS.z, output.positionCS.w * UNITY_NEAR_CLIP_VALUE);
            #endif
            return output;
        }

        float2 SurfaceUV(Varyings input, float set, float4 st)
        {
            float2 uv = set < 0.5 ? input.uv01.xy : set < 1.5 ? input.uv01.zw : set < 2.5 ? input.uv23.xy : input.uv23.zw;
            float s, c;
            sincos(_UVRotation, s, c);
            uv -= 0.5;
            uv = float2(c * uv.x - s * uv.y, s * uv.x + c * uv.y) + 0.5;
            return uv * st.xy + st.zw;
        }

        half3 ProjectionWeights(half3 normal)
        {
            half3 weights = pow(abs(normal), 4);
            return weights / max(dot(weights, half3(1,1,1)), 1e-4);
        }

        half4 ReadMap(TEXTURE2D_PARAM(map, mapSampler), Varyings input, float set, float4 st)
        {
            half4 result = half4(1,1,1,1);
            if (_Triplanar < 0.5)
            {
                result = SAMPLE_TEXTURE2D(map, mapSampler, SurfaceUV(input, set, st));
            }
            else
            {
                float3 sourcePosition = input.positionWS * float3(_SourceMirrorX,1,1) + _SourceOrigin.xyz;
                sourcePosition *= _WorldScale;
                half3 weights = ProjectionWeights(input.normalWS);
                result = SAMPLE_TEXTURE2D(map, mapSampler, sourcePosition.zy * st.xy + st.zw) * weights.x
                       + SAMPLE_TEXTURE2D(map, mapSampler, sourcePosition.xz * st.xy + st.zw) * weights.y
                       + SAMPLE_TEXTURE2D(map, mapSampler, sourcePosition.xy * st.xy + st.zw) * weights.z;
            }
            return result;
        }

        half Opacity(Varyings input, half baseAlpha)
        {
            half alpha = baseAlpha * _BaseColor.a * lerp(1, input.color.a, _VertexAlphaWeight);
            if (_UseOpacityMask > 0.5)
                alpha *= dot(ReadMap(TEXTURE2D_ARGS(_OpacityMap, sampler_OpacityMap), input, _MaskUVSet, _OpacityMap_ST), _OpacityChannel);
            if (_AlphaClip > 0.5)
                clip(alpha - _Cutoff);
            return alpha;
        }

        half3 DecodeSourceNormal(half4 raw)
        {
            if (_NormalPacked > 0.5)
            {
                half3 normal = UnpackNormalScale(raw, _BumpScale);
                normal.y *= _NormalY;
                return normal;
            }
            // Source map UNORM reconstruction; preserve packed B/A for specular masks.
            half2 xy = (raw.rg * 2.007874 - 1.007874) * _BumpScale;
            xy.y *= _NormalY;
            return half3(xy, sqrt(saturate(1 - dot(xy, xy))));
        }

        half3 SurfaceNormal(Varyings input, half faceSign, half detailBlend)
        {
            half3 normalWS = normalize(input.normalWS) * faceSign;
            if (_UseNormal < 0.5)
                return normalWS;
            if (_Triplanar > 0.5)
            {
                float3 sourcePosition = (input.positionWS * float3(_SourceMirrorX,1,1) + _SourceOrigin.xyz) * _WorldScale;
                half3 sourceNormal = normalWS * half3(_SourceMirrorX,1,1);
                half3 weights = ProjectionWeights(sourceNormal);
                half3 nx = DecodeSourceNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sourcePosition.zy * _BumpMap_ST.xy + _BumpMap_ST.zw));
                half3 ny = DecodeSourceNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sourcePosition.xz * _BumpMap_ST.xy + _BumpMap_ST.zw));
                half3 nz = DecodeSourceNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sourcePosition.xy * _BumpMap_ST.xy + _BumpMap_ST.zw));
                half3 result = half3(nx.z * sign(sourceNormal.x), nx.y, nx.x) * weights.x
                             + half3(ny.x, ny.z * sign(sourceNormal.y), ny.y) * weights.y
                             + half3(nz.x, nz.y, nz.z * sign(sourceNormal.z)) * weights.z;
                return normalize(result * half3(_SourceMirrorX,1,1));
            }
            half3 tangentNormal = DecodeSourceNormal(ReadMap(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), input, _NormalUVSet, _BumpMap_ST));
            if (_UseDetailNormal > 0.5)
            {
                half3 detailNormal = DecodeSourceNormal(ReadMap(TEXTURE2D_ARGS(_DetailBumpMap, sampler_DetailBumpMap), input, _DetailNormalUVSet, _DetailBumpMap_ST));
                tangentNormal = normalize(lerp(tangentNormal, detailNormal, detailBlend));
            }
            half3 tangent = normalize(input.tangentWS.xyz);
            half3 bitangent = cross(normalWS, tangent) * input.tangentWS.w;
            return NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal, half3x3(tangent, bitangent, normalWS)));
        }

        half SelectChannel(half4 sampleValue, half4 channel, half fallback)
        {
            return dot(abs(channel), half4(1,1,1,1)) > 0.5 ? saturate(dot(sampleValue, channel)) : fallback;
        }

        half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 base = ReadMap(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), input, _BaseUVSet, _BaseMap_ST);
            base.rgb *= lerp(half3(1,1,1), input.color.rgb, _VertexColorWeight);
            half detailBlend = 0;
            if (_UseDetailBlend > 0.5)
            {
                half4 detail = ReadMap(TEXTURE2D_ARGS(_DetailMap, sampler_DetailMap), input, _DetailUVSet, _DetailMap_ST);
                // Recovered from the verified original 203 NVN programs.
                // Vertex alpha and the second albedo alpha jointly shape moss edges.
                half v = input.color.a;
                detailBlend = saturate(2 * v) * (detail.a + (1 - detail.a) * saturate(2 * v - 1));
                base.rgb = lerp(base.rgb, detail.rgb, detailBlend);
            }
            half alpha = Opacity(input, base.a);
            half3 albedo = base.rgb * _BaseColor.rgb;
            half metallic = _Metallic, smoothness = _Smoothness, occlusion = 1;
            if (_UseMaterialMap > 0.5)
            {
                half4 packed = ReadMap(TEXTURE2D_ARGS(_MaterialMap, sampler_MaterialMap), input, _MaskUVSet, _MaterialMap_ST);
                metallic = SelectChannel(packed, _MetallicChannel, metallic);
                smoothness = SelectChannel(packed, _SmoothnessChannel, smoothness);
                occlusion = lerp(1, SelectChannel(packed, _OcclusionChannel, 1), _OcclusionStrength);
            }
            half specularMask = _SpecularScale;
            if (_UseSpecularMap > 0.5)
                specularMask *= dot(ReadMap(TEXTURE2D_ARGS(_SpecularMap, sampler_SpecularMap), input, _MaskUVSet, _SpecularMap_ST), _SpecularChannel);
            if (_DetailSpecularFromNormal > 0.5)
            {
                half spec0 = ReadMap(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), input, _NormalUVSet, _BumpMap_ST).b;
                half spec1 = ReadMap(TEXTURE2D_ARGS(_DetailBumpMap, sampler_DetailBumpMap), input, _DetailNormalUVSet, _DetailBumpMap_ST).b;
                specularMask = _SpecularScale * lerp(spec0, spec1, detailBlend);
            }
            BRDFData brdf = InitializeBRDFData(albedo, metallic, half3(0.04,0.04,0.04), smoothness, alpha, false, false);
            brdf.specular *= specularMask;
            brdf.grazingTerm *= specularMask;
            half3 normalWS = SurfaceNormal(input, IS_FRONT_VFACE(face, 1, -1), detailBlend);
            half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
            Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1,1,1,1), true, _Surface > 0.5);
            half3 color = SampleSH(normalWS) * brdf.diffuse * occlusion;
            color += LightingPhysicallyBased(brdf, mainLight, normalWS, viewDirection, true, false);
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1), true, normalWS);
                    color += LightingPhysicallyBased(brdf, light, normalWS, viewDirection, true, false);
                LIGHT_LOOP_END
            #endif
            if (_Transmission > 0)
            {
                half3 transmission = ReadMap(TEXTURE2D_ARGS(_TransmissionMap, sampler_TransmissionMap), input, _BaseUVSet, _TransmissionMap_ST).rgb;
                color += transmission * _TransmissionColor.rgb * albedo * _Transmission
                       * saturate(-dot(normalWS, mainLight.direction)) * mainLight.color * mainLight.shadowAttenuation;
            }
            half3 emission = _EmissionColor.rgb;
            if (_UseEmission > 0.5)
                emission *= ReadMap(TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap), input, _EmissionUVSet, _EmissionMap_ST).rgb;
            return half4(MixFog(color + emission, input.fog), alpha);
        }

        half4 DepthFrag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            half alpha = ReadMap(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), input, _BaseUVSet, _BaseMap_ST).a;
            Opacity(input, alpha);
            return 0;
        }
        ENDHLSL

        Pass
        {
            Name "OriginalSurface"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            Blend One Zero
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            Blend One Zero
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
    FallBack Off
}
