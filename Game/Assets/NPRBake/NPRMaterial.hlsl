#ifndef GUILIAN_NPR_MATERIAL_INCLUDED
#define GUILIAN_NPR_MATERIAL_INCLUDED
#include "Assets/NPRBake/NPRBake.hlsl"

TEXTURE2D(_NPRWorldMask);
SAMPLER(sampler_NPRWorldMask);

// Vertex colour paint is sRGB. Visibility is raw linear data, even if stored in RGB.
half4 NPRReadPaint(half4 raw)
{
    half4 result = raw;
#if defined(_NPR_VERTEX_AO)
    half ao = _NPRVertexChannel < .5h ? raw.r :
             (_NPRVertexChannel < 1.5h ? raw.g : (_NPRVertexChannel < 2.5h ? raw.b : raw.a));
    result.a = lerp(1.h, saturate(ao), _NPRVertexStrength);
#endif
#if defined(_PRINT_VERTEX_COLOR) && !defined(UNITY_COLORSPACE_GAMMA)
    result.rgb = SRGBToLinear(raw.rgb);
#endif
    return result;
}

// Only the ground material opts into this projection. Leave the courtyard atlas untouched.
// RGB is a linear colour at unit luminance. Alpha is the tint weight for the daylight pass.
half4 NPRApplyGround(inout InputData data, inout SurfaceData surface, half3 shadowTint)
{
    UNITY_BRANCH if (_NPRMapRect.z > 0 && _NPRMapRect.w > 0)
    {
        float2 uv;
        float inside;
        NPRBakeUV_float(GetAbsolutePositionWS(data.positionWS), _NPRMapRect, uv, inside);
        half3 mask = SAMPLE_TEXTURE2D(_NPRWorldMask, sampler_NPRWorldMask, uv).rgb;
        half valid = saturate(inside * mask.b);
        half sky = (1.h - mask.r) * valid * _NPRSkyStrength;
        half contact = (1.h - mask.g) * valid * _NPRContactStrength;
        data.bakedGI *= 1.h - sky;
        surface.occlusion = min(surface.occlusion, 1.h - contact);

        // Keep the open road neutral and use the stronger of the two occluders at a wall.
        half weight = max(0.55h * smoothstep(0.15h, 0.9h, sky), contact);
        // Restrict colour to deep contacts without changing either visibility term.
        half coverage = max(1.h - mask.g, 0.55h * (1.h - mask.r));
        weight *= smoothstep(1.h - _NPRTintRange, 1.h, coverage);
        half3 hue = lerp(shadowTint, _NPRContactTint.rgb, contact);
        // A neutral bias makes even a black colour swatch safe to normalise.
        hue = (hue + 0.02h) / (Luminance(hue) + 0.02h);
        return half4(hue, saturate(weight * _NPRTintStrength));
    }
    return 0;
}
#endif
