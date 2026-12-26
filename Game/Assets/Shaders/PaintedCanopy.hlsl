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

half3 PaintCanopy(half4 brush, float2 shape, float2 paper, half dye, half3 n, Light sun, bool tree)
{
    if (shape.y < -2.5)
    {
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
    half light = dot(n, sun.direction) * .67 + .14 * n.x + (shape.x - .5) * .26 - .06;
    if (tree) light -= (1 - sun.shadowAttenuation) * .24;
    light += (wash * .18 + detail * (marks * .26 + .105 * dab + accent)) * _LeafBrush;
    half lo = smoothstep(.16h, .26h, light);
    half hi = smoothstep(.48h, .575h, light);
    half3 shade = blossom ? _BloomShade.rgb : _LeafShade.rgb;
    half3 mid = blossom ? _BloomMid.rgb : _LeafMid.rgb;
    half3 lit = blossom ? _BloomSun.rgb : _LeafSun.rgb;
    // A restrained sky fill keeps the underside of neighbouring crowns distinct.
    half fill = saturate(.52h * shape.x + .31h * n.y + .15h + .14h * wash);
    shade = lerp(shade, mid, .28h * fill);
    half3 rgb = lerp(lerp(shade, mid, lo), lit, hi);
    // Shift hue mostly between clusters. A smaller local variation breaks
    // up flat areas without giving individual leaves unrelated colours.
    half variance = _LeafVariation * (blossom ? .55h : 1.h);
    half hue = (dye - .5h) * 1.8h + .52h * wash + .31h * accent;
    half chroma = .65h * wash + .32h * marks + .47h * accent;
    half luma = dot(rgb, half3(.213h,.715h,.072h));
    half3 turn = cross(half3(.57735h,.57735h,.57735h), rgb);
    rgb += variance * (turn * (.46h * hue) + (rgb - luma) * chroma);
    rgb *= 1 + .26 * (dye - .5) + _LeafBrush * (.15 * wash + detail * (.10 * marks + .09 * dab + .47 * accent));
    half back = saturate(-dot(n, sun.direction)) * shape.x;
    rgb += _Backlight.rgb * _BackAmount * back * .24h * (1 - _VillageAir.w);
    // River shrubs still pass through SceneStyleLight as unlit dye.
    if (!tree) return max(rgb, 0);
    // Keep the palette in daylight and follow the village wash at dusk.
    half3 key = lerp(half3(1,1,1), sun.color * .8h, .28h + .28h * hi);
    return max(rgb, 0) * key * VillagePigment() * (1 - .48h * _VillageAir.w);
}
#endif
