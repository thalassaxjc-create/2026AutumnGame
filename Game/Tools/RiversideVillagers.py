"""Blender 5.1 | blender -b --factory-startup -t 3 -P Tools/RiversideVillagers.py -- <work folder>
Run Unity's RiversideCastBuilder.Build after export. Source measurements are in the
artists' front-view coordinate system (x, down, towards viewer). All meshes, rigs
and clips are built here, without requiring the reference drawings at build time.
"""
import bpy, bmesh, sys, math, os
from math import pi, tau, cos, sin, sqrt, atan2, radians
from pathlib import Path
from mathutils import Vector, Quaternion
from collections import defaultdict
from array import array

OUT=Path(__file__).resolve().parents[1]/'Assets/Art/Characters/Villagers'
if '--staging' in sys.argv:OUT=Path(sys.argv[sys.argv.index('--staging')+1]).resolve()
WORK=Path(sys.argv[sys.argv.index('--')+1]).resolve()
WORK.mkdir(exist_ok=True, parents=True)
palette={}
SIDES=(-1,1)
ink='271b23'
gold='efb454'
cream='ffe5a3'
white='fffdf2'
skin='efb780'
eye='201619'
def clamp(x,a=0,b=1):return max(a,min(b,x))
def power(x,p):return math.copysign(abs(x)**p,x)
def xyz(p):return Vector(((p[0]-mid)*unit,-p[2]*unit,(floor-p[1])*unit))
def lerp(a,b,t):return tuple(x+(y-x)*t for x,y in zip(a,b))
def smooth(a,steps=3,loop=False):
    pts=list(map(Vector,a))
    result=[]
    for i in range(len(pts) if loop else len(pts)-1):
        p=pts[i];q=pts[(i+1)%len(pts)]
        u=(q-pts[i-1 if i or loop else 0])*.5
        v=(pts[(i+2)%len(pts) if loop else min(i+2,len(pts)-1)]-p)*.5
        for k in range(steps):
            t=k/steps
            result.append(tuple(p+(q-p)*t*t*(3-2*t)+t*(1-t)*((1-t)*u-t*v)))
    if not loop:result.append(tuple(pts[-1]))
    return result

# One colour ramp atlas and a single skinned draw per villager. The U coordinate
# supplies the local tint at seams, rolled edges, undersides and embroidered hems.
def vertex(p,tint=1):
    idx=len(verts)
    verts.append(xyz(p));tints.append(tint)
    for name,w in (weights(p) if callable(weights) else [(weights,1)]):
        if w>1e-5: groups[name].append((idx,w))
    return idx

def poly(indices,color):
    faces.append(indices);colors.append(palette.setdefault(color,len(palette)))
def join(r1,r2,col):
    for i in range(len(r1)):poly((r1[i-1],r1[i],r2[i],r2[i-1]),col)
def close(r,p,col,t=1):
    v=vertex(p,t)
    for i in range(len(r)):poly((r[i-1],r[i],v),col)
def bind(b):
    global weights
    weights=b
def chain(joints,r=24):
    def blend(p):
        name=joints[0]
        for y,nextname in joints[1:]:
            if p[1]<y-r:return [(name,1)]
            if p[1]<y+r:
                t=(p[1]-y+r)/(2*r)
                return [(name,1-t),(nextname,t)]
            name=nextname
        return [(name,1)]
    return blend
def sec(row):
    return (row[0],row[1],row[2],row[3] if len(row)>3 else mid,row[4] if len(row)>4 else 0)
def section(profile,y):
    if y<=profile[0][0]:return sec(profile[0])
    for a,b in zip(profile,profile[1:]):
        if y<=b[0]:return lerp(sec(a),sec(b),(y-a[0])/(b[0]-a[0]))
    return sec(profile[-1])
def surface(profile,e=1):
    def depth(x,y):
        _,rx,rd,cx,cz=section(profile,y)
        return cz+rd*max(.0002,1-abs((x-cx)/rx)**(2/e))**(e/2)
    return depth
def loft(profile,col,e=1,n=32,dye=None,warp=None,fold=0):
    for i,row in enumerate(profile):
        y,rx,rd,x,z=sec(row)
        ring=[]
        for j in range(n):
            a=j*tau/n
            ripple=1+fold*(.5*sin(8*a)+.32*cos(11*a))
            p=(x+rx*power(sin(a),e)*ripple,y,z+rd*power(cos(a),e)*ripple)
            t=dye[i] if dye else 1
            ring.append(vertex(warp(p,a,i) if warp else p,t*(1+fold*1.35*sin(8*a))))
        if i==0:close(ring,(x,y,z),col,.84)
        else:join(last,ring,col)
        last=ring
    close(last,(x,y,z),col,.78)
    return surface(profile,e)
def ball(p,r,col,n=16,k=10,e=1,tilt=0,shade=.87):
    x,y,z=p
    w,h,d=r if isinstance(r,tuple) else (r,r,r)
    rows=[(y+h*power(-cos(i*pi/k),e),w*power(sin(i*pi/k),e),d*power(sin(i*pi/k),e),x,z) for i in range(1,k)]
    def bend(p,a,i):
        u,v=p[0]-x,p[1]-y
        return (x+cos(tilt)*u-sin(tilt)*v,y+sin(tilt)*u+cos(tilt)*v,p[2])
    loft(rows,col,e,n,[shade+(1.04-shade)*min(1,(k-i)/(k*.52)) for i in range(1,k)],bend if tilt else None)
def rope(path,r,col,n=9,sub=1,flat=1):
    pts=[(*p, r if isinstance(r,(int,float)) else r[i]) for i,p in enumerate(path)]
    if sub>1:pts=smooth(pts,sub)
    guide=Vector((0,0,1))
    for i,row in enumerate(pts):
        p=Vector(row[:3]);rad=max(.18,row[3])
        axis=(Vector(pts[min(i+1,len(pts)-1)][:3])-Vector(pts[max(0,i-1)][:3])).normalized()
        if abs(guide.dot(axis))>.987:guide=Vector((1,0,0)) if abs(axis.x)<.85 else Vector((0,1,0))
        a=axis.cross(guide).normalized();guide=a.cross(axis).normalized()
        ring=[vertex(p+rad*(a*cos(j*tau/n)+guide*flat*sin(j*tau/n)),1-.07*(1-sin(j*tau/n))) for j in range(n)]
        if not i:close(ring,p,col)
        else:join(last,ring,col)
        last=ring
    close(last,p,col,.8)
def point(f,x,y,h):
    return (x,y,(f(x,y) if callable(f) else f)+h)
def line(f,arr,r,col,h=4,sub=3,n=8):
    if sub>1:
        pts=smooth([(x,y,r if isinstance(r,(float,int)) else r[i]) for i,(x,y) in enumerate(arr)],sub)
        arr=[(x,y) for x,y,_ in pts];r=[t for _,_,t in pts]
    rope([point(f,x,y,h) for x,y in arr],r,col,n,flat=.59)
def patch(f,arr,col,h=3,puff=5,center=None,sub=1,edge=None,bevel=.1):
    if sub>1:arr=smooth(arr,sub,True)
    cx,cy=center or tuple(sum(a)/len(a) for a in zip(*arr))
    # A sculpted closed applique, with a recessed colour around its bevel.
    for i,(s,d,t) in enumerate(((.96,-max(3,puff*.25),.72),(1,0,.82),(1-bevel,puff*.45,1),(.58,puff*.88,1.04),(.25,puff,1.02))):
        ring=[vertex(point(f,cx+(x-cx)*s,cy+(y-cy)*s,h+d),t) for x,y in arr]
        if i==0:close(ring,point(f,cx,cy,h-max(4,puff*.3)),col,.6)
        else:join(last,ring,edge if edge and i<=2 else col)
        last=ring
    close(ring,point(f,cx,cy,h+puff),col,1.02)
def oval(f,x,y,w,b,col,h=4,puff=4,angle=0,e=1,edge=None,n=20):
    def pt(a):
        u=w*power(cos(a),e);v=b*power(sin(a),e)
        return (x+cos(angle)*u-sin(angle)*v,y+sin(angle)*u+cos(angle)*v)
    patch(f,[pt(i*tau/n) for i in range(n)],col,h,puff,edge=edge)
def leaf(f,x,y,w,b,a,col,h=4):
    u,v=cos(a),sin(a)
    arr=[(x+i*w*u-j*b*v,y+i*w*v+j*b*u) for i,j in [(-1,0),(-.5,-.66),(0,-1),(.5,-.66),(1,0),(.5,.66),(0,1),(-.5,.66)]]
    patch(f,arr,col,h,4)
    line(f,[arr[0],(x,y),arr[4]],[.5,1.6,.5],'947339',h+4,2,6)
def stud(p,r,col):
    ball(p,r,col,10,7)
