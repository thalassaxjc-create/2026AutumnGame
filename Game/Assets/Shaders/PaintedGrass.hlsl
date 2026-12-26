#ifndef CWX_PAINTED_GRASS_INCLUDED
#define CWX_PAINTED_GRASS_INCLUDED
#include "Assets/Shaders/PaintedMeadow.hlsl"

// Use the crown's rounded brush, with a low, shared root and two
// overlapping rows. RGB encodes the local brush tone, seed and height.
half4 PaintedGrass(float2 p, float seed)
{
    if (seed < .5) p.x = 1 - p.x;
    float d = frac(seed * 8.13) - .5;
    float a = CanopyStroke(p, float2(.45,-.18), float2(.48 + .25*d,.87 + .19*d), .067);
    float b = CanopyStroke(p, float2(.41,-.09), float2(.19,.71 - .32*d), .069);
    float c = CanopyStroke(p, float2(.56,-.08), float2(.82,.73 + .28*d), .075);
    float e = CanopyStroke(p, float2(.37,-.11), float2(.04,.36 + .24*d), .075);
    float f = CanopyStroke(p, float2(.63,-.12), float2(.96,.39 - .23*d), .068);
    float g = CanopyStroke(p, float2(.51,-.09), float2(.55 - .32*d,.55 - .20*d), .086);
    float mask = max(max(a,b), max(max(c,e), max(f,g)));
    float brush = g > 0 ? .26 : (max(e,f) > 0 ? .41 : (a > 0 ? .81 : .61));
    return half4(brush, seed, p.y, saturate(.5 + 3 * mask));
}

// A twig with paired leaflets and a loose terminal bud. Fold only the
// lateral coordinate so the two sides can grow at different heights.
half4 MeadowSprig(float2 p, float seed)
{
    float bend = (seed - .5) * .47;
    float x = p.x - .5 - bend * p.y * p.y;
    float jitter = frac(seed * 6.39 + (x < 0 ? .37 : 0));
    float2 q = float2(abs(x) * (1.03 + .36 * jitter), p.y + .13 * (jitter - .5));
    float stem = min(.88 - p.y, .018 - abs(x));
    float a = CanopyStroke(q,float2(-.025,.035),float2(.42,.32),.089);
    float b = CanopyStroke(q,float2(-.025,.24),float2(.39,.47 + .13 * jitter),.089);
    float c = CanopyStroke(q,float2(-.02,.44),float2(.33,.75 - .12 * jitter),.076);
    float d = CanopyStroke(q,float2(-.02,.63),float2(.22,.84),.055);
    if (jitter < .21) b = -1;
    if (jitter > .77) d = -1;
    float tip = CanopyStroke(float2(x,p.y),float2(0,.73),float2(.042,.98),.063);
    float edge = max(max(a,b),max(max(c,d),tip));
    return half4((.27 + .47 * jitter),seed,p.y,saturate(.5 + max(3*edge, 36*stem)));
}

// Three little stems per spray. Purple spires have short staggered pairs
// of florets, the cream and pink flowers open into a single round head.
half4 MeadowFlowers(float2 p, float seed)
{
    float col = min(floor(p.x * 3),2.);
    float s = frac(seed * 7.2 + col * .61);
    float h = (.49 + .37*s) * (col == 1 ? 1. : .89);
    float2 q = float2((p.x * 3 - col - .5) * .59,p.y / h);
    q.x -= (col - 1) * .126 * (q.y*q.y - 1.) + .19 * (s - .5);
    float stem = min(1.-q.y,.015-abs(q.x));
    float side = q.x < 0 ? -1. : 1.;
    float2 leaf = float2(abs(q.x), q.y + .07*side);
    float blades = CanopyStroke(leaf,float2(0,.21),float2(.18,.58),.045);
    float2 bud = q - float2(0,1);
    float petal;
    if (seed < .36)
    {
        float row = clamp(floor((1.12-leaf.y)*8.),0.,3.);
        float2 lobe = leaf - float2(.044+.007*row,1.06-row*.125);
        lobe.y -= .55 * lobe.x;
        petal = 1 - dot(lobe*float2(17,12),lobe*float2(17,12));
    }
    else
    {
        float2 v = abs(bud) - float2(.048,.046);
        petal = 1 - dot(v*float2(14,13),v*float2(14,13));
    }
    if (col == 0 && s < .41) return 0;
    float edge = max(36*stem,3*max(blades,petal));
    half head = petal > -.04 ? (dot(bud,bud)<.0015 && seed>=.36 ? 1. : .8) : 0;
    return half4(head,s,p.y,saturate(.5+edge));
}

half3 MeadowPigment(half4 ink, float2 shape, float3 ws, half tone)
{
    half3 bed = MeadowWash(ws);
    half h = ink.b;
    bool shrub = shape.x < -1.5 && shape.x > -2.5;
    // Grass and sprigs rise out of the same world-space paint as the soil.
    // Let the brush shapes carry a clean value change instead of a hard
    // lighting band on the two sides of every crossed plane.
    half value = saturate(.62h * tone + .38h * ink.r + .10h * (h - .5h));
    half3 leaf = lerp(_GrassRoot.rgb, _GrassTip.rgb, smoothstep(.235h, .805h, value));
    half blend = smoothstep(.08h, .72h, h) * (shrub ? 1.h : .93h);
    half3 color = lerp(bed, leaf, blend * _GrassContrast);
    if (shape.x < -2.5 && ink.r > .65h)
    {
        half3 bloom = shape.y < .36 ? half3(.625,.396,.927) :
                     (shape.y < .54 ? half3(.99,.34,.39) : half3(1,.965,.754));
        if (ink.r > .9h) bloom = half3(1,.625,.085);
        color = bloom * (.88h + .24h * ink.g);
    }
    return color;
}
#endif
