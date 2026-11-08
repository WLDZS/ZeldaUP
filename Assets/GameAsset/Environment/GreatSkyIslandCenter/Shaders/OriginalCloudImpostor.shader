// Port of the original MiddleFirstIsland shader's spherical four-view impostor
// and VAT silhouette path. Original NVN: cloud_sea/shaders/...Middle...0/0.*.glsl.
// Native particle CPU randoms, global fog and custom lighting buffers remain
// adapter inputs. This uses all four source views, not a selected atlas sprite.
Shader "Zelda/OriginalCloudImpostor"
{
    Properties
    {
        _CloudAtlas("Original Cloud_Impostor_Fia",2D)="white"{}
        _PositionMap("Original half-float VAT positions",2D)="black"{}
        _CloudScale("Original particle XYZ scale",Vector)=(180,150,150,0)
        _Color0("Original particle color 0",Vector)=(.9,1,.8,1)
        _Color1("Original particle color 1",Vector)=(.33,.66,1,.1)
        _ColorScale("Original color scale",Float)=1
        _SourceYaw("Original emitter Y rotation radians",Float)=0
        _ParticleYawPhase("Original particle random yaw phase",Float)=0
        _Opacity("Original particle alpha0",Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50"}
        Pass
        {
            Name "OriginalFourViewCloud"
            Tags {"LightMode"="UniversalForward"}
            Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_CloudAtlas);SAMPLER(sampler_CloudAtlas);
            TEXTURE2D(_PositionMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _CloudScale,_Color0,_Color1;
            float _ColorScale,_SourceYaw,_ParticleYawPhase,_Opacity;
            CBUFFER_END
            struct Attributes {float3 positionOS:POSITION;float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float4 color:COLOR;};
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float2 uv00:TEXCOORD0;
                float2 uv10:TEXCOORD1;
                float2 uv01:TEXCOORD2;
                float2 uv11:TEXCOORD3;
                float2 weights:TEXCOORD4;
                float3 positionWS:TEXCOORD5;
                float3 centerWS:TEXCOORD6;
                float3 viewWS:TEXCOORD7;
                float primitiveAlpha:TEXCOORD8;
                float2 sphereDepth:TEXCOORD9;
            };
            float3 RotateY(float3 p,float angle)
            {
                float s,c;sincos(angle,s,c);
                return float3(c*p.x+s*p.z,p.y,c*p.z-s*p.x);
            }
            void CameraBasis(float3 direction,out float3 right,out float3 up)
            {
                right=cross(float3(0,1,0),direction);
                right=dot(right,right)>1e-8?normalize(right):float3(1,0,0);
                up=normalize(cross(direction,right));
            }
            // Native rows sample cos(theta), theta=row*pi/15. Columns use
            // phi=(column+1)/16*2*pi minus the particle's random yaw phase.
            void ReferenceBasis(float2 tile,out float3 normal,out float3 right,out float3 up)
            {
                float theta=tile.y*(PI/15);
                float phi=((tile.x+1)/16-_ParticleYawPhase)*(2*PI);
                float st,ct,sp,cp;sincos(theta,st,ct);sincos(phi,sp,cp);
                normal=float3(cp*st,ct,sp*st);
                right=float3(sp,0,-cp);
                up=float3(-cp*ct,st,-sp*ct);
            }
            float2 Tile(float x,float y)
            {
                // Original pole rows collapse both azimuth samples to col7.
                return float2(y<.5||y>14.5?7:x,y);
            }
            float3 PositionAt(float2 tile,uint vertexId)
            {
                return LOAD_TEXTURE2D(_PositionMap,int2((uint)tile.y*16+(uint)tile.x,vertexId)).xyz;
            }
            float2 ProjectReference(float3 samplePosition,float3 ray,float2 tile)
            {
                float3 n,r,u;ReferenceBasis(tile,n,r,u);
                float denominator=dot(n,ray);
                denominator=abs(denominator)<1e-5?(denominator<0?-1e-5:1e-5):denominator;
                float3 hit=samplePosition-ray*(dot(samplePosition,n)/denominator);
                float2 localUV=saturate(float2(dot(hit,r)+.5,.5-dot(hit,u)));
                // Keep all filtered samples inside the original 64px tile.
                localUV=clamp(localUV,.5/64,1-.5/64);
                float2 nativeUV=(tile+localUV)/16;
                return float2(nativeUV.x,1-nativeUV.y);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 center=TransformObjectToWorld(float3(0,0,0));
                float3 towardCamera=normalize(_WorldSpaceCameraPos-center);
                // Source world X is mirrored by the scene's original-coordinate
                // import. All angle selection stays in the source coordinate basis.
                float3 sourceDirection=towardCamera*float3(-1,1,1);
                float3 direction=RotateY(sourceDirection,-_SourceYaw);
                float azimuth=frac(atan2(direction.z,direction.x)/(2*PI)+1+_ParticleYawPhase)*16;
                float polar=acos(clamp(direction.y,-1,1))*(15/PI);
                float ix=floor(azimuth),iy=min(floor(polar),14);
                float2 t00=Tile(fmod(ix+15,16),iy),t10=Tile(ix,iy);
                float2 t01=Tile(fmod(ix+15,16),iy+1),t11=Tile(ix,iy+1);
                float2 weights=float2(frac(azimuth),saturate(polar-iy));
                uint row=(uint)round(input.uv1.x);
                float3 p00=PositionAt(t00,row),p10=PositionAt(t10,row);
                float3 p01=PositionAt(t01,row),p11=PositionAt(t11,row);
                float3 p=lerp(lerp(p00,p10,weights.x),lerp(p01,p11,weights.x),weights.y);
                float3 right,up;CameraBasis(direction,right,up);
                float3 plane=right*p.x+up*p.y;
                output.uv00=ProjectReference(plane,direction,t00);
                output.uv10=ProjectReference(plane,direction,t10);
                output.uv01=ProjectReference(plane,direction,t01);
                output.uv11=ProjectReference(plane,direction,t11);
                float3 offset=right*p.x*_CloudScale.x+up*p.y*_CloudScale.y+direction*p.z*_CloudScale.z;
                offset=RotateY(offset,_SourceYaw)*float3(-1,1,1);
                float distanceToCamera=distance(_WorldSpaceCameraPos,center);
                float forwardShift=min(distanceToCamera*.5,_CloudScale.y*.4);
                float scaleAtShift=(distanceToCamera-forwardShift)/max(distanceToCamera,1e-5);
                float3 frontCenter=center+towardCamera*forwardShift;
                output.positionWS=frontCenter+offset*scaleAtShift;
                output.positionCS=TransformWorldToHClip(output.positionWS);
                output.centerWS=frontCenter;
                output.weights=weights;
                output.viewWS=towardCamera;
                output.primitiveAlpha=input.color.a;
                output.sphereDepth=float2(_CloudScale.y*scaleAtShift*.4,forwardShift);
                return output;
            }
            float4 Frag(Varyings input):SV_Target
            {
                float4 a=SAMPLE_TEXTURE2D(_CloudAtlas,sampler_CloudAtlas,input.uv00);
                float4 b=SAMPLE_TEXTURE2D(_CloudAtlas,sampler_CloudAtlas,input.uv10);
                float4 c=SAMPLE_TEXTURE2D(_CloudAtlas,sampler_CloudAtlas,input.uv01);
                float4 d=SAMPLE_TEXTURE2D(_CloudAtlas,sampler_CloudAtlas,input.uv11);
                float4 cloud=lerp(lerp(a,b,input.weights.x),lerp(c,d,input.weights.x),input.weights.y);
                float range=distance(_WorldSpaceCameraPos,input.centerWS);
                // Native VS out_attr16 / fragment 0: density edge thresholds
                // change with distance, before the source alpha0 multiplier.
                float edgeLow=saturate(min(range*-.0006+.56,.5));
                float edgeHigh=clamp(range*.0001+.89,.9,.98);
                float alpha=saturate((cloud.a-edgeLow)/(edgeHigh-edgeLow))*_Opacity;
                // Original sysVertexColor0Attr.a -> out_attr6.w. The authored
                // perimeter is zero; omitting this exposes polygon boundaries.
                alpha*=saturate(min(input.primitiveAlpha,.05)*20);
                alpha*=saturate(range*.1-1);
                alpha*=saturate((_WorldSpaceCameraPos.y-input.centerWS.y)*-.00083333335+1.25);
                float2 screenUV=GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
                float eye=-TransformWorldToView(input.positionWS).z;
                // Native fragment temp_8/11 uses the cloud sphere's thickness
                // and subtracts its forward shift. A sheet-only depth fade
                // paints a blue film over opaque geometry behind its front face.
                float depthDelta=sceneEye-eye;
                float3 radial=input.positionWS-input.centerWS;
                float thickness=sqrt(max(0,input.sphereDepth.x*input.sphereDepth.x-dot(radial,radial)));
                float opticalDepth=depthDelta+thickness-input.sphereDepth.y;
                alpha*=saturate(1-exp2(-.0432808511*opticalDepth))*saturate(depthDelta);
                clip(alpha-.0001);
                // Verified source color core (native fragment temp_93/95/121).
                // Native multiple scattering/global-sky terms are not relabeled
                // as arbitrary material color controls.
                float density=cloud.r;
                float baseShade=(clamp(density,.1,.3)-.1)*3.3499994+.33;
                float3 color=lerp(_Color1.rgb*baseShade,_Color0.rgb,density)*_ColorScale;
                return float4(color,alpha);
            }
            ENDHLSL
        }
    }
}
