#ifndef GAME_SCENE_STYLE_INCLUDED
#define GAME_SCENE_STYLE_INCLUDED
#include "Assets/Shaders/PrintStyle/PrintLighting.hlsl"
#include "Assets/Shaders/SoftIllustration/SoftLighting.hlsl"

float _GameSoftIllustration;

// Match URP Lit's per-fragment fog depth on large leaves, hills and steps.
half3 SceneStyleAir(half3 color, float3 ws, half fogWeight)
{
    half fog = InitializeInputDataFog(float4(ws, 1), 0);
    half3 air = VillageAir(color, ws);
    return lerp(air, MixFog(air, fog), fogWeight);
}

half3 SceneStyleAir(half3 color, float3 ws)
{
    return SceneStyleAir(color, ws, 1.h);
}

// Procedural meshes keep their own UVs, pigment and silhouette. Feed their
// unlit dye through the same light response as the village's Lit materials.
// Blend against the authored lighting instead of shading a lit color twice.
half3 SceneStyleLight(half3 original, half3 dye, float3 ws, half3 normalWS,
                      float4 positionCS, half meadow, half shadowResponse, half influence)
{
    half strength = saturate(_PrintControls.x) * influence;
    half3 artGain = VillageArtGain(ws);
    artGain *= VillageVisibility(ws, normalWS, 1.h);
    original *= artGain;
    if (strength <= 0.0001h) return original;
    InputData data = (InputData)0;
    data.positionWS = ws;
    data.positionCS = positionCS;
    data.normalWS = normalWS;
    data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(ws);
    data.shadowCoord = TransformWorldToShadowCoord(ws);
    data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    data.bakedGI = SampleSH(normalWS);
    data.shadowMask = half4(1,1,1,1);
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = max(dye, 0);
    surface.normalTS = half3(0,0,1);
    surface.occlusion = 1;
    surface.alpha = 1;

    half3 styled;
    if (_GameSoftIllustration > 0.5)
        styled = SoftFragment(data, surface, meadow, shadowResponse, 0, artGain).rgb;
    else
        styled = PrintStylizedLighting(data, surface, meadow, shadowResponse, 0, artGain);
    return lerp(original, max(styled, 0), strength);
}

half3 SceneStyleLight(half3 original, half3 dye, float3 ws, half3 normalWS, float4 positionCS, half meadow)
{
    return SceneStyleLight(original, dye, ws, normalWS, positionCS, meadow, 1.h, 1.h);
}

half3 SceneStyleLight(half3 original, half3 dye, float3 ws, half3 normalWS, float4 positionCS)
{
    return SceneStyleLight(original, dye, ws, normalWS, positionCS, 0.h);
}

// Steam and floating sparks have no solid surface. Keep their alpha and
// emission, using only the selected palette for the visible pigment.
half3 SceneStyleTint(half3 dye)
{
    if (_PrintControls.x <= 0.0001) return dye;
    half3 styled = _GameSoftIllustration > 0.5
        ? SRGBToLinear(SoftDisplayColor(dye) * _SoftLightTint.rgb)
        : PrintAlbedo(dye) * _PrintLightTint.rgb;
    return lerp(dye, styled, _PrintControls.x);
}
#endif
