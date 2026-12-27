#ifndef VILLAGE_ATMOSPHERE_INCLUDED
#define VILLAGE_ATMOSPHERE_INCLUDED

float4 _VillagePigment; // alpha is zero outside a live session
float4 _VillageAir;     // exterior, low mist, game hours since dawn, night
float4 _VillageZenith, _VillageHorizon, _VillageOrb;
float4 _VillageWeather; // haze multiplier, cloud-shadow multiplier, clear daylight, unused
float4 _VillageSunContrast; // fraction of sun energy above the authored palette, shade depth, rose tint

float ClearDay()
{
    return _VillageWeather.z;
}

half3 VillagePigment()
{
    return lerp(half3(1, 1, 1), _VillagePigment.rgb, _VillagePigment.a);
}

// Keep the original light for the ink bands. Only direct sun can push paint into HDR.
half3 VillageSplitSun(inout half3 sunlight)
{
    half3 extra = sunlight * _VillageSunContrast.x;
    sunlight -= extra;
    return extra;
}

half3 VillageDaylight(half3 paint, half3 extraSun, half incidence)
{
    half exposed = smoothstep(.05h, .78h, incidence);
    half pale = smoothstep(.08h, .55h, dot(paint, half3(.2126h, .7152h, .0722h)));
    half shade = _VillageSunContrast.y * (1.h - smoothstep(.0h, .48h, incidence));
    half3 fill = 1.h - shade * half3(1.h, .93h, .52h);
    half3 lit = paint * (fill + extraSun * (exposed * lerp(.18h, 1.12h, pale)));
    half rose = saturate(_VillageSunContrast.z) * exposed * pale;
    return lit * (1.h + rose * half3(.13h, -.22h, .38h));
}

// Broad, irregular bands fixed in world space. Clock-based drift freezes with the game.
float VillageCloud(float2 p)
{
    float2 waves = sin(p + 0.65 * sin(p.yx * float2(1.37, 1.71)));
    return 0.5 + dot(waves, float2(0.23, 0.16)) + 0.11 * sin(p.x * 2.3 + p.y * 1.6);
}

half3 VillageAir(half3 color, float3 world)
{
    if (_VillageAir.x < 0.5)
    {
        // The two cutaway rooms look down through the exterior garden.
        half veil=smoothstep(26.,48.,length(world.xz))*_VillagePigment.a;
        half edge=smoothstep(31.,72.,length(world.xz))*_VillagePigment.a;
        half3 haze=lerp(_VillageZenith.rgb,_VillageHorizon.rgb,.45);
        return lerp(color,haze*half3(.52,.669,.717),saturate((.359*veil+.492*edge) * _VillageWeather.x));
    }
    float depth = max(0, -TransformWorldToView(world).z);
    float mist = _VillageAir.y;
    float wind = _VillageAir.z * 3.1;
    float night = _VillageAir.w;
    // Project slow clouds across roofs and paving. Keep the silhouette of the real cast shadows.
    float2 projected = world.xz - _VillageOrb.xz * world.y / max(0.25, _VillageOrb.y);
    float cloud = VillageCloud(projected * float2(0.13, 0.22) + float2(wind, wind * 0.31));
    float clearDay = ClearDay();
    color *= 1 - smoothstep(0.52, 0.78, cloud) * lerp(0.12, 0.074, clearDay) * (1 - night) * _VillageWeather.y;

    // The follow target is about 29 m from the lens. Reserve the stronger wash for the far bank.
    float veil = smoothstep(31, 62, depth) * (0.39 + 0.33 * mist - 0.084 * clearDay);
    float reeds = VillageCloud(world.xz * float2(0.24, 0.67) + float2(-wind * 1.25, wind * 0.4));
    float low = (1 - smoothstep(0.2, 6.5, world.y)) * smoothstep(20, 46, depth);
    float ribbon = smoothstep(0.28, 0.76, reeds);
    float fog = veil + low * mist * (0.09 + 0.28 * ribbon);
    half3 haze = lerp(_VillageHorizon.rgb, _VillageZenith.rgb, 0.20 + 0.28 * night);
    // Each farther ridge loses contrast before it loses its silhouette.
    float farRidge = smoothstep(43.,94.,depth);
    half3 mineral = lerp(haze, _VillageZenith.rgb * half3(.61,.81,.85), .48);
    haze = lerp(haze, mineral, farRidge*(1.-night*.52));
    return lerp(color, haze, saturate((fog+.225*farRidge) * _VillageWeather.x));
}
#endif
