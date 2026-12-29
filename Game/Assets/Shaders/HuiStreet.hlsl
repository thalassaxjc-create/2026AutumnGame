#ifndef HUI_MASONRY_INCLUDED
#define HUI_MASONRY_INCLUDED
#include "Assets/Shaders/HuiMaterials.hlsl"
#include "Assets/Shaders/HuiWindows.hlsl"
#include "Assets/Shaders/PaintedMeadow.hlsl"

// Pigments are linear. A continuous field crosses the joints of a wall. Brush
// direction follows the wall, but the more open texture of paving lies flat.
// Keep a branch attached to its node. Flexibility increases from the joint to the
// tip; the entire cane leans with the gust before its finer leaves respond.
float3 GroveWind(float3 local, float weight)
{
    float3 ws = TransformObjectToWorld(local);
    float h = max(0.,local.y)*.123;
    float beat = dot(ws.xz,float2(.48,.32)) + _Time.y*1.21;
    float sway = sin(beat)+.28*sin(1.78*beat+.72*ws.y);
    float flex = max(0.,weight-h*h);
    float3 bend=float3(.138*sway,0.,.072*cos(beat*.93))*h*h
               +float3(.059*sway,.074*sin(beat*2.81+ws.y),.043*cos(beat*2.31))*flex;
    return mul((float3x3)GetWorldToObjectMatrix(),bend);
}
half MeadowCoverage(float3 ws, half3 n)
{
    return (1.-smoothstep(3.5,7.,ws.y)) * smoothstep(.48,.89,n.y);
}

// HewanScenery tags green and spotted bamboo leaves as 7 and 9. Stems keep full shadows.
half HuiLeafShadowResponse()
{
    return (_HuiKind == 7. || _HuiKind == 9.) ? clamp(_BambooLeafShadowStrength, .1h, 1.h) : 1.h;
}

// Match the same tagged surfaces and slope blend as HuiStreetAlbedo.
half MeadowSurface(float3 ws, half3 n)
{
    if (_HuiRoom != 1.) return 0.h;
    if (_HuiKind == 10.) return 1.h;
    return _HuiKind == 2. ? MeadowCoverage(ws, n) : 0.h;
}

