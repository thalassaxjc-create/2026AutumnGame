#ifndef HUI_WINDOWS_INCLUDED
#define HUI_WINDOWS_INCLUDED

// Both pane groups use the original River Trades colour. Only the magnitude of
// centre.w controls brightness. Shape is outward XZ and half width/height.
float4 _HuiWindowCentres[8];
float4 _HuiWindowShapes[8];
float _HuiWindowCount, _HuiWindowPaper;

half3 HuiWindowLight(half3 color, float3 ws, half3 normalWS, bool paper)
{
    // Match the village lamps from 17:15 to 18:45, independent of the camera and frame time.
    UNITY_BRANCH if (_HuiWindowCount < .5 || _VillageAir.z <= 11.25 || _VillageAir.x < .5) return color;
    // The village panes already have their original emission. Only light their surroundings.
    if (paper && _HuiWindowPaper == 1.) return color;
    half dusk = smoothstep(11.25, 12.75, _VillageAir.z);
    const half3 tint = half3(1.06h, .162h, .024h);

    half3 spill = 0.h;
    half3 emission = 0.h;
    UNITY_LOOP for (int i = 0; i < (int)_HuiWindowCount; ++i)
    {
        float4 centre = _HuiWindowCentres[i];
        float4 shape = _HuiWindowShapes[i];
        float3 delta = ws - centre.xyz;
        float depth = dot(delta.xz, shape.xy);
        float2 pane = abs(float2(dot(delta.xz, float2(-shape.y, shape.x)), delta.y));
        float2 edge = max(pane - shape.zw, 0.);
        half power = abs(centre.w);

        // Let light fall a little farther down the plaster, skimming the sill and doorstep.
        // Stop it just behind the wall so it cannot shine through the back of the house.
        float3 d = float3(edge.x * 1.27, edge.y * (delta.y < 0. ? .64 : 1.45), depth * .73);
        half falloff = saturate(1. - dot(d,d)) * smoothstep(-.35, -.06, depth);
        half facing = saturate(.60h + .30h * dot(normalWS.xz, shape.xy) + .35h * normalWS.y);
        spill += tint * (power * falloff * falloff * facing);

        // Keep the lattice dark. The atlas and front plane must both match at the courtyard.
        if (paper && abs(depth) < .006 && all(pane <= shape.zw + .002))
        {
            float2 uv = pane / max(shape.zw, .001);
            half core = saturate(1. - .54 * dot(uv, uv));
            emission = tint * power * (.72h + .28h * core);
        }
    }
    return color + dusk * (emission + spill * (.045h + .28h * min(color, .25h)));
}

#endif
