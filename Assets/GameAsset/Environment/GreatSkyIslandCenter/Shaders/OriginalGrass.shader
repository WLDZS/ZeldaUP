Shader "Zelda/GreatSkyIsland/OriginalGrass"
{
    Properties
    {
        _BaseMap ("Original GrassCrossAlb slice", 2D) = "white" {}
        _Cutoff ("Preview alpha reference", Range(0,1)) = 0.5
        _FadeInStart ("Preview fade in start", Float) = 0
        _FadeInEnd ("Preview fade in end", Float) = 0
        _FadeStart ("Preview fade out start", Float) = 80
        _FadeEnd ("Preview fade out end", Float) = 120
        _WindStrength ("Preview wind displacement", Float) = 0
        _ModuleHeight ("Original module height", Float) = 1.56
        _CameraMetric ("Reference projection metric", Float) = 0.46631
        _DirectLightScale ("Unity direct-light transport scale", Float) = 0.111111111
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _FadeInStart, _FadeInEnd, _FadeStart, _FadeEnd;
            float _WindStrength, _ModuleHeight, _CameraMetric, _DirectLightScale;
            half _Cutoff;
        CBUFFER_END
        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float2 blade : TEXCOORD1;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half3 terrainColor : TEXCOORD3;
            half fog : TEXCOORD4;
            float2 distanceFactors : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float ReciprocalRamp(float d,float a,float b)
        {
            float inverseRange=rcp(max(b-a,0.0001));
            return saturate(b*inverseRange-a*b*inverseRange*0.46631
                /(max(_CameraMetric,0.24542241)*max(d,0.0001)));
        }
        float2 NativeBand(float d)
        {
            float nearBand=_FadeInEnd>_FadeInStart?ReciprocalRamp(d,_FadeInStart,_FadeInEnd):1.0;
            float farBand=_FadeEnd>_FadeStart?1.0-ReciprocalRamp(d,_FadeStart,_FadeEnd):1.0;
            return float2(nearBand*farBand,farBand*0.9216);
        }
        Varyings Vert(Attributes input)
        {
            Varyings output=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input,output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 normal=TransformObjectToWorldNormal(input.normal);
            float height=_ModuleHeight*input.blade.x*input.blade.y;
            float3 root=TransformObjectToWorld(input.position.xyz)-normal*height;
            float2 factors=NativeBand(distance(root,GetCameraPositionWS()));
            float3 world=root+normal*height*factors.x;
            // The native Cross profile, per-vertex terrain sampling and H*V UV
            // are baked. Optional preview motion is not the original WindLUT.
            float motion=(sin(world.x*0.4010573+_Time.y)
                +0.5*sin(world.z*0.4010573+_Time.y*1.6666667))
                *_WindStrength*input.blade.x*input.blade.y;
            world.xz+=float2(motion,motion*0.35);
            output.positionCS=TransformWorldToHClip(world);
            output.positionWS=world;
            output.normalWS=TransformObjectToWorldNormal(input.normal);
            // Native inverse-distance band affects displacement and V.
            float2 uv=float2(input.uv.x,1.0-(1.0-input.uv.y)*factors.x);
            output.uv=TRANSFORM_TEX(uv,_BaseMap);
            output.distanceFactors=factors;
            output.terrainColor=input.color.rgb;
            output.fog=ComputeFogFactor(output.positionCS.z);
            return output;
        }
        void Opacity(Varyings input,half alpha)
        {
            // Original program5: alpha*slopeCoverage versus alpha_test_ref.
            // Its runtime override is unclosed; .5 is an explicit carrier.
            half slopeCoverage=min((normalize(input.normalWS).y-0.6h)*1000.0h,1.0h);
            clip(alpha*slopeCoverage-_Cutoff);
            // Preview transition: native reduces source index subranges.
            float dither=frac(52.9829189*frac(dot(input.positionCS.xy,float2(0.06711056,0.00583715))));
            clip(input.distanceFactors.y-dither);
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 pattern=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv);
            Opacity(input,pattern.a);
            // Original Cross FS with neutral Field/Mow/context. Texture G is
            // leaf modulation; texture RGB is not the main grass color.
            half3 delta=input.terrainColor-half3(0.0941h,0.204h,0.0314h);
            half detail=pattern.g;
            if(delta.g<0.0h)
            {
                detail=0.09h+(detail-0.09h)*0.1h;
                delta.r*=1.15h;
                delta.g*=0.95h;
            }
            half intensity=clamp(detail*8.0h-0.08h,0.0h,0.8h);
            half3 albedo=max(half3(0.09h,0.15h,0.04h)+intensity*delta,0.0h);
            half3 normal=normalize(input.normalWS);
            Light sun=GetMainLight(TransformWorldToShadowCoord(input.positionWS),input.positionWS,half4(1,1,1,1),true,false);
            half3 illumination=SampleSH(normal)+sun.color*_DirectLightScale
                *(sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(normal,sun.direction)));
            // The scene opaque scatter-fog pass handles this Z-writing pass.
            return half4(MixFog(albedo*illumination,input.fog),1);
        }
        half4 DepthFrag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            Opacity(input,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).a);
            return 0;
        }
        ENDHLSL
        Pass
        {
            Name "OriginalGrass"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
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
