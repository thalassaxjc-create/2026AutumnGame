Shader "GuiLian/HarvestInk"
{
    Properties
    {
        _Held("Selected", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+15" "RenderType"="Opaque" }
        Pass
        {
            Name "Ink"
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Held;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float edge:TEXCOORD0; float range:TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.edge=v.uv.x;
                o.range=distance(GetCameraPositionWS(),TransformObjectToWorld(v.positionOS.xyz));
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                // The authored mesh carries 0 on the inside rim and 1 on the outside.
                float border = abs(i.edge-.49)*2;
                half3 ink=half3(.062,.038,.011);
                half3 gold=lerp(half3(.96,.51,.048),half3(1,.78,.125),_Held);
                gold=lerp(gold,half3(1,.94,.58),.65*(1-smoothstep(.0,.31,border)));
                half3 shade=lerp(gold,ink,smoothstep(.55,.88,border));
                shade=lerp(shade,half3(.42,.34,.12),smoothstep(36,58,i.range)*.65);
                return half4(shade,1);
            }
            ENDHLSL
        }
    }
}
