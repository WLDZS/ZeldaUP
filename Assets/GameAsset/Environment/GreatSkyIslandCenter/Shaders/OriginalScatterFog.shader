Shader "Zelda/Original/Island Scatter Fog"
{
    Properties
    {
        _Inscatter ("Original inscatter", 3D) = "black" {}
        _BetaRayleigh ("Rayleigh coefficients", Vector) = (0.00411,0.011275,0.028364,0)
        _Phase ("Mie g, Rayleigh amplifier, Mie amplifier, Adhoc amplifier", Vector) = (0.75,1,12,1)
        _SunDirection ("World direction toward sun", Vector) = (0.3,0.85,0.43,0)
        [HDR] _SunColor ("Original dynamic RGB times intensity", Color) = (18,16.58824,15.3,1)
        _ObserverAltitude ("Source altitude meters", Float) = 1500
        _ScatterDistance ("Original near, far", Vector) = (120,24000,0,0)
        _ScatterCoeff ("Original attenuation, horizontal, density", Vector) = (40,2.5,0.85,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always
        Pass
        {
            Name "OriginalScatterFog"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE3D(_Inscatter); SAMPLER(sampler_Inscatter);
            CBUFFER_START(UnityPerMaterial)
            float4 _BetaRayleigh, _Phase, _SunDirection, _SunColor, _ScatterDistance, _ScatterCoeff;
            float _ObserverAltitude;
            CBUFFER_END
            #include "OriginalFog.hlsl"

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0);
                float depth = SampleSceneDepth(input.texcoord);
                #if UNITY_REVERSED_Z
                    if (depth < 1e-6) return source;
                #else
                    if (depth > 0.999999) return source;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(input.texcoord, depth, UNITY_MATRIX_I_VP);
                float eyeDistance = -TransformWorldToView(world).z;
                float3 direction = normalize(world - _WorldSpaceCameraPos);
                float3 color = OriginalScatterFogEvaluate(TEXTURE3D_ARGS(_Inscatter, sampler_Inscatter),
                    _BetaRayleigh, _Phase, _SunDirection.xyz, _SunColor.rgb, _ObserverAltitude,
                    _ScatterDistance, _ScatterCoeff, source.rgb, direction, eyeDistance);
                return float4(color, source.a);
            }
            ENDHLSL
        }
    }
}
