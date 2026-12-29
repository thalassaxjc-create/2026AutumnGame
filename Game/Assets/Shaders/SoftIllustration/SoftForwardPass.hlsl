#ifndef GAME_SOFT_FORWARD_INCLUDED
#define GAME_SOFT_FORWARD_INCLUDED
// Reuse URP's vertex path, normal mapping, lightmaps, LOD cross-fade and decal helpers.
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "SoftLighting.hlsl"
#include "Assets/Shaders/HuiStreet.hlsl"
#include "Assets/NPRBake/NPRMaterial.hlsl"

Varyings PrintPassVertex(Attributes input
#if defined(_TRADE_MODEL_AO)
    , out float2 modelUV : TEXCOORD4
#endif
#if defined(_PRINT_VERTEX_COLOR) || defined(_NPR_VERTEX_AO)
    , half4 vertexColor : COLOR, out half4 paint : COLOR
#endif
)
{
#if defined(_PRINT_VERTEX_COLOR) || defined(_NPR_VERTEX_AO)
    paint = NPRReadPaint(vertexColor);
#endif
#if defined(_TRADE_MODEL_AO)
    modelUV = input.staticLightmapUV;
#endif
    if (_HuiKind >= 6. && _HuiKind <= 9.)
        input.positionOS.xyz += GroveWind(input.positionOS.xyz, input.texcoord.y);
    return LitPassVertex(input);
}

void PrintPassFragment(Varyings input, out half4 outColor : SV_Target0
#if defined(_TRADE_MODEL_AO)
    , float2 modelUV : TEXCOORD4
#endif
#if defined(_PRINT_VERTEX_COLOR) || defined(_NPR_VERTEX_AO)
    , half4 paint : COLOR
#endif
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(_PARALLAXMAP)
#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS = input.viewDirTS;
#else
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, viewDirWS);
#endif
    ApplyPerPixelDisplacement(viewDirTS, input.uv);
#endif
    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);
    // Fade in display space so dark roof/wood textures do not wash out to chalk white.
    surfaceData.albedo = SRGBToLinear(lerp(LinearToSRGB(_BaseColor.rgb),
        LinearToSRGB(max(surfaceData.albedo, 0)), _SoftPalette.z));
#if defined(_PRINT_VERTEX_COLOR)
    ApplyModelPaint(surfaceData, paint.rgb, input.positionWS, input.normalWS.y);
#endif
    surfaceData.normalTS = normalize(lerp(half3(0, 0, 1), surfaceData.normalTS,
        _SoftDetail.x));
#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif
    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif
    InitializeBakedGIData(input, inputData);
#if defined(_NPR_VERTEX_AO)
    surfaceData.occlusion = min(surfaceData.occlusion, paint.a);
#endif
    half4 groundTint = NPRApplyGround(inputData, surfaceData, SRGBToLinear(_SoftShadowTint.rgb));
    surfaceData.albedo = HuiStreetAlbedo(surfaceData.albedo, inputData.positionWS, inputData.normalWS, input.uv);
    half4 color = SoftFragment(inputData, surfaceData, MeadowSurface(inputData.positionWS, inputData.normalWS),
        HuiLeafShadowResponse(), groundTint);
#if defined(_TRADE_MODEL_AO)
    half visibility = min(ModelVisibility(modelUV), VillageFieldVisibility(inputData.positionWS, inputData.normalWS, 1.h));
    color.rgb -= max(color.rgb - surfaceData.emission, 0.h) * (1.h - visibility);
#endif
    color.rgb = HuiStreetLight(color.rgb, inputData.positionWS, inputData.normalWS, input.uv);
    color.rgb = MixFog(VillageAir(color.rgb, inputData.positionWS), inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
    outColor = color;
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif
