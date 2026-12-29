Shader "Hidden/Village/BambooFireflies"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _VillageAir;
            float _FlightStart;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half brightness : TEXCOORD1;
            };

            Varyings Vert(float3 home : POSITION, float2 corner : TEXCOORD0, float2 seed : TEXCOORD1)
            {
                float seconds = _Time.y - _FlightStart;
                float phase = seed.x;
                float t = seconds * (.65 + .54 * frac(phase * .71)) + phase;
                // Unequal periods and a changing heading keep the flights smooth and bounded.
                float heading = .64 * t + .83 * sin(.89 * t + phase);
                float3 drift = float3(.76 * cos(heading) + .26 * sin(1.32 * t),
                                      .31 * sin(1.08 * t + phase) + .14 * cos(1.83 * t),
                                      .68 * sin(heading) + .36 * cos(.93 * t + phase));
                float3 view = TransformWorldToView(TransformObjectToWorld(home + drift));
                float pulse = sin(seconds * (1.55 + frac(phase * .37) * 1.65) + phase
                                  + .84 * sin(1.17 * t));
                float light = smoothstep(-.84, .93, pulse);
                float night = smoothstep(.06, .85, _VillageAir.w);
                float distanceFade = 1 - smoothstep(38, 55, -view.z);
                view.xy += corner * lerp(.43, .66, seed.y) * (.84 + .16 * light);
                Varyings o;
                o.positionCS = mul(UNITY_MATRIX_P, float4(view, 1));
                o.corner = corner;
                o.brightness = night * distanceFade * (.055 + 1.12 * light * light);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.corner, i.corner);
                half core = 1 - smoothstep(.045, .138, sqrt(r2));
                half glow = .32h * exp2(-44 * r2) + .10h * exp2(-8 * r2);
                half3 light = half3(2.4h, 2.1h, 1.15h) * core + half3(1, .71h, .22h) * glow;
                return half4(light * i.brightness, 0);
            }
            ENDHLSL
        }
    }
}
