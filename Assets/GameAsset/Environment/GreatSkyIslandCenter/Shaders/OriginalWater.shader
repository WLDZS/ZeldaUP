Shader "Zelda/Original/Island Water"
{
    Properties
    {
        _BumpMap ("Original water normal", 2D) = "bump" {}
        _ShallowColor ("Original shallow color", Color) = (0.8,0.97,0.93,1)
        _DeepColor ("Original deep color", Color) = (0.17,0.7,0.7,1)
        _Absorption ("Depth absorption", Float) = 0.15
        _BumpScale ("Normal strength", Float) = 0.15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BumpMap_ST; half4 _ShallowColor,_DeepColor; half _Absorption,_BumpScale;
            CBUFFER_END
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; half fog:TEXCOORD2; };
            V Vert(A a) { V o; o.world=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(o.world); o.uv=TRANSFORM_TEX(a.uv,_BumpMap); o.fog=ComputeFogFactor(o.p.z); return o; }
            half4 Frag(V i):SV_Target
            {
                float2 flow=_Time.y*float2(0.012,0.008);
                half2 n1=SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv+flow).rg*2-1;
                half2 n2=SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv*1.97-flow).rg*2-1;
                half2 slope=(n1+n2)*_BumpScale;
                half3 n=normalize(half3(slope.x,1,slope.y));
                half3 v=SafeNormalize(GetWorldSpaceViewDir(i.world));
                float2 screen=GetNormalizedScreenSpaceUV(i.p);
                float depth=LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
                float eye=-TransformWorldToView(i.world).z;
                half amount=saturate(1-exp(-max(depth-eye,0)*_Absorption));
                half3 water=lerp(_ShallowColor.rgb,_DeepColor.rgb,amount);
                half3 refracted=SampleSceneColor(screen+slope*0.014);
                half fresnel=0.02+0.98*pow(1-saturate(dot(n,v)),5);
                Light sun=GetMainLight();
                half spec=pow(saturate(dot(n,normalize(v+sun.direction))),160);
                half3 color=lerp(refracted,water,0.28+amount*0.55)+sun.color*spec*0.65;
                color=lerp(color,half3(0.70,0.84,0.87),fresnel*0.60);
                return half4(MixFog(color,i.fog),0.72+fresnel*0.25);
            }
            ENDHLSL
        }
    }
}
