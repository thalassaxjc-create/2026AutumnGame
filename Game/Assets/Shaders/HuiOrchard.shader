Shader "GuiLian/Orchard sprays"
{
    Properties
    {
        [HideInInspector] _SrcBlend("Source", Float) = 1
        [HideInInspector] _DstBlend("Destination", Float) = 0
        [HideInInspector] _ZWrite("Depth", Float) = 1
        [HideInInspector] _Veil("Visibility", Range(0,1)) = 1
        [MainTexture] _BaseMap("Sprays", 2D) = "white" {}
        _Cutoff("Alpha Cutoff", Range(.05,.95)) = .47
        _GrassRoot("Grass Root", Color) = (.21,.41,.31,1)
        _GrassTip("Grass Tip", Color) = (.78,.94,.39,1)
        _GrassContrast("Grass leaf contrast", Range(0,1)) = .93
        _GrassNormal("Grass normal influence", Range(0,1)) = .14
        _CrownLow("Canopy Base", Color) = (.72,.76,.89,1)
        [HDR] _CrownHigh("Canopy Top", Color) = (1.1,1.075,.95,1)
        _Shade("Violet Shadow", Color) = (.49,.32,.72,1)
        _ShadeAmount("Violet Amount", Range(0,1)) = .33
        _Backlight("Warm Transmission", Color) = (1,.805,.32,1)
        _BackAmount("Transmission Amount", Range(0,1)) = .46
        [Header(Tree Canopy)]
        _CanopyGlobalLighting("树冠全局光照影响 / Canopy Global Lighting", Range(0,1)) = .65
        _LeafBrush("手绘笔触强度 / Brush Variation", Range(0,1.5)) = 1
        _LeafEdgeBrush("树冠明暗交界笔触 / Light Edge", Range(0,1.5)) = 1
        _LeafFreshness("绿树嫩色 / Leaf Freshness", Range(0,1.5)) = 1
        _LeafWarmth("绿树偏黄 / Leaf Warmth", Range(0,0.4)) = 0.17
        _LeafSaturation("绿树饱和度 / Leaf Saturation", Range(0,1)) = 0.96
        [Header(Blender Leaf Cards)]
        [NoScaleOffset] _CardMask("Leaf brush mask (R)", 2D) = "black" {}
        _CardBase("Leaf local colour", Color) = (.61961,.78039,.47843,1)
        _CardShade1("Leaf shadow 1", Color) = (.35294,.57647,.40000,1)
        _CardShade2("Leaf shadow 2", Color) = (.20392,.36863,.29804,1)
        _CardAOColor("Leaf AO colour", Color) = (.15686,.28627,.23922,1)
        _BloomAOColor("Blossom AO colour", Color) = (.416,.275,.373,1)
        _CardSoftness("Green leaf light softness", Range(0,1)) = .75
        _CardAOAmount("Baked AO strength", Range(0,1)) = .78
        _CardTransparency("Outer leaf transparency", Range(0,1)) = .055
        _CardCutoff("Leaf mask cutoff", Range(.17,.8)) = .35
        [Header(Painted Canopy)]
        _LeafSun("Sunlit Leaves", Color) = (.57,.8,.4,1)
        _LeafMid("Leaf Midtone", Color) = (.37,.62,.34,1)
        _LeafShade("Leaf Shadow", Color) = (.20,.36,.28,1)
        _BloomSun("Sunlit Blossom", Color) = (1,.78,.64,1)
        _BloomMid("Blossom Midtone", Color) = (.94,.61,.54,1)
        _BloomShade("Blossom Shadow", Color) = (.65,.40,.42,1)
        _LeafVariation("Leaf Hue and Chroma", Range(0,1)) = .38
    }
    SubShader
    {
        Tags { "SceneStyle"="Global" "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Assets/Shaders/VillageLightCookies.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/VillageAtmosphere.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CardMask); SAMPLER(sampler_CardMask);
        float _HewanLeafFrame;
        CBUFFER_START(UnityPerMaterial)
            half _Veil;
            half4 _CardBase, _CardShade1, _CardShade2, _CardAOColor, _BloomAOColor;
            half _CardAOAmount, _CardTransparency, _CardCutoff, _CardSoftness;
            half4 _GrassRoot, _GrassTip, _CrownLow, _CrownHigh, _Shade, _Backlight;
            half _Cutoff, _ShadeAmount, _BackAmount, _CanopyGlobalLighting;
            half4 _LeafSun, _LeafMid, _LeafShade, _BloomSun, _BloomMid, _BloomShade;
            half _LeafBrush, _LeafEdgeBrush, _LeafFreshness, _LeafWarmth;
            half _LeafSaturation, _LeafVariation, _GrassContrast, _GrassNormal;
        CBUFFER_END
        #include "Assets/Shaders/FarTreeTone.hlsl"
        #include "Assets/Shaders/PaintedCanopy.hlsl"
        #include "Assets/Shaders/PaintedGrass.hlsl"
        struct Inp
        {
            float3 p:POSITION;
            float3 normal:NORMAL;
            float2 uv:TEXCOORD0;
            float2 shape:TEXCOORD1; // canopy height or negative grass marker, variation
            half4 top:COLOR;
        };
        struct Leaf
        {
            float4 clipPos:SV_POSITION;
            float4 uv:TEXCOORD0;
            float3 ws:TEXCOORD1;
            half3 normal:TEXCOORD2;
            float2 shape:TEXCOORD3;
            float3 paper:TEXCOORD4; // brush coordinates, whole-tree tone
        };
        float3 BreezePosition(float3 world, Inp v, float time)
        {
            float beat = dot(world.xz,float2(.73,.27)) + time*1.47;
            float flex = v.shape.x < 0 ? .34 * v.uv.y * v.uv.y : v.top.g;
            return world + float3(sin(beat)*.10,cos(beat*1.6)*.024,sin(beat*.7)*.04)*flex;
        }

        Leaf Cut(Inp v)
        {
            Leaf o;
            float3 world = TransformObjectToWorld(v.p);
            // Match the village camera elevation without rotating the texture as the player moves.
            o.paper = float3(world.x, .83 * world.y + .56 * world.z, FarTreeTone(v.top.a));
            world = BreezePosition(world, v, _TimeParameters.x);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.shape = v.shape;
            o.ws = world;
            o.clipPos = TransformWorldToHClip(world);
            o.uv = float4(v.uv,v.top.r,v.top.b);
            return o;
        }
        // Lighting uses transferred normals. Only silhouette fading uses the
        // physical plane reconstructed from derivatives of the wind-bent card.
        void CardClip(Leaf i, bool caster)
        {
            half brush = SAMPLE_TEXTURE2D(_CardMask,sampler_CardMask,i.uv.xy).r;
            half opacity = lerp(1.h, 1.h - saturate(i.uv.z), _CardTransparency);
            if (caster)
            {
                // No view dependence or changing screen-space noise in shadow maps.
                clip(brush * opacity - _CardCutoff);
                return;
            }
            float3 face = SafeNormalize(cross(ddy(i.ws), ddx(i.ws)));
            half edge = 1.h - saturate(abs(dot(face, GetWorldSpaceNormalizeViewDir(i.ws))));
            // Keep oblique leaves visible, fading only near an edge-on view.
            half silhouette = 1.h - edge * edge * edge;
            if (_HewanLeafFrame < .5)
            {
                clip(brush * opacity * silhouette - _CardCutoff);
                return;
            }
            // Eight stratified thresholds, decorrelated across pixels and overlapping cards.
            float2 px = floor(i.clipPos.xy);
            float noise = frac(52.982 * frac(dot(px, float2(.06711056, .00583715))) + i.uv.w * 3.71);
            float threshold = frac(noise + (_HewanLeafFrame - 1) * .625);
            half coverage = smoothstep(_CardCutoff - .16h, _CardCutoff + .16h, brush) * opacity * silhouette;
            clip(coverage - max(threshold, .001));
        }

        half4 Pigment(Leaf i, bool caster)
        {
            if (i.shape.y > 2.5)
            {
                CardClip(i, caster);
                return half4(1,1,1,1);
            }
            half4 c;
            if (i.shape.x < -2.5) c = MeadowFlowers(i.uv.xy, i.shape.y);
            else if (i.shape.x < -1.5) c = MeadowSprig(i.uv.xy, i.shape.y);
            else if (i.shape.x < 0) c = PaintedGrass(i.uv.xy, i.shape.y);
            else if (i.shape.y > .5) c = CanopySpray(i.uv.xy, i.uv.w);
            else if (i.shape.y < -.5) c = half4(1,1,1,1);
            else c = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
            clip(c.a - _Cutoff);
            return c;
        }
        half3 FoliageNormal(Leaf i)
        {
            half3 n = SafeNormalize(i.normal);
            if (i.shape.x >= 0) return n;
            half flex = _GrassNormal * smoothstep(.12h,.83h,i.uv.y);
            return SafeNormalize(lerp(half3(0,1,0), n, flex));
        }
        half4 Silhouette(Leaf i):SV_Target { Pigment(i, false); return 0; }
        half4 ShadowSilhouette(Leaf i):SV_Target
        {
            // Short ground cover receives canopy shadows but does not stamp
            // thousands of tiny silhouettes into the shared shadow map.
            clip(i.shape.x);
            Pigment(i, true);
            return 0;
        }
        ENDHLSL
        Pass
        {
            Name "Leaves"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Cut
            #pragma fragment LeafColor
            #include_with_pragmas "Assets/Shaders/SceneStyleVariants.hlsl"
            #define VILLAGE_AO_FOLIAGE
            #include "Assets/Shaders/SceneStyle.hlsl"
            #include "Assets/Shaders/HewanCardLighting.hlsl"
            half4 LeafColor(Leaf i):SV_Target
            {
                half4 c = Pigment(i, false);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                // Both faces use one crown normal, independent of card orientation.
                half3 n = FoliageNormal(i);
                if (i.shape.y > 2.5)
                {
                    half3 card = CardLighting(i, n, sun);
                    if (i.shape.y < 3.5)
                        card = GreenLeafLight(card, n, sun, i.shape.x, (i.uv.w - .5h) * .32h,
                            saturate(i.uv.z) * smoothstep(.35h, .96h, i.uv.y), 0.h);
                    return half4(SceneStyleAir(GradeFarTree(card, i.paper.z), i.ws), _Veil);
                }
                bool meadow = i.shape.x < 0;
                bool canopy = abs(i.shape.y) > .5;
                // Riverbank shrubs use +/-0.75. Grass carries negative heights.
                bool tree = !meadow && abs(i.shape.y) > .875;
                half influence = tree ? saturate(_CanopyGlobalLighting) : 1.h;
                half height = smoothstep(.03h, .97h, i.shape.x);
                half3 localPaint = 0;
                half3 strokeTint = 1.h;
                half strokes = 0.h, edgeStroke = 0.h;
                half3 dye;
                if (meadow)
                {
                    dye = MeadowPigment(c, i.shape, i.ws, i.uv.z);
                }
                else if (canopy)
                {
                    half3 pigment;
                    localPaint = PaintCanopy(c, i.shape, i.paper.xy, i.uv.z, n, sun, tree, pigment, strokeTint, strokes, edgeStroke);
                    dye = tree ? pigment : localPaint;
                }
                else
                    dye = (c.rgb*half3(.88,1.,1.08)+half3(.004,.014,.013))
                        * lerp(.90h,1.14h,saturate(i.uv.z)) * lerp(_CrownLow.rgb,_CrownHigh.rgb,height);
                if (!meadow && !tree)
                {
                    // Cool the distant foliage pigment without greying out the sun and lamps.
                    half ridge = smoothstep(65.,84.,i.ws.z) * smoothstep(3.,12.,i.ws.y);
                    half garden = (1.-_VillageAir.x) * smoothstep(15.,31.,length(i.ws.xz));
                    half3 grey = dot(dye,half3(.23,.68,.09)) * half3(.427,.812,.886);
                    dye = lerp(dye, grey, .764 * max(ridge, garden));
                }
                half3 sky = half3(.41,.54,.63)*VillagePigment()*(1.-.39*_VillageAir.w);
                half3 key = .54h*sun.color*(.24h+.76h*sun.shadowAttenuation);
                // Thin overlapping sprays need weaker cast shadows, contact AO and shadow borders.
                half shadowResponse = tree ? .28h : 1.h;
                half3 original = tree ? localPaint : dye * (sky + key);
                // Break the main light band before it is quantized. Keep the transferred
                // normal for transmission, bounce and all passes outside this band.
                half3 styleNormal = n;
                if (tree && _LeafEdgeBrush > 0.h)
                {
                    half2 band = _GameSoftIllustration > .5 ? _SoftLighting.xy : _PrintLighting.xy;
                    half gap = abs(dot(n, sun.direction) - band.x);
                    half edge = 1.h - smoothstep(band.y, band.y + .14h, gap);
                    styleNormal = SafeNormalize(n + sun.direction * (edgeStroke * edge));
                }
                half3 painted = SceneStyleLight(original, dye, i.ws, styleNormal, i.clipPos,
                    meadow ? 1.h : 0.h, shadowResponse, influence);
                // Apply one shared layer of brushwork after both lighting paths, before fog.
                painted *= strokeTint;
                // +/-1 are green crowns, +/-0.75 are shrubs. Keep blooms, wood and grass unchanged.
                if (!meadow && canopy && abs(i.shape.y) < 1.5h)
                {
                    half tip = i.shape.y > 0 ? smoothstep(.32h, .94h, c.b) : 0.h;
                    painted = GreenLeafLight(painted, n, sun, i.shape.x, strokes, tip, tree ? _LeafFreshness : 0.h);
                    if (tree)
                    {
                        // Green over blue is strongest on sunlit leaves and weak in cool shade.
                        // Trade green for red at nearly constant linear luminance.
                        half daylight = saturate(_VillageLeafLight.y);
                        half warmth = _LeafWarmth * daylight;
                        painted.rg += half2(1.h, -.30h) * (max(painted.g - painted.b, 0.h) * warmth);
                        half luma = Luminance(painted);
                        painted = lerp(painted, luma.xxx, (1.h - _LeafSaturation) * daylight);
                    }
                }
                if (tree) painted = GradeFarTree(painted, i.paper.z);
                if (!meadow && !canopy)
                {
                    half ndl = dot(n, sun.direction);
                    half shadow = 1 - smoothstep(-.24h,.68h,ndl) * sun.shadowAttenuation;
                    half value = dot(painted,half3(.22h,.69h,.09h));
                    half3 violet = _Shade.rgb * value / max(.08h,dot(_Shade.rgb,half3(.22h,.69h,.09h)));
                    painted = lerp(painted, violet, shadow * _ShadeAmount * (1 - .32h * height));
                    half3 eye = GetWorldSpaceNormalizeViewDir(i.ws);
                    half rim = 1 - saturate(abs(dot(n,eye)));
                    half back = smoothstep(-.10h,.68h,-ndl) * (.18h + .82h * rim);
                    half transmission = saturate(dot(-eye,sun.direction));
                    half warmth = back * (.68h + .32h * transmission) * (.55h + .45h * sun.shadowAttenuation);
                    painted += _Backlight.rgb * sun.color * _BackAmount * warmth
                        * (.22h + .78h * height) * (.42h + .58h * sqrt(saturate(value))) * (1 - _VillageAir.w);
                }
                return half4(SceneStyleAir(painted, i.ws, influence), _Veil);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Cut
            #pragma fragment CrownNormal
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 CrownNormal(Leaf i):SV_Target
            {
                Pigment(i, false);
                half3 n = FoliageNormal(i);
                #ifdef _GBUFFER_NORMALS_OCT
                    n = PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5));
                #endif
                return half4(n,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Cut
            #pragma fragment Silhouette
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LeafMotionVertex
            #pragma fragment LeafMotionFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            Leaf LeafMotionVertex(Inp v, out float4 nowCS : TEXCOORD5, out float4 prevCS : TEXCOORD6)
            {
                Leaf o = Cut(v);
                float3 previous = mul(UNITY_PREV_MATRIX_M, float4(v.p,1)).xyz;
                previous = BreezePosition(previous, v, _LastTimeParameters.x);
                nowCS = mul(_NonJitteredViewProjMatrix, float4(o.ws,1));
                prevCS = mul(_PrevViewProjMatrix, float4(previous,1));
                return o;
            }
            float4 LeafMotionFragment(Leaf i, float4 nowCS : TEXCOORD5, float4 prevCS : TEXCOORD6) : SV_Target
            {
                Pigment(i, false);
                return float4(CalcNdcMotionVectorFromCsPositions(nowCS,prevCS),0,0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Cast
            #pragma fragment ShadowSilhouette
            float3 _LightDirection;
            Leaf Cast(Inp v)
            {
                Leaf o=Cut(v);
                o.clipPos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws,o.normal,_LightDirection)));
                return o;
            }
            ENDHLSL
        }
    }
}