// Author surface colours before either palette evaluates sun, sky and lamps.
// Replacing the lit result here would erase coloured light and cast shadows.
half3 HuiStreetAlbedo(half3 dye, float3 ws, half3 n, float2 uv)
{
    half3 color = dye;
    if (_HuiRoom<.5)
    {
        // In the Scene view the courtyard atlas identifies the paving before
        // HewanScenery assigns street and stair tags at runtime.
        #if defined(_PRINT_VERTEX_COLOR)
        if (_Plot.z > 0 && _Plot.w > 0) return HuiPavingFinish(color, ws.xz, n.y);
        #endif
        return color;
    }
    if (_HuiRoom>1.5) return color*lerp(1.,HuiGrain(HuiPlane(ws,n)),.47*saturate((dye.r-dye.b)*5.)*(1.-smoothstep(.282,.522,dye.g)));
    if (_HuiKind==3.)
    {
        float2 flow=ws.xz*float2(1.39,1.13)+float2(.07,.426)*_Time.y;
        float ripple=HuiWash(flow*float2(1.8,3.92)+HuiWash(flow*.31)*1.54);
        float shade=HuiWash(ws.xz*.254+ripple*.113);
        half gleam=smoothstep(.79,.957,ripple)*smoothstep(.355,.78,shade);
        half3 river=lerp(half3(.017,.136,.148),half3(.131,.352,.301),shade);
        half3 water=lerp(color*half3(.32,.525,.641),river,.711);
        return water*(.903+.207*ripple)+half3(.271,.377,.27)*gleam;
    }
    if (_HuiKind == 1. || _HuiKind == 12.)
        return HuiPaving(color, ws, n, _HuiKind == 12. ? 1.h : 0.h);
    if (_HuiKind>=6.)
    {
        float2 q=HuiPlane(ws,n);
        float v=HuiWash(q*float2(.713,.838));
        float brush=HuiWash(q*float2(8.,2.9));
        if (_HuiKind==11.) return half3(.161,.076,.031)*HuiGrain(q);
        if (_HuiKind==10.)
            return MeadowWash(ws);
        bool spotted=_HuiKind==8. || _HuiKind==9.;
        if (_HuiKind==6. || _HuiKind==8.)
        {
            half3 low=spotted?half3(.086,.038,.078):half3(.023,.091,.046);
            half3 top=spotted?half3(.393,.221,.243):half3(.297,.427,.119);
            half grain=HuiWash(float2((ws.x-ws.z*.5)*31.4,ws.y*1.64));
            half value=saturate((uv.x-.41)*1.19+.116*(v-.5)+.16*(grain-.52));
            half3 tint=lerp(low,top,value);
            tint=lerp(tint,half3(.536,.585,.273),.62*smoothstep(.94,1.24,uv.x));
            if (spotted) tint*=1.-.58*smoothstep(.519,.793,brush+.218*v);
            return lerp(color*.672,tint,.78);
        }
        half3 shadeLeaf=spotted?half3(.046,.023,.087):half3(.009,.059,.047);
        half3 newLeaf=spotted?half3(.292,.144,.283):half3(.102,.268,.093);
        half3 edge=spotted?half3(.509,.322,.451):half3(.416,.551,.185);
        half light=saturate(uv.x*.827+.18*v+.12*brush+.135*saturate(n.y)-.128);
        // Soften the fine brushwork and bright tips as the leaf fans recede.
        half farLeaf=smoothstep(15.,34.,distance(_WorldSpaceCameraPos,ws));
        half wash=uv.x*.827+.20*v+.135*saturate(n.y)-.078;
        light=lerp(lerp(light,wash,.64h),.45h,.48h*farLeaf);
        half3 green=lerp(shadeLeaf,newLeaf,smoothstep(.05,.73,light));
        green=lerp(green,edge,smoothstep(.643,1.,light));
        return green*.87+color*.175;
    }
    if (_HuiKind==2.)
    {
        float broad=HuiWash(ws.xz*.088);
        float clump=HuiWash(ws.xz*.712+broad);
        float growth=HuiWash(ws.xz*3.1+clump);
        half3 c=color*lerp(half3(.459,.714,.782),half3(.908,.948,.759),broad);
        c*=.76+.31*clump+.123*growth;
        // Preserve the atmospheric mountain colours above the grassy terraces.
        half turf = MeadowCoverage(ws, n);
        if (turf >= .999) return MeadowWash(ws);
        half high=smoothstep(3.,17.,ws.y);
        c=lerp(c,c*half3(.28,.68,.98)+half3(.035,.081,.092),high);
        if (turf > 0) c = lerp(c, MeadowWash(ws), turf);
        return c;
    }
    if (_HuiKind==4.) return color*half3(.61,.645,.711)*(.35+.65*HuiGrain(HuiPlane(ws,n)));

    half value = dot(dye, half3(.26,.65,.09));
    half up = smoothstep(.61,.96,n.y);
    half wall = 1.-smoothstep(.15,.48,abs(n.y));
    half leaf = smoothstep(.0,.072,dye.g-dye.r) * smoothstep(.02,.12,dye.g-dye.b);
    half blue = smoothstep(.012,.16,dye.b-dye.r);
    half stone = up * smoothstep(.18,.44,value) * smoothstep(-.01,.095,dye.r-dye.b);
    half plaster = wall * smoothstep(.45,.71,value) * (1.-smoothstep(.21,.48,dye.r-dye.b));
    half tile = (1.-smoothstep(.12,.34,value)) * smoothstep(-.037,.056,dye.b-dye.r)
              * (1.-leaf) * smoothstep(.008,.052,value);
    half cedar = wall * smoothstep(.076,.26,dye.r-dye.g) * (1.-smoothstep(.26,.51,value));
    float2 horizon = float2(ws.x-.43*ws.z,ws.y+.067*ws.x);
    float2 paper = lerp(horizon,ws.xz+ws.y*.12,up);
    float stain = HuiWash(paper*float2(1.12,1.82));
    float tooth = HuiTooth(paper*.57+stain*.18);
    float width = max(length(ddx(paper)),length(ddy(paper)));
    float detail = 1.-smoothstep(.047,.18,width);
    float fleck = HuiWash(paper*float2(12.6,22.2)+stain*2.4);
    half dry = (smoothstep(.66,.86,fleck)+smoothstep(.65,.96,stain))*.5h*detail;
    half3 paperTint = lerp(half3(.77,.88,.97),half3(1.08,1.005,.85),saturate(.21+.68*stain+.30*n.y));
    half sun = saturate(.68h+.42h*dot(n,_VillageOrb.xyz));
    half3 c = color;

    // Lime plaster keeps the light. Broken, rain-washed patches sit on the bottom courses.
    float relHeight = max(0.,ws.y-GetObjectToWorldMatrix()._m13);
    half skirt = 1.-smoothstep(.08,.82,relHeight+.34*(stain-.54)+tooth*.15);
    half3 lime = color*lerp(half3(.78,.86,.9),half3(1.08,1.04,.97),sun)
                 +half3(.051,.048,.039);
    lime *= lerp(half3(1.,1.,1.),half3(.59,.68,.67),skirt*(.55+stain*.45));
    c = lerp(c,lime,plaster);
    // Slate-grey glaze. Reserve thin warm edges for the ridges catching sun.
    half3 glaze = color*half3(.685,.80,.89)+half3(.009,.019,.029);
    glaze += half3(.044,.034,.023)*dry*sun;
    c = lerp(c,glaze,tile*.88);
    c *= 1.+cedar*(half3(.049,-.028,-.085)+.18*tooth-.20*skirt);

    // Scuffs on warm paving, and isolated moss in the cooler, darker stones.
    half damp = stone*smoothstep(.59,.86,stain);
    half moss = dry*damp*(1.-smoothstep(.26,.55,dye.r-dye.b));
    c *= lerp(half3(1.,1.,1.),paperTint,.29*stone+.23*plaster);
    c *= 1.-damp*half3(.105,.086,.061);
    c = lerp(c,c*half3(.537,.749,.435),moss*.69);
    c += dry*stone*half3(.038,.029,.015);

    // Sunlit tips read as new growth. A cool underpaint holds the canopy together
    // without tinting crimson leaves, flowers, the turquoise river or the sky.
    half tips = smoothstep(.21,.81,dye.g)*smoothstep(-.47,.88,n.y+tooth*.44);
    half3 pine = lerp(half3(.48,.71,.89),half3(1.045,.936,.865),tips);
    half3 foliage = color*pine + lerp(half3(.009,.029,.035),half3(.06,.054,.013),tips);
    foliage += dry*tips*half3(.083,.061,.029);
    c = lerp(c,foliage,leaf*.92);
    half textureWeight = saturate(.08+.12*plaster+.16*stone+.10*tile+.12*leaf);
    c *= 1.+(tooth*.8+(stain-.50)*.35)*textureWeight;
    float2 plane=HuiPlane(ws,n);
    half rough=HuiLime(plane);
    half grain=HuiGrain(plane);
    half whiteWall=wall*smoothstep(.35,.78,value);
    c=lerp(c,c*half3(.882,.976,1.14)*(.267+.735*rough),whiteWall*.915);
    c*=lerp(1.,.447+.553*grain,saturate(cedar+tile*.47));
    if (_HuiKind==5.)
    {
        // The yellow cotton awning belongs to the workshop's imported house mesh.
        half cotton=up*smoothstep(.164,.43,dye.r-dye.b)*smoothstep(.22,.472,dye.g);
        c=lerp(c,c*half3(.773,.746,.753)*(.28+.72*HuiWeft(plane)),cotton);
        half moss=smoothstep(.52,.91,stain+.14*dry)*skirt;
        c*=lerp(half3(.984,1.,1.),half3(.38,.58,.412),moss);
    }
    return lerp(max(c,0.),color,blue*(1.-tile)*.622);
}

// Only local lighting effects belong after global lighting. Dapple modulates
// the incoming light without repainting its hue.
half3 HuiStreetLight(half3 color, float3 ws, half3 n, float2 atlasUV)
{
    if (_HuiRoom < .5) return color;
    if (_HuiRoom > 1.5) return HuiInterior(color, ws, n);
    if (_HuiKind == 3. || _HuiKind == 10. || _HuiKind == 11.) return color;
    half amount = (_HuiKind == 1. || _HuiKind == 12.) ? .15h : 1.h;
    if (_HuiKind == 2.) amount = 1.h - MeadowCoverage(ws, n);
    if (amount <= 0) return color;
    // Simulated dapple should stay fainter than the real cast shadows.
    half response = HuiLeafShadowResponse();
    color = lerp(color, HuiShade(color, ws, n), amount * response * response);
    bool paper = _HuiWindowPaper > 1.5 && all(atlasUV > .25) && all(atlasUV < .5);
    return HuiWindowLight(color, ws, n, paper);
}

half3 HuiStreetLight(half3 color, float3 ws, half3 n)
{
    return HuiStreetLight(color, ws, n, float2(0, 0));
}
#endif
