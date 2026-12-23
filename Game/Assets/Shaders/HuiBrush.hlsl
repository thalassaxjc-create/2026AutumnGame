#ifndef HUI_BRUSH_INCLUDED
#define HUI_BRUSH_INCLUDED
// Deposit pigment in irregular, broken strokes. Coordinates are bound to the
// cloth or masonry. No random frame seed, screen noise or camera-locked pattern.
float HuiHash(float2 p)
{
    float3 a = frac(p.xyx * float3(.1031,.1030,.0973));
    a += dot(a, a.yzx + 33.33);
    return frac((a.x + a.y)*a.z);
}
float HuiWash(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3.-2.*f);
    return lerp(lerp(HuiHash(cell), HuiHash(cell+float2(1,0)), f.x),
                lerp(HuiHash(cell+float2(0,1)), HuiHash(cell+1.), f.x), f.y);
}
half HuiTooth(float2 p)
{
    float2 w=float2(p.x+.21*p.y,p.y-.21*p.x);
    float wash=HuiWash(w*float2(5.4,7.6))-.5;
    float2 fiber=w*float2(21,93)+wash*float2(1.3,3.8);
    float fade=1.-smoothstep(.46,1.35,max(fwidth(fiber.x),fwidth(fiber.y)));
    return .69*wash+.31*fade*(HuiWash(fiber)-.5);
}
#endif
