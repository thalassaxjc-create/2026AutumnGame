#ifndef VILLAGE_OCCLUSION_INCLUDED
#define VILLAGE_OCCLUSION_INCLUDED
#include "VillageAtmosphere.hlsl"

TEXTURE3D(_VillageAOIndex);
TEXTURE3D(_VillageAOAtlas);
float4 _VillageAOOrigin;  // origin, reciprocal cell spacing
float4 _VillageAOGrid;    // index dimensions, cells per brick
float4 _VillageAOInvSize; // reciprocal atlas dimensions
float _VillageAOStrength;

half VillageFieldVisibility(float3 ws, half3 n, half weight)
{
    UNITY_BRANCH if (_VillageAOStrength <= 0 || _VillageArtView > 1.5) return 1.h;
#if defined(VILLAGE_AO_LIT_INPUT)
    // Keep painted ground contacts independent within their own XZ rectangles.
    float2 local = ws.xz - _NPRMapRect.xy;
    if (all(_NPRMapRect.zw > 0) && all(local >= 0) && all(local <= _NPRMapRect.zw)) return 1.h;
#endif
#if defined(VILLAGE_AO_FOLIAGE)
    weight *= .5h;
#endif
    // Start in front of the receiving surface to avoid shading a flat wall with itself.
    float3 p = (ws - _VillageAOOrigin.xyz) * _VillageAOOrigin.w + n * 1.15;
    float3 tile = floor(p / _VillageAOGrid.w);
    if (any(tile < 0) || any(tile >= _VillageAOGrid.xyz)) return 1.h;
    float3 address = (tile + .5) / _VillageAOGrid.xyz;
    float3 brick = round(SAMPLE_TEXTURE3D_LOD(_VillageAOIndex, sampler_PointClamp, address, 0).rgb * 255.);
    float3 texel = brick * (_VillageAOGrid.w + 1.) + (p - tile * _VillageAOGrid.w) + .5;
    half ao = SAMPLE_TEXTURE3D_LOD(_VillageAOAtlas, sampler_LinearClamp, texel * _VillageAOInvSize.xyz, 0).r;
    return 1.h - ao * (_VillageAOStrength * weight * (1.h - .3h * saturate(_VillageAir.w)));
}

half VillageVisibility(float3 ws, half3 n, half weight)
{
#if defined(_TRADE_MODEL_AO) || defined(_NPR_VERTEX_AO)
    // UV2 materials combine model and contact visibility once, before emission.
    return 1.h;
#else
    return VillageFieldVisibility(ws, n, weight);
#endif
}
#endif
