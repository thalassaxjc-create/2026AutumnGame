Shader "GuiLian/Orchard sprays"
{
    Properties { [MainTexture] _BaseMap("Sprays", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/VillageAtmosphere.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        struct Inp { float3 p:POSITION; float2 uv:TEXCOORD0; half4 top:COLOR; };
        struct Leaf { float4 clipPos:SV_POSITION; float4 uv:TEXCOORD0; float3 ws:TEXCOORD1; };
        Leaf Cut(Inp v)
        {
            Leaf o;
            float3 world = TransformObjectToWorld(v.p);
            float beat = dot(world.xz,float2(.73,.27)) + _Time.y*1.47;
            world += float3(sin(beat)*.10,cos(beat*1.6)*.024,sin(beat*.7)*.04)*v.top.g;
            o.ws = world;
            o.clipPos = TransformWorldToHClip(world);
            o.uv = float4(v.uv,v.top.r,v.top.b);
            return o;
        }
        half4 Pigment(Leaf i)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
            clip(c.a - .47);
            return c;
        }
        half4 Silhouette(Leaf i):SV_Target { Pigment(i); return 0; }
        ENDHLSL
        Pass
        {
            Name "Leaves"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Cut
            #pragma fragment LeafColor
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            half4 LeafColor(Leaf i):SV_Target
            {
                half4 c = Pigment(i);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 sky = half3(.41,.54,.63)*VillagePigment()*(1.-.39*_VillageAir.w);
                half3 key = .54h*sun.color*(.24h+.76h*sun.shadowAttenuation);
                half3 painted = (c.rgb*half3(.82,1.,1.17)+half3(.004,.014,.013))*(sky+key)*i.uv.z*2.17;
                // Depict distant crowns with a cooler, quieter ink behind the rooftops.
                half ridge=smoothstep(65.,84.,i.ws.z)*smoothstep(3.,12.,i.ws.y);
                half garden=(1.-_VillageAir.x)*smoothstep(15.,31.,length(i.ws.xz));
                half3 grey=dot(painted,half3(.23,.68,.09))*half3(.427,.812,.886);
                painted=lerp(painted,grey,.764*max(ridge,garden));
                return half4(VillageAir(painted,i.ws),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cut
            #pragma fragment Silhouette
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Silhouette
            float3 _LightDirection;
            Leaf Cast(Inp v)
            {
                Leaf o=Cut(v);
                o.clipPos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws,_LightDirection,_LightDirection)));
                return o;
            }
            ENDHLSL
        }
    }
}