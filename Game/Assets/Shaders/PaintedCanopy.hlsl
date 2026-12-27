#ifndef CWX_PAINTED_CANOPY_INCLUDED
#define CWX_PAINTED_CANOPY_INCLUDED

// A tapered stroke running from the base of the spray to a rounded tip.
// Signed coverage is shared by the colour, depth, normals and shadow passes.
float CanopyStroke(float2 p, float2 root, float2 tip, float width)
{
    float2 axis = tip - root;
    float2 q = p - root;
    float t = dot(q, axis) / dot(axis, axis);
    float x = dot(q, float2(-axis.y, axis.x)) * rsqrt(dot(axis, axis));
    float profile = 4 * t * (1 - t);
    x += .18 * width * profile;
    return min(profile, profile * (.63 + .55 * t) - x * x / (width * width));
}

half4 CanopySpray(float2 p, float seed)
{
    if (seed < .5) p.x = 1 - p.x;
    float d = frac(seed * 5.79) - .5;
    float a = CanopyStroke(p, float2(.48,.33), float2(.53 + .19*d,.96), .094);
    float b = CanopyStroke(p, float2(.42,.34), float2(.17,.84 + .17*d), .083);
    float c = CanopyStroke(p, float2(.56,.31), float2(.85,.76 - .21*d), .079);
    float e = CanopyStroke(p, float2(.39,.21), float2(.054,.52 + .17*d), .090);
    float f = CanopyStroke(p, float2(.61,.14), float2(.956,.43 - .13*d), .075);
    float mask = max(a, max(max(b,c), max(e,f)));
    float brush = max(b,f) > 0 ? .76 : (max(c,e) > 0 ? .24 : .5);
    return half4(brush, seed, p.y, saturate(.5 + 3 * mask));
}

float CanopyHash(float2 p)
{
    float3 v = frac(p.xyx * float3(.1031,.1030,.0973));
    v += dot(v, v.yzx + 33.33);
    return frac((v.x + v.y) * v.z);
}

// Anchor the wash to the geometry before wind, so the marks never swim.
float CanopyWash(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(CanopyHash(i), CanopyHash(i + float2(1,0)), f.x),
                lerp(CanopyHash(i + float2(0,1)), CanopyHash(i + 1), f.x), f.y);
}

// Broken dabs at the edge of the light mass. Jitter the centre and brush
// direction per cell, then fade the mark before it becomes a single pixel.
float CanopyDab(float2 p, float footprint)
{
    float id = CanopyHash(floor(p));
    float2 q = frac(p) - .5 - .24 * (frac(id * float2(13.1,37.7)) - .5);
    float2 axis = normalize(float2(.85, 2.4 * frac(id * 9.3) - 1.2));
    float2 brush = float2(dot(q, axis), dot(q, float2(-axis.y, axis.x)));
    brush *= float2(2.55, 5.1);
    float mask = 1 - smoothstep(.52, 1., dot(brush,brush));
    return (id < .5 ? -1 : 1) * mask * (1 - smoothstep(.32, .86, footprint));
}

half3 CanopyPigment(half3 rgb, half variance, half hue, half chroma, half value)
{
    half luma = dot(rgb, half3(.213h,.715h,.072h));
    half3 turn = cross(half3(.57735h,.57735h,.57735h), rgb);
    rgb += variance * (turn * (.46h * hue) + (rgb - luma) * chroma);
    return rgb * value;
}

half2 CanopyBands(half light)
{
    return half2(smoothstep(.16h, .26h, light), smoothstep(.48h, .575h, light));
}

half3 CanopyPalette(half3 shade, half3 mid, half3 lit, half2 bands)
{
    return lerp(lerp(shade, mid, bands.x), lit, bands.y);
}

float4 _VillageLeafLight; // transmission, cool shade, reflected fill, unused

