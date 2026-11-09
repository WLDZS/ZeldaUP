Shader "Zelda/GreatSkyIsland/OriginalGrassBlade"
{
    Properties
    {
        _BaseMap("Original GrassBladeAlb slice",2D)="white"{}
        _HeightNormalMap("Source height and terrain normal",2D)="black"{}
        _GrassMap("Source linear grass field",2D)="black"{}
        _MowGMap("Original static GSTS Mow G",2D)="white"{}
        _MowTexelOffset("Original Mow global-grid offset XY",Vector)=(0,0,0,0)
        _SourceTile("Source minimum XZ and size",Vector)=(0,0,125,0)
        _ModuleWidth("Original module width default",Float)=0.077
        _ModuleHeight("Original module height default",Float)=1.152
        _DirectLightScale("Unity reference direct-light calibration",Float)=0.1111111111
        _ColorDebug("Color debug: 0 lit, 1 albedo, 2 texture, 3 field adapter",Float)=0
        _ColorBlendBias("Original module color-blend bias",Float)=0.7
        _InverseFade("Original inverse fade A/B/reference camera metric/density",Vector)=(.52305,.17156,.466309994,1)
        _FadeInStart("Preview fade in start",Float)=0
        _FadeInEnd("Preview fade in end",Float)=0
        _FadeStart("Preview fade out start",Float)=20
        _FadeEnd("Preview fade out end",Float)=30
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Cull Off
        ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
        TEXTURE2D(_HeightNormalMap);SAMPLER(sampler_HeightNormalMap);
        TEXTURE2D(_GrassMap);SAMPLER(sampler_GrassMap);
        TEXTURE2D(_MowGMap);SAMPLER(sampler_MowGMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _SourceTile;
        float4 _MowTexelOffset;
        float _ModuleWidth,_ModuleHeight;
        float _DirectLightScale,_ColorDebug,_ColorBlendBias;
        float4 _InverseFade;
        float _FadeInStart,_FadeInEnd,_FadeStart,_FadeEnd;
        CBUFFER_END
        struct A
        {
            float3 position:POSITION;
            float2 profile:TEXCOORD0;
            float2 gaussian:TEXCOORD1;
            float3 random:TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct V
        {
            float4 position:SV_POSITION;
            float3 world:TEXCOORD0;
            float3 normal:TEXCOORD1;
            float2 uv:TEXCOORD2;
            float3 tint:TEXCOORD3;
            float active:TEXCOORD4;
            float fog:TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        V Vert(A i)
        {
            V o=(V)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_TRANSFER_INSTANCE_ID(i,o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 root=TransformObjectToWorld(i.position);
            float2 source=float2(375-root.x,root.z+1325);
            float2 q=(source-_SourceTile.xy)/_SourceTile.z;
            float4 hn=SAMPLE_TEXTURE2D_LOD(_HeightNormalMap,sampler_HeightNormalMap,(q*256+2.5)/260,0);
            float4 grass=SAMPLE_TEXTURE2D_LOD(_GrassMap,sampler_GrassMap,(q*64+2.5)/68,0);
            // Original Blade samples Mow at root + (.8*in_attr1.zw-.4).
            // Those are the two original random channels, not Gaussian input.
            float2 mowQ=(source+i.random.xy*.8-.4-_SourceTile.xy)/_SourceTile.z;
            float mowG=SAMPLE_TEXTURE2D_LOD(_MowGMap,sampler_MowGMap,(mowQ*512+2.5-_MowTexelOffset.xy)/516,0).r;
            float3 n=normalize(hn.gba);
            float H=(.3*saturate(grass.a*10-4.5)+.3*saturate(grass.a*10-6.5)+.4*saturate(grass.a*10-8.5))*saturate(n.y*10-6.2);
            float inside=step(0,q.x)*step(0,q.y)*(1-step(1,q.x))*(1-step(1,q.y));
            inside*=step(100,source.x)*step(source.x,650)*step(1000,source.y)*step(source.y,1650)*step(-1000,hn.r);
            // Native GSTS rejection is applied to the CPU patch submission.
            H*=inside;
            root.y=hn.r;
            float rootDistance=distance(root,GetCameraPositionWS());
            // Original normalized Gaussian leaf direction with neutral wind and
            // Field XY. Original module widths/heights and profile coordinates
            // remain in world meters, independent of the patch instance scale.
            float3 direction=normalize(float3(-i.gaussian.x,1,i.gaussian.y));
            float length=H*_ModuleHeight*(i.random.y*.5+.75)*i.profile.y*mowG;
            float2 viewXZ=root.xz-GetCameraPositionWS().xz;
            float2 right=dot(viewXZ,viewXZ)>.000001?float2(viewXZ.y,-viewXZ.x)*rsqrt(dot(viewXZ,viewXZ)):float2(1,0);
            float width=H*_ModuleWidth*(2-H)*(i.profile.x-.5);
            float3 world=root+direction*length;
            world.xz+=right*width;
            o.world=world;o.position=TransformWorldToHClip(world);
            o.normal=normalize(lerp(n,direction,saturate(i.profile.y)));
            // Native VS outputs (profileWidth,1-profileHeight); PNG V flips once.
            o.uv=float2(i.profile.x,i.profile.y);
            float delta=max(_InverseFade.x-_InverseFade.y,.000001);
            // Native CPU submits a source-index prefix. A constant order per
            // leaf keeps the triangle intact when applying that density here.
            float removed=saturate(_InverseFade.x/delta
                -1/(max(_InverseFade.z,.24542241)*delta*max(rootDistance,.000001)));
            o.tint=grass.rgb;o.active=H*step(i.random.z,_InverseFade.w*(1-removed))*step(.000001,mowG);
            if(o.active<.0001)o.position=float4(0,0,-2,1);
            o.fog=ComputeFogFactor(o.position.z);
            return o;
        }
        void Opacity(V i)
        {
            clip(i.active-.0001);
        }
        half4 Frag(V i):SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            Opacity(i);
            half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
            // Native cTexGrassField is tcb14 RGB; cTexGrassMow is tcb16.
            // The live world field is not captured. Original linear BladeAlb
            // provides an explicit local field-color adapter, not a fake bake.
            half3 fieldColor=tex;
            half3 tint=i.tint-half3(.0941,.204,.0314); // neutral Mow.B=1
            float d=distance(i.world,GetCameraPositionWS());
            float metric=max(_InverseFade.z,.24542241);
            float nearDistance=1/(metric*max(_InverseFade.x,.000001));
            half b=saturate(_ColorBlendBias-saturate(1-d/nearDistance));
            b*=b;
            // Complete native Blade FS with neutral environment recoloring.
            // Previously b was forced to1, discarding Field/texture blending.
            bool negativeTint=tint.g<0;
            half detailG=negativeTint ? lerp(tex.g,.11h-tex.g,b) : tex.g;
            half detail=detailG*6-.06;
            half3 baseColor=lerp(fieldColor,tex,saturate(detail*1.666667h+.1h));
            half3 referenceColor=half3(negativeTint ? .081h : .09h,.15h,.04h);
            half3 albedo=max(lerp(baseColor,referenceColor,b)+detail*tint,0);
            if(_ColorDebug>.5)
            {
                half3 debugColor=_ColorDebug<1.5?albedo:(_ColorDebug<2.5?tex:fieldColor);
                return half4(debugColor,1);
            }
            half3 n=normalize(i.normal);
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world),i.world,half4(1,1,1,1),true,false);
            half3 light=SampleSH(n)+sun.color*_DirectLightScale*sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(n,sun.direction));
            return half4(MixFog(albedo*light,i.fog),1);
        }
        half4 Depth(V i):SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            Opacity(i);return 0;
        }
        ENDHLSL
        Pass
        {
            Name "OriginalGrassBlade"
            Tags{"LightMode"="UniversalForward"}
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
            Tags{"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
