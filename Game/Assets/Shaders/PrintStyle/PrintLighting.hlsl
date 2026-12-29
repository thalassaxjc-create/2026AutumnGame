#ifndef GAME_PRINT_LIGHTING_INCLUDED
#define GAME_PRINT_LIGHTING_INCLUDED
#include "../VillageAtmosphere.hlsl"
#include "../VillageOcclusion.hlsl"
#include "../MeadowLighting.hlsl"

// Global palette, deliberately outside UnityPerMaterial. All passes retain URP Lit's buffer layout.
float4 _PrintControls; // strength, saturation, color steps, quantization
float4 _PrintLighting; // threshold, transition width, ambient floor, additional light strength
float4 _PrintSurface;  // shadow tint mix, magenta accents, grain amount, grain scale
float4 _PrintLightTint, _PrintShadowTint, _PrintAccentTint;
float _PrintNormalDetail;
float4 _PrintDepth; // continuous form shading, cast-shadow depth, hemisphere detail, contact occlusion
float4 _PrintFormColor, _PrintCastColor, _PrintHemisphereColor, _PrintContactColor;
float4 _PrintEnvironment; // diffuse strength, reflection strength, minimum perceptual roughness, reserved
float4 _PrintEnvironmentDiffuseTint, _PrintEnvironmentReflectionTint;
float4 _PrintEnvironmentHeight; // ground world Y, fill height, reflection height, enabled
float4 _PrintGroundTint; // linear RGB, tint strength
float4 _PrintShadowEdge; // intensity, approximate screen-pixel width, softness, reserved
float4 _PrintShadowEdgeTint;

half PrintShadowBorder(InputData inputData, half ndl, half band)
{
    float3 dx = ddx(inputData.positionWS);
    float3 dy = ddy(inputData.positionWS);
    float slope = fwidth(ndl);
    // Gaussian-like falloff across the entire color band, with no solid line core.
    float distanceInPixels = abs(ndl - _PrintLighting.x) / max(slope, 0.00001);
    float softness = saturate(_PrintShadowEdge.z);
    float radius = max(0.5, _PrintShadowEdge.y * 0.5);
    float sigma = max(0.4, radius * lerp(0.35, 0.8, softness));
    half terminator = exp2(-1.442695 * distanceInPixels * distanceInPixels / (2 * sigma * sigma))
        * (1 - smoothstep(radius, radius + 1, distanceInPixels)) * step(0.00001, slope);
    half castBorder = 0;
    half centerShadow = 1;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    // Back-facing pixels outside the terminator cannot contribute an ink edge.
    UNITY_BRANCH if (band <= 0 && terminator <= 0) return 0;
    centerShadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(inputData.positionWS));
    float shadowStrength = GetMainLightShadowParams().x;
    float edgeWeight = step(0.001, shadowStrength) * (1 - GetMainLightShadowFade(inputData.positionWS)) * band;
    UNITY_BRANCH if (edgeWeight <= 0) return terminator * centerShadow;

    // Keep both four-point rings, but compile the cascade selection and URP's
    // soft-shadow filters once instead of inlining eight independent copies.
    float blurredShadow = centerShadow * 0.25;
    UNITY_LOOP for (int tap = 0; tap < 8; ++tap)
    {
        float3 axis = (tap & 2) == 0 ? dx : dy;
        float offset = ((tap & 1) == 0 ? -radius : radius) * (tap < 4 ? 0.5 : 1.5);
        float4 coord = TransformWorldToShadowCoord(inputData.positionWS + axis * offset);
        blurredShadow += MainLightRealtimeShadow(coord) * (tap < 4 ? 0.125 : 0.0625);
    }
    float coverage = saturate((blurredShadow - (1 - shadowStrength)) / max(shadowStrength, 0.0001));
    float bell = saturate(4 * coverage * (1 - coverage));
    // Favor the shadow side, then let the pigment fade gently toward the light.
    castBorder = pow(bell, lerp(3.0, 1.0, softness)) * lerp(1.0, 0.65, coverage)
        * edgeWeight;
#endif
    return max(castBorder, terminator * centerShadow);
}

float PrintHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