// Paired tapered strokes follow the same pre-wind projection as the ink.
// Fade the shape before the two leaves shrink to a noisy single pixel.
half CanopyLeafPair(float2 p)
{
    float footprint = max(fwidth(p.x), fwidth(p.y));
    float seed = CanopyHash(floor(p));
    float2 q = frac(p) - .5;
    float2 axis = normalize(float2(1., 2.6 * seed - 1.3));
    q = float2(dot(q, axis), dot(q, float2(-axis.y, axis.x)));
    float a = CanopyStroke(q, float2(-.18,-.05), float2(.39,.14), .135);
    float b = CanopyStroke(q, float2(-.18,-.05), float2(-.32,.34), .105);
    float aa = clamp(footprint * 3., .05, .6);
    half pair = smoothstep(-aa,aa,a) - .72h * smoothstep(-aa,aa,b);
    return pair * (frac(seed * 7.3) < .5 ? -1.h : 1.h) * (1.h - smoothstep(.12,.36,footprint));
}

// Reuse the transferred normals and the painter's brush marks. Only the thin
// sprays wrap light around the terminator. A solid crown cannot glow through itself.
half3 GreenLeafLight(half3 paint, half3 n, Light sun, half height, half stroke, half tip, half freshness)
{
    half ndl = dot(n, sun.direction);
    half visible = saturate(sun.shadowAttenuation * sun.distanceAttenuation);
    half sunlit = saturate(Max3(sun.color.r, sun.color.g, sun.color.b));
    half mass = ndl + .19h * (height - .65h) + stroke;
    half light = smoothstep(.04h, .78h, mass) * visible;
    half gold = smoothstep(.69h, 1.02h, mass) * visible;
    // The paint already carries the cast shadow. Keep its green value in the shade.
    half3 cool = lerp(half3(.46h,1.h,.60h), half3(.36h,.88h,.56h), light);
    // Soften the blue-green shade and midtones before the sunlit tips turn gold.
    cool += lerp(half3(.29h,.24h,.095h), half3(.14h,.105h,.145h), light) * freshness;
    half3 tint = lerp(cool, half3(.75h,1.01h,.64h), gold);
    half3 color = paint * lerp(1.h, tint, _VillageLeafLight.y * sunlit);

    // Diffuse fill follows the village's sky and ground colours, even in cast shadow.
    // Modulate the original paint so the darker interior keeps its brush detail.
    half up = saturate(.5h + .5h * n.y);
    half3 bounce = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, up);
    half shade = 1.h - smoothstep(.02h, .84h, light);
    half relief = saturate(.78h + .34h * stroke + .18h * tip);
    color += min(paint, .32h) * bounce * half3(.85h, 1.85h, .88h)
           * (shade * relief * _VillageLeafLight.z);

    half tips = tip * smoothstep(-.26h, .42h, ndl) * visible;
    half flecks = smoothstep(.02h, .24h, stroke) * gold;
    half scatter = .54h * tips + .10h * gold + .85h * flecks;
    return color + half3(.75h,1.h,.105h) * sun.color * (_VillageLeafLight.x * scatter * .45h);
}

