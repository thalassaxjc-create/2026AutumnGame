Shader "Riverside/Kettle steam"
{
    SubShader
    {
        Tags { "SceneStyle"="Global" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/SceneStyle.hlsl"
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; };
            Varyings Vert(float4 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(o.ws);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float h = i.uv.y;
                float p = 12*h-t*2.7;
                float x = i.uv.x-.5 - h*(.135*sin(p)+.12*cos(h*5-t*1.34)) - .035*(1-exp(-32*h));
                float width = .022+h*.105;
                float f = exp(-x*x/(width*width));
                x += width*(1.5*sin(16*h-t*2.3));
                float wisp = exp(-3*x*x/(width*width));
                float fade = smoothstep(0,.054,h)*pow(saturate(1-h),1.24);
                half3 steam = SceneStyleTint(lerp(half3(1,.937,.823),half3(.55,.67,.84),_VillageAir.w));
                return half4(SceneStyleAir(steam * VillagePigment(),i.ws),
                         fade*(f*.33+wisp*.28)*(.84+.16*sin(p*1.8)));
            }
            ENDHLSL
        }
    }
}