def stripe(path,r,col):rope(path,r,col,10,3)
def off(f,d):return lambda x,y:f(x,y)+d
def hairline(prof,front,back,col,glint,lock=0):
    # Fit the cap to the cranium. Front edge follows a hand-drawn fringe.
    n=48
    def fringe(x):
        for a,b in zip(front,front[1:]):
            if a[0]<=x<=b[0]:return a[1]+(b[1]-a[1])*(x-a[0])/(b[0]-a[0])
        return front[0 if x<front[0][0] else -1][1]
    paths=[]
    for j in range(n):
        a=tau*j/n
        y=fringe(mid+sin(a)*prof[len(prof)//2][1])
        y+=clamp((.24-cos(a))*2.3)*(back-y)
        path=[]
        for k in range(13):
            t=k/12; yy=prof[0][0]+(y-prof[0][0])*t
            _,rx,rd,x,z=section(prof,yy)
            b=lock*cos(12*a+.3*cos(pi*t))*sin(pi*t)
            path.append((x+(rx+11+b)*power(sin(a),face_exp),yy-13*(1-t),z+(rd+12+b)*power(cos(a),face_exp)-6))
        paths.append(path)
    for i,row in enumerate(zip(*paths)):
        ring=[vertex(p,1.08-.24*(i/12)**2) for p in row]
        if i:join(last,ring,col)
        else:close(ring,(mid,prof[0][0]-13,0),col)
        last=ring
    close(last,(mid,back-70,-10),col,.6)
    for j in [9,13,16,20,24,28,32,35,39]:
        rope(paths[j][4:12],[.25,2,3,3,3,2,2,.25],glint,6,flat=.7)
def face(prof,col,e=.78):
    global face_exp,skin
    bind("head");face_exp=e;skin=col
    return loft(prof,col,e,48,[.78 if i<2 else .88 if i==len(prof)-1 else 1 for i in range(len(prof))])
def ear(x,y,s):
    ball((x,y,3),(45,34,25),skin,18,12,tilt=-s*.42)
    ball((x+s*6,y,24),(25,20,6),'d78462',14,10,tilt=-s*.5)
    line(29,[(x+17*s,y+2),(x+14*s,y-9),(x+3*s,y-9),(x-6*s,y+4)],[.6,3,4,1],'ac5640',2)
def blush(f,x,y,w=40,col='eb9976'):
    oval(f,x,y,w,w*.42,col,3,2)
    for i in [-1,0,1]:line(f,[(x+i*10-3,y+5),(x+i*10+4,y-6)],1.55,'cf7258',5.4,1,6)
def iris(f,x,y,w,b,base,pupil,high,slant=0):
    oval(f,x,y,w,b,ink,5,2,slant,.84)
    oval(f,x,y,w*.89,b*.89,base,8,1.7,slant,.85)
    oval(f,x,y-b*.29,w*.68,b*.59,pupil,11,1.6,slant)
    oval(f,x+w*.04,y-b*.43,w*.33,b*.41,eye,14,1.5)
    oval(f,x-w*.23,y+b*.5,w*.45,b*.18,high,12,1.3,.1)
    oval(f,x-w*.27,y-b*.54,w*.24,min(w*.27,b*.24),white,18,1)
    oval(f,x+w*.48,y+b*.17,w*.1,w*.1,white,14,1,n=10)
def side(s):return '.L' if s==1 else '.R'
def arm(s,path,r,cloth,cuff=None,band=0,glove=None,bare=False):
    # Connected bent sleeves, padded cuffs and separate mitten fingers.
    a,b,c=path
    bind('arm'+side(s))
    ball(a,(r[0]*1.12,r[0]*1.11,r[0]*1.04),skin if bare else cloth,18,10)
    bind(chain(['arm'+side(s),(b[1],'forearm'+side(s)),(c[1],'hand'+side(s))],29))
    if bare:
        rope([a,b,c],[r[0],r[1],r[2]*.92],skin,16,3)
    else:
        rope([a,b,c],r,cloth,18,4)
        if cuff:
            t=band/math.dist(b,c)
            rope([lerp(b,c,1-t),lerp(b,c,1-t*.94),lerp(b,c,.99),lerp(b,c,1.03)],
                [r[2]+3,r[2]+4,r[2]+4,r[2]+3],cuff,18)
    x,y,d=c;w=r[2]*(1.01 if bare else .84);cc=glove or skin
    bind('hand'+side(s))
    ball((x+3*s,y+w*.36,d),(w,w*.89,w*.77),cc,16,10,.87,tilt=s*.2)
    for i in [-1,0,1]:
        xx=x+s*(.11+.56*i)*w
        rope([(xx,y+w*.58,d+4),(xx+(s*i*.16)*w,y+w*.99,d+8),(xx+s*(.24+.22*i)*w,y+w*(1.45 if i==0 else 1.18),d+11)],
             [w*.38,w*.34,w*.19],cc,10,2)
        stud((xx+s*(.24+.22*i)*w,y+w*(1.45 if i==0 else 1.18),d+11),w*.19,cc)
def feet(s,x,y,w,col,pants,topy,legw,footd=0,sole='32242a'):
    bind(chain(['thigh'+side(s),((topy+y)*.5,'shin'+side(s)),(y,'foot'+side(s))],20))
    loft([(topy,legw,legw*1.2,x-s*5),(topy+36,legw*1.02,legw*1.3,x-s*5),((topy+y)*.5,legw*.94,legw*1.12,x),(y-7,w*.71,w*.89,x),(y+8,w*.68,w*.77,x)],pants,.85,20,[.73,.9,1,.98,.79])
    bind('foot'+side(s))
    loft([(y-10,w*.64,w*.79,x,footd),(y,w*.78,w*.92,x,footd+3),(floor-19,w,1.29*w,x+9*s,footd+21),(floor-7,w*1.03,w*1.28,x+10*s,footd+22),(floor-4,w,1.21*w,x+10*s,footd+22)],col,.83,22,[.79,.98,1,.9,.72])
    loft([(floor-10,w*1.025,w*1.28,x+10*s,footd+22),(floor-4,w*1.03,w*1.3,x+10*s,footd+22),(floor,w*.96,w*1.26,x+10*s,footd+21)],sole,.81,22)
def torso(prof,col,e=.85,fold=.009):
    bind(chain(['pelvis',(hip-72,'spine'),(chest,'chest')],36))
    return loft(prof,col,e,40,fold=fold)
def neck(y,col,r=42):
    bind('neck')
    loft([(y-46,r,r),(y+52,r*.88,r*.91)],col,1,20,[.69,.93])

def configure(mx,top,base,chin,pelvis,leg,ankle,armPath):
    global mid,unit,floor,hip,chest,arms,bones
    mid=mx;floor=base;unit=2/(base-top);hip=pelvis;chest=chin+71;bones={}
    def bone(label,parent,a,b):bones[label]=(parent,xyz(a),xyz(b))
    spine=(mx,pelvis-72,0)
    bone('root',None,(mx,base,0),(mx,base-70,0))
    bone('pelvis','root',(mx,pelvis,0),spine)
    bone('spine','pelvis',spine,(mx,chest,0))
    bone('chest','spine',(mx,chest,0),(mx,chin+23,0))
    bone('neck','chest',(mx,chin+23,0),(mx,chin-22,0))
    bone('head','neck',(mx,chin-22,0),(mx,top,0))
    arms={}
    for s in SIDES:
        arms[s]=a,b,c=[(mx+dx*s,y,d) for dx,y,d in armPath]
        sx=side(s)
        bone('arm'+sx,'chest',a,b);bone('forearm'+sx,'arm'+sx,b,c)
        bone('hand'+sx,'forearm'+sx,c,(c[0],c[1]+45,c[2]+4))
        x=mx+s*leg;k=(x,(pelvis+ankle)/2,8);f=(x,ankle,0)
        bone('thigh'+sx,'pelvis',(x-s*5,pelvis,0),k)
        bone('shin'+sx,'thigh'+sx,k,f)
        bone('foot'+sx,'shin'+sx,f,(x,base-14,82))
def extra(label,start,end,parent='head'):
    bones[label]=(parent,xyz(start),xyz(end))
    bind(label)
def hoop(p,r,t,col,flatten=1):
    x,y,d=p
    rope([(x+r*cos(i*tau/36),y+flatten*r*sin(i*tau/36),d) for i in range(37)],t,col,10)
def night():
    configure(672,310,1257,695,998,71,1219,[(95,764,0),(153,880,8),(185,1032,26)])
    navy='282b43';shade='161928';shine='505473';rim='d6d2ca'
    prof=[(327,24,28),(350,112,92),(403,183,154),(468,210,179),(538,216,185),(610,205,173),(674,171,147),(709,100,114),(718,44,65)]
    f=face(prof,'e8ac64',.83)
    ear(859,569,1)
    # Wound hood with a slanted top and a long bias cut across the forehead.
    hood=loft([(310,26,23,658),(324,96,98,655),(355,165,148,651),(397,205,183,654),(455,224,199,659),(513,233,205,663),(555,226,196,666)],navy,.79,48,[1.03,1.04,1.03,1,.98,.94,.78],
       lambda p,a,i:(p[0],p[1]-(i/6)*sin(a)*40-26*max(0,cos(a))*(i/6),p[2]))
    loft([(488,227,154,667,-48),(575,217,134,664,-51),(656,202,124,666,-46),(706,145,89,666,-37)],shade,.84,40)
    patch(f,[(449,535),(523,492),(617,485),(667,512),(627,588),(565,654),(499,663),(443,624)],shade,22,28,(545,555),2)
    patch(f,[(460,542),(536,496),(606,496),(654,511),(612,586),(556,636),(502,640),(448,614)],navy,34,25,(550,553),2)
    line(f,[(471,625),(526,650),(580,640),(626,588)],[1,3,3,1],rim,48,4)
    # Wrapped headband follows the outer skull, not the eye plane.
    band=[(447,588,102),(509,524,197),(577,504,230),(654,508,228),(744,477,215),(828,431,175),(864,408,108)]
    rope(band,[23,22,20,20,23,26,16],shade,13,4,.75)
    rope([(x,y+5,z+12) for x,y,z in band],16,navy,12,4,.84)
    rope([(x,y-8,z+20) for x,y,z in band],[1,3,3,3,3,3,1],rim,7,4)
    rope([(459,484,126),(516,456,170),(616,429,198)],[.7,3,.5],shine,7,4)
    extra('brow.L',(760,540,f(760,540)),(760,515,f(760,540)))
    line(f,[(725,551),(745,535),(776,532),(794,538)],[5,14,10,1],eye,7)
    bind('head')
    patch(f,[(718,591),(752,569),(829,546),(810,597),(777,602)],'fff1d8',6,1)
    iris(f,794,576,19,26,'979548','47451c','dacc60',.19)
    line(f,[(708,596),(766,566),(829,545)],[2,6,4],eye,22)
    line(f,[(755,610),(780,604),(808,601)],[.5,3,1],eye,12)
    line(f,[(690,579),(695,601),(710,613)],[.3,3,.5],'a35334',6)
    # Mask, bias folds and knot at the nape.
    mask=loft([(619,217,190),(635,223,198),(678,199,185),(709,164,166),(739,110,119)],navy,.78,44,[.88,1,1,.91,.76],lambda p,a,i:(p[0],p[1]-13*abs(sin(a)),p[2]))
    patch(151,[(498,641),(649,644),(844,632),(784,696),(675,777),(585,727)],navy,2,42,(673,678),edge=shade,bevel=.05)
    rope([(527,652,146),(635,666,198),(747,656,196),(840,631,146)],[1,5,12,2],shade,9,3)
    rope([(585,709,150),(675,769,157),(756,718,160)],[1,3,1],rim,7,4)
    for s in SIDES:
        ball((mid+176*s,642,6),(37,38,65),shade,16,10)
        extra("tie"+side(s),(mid+s*75,676,-120),(mid+s*202,771,-142))
        rope([(mid+68*s,676,-104),(mid+155*s,724,-155),(mid+208*s,771-10*s,-143)],[12,28,1],navy,10,3,.55)
    for s in SIDES:
        feet(s,mid+s*71,1219,56,shade,navy,972,57,sole='10111b')
        arm(s,arms[s],[34,39,40],navy,shine,29,shade)
        bind('forearm'+side(s))
        a,b,c=arms[s]
        for k in [.82,1.005]:rope([lerp(b,c,k-.018),lerp(b,c,k+.012)],45.5,rim,18)
    neck(711,shade,56)
    shirt=torso([(705,63,54),(732,100,80),(761,115,85),(844,98,85),(933,108,87),(990,105,87),(1014,99,80)],navy)
    dry_stroke(shirt,[(759,800),(741,860),(724,892)],3,'505473',6)
    dry_stroke(shirt,[(741,826),(713,889),(702,927)],2,'414562',6)
    seam(shirt,(650,913),(716,786),7,'9b9bae',12)
    line(shirt,[(592,730),(644,778),(673,822)],17,shade,3)
    line(shirt,[(592,730),(644,778),(673,822)],3,rim,14)
    line(shirt,[(753,732),(677,815),(615,941)],19,shade,5,7)
    for j in [-14,14]:line(shirt,[(753+j,741),(677+j,815),(615+j,941)],2.3,rim,16,7)
    bind('pelvis')
    loft([(930,107,89),(934,113,96),(985,111,94),(995,107,90)],shade,.82)
    loft([(944,113,97),(976,114,98),(982,112,96)],navy,.82)
    for y in [938,982]:loft([(y,114,98),(y+4,114,98)],rim,.82)
def steward():
    configure(699,183,1373,757,1103,75,1333,[(107,836,-8),(153,1001,34),(30,1021,181)])
    wine='963d68';light='ad5074';dark='64263f';bronze='d59a54';hair='735f50'
    prof=[(412,106,88),(464,162,138),(525,185,165),(616,189,167),(707,185,160),(746,166,137),(763,129,112),(767,88,77)]
    f=face(prof,'ebc899',.63)
    for s in SIDES:ear(mid+s*194,607,s)
    hairline(prof,[(500,568),(545,499),(805,485),(870,514),(898,566)],652,hair,'957c68')
    def arch(p,a,i):
        return (p[0],p[1]+(130-18*i)*abs(sin(a))**2,p[2])
    loft([(188,261,142),(213,266,159),(251,250,174),(329,221,178),(410,197,175),(487,184,170),(506,180,169)],wine,.77,52,[1,1.04,1,.98,1,.97,.8],arch)
    loft([(183,254,140),(190,268,155),(216,267,164),(225,262,167)],bronze,.77,52,[1,1.08,1,.84],lambda p,a,i:(p[0],p[1]+126*abs(sin(a))**2,p[2]))
    patch(lambda x,y:178-.00065*(x-mid)**2,[(551,338),(620,302),(690,246),(760,289),(843,318),(813,394),(801,499),(693,512),(595,503),(583,397)],bronze,1,11,(690,388),edge='a86c40',bevel=.04)
    line(190,[(690,251),(692,397),(693,508)],2.1,'ab743d',1)
    for s in SIDES:
        x=mid+100*s
        patch(f,[(x-77,608),(x,599),(x+52,610),(x+38,628),(x-30,631)],'ffefdb',4,3)
        oval(f,x,615,34,16,'496074',8,2,e=.65)
        oval(f,x-10,611,22,9,'26364a',11,2)
        line(f,[(x-24,622),(x+20,619)],2.7,'b4d3d4',13)
        line(f,[(x-65,608),(x,605),(x+60,614)],[1,8,2],ink,15)
        line(f,[(x-50,637),(x,635),(x+50,635)],[1,5,1],ink,10)
        line(f,[(x-40,648),(x,652),(x+34,654)],[.5,2,.25],'975d48',6)
        line(f,[(mid+18*s,618),(mid+s*61,682),(mid+s*83,709)],[.4,2.6,.5],'ac6e50',6)
        extra('brow'+side(s),(mid+s*85,542,f(mid+s*85,542)),(mid+s*85,518,f(mid+s*85,542)))
        patch(f,[(mid+s*u,v) for u,v in [(18,537),(76,518),(142,538),(162,556),(120,552),(147,566),(81,561),(21,570),(48,547)]],hair,9,11,(mid+s*85,542),edge='3e302f')
        bind('head')
    patch(f,[(624,717),(698,667),(764,720),(768,807),(783,852),(722,815),(702,875),(673,818),(642,858),(630,791)],hair,10,35,(697,757),edge='443332',bevel=.10)
    for i in range(3):line(f,[(658+i*35,717),(656+i*35,758),(650+i*35,800)],[.5,2.5,.2],'8f7861',42-i*2)
    # The monocle is an open gilt frame, so the pupil stays readable.
    hoop((579,622,188),81,13,'80512c');hoop((579,622,197),78,9,'edbc61')
    hoop((579,622,197),70,2,'ffe1a7')
    rope([(532,613,204),(569,568,204)],5,white)
    rope([(551,606,205),(575,578,205)],2.5,white)
    rope([(507,608,186),(474,608,178)],10,'be8c42')
    extra('fob',(474,608,177),(474,710,181))
    for i in range(4):ball((474,617+18*i,178),(8,12,7),bronze,10,8)
    loft([(677,5,5,474,178),(709,20,14,474,178),(713,18,13,474,178)],bronze,.83,12)
    for s in SIDES:feet(s,mid+75*s,1333,60,'503c34','54443e',1150,49)
    neck(758,skin,50)
    robe=torso([(747,70,64),(774,104,87),(852,137,104),(985,127,116),(1082,135,122),(1210,151,132),(1274,155,131),(1291,151,128)],wine,.8,.013)
    line(robe,[(768,775),(706,843),(650,948)],[14,16,15],bronze,5,6)
    bind('pelvis')
    seam(robe,(571,1260),(824,1260),7,'edb867',22)
    # Broken gold fret, alternating in mirror pairs at the hem.
    for j in (-3,-2,-1,0,1,2,3):
        x=mid+j*35
        line(robe,[(x-17,1248),(x-17,1230),(x+8,1230),(x+8,1240),(x-5,1240)],2.45,'bf8445',6,1,6)
        line(robe,[(x-14,1248),(x+17,1248)],1.6,'edb867',6,1,5)
    loft([(1271,156,134),(1285,157,134),(1290,151,131)],dark,.8)
    loft([(1065,146,130),(1107,146,130)],dark,.84)
    for i in range(2):
        y=1123+32*i;w=28-i*6
        patch(134,[(699-w,y),(699,y-18),(699+w,y),(699,y+16)],bronze,4,5)
    stud((699,1177,145),12,bronze)
    loft([(1184,8,9,699,142),(1254,31,18,699,148)],bronze,.8,12,fold=.08)
    for s in SIDES:
        a,b,c=arms[s]
        bind('chest')
        rope([a,(mid+s*138,895,0),b],[47,48,51],wine,18,3)
        rope([(mid+s*83,782,0),(mid+s*112,810,0),(mid+s*139,858,0)],[35,45,43],bronze,14,2)
        # Linked sleeves are weighted together and stay clasped when talking.
        row=[(mid+s*x,y,z) for x,y,z in [(145,988,26),(136,1002,107),(82,1018,154),(35,1020,162),(4,1020,165)]]
        rope(row,[53,76,84,89,89],wine,22,3,.79)
        rope([(mid+s*42,1020,166),(mid+s*36,1020,167),(mid+s*9,1020,169),(mid+s*2,1020,169)],[93,96,96,94],bronze,22,flat=.8)

def smith():
    configure(702,200,1216,689,976,63,1181,[(94,755,-5),(142,863,1),(176,978,24)])
    hair='2f3548';tow='80bbd3';tee='c5c2af';blue='36718b'
    prof=[(247,45,40),(270,109,102),(310,162,149),(362,192,172),(451,207,191),(537,204,186),(633,194,172),(671,181,155),(686,165,135),(690,124,100)]
    f=face(prof,'e5ae7b',.65)
    hairline(prof,[(484,562),(516,547),(531,427),(636,364),(745,397),(873,414),(884,512),(911,563)],603,hair,'434c62',3)
    # Heavy swept quiff, shorter locks at the temples.
    rope([(846,363,36),(758,315,50),(681,276,46),(598,199,42)],[79,91,77,1],hair,20,4,1.38)
    rope([(734,327,44),(609,321,52),(536,319,50),(444,341,39)],[87,68,42,1],hair,16,3,1.6)
    rope([(612,319,54),(545,361,70),(493,390,71),(444,441,65)],[59,53,36,1],hair,16,3,1.44)
    patch(f,[(512,447),(502,379),(550,322),(626,279),(765,311),(866,358),(890,419),(808,435),(781,410),(699,435),(669,411),(610,425),(598,400)],hair,13,39,(676,354),edge='242836',bevel=.06)
    for x,y in [(598,377),(678,352),(755,379)]:
        line(f,[(x-20,y-28),(x+7,y-15),(x+39,y+10)],[1,4,.4],'424b60',49)
    for s in SIDES:
        ear(mid+218*s,568,s)
        x=mid+113*s
        blush(f,mid+155*s,606,28,'e4966d')
        eyelid(s,x,564,f(x,564))
        iris(f,x,564,31,54,'728cca','304672','9ac4e9',s*.06)
        extra('lash'+side(s),(x,518,f(x,518)),(x,496,f(x,518)))
        line(f,[(x-44*s,530),(x-17*s,512),(x+19*s,517),(x+48*s,552)],[3,9,8,1],eye,18,4)
        extra('brow'+side(s),(x,480,f(x,480)),(x,458,f(x,480)))
        line(f,[(mid+s*57,502),(mid+s*119,483),(mid+s*168,468)],[15,12,4],hair,10)
        bind('head')
        patch(f,[(mid+u*s,v) for u,v in [(143,666),(162,662),(155,631),(192,648),(181,677),(162,686)]],hair,6,6,(mid+s*170,662))
    for j in range(-3,4):
        line(f,[(mid+j*15-9,575+abs(j)*2),(mid+j*15+15,592+abs(j)*2)],2,'ce7e59',4,1)
    for j in [-1,0,1]:
        line(f,[(mid+j*23-5,663),(mid+j*23,679)],[3,1.5],'664238',4,2)
    for s in SIDES:
        feet(s,mid+s*63,1181,47,'25242b','33393f',960,56)
        a,b,c=arms[s]
        arm(s,arms[s],[35,33,34],skin,bare=True)
        bind('arm'+side(s))
        ball(a,(44,47,43),tee,18,12)
        rope([a,lerp(a,b,.34),lerp(a,b,.76)],[41,40,37],tee,18,3)
        rope([lerp(a,b,.64),lerp(a,b,.77)],[40,39],'b2aa9a',18)
        bind('forearm'+side(s))
        for t in [.42,.52,.6]:rope([lerp(b,c,t),lerp(b,c,t+.016)],35,'bb7754',13)
    neck(693,skin,43)
    shirt=torso([(696,55,56),(714,95,76),(763,108,83),(885,113,95),(943,118,99),(973,105,91)],tee)
    for x,y,d in [(727,880,2),(752,899,4),(762,892,2),(749,886,1.4),(721,861,3),(667,910,1.5),(762,870,1)]:
        oval(shirt,x,y,d*1.2,d,'867361',5,1,n=8)
    dry_stroke(shirt,[(767,920),(774,910),(790,888)],3,'a3937e',5)
    line(shirt,[(606,850),(628,884),(657,915)],[1,4,.4],'a99e8b',3)
    bind('pelvis')
    sash=loft([(941,116,99),(954,120,106),(994,119,103),(1010,110,98)],blue,.79,32,[1.05,1,.96,.86],fold=.016)
    line(sash,[(594,959),(640,971),(686,972),(732,964)],[1,4,4,1],'22526a',3)
    line(sash,[(607,974),(662,986),(722,986)],[1,3,1],'548b9d',4)
    extra('sash',(753,989,110),(718,1148,139),'pelvis')
    rope([(749,992,114),(747,1066,118),(729,1133,149),(721,1153,158)],[19,16,25,28],blue,12,3,.43)
    rope([(742,1007,124),(738,1073,129),(715,1148,170)],[2,4,3],'5c99b0',7,4)
    bind('pelvis')
    ball((750,978,109),(20,33,16),blue,e=.54)
    bind('chest')
    rope([(639,710,5),(702,693,-64),(766,710,5)],25,tow,16,5)
    for s in SIDES:
        x=mid+s*59
        rope([(x,706,0),(x+5*s,712,53),(x+6*s,752,82),(x,825,92)],[22,23,24,25],tow,14,4,.56)
        rope([(x-12*s,707,30),(x-5*s,724,80),(x-15*s,782,102),(x-14*s,821,104)],[.5,4,3,1],'5392ae',7,4)
        for j in range(-3,4):
            rope([(x+6*j,806,100),(x+6*j+1,821,103),(x+6*j+1.5*sin(j),831+3*cos(5*j),105)],
                 [2.5,2,1],'abd1dc' if j%2 else '77aac5',6,2)
        rope([(x+1,804,91),(x,810,92)],26,'b1dfeb',14,flat=.68)

def dry_stroke(f,path,size,pigment,depth=5):
    """Taper the two ends independently, like a split brush lifting off the silk."""
    line(f,path,[.35]+[size]*(len(path)-2)+[.18],pigment,depth,2,5)

def seam(f,a,b,lift,thread,count):
    for i in range(count):
        lo=(i+.12)/count;hi=(i+.68+.1*sin(5*i))/count
        x,y=a;dx,dy=b[0]-x,b[1]-y
        line(f,[(x+dx*lo,y+dy*lo),(x+dx*hi,y+dy*hi+.9*cos(i))],1.15,thread,lift,1,5)

def eyelid(s,x,y,depth):
    extra('lid'+side(s),(x,y,depth),(x,y-24,depth))

def wang():
    configure(732,306,1225,710,1005,64,1181,[(87,762,-4),(157,870,3),(193,984,28)])
    red='c84d34';band='edb24c';hair='c4b499';shade='6d5445';leafc='a6ad52'
    # Broad lower cheeks with a long, uneven jaw. Keep the nose spectacles clear.
    prof=[(364,32,49),(403,156,133),(464,194,170),(530,213,190),(569,216,191),
          (594,220,190),(623,224,188),(652,219,181),(679,204,165),(699,167,146),
          (707,114,108),(711,43,59)]
    f=face(prof,'f0ca9d',.696)
    hairline(prof,[(496,589),(557,509),(851,496),(951,585)],670,shade,hair,3)
    extra('braid',(777,646,-117),(936,760,-77))
    for i in range(6):
        ball((802+i*22,677+i*12,-106+i*5),(23-i*2,25-i*2,24-i*2),hair if i%2 else shade,12,8,tilt=-.58)
    rope([(916,742,-79),(939,737,-73),(969,709,-77)],[9,15,1],hair,12,3)
    rope([(916,741,-79),(938,755,-63),(961,759,-60)],[9,12,1],hair,10,3)
    rope([(910,738,-76),(921,743,-76)],[15,14],'a63828',12)
    bind('head')
    hat=[(314,29,37,720),(321,76,87,720),(339,123,124,722),(368,166,161,728),
         (416,204,191),(451,220,209),(499,226,215)]
    def lean(p,a,i):
        x,y,z=p
        return x,y-.045*(x-mid)-.034*z+2*sin(3*a+.2),z
    loft(hat,red,.902,48,[.96,1.08,1.06,1,.97,.91,.85],lean,.013)
    def cap(x,y):return surface(hat,.902)(x,y+(x-mid)*.045+6)
    belt=[(466,227,217),(469,231,221),(494,231,221),(502,229,216)]
    loft(belt,band,.94,48,[.83,1.03,.99,.78],lean)
    ball((716,318,21),(17,17,20),band)
    stud((711,309,34),6,'ffe6a5')
    for i in range(6):
        a=(i+.5)*tau/6
        path=[lean((cx+(rx+3)*power(sin(a),.902),y-1,(rd+3)*power(cos(a),.902)),a,0)
              for y,rx,rd,cx,z in (sec(row) for row in hat[:-1])]
        rope(path,[.8,1.8,2.3,2.1,2.4,1.4],'953325',7,2)
        rope([(x-3,y,z+1) for x,y,z in path[1:]],[.2,1.45,1.65,1.3,.4],'ee8655',6,2)
    trim=surface(belt,.94)
    line(trim,[(542,478),(655,469),(757,464),(874,460),(929,460)],[1,2,2,2,1],'ffda80',2,4)
    seam(trim,(572,500),(887,486),3,'b66432',24)
    for x,y,w,a in [(605,437,22,-.58),(728,406,39,-.27),(863,387,19,-.78)]:leaf(cap,x,y,w,11,a,leafc,6)
    dry_stroke(cap,[(646,391),(673,363),(704,352)],2.6,'eb8959',7)
    dry_stroke(cap,[(643,385),(656,369),(670,361)],1.7,'ed9663',7)
    for s in SIDES:
        ear(mid+222*s,607,s)
        x=mid+s*131; y=588-s*3
        # Dry rouge at the cheekbones, red graphite hatching across the bridge.
        for i in range(6):
            u=mid+s*(166+i*5.6);v=605+i*1.6+sin(i*2)*4
            dry_stroke(f,[(u-5,v+8),(u,v),(u+3,v-7)],1.3,'cd7451',4)
        for i in range(7):
            u=mid+s*(3+i*8);v=582+i*1.6+sin(i)*2
            dry_stroke(f,[(u-8,v+8),(u,v),(u+9,v-8)],1.05,'ce7953',5)
            if i<5:dry_stroke(f,[(u-9,v-6),(u,v+1),(u+7,v+8)],.82,'d78a60',5)
        eyelid(s,x,y+7,f(x,y))
        oval(f,x,y,42,30,'b4d9d8',5,3,angle=s*.075,e=.64,edge='65453b')
        oval(f,x-s*4,y-10,18,19,'375e68',9,2)
        oval(f,x-s*5,y-12,10,13,'273945',12,1)
        oval(f,x-24,y+1,7,9,white,11,2,angle=-.6)
        extra('lash'+side(s),(x,y-26,f(x,y-26)),(x,y-46,f(x,y-26)))
        line(f,[(x-51*s,y-20),(x-9*s,y-27),(x+33*s,y-20),(x+55*s,y-12)],[1,8,5,1],eye,18)
        bind('lid'+side(s))
        line(f,[(x-41*s,y+20),(x,y+30),(x+41*s,y+24)],[1,3.6,1],ink,12)
        bind('head')
        line(f,[(x-35*s,627),(x-16*s,637),(x+18*s,628)],[.6,2,.5],'a5674f',6)
        dry_stroke(f,[(x+38*s,608),(x+48*s,603),(x+55*s,597)],1.6,'854834',5)
        extra('brow'+side(s),(x,532,f(x,532)),(x,508,f(x,532)))
        patch(f,[(mid+s*u,v+4-s*3) for u,v in [(47,537),(85,501),(82,523),(150,493),(183,526),(148,514),(83,557)]],hair,7,8,(mid+s*98,530),edge=shade)
        dry_stroke(f,[(x-61*s,543),(x-38*s,534),(x-14*s,520)],2.4,'efe0b8',16)
        bind('head')
        line(f,[(mid+s*53,624),(mid+s*87,658),(mid+s*105,672)],[.5,2,1],'a8654a',5)
    line(f,[(715,613),(728,610),(750,613)],2.8,'52342a',14)
    for x in [705,752]:
        oval(f,x,613,13,12,ink,10,3)
        oval(f,x,612,10,9,'9fd9db',14,4)
        oval(f,x-3,608,3,3,white,18,1,n=12)
    extra('whiskers',(729,669,154),(729,693,155))
    patch(off(f,7),[(606,719),(648,678),(690,658),(734,652),(777,656),(826,677),(859,719),(799,704),(785,724),(747,709),(703,737),(688,708)],hair,16,30,(731,684),edge=shade,bevel=.065)
    for i in range(3):
        line(f,[(707+46*i,674),(688+46*i,693),(669+46*i,708)],[1,4,1],shade,49-i*3)
        dry_stroke(f,[(712+39*i,667),(706+39*i,678),(687+39*i,696)],2,'efe0b8',51)
    for s in SIDES:
        feet(s,mid+64*s,1181,58,'723833','374653',981,57)
        arm(s,arms[s],[38,44,48],red,band,31)
        bind('forearm'+side(s))
        a,b,c=arms[s]
        rope([lerp(b,c,.672),lerp(b,c,.70)],51,'8c3527',18)
        rope([lerp(b,c,.73),lerp(b,c,.75)],54,'ffe29c',18)
        bind('foot'+side(s))
        rope([(mid+s*78,1187,56),(mid+s*76,1197,81),(mid+s*88,1201,97)],[2,2.9,.45],'bd7346',8,3)
    neck(714,skin)
    g=torso([(700,60,66),(728,95,78),(780,91,86),(843,98,93),(910,112,105),(966,122,112),(1016,125,112),(1026,126,109)],red,.83,.018)
    line(g,[(723,717),(721,743),(717,776)],[4,4,2],'812b24')
    for y in [738,753]:
        line(g,[(704,y),(738,y+4)],3,'742723',8)
        stud(point(g,736,y+4,10),4,'ffd686')
    line(g,[(631,1006),(681,939),(735,907),(768,797)],[3,4,3,1],'97743d',5,6)
    for x,y,w,a in [(670,970,25,-.56),(743,959,19,-.39),(691,887,34,-1.05),(754,874,41,-.66),(741,798,24,-1.42),(781,782,32,-.88)]:
        leaf(g,x,y,w,12,a,'c5c369',8)
        dry_stroke(g,[(x-6,y-3),(x-1,y-6),(x+6,y-11)],1.55,'ffe694',13)
    dry_stroke(g,[(832,906),(817,957),(793,990)],5,'a43c2e',4)
    dry_stroke(g,[(829,939),(821,962),(813,977)],2.2,'eb8959',6)
    seam(g,(638,1010),(828,1011),4,'ffb56c',19)

def shop():
    configure(729,270,1258,791,1010,59,1229,[(75,848,-5),(119,927,1),(152,1018,20)])
    hair='383e69';light='626b9d';deep='292c4b';glint='b3c2f6';yellow='f2b537';green='dce8b5';skirt='41868d'
    prof=[(419,54,54),(436,115,110),(479,180,162),(538,204,183),(619,224,190),(692,211,179),(747,185,157),(777,135,115),(792,72,79)]
    f=face(prof,'f6c79e',.79)
    hairline(prof,[(480,688),(543,602),(620,555),(728,454),(830,539),(908,587),(980,676)],738,hair,light,5)
    ball((731,541,-73),(241,161,159),hair,32,16,.88)
    for s in SIDES:
        ear(mid+s*231,675,s)
        x=mid+122*s
        blush(f,x,696,54,'f3a184')
        line(f,[(x-47*s,681),(x-22*s,651),(x+7*s,648),(x+28*s,663),(x+45*s,698),(x+63*s,686)],[2,8,9,8,6,.6],eye,10,4)
        extra('brow'+side(s),(x,597,f(x,597)),(x,570,f(x,597)))
        line(f,[(x-63*s,594),(x-27*s,593),(x+4*s,599),(x+35*s,615)],[6,10,7,1],hair,10)
        bind('head')
        # Tapered loose locks beside the cheeks.
        path=[(mid+202*s,581,23),(mid+209*s,662,65),(mid+205*s,751,64),(mid+201*s,799,72),(mid+175*s,821,90)]
        rope(path,[27,27,24,22,1],hair,15,3,1.25)
        rope([(x-8*s,y,z+27) for x,y,z in path[:-1]],[2,6,7,1],light,8,3)
        rope([(mid+125*s,471,-6),(mid+215*s,531,0),(mid+242*s,606,5),(mid+247*s,659,26),(mid+266*s,682,36)],[71,44,27,13,.5],deep,16,4,1.63)
        a=[(mid+s*u,v) for u,v in [(0,413),(53,396),(122,422),(199,466),(237,520),(191,508),(206,539),(178,532),(182,556),(137,544),(164,565),(101,554),(39,522),(5,476)]]
        surf=lambda x,y:209-.00225*(x-mid)**2-.0026*(y-553)**2
        patch(surf,a,light,1,32,(mid+s*95,480),edge=hair,bevel=.12)
        line(surf,[(mid+s*24,442),(mid+s*83,482),(mid+s*144,532)],[1,7,.6],hair,30,5)
        line(surf,[(mid+s*64,441),(mid+s*103,458),(mid+s*141,489)],[1,6,2],glint,35,4)
        oval(surf,mid+s*150,497,5,5,glint,32,2)
    # Coiled blue bun and wooden hairpin.
    ball((736,350,-36),(101,77,91),hair,24,14)
    for j in range(9):
        a=tau*j/9
        rope([(725+51*sin(a),406,-32+38*cos(a)),(736+70*sin(a),343,-35+64*cos(a)),(725+48*sin(a+.35),303,-39+39*cos(a+.35)),(738,286,-38)],[19,37,30,15],light if j%2==0 else hair,12,4,1.3)
    rope([(584,424,-71),(801,350,-49),(942,307,-32)],[4,7,11],'865636',12)
    extra('pendant',(939,308,-32),(939,358,-29))
    rope([(940,308,-32),(941,355,-26),(939,395,-20)],1.8,'c78738',6)
    for y in (328,345,361):stud((941,y,-27),5,'eabb70')
    ball((939,382,-20),(9,16,9),'74bfab',12,7)
    bind('head')
    stud((942,307,-32),12,'af773e')
    for s in SIDES:
        feet(s,mid+s*59,1229,42,'594b3a',skin,1122,34)
        arm(s,arms[s],[29,30,31],green,yellow,21)
    neck(784,skin,33)
    blouse=torso([(800,46,51),(818,76,62),(856,87,66),(937,79,66),(1014,94,77)],green)
    line(blouse,[(710,805),(693,831),(679,881)],2,'5a694a',5)
    for y in [829,851]:line(blouse,[(686,y),(712,y+1)],2,'576544',7)
    loft([(934,83,72),(956,86,74)],yellow,.81)
    bind('pelvis')
    g=loft([(993,87,77),(1012,97,82),(1067,109,97),(1174,114,101),(1195,115,106),(1201,110,100)],skirt,.86,40,[1,1,1.05,1,.92,.8],fold=.021)
    # A single stalk stitched in the folds of the skirt.
    seam(g,(652,1174),(813,1174),8,'88c2ae',16)
    dry_stroke(g,[(667,1167),(683,1131),(712,1102)],2,'ddd08e',8)
    for j in range(4):
        x,y=676+j*8,1146-j*11
        leaf(g,x+7,y,5,11,-.9,'e6c674',9)
        leaf(g,x-7,y-7,4,9,.38,'c2d5ad',9)
    line(g,[(811,1010),(784,1079),(753,1125),(720,1148)],[1,5,4,.3],'2c646e',5,6)
    bind('chest')
    rope([(631,975,30),(625,961,-22),(720,867,-86),(788,827,-46),(792,824,43)],18,'384f50',14,5,.42)
    rope([(791,820,48),(767,864,84),(722,918,101),(669,963,94),(631,981,51)],[16,33,48,34,8],'476063',20,5,.57)
    rope([(794,818,60),(749,875,114),(718,911,132),(661,957,116),(630,978,69)],[2,4,5,4,1],'607c76',8,3)
    rope([(752,881,122),(729,899,129),(700,932,131)],6,'f9bd49',10,3)
    for i in range(8):
        x,y,d=lerp((752,881,129),(700,932,138),i/7)
        rope([(x-5,y-4,d),(x+4,y+5,d)],1.3,'8f5733',6)
    rope([(699,932,136),(695,947,130),(698,962,121)],4,gold,9,2)
    stud((698,961,121),6,cream)

def ailin():
    configure(654,369,1246,741,933,55,1207,[(99,818,-4),(150,905,5),(191,1021,18)])
    hair='ffed9c';shadow='dcae5e';gleam='fff8c5';pink='e481a2';rose='ce406b';mint='c7f1ed';edge='a83155'
    prof=[(396,41,41),(412,107,101),(458,160,150),(513,185,171),(589,194,180),(654,187,173),(700,160,141),(726,117,105),(740,60,66)]
    f=face(prof,'ffe1b8',.79)
    hairline(prof,[(446,640),(484,565),(564,476),(643,451),(714,467),(823,544),(853,644)],710,hair,shadow,4)
    ball((649,546,-73),(216,170,143),hair,32,18,.84)
    for s in SIDES:
        ear(mid+s*189,637,s)
        x=mid+111*s
        oval(f,x+s*11,699,34,25,'f3aa96',8,2.5,angle=-s*.12)
        for u,v in [(1,4),(14,-6),(-7,-10)]:oval(f,x+s*(9+u),697+v,3.4,4,'874133',12,1,n=9)
        eyelid(s,x,627,f(x,627))
        oval(f,x,627,35,51,'543131',6,3,angle=s*.045,e=.78)
        oval(f,x,626,31,47,'90e7d7',10,2,angle=s*.045,e=.78)
        oval(f,x,605,30,24,'6bb7ad',14,2,s*.05)
        line(f,[(x-25,612),(x-10,623),(x+9,624),(x+24,612)],[1,3,3,1],'215050',18,3)
        line(f,[(x-28*s,586),(x+6*s,592),(x+26*s,604)],[2,5,2],white,17,3)
        extra('lash'+side(s),(x,581,f(x,581)),(x,560,f(x,581)))
        line(f,[(x-40*s,583),(x-17*s,576),(x+17*s,584),(x+50*s,612)],[1,7,9,2],eye,21,4)
        bind('head')
        line(f,[(x+15*s,670),(x+21*s,680)],[3,.6],eye,9,1)
        line(f,[(x+5*s,671),(x+6*s,681)],[2.6,.6],eye,9,1)
        patch(f,[(mid+s*u,v) for u,v in [(73,543),(100,535),(112,542),(81,560),(71,558)]],'ceb463',7,5,sub=2,edge='95743c')
        # Plaits each have their own swinging bone. Interleaving locks wrap to the back.
        chainpath=[(mid+106*s,445,-32),(mid+176*s,485,-47),(mid+204*s,582,-44),(mid+202*s,662,-53)]
        rope(chainpath,[63,62,53,42],hair,20,4,1.68)
        extra('plait'+side(s),(mid+s*195,618,-50),(mid+s*194,829,13))
        for j in range(4):
            xx=mid+s*(197+(-1)**j*17)
            yy=649+j*29
            ball((xx,yy,-48+j*17),(53-j*5,48-j*3,50-j*4),hair,16,10,.93,tilt=(.6 if j%2 else -.57)*s)
            rope([(xx+s*8*(-1)**j,yy-25,3+j*12),(xx,yy,7+j*13),(xx-s*14*(-1)**j,yy+23,2+j*12)],[.5,3,1],shadow,7,3)
        ball((mid+s*193,768,10),(25,12,25),'45cabc',16,10,tilt=-s*.22)
        for i in [-1,0,1]:
            rope([(mid+s*194,777,10),(mid+s*(204+i*13),797,16),(mid+s*(217+33*i),829-13*i,19)],[10,19,.5],hair,12,3,1.3)
        bind('head')
        # High parted fringe with angular cuts, soft blond crown and ribbons of light.
        fringe=[(mid+s*u,v) for u,v in [(1,411),(29,370),(70,379),(120,409),(166,462),(184,536),(149,512),(124,525),(98,495),(73,508),(60,466),(31,479),(17,461),(3,478)]]
        g=lambda x,y:196-.0028*(x-mid)**2-.0039*(y-558)**2
        patch(g,fringe,hair,6,36,(mid+s*79,431),edge=shadow,bevel=.045)
        rope([(mid+s*18,412,77),(mid+s*66,399,48),(mid+s*128,425,30),(mid+s*179,498,28)],[22,32,36,21],hair,18,3,1.85)
        for u,v in [(36,439),(110,466)]:
            line(g,[(mid+s*(u-11),v-39),(mid+s*u,v-8),(mid+s*(u+9),v+24)],[.3,4,1],gleam,39,5)
    for s in SIDES:
        feet(s,mid+s*55,1207,48,rose,skin,1042,44,sole='99344b')
        a,b,c=arms[s]
        arm(s,arms[s],[35,33,37],rose)
        bind(chain(['arm'+side(s),(b[1],'forearm'+side(s))],29))
        ball(a,(42,40,40),'f8d0d5',16,12)
        rope([a,lerp(a,b,.29),lerp(a,b,.45)],[36,41,39],'f8d0d5',16,3)
        for p,q,i,j,r in [(a,b,.45,.66,36),(a,b,.89,1.04,35),(b,c,.01,.13,35),(b,c,.49,.72,37)]:
            rope([lerp(p,q,i),lerp(p,q,j)],[r+1,r+1],mint,16)
    neck(744,skin,32)
    g=torso([(753,38,40),(769,77,59),(801,112,77),(853,107,78),(904,96,75),(928,98,80)],'f7d1d7')
    bind('chest')
    loft([(756,43,47),(767,71,65),(790,85,80)],mint,.9,32)
    for j in range(7):
        a=j*tau/7
        x=mid+67*sin(a);y=774+18*cos(a);d=62*cos(a)
        ball((x,y,d),(34,26,32),mint,16,10,.85)
        if cos(a)>.43:stud((x,y+1,d+32),7,'3c727b')
    bind('pelvis')
    # The skirt follows the nearer thigh at the hem, tapering back to the belt.
    def skirt_skin(p):
        w=.46*clamp((p[1]-953)/143)
        side_mix=clamp(.5+(p[0]-mid)/105)
        return [('pelvis',1-w),('thigh.L',w*side_mix),('thigh.R',w*(1-side_mix))]
    bind(skirt_skin)
    skirt=loft([(908,95,77),(937,112,86),(987,125,100),(1074,141,127),(1101,143,128),(1112,134,123)],pink,.88,48,[.9,.97,1,1,.93,.84],fold=.026)
    seam(skirt,(535,1081),(752,1081),8,'f7d1d7',20)
    for dx in (-92,-46,0,46,92):
        x,y=mid+dx,1057+cos(dx*.08)*4
        for j in range(5):
            a=tau*j/5
            oval(skirt,x+sin(a)*7,y+cos(a)*7,4.4,4.8,'fce5da',8,1,n=8)
        oval(skirt,x,y,3.7,3.7,'e8aa49',9,1,n=8)
    loft([(1090,144,130),(1097,144,131),(1104,142,129)],'#b44970',.88,48,fold=.026)
    bind('pelvis')
    ball((mid,937,103),(40,18,28),edge)
    loft([(910,109,89),(944,122,99)],rose,.83)
    for s in SIDES:
        patch(107,[(mid+s*u,v) for u,v in [(8,942),(49,972),(52,1033),(27,1001)]],rose,2,9,edge=edge)
        patch(108,[(mid+s*u,v) for u,v in [(2,929),(51,890),(66,895),(72,952),(60,983),(10,951)]],rose,10,18,sub=2,edge=edge)
        line(138,[(mid+s*11,938),(mid+s*47,955)],[5,.4],'a12853',1,3)
    ball((mid,937,141),(21,21,16),'bc305c',18,12,.58)

def zhou():
    configure(692,291,1241,699,1034,61,1204,[(81,784,-2),(163,899,-9),(194,1029,24)])
    hair='99a9a0';grey='5c736d';tan='deb080';shirt='fff9e4';leather='6b4339'
    prof=[(305,32,29),(320,101,87),(357,173,148),(413,235,187),(473,256,209),(562,249,202),(622,229,182),(668,182,143),(690,120,100),(699,68,72)]
    f=face(prof,tan,.82)
    hairline(prof,[(428,557),(456,465),(516,405),(578,377),(629,389),(690,407),(727,396),(786,366),(840,388),(927,457),(956,552)],637,hair,grey,4)
    for j in range(-6,7):
        xx=mid+j*32;yy=386-abs(j)*6+max(0,abs(j)-3)*21
        line(f,[(xx-7,yy-26),(xx,yy+1)],[4,1],grey,11,2)
    for s in SIDES:
        ear(mid+s*258,561,s)
        x=mid+119*s
        y=549+9*s
        b=22+6*s
        eyelid(s,x,y,f(x,y))
        oval(f,x,y,52,b,'fff2d9',4,2,e=.72)
        oval(f,x,y,33,b+1,'70949e',8,3,e=.75)
        oval(f,x+2,y-2,7,b*.74,'223142',12,2,e=.74)
        oval(f,x-14,y-6,7,4,white,14,2,n=12)
        extra('lash'+side(s),(x,y-b,f(x,y-b)),(x,y-b-24,f(x,y-b)))
        line(f,[(x-59,y-b+5),(x+1,y-b-6),(x+43,y-b),(x+64,y-b+13)],[2,8,7,1],eye,16)
        bind('lid'+side(s))
        line(f,[(x-56,y+b+1),(x-3,y+b-2),(x+58,y+b+6)],[1,5,1],'57382d',10)
        bind('head')
        line(f,[(x-32*s,y+b+11),(x,y+b+24),(x+21*s,y+b+19)],[.6,2,.4],'9a5d42',6)
        line(f,[(mid+s*39,572),(mid+s*81,635)],[.8,2.6],'ac714c',5)
        for i in range(4):
            a=mid+s*(65+32*i);b=695-i*5
            line(f,[(a,b-16),(a+s*(7+2*i),b+10)],[2.8,1.5],'573d33',6,2)
    line(f,[(536,474),(578,462),(609,478),(628,513)],[2,10,8,.3],'4a3a31',9,5)
    line(f,[(736,480),(774,496),(806,482),(835,439)],[.5,10,9,1],'4a3a31',9,5)
    for i in range(7):line(f,[(643+i*14,593),(664+i*14,570)],1.4,'c28562',4,1)
    # Slightly curved paper roll in the corner of the mouth.
    rope([point(f,650,665,2),(604,693,202),(553,724,232)],[8,10,10],'fdf1df',13,4)
    rope([(553,724,232),(514,742,251)],11,'a37b4e',13)
    rope([(517,741,249),(510,744,253)],10,'644d3d',13)
    for s in SIDES:
        feet(s,mid+s*61,1204,52,leather,'405d7a',1019,53)
        arm(s,arms[s],[33,29,34],skin,bare=True)
    bind('forearm.R')
    a,b,c=arms[-1]
    rope([lerp(b,c,.57),lerp(b,c,.77)],37,'3d5358',16)
    x,y,d=lerp(b,c,.67)
    ball((x,y,d+36),(19,17,6),'212f34',16,10)
    ball((x,y,d+40),(15,13,5),'96b9b6',16,10)
    line(d+44,[(x-3,y-9),(x,y),(x+8,y)],1.5,'353033',1,1)
    neck(708,tan,37)
    g=torso([(729,49,48),(744,81,60),(783,93,73),(816,94,78),(932,116,104),(998,121,109),(1020,119,106)],shirt)
    patch(g,[(723,859),(774,852),(777,906),(754,919),(726,911)],'f4eace',4,1,(749,888))
    seam(g,(725,865),(774,858),9,'bfa579',6)
    dry_stroke(g,[(588,921),(601,951),(642,984)],3,'dac7a9',6)
    dry_stroke(g,[(592,947),(604,971),(617,978)],2,'e6d7ba',6)
    ball((692,744,45),(37,33,31),tan)
    line(g,[(625,746),(614,766),(614,807),(608,834)],5,'efe8d0',2)
    line(g,[(757,746),(769,766),(770,807),(776,834)],5,'efe8d0',2)
    line(g,[(652,735),(667,768),(694,781),(721,769),(729,739)],4,'eadabd',8,4)
    # Alternating solid and edge-on links on the gold chain.
    chainpts=smooth([(649,735),(662,789),(674,825),(700,835),(722,828),(738,782),(731,736)],3)
    line(g,chainpts,6,'a16832',11,1)
    for j,(x,y) in enumerate(chainpts):
        ax,ay=chainpts[max(0,j-1)];bx,by=chainpts[min(len(chainpts)-1,j+1)]
        ball(point(g,x,y,14),(11,5+j%2*3,6),gold if j%2 else 'd19138',10,6,.75,tilt=atan2(by-ay,bx-ax))
    bind('pelvis')
    belt=loft([(997,124,113),(1006,126,115),(1045,119,109),(1052,113,105)],leather,.85,32,[.9,1,1,.77])
    for s in SIDES:line(belt,[(mid+36*s,1008),(mid+31*s,1048)],6,gold,6)
    for y in [1008,1048]:line(belt,[(660,y),(724,y)],4,gold,6)
    line(belt,[(687,1028),(730,1028)],3,cream,9)

def animate(rig,nm,index):
    rig.animation_data_create()
    modes=[('Idle',96+6*index),('Talk',60+6*(index%3))]
    if nm=='Ailin':modes.append(('Walk',24))
    for mode,frames in modes:
        act=bpy.data.actions.new(mode)
        rig.animation_data.action=act
        pb=rig.pose.bones
        def rot(bone,x=0,y=0,z=0):
            p=pb[bone]
            basis=p.bone.matrix_local.to_quaternion()
            q=Quaternion((0,0,1),radians(z))@Quaternion((1,0,0),radians(x))@Quaternion((0,1,0),radians(y))
            p.rotation_quaternion=basis.inverted()@q@basis
            p.keyframe_insert(data_path='rotation_quaternion',frame=frame)
        for frame in range(1,frames+2,1 if 'lid.L' in pb else 2 if mode=='Walk' else 3):
            t=tau*(frame-1)/frames
            talk=mode=='Talk';walk=mode=='Walk'
            r=sin(t);sway=sin(t-.43)
            beat=.5-.5*cos(t)
            rot('spine',.75*r, .45*sway, (.7 if not walk else -4)*r)
            rot('chest',.5*r+1.1*beat*talk, .48*sway, (1 if not walk else -3)*r)
            # Quick glances, an appraising tilt, the smith's short nod and Zhou's slow answer.
            tilt=(-9,-12,-11,-14,-10,-12,-9)[index]
            answer=(2.2,2.5,4.7,3.6,3.1,3.8,2.9)[index]
            turn=(6.2,-3.8,1.5,0,-3.5,4.2,5.3)[index]*beat
            rot('head',tilt+(answer*sin(2*t-.4) if talk else 1.45*sway),
                (2.4 if talk else 1.05)*r, (1.1 if walk else 4 if talk else 2.1)*cos(t)*(-1 if index%2 else 1)+(0 if walk else turn))
            if nm=='Ailin' and not walk:
                p=pb['pelvis']
                p.location=Vector((0,0,0))
                p.keyframe_insert(data_path='location',frame=frame)
                rot('pelvis')
                for joint in ['thigh','shin','foot']:
                    for sign in SIDES:rot(joint+side(sign))
            if walk:
                p=pb['pelvis']
                p.location=p.bone.matrix_local.to_quaternion().inverted()@Vector((.02*cos(t),0,.018*cos(2*t)-.006))
                p.keyframe_insert(data_path='location',frame=frame)
                rot('pelvis',0,1.8*r,5*r)
            for sign in SIDES:
                suf=side(sign)
                if nm!='OfficialSteward':
                    gesture=beat*(.64,0,.9,1,.78,.85,.59)[index] if talk and sign==[1,1,-1,1,1,-1,-1][index] else 0
                    rot('arm'+suf,(21*r*sign if walk else 1.1*sway*sign-gesture*22),-sign*(1+.9*r+gesture*10),0)
                    rot('forearm'+suf,-4-gesture*(46+5*sin(2*t))-(10 if walk else 0),sign*gesture*7,-sign*gesture*12)
                    rot('hand'+suf,-4*gesture,sign*gesture*7,0)
                if walk:
                    phase=t+(pi if sign<0 else 0)
                    swing=sin(phase)
                    bend=5+max(0,cos(phase))**2*26
                    rot('thigh'+suf,-21*swing-4)
                    rot('shin'+suf,bend)
                    rot('foot'+suf,15*swing-bend*.58)
                if 'plait'+suf in pb:rot('plait'+suf,5*sin(2*t-.5) if walk else 2*r,sign*(2+1.5*sway),2*r)
                if 'tie'+suf in pb:rot('tie'+suf,3*sway,sign*(4+3*r))
            # The pivot of each lid is at the crease, so the eyeliner stays
            # visible when the iris folds shut. Animate at 30 Hz across a blink.
            def pulse(begin,end):
                return math.sin(pi*clamp(((frame-1)/frames-begin)/(end-begin)))**2
            blink=(.30,.52,.17,.72,.40,.56,.35)[index]
            close=pulse(blink,blink+(.14 if talk else .11)) if not walk else 0.
            travel={'Blacksmith':51,'TeaOwner':32,'Clerk':42,'AhWang':42,'Ailin':52,'Collector':32}.get(nm,24)
            for sign in SIDES:
                key='lid'+side(sign)
                if key in pb:
                    joint=pb[key]
                    joint.scale=(1,1-.933*close,1)
                    joint.keyframe_insert(data_path='scale',frame=frame)
                    joint.location=joint.bone.matrix_local.to_quaternion().inverted()@Vector((0,unit*(11 if nm=="TeaOwner" else 22)*close,0))
                    joint.keyframe_insert(data_path='location',frame=frame)
                key='lash'+side(sign)
                if key in pb:
                    lash=pb[key]
                    lash.location=lash.bone.matrix_local.to_quaternion().inverted()@Vector((0,-unit*6*close,-unit*(travel if nm!='LaoZhou' else 22+6*sign)*close))
                    lash.keyframe_insert(data_path='location',frame=frame)
                key='brow'+side(sign)
                if key in pb:
                    brow=pb[key]
                    lift=pulse(.03,.45) if talk else pulse(.39,.68)
                    brow.location=(0,unit*((15 if sign>0 else 5)*lift-3*close),0)
                    brow.keyframe_insert(data_path='location',frame=frame)
            if 'whiskers' in pb:rot('whiskers',(-3-6*sin(3*t))*talk+1.4*sway,1.4*r,2*sway)
            if 'braid' in pb:rot('braid',3*sway,3*r)
            if 'sash' in pb:rot('sash',-1+.9*sway,2*r)
            if 'fob' in pb:rot('fob',-5,2.8*sway)
            if 'pendant' in pb:rot('pendant',4*sway,5*sin(t+.22))
        rig.animation_data.action=None
        track=rig.animation_data.nla_tracks.new()
        track.name=mode
        strip=track.strips.new(mode,1,act);strip.name=mode
        track.mute=False
    return modes

def create(nm,fn,index,mat):
    global verts,faces,tints,colors,groups
    verts=[];faces=[];tints=[];colors=[];groups=defaultdict(list)
    fn()
    print('Building',nm,len(verts),'vertices',len(faces),'polygons',len(bones),'bones',flush=True)
    scene=bpy.context.scene
    coll=bpy.data.collections.new(nm);scene.collection.children.link(coll)
    m=bpy.data.meshes.new(nm+'Mesh')
    m.from_pydata(verts,[],faces);m.update()
    layer=m.uv_layers.new(name='UVMap')
    assert len(palette)<256
    uv=array('f')
    for idx,face in enumerate(faces):
        for v in face:uv.extend((clamp((tints[v]-.5)/.7,.015,.985),(colors[idx]+.5)/256))
    layer.data.foreach_set('uv',uv)
    # Project ink on the rest mesh. Strokes follow the arm as it bends and
    # the colour-atlas UV remains strictly inside each swatch.
    paper=m.uv_layers.new(name='Paper')
    coords=array('f')
    for idx in m.loops:
        x,y,z=verts[idx.vertex_index]
        coords.extend((x+.43*y+.035*sin(z*9),z-.29*y+.017*cos(x*15)))
    paper.data.foreach_set('uv',coords)
    m.uv_layers.active_index=0
    bm=bmesh.new();bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(m);bm.free()
    for poly in m.polygons:poly.use_smooth=True
    m.update()
    rig=bpy.data.objects.new('Rig_'+nm,bpy.data.armatures.new(nm+'Skeleton'));coll.objects.link(rig)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for b,(par,a,c) in bones.items():
        v=rig.data.edit_bones.new(b);v.head=a;v.tail=c
        if par:v.parent=rig.data.edit_bones[par]
    bpy.ops.object.mode_set(mode='OBJECT')
    obj=bpy.data.objects.new(nm,m);coll.objects.link(obj);m.materials.append(mat)
    obj.parent=rig;obj.modifiers.new('Skin','ARMATURE').object=rig
    for name,data in groups.items():
        assert name in bones,name
        vg=obj.vertex_groups.new(name=name)
        for v,w in data:vg.add([v],w,'REPLACE')
    modes=animate(rig,nm,index)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True);obj.select_set(True)
    scene.frame_set(1)
    bpy.context.view_layer.update()
    folder=OUT/nm;folder.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(folder/(nm+'_Bound.fbx')),object_types={'ARMATURE','MESH'},
        use_selection=True,add_leaf_bones=False,use_armature_deform_only=False,axis_forward='-Z',
        axis_up='Y',global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        use_mesh_modifiers=False,bake_anim=True,bake_anim_use_nla_strips=True,bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=.12,use_custom_props=False)
    for i,tr in enumerate(rig.animation_data.nla_tracks):tr.mute=i!=0
    rig.location.x=(index-3)*1.61
    return rig

