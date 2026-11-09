#ifndef ZELDA_ORIGINAL_GBUFFER_INCLUDED
#define ZELDA_ORIGINAL_GBUFFER_INCLUDED

// Local equivalents of the original material pass outputs. The caller supplies
// sampled source expressions and a normalized, mapped view-space normal.
// RGB render-target format conversion/quantization is outside this interface.
struct OriginalGBuffer
{
    uint MaterialId;
    float4 Albedo;
    float4 Normal;
    float3 Emission;
};

OriginalGBuffer OriginalEncodeGBuffer(uint fullId, float3 albedo, float3 normalVS,
    float specResponse, uint lowFlags, float normalSkinField, float surfaceField,
    float3 emission)
{
    OriginalGBuffer result;
    result.MaterialId = fullId;
    result.Albedo.xyz = albedo;
    result.Albedo.w = float((asuint((int)trunc(specResponse * 255.0)) & 248u)
        | lowFlags) * 0.00392156886;

    float scale = sqrt(max(0.0, (0.5 - normalVS.z * 0.5)
        / max(dot(normalVS.xy, normalVS.xy), 0.000009999999747378752)));
    result.Normal.x = abs(normalVS.x) * scale;
    result.Normal.y = abs(normalVS.y) * scale;
    uint signs = (normalVS.x > 0.0 ? 2u : 0u) | (normalVS.y > 0.0 ? 1u : 0u);
    result.Normal.z = float((asuint((int)trunc(normalSkinField * 255.0)) & 224u)
        | 8u | signs) * 0.00392156886;
    result.Normal.w = float((asuint((int)trunc(surfaceField * 255.0)) & 252u)
        | 2u) * 0.00392156886;
    result.Emission = emission;
    return result;
}

float3 OriginalDecodeNormal(float4 g3)
{
    uint bits = asuint((int)trunc(g3.z * 255.0));
    float radiusSquared = dot(g3.xy, g3.xy);
    float scale = sqrt(max(0.0, 1.0 - radiusSquared)) * 2.0;
    float3 normalVS;
    normalVS.x = g3.x * scale * ((bits & 2u) != 0u ? 1.0 : -1.0);
    normalVS.y = g3.y * scale * ((bits & 1u) != 0u ? 1.0 : -1.0);
    normalVS.z = 1.0 - radiusSquared * 2.0;
    return normalVS;
}

float OriginalDecodeSurface(float4 g3)
{
    return float(asuint((int)trunc(g3.w * 255.0)) & 252u) * 0.0039682542;
}

float OriginalDecodeSpec(float4 g1)
{
    return float(asuint((int)trunc(g1.w * 255.0)) & 248u) * 0.00403225794;
}

#endif
