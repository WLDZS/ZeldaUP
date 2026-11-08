#ifndef ZELDA_ORIGINAL_FOG_INCLUDED
#define ZELDA_ORIGINAL_FOG_INCLUDED

#include "OriginalAtmosphere.hlsl"

// Globals are supplied only while rendering this preview's Game/SceneView
// camera. Other scenes, reflection captures and previews receive Enabled=0.
TEXTURE3D(_OriginalIslandFogInscatter); SAMPLER(sampler_OriginalIslandFogInscatter);
float4 _OriginalIslandFogBetaRayleigh;
float4 _OriginalIslandFogPhase;
float4 _OriginalIslandFogSunDirection;
float4 _OriginalIslandFogSunColor;
float4 _OriginalIslandFogScatterDistance;
float4 _OriginalIslandFogScatterCoeff;
float _OriginalIslandFogObserverAltitude;
float _OriginalIslandFogEnabled;

float3 OriginalScatterFogEvaluate(TEXTURE3D_PARAM(inscatter, inscatterSampler),
    float4 betaRayleigh, float4 phase, float3 sunDirection, float3 sunColor,
    float observerAltitude, float4 scatterDistance, float4 scatterCoeff,
    float3 color, float3 viewDirection, float eyeDistance)
{
    float u = saturate((eyeDistance - scatterDistance.x)
        / max(scatterDistance.y - scatterDistance.x, 0.001));
    if (u <= 0.0) return color;
    // Original sky_postfx_ground0. No dependence on Unity's linear fog toggle.
    float remaining = 1.0 - u;
    float amount = (1.0 - pow(remaining, scatterCoeff.x)) * scatterCoeff.z;
    float sampleMu = pow(remaining, scatterCoeff.y);
    float3 sun = normalize(sunDirection);
    float nu = clamp(dot(viewDirection, sun), -1.0, 1.0);
    float r = 6360.0 + max(observerAltitude * 0.001, 0.001);
    float horizon = -sqrt(saturate(1.0 - (6360.0 / r) * (6360.0 / r)));
    float3 scattering = OriginalAtmosphereBake(TEXTURE3D_ARGS(inscatter, inscatterSampler),
        betaRayleigh, phase, sunColor, sampleMu, nu, sun.y, r, horizon).rgb * phase.w;
    return lerp(color, scattering, amount);
}

// Transparent water/waterfall pass: use the fragment's world position rather
// than the opaque depth texture, which is behind the transparent surface.
float3 OriginalIslandApplyFog(float3 color, float3 positionWS)
{
    if (_OriginalIslandFogEnabled < 0.5) return color;
    return OriginalScatterFogEvaluate(
        TEXTURE3D_ARGS(_OriginalIslandFogInscatter, sampler_OriginalIslandFogInscatter),
        _OriginalIslandFogBetaRayleigh, _OriginalIslandFogPhase,
        _OriginalIslandFogSunDirection.xyz, _OriginalIslandFogSunColor.rgb,
        _OriginalIslandFogObserverAltitude, _OriginalIslandFogScatterDistance,
        _OriginalIslandFogScatterCoeff, color, normalize(positionWS - _WorldSpaceCameraPos),
        -TransformWorldToView(positionWS).z);
}

#endif
