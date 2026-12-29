Shader "Game/Lantern Soft Glow"
{
    Properties
    {
        [HDR] _CoreColor("内层暖光", Color) = (1, 0.68, 0.32, 1)
        [HDR] _HaloColor("外层橙光", Color) = (1, 0.49, 0.16, 1)
        _Core("内层强度", Range(0, 1)) = 0.18
        _Halo("外层强度", Range(0, 0.5)) = 0.095
        _Spread("光晕大小", Range(0.65, 1.4)) = 1.06
        _Day("白天亮度", Range(0, 1)) = 0.24
        _Night("夜间亮度", Range(0, 2)) = 1
        _Preview("编辑模式预览亮度", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "LanternGlow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One One
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor, _HaloColor;
                float _Core, _Halo, _Spread, _Day, _Night, _Preview;
            CBUFFER_END
            float4 _VillageAir; // outdoor, mist, hours since 06:00, night

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 offset : TEXCOORD0;
                half brightness : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Also hide the outer skirt when a roof covers the light source.
            // If depth copying is disabled, leave occlusion to the hardware depth test.
            float Visibility(float2 uv, float front, float radius)
            {
                float raw = SampleSceneDepth(uv);
                if (raw <= 0 || raw >= 1) return 1;
                float depth = IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams)
                                                       : LinearDepthToEyeDepth(raw);
                return smoothstep(-0.14 * radius, 0.04 * radius, depth - front);
            }

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 center = TransformWorldToView(TransformObjectToWorld(float3(0,0,0)));
                float diameter = length(TransformObjectToWorldDir(float3(1,0,0), false));
                // Test the paper surface, then clear the projecting corners of the
                // frame along the same sightline, even for an off-axis lantern.
                float3 toEye = IsPerspectiveProjection() ? SafeNormalize(-center) : float3(0,0,1);
                float3 front = center + toEye * (diameter * 0.31);
                float4 clipPos = TransformWViewToHClip(front);
                float2 uv = 0.5 + 0.5 * clipPos.xy * float2(1, _ProjectionParams.x) / max(clipPos.w, 0.001);
                float paperDepth = -center.z - toEye.z * diameter * 0.19;
                float visible = Visibility(saturate(uv), paperDepth, diameter * 0.5);
                // Match the village lamps' 17:15 to 18:45 transition.
                float dusk = smoothstep(11.25, 12.75, _VillageAir.z);
                float light = _VillageAir.x > 0.5 ? lerp(_Day, _Night, dusk) : _Preview;
                output.brightness = visible * light * (1.0 - smoothstep(38, 65, -center.z));
                front.xy += input.positionOS.xy * diameter * _Spread;
                output.positionCS = TransformWViewToHClip(front);
                output.offset = input.positionOS.xy * 2.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half r2 = dot(input.offset, input.offset);
                half fade = 1.0h - smoothstep(0.55h, 1.0h, r2);
                half inner = exp2(-14.0h * r2);
                half outer = exp2(-4.6h * r2);
                half3 glow = _CoreColor.rgb * (_Core * inner) + _HaloColor.rgb * (_Halo * outer);
                return half4(glow * (fade * input.brightness), 0.0h);
            }
            ENDHLSL
        }
    }
}