half3 PrintAlbedo(half3 albedo, half meadow)
{
    // Work in display-like color space for intuitive posterization, then return to linear lighting.
    float3 c = LinearToSRGB(max(albedo, 0));
    float luminance = dot(c, float3(0.2126, 0.7152, 0.0722));
    c = saturate(lerp(luminance.xxx, c, _PrintControls.y));
    float steps = max(2, _PrintControls.z);
    float3 poster = floor(c * (steps - 1) + 0.5) / (steps - 1);
    return SRGBToLinear(lerp(c, poster, _PrintControls.w * (1.h - .9h * meadow)));
}

half3 PrintAlbedo(half3 albedo)
{
    return PrintAlbedo(albedo, 0.h);
}

half3 PrintExtraLight(Light light, InputData inputData, half3 albedo)
{
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer())) return 0;
#endif
    half ndl = saturate(dot(inputData.normalWS, light.direction));
    half band = smoothstep(_PrintLighting.x - _PrintLighting.y, _PrintLighting.x + _PrintLighting.y, ndl);
    return albedo * light.color * band * light.distanceAttenuation * light.shadowAttenuation * _PrintLighting.w;
}

half3 PrintStylizedLighting(InputData inputData, SurfaceData surface, half meadow, half shadowResponse, half4 groundTint, half3 artGain)
{
    half3 albedo = PrintAlbedo(surface.albedo, meadow);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
    SurfaceContact(ao, meadow, shadowResponse);
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    half3 extraSun = VillageSplitSun(mainLight.color);
    half sunShadow = mainLight.shadowAttenuation;
    mainLight.shadowAttenuation = lerp(1.h, MeadowSun(inputData.positionWS, mainLight.shadowAttenuation, meadow), shadowResponse);
    half ndl = saturate(dot(inputData.normalWS, mainLight.direction));
    half band = smoothstep(_PrintLighting.x - _PrintLighting.y, _PrintLighting.x + _PrintLighting.y, ndl);
    // Keep the print band, but retain orientation within each band instead of flattening whole walls.
    half signedNdl = dot(inputData.normalWS, mainLight.direction);
    half facing = lerp(band, smoothstep(-0.25h, 1.0h, signedNdl), saturate(_PrintDepth.x));
    half lightReach = saturate(mainLight.distanceAttenuation);
    half castCoverage = (1 - mainLight.shadowAttenuation) * lightReach
        * smoothstep(0.0h, 0.35h, ndl);
    half visibility = facing * mainLight.shadowAttenuation * lightReach;
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer())) { visibility = 0; castCoverage = 0; }
#endif
    float3 p = inputData.positionWS;
    // Broad pigment patches remain attached to the surface; not a screen-space noise filter.
    float patch = sin(p.x * 2.7 + sin(p.z * 3.1)) * sin(p.y * 3.8 + p.z * 1.9);
    half accent = smoothstep(0.1, 0.65, patch) * _PrintSurface.y;
    half3 ink = lerp(_PrintShadowTint.rgb, _PrintAccentTint.rgb, accent);
    half luminance = dot(albedo, half3(0.2126, 0.7152, 0.0722));
    half3 dark = lerp(albedo * ink, ink * max(luminance, 0.04h), _PrintSurface.x);
    // Up-facing surfaces receive more sky fill; undersides retain depth. This is not fabricated AO.
    half skyFacing = inputData.normalWS.y * 0.5h + 0.5h;
    dark *= lerp(1.0h, lerp(0.65h, 1.1h, skyFacing), saturate(_PrintDepth.z));
    // The meadow wash already contains the cool green of the shaded patches.
    dark = lerp(dark, albedo * half3(.45h,.69h,.54h), .66h * meadow);
    half3 bright = albedo * _PrintLightTint.rgb;

    // Respect light intensity and time-of-day. Ambient floor is an artistic minimum, not fullbright.
    half mainEnergy = saturate(max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
    visibility *= mainEnergy;
    half ambient = saturate(dot(inputData.bakedGI, half3(0.2126, 0.7152, 0.0722)));
    // Backlit eaves still occlude the sky. Do not gate this by N.L or the sun's shadow map.
    // Preserve the old AO response at zero; stronger response acts chiefly on the indirect/shaded region.
    half occlusion = saturate(ao.indirectAmbientOcclusion);
    // Keep the filtered AO response linear: contrast power amplified small sampling errors on flat walls.
    half contact = lerp(lerp(0.6h, 1.0h, occlusion), max(0.16h, occlusion),
        saturate(_PrintDepth.w) * lerp(1.0h, 0.5h, visibility));
    half3 color = lerp(dark, bright, visibility);
    // Shift daylight toward the shadow palette before time-of-day grading and local lights.
    // Real cast shadows already carry that palette, so taper the correction there.
    color = lerp(color, Luminance(color) * groundTint.rgb, groundTint.a * lerp(0.35h, 1.h, visibility));
    // A real eave shadow is deeper than an unoccluded back-facing surface, including inside the dark band.
    color *= 1 - castCoverage * saturate(_PrintDepth.y) * mainEnergy;
    color *= max(_PrintLighting.z, saturate(ambient + mainEnergy));
    color *= contact;
    // Preserve main light hue without allowing a warm light to erase the shadow palette.
    color = lerp(color, color * mainLight.color / max(mainEnergy, 0.001h), visibility * 0.35h);

    // Only the sun and sky follow the time palette. Preserve warm light from lanterns.
    half3 pigmentTint = VillagePigment();
    color = VillageDaylight(color * pigmentTint, extraSun, ndl * min(sunShadow, visibility));
    color *= BambooHighlight(color, ndl, sunShadow, visibility);
    color *= artGain;
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        color += PrintExtraLight(light, inputData, albedo);
    }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        color += PrintExtraLight(light, inputData, albedo);
    LIGHT_LOOP_END
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    color += inputData.vertexLighting * albedo * _PrintLighting.w;
#endif

    if (meadow < 1.h && _PrintShadowEdge.x > 0.0001 && _PrintShadowEdge.y > 0.0001)
    {
        half border = PrintShadowBorder(inputData, ndl, band);
        // A wide pigment border can cover most of a thin bamboo leaf.
        border *= mainEnergy * saturate(mainLight.distanceAttenuation) * shadowResponse * shadowResponse;
#ifdef _LIGHT_LAYERS
        if (!IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer())) border = 0;
