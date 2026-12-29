#ifndef HEWAN_CARD_LIGHTING_INCLUDED
#define HEWAN_CARD_LIGHTING_INCLUDED

// The palette is the diffuse response. Re-lighting it with another hard
// toon threshold would draw a second terminator across the entire crown.
half3 CardLamp(Light lamp, InputData inputData, half3 dye)
{
    return _GameSoftIllustration > .5
        ? SoftExtraLight(lamp, inputData, dye)
        : PrintExtraLight(lamp, inputData, dye);
}

half3 CardLighting(Leaf i, half3 normalWS, Light sun)
{
    half3 extraSun = VillageSplitSun(sun.color);
    bool blossom = i.shape.y > 3.5;
    half3 base = blossom ? _BloomSun.rgb : _CardBase.rgb;
    half3 first = blossom ? _BloomMid.rgb : _CardShade1.rgb;
    half3 second = blossom ? _BloomShade.rgb : _CardShade2.rgb;
    half3 inner = blossom ? _BloomAOColor.rgb : _CardAOColor.rgb;
    // Widen both green-leaf ramps without changing blossom colours or cutout coverage.
    half feather = blossom ? 0.h : _CardSoftness;
    half exposed = saturate(i.uv.z);
    half blocked = smoothstep(.07h, .78h + .16h * feather, 1.h - exposed) * _CardAOAmount;
    half style = saturate(_PrintControls.x) * saturate(_CanopyGlobalLighting);
    bool soft = _GameSoftIllustration > .5;
    half threshold = soft ? _SoftLighting.x : _PrintLighting.x;
    half softness = soft ? _SoftLighting.y : _PrintLighting.y;
    half energy = saturate(max(sun.color.r, max(sun.color.g,sun.color.b)) * sun.distanceAttenuation);
    // Filtered sun on thin leaves. Baked visibility handles the interior
    // instead of adding SSAO at every intersection between two cards.
    half direct = dot(normalWS, sun.direction) - (.21h - .08h * feather) * (1.h - sun.shadowAttenuation);
    direct -= .48h * (threshold - .40h) * style;
    half spread = .58h * (softness - .1h) * style + .24h * feather;
    half middle = smoothstep(-.38h - spread, .28h + spread, direct);
    half lit = smoothstep(.10h - spread, .83h + spread, direct) * energy;
    half3 dye = lerp(lerp(second, first, middle), base, lit);
    dye = lerp(dye, inner, blocked);
    half leafVariation = 1.h + (.62h - .24h * feather) * _LeafVariation * (i.uv.w - .5h);

    half3 sky = max(SampleSH(normalWS), 0);
    half ambient = dot(sky, half3(.213h,.715h,.072h));
    half floorLight = soft ? _SoftLighting.w : _PrintLighting.z;
    half3 graded = soft ? SRGBToLinear(SoftDisplayColor(dye)) : PrintAlbedo(dye);
    half3 tint = soft ? SRGBToLinear(lerp(_SoftShadowTint.rgb, _SoftLightTint.rgb, lit))
                      : lerp(_PrintShadowTint.rgb, _PrintLightTint.rgb, lit);
    half3 color = lerp(dye, graded, style * (soft ? 1.h : .68h));
    color *= lerp(half3(1,1,1), tint, style * (.22h + .38h * lit));
    color *= max(floorLight, saturate(ambient + energy));
    color *= lerp(half3(1,1,1), sun.color / max(.001h, energy), lit * .22h);
    if (!soft)
    {
        float height = max(0., i.ws.y - _PrintEnvironmentHeight.x);
        half falloff = 1 - smoothstep(0., max(.1, _PrintEnvironmentHeight.y), height);
        half mask = lerp(1.h, falloff, saturate(_PrintEnvironmentHeight.w));
        half3 bounce = lerp(half3(1,1,1), _PrintGroundTint.rgb,
            _PrintGroundTint.a * falloff * (1.h - saturate(normalWS.y)));
        color += dye * sky * bounce * _PrintEnvironmentDiffuseTint.rgb *
            (_PrintEnvironment.x * style * mask * .38h * (1.h - .7h * lit));
    }
    half incidence = saturate(dot(normalWS, sun.direction)) * sun.shadowAttenuation
        * sun.distanceAttenuation * (1.h - blocked);
    // The painted foliage already includes sun-facing strokes.
    color = VillageDaylight(color * VillagePigment(), extraSun * .66h, incidence);
    color *= VillageArtGain(i.ws);
    color *= VillageVisibility(i.ws, normalWS, 1.h);
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = i.ws;
    inputData.normalWS = normalWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
    uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light lamp = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
        color += CardLamp(lamp, inputData, dye);
    }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light lamp = GetAdditionalLight(lightIndex, i.ws, half4(1,1,1,1));
        color += CardLamp(lamp, inputData, dye);
    LIGHT_LOOP_END
#endif
    // Keep the variation between painted cards out of the global colour quantization.
    return max(color, 0) * leafVariation;
}
#endif
