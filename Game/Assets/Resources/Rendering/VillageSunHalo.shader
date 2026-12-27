Shader "Hidden/Village/SunHalo"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _SunHalo; // intensity, radius, rose tint

        half4 ReadSun(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
        }

        half Bright(float2 uv)
        {
            return smoothstep(.45h, 1.04h, Luminance(ReadSun(uv).rgb));
        }

        half4 Extract(Varyings i) : SV_Target
        {
            float2 uv = i.texcoord;
            float2 d = .25 * fwidth(uv);
            half mask = .25h * (Bright(uv + d) + Bright(uv - d)
                             + Bright(uv + float2(d.x, -d.y)) + Bright(uv + float2(-d.x, d.y)));
            // Red spreads in two directions. Green keeps the original light footprint.
            return half4(mask, mask, 0, 0);
        }

        half4 Spread(float2 uv, float2 axis)
        {
            float2 stepUV = axis * (_SunHalo.y * _ScaledScreenParams.y / 160.0) / _ScaledScreenParams.xy;
            half2 center = ReadSun(uv).rg;
            half glow = center.r * .137h;
            [unroll] for (int n = 1; n <= 6; ++n)
            {
                float2 d = stepUV * n;
                half weight = .137h * exp2(-.08015h * n * n);
                glow += (ReadSun(uv + d).r + ReadSun(uv - d).r) * weight;
            }
            return half4(glow, center.g, 0, 0);
        }

        half4 Horizontal(Varyings i) : SV_Target { return Spread(i.texcoord, float2(1, 0)); }
        half4 Vertical(Varyings i) : SV_Target { return Spread(i.texcoord, float2(0, 1)); }
        half4 Composite(Varyings i) : SV_Target
        {
            half2 mask = ReadSun(i.texcoord).rg;
            half spill = max(0.h, mask.r - mask.g);
            half3 tint = lerp(half3(1.h,.82h,.6h), half3(1.h,.43h,.46h), _SunHalo.z);
            return half4(tint * (spill * _SunHalo.x), 0);
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Extract
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Horizontal
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Vertical
            ENDHLSL
        }
        Pass
        {
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Composite
            ENDHLSL
        }
    }
}
