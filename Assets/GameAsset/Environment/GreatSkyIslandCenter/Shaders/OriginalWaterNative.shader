Shader "Zelda/GreatSkyIsland/OriginalWaterNative"
{
    Properties
    {
        _BumpMap ("Original TerraWater normal", 2D) = "bump" {}
        _MaskMap ("Original linear depth-color pattern", 2D) = "white" {}
        _AlbedoColor ("Original constant color 0", Color) = (1,1,1,1)
        _DeepAlbedoColor ("Original constant color 1", Color) = (0.001,0.0085,0.011,1)
        _DepthScale ("Original constant color 3: depth scales", Vector) = (0.07,0.65,0.9,6)
        _DepthBias ("Original constant color 5: depth biases", Vector) = (0,1.06,0.8525,0)
        _MaskGain ("Original constant color 4 B", Float) = 1
        _ShoreBoost ("Original constant value 0", Float) = 0.3
        _SpecularGain ("Original constant value 1", Float) = 0.99
        _DepthPower ("Original constant value 3", Float) = 0.25
        _F0 ("Original NVN constant-pool F0", Float) = 0.02
        _UVScaleOffset0 ("Original world-XZ SRT0", Vector) = (0.1,0.1,0,0)
        _UVScaleOffset1 ("Original world-XZ SRT1", Vector) = (0.2,0.2,0,0)
        _UVScaleOffset2 ("Original world-XZ SRT2", Vector) = (0.2,0.2,0,0)
        _UVScaleOffset4 ("Original third-normal SRT4", Vector) = (1,1,0,0)
        _UVScaleOffset5 ("Original mask-warp SRT5", Vector) = (1,1,0,0)
        _UVRotation5 ("Original SRT5 rotation", Float) = 0
        _MeshUV ("Original mesh-UV expression", Float) = 0
        _ThirdNormal ("Original three-normal expression", Float) = 0
        _NormalContextAdd ("Original third-normal base weights", Vector) = (0,0,1,0)
        _NormalContextGain ("Original normal context gain", Float) = 30
        _ThirdNormalScale ("Original additional normal scale", Float) = 0
        _UnityProjectionCarrier ("Unity camera bridge for unresolved native Context", Float) = 0
        _MaskWarp ("Original indirect scale 4", Vector) = (-0.1,-0.1,0,0)
        _RefractionWarp ("Original indirect scale 1", Vector) = (0.15,0.15,0,0)
        _ProjectionScale ("URP projection-context bridge (zero: unwarped)", Vector) = (0,0,0,0)
        _SourceOrigin ("Original source origin", Vector) = (375,1500,1325,0)
        _SourceMirrorX ("Source X handedness", Float) = -1
    }
    SubShader
    {
        // Native custom material performs its own background-color composite.
        // It writes depth with no fixed-function alpha blend.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One Zero
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "OriginalFog.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _AlbedoColor, _DeepAlbedoColor;
            float4 _DepthScale, _DepthBias, _UVScaleOffset0, _UVScaleOffset1, _UVScaleOffset2;
            float4 _UVScaleOffset4, _UVScaleOffset5, _NormalContextAdd;
            float4 _MaskWarp, _RefractionWarp, _ProjectionScale, _SourceOrigin;
            float _SourceMirrorX, _UVRotation5, _MeshUV, _ThirdNormal;
            float _NormalContextGain, _ThirdNormalScale, _UnityProjectionCarrier;
            half _MaskGain, _ShoreBoost, _SpecularGain, _DepthPower, _F0;
            CBUFFER_END
            struct A
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                float4 t : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 p : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 t : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A input)
            {
                V output = (V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p = GetVertexPositionInputs(input.p.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(input.n, input.t);
                output.p = p.positionCS; output.world = p.positionWS; output.n = n.normalWS;
                output.t = half4(n.tangentWS, input.t.w * GetOddNegativeScale());
                output.uv = input.uv;
                return output;
            }
            float2 SourceUV(float2 worldXZ, float4 srt)
            {
                float2 uv = worldXZ * srt.xy + srt.zw;
                // Source TXTG row orientation and FBRES->Unity V conversion.
                return float2(uv.x, 1 - uv.y);
            }
            float EyeDepth(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 Frag(V input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 source = input.world * float3(_SourceMirrorX,1,1) + _SourceOrigin.xyz;
                float eye = -TransformWorldToView(input.world).z;
                float inverseEye = rcp(max(eye, 0.001));
                float2 sourceCoord = _MeshUV > 0.5 ? float2(input.uv.x, 1-input.uv.y) : source.xz;
                half2 n0 = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, SourceUV(sourceCoord, _UVScaleOffset0)).rg * 2.007874 - 1.007874;
                half2 n1 = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, SourceUV(sourceCoord, _UVScaleOffset1)).rg * 2.007874 - 1.007874;
                // Original normalmap_blend_method=1: add XY, retain second Z.
                // The distinct A06 expression instead retains the first Z.
                half2 zNormal = _ThirdNormal > 0.5 ? n0 : n1;
                half3 tn = normalize(half3(n0 + n1, sqrt(saturate(1 - dot(zNormal,zNormal)))));
                if (_ThirdNormal > 0.5)
                {
                    half2 n4 = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, SourceUV(sourceCoord, _UVScaleOffset4)).rg * 2.007874 - 1.007874;
                    // Native equation: clamp(invContext*V1.x+C2.xyz)*N01
                    // plus C2.r*N4.xy. Native Context[17] is reflected as
                    // cGSysCtxFovyParam. Its packing is not yet established;
                    // Unity tan(half vertical FOV) is an explicit carrier.
                    float inverseFovy = rcp(max(abs(UNITY_MATRIX_P._m11), 0.001));
                    half3 weight = saturate(_NormalContextAdd.xyz + inverseFovy * _NormalContextGain);
                    tn = normalize(half3(tn.xy * weight.xy + n4 * _ThirdNormalScale, tn.z * weight.z));
                }
                half3 normal = normalize(input.n);
                half3 tangent = normalize(input.t.xyz);
                half3 bitangent = cross(normal, tangent) * input.t.w;
                normal = normalize(TransformTangentToWorld(tn, half3x3(tangent,bitangent,normal)));
                float2 screen = GetNormalizedScreenSpaceUV(input.p);
                float gap = EyeDepth(screen) - eye;
                clip(gap);
                float2 projectionCarrier = _ProjectionScale.xy;
                if (_UnityProjectionCarrier > 0.5)
                    projectionCarrier = float2(abs(UNITY_MATRIX_P._m00), abs(UNITY_MATRIX_P._m11)) * (0.5 * inverseEye);
                float2 shift = n0 * _RefractionWarp.xy * projectionCarrier * saturate(gap * 0.5);
                // Native edge-stop rejects refraction into foreground geometry.
                if (EyeDepth(screen + shift) < eye) shift = 0;
                float2 refractedUV = screen + shift;
                gap = EyeDepth(refractedUV) - eye;
                half3 background = SampleSceneColor(refractedUV);
                half2 maskNormal = n1;
                if (_ThirdNormal > 0.5)
                {
                    float sn, cs;
                    sincos(_UVRotation5, sn, cs);
                    float2 rotated = float2(cs*sourceCoord.x-sn*sourceCoord.y, sn*sourceCoord.x+cs*sourceCoord.y);
                    maskNormal = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, SourceUV(rotated, _UVScaleOffset5)).rg * 2.007874 - 1.007874;
                }
                float2 maskUV = SourceUV(sourceCoord, _UVScaleOffset2) + maskNormal * _MaskWarp.xy * float2(1,-1);
                half3 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, maskUV).rgb;

                // Exact original 4030931869 material arithmetic (GBUF and FWD).
                // Color3 is four depth scales; Color5 is four depth biases.
                half4 ramp = saturate((gap + _DepthBias) * _DepthScale);
                half depthPow = pow(ramp.x, _DepthPower);
                half boost = saturate(_ShoreBoost * (1 - ramp.z));
                half3 m = saturate(mask * (1 - ramp.y) + boost);
                half3 albedo = ramp.w * lerp(depthPow * _DeepAlbedoColor.rgb, _AlbedoColor.rgb, m * _MaskGain);
                half3 emission = background * (1 - depthPow);
                half specularMask = saturate((1 - m.r) * _SpecularGain);

                // Unity lighting/reflection carries the recovered material data.
                // The original AGL environment/pre-exposure chain is separate.
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                BRDFData brdf = InitializeBRDFData(albedo, 0, half3(_F0,_F0,_F0), specularMask, 1, true, false);
                Light sun = GetMainLight();
                half3 color = emission + SampleSH(normal) * brdf.diffuse
                    + LightingPhysicallyBased(brdf, sun, normal, view, true, false);
                half3 reflection = GlossyEnvironmentReflection(reflect(-view,normal), input.world,
                    brdf.perceptualRoughness, 1, screen, true);
                half fresnelBase = 1 - saturate(dot(normal,view));
                half fresnel = fresnelBase * fresnelBase * fresnelBase * fresnelBase * fresnelBase;
                color += reflection * EnvironmentBRDFSpecular(brdf, fresnel);
                return half4(OriginalIslandApplyFog(color,input.world), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
