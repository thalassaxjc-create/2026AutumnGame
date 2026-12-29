// URP Lit property/pass scaffolding: copyright Unity Technologies ApS, Unity Companion License.
// Road-only forward lighting, using the village print vertex path and auxiliary passes.
Shader "Game/Riverside/Mossy Road"
{
    Properties
    {
        // Specular vs Metallic workflow
        _WorkflowMode("WorkflowMode", Float) = 1.0

        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        _BaseMapStrength("Texture Strength", Range(0, 1)) = 1
        [Toggle(_PRINT_VERTEX_COLOR)] _PrintVertexColor("Use Mesh Vertex Colors (sRGB)", Float) = 0
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [HideInInspector] _LightMap("Courtyard shelter", 2D) = "white" {}
        [HideInInspector] _Plot("Courtyard world XZ origin and inverse size", Vector) = (0,0,0,0)
        [NoScaleOffset] _NPRWorldMask("Ground mask", 2D) = "white" {}
        _NPRMapRect("Min XZ and size XZ", Vector) = (0,0,0,0)
        _NPRSkyStrength("Sky Occlusion", Range(0,1)) = 0.6
        _NPRContactStrength("Ground Contact", Range(0,1)) = 0.5
        _NPRTintStrength("Ground AO Tint Strength", Range(0,1)) = 0
        _NPRTintRange("Ground AO Tint Range", Range(0.05,1)) = 0.36
        _NPRContactTint("Contact Tint", Color) = (0.65,0.62,0.78,1)

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _Parallax("Relief (packed B)", Range(0, 0.016)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}

        // SRP batching compatibility for Clear Coat (Not used in Lit)
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

        // Blending state
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _BambooLeafShadowStrength("Bamboo Leaf Shadows", Range(0.1, 1)) = 0.42
        // Editmode props
        _QueueOffset("Queue offset", Float) = 0.0

        // ObsoleteProperties
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0

        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "IgnoreProjector"="True" }
        LOD 300
        Pass
        {
            // Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
            // no LightMode tag are also rendered by Universal Render Pipeline
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            // -------------------------------------
            // Render State Commands
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex PrintPassVertex
            #pragma fragment RoadFragment
            #pragma shader_feature_local _PRINT_VERTEX_COLOR

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _ALPHAPREMULTIPLY_ON _ALPHAMODULATE_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP

            // -------------------------------------
            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include "Assets/Shaders/VillageLightCookies.hlsl"
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"


            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Assets/Shaders/PrintStyle/PrintLitInput.hlsl"
            #include "Assets/Shaders/PrintStyle/PrintForwardPass.hlsl"

        #if defined(_NORMALMAP) && defined(_METALLICSPECGLOSSMAP)
            // Use derivatives of the undisplaced surface throughout both traces.
            float RoadHeight(float2 uv, float2 dx, float2 dy)
            {
                return SAMPLE_TEXTURE2D_GRAD(_MetallicGlossMap, sampler_MetallicGlossMap, uv, dx, dy).b;
            }

            // Return UV and height at the first visible surface. The reference
            // plane is the original stone top, keeping the tile anchored at bends.
            float3 TraceRoad(float2 uv, float3 viewTS, float scale, float2 dx, float2 dy)
            {
                float facing = saturate(viewTS.z);
                float2 ray = viewTS.xy * (scale / max(facing, 0.38));
                float2 start = uv + ray * (1.0 - 0.57);
                int layers = 8 + (int)round(4.0 * saturate((0.95 - facing) / 0.57));
                float stepSize = rcp((float)layers);
                float lastGap = 1.0 - RoadHeight(start, dx, dy);
                float depth = 1.0;
                [loop]
                for (int i = 1; i <= layers; ++i)
                {
                    depth = i * stepSize;
                    float gap = 1.0 - depth - RoadHeight(start - ray * depth, dx, dy);
                    if (gap <= 0.0)
                    {
                        // Bisect the crossing once, then interpolate within that half-layer.
                        float mid = depth - 0.5 * stepSize;
                        float midGap = 1.0 - mid - RoadHeight(start - ray * mid, dx, dy);
                        if (midGap > 0.0)
                            lastGap = midGap;
                        else
                        {
                            depth = mid;
                            gap = midGap;
                        }
                        depth -= 0.5 * stepSize * saturate(-gap / max(lastGap - gap, 1e-5));
                        break;
                    }
                    lastGap = gap;
                }
                return float3(start - ray * depth, 1.0 - depth);
            }

            // Sample two points along the light ray just above the hit. A small
            // bias keeps the brush strokes from casting dark specks on the tops.
            half RoadSelfShadow(float3 hit, float3 lightTS, float scale, float2 dx, float2 dy)
            {
                float2 ray = lightTS.xy * (scale / max(lightTS.z, 0.35));
                float nearBlock = RoadHeight(hit.xy + ray * 0.09, dx, dy) - 0.09;
                float farBlock = RoadHeight(hit.xy + ray * 0.20, dx, dy) - 0.20;
                return smoothstep(0.025, 0.16, max(nearBlock, farBlock) - hit.z);
            }
        #endif

            void RoadFragment(Varyings input, out half4 outColor : SV_Target0
            #if defined(_PRINT_VERTEX_COLOR)
                , half4 paint : COLOR
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(_NORMALMAP) && defined(_METALLICSPECGLOSSMAP)
                half3 viewTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS,
                    GetWorldSpaceNormalizeViewDir(input.positionWS));
                float2 uvDx = ddx(input.uv), uvDy = ddy(input.uv);
                // UV footprint works with the game's orthographic camera as well as perspective.
                float footprint = max(length(uvDx), length(uvDy));
                float fade = (1.0 - smoothstep(0.0016, 0.0034, footprint))
                           * smoothstep(0.12, 0.37, viewTS.z);
                float relief = _Parallax * fade;
                float3 hit = float3(input.uv, 1.0);
                UNITY_BRANCH
                if (relief > 1e-5)
                    hit = TraceRoad(input.uv, viewTS, relief, uvDx, uvDy);
                input.uv = hit.xy;
            #endif
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv, surface);
            #if defined(_PRINT_VERTEX_COLOR)
                ApplyModelPaint(surface, paint.rgb, input.positionWS, input.normalWS.y);
            #endif
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                InputData data;
                InitializeInputData(input, normalize(surface.normalTS), data);
                SETUP_DEBUG_TEXTURE_DATA(data, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surface, data);
            #endif

                // Let the village's print bands describe the whole street. Small
                // changes in slope should roll through light, not jump between inks.
                half3 face = normalize(input.normalWS);
                half3 stone = data.normalWS;
                half style = saturate(_PrintControls.x);
                data.normalWS = normalize(lerp(stone, face, 0.82h * style));
                InitializeBakedGIData(input, data);
                half4 groundTint = NPRApplyGround(data, surface, _PrintShadowTint.rgb);
                // Keep the same warm/cool pigment and canopy shading as the village.
                // Stone paving receives full shadows, without the grass filter.
                half3 pigmentNormal = normalize(lerp(face, stone, 0.33h));
                surface.albedo = HuiStreetAlbedo(surface.albedo, data.positionWS, pigmentNormal, input.uv);
                half4 color = PrintFragment(data, surface, 0.0h, 1.0h, groundTint);

                // Compare the bevel with the surrounding slab under the same sun.
                // Keep the pigment neutral and soften the response inside cast shadows.
                Light sun = GetMainLight(data.shadowCoord, data.positionWS, CalculateShadowMask(data));
                half delta = dot(stone - face, sun.direction);
                half tilt = saturate(1.0h - dot(stone, face));
                half roll = delta + 0.72h * tilt * saturate(dot(face, sun.direction));
                half direct = saturate(sun.distanceAttenuation * sun.shadowAttenuation * Luminance(sun.color));
                half response = lerp(0.32h, 0.96h, direct) * style;
                color.rgb *= 1.0h + clamp(roll * response, -0.43h, 0.37h);
            #if defined(_NORMALMAP) && defined(_METALLICSPECGLOSSMAP)
                UNITY_BRANCH
                if (relief > 1e-5 && direct > 0.0h && dot(face, sun.direction) > 0.0h)
                {
                    half3 sunTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, sun.direction);
                    half shadow = RoadSelfShadow(hit, sunTS, relief, uvDx, uvDy);
                    color.rgb *= 1.0h - 0.18h * direct * fade * shadow;
                }
            #endif
                color.rgb = HuiStreetLight(color.rgb, data.positionWS, pigmentNormal);
                color.rgb = MixFog(VillageAir(color.rgb, data.positionWS), data.fogCoord);
                color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        UsePass "Game/Print Style Lit/DepthNormals"
        UsePass "Game/Print Style Lit/ShadowCaster"
        UsePass "Game/Print Style Lit/DepthOnly"
        UsePass "Game/Print Style Lit/Meta"
        UsePass "Game/Print Style Lit/MotionVectors"
    }
    Fallback "Hidden/Universal Render Pipeline/FallbackError"
    CustomEditor "PrintStyleShaderGUI"
}
