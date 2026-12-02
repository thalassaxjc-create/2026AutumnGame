#ifndef GAME_PRINT_LIGHTING_INCLUDED
#define GAME_PRINT_LIGHTING_INCLUDED

// Global palette, deliberately outside UnityPerMaterial. All passes retain URP Lit's buffer layout.
float4 _PrintControls; // strength, saturation, color steps, quantization
float4 _PrintLighting; // threshold, transition width, ambient floor, additional light strength
float4 _PrintSurface;  // shadow tint mix, magenta accents, grain amount, grain scale
float4 _PrintLightTint, _PrintShadowTint, _PrintAccentTint;
float _PrintNormalDetail;

float PrintHash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

half3 PrintAlbedo(half3 albedo)
{
    // Work in display-like color space for intuitive posterization, then return to linear lighting.
    float3 c = LinearToSRGB(max(albedo, 0));
    float luminance = dot(c, float3(0.2126, 0.7152, 0.0722));
    c = saturate(lerp(luminance.xxx, c, _PrintControls.y));
    float steps = max(2, _PrintControls.z);
    float3 poster = floor(c * (steps - 1) + 0.5) / (steps - 1);
    return SRGBToLinear(lerp(c, poster, _PrintControls.w));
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

half4 PrintFragment(InputData inputData, SurfaceData surface)
{
    if (_PrintControls.x <= 0.0001) return UniversalFragmentPBR(inputData, surface);

    half3 albedo = PrintAlbedo(surface.albedo);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    half ndl = saturate(dot(inputData.normalWS, mainLight.direction));
    half band = smoothstep(_PrintLighting.x - _PrintLighting.y, _PrintLighting.x + _PrintLighting.y, ndl);
    // Realtime cast shadows AND surface orientation contribute to the same colored shadow region.
    half visibility = band * mainLight.shadowAttenuation * saturate(mainLight.distanceAttenuation);
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(mainLight.layerMask, GetMeshRenderingLayer())) visibility = 0;
#endif
    float3 p = inputData.positionWS;
    // Broad pigment patches remain attached to the surface; not a screen-space noise filter.
    float patch = sin(p.x * 2.7 + sin(p.z * 3.1)) * sin(p.y * 3.8 + p.z * 1.9);
    half accent = smoothstep(0.1, 0.65, patch) * _PrintSurface.y;
    half3 ink = lerp(_PrintShadowTint.rgb, _PrintAccentTint.rgb, accent);
    half luminance = dot(albedo, half3(0.2126, 0.7152, 0.0722));
    half3 dark = lerp(albedo * ink, ink * max(luminance, 0.04h), _PrintSurface.x);
    half3 bright = albedo * _PrintLightTint.rgb;

    // Respect light intensity and time-of-day. Ambient floor is an artistic minimum, not fullbright.
    half mainEnergy = saturate(max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
    visibility *= mainEnergy;
    half ambient = saturate(dot(inputData.bakedGI, half3(0.2126, 0.7152, 0.0722)));
    half3 color = lerp(dark, bright, visibility);
    color *= max(_PrintLighting.z, saturate(ambient + mainEnergy));
    color *= lerp(0.6h, 1.0h, ao.indirectAmbientOcclusion);
    // Preserve main light hue without allowing a warm light to erase the shadow palette.
    color = lerp(color, color * mainLight.color / max(mainEnergy, 0.001h), visibility * 0.35h);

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

    float3 grainPosition = p * _PrintSurface.w;
    float footprint = max(length(ddx(grainPosition)), length(ddy(grainPosition)));
    float grainFade = 1 - smoothstep(0.35, 1.5, footprint);
    float grain = PrintHash(floor(grainPosition)) - 0.5;
    color *= 1 + grain * _PrintSurface.z * grainFade;
    color += surface.emission;
#if defined(_ALPHAPREMULTIPLY_ON)
    color *= surface.alpha;
#endif
    if (_PrintControls.x < 0.9999)
        color = lerp(UniversalFragmentPBR(inputData, surface).rgb, color, _PrintControls.x);
    return half4(max(color, 0), surface.alpha);
}
#endif