half3 PaintCanopy(half4 brush, float2 shape, float2 paper, half dye, half3 n, Light sun,
                  bool tree, out half3 albedo, out half3 strokeTint, out half lightStroke, out half edgeStroke)
{
    strokeTint = 1.h;
    lightStroke = 0.h;
    edgeStroke = 0.h;
    if (shape.y < -2.5)
    {
        // Short woody shoots share the crown mesh, but keep a wood pigment.
        albedo = half3(.15h,.082h,.032h);
        half facing = saturate(.45h + .55h * dot(n, sun.direction)) * sun.shadowAttenuation;
        half3 wood = lerp(half3(.052h,.029h,.016h), half3(.19h,.105h,.039h), facing);
        return wood * VillagePigment() * (1 - .67h * _VillageAir.w);
    }
    bool blossom = abs(shape.y) > 1.5;
    bool spray = shape.y > 0;
    half detail = 1 - .7 * smoothstep(.27,.64,max(fwidth(paper.x), fwidth(paper.y)) * 7.);
    float wash = CanopyWash(paper * 3.1) - .5;
    float marks = CanopyWash(paper * float2(11.,9.)) - .5;
    float2 grain = float2(paper.x + .26 * paper.y, paper.y - .47 * paper.x) * float2(8.3, 7.1);
    float dab = CanopyDab(grain + .38 * wash, max(fwidth(grain.x), fwidth(grain.y)));
    half accent = spray ? (brush.g - .5) * .36 + (brush.r - .5) * .44 + (brush.b - .5) * .1 : 0;
    half form = dot(n, sun.direction) * .67 + .14 * n.x + (shape.x - .5) * .26 - .06;
    half strokes = (wash * .18 + detail * (marks * .26 + .105 * dab + accent)) * _LeafBrush;
    // A broader layer of leaves breaks up the solid core at game-camera distance.
    half leaf = CanopyLeafPair(.29 * grain + .15 * wash);
    lightStroke = .78h * strokes + (.29h * wash + .27h * leaf) * _LeafBrush;
    half2 formBands = CanopyBands(form);
    half3 shade = blossom ? _BloomShade.rgb : _LeafShade.rgb;
    half3 mid = blossom ? _BloomMid.rgb : _LeafMid.rgb;
    half3 lit = blossom ? _BloomSun.rgb : _LeafSun.rgb;
    // A restrained sky fill keeps the underside of neighbouring crowns distinct.
    half fill = .52h * shape.x + .31h * n.y + .15h;
    half3 washedShade = lerp(shade, mid, .28h * saturate(fill + .14h * wash));
    half3 rgb = CanopyPalette(washedShade, mid, lit, CanopyBands(form + strokes));
    // Shift hue mostly between clusters. A smaller local variation breaks
    // up flat areas without giving individual leaves unrelated colours.
    half variance = _LeafVariation * (blossom ? .55h : 1.h);
    half hue = (dye - .5h) * 1.8h + .52h * wash + .31h * accent;
    half chroma = .65h * wash + .32h * marks + .47h * accent;
    half value = 1 + .26 * (dye - .5) + _LeafBrush * (.15 * wash + detail * (.10 * marks + .09 * dab + .47 * accent));
    rgb = CanopyPigment(rgb, variance, hue, chroma, value);
    // Global palette quantization and shadowing only see a clean height gradient.
    albedo = lerp(mid, lit, .18h + .52h * smoothstep(.08h, .94h, shape.x));
    half back = saturate(-dot(n, sun.direction)) * shape.x;
    half3 transmission = _Backlight.rgb * _BackAmount * back * .24h * (1 - _VillageAir.w);
    // River shrubs still pass through SceneStyleLight as unlit dye.
    if (!tree) return max(rgb + transmission, 0);
    // Follow clusters and tapered leaf pairs, leaving fine dabs out of the boundary.
    edgeStroke = (.35h * wash + .135h * leaf + detail * (.12h * marks + .32h * accent)) * _LeafEdgeBrush;
    // Compare the same form with and without paint. Neither sample contains
    // cast shadows, AO or scene grading, so none can get baked into the strokes.
    half3 plainShade = lerp(shade, mid, .28h * saturate(fill));
    half3 plain = CanopyPalette(plainShade, mid, lit, formBands);
    // Limit amplification when the artist picks a very dark shadow colour.
    strokeTint = clamp(1.h + (rgb - plain) / max(plain, .018h), .25h, 2.5h);

    // Cast shadows dim the whole form without moving the brush across a colour threshold.
    half shadeFactor = lerp(.84h, 1.h, sun.shadowAttenuation);
    half3 key = lerp(half3(1,1,1), sun.color * .8h, .28h + .28h * formBands.y);
    return (plain * shadeFactor + transmission) * key * VillagePigment() * (1 - .48h * _VillageAir.w);
}
#endif
