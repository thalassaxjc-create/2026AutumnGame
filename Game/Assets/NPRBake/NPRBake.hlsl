#ifndef NPR_BAKE_HELPERS_INCLUDED
#define NPR_BAKE_HELPERS_INCLUDED
// Shader Graph Custom Function: NPRBakeUV (Float precision), WorldPos = Absolute World.
void NPRBakeUV_float(float3 WorldPos, float4 MapRect, out float2 UV, out float Inside)
{
    float2 q = (WorldPos.xz - MapRect.xy) / max(MapRect.zw, float2(0.0001,0.0001));
    Inside = all(q >= 0.0) && all(q <= 1.0) ? 1.0 : 0.0;
    UV = saturate(q);
}
// Inputs: sampled RGB mask (linear), vertex AO OR Blender AO texture R, each in 0..1.
// Apply Visibility to diffuse sky light only. Pass 1 for ModelAO if unused.
// If using on upper surfaces, set GroundWeight to 0. Use global 1 only for ground materials.
void NPRBakeVisibility_float(float3 Mask, float Inside, float GroundWeight, float ModelAO, float Strength, out float Visibility)
{
    float valid = saturate(Inside * GroundWeight * Mask.b);
    float sky = lerp(1.0, saturate(Mask.r), valid);
    float contact = lerp(1.0, saturate(Mask.g), valid);
    float v = min(sky, min(contact,saturate(ModelAO)));
    Visibility = lerp(1.0, v, saturate(Strength));
}
#endif
