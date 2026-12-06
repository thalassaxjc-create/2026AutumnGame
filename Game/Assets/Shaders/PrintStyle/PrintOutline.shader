Shader "Hidden/Game/Print Adaptive Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "AdaptiveOutline"
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment OutlineFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float4 _PrintOutline; // strength, width in render pixels, nearby color mix, color brightness
            float4 _PrintOutlineBrown;
            float4 _PrintControls;

            bool IsSky(float depth)
            {
            #if UNITY_REVERSED_Z
                return depth <= 0.000001;
            #else
                return depth >= 0.999999;
            #endif
            }

            float EyeDepth(float raw)
            {
                // Scene view and the game's orthographic cameras need the linear branch.
            #if UNITY_REVERSED_Z
                float orthographic = lerp(_ProjectionParams.z, _ProjectionParams.y, raw);
            #else
                float orthographic = lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
            #endif
                return lerp(LinearEyeDepth(raw, _ZBufferParams), orthographic, unity_OrthoParams.w);
            }

            half4 OutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (_PrintOutline.x <= 0 || _PrintOutline.y <= 0 || _PrintControls.x <= 0) return half4(0, 0, 0, 0);
                float raw = SampleSceneDepth(uv);
                if (IsSky(raw)) return half4(0, 0, 0, 0);
                float center = EyeDepth(raw);
                float2 pixel = rcp(_ScaledScreenParams.xy) * _PrintOutline.y;
                float2 lo = 0.5 / _ScaledScreenParams.xy;
                float2 hi = 1 - lo;
                float2 uL = clamp(uv - float2(pixel.x, 0), lo, hi);
                float2 uR = clamp(uv + float2(pixel.x, 0), lo, hi);
                float2 uD = clamp(uv - float2(0, pixel.y), lo, hi);
                float2 uU = clamp(uv + float2(0, pixel.y), lo, hi);
                float4 rawNeighbors = float4(SampleSceneDepth(uL), SampleSceneDepth(uR),
                    SampleSceneDepth(uD), SampleSceneDepth(uU));
                float4 depths = float4(EyeDepth(rawNeighbors.x), EyeDepth(rawNeighbors.y),
                    EyeDepth(rawNeighbors.z), EyeDepth(rawNeighbors.w));
                float4 delta = depths - center;
                // Cancel a continuous slope so a receding flat road is not striped.
                // Draw on the foreground side only, leaving the background untouched.
                float horizontal = max(delta.x, delta.y) + min(0, min(delta.x, delta.y));
                float vertical = max(delta.z, delta.w) + min(0, min(delta.z, delta.w));
                float threshold = max(0.025, center * 0.004);
                half edge = smoothstep(threshold, threshold * 2, max(horizontal, vertical));
                if (edge <= 0) return half4(0, 0, 0, 0);

                float farDepth = depths.x;
                float farRaw = rawNeighbors.x;
                float2 nearbyUV = uL;
                if (depths.y > farDepth) { farDepth = depths.y; farRaw = rawNeighbors.y; nearbyUV = uR; }
                if (depths.z > farDepth) { farDepth = depths.z; farRaw = rawNeighbors.z; nearbyUV = uD; }
                if (depths.w > farDepth) { farRaw = rawNeighbors.w; nearbyUV = uU; }
                half3 nearby = SampleSceneColor(nearbyUV);
                half mixAmount = IsSky(farRaw) ? 0 : saturate(_PrintOutline.z);
                half3 ink = lerp(_PrintOutlineBrown.rgb, max(nearby, 0) * _PrintOutline.w, mixAmount);
                return half4(ink, saturate(edge * _PrintOutline.x * _PrintControls.x));
            }
            ENDHLSL
        }
    }
}
