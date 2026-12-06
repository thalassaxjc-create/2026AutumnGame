// Keep baked albedo consistent with the optional Riverside vertex palette.
#ifndef GAME_PRINT_META_INCLUDED
#define GAME_PRINT_META_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"

Varyings PrintVertexMeta(Attributes input
#if defined(_PRINT_VERTEX_COLOR)
    , half4 vertexColor : COLOR, out half3 paint : COLOR
#endif
)
{
#if defined(_PRINT_VERTEX_COLOR)
    paint = vertexColor.rgb;
#ifndef UNITY_COLORSPACE_GAMMA
    paint = SRGBToLinear(paint);
#endif
#endif
    return UniversalVertexMeta(input);
}

half4 PrintFragmentMeta(Varyings input
#if defined(_PRINT_VERTEX_COLOR)
    , half3 paint : COLOR
#endif
) : SV_Target
{
#if defined(_PRINT_VERTEX_COLOR)
    SurfaceData surface;
    InitializeStandardLitSurfaceData(input.uv, surface);
    surface.albedo *= paint;
    BRDFData brdf;
    InitializeBRDFData(surface.albedo, surface.metallic, surface.specular, surface.smoothness, surface.alpha, brdf);
    MetaInput meta;
    meta.Albedo = brdf.diffuse + brdf.specular * brdf.roughness * 0.5;
    meta.Emission = surface.emission;
    return UniversalFragmentMeta(input, meta);
#else
    return UniversalFragmentMetaLit(input);
#endif
}
#endif
