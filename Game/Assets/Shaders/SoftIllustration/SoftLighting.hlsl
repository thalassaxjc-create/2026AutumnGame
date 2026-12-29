#ifndef GAME_SOFT_LIGHTING_INCLUDED
#define GAME_SOFT_LIGHTING_INCLUDED
#include "../VillageAtmosphere.hlsl"
#include "../VillageOcclusion.hlsl"
#include "../MeadowLighting.hlsl"

float4 _SoftPalette; // saturation, paper lift, texture detail, blue-to-teal shift
float4 _SoftLighting; // threshold, transition, shadow value, ambient floor
float4 _SoftPaper, _SoftLightTint, _SoftShadowTint;
float4 _SoftDetail; // normal detail, additional light energy

half3 SoftDisplayColor(half3 linearColor)
{
    half3 color = LinearToSRGB(max(linearColor, 0));
    half value = dot(color, half3(0.2126, 0.7152, 0.0722));
    color = lerp(value.xxx, color, _SoftPalette.x);
    // Preserve warm wood and red signs; only steer cool blue surfaces toward sea green.
    half cool = saturate((color.b - color.r) * 3) * _SoftPalette.w;
    half3 teal = half3(color.r, max(color.g, color.b * 0.92h), color.b * 0.93h);
    color = lerp(color, teal, cool);
    // More paper lift on light plaster, little lift on dark roof silhouettes.
    return saturate(lerp(color, _SoftPaper.rgb, _SoftPalette.y * lerp(0.3h, 1.0h, value)));
}

half SoftBand(half ndl)
{
    return smoothstep(_SoftLighting.x - _SoftLighting.y, _SoftLighting.x + _SoftLighting.y, ndl);
}

half3 SoftExtraLight(Light light, InputData inputData, half3 albedo)
{
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer())) return 0;
#endif
    return albedo * light.color * SoftBand(saturate(dot(inputData.normalWS, light.direction)))
        * light.shadowAttenuation * light.distanceAttenuation * _SoftDetail.y;
}

half4 SoftFragment(InputData inputData, SurfaceData surface, half meadow, half shadowResponse, half4 groundTint, half3 artGain)
{
    half3 baseColor = SoftDisplayColor(surface.albedo);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
    SurfaceContact(ao, meadow, shadowResponse);
    Light sun = GetMainLight(inputData, shadowMask, ao);
    half3 extraSun = VillageSplitSun(sun.color);
    half sunShadow = sun.shadowAttenuation;
    sun.shadowAttenuation = lerp(1.h, MeadowSun(inputData.positionWS, sun.shadowAttenuation, meadow), shadowResponse);
    half ndl = saturate(dot(inputData.normalWS, sun.direction));
    half visibility = SoftBand(ndl) * sun.shadowAttenuation * saturate(sun.distanceAttenuation);
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer())) visibility = 0;
#endif
    half energy = saturate(max(sun.color.r, max(sun.color.g, sun.color.b)));
    half ambient = saturate(dot(inputData.bakedGI, half3(0.2126, 0.7152, 0.0722)));
    half3 bright = baseColor * _SoftLightTint.rgb;
    half3 shade = baseColor * lerp(half3(1, 1, 1), _SoftShadowTint.rgb, 0.55h) * _SoftLighting.z;
    // Two broad matte values with a soft boundary, no grain, magenta patches or specular highlight.
    half3 color = SRGBToLinear(lerp(shade, bright, visibility * energy));
    color = lerp(color, Luminance(color) * groundTint.rgb, groundTint.a * lerp(0.35h, 1.h, visibility * energy));
    color *= max(_SoftLighting.w, saturate(ambient + energy));
    color *= lerp(0.78h, 1.0h, ao.indirectAmbientOcclusion);
    color = lerp(color, color * sun.color / max(energy, 0.001h), visibility * energy * 0.15h);
    color = VillageDaylight(color * VillagePigment(), extraSun, ndl * min(sunShadow, visibility));
    color *= BambooHighlight(color, ndl, sunShadow, visibility * energy);
    color *= artGain;
    half3 albedo = SRGBToLinear(baseColor);
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        color += SoftExtraLight(light, inputData, albedo);
    }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        color += SoftExtraLight(light, inputData, albedo);
    LIGHT_LOOP_END
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    color += inputData.vertexLighting * albedo * _SoftDetail.y;
#endif
    color += surface.emission;
#if defined(_ALPHAPREMULTIPLY_ON)
    color *= surface.alpha;
#endif
    return half4(max(color, 0), surface.alpha);
}

half4 SoftFragment(InputData inputData, SurfaceData surface, half meadow, half shadowResponse, half4 groundTint)
{
    half3 artGain = VillageArtGain(inputData.positionWS);
    artGain *= VillageVisibility(inputData.positionWS, inputData.normalWS, saturate(surface.occlusion) * lerp(.60h, 1.h, shadowResponse));
    return SoftFragment(inputData, surface, meadow, shadowResponse, groundTint, artGain);
}
#endif
