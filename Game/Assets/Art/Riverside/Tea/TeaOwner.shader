Shader "GuiLian/Ink Figures"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Paint", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _PaperUV ("Use rest projection", Range(0,1)) = 0
        _Lamplight ("Tea lantern", Range(0,1)) = 0
        _RuledInk ("Ink strength", Range(0,1)) = .66
        _Apricot ("Warm wash", Range(0,1)) = .28
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = .5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Gouache"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/VillageAtmosphere.hlsl"
            #include "Assets/Shaders/HuiBrush.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _PaperUV, _Lamplight, _RuledInk, _Apricot, _Cull, _Cutoff;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 ws : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, float2 paper : TEXCOORD1)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(position);
                o.pos = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(normal);
                o.fog = ComputeFogFactor(o.pos.z);
                o.uv = float4(uv,lerp(uv*4.,paper,_PaperUV));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 n=normalize(i.normal);
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                half3 dye=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb*_BaseColor.rgb;
                half tooth=HuiTooth(i.uv.zw);
                half night=_VillageAir.w;
                half facing=saturate(dot(n,view));
                half incidence=dot(n,sun.direction);
                half level=incidence+.12h*tooth;
                half shade=smoothstep(-.19h,.09h,level);
                half light=smoothstep(.42h,.71h,level);
                half key=(.42h*shade+.58h*light)*lerp(.42h,1.0h,sun.shadowAttenuation);
                half3 sky=lerp(half3(.405,.263,.224),half3(.596,.622,.70),saturate(.56h+.51h*n.y));
                sky*=lerp(1.0h,VillagePigment(),.59h)*(1.0h-.39h*night);
                // Cool indigo half-tones and pale apricot on the light-facing planes.
                half3 tint=lerp(half3(.86,.91,1.04),half3(1.09,1.01,.90),shade);
                half3 wash=sky*tint+key*sun.color*half3(.46,.405,.375);
                half lamp=saturate(.33h+.67h*dot(n,half3(-.83,.28,-.48)));
                wash+=half3(1,.49,.194)*lamp*_Lamplight*(.095+.96*smoothstep(11.25,12.75,_VillageAir.z));
                half3 pigment=dye*(1.0h+tooth*.185h);
                half3 c=pigment*wash;
                c+=sqrt(dye)*half3(.087,.053,.027)*_Apricot*(1.-night*.55);
                // The contour is inside the silhouette. No inflated second shell on eyelids or whiskers.
                half edge=(1.-smoothstep(.04h,.31h,facing+tooth*.073h))*_RuledInk;
                half3 ink=sqrt(dye)*half3(.096,.070,.091);
                c=lerp(c,ink,edge);
                half glint=smoothstep(.44,.83,incidence)*smoothstep(.22,.39,facing)*(1.-smoothstep(.43,.64,facing));
                c+=sqrt(dye)*sun.color*half3(.118,.102,.061)*glint;
                return half4(MixFog(VillageAir(c,i.ws),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