def atlas(material):
    # This is a swatch table for mesh vertex tint interpolation. No image inputs.
    img=bpy.data.images.new('RiverDyes',width=64,height=1024,alpha=False)
    pix=array('f')
    for name in list(palette)+['ffffff']*(256-len(palette)):
        rgb=bytes.fromhex(name.lstrip('#'))
        row=array('f')
        for x in range(64):
            v=.5+.7*(x+.5)/64
            row.extend((*[min(1,v*c/255) for c in rgb],1.))
        pix.extend(row*4)
    img.pixels.foreach_set(pix)
    img.file_format='PNG'
    img.filepath_raw=str(OUT/'RiverDyes.png')
    img.save();img.pack()
    tree=material.node_tree
    tex=tree.nodes.new('ShaderNodeTexImage');tex.image=img;tex.location=(-425,255)
    bs=tree.nodes.get('Principled BSDF')
    bs.inputs['Roughness'].default_value=.82
    bs.inputs['Specular IOR Level'].default_value=.16
    tree.links.new(tex.outputs[0],bs.inputs[0])
    print(len(palette),'swatches',flush=True)

def studio(rigs):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=10;scene.cycles.max_bounces=3;scene.cycles.use_denoising=True
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Skylight')
    scene.world.color=(.72,.74,.83)
    def soft(pos,power,size,color):
        l=bpy.data.lights.new("Softbox",'AREA');l.energy=power;l.color=color;l.shape='DISK';l.size=size
        ob=bpy.data.objects.new('Softbox',l);scene.collection.objects.link(ob);ob.location=pos
        ob.rotation_euler=(Vector((0,0,1))-ob.location).to_track_quat('-Z','Y').to_euler()
    soft((-4,-5,8),665,7,(1,.896,.78));soft((4,2,6),610,6,(1,.91,.71))
    soft((5,-5,4),285,5,(.82,.93,1))
    bpy.ops.mesh.primitive_plane_add(size=160,location=(0,0,-.005))
    plane=bpy.context.object
    ground=bpy.data.materials.new('Stone');ground.diffuse_color=(.58,.56,.5,1);plane.data.materials.append(ground)
    cam=bpy.data.objects.new('Lookbook',bpy.data.cameras.new('Lookbook'));scene.collection.objects.link(cam)
    scene.camera=cam;cam.data.type='ORTHO'
    def shot(filename,elev,angle=0,width=2352):
        for rig in rigs:rig.rotation_euler.z=radians(angle)
        cam.location=(0,-18,1+18*math.tan(radians(elev)))
        cam.rotation_euler=(radians(90-elev),0,0)
        cam.data.ortho_scale=11.42
        scene.render.resolution_x=width;scene.render.resolution_y=round(width*.218)
        scene.render.image_settings.file_format='PNG';scene.render.resolution_percentage=100
        scene.render.filepath=str(WORK/(filename+'.png'))
        bpy.ops.render.render(write_still=True)
    scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    for rig in rigs:rig.hide_set(True)
    bpy.context.preferences.filepaths.save_version=0
    cam.location=(0,-18,2);cam.rotation_euler=(radians(86.82),0,0);cam.data.ortho_scale=11.42
    scene.render.resolution_x=2800;scene.render.resolution_y=609
    scene.frame_end=96;scene.render.resolution_percentage=100
    bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'RiversideVillagers.blend'))
    if '--skip-render' in sys.argv:return
    shot('Front',8,0,3024)
    shot('Quarter',30,-26,2394)
    shot('Back',15,147,1680)

def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps=30
    mat=bpy.data.materials.new('RiverDyes');mat.use_nodes=True
    villagers={'NightTrader':night,'OfficialSteward':steward,'Blacksmith':smith,'TeaOwner':wang,
        'GoodsMerchant':shop,'Ailin':ailin,'LaoZhou':zhou}
    rigs=[create(nm,fn,i,mat) for i,(nm,fn) in enumerate(villagers.items())]
    atlas(mat)
    studio(rigs)
if __name__=='__main__':build()
