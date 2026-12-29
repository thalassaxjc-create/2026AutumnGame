Shader "Game/Riverside/Step Stone"
{
    Properties
    {
        [MainTexture] _BaseMap("石灰岩色图 · 平铺单位为次／米", 2D) = "white" {}
        [MainColor] _BaseColor("整体颜色", Color) = (1,1,1,1)
        _BaseMapStrength("色图强度", Range(0,1)) = 1
        [Normal][NoScaleOffset] _BumpMap("切面法线", 2D) = "bump" {}
        [Toggle(_STAIR_UV)] _StairUV("踏步展开坐标", Float) = 0
        _BumpScale("法线强度", Range(0,1.6)) = 1
        [NoScaleOffset] _MetallicGlossMap("遮蔽 G · 高度 B · 光滑度 A", 2D) = "white" {}
        _OcclusionStrength("凹处遮蔽", Range(0,1)) = 1
        _Smoothness("光滑度系数", Range(0,1)) = 0.85
        _Parallax("平墙砖缝深度", Range(0,0.024)) = 0
        _DetailAlbedoMapScale("保留模型砖色", Range(0,1)) = 0.74
        _DetailNormalMapScale("模型斜切面提亮", Range(0,1)) = 0.52
        [NoScaleOffset] _LightMap("河湾遮蔽图", 2D) = "white" {}
        _Plot("遮蔽图原点与缩放 · 全零关闭", Vector) = (0,0,0,0)
        [HideInInspector] _Cutoff("Cutoff",Float) = 0.5
        [HideInInspector] _Cull("Cull",Float) = 2
        [HideInInspector] _ZWrite("ZWrite",Float) = 1
        [HideInInspector] _Surface("Surface",Float) = 0
        [HideInInspector] _Metallic("Metallic",Float) = 0
        [HideInInspector] _EmissionColor("Emission",Color) = (0,0,0,0)
        [HideInInspector] _BambooLeafShadowStrength("Leaf shadows",Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StoneVertex
            #pragma shader_feature_local _STAIR_UV
            #pragma fragment StoneFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Assets/Shaders/VillageLightCookies.hlsl"
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // Only the forward pass uses the projected tangent frame. Depth normals
            // use the actual hard faces so screen-space outlines stay clean.
            #define _NORMALMAP 1
            #include "Assets/Shaders/PrintStyle/PrintLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Assets/Shaders/PrintStyle/PrintLighting.hlsl"
            #include "Assets/Shaders/HuiStreet.hlsl"
            TEXTURE2D(_LightMap);
            SAMPLER(sampler_LightMap);

            // Stair treads follow their own UVs. Side masonry uses metre projection.
            Varyings StoneVertex(Attributes v, half4 tint : COLOR, out half3 paint : COLOR)
            {
                UNITY_SETUP_INSTANCE_ID(v);
            #if !defined(_STAIR_UV)
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float3 axis = abs(n.y) > 0.985 ? float3(0,0,-1) : float3(0,1,0);
                float3 u = normalize(cross(axis,n));
                float3 up = cross(n,u);
                v.texcoord = float2(dot(ws,u),dot(ws,up));
                v.tangentOS = float4(TransformWorldToObjectDir(u), GetOddNegativeScale());
            #endif
                paint = tint.rgb;
                return LitPassVertex(v);
            }

            void StoneFragment(Varyings i, half3 paint : COLOR, out half4 result : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(i.positionCS);
            #endif
                float2 uv = i.uv;
                if (_Parallax > 0.00001h)
                {
                    half3 viewTS = GetViewDirectionTangentSpace(i.tangentWS, i.normalWS,
                        GetWorldSpaceNormalizeViewDir(i.positionWS));
                    half h = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv).b;
                    uv += viewTS.xy * ((h - 0.62h) * _Parallax * smoothstep(0.16h,0.44h,viewTS.z)
                        / max(0.45h,viewTS.z));
                }
                // Derivatives must come from continuous UVs, before offsetting
                // alternating courses by half a brick on the 4 x 8 wall atlas.
                float2 dx = ddx(uv), dy = ddy(uv);
            #if defined(_STAIR_UV)
                // Only stair posts use negative V. Treads and caps use positive V.
                if (uv.y < 0)
                {
                    uv.x += .25 * frac(floor(uv.y * 8) * .5);
                    paint = 1.h; // Ignore the old alternating post tint across a single brick.
                }
            #endif
                half4 mask = SAMPLE_TEXTURE2D_GRAD(_MetallicGlossMap, sampler_MetallicGlossMap, uv, dx, dy);
                half3 base = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx, dy).rgb;
                half4 bump = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv, dx, dy);
                half3 n = normalize(i.normalWS);
                SurfaceData surface = (SurfaceData)0;
                surface.alpha = 1;
            #if BUMP_SCALE_NOT_SUPPORTED
                surface.normalTS = UnpackNormal(bump);
            #else
                surface.normalTS = UnpackNormalScale(bump, _BumpScale);
            #endif
                surface.smoothness = mask.a * _Smoothness;
                surface.occlusion = lerp(1.h,mask.g,_OcclusionStrength);
                surface.albedo = lerp(1.h,base,_BaseMapStrength) * _BaseColor.rgb;

                // Keep the light caps, dark bedding and occasional green cornerstones.
                half colored = 1.h - smoothstep(.91h,.993h,min(paint.r,min(paint.g,paint.b)));
                half3 variation = clamp(1.h + 1.46h * (paint - half3(.756h,.700h,.58h)), .37h, 1.24h);
                half bevel = step(.10h,n.y) * (1.h - step(.972h,n.y));
                surface.albedo *= lerp(1.h,variation,colored * _DetailAlbedoMapScale);
                surface.albedo *= 1.h + .31h * bevel * _DetailNormalMapScale;
            #if defined(_STAIR_UV)
                // The SD cut mask follows the same joints as albedo and AO.
                half3 cutTS = n.y > .98h ? half3(0,-.42h,.9075h) : half3(0,.88h,.475h);
                surface.normalTS = lerp(surface.normalTS,cutTS,mask.r * (1.h - bevel));
            #endif
                if (_Plot.z > 0 && _Plot.w > 0)
                {
                    float2 atlas = (i.positionWS.xz - _Plot.xy) * _Plot.zw;
                    half2 sky = SAMPLE_TEXTURE2D(_LightMap,sampler_LightMap,atlas).rg;
                    surface.occlusion *= sky.r * lerp(.8h,1.h,sky.g);
                }

                InputData data;
                InitializeInputData(i, normalize(surface.normalTS), data);
                half3 cut = data.normalWS;
                half style = saturate(_PrintControls.x);
                // Do not trigger a different ink band for each tiny surface mark.
                data.normalWS = normalize(lerp(cut,n,.964h * style));
                InitializeBakedGIData(i,data);
                half3 color = PrintFragment(data,surface,0.h,1.h).rgb;
                Light sun = GetMainLight(data.shadowCoord, data.positionWS, CalculateShadowMask(data));
                half sunlight = saturate(sun.distanceAttenuation * sun.shadowAttenuation * Luminance(sun.color));
                half relief = dot(cut - n, sun.direction);
                color *= 1.h + style * clamp(relief * lerp(.25h,.77h,sunlight),-.37h,.32h);
                color = HuiStreetLight(color,data.positionWS,n);
                result = half4(MixFog(VillageAir(color,data.positionWS),data.fogCoord),1);
            #ifdef _WRITE_RENDERING_LAYERS
                layers = EncodeMeshRenderingLayer();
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
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
