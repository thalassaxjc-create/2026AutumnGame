#ifndef HEWAN_PAINT_INCLUDED
#define HEWAN_PAINT_INCLUDED
#include "Assets/Shaders/HuiBrush.hlsl"
TEXTURE2D(_HuiMaterials);
SAMPLER(sampler_HuiMaterials);
float _HuiRoom; // 0 inactive, 1 street, 2 home, 3 weaving studio
float _HuiKind; // tagged scene meshes only

// A reflected repeat at the edge keeps the neighbouring dyes out at grazing angles.
// Explicit derivatives follow the continuous plane, including across the folds.
half3 HuiSwatch(float2 p, float2 quadrant)
{
    float2 uv = .5*quadrant + .019 + .462*abs(frac(.5*p)*2.-1.);
    return SAMPLE_TEXTURE2D_GRAD(_HuiMaterials,sampler_HuiMaterials,uv,.462*ddx(p),.462*ddy(p)).rgb;
}
float2 HuiPlane(float3 p,half3 n)
{
    float2 wall = abs(n.x)>abs(n.z) ? p.zy : p.xy;
    return abs(n.y)>.69 ? p.xz : wall;
}
half HuiGrain(float2 p)
{
    half3 s=HuiSwatch(p*float2(.248,.457),float2(1,1));
    return clamp(dot(s,half3(1.59,2.83,.92)),.38,1.87);
}
half HuiWeft(float2 p)
{
    return clamp(dot(HuiSwatch(p*.77,float2(1,0)),half3(.65,1.12,.53)),.48,1.62);
}
half HuiLime(float2 p)
{
    half3 s=HuiSwatch(p*float2(.366,.437),float2(0,0));
    return clamp(dot(s,half3(.32,.68,.37)),.42,1.28);
}
half3 HuiRoad(half3 c,float3 p,half3 n,half stain,half dry)
{
    float2 q=HuiPlane(p,n);
    half3 swatch=HuiSwatch(q*.299+.122*stain,float2(0,1));
    half luminance=dot(c,half3(.25,.64,.11));
    half3 slate=lerp(c,luminance*half3(.988,1.,1.048),.763);
    half3 dusk=lerp(half3(.85,.918,1.03),half3(1.12,1.02,.892),stain);
    half3 tone=lerp(half3(.78,.765,.763),half3(.914,.85,.821),saturate(n.y));
    half3 grey=slate*dusk*tone*clamp(.48+1.813*dot(swatch,half3(.29,.56,.15)),.62,1.43);
    half moss=smoothstep(.59,.94,stain+.292*dry+.131*(1.-saturate(n.y)));
    return grey*lerp(half3(1,1,1),half3(.47,.697,.37),moss*.706);
}
// The shade drifts with the light and wind. Coarse branches group the fine dapple.
half3 HuiShade(half3 color,float3 ws,half3 n)
{
    float2 foot=ws.xz-_VillageOrb.xz*ws.y/max(.27,_VillageOrb.y);
    float time=_Time.y;
    float2 f=foot+.061*float2(sin(time*.91+foot.x*.79),cos(time*.6+foot.y));
    float b=HuiWash(f*float2(.183,.244));
    float d=HuiWash(f*float2(1.75,2.14)+b*3.82);
    float holes=HuiWash(f*float2(4.94,5.27)+d*1.33);
    half sun=ClearDay()*smoothstep(.16,.76,_VillageOrb.y);
    half branch=smoothstep(.392,.696,b);
    half fleck=smoothstep(.416,.598,.69*d+.31*holes);
    return color*lerp(half3(1.043,1.013,.972),half3(.504,.614,.764),
                 branch*(.49+.51*fleck)*sun*smoothstep(-.33,.49,n.y));
}
half HuiBars(float p,float w)
{
    float a=abs(frac(p+.5)-.5);
    float aa=clamp(fwidth(p)*.53,.007,.33);
    return smoothstep(w-aa,w+aa,a);
}
half3 HuiInterior(half3 color,float3 ws,half3 n)
{
    bool shop = _HuiRoom>2.5;
    float wall = shop ? 9.57 : (ws.z>7. ? 14.63 : ws.z<-7.? -7.34 : 6.65);
    float h=wall-ws.z;
    float slide=h*lerp(-.63,.705,smoothstep(2.,12.,_VillageAir.z));
    float x=ws.x+slide;
    float u= shop ? frac((x+12.6)/5.06+.5)*5.06-2.53 :
        (wall>10.?x:wall<0.?x+4.21:abs(x)-5.14);
    float reach=h+ws.y*1.69;
    half pane=(1.-smoothstep(1.014,1.287,abs(u)))*smoothstep(.02,1.58,reach)*(1.-smoothstep(5.5,6.38,reach));
    half slats = HuiBars(u*1.656,.042)*HuiBars(reach*.648,.044);
    half bamboo=HuiBars(reach*4.18,.125);
    half light=ClearDay()*step(abs(ws.x),shop?14.84:8.9)*pane*slats*(.54+.46*bamboo)*smoothstep(.21,.77,n.y);
    half night=_VillageAir.w;
    float2 p=HuiPlane(ws,n);
    half3 pigment=lerp(half3(1.0,1.,1.),half3(.44,.58,.83),night);
    half ambient=.824+.16*HuiWash(p*.493);
    color*=pigment*ambient;
    color+=light*(color*half3(.927,.606,.171)+half3(.15,.083,.027));
    // Paper lanterns cast amber pools on the boards, beyond the bars of daylight.
    float lampX=shop ? abs(frac((ws.x+10.659)/5.06+.5)-.5)*5.06 :
        abs(wall>10.?ws.x-1.615:wall<0.?ws.x+2.595:abs(ws.x-1.615)-5.135);
    half amber=saturate(1.-.069*(lampX*lampX+(h-.91)*(h-.91))-.039*(ws.y-1.97)*(ws.y-1.97));
    color+=smoothstep(10.88,12.51,_VillageAir.z)*amber*amber*(color*half3(1.52,.64,.211)+half3(.129,.043,.009));
    return color;
}
// One sky, key light and penumbra for all three market stalls. Each shop
// still supplies its own painted surface, contact shadows and local lamps.
half3 HuiTradeLight(half3 n, half3 sunDirection, half3 sunColor, half shadow, half tooth)
{
    half coverage=smoothstep(-.12,.61,dot(n,sunDirection)+.12*tooth);
    half3 sky=lerp(half3(.285,.188,.168),half3(.527,.587,.636),saturate(.58+.45*n.y));
    half3 ambient=sky*lerp(half3(1,1,1),VillagePigment(),.74)*(1.-.39*_VillageAir.w);
    return ambient+sunColor*coverage*(.17+.49*shadow);
}

half3 HuiTrade(half3 color,half3 dye,float3 ws,half3 n)
{
    if (_HuiRoom<.5) return color;
    float2 p=HuiPlane(ws,n);
    half wood=smoothstep(.014,.087,dye.r-dye.b)*smoothstep(.008,.064,dye.g);
    half cloth=smoothstep(.018,.078,dye.b-dye.r);
    half plaster=smoothstep(.37,.727,dye.g);
    wood*=1.-smoothstep(.251,.561,dye.g);
    half grain=HuiGrain(p);
    half linen=HuiWeft(p);
    half lime=HuiLime(p);
    color*=1.+(grain-1.)*wood*.655+(linen-1.)*cloth*.8+(lime-1.)*plaster*.713;
    if (_HuiRoom>1.5) return HuiInterior(color,ws,n);
    return HuiShade(color,ws,n);
}
#endif
