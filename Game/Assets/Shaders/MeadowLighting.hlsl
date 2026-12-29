#ifndef HEWAN_MEADOW_LIGHTING_INCLUDED
#define HEWAN_MEADOW_LIGHTING_INCLUDED

#if defined(GAME_PRINT_FORWARD_INCLUDED) || defined(GAME_SOFT_FORWARD_INCLUDED)
#include "HuiMaterials.hlsl"
#endif

// Keep the pigment and shadow palette. Upright canes meet the sun at a
// lower angle than the leaf sprays, so give each a narrow highlight band.
half BambooHighlight(half3 color, half ndl, half sunShadow, half visibility)
{
#if defined(GAME_PRINT_FORWARD_INCLUDED) || defined(GAME_SOFT_FORWARD_INCLUDED)
    if (_HuiKind >= 6. && _HuiKind <= 9.)
    {
        bool leaf = _HuiKind == 7. || _HuiKind == 9.;
        half edge = leaf ? .72h : .48h;
        half sunlit = smoothstep(edge, edge + .085h, ndl) * min(sunShadow, visibility);
        half daylight = sunlit * (1.h - _VillageAir.w);
        half gain = 1.h + .21h * daylight;
        if (leaf)
        {
            // Feed the sunlight halo and HDR bloom with exposed leaf tips only.
            half peak = max(color.r, max(color.g, color.b));
            half boost = 2.8h * daylight * daylight * smoothstep(.215h, .49h, peak);
            // Compress only the extra light on very bright tips, keeping the RGB ratio and HDR headroom.
            half excess = max(0.h, peak * (gain + boost) - .78h);
            gain += boost / (1.h + 1.15h * excess);
        }
        return gain;
    }
#endif
    return 1.h;
}

// The depth buffer sees every overlapping cutout as a solid wall. Keep a
// small amount of grounding, without dark seams between neighbouring blades.
void SurfaceContact(inout AmbientOcclusionFactor ao, half meadow, half shadowResponse)
{
    ao.directAmbientOcclusion = lerp(ao.directAmbientOcclusion, 1.h, .80h * meadow);
    ao.indirectAmbientOcclusion = lerp(ao.indirectAmbientOcclusion, 1.h, .57h * meadow);
    ao.directAmbientOcclusion = lerp(1.h, ao.directAmbientOcclusion, shadowResponse);
    ao.indirectAmbientOcclusion = lerp(1.h, ao.indirectAmbientOcclusion, shadowResponse);
}

// Keep the light direction and moving cast shadows. Filter coverage in metres
// on the receiving patch, independent of camera zoom and card orientation.
half MeadowSun(float3 ws, half center, half meadow)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    UNITY_BRANCH if (meadow > 0.h)
    {
        // Filter at fixed points on the ground. Sliding a cross of taps with
        // each pixel makes several sharp copies of a thin bamboo shadow.
        const float cell = .135;
        float2 f = frac(ws.xz / cell);
        float3 p = ws - float3(f.x, 0, f.y) * cell;
        const float3 x = float3(cell, 0, 0);
        const float3 z = float3(0, 0, cell);
        half a = MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
        half b = MainLightRealtimeShadow(TransformWorldToShadowCoord(p + x));
        half c = MainLightRealtimeShadow(TransformWorldToShadowCoord(p + z));
        half d = MainLightRealtimeShadow(TransformWorldToShadowCoord(p + x + z));
        f = lerp(f, f * f * (3. - 2. * f), .55);
        half patch = lerp(lerp(a,b,f.x), lerp(c,d,f.x), f.y);
        half shadow = lerp(patch, center, lerp(.08h, 1.h, GetMainLightShadowFade(ws)));
        return lerp(center, lerp(1.h, shadow, .84h), meadow);
    }
#endif
    return center;
}
#endif
