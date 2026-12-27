#ifndef HEWAN_FAR_TREE_TONE_INCLUDED
#define HEWAN_FAR_TREE_TONE_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// The same signed value is baked into every bough, leaf and trunk of a tree.
// Unmarked meshes use the default vertex alpha (1) and keep their original paint.
float FarTreeTone(float tag)
{
    return tag > .998 || tag < .002 ? 0. : (tag * 255. - 127.) / 126.;
}

half3 GradeFarTree(half3 paint, float tone)
{
    // One exposure and one hue rotation after brushwork, before aerial perspective.
    // Brighter greens lean towards yellow, deeper ones towards cooler greens.
    const float exposureStops = .48;
    const float hueDegrees = 6.;
    half3 result = paint;
    UNITY_BRANCH if (abs(tone) >= .001)
    {
        float3 hsv = RgbToHsv(max(paint, 0.));
        hsv.x = frac(hsv.x - tone * (hueDegrees / 360.));
        hsv.z *= exp2(tone * exposureStops);
        result = HsvToRgb(hsv);
    }
    return result;
}

#endif
