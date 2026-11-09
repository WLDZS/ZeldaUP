// Included after the original material sampling functions in OriginalCharacter.
// Unity carries depth, shadow maps and the camera transform. Payload bytes and
// the system Product consumer expressions remain in their original domains.
float3 SourcePayloadEmission(Varyings input, float3 normal, float3 view)
{
    if ((uint(_SourceGBufferFlags)&1u)==0u) return 0.0;
    if (_SourceType>0.5 && _SourceType<1.5)
    {
        float3 sample = SAMPLE_TEXTURE2D(_SourceEmissionColor,sampler_SourceEmissionColor,
            lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.w)).rgb;
        float gate = sample.g*saturate((saturate(dot(normal,-view)+1.0)-_SourceValues1.z)*30.0);
        return (sample+gate*_SourceValues1.y)*_SourceValues1.w;
    }
    float mask = SAMPLE_TEXTURE2D(_SourceEmissionMask,sampler_SourceEmissionMask,input.uv.xy).r;
    if (_SourceVertexBlend>0.5)
    {
        float gate = saturate(mask*10.0)*saturate(saturate(mask+_SourceValues0.z-1.0)*30.0)
            *_SourceValues0.z*_SourceValues0.z;
        return _SourceColor0.rgb*_SourceValues0.x+_SourceColor1.rgb*_SourceValues0.y*gate;
    }
    float3 sample = SAMPLE_TEXTURE2D(_SourceEmissionColor,sampler_SourceEmissionColor,
        lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.w)).rgb;
    return sample*pow(abs(mask),_SourceValues1.w)*_SourceColor0.rgb*_SourceValues0.x
        +_SourceValues1.x*_SourceColor1.rgb;
}

OriginalGBuffer SourceMaterialPayload(Varyings input, float3 albedo, float3 normal,
    float3 view, Light main, float4 spm)
{
    uint materialId=8u;
    uint flags=uint(_SourceGBufferFlags);
    float specResponse=0.0;
    float skinField=1.0;
    float surface=spm.r*SourceSpecPattern(input);
    float3 ray=-main.direction*_OriginalCharacterBaseLightRatio;
    if (_SourceType>2.5)
    {
        materialId=13u;
        specResponse=SourceEyeSpec(input.uv.xy,TransformWorldToViewDir(ray));
        surface=spm.r;
    }
    else if (_SourceType>1.5)
    {
        materialId=11u;
        specResponse=SourceHairSpec(normal,normalize(input.tangentWS.xyz),view,ray);
        surface=spm.r;
    }
    else if (_SourceType>0.5)
    {
        materialId=12u;
        float4 packed=SAMPLE_TEXTURE2D(_SourceAO,sampler_SourceAO,
            lerp(input.uv.xy,input.uv.zw,_SourceUvChannels.z));
        skinField=saturate(packed.r*2.0-1.0);
        if (_SourceFlags.y>0.5 && _SourceFlags.y<1.5)
        {
            specResponse=max(packed.a,0.0);
            if (packed.a>0.0) flags|=2u;
        }
    }
    else if (_SourceFlags.y>4.5)
    {
        materialId=9u;
        specResponse=1.0;
        surface=spm.r;
    }
    else if (_SourceFlags.y>1.5 && _SourceFlags.y<2.5)
    {
        materialId=spm.g>0.5 ? 9u:8u;
        specResponse=spm.g;
        surface=spm.r*saturate(SourceSpecPattern(input)+spm.g);
    }
    float3 normalVS=TransformWorldToViewDir(normal);
    return OriginalEncodeGBuffer(materialId,albedo,normalVS,specResponse,flags,
        skinField,surface,SourcePayloadEmission(input,normal,view));
}

float3 SourceDepthPositionVS(float2 uv)
{
    float raw=SampleSceneDepth(uv);
    #if !UNITY_REVERSED_Z
        raw=lerp(UNITY_NEAR_CLIP_VALUE,1.0,raw);
    #endif
    float3 world=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
    return TransformWorldToView(world);
}

float3 SourceNeighborVS(float2 uv, float2 deltaYDown, float3 positionVS)
{
    // Original screen UV grows downward. The native offset is transformed to
    // Unity's depth-texture orientation using the same projection convention.
    #if !UNITY_UV_STARTS_AT_TOP
        deltaYDown.y=-deltaYDown.y;
    #endif
    return SourceDepthPositionVS(uv+deltaYDown)-positionVS;
}

