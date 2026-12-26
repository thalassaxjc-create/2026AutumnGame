#ifndef GAME_COURTYARD_PAINT_INCLUDED
#define GAME_COURTYARD_PAINT_INCLUDED
half CourtyardHash(float2 p)
{
    float3 xyz=frac(p.xyx*float3(.1031,.1030,.0973));
    xyz+=dot(xyz,xyz.yzx+33.33);
    return frac((xyz.x+xyz.y)*xyz.z);
}
half CourtyardGrain(float2 p)
{
    float2 a=floor(p),f=frac(p);
    f=f*f*(3.0-2.0*f);
    return lerp(lerp(CourtyardHash(a),CourtyardHash(a+float2(1,0)),f.x),
                lerp(CourtyardHash(a+float2(0,1)),CourtyardHash(a+1),f.x),f.y);
}

// The mesh already colours each slab separately. Bring the recessed mortar
// and bevels closer to the caps, retaining a little of each stone's own hue.
half3 CourtyardLimestone(half3 basePaint)
{
    return lerp(half3(.69h, .63h, .51h), basePaint, .36h);
}

half3 CourtyardPaint(half3 basePaint, float3 world, half up, half mossMask)
{
    // Keep weathering on the retaining walls. The paving reads as flat washes.
    if (up > .1h)
        return CourtyardLimestone(basePaint);

    float2 stone=world.xz+float2(.46,.87)*world.y;
    half veins=CourtyardGrain(stone*3.75);
    half grain=CourtyardGrain(stone*19);
    half patina=.942h+veins*.079h+grain*.055h;
    half3 paint=basePaint*patina;
    half moss=saturate((1-mossMask)*1.6h+veins*.67h+grain*.29h-.93h);
    paint=lerp(paint,paint*half3(.56h,.79h,.39h),moss*.9h);
    return paint;
}
#endif
