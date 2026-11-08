Shader "Zelda/Original/Island Sky Native"
{
    Properties
    {
        _Inscatter ("Original 4D inscatter packed in 3D", 3D) = "black" {}
        _Transmittance ("Original transmittance", 2D) = "white" {}
        _BetaRayleigh ("Original Rayleigh coefficients", Vector) = (0.00411,0.011275,0.028364,0)
        _Phase ("Mie g, Rayleigh amplifier, Mie amplifier, Adhoc amplifier", Vector) = (0.75,1,12,1)
        _SunDirection ("World direction toward sun", Vector) = (0.3,0.85,0.43,0)
        [HDR] _SunColor ("Original dynamic RGB times intensity", Color) = (18,16.58824,15.3,1)
        _GroundColor ("Original GPU ground RGBA", Color) = (0.5,0.4,0.3,1)
        _ObserverAltitude ("Original observer altitude in meters", Float) = 1500
        _SunInfo ("Native SunInfo x,y,z,w", Vector) = (5.555556,1,10000,9999)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE3D(_Inscatter); SAMPLER(sampler_Inscatter);
            TEXTURE2D(_Transmittance); SAMPLER(sampler_Transmittance);
            CBUFFER_START(UnityPerMaterial)
            float4 _BetaRayleigh, _Phase, _SunDirection, _SunColor, _GroundColor, _SunInfo;
            float _ObserverAltitude;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            #include "OriginalAtmosphere.hlsl"

            float4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float3 sun = normalize(_SunDirection.xyz);
                float nu = clamp(dot(direction, sun), -1.0, 1.0);
                float r = 6360.0 + max(_ObserverAltitude * 0.001, 0.001);
                float horizon = -sqrt(saturate(1.0 - (6360.0 / r) * (6360.0 / r)));
                float4 baked = OriginalAtmosphereBake(TEXTURE3D_ARGS(_Inscatter, sampler_Inscatter),
                    _BetaRayleigh, _Phase, _SunColor.rgb, direction.y, nu, sun.y, r, horizon);
                float3 sky = baked.rgb * _Phase.w;
                // Original sky_postfx_sky permutation0 (no cloud/fog/tonemap).
                float3 color = lerp(_GroundColor.rgb, sky, saturate(baked.a + _GroundColor.a));
                // Original permutation4 sun formula. CPU packing: NSO0x88d324.
                if (_SunInfo.x > 0.0 && direction.y >= horizon)
                {
                    float2 uvT = float2(log2((direction.y + 0.150000006) * 350.807678 + 1.0) * 0.11552453,
                        sqrt(saturate((r - 6360.0) / 60.0)));
                    float3 transmittance = SAMPLE_TEXTURE2D_LOD(_Transmittance, sampler_Transmittance, uvT, 0).rgb;
                    color += saturate(nu * _SunInfo.z - _SunInfo.w) * sky * transmittance * _SunInfo.x;
                }
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