OriginalDeferredInput SourceDeferredInputs(Varyings input, OriginalGBuffer payload,
    Light main, float visibility)
{
    OriginalDeferredInput i=(OriginalDeferredInput)0;
    i.Payload=payload;
    i.PositionVS=TransformWorldToView(input.positionWS);
    i.MainRayVS=TransformWorldToViewDir(-main.direction);
    i.MainRGB=_OriginalMainLightColor.rgb*main.distanceAttenuation;
    // Explicit character-only visual calibration of the native main-light
    // adjustment. The Actor ambient base and scene's source Env[5] stay intact.
    i.SceneAdjust=_OriginalCharacterSceneAdjust.rgb*_CharacterMainLightScale;
    i.FovyParam=_OriginalCharacterFovyParam;
    i.ActorBias=_OriginalCharacterShadowBias;
    i.BaseLightRatio=_OriginalCharacterBaseLightRatio;
    // Original SystemModel.SceneMaterial resource defaults. Resolution ratio
    // follows the original render-height writer max(1,height/900).
    i.CharaShadowBlurScale=1.0;
    float2 uv=GetNormalizedScreenSpaceUV(input.positionCS);
    float screenY=uv.y;
    #if !UNITY_UV_STARTS_AT_TOP
        screenY=1.0-screenY;
    #endif
    i.ActorRGB=lerp(_OriginalCharacterAmbientTop.rgb,_OriginalCharacterAmbientBottom.rgb,screenY);
    // Sandbox has no native volume-mask, height-tone, or emission suppression
    // state; these are explicit neutral external inputs, not captured values.
    i.PreMisc=float4(0.0,1.0,1.0,1.0);
    i.PreFog=0.0;
    i.LocalLight0=0.0;
    i.WorldUpVS=TransformWorldToViewDir(float3(0.0,1.0,0.0));
    i.EnvironmentToneGain=1.0;
    i.EmissionAlphaScale=1.0;
    OriginalDeferredGeometry g=OriginalDeferredMakeGeometry(i);
    float2 r=max(1.0,_ScaledScreenParams.y/900.0)/_ScaledScreenParams.xy;
    float2 n=g.N.xy*rsqrt(dot(g.N.xy,g.N.xy)+9.99999996e-13);
    float2 l=g.L.xy*rsqrt(max(dot(g.L.xy,g.L.xy),1.0e-12));
    float d=g.SampleScale;
    if (payload.MaterialId==13u) d=g.InvDepthFovy*0.25;
    float nearScale=saturate(d), farScale=min(d,2.0);
    i.NeighborLightVS=SourceNeighborVS(uv,float2(3.0*nearScale*l.x*r.x,-3.0*nearScale*l.y*r.y),i.PositionVS);
    i.NeighborNearVS=SourceNeighborVS(uv,float2(2.0*nearScale*n.x*r.x,-2.0*nearScale*n.y*r.y),i.PositionVS);
    i.NeighborFarVS=SourceNeighborVS(uv,float2(6.0*farScale*n.x*r.x,-1.2*farScale*n.y*r.y),i.PositionVS);
    // Main consumers use filtered PreShadow.x/z/w, not the reflected-view y.
    float3 reflected=reflect(g.V,g.N);
    float reflectedMask=saturate(length(reflected.xy+float2(0.200000003,0.200000003))*0.839999974);
    reflectedMask*=reflectedMask*(1.0-saturate(dot(g.V,g.N)+1.0));
    // Unity shadow visibility carries original preshading source depth-shadow
    // x/w. Cascade filtering and half-resolution prepass remain Unity carriers.
    float shadow=visibility*_SourceShadowScale;
    // Native 0x89b358 then runs preshading_filter STEP0 with ColorMask.B,
    // Src=DST_COLOR / Dst=ZERO: finalBlue = geometryBlue *
    // (SceneShadingInfo[56] < luminance(LocalLightLayer0) ? 1 : 0).
    // SSBO[56] ctor is +0 (0xc47130); Sandbox's zero local input makes 0<0 false.
    // The unfiltered geometryBlue=1-slope^2 must not bypass main's NdotL gate.
    // Keep the no-local result explicitly zero rather than evaluating unused
    // geometry and multiplying it by zero on a different graphics platform.
    i.PreShadow=float4(shadow,reflectedMask,0.0,shadow);
    return i;
}
