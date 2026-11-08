Shader "Zelda/Effects/OriginalCharge"
{
    Properties
    {
        _BaseMap("Source sampler 0", 2D) = "white" {}
        _DetailMap("Source sampler 1", 2D) = "white" {}
        _GlowMap("Source sampler 2", 2D) = "white" {}
        _CurveMap("Source color, alpha and emitter curves", 2D) = "white" {}
        [Toggle] _AnimateEmitter("Animate emitter rotation", Float) = 0
        _Mode("Source shader index", Float) = 1202
        _ColorScale("Source RGB scale", Float) = 1
        _SourceLife("Source lifetime in steps", Float) = 1
        _SoftParticleDistance("Soft intersection distance", Float) = 0
        _AlphaThreshold("Source alpha test threshold", Float) = 0
        _Uv0Transform("Sampler 0 scale and scroll", Vector) = (1,1,0,0)
        _Uv1Transform("Sampler 1 scale and scroll", Vector) = (1,1,0,0)
        _Uv2Transform("Sampler 2 scale and scroll", Vector) = (1,1,0,0)
        _Uv0Grid("Sampler 0 grid and repeat", Vector) = (1,1,1,1)
        _Uv1Grid("Sampler 1 grid and repeat", Vector) = (1,1,1,1)
        _Uv2Grid("Sampler 2 grid and repeat", Vector) = (1,1,1,1)
        _Uv0Wrap("Sampler 0 wrap modes", Vector) = (0,0,0,0)
        _Uv1Wrap("Sampler 1 wrap modes", Vector) = (0,0,0,0)
        _Uv2Wrap("Sampler 2 wrap modes", Vector) = (0,0,0,0)
        _Uv2Channel("Sampler 2 UV channel", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Toggle] _ZWrite("Depth write", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull mode", Float) = 0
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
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
                float _Mode, _ColorScale, _SourceLife, _SoftParticleDistance;
                float _AlphaThreshold, _Uv2Channel, _AnimateEmitter;
                float4 _Uv0Transform, _Uv1Transform, _Uv2Transform;
                float4 _Uv0Grid, _Uv1Grid, _Uv2Grid;
                float4 _Uv0Wrap, _Uv1Wrap, _Uv2Wrap;
                float4x4 _EmitterLocalToWorld, _EmitterWorldToLocal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                // Particle streams: UV, UV2, AgePercent, StableRandomX.
                float4 uv : TEXCOORD0;
                float2 ageRandom : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float age : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float CurveU(float age)
            {
                return (saturate(age) * 127.0 + 0.5) / 128.0;
            }

            float3 RotateEmitter(float3 position, float3 angles)
            {
                float3 sine, cosine;
                sincos(angles, sine, cosine);
                position.yz = float2(cosine.x * position.y - sine.x * position.z,
                    sine.x * position.y + cosine.x * position.z);
                position.xz = float2(cosine.y * position.x + sine.y * position.z,
                    -sine.y * position.x + cosine.y * position.z);
                position.xy = float2(cosine.z * position.x - sine.z * position.y,
                    sine.z * position.x + cosine.z * position.y);
                return position;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float age = saturate(input.ageRandom.x);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_AnimateEmitter > 0.5)
                {
                    float3 rotation = SAMPLE_TEXTURE2D_LOD(_CurveMap, sampler_CurveMap,
                        float2(CurveU(age), 5.0 / 6.0), 0).xyz;
                    // Mesh particle vertices already include placement. Recover
                    // emitter space before applying EAER about its local origin.
                    float3 local = mul(_EmitterWorldToLocal, float4(positionWS, 1.0)).xyz;
                    local = RotateEmitter(local, rotation);
                    positionWS = mul(_EmitterLocalToWorld, float4(local, 1.0)).xyz;
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.color = input.color;
                output.uv = input.uv;
                output.age = age;
                return output;
            }

            float WrapUV(float value, float mode)
            {
                if (mode < 0.5) return saturate(value);
                if (mode < 1.5) return frac(value);
                return 1.0 - abs(frac(value * 0.5) * 2.0 - 1.0);
            }

            float2 SourceUV(float2 uv, float4 transform, float4 grid, float4 wrap, float frame)
            {
                float2 divisions = max(grid.xy, 1.0);
                float2 tile = float2(fmod(frame, divisions.x), floor(frame / divisions.x));
                float2 result = (uv * grid.zw / divisions - 0.5) * transform.xy
                    + tile / divisions - transform.zw + 0.5;
                return float2(WrapUV(result.x, wrap.x), WrapUV(result.y, wrap.y));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float age = saturate(input.age);
                float curveU = CurveU(age);
                half4 color0 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 1.0 / 6.0));
                half4 color1 = SAMPLE_TEXTURE2D(_CurveMap, sampler_CurveMap, float2(curveU, 0.5));
                // The curve texture is bilinear for rotation/color; frame lookup
                // uses one texel so [0,2,3] never interpolates into frame 1.
                float frame = _Mode == 1204.0
                    ? LOAD_TEXTURE2D(_CurveMap, int2((int)floor(age * 127.0 + 0.5), 2)).w : 0.0;
                float2 uv0 = SourceUV(input.uv.xy, _Uv0Transform, _Uv0Grid, _Uv0Wrap, frame);
                float2 uv1 = SourceUV(input.uv.xy, _Uv1Transform, _Uv1Grid, _Uv1Wrap, 0.0);
                float2 uv2 = SourceUV(_Uv2Channel > 0.5 ? input.uv.zw : input.uv.xy,
                    _Uv2Transform, _Uv2Grid, _Uv2Wrap, 0.0);
                float lod0 = min(2.0, max(0.0, CALCULATE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv0)));
                half4 texture0 = _Mode == 1204.0 ? SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0)
                    : SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv0, lod0);
                half3 color = lerp(color1.rgb, color0.rgb, texture0.rgb * texture0.rgb);
                half alpha;
                if (_Mode == 737.0)
                {
                    float lod1 = min(2.0, max(0.0, CALCULATE_TEXTURE2D_LOD(_DetailMap, sampler_DetailMap, uv1)));
                    float lod2 = min(2.0, max(0.0, CALCULATE_TEXTURE2D_LOD(_GlowMap, sampler_GlowMap, uv2)));
                    half texture1 = SAMPLE_TEXTURE2D_LOD(_DetailMap, sampler_DetailMap, uv1, lod1).a;
                    half texture2 = SAMPLE_TEXTURE2D_LOD(_GlowMap, sampler_GlowMap, uv2, lod2).a;
                    color = color0.rgb;
                    alpha = saturate(texture2 * (texture0.a + texture1)
                        * input.color.a * color0.a * color1.a);
                }
                else if (_Mode == 736.0 || _Mode == 1204.0)
                    alpha = saturate((texture0.a * input.color.a - color0.a) * color1.a);
                else if (_Mode == 1203.0)
                    alpha = saturate(texture0.a * color0.a);
                else
                    alpha = saturate(texture0.a * input.color.a * color0.a);

                if ((_Mode == 736.0 || _Mode == 737.0) && _SoftParticleDistance > 0.0
                    && _CameraDepthTexture_TexelSize.z > 4.0 && _CameraDepthTexture_TexelSize.w > 4.0)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    alpha *= saturate((sceneDepth - input.eyeDepth) / _SoftParticleDistance);
                }
                alpha = saturate(alpha);
                if (alpha <= _AlphaThreshold) discard;
                // Retain source RGB scale and HDR. Original environment and
                // unbound fade factors are outside this explicit adapter.
                color *= _ColorScale;
                if (_Mode != 1203.0) color *= input.color.rgb;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
