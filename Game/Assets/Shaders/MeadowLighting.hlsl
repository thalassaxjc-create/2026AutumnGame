#ifndef HEWAN_MEADOW_LIGHTING_INCLUDED
#define HEWAN_MEADOW_LIGHTING_INCLUDED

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
