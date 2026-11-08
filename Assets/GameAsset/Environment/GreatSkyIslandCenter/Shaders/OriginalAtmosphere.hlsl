#ifndef ZELDA_ORIGINAL_ATMOSPHERE_INCLUDED
#define ZELDA_ORIGINAL_ATMOSPHERE_INCLUDED

// Original sky_bake_inscatter permutation0, AGL SHAB NVN pixel stage.
// Evaluate the bake directly; the original uses a temporary256x256 LUT.
float4 OriginalAtmosphereBake(TEXTURE3D_PARAM(inscatter, inscatterSampler),
    float4 betaRayleigh, float4 phase, float3 sunColor,
    float viewMu, float nu, float sunMu, float r, float horizon)
{
    const float Rg = 6360.0;
    const float Rt = 6420.0;
    const float invMu = 1.0 / 32.0;
    const float invMuS = 1.0 / 32.0;
    const float invNu = 1.0 / 8.0;
    const float invR = 1.0 / 16.0;
    float mu = max(viewMu, horizon + 1.0 / 256.0);
    float H = sqrt(Rt * Rt - Rg * Rg);
    float rho = sqrt(max(0.0, r * r - Rg * Rg));
    float rMu = r * mu;
    float delta = rMu * rMu - r * r;
    bool ground = rMu < 0.0 && delta > -Rg * Rg;
    float uMu = ground
        ? (rMu + sqrt(max(0.0, delta + Rg * Rg))) / max(rho, 1e-6) * (0.5 - invMu) + 0.5 - 0.5 * invMu
        : (-rMu + sqrt(max(0.0, delta + Rt * Rt))) / (rho + H) * (0.5 - invMu) + 0.5 + 0.5 * invMu;
    // Constants read from the original NVN constant buffer, including
    // the 1/1.1 atan scale; this differs from stock Bruneton tables.
    float uMuS = 0.5 * invMuS + (1.0 - invMuS)
        * (atan(max(sunMu, -0.197500005) * 5.34962463) * 0.909090877 + 0.74000001) * 0.5;
    float uR = 0.5 * invR + ((r - Rg) / (Rt - Rg)) * (1.0 - invR);
    float packedNu = (nu * 0.5 + 0.5) * 7.0;
    float x = (floor(packedNu) + uMuS) * invNu;
    float4 a = SAMPLE_TEXTURE3D_LOD(inscatter, inscatterSampler, float3(x, uMu, uR), 0);
    float4 b = SAMPLE_TEXTURE3D_LOD(inscatter, inscatterSampler, float3(x + invNu, uMu, uR), 0);
    float4 scattering = max(lerp(a, b, frac(packedNu)), 0.0);
    float g = phase.x;
    float nu2 = nu * nu;
    float phaseR = 0.0596831031 * (1.0 + nu2) * phase.y;
    float phaseM = 0.119366206 * (1.0 - g * g) * (1.0 + nu2)
        / ((2.0 + g * g) * pow(abs(1.0 + g * g - 2.0 * g * nu), 1.5)) * phase.z;
    float3 mie = scattering.rgb * scattering.a / max(scattering.r, 0.0001)
        * (betaRayleigh.r / betaRayleigh.rgb);
    float3 radiance = max(scattering.rgb * phaseR + mie * phaseM, 0.0) * sunColor;
    return float4(radiance, viewMu >= horizon ? 1.0 : 0.0);
}

#endif
