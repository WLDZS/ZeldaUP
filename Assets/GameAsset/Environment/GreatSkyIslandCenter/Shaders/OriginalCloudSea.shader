// Original sea-plane geometry, source textures and the verified core of the
// UnderFirstIsland/Hole shader 0. GPU evidence: work/.../cloud_sea/shaders.
// Unity adapter: native sky-cubemap/SH, atmospheric fog and particle CPU timing
// are supplied separately. This file does not pretend to port Middle's four-view
// impostor projection or replace it with an arbitrary atlas frame.
Shader "Zelda/OriginalCloudSea"
{
    Properties
    {
        _SourceColorTexture("Original color texture", 2D) = "white" {}
        _SourceMaskTexture("Original alpha texture", 2D) = "white" {}
        _SourceColor0("Original particle color 0", Vector) = (0.78,0.891,1,1)
        _SourceColor1("Original particle color 1", Vector) = (0.172,0.235,0.462,1)
        _SourceColorScale("Original ColorScale", Float) = 0.5
        _SourceAlpha0("Original alpha 0 curve value", Float) = 0.05
        _SourceAlpha1("Original alpha 1", Float) = 6
        _SourceScroll0("Original scroll per source frame XY", Vector) = (-0.0003,0.0001,0,0)
        _SourceScroll1("Original scroll per source frame XY", Vector) = (0.0001,-0.0001,0,0)
        _SourceFrame("Original particle frame", Float) = 0
        _HolePlane("Hole plane original variant", Float) = 0
        _NativeReferenceWS("Original reference WS; W=0 uses preview camera", Vector) = (0,0,0,0)
        _SourceLightingRGB("Native sky irradiance adapter", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Name "OriginalSeaPlane"
            Tags { "LightMode"="UniversalForward" }
            // RGBA cloud buffer clears to (0,0,0,1). RGB accumulates cloud
            // radiance; destination alpha preserves remaining transmittance.
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_SourceColorTexture); SAMPLER(sampler_SourceColorTexture);
            TEXTURE2D(_SourceMaskTexture); SAMPLER(sampler_SourceMaskTexture);
            CBUFFER_START(UnityPerMaterial)
            float4 _SourceColorTexture_ST, _SourceMaskTexture_ST;
            float4 _SourceColor0, _SourceColor1, _SourceScroll0, _SourceScroll1;
            float4 _NativeReferenceWS, _SourceLightingRGB;
            float _SourceColorScale, _SourceAlpha0, _SourceAlpha1, _SourceFrame, _HolePlane;
            CBUFFER_END
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float2 uv:TEXCOORD1; float4 color:COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS=TransformObjectToWorld(input.positionOS);
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.uv=input.uv;
                output.color=input.color;
                return output;
            }
            float NativeSmooth(float t) { return t*t*(3-2*t); }
            float4 Frag(Varyings input):SV_Target
            {
                // Source scroll/scale use source-frame units; no assumed 64Hz
                // simulation or seconds conversion is applied here.
                float2 uv0=(input.uv-.5)*_SourceColorTexture_ST.xy+.5+_SourceColorTexture_ST.zw+_SourceScroll0.xy*_SourceFrame;
                float2 uv1=(input.uv-.5)*_SourceMaskTexture_ST.xy+.5+_SourceMaskTexture_ST.zw+_SourceScroll1.xy*_SourceFrame;
                float3 t0=SAMPLE_TEXTURE2D(_SourceColorTexture,sampler_SourceColorTexture,uv0).rgb;
                float mask=SAMPLE_TEXTURE2D(_SourceMaskTexture,sampler_SourceMaskTexture,uv1).a;
                float3 reference=lerp(_WorldSpaceCameraPos,_NativeReferenceWS.xyz,_NativeReferenceWS.w);
                float3 emitter=TransformObjectToWorld(float3(0,0,0));
                float fade;
                if (_HolePlane>.5)
                    fade=NativeSmooth(saturate((reference.y-emitter.y-800)*.0025));
                else
                {
                    float nearTerm=saturate(min(distance(input.positionWS,reference),1200)*.00104166672);
                    float farTerm=saturate((.9-(clamp(distance(input.positionWS,emitter),500,3300)-500)*.00035714285)*1.11111116);
                    fade=NativeSmooth(nearTerm)*NativeSmooth(farTerm);
                }
                float alpha=saturate(fade*(mask*input.color.a-_SourceAlpha0)*_SourceAlpha1);
                float3 rgb=lerp(_SourceColor1.rgb,_SourceColor0.rgb,t0)*_SourceColorScale;
                // The native shader evaluates its environment cubemap and
                // atmosphere after this verified source-color expression.
                return float4(rgb*_SourceLightingRGB.rgb,alpha);
            }
            ENDHLSL
        }
    }
}
