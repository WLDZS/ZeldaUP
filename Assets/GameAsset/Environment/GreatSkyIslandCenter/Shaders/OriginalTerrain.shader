Shader "Zelda/Original/Island Terrain"
{
    Properties
    {
        _AlbedoArray ("Original MaterialAlb", 2DArray) = "" {}
        _CombinedArray ("Original MaterialCmb", 2DArray) = "" {}
        _NormalStrength ("Normal strength", Range(0,1)) = 0.5
        _BaseMap ("Shadow pass base", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Cutoff", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D_ARRAY(_AlbedoArray); SAMPLER(sampler_AlbedoArray);
            TEXTURE2D_ARRAY(_CombinedArray); SAMPLER(sampler_CombinedArray);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _NormalStrength;
            CBUFFER_END
            struct A { float4 p:POSITION; float3 n:NORMAL; float4 uv0:TEXCOORD0; float4 uv1:TEXCOORD1; float4 uv2:TEXCOORD2; half4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float4 uv0:TEXCOORD2; float4 uv1:TEXCOORD3; float4 uv2:TEXCOORD4; half4 c:COLOR; half fog:TEXCOORD5; };
            V Vert(A a)
            {
                V o; VertexPositionInputs p=GetVertexPositionInputs(a.p.xyz);
                o.p=p.positionCS; o.world=p.positionWS; o.n=TransformObjectToWorldNormal(a.n);
                o.uv0=a.uv0; o.uv1=a.uv1; o.uv2=a.uv2; o.c=a.c; o.fog=ComputeFogFactor(o.p.z); return o;
            }
            half3 ProjectionNormal(half2 xy, float2 uv, float3 p, half3 n)
            {
                xy=xy*2-1;
                half3 mapped=half3(xy,sqrt(saturate(1-dot(xy,xy))));
                float3 dp1=ddx(p), dp2=ddy(p); float2 duv1=ddx(uv),duv2=ddy(uv);
                float3 t=cross(dp2,n)*duv1.x+cross(n,dp1)*duv2.x;
                float3 b=cross(dp2,n)*duv1.y+cross(n,dp1)*duv2.y;
                float inv=rsqrt(max(max(dot(t,t),dot(b,b)),1e-8));
                return normalize((t*mapped.x+b*mapped.y)*inv+n*mapped.z);
            }
            float GradeChannel(float b,float raw)
            {
                // Original cave NVN fragment program, translated to GLSL:
                // grade bias/overlay and final gamma term, not a linear tint.
                float g=0.5+0.7*(raw-0.5), e=0.217637628, ov;
                if(b<e) ov=g<0.5?2*b*g:b+2*(g-0.5)*(b/e-b);
                else { float a=(b-e)*1.27818012; ov=g<0.5?a+2*g*(b-a):b+2*(g-0.5)*(1-b); }
                return lerp(ov,pow(abs(g),2.2),abs(g-0.5));
            }
            half4 Frag(V i):SV_Target
            {
                half3 w=max(half3(i.uv0.w,i.uv1.w,i.uv2.w),0); w/=max(dot(w,1),1e-5);
                float3 a=float3(i.uv0.xy,round(i.uv0.z));
                float3 b=float3(i.uv1.xy,round(i.uv1.z));
                float3 c=float3(i.uv2.xy,round(i.uv2.z));
                // PNG upload reverses the native texture row order. Keep the
                // original UVs for the tangent basis and flip only sampling V.
                float2 sa=float2(a.x,1-a.y),sb=float2(b.x,1-b.y),sc=float2(c.x,1-c.y);
                half4 ca=SAMPLE_TEXTURE2D_ARRAY(_CombinedArray,sampler_CombinedArray,sa,a.z);
                half4 cb=SAMPLE_TEXTURE2D_ARRAY(_CombinedArray,sampler_CombinedArray,sb,b.z);
                half4 cc=SAMPLE_TEXTURE2D_ARRAY(_CombinedArray,sampler_CombinedArray,sc,c.z);
                w*=0.95*half3(ca.b,cb.b,cc.b)+0.05;
                w/=max(dot(w,1),1e-5);
                half4 albedo=SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray,sampler_AlbedoArray,sa,a.z)*w.x
                    +SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray,sampler_AlbedoArray,sb,b.z)*w.y
                    +SAMPLE_TEXTURE2D_ARRAY(_AlbedoArray,sampler_AlbedoArray,sc,c.z)*w.z;
                albedo.rgb=half3(GradeChannel(albedo.r,i.c.r*0.5),GradeChannel(albedo.g,i.c.g*0.5),GradeChannel(albedo.b,i.c.b*0.5));
                half3 normal=normalize(i.n);
                half3 detail=ProjectionNormal(ca.rg,a.xy,i.world,normal)*w.x
                    +ProjectionNormal(cb.rg,b.xy,i.world,normal)*w.y
                    +ProjectionNormal(cc.rg,c.xy,i.world,normal)*w.z;
                normal=normalize(lerp(normal,detail,_NormalStrength));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 illumination=SampleSH(normal)+sun.color*(saturate(dot(normal,sun.direction))*sun.shadowAttenuation*sun.distanceAttenuation);
                half3 color=albedo.rgb*_BaseColor.rgb*illumination;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