#endif
        // Mix the edge pigment with the existing shadow palette and retain AO,
        // rather than painting a bright flat stroke over the finished lighting.
        half3 edgeInk = lerp(ink, _PrintShadowEdgeTint.rgb, 0.7h);
        half3 pigment = edgeInk * max(luminance, 0.04h)
            * max(_PrintLighting.z, saturate(ambient + mainEnergy))
            * contact;
        color = lerp(color, pigment * pigmentTint, saturate(border * _PrintShadowEdge.x) * (1.h - meadow));
    }

    // Independent tint controls, masked by the corresponding lighting effect. White is exactly neutral.
    // Apply after edge pigment so contact shadows keep their chosen hue at the colored shadow boundary.
    color *= lerp(half3(1, 1, 1), _PrintFormColor.rgb, saturate(_PrintDepth.x) * (1 - facing));
    // Cast ink is applied after the daylight palette. Ease its violet tint at sunset too.
    half castLuma = Luminance(_PrintCastColor.rgb);
    half3 castTint = lerp(_PrintCastColor.rgb, castLuma.xxx, .35h * _VillageLightPhases.z);
    color *= lerp(half3(1, 1, 1), castTint, castCoverage * saturate(_PrintDepth.y) * mainEnergy);
    color *= lerp(half3(1, 1, 1), _PrintHemisphereColor.rgb,
        saturate(_PrintDepth.z) * (1 - skyFacing) * (1 - visibility));
    color *= lerp(half3(1, 1, 1), _PrintContactColor.rgb, saturate(_PrintDepth.w) * (1 - occlusion));

    // Reuse URP's existing SH/lightmaps and reflection probes; no capture cameras or custom cubemaps.
    if (_PrintEnvironment.x > 0.0001 || _PrintEnvironment.y > 0.0001)
    {
        SurfaceData environmentSurface = surface;
        environmentSurface.albedo = albedo;
        environmentSurface.smoothness = min(surface.smoothness, 1 - saturate(_PrintEnvironment.z));
        BRDFData environmentBRDF;
        InitializeBRDFData(environmentSurface, environmentBRDF);
        float heightAboveGround = max(0.0, inputData.positionWS.y - _PrintEnvironmentHeight.x);
        half fillFalloff = 1 - smoothstep(0.0, max(0.1, _PrintEnvironmentHeight.y), heightAboveGround);
        half reflectionFalloff = 1 - smoothstep(0.0, max(0.1, _PrintEnvironmentHeight.z), heightAboveGround);
        half limited = saturate(_PrintEnvironmentHeight.w);
        half fillMask = lerp(1.0h, fillFalloff, limited);
        half reflectionMask = lerp(1.0h, reflectionFalloff, limited) * (1.h - .9h * meadow);
        // Keep the bounce tint local even when sky light reaches the whole scene.
        half groundFacing = 1 - saturate(inputData.normalWS.y);
        half tintWeight = groundFacing * saturate(_PrintGroundTint.a);
        half3 groundFill = lerp(half3(1, 1, 1), _PrintGroundTint.rgb, tintWeight * fillFalloff);
        half3 groundReflection = lerp(half3(1, 1, 1), _PrintGroundTint.rgb, tintWeight * reflectionFalloff);
        half3 indirectDiffuse = max(inputData.bakedGI, 0) * _PrintEnvironment.x
            * _PrintEnvironmentDiffuseTint.rgb * lerp(1.0h, 0.4h, visibility) * fillMask * groundFill;
        half3 indirectSpecular = 0;
#if !defined(_ENVIRONMENTREFLECTIONS_OFF)
        if (_PrintEnvironment.y > 0.0001)
        {
            half3 reflected = reflect(-inputData.viewDirectionWS, inputData.normalWS);
            indirectSpecular = GlossyEnvironmentReflection(reflected, inputData.positionWS,
                environmentBRDF.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV)
                * _PrintEnvironment.y * _PrintEnvironmentReflectionTint.rgb * reflectionMask * groundReflection;
        }
#endif
        half fresnel = Pow4(1 - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
        // Full AO on indirect lighting prevents environment fill from erasing eave/contact shadows.
        color += EnvironmentBRDF(environmentBRDF, indirectDiffuse, indirectSpecular, fresnel) * occlusion * pigmentTint;
    }

    float3 grainPosition = p * _PrintSurface.w;
    float footprint = max(length(ddx(grainPosition)), length(ddy(grainPosition)));
    float grainFade = 1 - smoothstep(0.35, 1.5, footprint);
    float grain = PrintHash(floor(grainPosition)) - 0.5;
    color *= 1 + grain * _PrintSurface.z * grainFade;
    color += surface.emission;
#if defined(_ALPHAPREMULTIPLY_ON)
    color *= surface.alpha;
#endif
    return color;
}

half4 PrintFragment(InputData inputData, SurfaceData surface, half meadow, half shadowResponse, half4 groundTint)
{
    half4 result = half4(0, 0, 0, surface.alpha);
    half3 artGain = VillageArtGain(inputData.positionWS);
    artGain *= VillageVisibility(inputData.positionWS, inputData.normalWS, saturate(surface.occlusion) * lerp(.60h, 1.h, shadowResponse));
    if (_PrintControls.x < 0.9999)
    {
        result = UniversalFragmentPBR(inputData, surface);
        result.rgb += (result.rgb - surface.emission) * (artGain - 1.h);
    }
    if (_PrintControls.x > 0.0001)
    {
        half3 color = PrintStylizedLighting(inputData, surface, meadow, shadowResponse, groundTint, artGain);
        if (_PrintControls.x < 0.9999) color = lerp(result.rgb, color, _PrintControls.x);
        result = half4(max(color, 0), surface.alpha);
    }
    return result;
}

half4 PrintFragment(InputData inputData, SurfaceData surface, half meadow, half shadowResponse)
{
    return PrintFragment(inputData, surface, meadow, shadowResponse, 0);
}
#endif
