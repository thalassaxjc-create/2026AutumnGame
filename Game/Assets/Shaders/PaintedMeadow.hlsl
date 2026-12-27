#ifndef CWX_PAINTED_MEADOW_INCLUDED
#define CWX_PAINTED_MEADOW_INCLUDED
#include "Assets/Shaders/HuiBrush.hlsl"
#include "Assets/Shaders/VillageAtmosphere.hlsl"

// Project one wash across the soil, hillside and blade bases. The larger
// patches are kept in world space so swaying tips never move the light pools.
half3 MeadowWash(float3 ws)
{
    float2 p = ws.xz;
    float broad = HuiWash(p * .219 + float2(.17,-.54));
    // Wide pools of meadow colour with a few horizontal strokes. Fine dabs
    // stay out of the light mask so they cannot switch a patch to deep shade.
    float clump = HuiWash(p * float2(.57,.85) + .71 * broad);
    float dab = HuiWash(p * float2(1.92,4.00) + .48 * clump);
    float paint = .68 * broad + .32 * clump;
    half sun = smoothstep(.265h,.59h,paint);
    half gold = smoothstep(.51h,.83h,paint);
    half3 low = lerp(half3(.132,.245,.082),half3(.226,.361,.12),clump);
    half3 high = lerp(half3(.330,.518,.146),half3(.613,.606,.17),gold);
    half3 bed = lerp(low, high, sun) * (.919h + .162h * smoothstep(.39h,.63h,dab));
    return bed;
}
#endif
