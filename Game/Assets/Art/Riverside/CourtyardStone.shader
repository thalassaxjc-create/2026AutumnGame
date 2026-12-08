Shader "GuiLian/Riverside Stone"
{
    Properties
    {
        _LightMap ("Stone shelter and daylight", 2D) = "white" {}
        _Plot ("Survey corner and scale", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_LightMap);
            SAMPLER(sampler_LightMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Plot;
            CBUFFER_END
            struct Input { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; };
            struct Output { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half3 paint:COLOR; half fog:TEXCOORD2; };
            Output Vert(Input v)
            {
                Output o;
                VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS=p.positionCS;
                o.world=p.positionWS;
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.paint=v.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.paint=SRGBToLinear(o.paint);
                #endif
                o.fog=ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half Hash(float2 p)
            {
                float3 xyz=frac(p.xyx*float3(.1031,.1030,.0973));
                xyz+=dot(xyz,xyz.yzx+33.33);
                return frac((xyz.x+xyz.y)*xyz.z);
            }
            half Grain(float2 p)
            {
                float2 a=floor(p),f=frac(p);
                f=f*f*(3.0-2.0*f);
                return lerp(lerp(Hash(a),Hash(a+float2(1,0)),f.x),
                            lerp(Hash(a+float2(0,1)),Hash(a+1),f.x),f.y);
            }
            half4 Frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing=saturate(dot(n,sun.direction));
                float2 uv=(i.world.xz-_Plot.xy)*_Plot.zw;
                half3 sky=SAMPLE_TEXTURE2D(_LightMap,sampler_LightMap,uv).rgb;
                float2 stone=i.world.xz+float2(.46,.87)*i.world.y;
                half veins=Grain(stone*3.75);
                half grain=Grain(stone*19);
                half patina=.942h+veins*.079h+grain*.055h;
                half daylight=min(sky.g,lerp(.36h,1.h,sun.shadowAttenuation));
                half3 indirect=half3(.611h,.653h,.715h)*lerp(.93h,1.h,saturate(n.y));
                half3 direct=half3(.549h,.481h,.347h)*facing*daylight;
                half3 light=(indirect+direct)*lerp(half3(.43h,.50h,.53h),half3(1,1,1),sky.r);
                half3 paint=i.paint*patina;
                half moss=saturate((1-sky.b)*1.6h+veins*.67h+grain*.29h-.93h);
                paint=lerp(paint,paint*half3(.56h,.79h,.39h),moss*.9h);
                return half4(MixFog(paint*light,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
