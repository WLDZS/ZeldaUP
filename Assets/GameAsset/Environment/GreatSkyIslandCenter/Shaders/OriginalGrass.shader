Shader "Zelda/GreatSkyIsland/OriginalGrass"
{
    Properties
    {
        _BaseMap ("Original GrassCrossAlb slice", 2D) = "white" {}
        _Cutoff ("Unity cutout carrier threshold", Range(0,1)) = 0.5
        _FadeStart ("Unity preview fade start", Float) = 80
        _FadeEnd ("Unity preview fade end", Float) = 120
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _Cutoff;
            float _FadeStart, _FadeEnd;
            CBUFFER_END
            struct A
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 tint : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A input)
            {
                V output=(V)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input,output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs p=GetVertexPositionInputs(input.position.xyz);
                output.position=p.positionCS;output.world=p.positionWS;
                output.normal=TransformObjectToWorldNormal(input.normal);
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                output.tint=input.color;
                output.fog=ComputeFogFactor(p.positionCS.z);
                return output;
            }
            half4 Frag(V input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 pattern=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv);
                clip(pattern.a-_Cutoff);
                float fade=saturate((_FadeEnd-distance(input.world,GetCameraPositionWS()))/max(_FadeEnd-_FadeStart,0.001));
                float dither=frac(52.9829189*frac(dot(input.position.xy,float2(0.06711056,0.00583715))));
                clip(fade-dither);
                // Original GrassCross G-buffer program5, static neutral field:
                // texture G drives intensity; terrain grass RGB supplies tint.
                // Native grass-field/bake/color-context modifications are not
                // pretended to exist in this static preview.
                half intensity=clamp(pattern.g*8-0.08,0,0.8);
                half3 albedo=half3(0.09,0.15,0.04)
                    +intensity*(input.tint.rgb-half3(0.0941,0.204,0.0314));
                half3 normal=normalize(input.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(input.world),input.world,half4(1,1,1,1),true,false);
                half3 color=albedo*(SampleSH(normal)+sun.color*(sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(normal,sun.direction))));
                return half4(MixFog(color,input.fog),1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
