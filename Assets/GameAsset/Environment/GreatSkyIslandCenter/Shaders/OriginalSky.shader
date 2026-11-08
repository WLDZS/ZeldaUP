// AGL parameter-driven Unity port. Original NVN multi-scatter/LUT sampling is
// retained as research data; this pass integrates single scattering explicitly.
Shader "Zelda/Original/Island Sky"
{
    Properties
    {
        _CloudMap ("Original cloudtexture02", 2D) = "white" {}
        _CloudNoise ("Original cloudtexture03", 2D) = "gray" {}
        _Rayleigh ("Original Rayleigh coefficients", Vector) = (0.00411,0.011275,0.028364,15)
        _Mie ("Original Mie coefficient / height / g", Vector) = (0.0018,1,0.8,18)
        _SunColor ("Original sun color", Color) = (1,0.86,0.68,18)
        _CloudParams ("Original cloud scale / density / alpha / threshold", Vector) = (2.067728,0.372775,0.686113,0.599579)
        _Exposure ("Preview exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            TEXTURE2D(_CloudNoise); SAMPLER(sampler_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Rayleigh,_Mie,_SunColor,_CloudParams;
                float _Exposure;
            CBUFFER_END
            struct A { float4 p:POSITION; };
            struct V { float4 p:SV_POSITION; float3 direction:TEXCOORD0; };
            V Vert(A a) { V o; o.p=TransformObjectToHClip(a.p.xyz); o.direction=TransformObjectToWorldDir(a.p.xyz); return o; }
            float SphereExit(float3 p,float3 d,float r) { float b=dot(p,d); return -b+sqrt(max(b*b-dot(p,p)+r*r,0)); }
            half4 Frag(V i):SV_Target
            {
                float3 view=normalize(i.direction);
                float3 sun=normalize(_MainLightPosition.xyz);
                float3 origin=float3(0,6361.5,0);
                float rayLength=SphereExit(origin,view,6420);
                float below=dot(origin,view)*dot(origin,view)-dot(origin,origin)+6360*6360;
                bool hitsGround=view.y<0 && below>0;
                if(hitsGround) rayLength=min(rayLength,-dot(origin,view)-sqrt(below));
                float stepLength=rayLength/16;
                float2 optical=0;
                float3 rayleigh=0,mie=0;
                [unroll] for(int s=0;s<16;s++)
                {
                    float3 p=origin+view*((s+0.5)*stepLength);
                    float height=max(length(p)-6360,0);
                    float2 density=exp(-height/float2(_Rayleigh.w,_Mie.y))*stepLength;
                    optical+=density;
                    float lightStep=SphereExit(p,sun,6420)/8;
                    float2 lightOptical=0;
                    [unroll] for(int j=0;j<8;j++)
                    {
                        float h=length(p+sun*((j+0.5)*lightStep))-6360;
                        lightOptical+=exp(-max(h,0)/float2(_Rayleigh.w,_Mie.y))*lightStep;
                    }
                    float3 attenuation=exp(-_Rayleigh.rgb*(optical.x+lightOptical.x)-_Mie.x*(optical.y+lightOptical.y));
                    rayleigh+=density.x*attenuation;
                    mie+=density.y*attenuation;
                }
                float mu=dot(view,sun),g=_Mie.z;
                float phaseR=3.0/(16*PI)*(1+mu*mu);
                float phaseM=3.0/(8*PI)*(1-g*g)*(1+mu*mu)/((2+g*g)*pow(max(1+g*g-2*g*mu,0.01),1.5));
                float3 color=(rayleigh*_Rayleigh.rgb*phaseR+mie*_Mie.x*phaseM)*_SunColor.rgb*_SunColor.a;
                color+=_SunColor.rgb*pow(saturate(mu),16000)*2;
                if(hitsGround)
                {
                    // Preview of the original cloud masks below the island.
                    // Full Hyrule terrain is outside this extracted region.
                    float2 seaUV=view.xz/max(-view.y,0.04)*0.095;
                    float sea=SAMPLE_TEXTURE2D(_CloudMap,sampler_CloudMap,seaUV).r;
                    float detail=SAMPLE_TEXTURE2D(_CloudNoise,sampler_CloudNoise,seaUV*3.7).r;
                    float horizon=saturate(1-abs(view.y)*1.2);
                    color=lerp(float3(0.35,0.56,0.68),float3(0.68,0.78,0.81),horizon);
                    color=lerp(color,float3(0.91,0.93,0.91),smoothstep(0.28,0.74,sea+detail*0.12));
                }
                if(view.y>0.002)
                {
                    // Original cloud masks and scroll values; projected onto the
                    // original approximately 7.9 km layer above the sky island.
                    float2 uv=view.xz/max(view.y,0.07)*0.16*_CloudParams.x;
                    float2 scroll=_Time.y*float2(-0.000035,0.000088);
                    float mask=SAMPLE_TEXTURE2D(_CloudMap,sampler_CloudMap,uv+scroll).r;
                    float noise=SAMPLE_TEXTURE2D(_CloudNoise,sampler_CloudNoise,uv*4-scroll).r;
                    float cloud=smoothstep(_CloudParams.w-0.14,_CloudParams.w+0.20,mask+noise*0.14)*_CloudParams.z;
                    cloud*=smoothstep(0.002,0.15,view.y);
                    float3 cloudColor=lerp(float3(0.66,0.75,0.77),float3(1.0,0.98,0.90),saturate(mu*0.5+0.6));
                    color=lerp(color,cloudColor,cloud);
                }
                return half4(max(color,0)*_Exposure,1);
            }
            ENDHLSL
        }
    }
}
