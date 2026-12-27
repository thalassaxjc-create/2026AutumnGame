Shader "Riverside/Tea surfaces"
{
    Properties
    {
        [HideInInspector] _SrcBlend("Source", Float) = 1
        [HideInInspector] _DstBlend("Destination", Float) = 0
        [HideInInspector] _ZWrite("Depth", Float) = 1
        [HideInInspector] _Veil("Visibility", Range(0,1)) = 1
        [NoScaleOffset] _Atlas ("Oak, stone, lime and hemp", 2D) = "white" {}
        [NoScaleOffset] _Courtyard ("Local visibility", 2D) = "white" {}
        [Toggle(TEA_STEPS)] _Steps ("Existing stone stairs", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "SceneStyle"="Global" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local_fragment _ TEA_STEPS
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Assets/Shaders/SceneStyleVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half _Veil;
            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            TEXTURE2D(_Courtyard);
            SAMPLER(sampler_Courtyard);
            #include "Assets/Shaders/SceneStyle.hlsl"
            #include "Assets/Shaders/HuiMaterials.hlsl"
            #include "../CourtyardPaint.hlsl"
            struct Input
            {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 layout : TEXCOORD1;
                half4 paint : COLOR;
            };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                float3 ws : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 paint : COLOR;
                float3 shop : TEXCOORD4;
            };
            Output Vert(Input v)
            {
                Output o;
                o.ws = TransformObjectToWorld(v.pos.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.shop = float3(v.layout*float2(11,7.2)-float2(5,5.2),o.ws.y-GetObjectToWorldMatrix()._m13);
                o.paint = v.paint;
                return o;
            }
            half4 Frag(Output i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normal = normalize(i.normal)*IS_FRONT_VFACE(face,1.,-1.);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 dir = sun.direction;
                #ifdef TEA_STEPS
                    // Keep the original per-stone colours of the adjoining street.
                    i.paint.a = .25;
                    i.shop = float3(i.ws.xz,6.);
                #endif
                half3 texel = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv).rgb;
                // Vertex alpha is a surface index, independent of the artist's colour.
                int type = int(round(i.paint.a*8.0));
                half3 mean = type==1 ? half3(.274,.114,.049) : type==2 ? half3(.43,.364,.30) :
                             type==4 ? half3(.568,.407,.264) : half3(.812,.704,.566);
                half3 detail = clamp(texel/mean,.26,2.25);
                float3 p = i.shop;
                bool paving = type == 2 && (p.z < .191 || p.z == 6.);
                half3 albedo = SRGBToLinear(i.paint.rgb);
                if (paving)
                    albedo = normal.y > .1 ? CourtyardLimestone(albedo) : albedo;
                else
                    albedo *= lerp(1.0h,detail,type==1 ? .91h : type==2 ? 1.0h : .75h);
                half tooth = paving ? 0.h : HuiTooth(float2(i.ws.x-.38*i.ws.z,i.ws.y+.19*i.ws.z));
                // The shelf is recessed. The street and outer eaves get the open sky.
                float inside = smoothstep(-2.1,.65,p.y) * (1.-smoothstep(2.54,3.06,abs(p.x+.17))) *
                               (1.-smoothstep(2.8,3.04,p.z));
                half shelter = 1.-.84*inside;
                float wet = 0;
                float3 contact = 1;
                // Ring left by the serving bowl, a second broken ring and a trail of tea.
                if(type==1 && p.z>.825 && p.z<.858 && normal.y>.69 && p.y < -1.3)
                {
                    float2 rim = p.xy-float2(.12,-2.069);
                    float2 older = p.xy-float2(.496,-1.908);
                    float mark = HuiWash(p.xy*71.);
                    float foot = abs(length(rim)-.073+.006*(mark-.5));
                    float ring = abs(length(older)-.098+.008*(mark-.5));
                    float deposit = (1.-smoothstep(.005,.015,foot))*(.59+.36*mark);
                    deposit += (1.-smoothstep(.004,.014,ring))*smoothstep(-.046,.04,older.y-older.x)*mark;
                    float splash = min(length(older-float2(.125,-.07)),length(older-float2(.18,-.09))*1.74);
                    deposit += 1.-smoothstep(.008,.025,splash);
                    albedo *= 1.-half3(.28,.48,.57)*saturate(deposit);
                }
                if (p.z < .191 && type==2)
                {
                    float2 uv = (p.xy+float2(5,5.2))/float2(11,7.2);
                    float3 visibility = SAMPLE_TEXTURE2D_LOD(_Courtyard,sampler_Courtyard,uv,0).rgb;
                    contact = (.32+.68*visibility.r)*(.39+.61*visibility.b);
                    contact *= lerp(float3(.79,.81,.88),float3(1,1,1),visibility.g);
                    shelter *= lerp(.062,1.,visibility.g);
                    float2 spill = (p.xy-float2(-.132,-2.402))*float2(2.4,3.51);
                    float stains = HuiWash(p.xy*16.)+.61*HuiWash(p.xy*43.);
                    wet = 1.-smoothstep(.85,.973,length(spill)+stains*.57);
                    wet += .72*(1.-smoothstep(.41,.545,length(spill+float2(-.86,.45))+.34*stains));
                    albedo *= 1.-wet*.46;
                }
                // Occlusion on the tea board under the two ceramic bowls.
                if (type==1 && p.z>.81 && p.z<.865)
                {
                    float dist = min(length(p.xy-float2(.127,-2.123)),length(p.xy-float2(1.776,-1.942))*.8);
                    contact *= lerp(.28,1.,smoothstep(.033,.238,dist));
                }
                // Keep local light, wet glints and the shared palette above the stone dye.
                if (paving && _HuiRoom == 1.) albedo = HuiPaving(albedo,i.ws,normal,1.h);
                else if (paving && _HuiRoom < .5) albedo = HuiPavingFinish(albedo,i.ws.xz,normal.y);
                half shadow = sun.shadowAttenuation * shelter;
                half3 lighting = HuiTradeLight(normal, dir, sun.color, shadow, tooth);
                half occlusion=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion;
                half ao = lerp(1.,occlusion,.754);
                // A hooded oil lamp at dusk and a low, warm bounce from the open firebox.
                float3 flame = p - float3(-1.963,-2.32,.63);
                float3 lamp = p - float3(-2.38,-1.884,2.38);
                float flicker = .98 + .059*sin(_Time.y*8.)+.021*sin(_Time.y*17.);
                float dusk = smoothstep(11.25,12.75,_VillageAir.z);
                half3 localLight = float3(1,.32,.086) * (.223*flicker/(.16+3.64*dot(flame,flame)));
                localLight += float3(1,.524,.219)*(dusk*2.32/(1.+.76*dot(lamp,lamp)));
                // Retain the painted recess and courtyard mask in addition to real shadows.
                half3 color = SceneStyleLight(albedo * lighting * ao, albedo * lerp(.56h, 1.0h, shelter),
                                              i.ws, normal, i.positionCS);
                color = (color * (1. - .17 * inside) + albedo * localLight * ao) * contact * (1. + .18 * tooth);
                half edge = 1. - smoothstep(.045,.28,abs(dot(normal,eye)));
                color = lerp(color, sqrt(saturate(albedo))*half3(.07,.051,.042),.5*edge);
                half light = saturate(dot(normal,dir))*shadow;
                half glint = pow(saturate(dot(normal,SafeNormalize(eye+dir))),type==5 ? 44 : 13);
                color += sun.color*glint*light*(type==5 ? .39h : type==2 ? .024h : .013h);
                color += wet*half3(.33,.21,.098)*smoothstep(.49,.84,HuiWash(p.xy*31))*light;
                if(type==6)
                    color += albedo * .35h * saturate(dot(-normal,dir))*sun.color;
                if(type==4 && dot(lamp,lamp)<.069)
                    color += half3(1.32,.69,.214)*dusk*flicker;
                if(type==7)
                {
                    half hot = .78 + .16*sin(_Time.y*8.2 + i.ws.x*13.) + .075*sin(_Time.y*17.+p.y*14.);
                    float charred = smoothstep(.21,.62, HuiWash(p.xy*27.+p.z*16));
                    color = lerp(SceneStyleTint(half3(.16,.027,.009)), SceneStyleTint(albedo)*half3(4.9,3.1,1.7),charred)*hot;
                }
                if (_HuiRoom == 1.)
                    color = lerp(color, HuiShade(color,i.ws,normal), paving ? .15h : 1.h);
                return half4(SceneStyleAir(color,i.ws),_Veil);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
