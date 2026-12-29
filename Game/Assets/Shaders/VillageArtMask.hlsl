#ifndef VILLAGE_ART_MASK_INCLUDED
#define VILLAGE_ART_MASK_INCLUDED

// A linear, world-aligned paint layer. The independent baked NPR maps stay on their materials.
TEXTURE2D(_VillageArtMask);
float4 _VillageArtUV; // XZ origin, reciprocal extents
float _VillageArtView; // 0 off, 1 lit, 2/3 editor channel previews, 4 value study

float2 VillageArtSample(float3 ws)
{
    float2 uv = (ws.xz - _VillageArtUV.xy) * _VillageArtUV.zw;
    if (any(uv < 0.0) || any(uv > 1.0)) return 0.0;
    float2 rg = SAMPLE_TEXTURE2D_LOD(_VillageArtMask, sampler_LinearClamp, uv, 0).rg;
    return clamp((rg * 255.0 - 128.0) / 127.0, -1.0, 1.0);
}

half3 VillageArtGain(float3 ws)
{
    UNITY_BRANCH if (_VillageArtView != 1.0 && _VillageArtView != 4.0) return 1.0h;
    half2 brush = VillageArtSample(ws);
    half night = saturate(_VillageAir.w);
    half twilight = saturate(_VillageLightPhases.w);
    half value = brush.r * .48h * (1.h - .70h * night) * (1.h - .25h * twilight);
    half warmth = brush.g * (1.h - .85h * night) * (1.h - .5h * twilight);
    return (1.h + value) * (1.h + half3(.135h, 0.h, -.16h) * warmth);
}
#endif
