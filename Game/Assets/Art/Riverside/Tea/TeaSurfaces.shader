Shader "Riverside/Tea surfaces"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Oak, stone, lime and hemp", 2D) = "white" {}
        [NoScaleOffset] _Courtyard ("Local visibility", 2D) = "white" {}
        [Toggle(TEA_STEPS)] _Steps ("Existing stone stairs", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local_fragment _ TEA_STEPS
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Atlas);
            SAMPLER(sampler_Atlas);
            TEXTURE2D(_Courtyard);
            SAMPLER(sampler_Courtyard);
            #include "Assets/Shaders/VillageAtmosphere.hlsl"
            #include "Assets/Shaders/HuiMaterials.hlsl"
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
                half fog : TEXCOORD3;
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
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            // Soft moving gaps in the foliage. Their coordinates stay on the ground when the camera moves.
            float grain(float2 p)
            {
                float3 p3 = frac(p.xyx * .1031);
                p3 += dot(p3,p3.yzx+33.33);
                return frac((p3.x+p3.y)*p3.z);
            }
            float wash(float2 p)
            {
                float2 x = floor(p);
                float2 f = smoothstep(0.,1.,frac(p));
                return lerp(lerp(grain(x),grain(x+float2(1,0)),f.x),
                            lerp(grain(x+float2(0,1)),grain(x+1.),f.x),f.y);
            }
            half4 Frag(Output i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normal = normalize(i.normal)*IS_FRONT_VFACE(face,1.,-1.);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float3 dir = sun.direction;
                #ifdef TEA_STEPS
                    // These pre-existing stairs share the market palette, with one UV per stone.
                    float2 side = abs(normal.x)>.7 ? i.ws.zy : i.ws.xy;
                    float2 uv = (abs(normal.y)>.65 ? i.ws.xz : side) * .41;
                    i.uv = .523 + .452*abs(frac(uv)*2.-1.);
                    i.paint = half4(half3(.683,.607,.503)*(.8+.23*i.paint.r),.25);
                    i.shop = float3(i.ws.xz,6.);
                #endif
                half3 texel = SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,i.uv).rgb;
                // Vertex alpha is a surface index, independent of the artist's colour.
                int type = int(round(i.paint.a*8.0));
                half3 mean = type==1 ? half3(.274,.114,.049) : type==2 ? half3(.43,.364,.30) :
                             type==4 ? half3(.568,.407,.264) : half3(.812,.704,.566);
                half3 detail = clamp(texel/mean,.26,2.25);
                half3 albedo = SRGBToLinear(i.paint.rgb) * lerp(1.0h,detail,type==1 ? .91h : type==2 ? 1.0h : .75h);
                half night = _VillageAir.w;
                half3 tint = lerp(1.,_VillagePigment.rgb,saturate(_VillageAir.x)*.52h);
                half sky = saturate(normal.y*.5+.5);
                half3 ambient = lerp(half3(.375,.293,.235),half3(.57,.639,.75),sky)*tint;
                ambient *= (1.-.55*night);
                half shadow = sun.shadowAttenuation;
                float3 p = i.shop;
                float2 plane = p.xy+dir.xz*(3.1-p.z);
                plane += .047*sin(1.8*plane.yx+_Time.y*.79);
                float dapples = wash(plane*2.3)*.78+wash(plane*6.7)*.35;
                half shade = smoothstep(.42,.641,dapples);
                // The shelf is recessed. The street and outer eaves get the open sky.
                float inside = smoothstep(-2.1,.65,p.y) * (1.-smoothstep(2.54,3.06,abs(p.x+.17))) *
                               (1.-smoothstep(2.8,3.04,p.z));
                ambient *= 1.-.342*inside;
                shadow *= 1.-.95*inside;
                float wet = 0;
                float3 contact = 1;
                // Ring left by the serving bowl, a second broken ring and a trail of tea.
                if(type==1 && p.z>.825 && p.z<.858 && normal.y>.69 && p.y < -1.3)
                {
                    float2 rim = p.xy-float2(.12,-2.069);
                    float2 older = p.xy-float2(.496,-1.908);
                    float mark = wash(p.xy*71.);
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
                    shadow *= lerp(.062,1.,visibility.g);
                    float2 spill = (p.xy-float2(-.132,-2.402))*float2(2.4,3.51);
                    float stains = wash(p.xy*16.)+.61*wash(p.xy*43.);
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
                half light = saturate((dot(normal,dir)+.13)/1.13)*shadow*lerp(.28h,1.0h,shade);
                half3 lighting = ambient + sun.color*light*.87h;
                // A hooded oil lamp at dusk and a low, warm bounce from the open firebox.
                float3 flame = p - float3(-1.963,-2.32,.63);
                float3 lamp = p - float3(-2.38,-1.884,2.38);
                float flicker = .98 + .059*sin(_Time.y*8.)+.021*sin(_Time.y*17.);
                float dusk = smoothstep(11.25,12.75,_VillageAir.z);
                lighting += float3(1,.32,.086) * (.223*flicker/(.16+3.64*dot(flame,flame)));
                lighting += float3(1,.524,.219)*(dusk*2.32/(1.+.76*dot(lamp,lamp)));
                half3 color = albedo * lighting * contact;
                half glint = pow(saturate(dot(normal,SafeNormalize(eye+dir))),type==5 ? 44 : 13);
                color += sun.color*glint*light*(type==5 ? .39h : type==2 ? .024h : .013h);
                color += wet*half3(.33,.21,.098)*smoothstep(.49,.84,wash(p.xy*31))*light;
                if(type==6)
                    color += albedo * .35h * saturate(dot(-normal,dir))*sun.color;
                if(type==4 && dot(lamp,lamp)<.069)
                    color += half3(1.32,.69,.214)*dusk*flicker;
                if(type==7)
                {
                    half hot = .78 + .16*sin(_Time.y*8.2 + i.ws.x*13.) + .075*sin(_Time.y*17.+p.y*14.);
                    float charred = smoothstep(.21,.62, wash(p.xy*27.+p.z*16));
                    color = lerp(half3(.16,.027,.009), albedo*half3(4.9,3.1,1.7),charred)*hot;
                }
                // The landing and steps use the same grey flagstones, world-space
                // brushwork and moss as the street. Preserve the kettle's wet marks.
                if (_HuiRoom == 1. && type == 2 && (p.z < .191 || p.z == 6.))
                {
                    float2 q = HuiPlane(i.ws,normal);
                    half washField = HuiWash(q*float2(1.12,1.82));
                    half flecks = smoothstep(.66,.86,HuiWash(q*float2(12.6,22.2)+1.9*washField));
                    half value = dot(color,half3(.24,.63,.13));
                    half3 paving = HuiRoad(value.xxx, i.ws, normal, washField, flecks*.54);
                    color = VillageAir(HuiShade(paving,i.ws,normal),i.ws);
                }
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
