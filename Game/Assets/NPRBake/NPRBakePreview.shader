Shader "NPR Bake/Preview"
{
    Properties
    {
        [Enum(VertexR,0,VertexG,1,VertexB,2,VertexA,3,Sky,5,GroundAO,6,GroundValid,7)]
        _Mode("Channel",Float)=3
        [NoScaleOffset] _Mask("AO or World Mask",2D)="white" {}
        _MapRect("Map (Min X, Min Z, Size X, Size Z)",Vector)=(0,0,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "NPRBake.hlsl"
            struct Input
            {
                float4 pos : POSITION;
                float4 col : COLOR;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float4 col : TEXCOORD1;
                float3 world : TEXCOORD2;
            };
            sampler2D _Mask;
            float _Mode;
            float4 _MapRect;
            Varyings vert(Input i)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(i.pos);
                o.world=mul(unity_ObjectToWorld,i.pos).xyz;
                o.col=i.col;
                return o;
            }
            float4 frag(Varyings i):SV_Target
            {
                float2 st;float insideMask;
                NPRBakeUV_float(i.world,_MapRect,st,insideMask);
                float3 packedMask=tex2D(_Mask,st).rgb;
                float val=_Mode<0.5?i.col.r:(_Mode<1.5?i.col.g:(_Mode<2.5?i.col.b:i.col.a));
                if(_Mode>4.5)val=_Mode<5.5?packedMask.r:(_Mode<6.5?packedMask.g:packedMask.b);
                if(_Mode>4.5 && insideMask<0.5)return float4(1.0,0.0,0.6,1.0);
                return float4(val,val,val,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
