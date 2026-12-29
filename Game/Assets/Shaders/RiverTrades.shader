Shader "GuiLian/River Trades"
{
    Properties
    {
        [HideInInspector] _SrcBlend("Source", Float) = 1
        [HideInInspector] _DstBlend("Destination", Float) = 0
        [HideInInspector] _ZWrite("Depth", Float) = 1
        [HideInInspector] _Veil("Visibility", Range(0,1)) = 1
        _PropTint("摆件配色", Color) = (1,1,1,1)
        _TrimTint("编织和饰边配色", Color) = (1,1,1,1)
        [HDR] _PaperGlowColor("灯纸自发光颜色", Color) = (1,0.42,0.09,1)
        _PaperGlow("灯纸自发光", Range(0,1)) = 0
        [Toggle(_TRADE_MODEL_AO)] _TradeUseAO("模型 AO（独立 UV2）", Float) = 0
        [NoScaleOffset] _TradeModelAO("模型 AO 贴图", 2D) = "white" {}
        _TradeAOStrength("模型 AO 强度", Range(0,1)) = 0.65
    }
    SubShader
    {
        Tags { "SceneStyle"="Global" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Assets/Shaders/VillageLightCookies.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/VillageAtmosphere.hlsl"
        #include "Assets/Shaders/FarTreeTone.hlsl"
        #include "Assets/Shaders/HuiMaterials.hlsl"
        #include "Assets/Shaders/HuiWindows.hlsl"
        #include "Assets/Shaders/PaintedMeadow.hlsl"
        half4 _PropTint, _TrimTint;
        struct Attributes
        {
            float3 position : POSITION;
            half3 normal : NORMAL;
            half4 ink : COLOR;
            float2 hem : TEXCOORD0;
        #if defined(_TRADE_MODEL_AO)
            float2 modelUV : TEXCOORD1;
        #endif
            float2 forest : TEXCOORD2;
        };
        struct Interpolators
        {
            float4 position : SV_POSITION;
            float3 ws : TEXCOORD0;
            half3 normal : TEXCOORD1;
        #if defined(_TRADE_MODEL_AO)
            float2 modelUV : TEXCOORD2;
        #endif
            float3 weave : TEXCOORD3;
            half4 paint : COLOR;
        };
        // Wind is defined on the hem, with no displacement at the supporting rail.
        // The vertex, depth and shadow passes all read the same bend.
        float3 Breeze(Attributes v)
        {
            float3 w = TransformObjectToWorld(v.position);
            float t = _Time.y * 1.86 + dot(w.xz,float2(.91,.47));
            if (v.hem.y>3.)
            {
                float s=_Time.y*.507+v.hem.y*7.;
                w+=float3(.434*cos(s),.264*sin(s*1.17),.352*sin(s));
            }
            if (v.hem.y>1.8 && v.hem.y<3.)
            {
                float strength=smoothstep(5.88,6.48,w.y);
                float speed=w.x*10.21+_Time.y*7.7;
                w+=strength*float3(.058*sin(speed),.146*cos(speed*1.25),.03*sin(speed*1.9));
            }
            float wave = sin(t)+.27*sin(1.73*t+w.y*.87);
            w += v.hem.x*float3(.062*wave,.011*wave*wave,.074*cos(t*.86));
            return w;
        }
        Interpolators Vert(Attributes v)
        {
            Interpolators o;
            o.ws=Breeze(v);
            o.normal=TransformObjectToWorldNormal(v.normal);
        #if defined(_TRADE_MODEL_AO)
            o.modelUV=v.modelUV;
        #endif
            o.position=TransformWorldToHClip(o.ws);
            // Alpha zero marks the plain glaze, one keeps the weave and trim detail.
            half3 pigment = SRGBToLinear(v.ink.rgb) * lerp(_PropTint.rgb, _TrimTint.rgb, v.ink.a);
            o.paint=half4(pigment,v.hem.y);
            float3 p=TransformObjectToWorld(v.position);
            o.weave=float3(p.x-.38*p.z,p.y+.19*p.z, v.forest.y == -8. ? FarTreeTone(v.forest.x) : 0.);
            return o;
        }
        bool MeadowBank(half tag) { return _HuiKind == 13. && tag < -1.5h; }
        half3 TradeNormal(Interpolators i, half faceSign)
        {
            half3 n = SafeNormalize(i.normal) * faceSign;
            return MeadowBank(i.paint.a) ? SafeNormalize(half3(0,1,0) + .13h * n) : n;
        }
        ENDHLSL
        Pass
        {
            Name "Pigments"
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half _Veil, _PaperGlow;
            half4 _PaperGlowColor;
            #pragma target 3.0
            #pragma shader_feature_local _TRADE_MODEL_AO
        #if defined(_TRADE_MODEL_AO)
            TEXTURE2D(_TradeModelAO);
            half _TradeAOStrength;
        #endif
            #include_with_pragmas "Assets/Shaders/SceneStyleVariants.hlsl"
            #include "Assets/Shaders/SceneStyle.hlsl"
            half4 Frag(Interpolators i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                if (i.paint.a>3.)
                {
                    half dust=ClearDay()*(.53+.47*sin(_Time.y+i.paint.a*7.));
                    clip(dust-.27);
                    half3 spark = SceneStyleTint(lerp(half3(.441,.24,.083),half3(1.,.86,.48),dust));
                    return half4(SceneStyleAir(spark,i.ws),1.);
                }
                half3 n=TradeNormal(i, IS_FRONT_VFACE(front,1.,-1.));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half tooth=HuiTooth(i.weave.xy);
                half3 light=HuiTradeLight(n,sun.direction,sun.color,sun.shadowAttenuation,tooth);
                half3 paint=i.paint.rgb*(1.+.18*tooth);
                half occlusion=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.position)).indirectAmbientOcclusion;
                bool blade = i.paint.a < -1.5;
                bool bank = MeadowBank(i.paint.a);
                bool stone = !blade && i.paint.a < -.5;
                if (bank)
                {
                    // The authored vertex gradients distinguish ochre and cool
                    // green clumps on the raised bank, with the same wash below.
                    half3 bed = MeadowWash(i.ws);
                    paint = lerp(bed, i.paint.rgb, .32h) * lerp(.85h, 1.04h, saturate(i.paint.g * 1.55h));
                }
                else if (stone)
                {
                    half damping = saturate((-.39 - i.ws.y) * 1.51);
                    paint = HuiRoad(paint, i.ws, n, 0) * (1. - .21 * damping);
                }
                half3 baseLight = blade ? (.88 * light + .12 * VillagePigment()) * lerp(.67,1.,occlusion)
                                        : light * lerp(1.,occlusion,.754);
                half3 c=SceneStyleLight(paint*baseLight,paint,i.ws,n,i.position,bank ? 1.h : 0.h);
            #if defined(_TRADE_MODEL_AO)
                // Soften the contribution where SSAO already catches a crevice. Leave lamp emission alone.
                half localVisibility = SAMPLE_TEXTURE2D(_TradeModelAO,sampler_LinearClamp,i.modelUV).r;
                half modelVisibility = 1.h - (1.h - localVisibility) * _TradeAOStrength * lerp(.55h,1.h,occlusion);
                c *= min(modelVisibility, VillageFieldVisibility(i.ws, n, 1.h));
            #endif
                if (blade)
                    return half4(SceneStyleAir(bank ? c : HuiShade(c,i.ws,n),i.ws),1);
                half facing=abs(dot(n,GetWorldSpaceNormalizeViewDir(i.ws)));
                half edge=1.-smoothstep(.045,.28,facing);
                c=lerp(c,sqrt(i.paint.rgb)*half3(.07,.051,.042),.5*edge);
                if (stone)
                {
                    c = HuiShade(c,i.ws,n);
                    c = HuiWindowLight(c, i.ws, n, false);
                    return half4(SceneStyleAir(c,i.ws),_Veil);
                }
                c = HuiTrade(c,i.paint.rgb,i.ws,n);
                half lantern = i.paint.a>1.05 ? i.paint.a*(.78+.14*sin(i.ws.x*13.7+_Time.y*6.41)) :
                    i.paint.a*(.185+.815*smoothstep(10.8,12.63,_VillageAir.z));
                half2 firePos=i.ws.xz-float2(-23.733,52.791);
                half fire=saturate(1.-dot(firePos,firePos)*.168)*saturate(1.-abs(i.ws.y-6.)*.36);
                c+=fire*(.14+.03*sin(_Time.y*6.4))*half3(1.,.264,.048);
                half2 stalls=i.ws.xz-float2(-33.747,51.879);
                stalls.x=abs(stalls.x)-2.688;
                half glow=saturate(1.-dot(stalls,stalls)*.102-.106*(i.ws.y-6.94)*(i.ws.y-6.94));
                half warmth=glow*glow+fire*fire;
                c+=smoothstep(10.72,12.53,_VillageAir.z)*warmth*(paint*half3(.833,.32,.067)+half3(.103,.039,.009));
                c += lantern*(half3(1.06,.162,.024)+n.y*half3(.16,.067,.004));
                // The paper has positive UV0.y, while the frame, cord and tassel have zero.
                c += _PaperGlow * saturate(i.paint.a) * (.3h + .7h * facing) * _PaperGlowColor.rgb;
                bool windowPaper = _HuiWindowPaper == 1. && i.paint.a > .22h && i.paint.a < .75h;
                c = HuiWindowLight(c, i.ws, n, windowPaper);
                return half4(SceneStyleAir(GradeFarTree(c,i.weave.z),i.ws),_Veil);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalValue
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalValue(Interpolators i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n=TradeNormal(i, IS_FRONT_VFACE(front,1.,-1.));
                #ifdef _GBUFFER_NORMALS_OCT
                    n=PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5));
                #endif
                return half4(n,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Depth
            #pragma fragment DepthValue
            float4 Depth(Attributes v) : SV_POSITION { return TransformWorldToHClip(Breeze(v)); }
            half DepthValue(float4 pos : SV_POSITION) : SV_Target { return pos.z; }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Shadow
            #pragma fragment ShadowValue
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            float4 Shadow(Attributes v, out float bankWind : TEXCOORD0) : SV_POSITION
            {
                // Only the raised blades have a nonzero wind weight. The soil
                // shares their mesh and tag and must continue casting shadows.
                bankWind = MeadowBank(v.hem.y) ? v.hem.x : 0.;
                float3 p=Breeze(v);
                float3 normal=TransformObjectToWorldNormal(v.normal);
                #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 light=normalize(_LightPosition-p);
                #else
                    float3 light=_LightDirection;
                #endif
                float4 pos=TransformWorldToHClip(ApplyShadowBias(p,normal,light));
                return ApplyShadowClamping(pos);
            }
            half4 ShadowValue(float bankWind : TEXCOORD0) : SV_Target { clip(.0001 - bankWind); return 0; }
            ENDHLSL
        }
    }
}
