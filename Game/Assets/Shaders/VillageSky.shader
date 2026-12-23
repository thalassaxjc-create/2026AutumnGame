Shader "Game/Riverside Sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VillageAtmosphere.hlsl"

            struct SkyVertex { float4 position : SV_POSITION; float3 ray : TEXCOORD0; };
            SkyVertex Vert(float3 vertex : POSITION)
            {
                SkyVertex o;
                o.position = TransformObjectToHClip(vertex);
                o.ray = vertex;
                return o;
            }

            half4 Frag(SkyVertex input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float y = max(0, d.y);
                float night = _VillageAir.w;
                half3 horizon = _VillageHorizon.rgb;
                half3 sky = lerp(horizon, _VillageZenith.rgb, smoothstep(0, 0.73, sqrt(y)));
                // A small warm disc gives way to a rice-white moon behind the clouds.
                float r = length(d - _VillageOrb.xyz);
                half3 disc = lerp(half3(1, 0.85, 0.53), half3(0.82, 0.92, 1), night);
                sky += disc * exp2(-r * 8) * lerp(0.68, 0.15, night);
                sky = lerp(sky, disc, 1 - smoothstep(0.035, 0.039, r));

                float2 grid = d.xz / (1 + y) * 92;
                float2 cell = floor(grid);
                float seed = frac(sin(dot(cell, float2(12.99, 78.23))) * 43758.5);
                float star = 1 - smoothstep(0.02, 0.12, length(frac(grid) - 0.5));
                sky += star * step(0.94, seed) * night * smoothstep(0.04, 0.3, y) * 0.62;

                float2 p = d.xz / (y + 0.13) * float2(2, 3.5);
                float cloud = VillageCloud(p + float2(_VillageAir.z * 0.9, 0));
                float clearDay = ClearDay();
                float edge = lerp(0.56, 0.81, clearDay);
                float body = smoothstep(edge, edge + 0.05, cloud)
                    + 0.38 * smoothstep(edge + 0.12, edge + 0.16, cloud);
                half3 silk = lerp(horizon, half3(1, 0.97, 0.87), 0.44 * (1 - night));
                silk = lerp(silk, half3(1, 1, 1), clearDay);
                sky = lerp(sky, silk, body * 0.53 * smoothstep(0.01, 0.14, y));
                // Two distant blue-green washes fade into the same horizon as the real hills.
                float2 bearing = d.xz / max(.001,length(d.xz));
                float high = .047 + .064*VillageCloud(bearing*float2(13.,9.));
                float low = .018 + .045*VillageCloud(3.6+bearing*float2(17.,24.));
                float nearInk = 1.-smoothstep(low-.012,low+.005,y);
                float farInk = 1.-smoothstep(high-.018,high+.008,y);
                half3 ridge = lerp(horizon,_VillageZenith.rgb,.63) * half3(.51,.703,.759);
                sky = lerp(sky, ridge, .28*farInk+.26*nearInk);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
