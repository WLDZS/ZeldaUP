Shader "Zelda/GreatSkyIsland/OriginalTurfInstanced"
{
    Properties
    {
        _BaseMap ("Original GrassBladeAlb slice", 2D) = "white" {}
        _HeightNormalMap ("Source height and normal", 2D) = "black" {}
        _MaterialMap ("Source MATE RGBA", 2D) = "black" {}
        _TurfConfig ("Original material TurfSet table", 2D) = "black" {}
        _DensityMap ("Original selection field", 2D) = "white" {}
        _DensityPeriod ("Selection source world period adapter", Float) = 125
        _DirectLightScale ("Unity reference direct-light calibration", Float) = 0.1111111111
        _ColorDebug ("Color debug: 0 lit, 1 albedo, 2 texture, 3 field adapter", Float) = 0
        _SourceTile ("Source tile minimum XZ and size", Vector) = (0,0,125,0)
        _FadeInStart ("Preview fade in start", Float) = 0
        _FadeInEnd ("Preview fade in end", Float) = 0
        _FadeStart ("Preview fade out start", Float) = 25
        _FadeEnd ("Preview fade out end", Float) = 35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_HeightNormalMap); SAMPLER(sampler_HeightNormalMap);
        TEXTURE2D(_MaterialMap); SAMPLER(sampler_MaterialMap);
        TEXTURE2D(_TurfConfig); SAMPLER(sampler_TurfConfig);
        TEXTURE2D(_DensityMap); SAMPLER(sampler_DensityMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _FadeInStart, _FadeInEnd, _FadeStart, _FadeEnd;
            float4 _SourceTile;
            float _DensityPeriod;
            float _DirectLightScale,_ColorDebug;
        CBUFFER_END
        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            float2 gaussian : TEXCOORD1;
            float4 random : TEXCOORD2;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 bladeUV : TEXCOORD2;
            half3 typeColor : TEXCOORD3;
            half length : TEXCOORD4;
            half fog : TEXCOORD5;
            float active : TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings Vert(Attributes input)
        {
            Varyings output=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input,output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 root=TransformObjectToWorld(input.position.xyz);
            float2 source=float2(375-root.x,root.z+1325);
            float2 q=(source-_SourceTile.xy)/_SourceTile.z;
            float4 hn=SAMPLE_TEXTURE2D_LOD(_HeightNormalMap,sampler_HeightNormalMap,(q*256+2.5)/260,0);
            float4 mate=floor(SAMPLE_TEXTURE2D_LOD(_MaterialMap,sampler_MaterialMap,(floor(q*256)+2.5)/260,0)*255+.5);
            // Safe heightfield adapter: cave replacement and dynamic material
            // capture are not reconstructed, so hidden source surfaces stay off.
            float visible=(1-step(128,mate.r))*(1-step(128,mate.g));
            float material= input.random.z<mate.b/255 ? fmod(mate.g,128) : fmod(mate.r,128);
            float4 type=SAMPLE_TEXTURE2D_LOD(_TurfConfig,sampler_TurfConfig,float2((material+.5)/128,.25),0);
            float4 config=SAMPLE_TEXTURE2D_LOD(_TurfConfig,sampler_TurfConfig,float2((material+.5)/128,.75),0);
            float field=SAMPLE_TEXTURE2D_LOD(_DensityMap,sampler_DensityMap,source/_DensityPeriod,0).r;
            float density=lerp(config.y,config.z,field)*.8;
            float inside=step(0,q.x)*step(0,q.y)*(1-step(1,q.x))*(1-step(1,q.y));
            inside*=step(100,source.x)*step(source.x,650)*step(1000,source.y)*step(source.y,1650)*step(-1000,hn.r);
            // Native GSTS rejection is applied to the CPU patch submission.
            float valid=step(.000001,type.a)*step(.000001,config.x)*step(.000001,config.z);
            output.active=visible*inside*valid*step(input.random.w,density);
            half3 normal=normalize(hn.gba);
            float slope=saturate(normal.y*10-6);
            root.y=hn.r;
            float3 direction=normalize(float3(-input.gaussian.x,1,input.gaussian.y));
            float length=1.1*config.x*(input.random.y*.5+.75)*slope*input.uv.y;
            float2 viewXZ=root.xz-GetCameraPositionWS().xz;
            float2 right=dot(viewXZ,viewXZ)>.000001?float2(viewXZ.y,-viewXZ.x)*rsqrt(dot(viewXZ,viewXZ)):float2(1,0);
            float3 world=root+direction*length;
            world.xz+=right*(input.uv.x*2-1)*type.a*slope;
            output.positionCS=TransformWorldToHClip(world);
            // Every vertex of a native leaf shares its sampled root/randoms.
            // Reject the complete triangle before rasterization on empty data.
            if(output.active<.5 || distance(root,GetCameraPositionWS())>_FadeEnd)
                output.positionCS=float4(0,0,-2,1);
            output.positionWS=world;
            output.normalWS=normal;
            // Native VS texture V is 1-length; flip once for PNG sampling below.
            output.bladeUV=float2(input.uv.x,input.uv.y);
            output.typeColor=type.rgb;
            output.length=input.uv.y;
            output.fog=ComputeFogFactor(output.positionCS.z);
            return output;
        }
        void DistanceOpacity(Varyings input)
        {
            clip(input.active-.5);
            float eyeDistance=distance(input.positionWS,GetCameraPositionWS());
            float fadeIn=_FadeInEnd>_FadeInStart
                ?saturate((eyeDistance-_FadeInStart)/(_FadeInEnd-_FadeInStart)):1.0;
            float fadeOut=_FadeEnd>_FadeStart
                ?saturate((_FadeEnd-eyeDistance)/(_FadeEnd-_FadeStart)):1.0;
            float dither=frac(52.9829189*frac(dot(input.positionCS.xy,float2(0.06711056,0.00583715))));
            clip(fadeIn*fadeOut-dither);
        }
        half4 Frag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            DistanceOpacity(input);
            // Keep the saturating U remap in the fragment stage, as native FS
            // does; applying it per vertex changes the blade's texture shape.
            float2 sourceUV=float2(saturate((input.bladeUV.x-0.5)*2.0+0.5),saturate((1.0-input.bladeUV.y)*0.7));
            float2 textureUV=TRANSFORM_TEX(float2(sourceUV.x,1.0-sourceUV.y),_BaseMap);
            half3 pattern=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,textureUV).rgb;
            // Native TurfBlade neutral type-color branch. The live GrassField
            // is unavailable: original linear BladeAlb is the declared local
            // field-color adapter. It is not TeraBake (whose X is AO), and is
            // independent from neutral Mow.B=1. No source density/size changes.
            half3 fieldColor=pattern;
            half detail=pattern.g*6.0h-0.06h;
            half3 baseColor=lerp(fieldColor,pattern,saturate(detail*1.666667h+0.1h));
            half3 tipColor=baseColor+detail*(input.typeColor-half3(0.0941h,0.204h,0.0314h));
            half3 albedo=max(lerp(fieldColor,tipColor,saturate(input.length*4.0h)),0.0h);
            if(_ColorDebug>.5)
            {
                half3 debugColor=_ColorDebug<1.5?albedo:(_ColorDebug<2.5?pattern:fieldColor);
                return half4(debugColor,1);
            }
            half3 normal=normalize(input.normalWS);
            Light sun=GetMainLight(TransformWorldToShadowCoord(input.positionWS),input.positionWS,half4(1,1,1,1),true,false);
            half3 illumination=SampleSH(normal)+sun.color*_DirectLightScale
                *(sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(normal,sun.direction)));
            return half4(MixFog(albedo*illumination,input.fog),1);
        }
        half4 DepthFrag(Varyings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            DistanceOpacity(input);
            return 0;
        }
        ENDHLSL
        Pass
        {
            Name "OriginalTurfInstanced"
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
