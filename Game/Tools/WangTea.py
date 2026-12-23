"""Build the north market tea stand in Blender 5.1.
blender -b --factory-startup --python Tools/WangTea.py -- /path/to/output
Coordinates are metres relative to the old shop, +Y towards the back wall.
Each component has deliberate placement. Randomness only breaks up surface wear.
"""
import bpy, math, random, sys
from math import sin, cos, pi, sqrt
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
from pathlib import Path

assets = Path(__file__).resolve().parents[1] / "Assets/Art/Riverside/Tea"
out = Path(sys.argv[sys.argv.index("--")+1])
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(73)
rnd, pick = random.uniform, random.choice
Z = V((0,0,1))
W, S, P, L, G, F, HOT = range(7)  # oak, stone, render, linen, glaze, leaf, coal
zero = V((0,0,0))
objects = []
group = None

def pigment(col, gain=1):
    if isinstance(col,str):
        return V(tuple(int(col[i:i+2],16)/255. for i in (0,2,4))) * gain
    return V(col)*gain

def rotate(p, a, origin=zero):
    v = V(p)-origin
    return origin + V((v.x*cos(a)-v.y*sin(a),v.x*sin(a)+v.y*cos(a),v.z))

def uvrect(mat, width=1, height=1):
    base = mat if mat<4 else P
    u,v = (base%2)*.5+.016, (.5 if base<2 else 0)+.016
    w = .468*min(1,max(width, .065))
    h = .468*min(1,max(height,.065))
    u += rnd(0,.468-w)
    v += rnd(0,.468-h)
    return lambda s,t:(u+w*s,v+h*t)

class Part:
    def __init__(self, name):
        global group
        self.name = name
        self.points, self.data, self.faces, self.smooth = [],[],[],[]
        self.origin=V((0,0,0))
        self.angle=0
        objects.append(self)
        group = self

    def point(self,p,c,uv,mat):
        self.points.append(rotate(p,self.angle,self.origin) if self.angle else V(p))
        self.data.append((c,uv,mat))
        return len(self.points)-1

    def face(self,inds,soft=False):
        self.faces.append(inds)
        self.smooth.append(soft)

    def strip(self,a,b,soft=False,loop=False,flip=False):
        for i in range(0 if loop else 1,len(a)):
            q=(a[i-1],a[i],b[i],b[i-1])
            self.face(q[::-1] if flip else q,soft)

def quad(points,col,mat=W,du=1,dv=1):
    uv = uvrect(mat,du,dv)
    group.face([group.point(p,pigment(col),uv(*st),mat)
                for p,st in zip(points,[(0,0),(1,0),(1,1),(0,1)])])

def path(points,rad,col,mat=W,n=7,cap=True):
    pts=[V(p) for p in points]
    pigment0=pigment(col)
    uv=uvrect(mat,.7,.25)
    prev = u = None
    for i,p in enumerate(pts):
        d = (pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        if u is None: u=d.orthogonal().normalized()
        v=d.cross(u).normalized()
        u=v.cross(d)
        r=rad[i] if isinstance(rad,(tuple,list)) else rad
        ring=[]
        for j in range(n):
            a=2*pi*j/n
            ring.append(group.point(p+r*(u*cos(a)+v*sin(a)),pigment0,uv(i/(len(pts)-1),j/n),mat))
        if prev:group.strip(prev,ring,True,True)
        elif cap:group.face(ring[::-1])
        prev=ring
    if cap:group.face(ring)

def lathe(x,y,z,profile,col,mat=G,n=24,soft=True):
    # ordered radius, elevation, optional value. Open profiles close around the interior.
    uv=uvrect(mat,.75,.64)
    prev=None
    for i,row in enumerate(profile):
        r,h=row[:2]
        c=pigment(col,row[2] if len(row)>2 else 1)
        ring=[]
        for j in range(n):
            a=2*pi*j/n
            p=(x+r*cos(a),y+r*sin(a),z+h)
            ring.append(group.point(p,c,uv(j/n,i/(len(profile)-1)),mat))
        if prev:group.strip(prev,ring,soft,True)
        else:group.face(ring[::-1])
        prev=ring
    group.face(ring)

def hoop(x,y,z,r,thick,col,mat=W,n=20):
    path([(x+r*cos(2*pi*i/n),y+r*sin(2*pi*i/n),z) for i in range(n+1)],thick,col,mat,5,False)

def plank(a,b,width,height,col,mat=W,bevel=.012,twist=0):
    # Longitudinal fibres are always parallel to the length, including raking braces.
    a,b=V(a),V(b)
    e=(b-a).normalized()
    u=(Z if abs(e.z)<.96 else V((1,0,0))).cross(e).normalized()
    u=Matrix.Rotation(twist,3,e)@u
    v=e.cross(u)
    w,h=width*.5,height*.5
    f=min(bevel,w*.58,h*.58)
    sect=[(-w+f,-h),(w-f,-h),(w,-h+f),(w,h-f),(w-f,h),(-w+f,h),(-w,h-f),(-w,-h+f)]
    A=[a+x*u+y*v for x,y in sect]
    B=[b+x*u+y*v for x,y in sect]
    length=(b-a).length
    gain=rnd(.95,1.045)
    for i in range(8):
        k=(i+1)%8
        c=pigment(col,gain*(1.18 if i%2 and mat==W else 1.03 if i%2 else 1))
        # order selected so that cross section winds CCW as seen from end b
        quad([A[k],B[k],B[i],A[i]],c,mat,length/(2.7 if mat==W else 3.6),(A[k]-A[i]).length/(1.5 if mat==W else 3.6))
    uv=uvrect(mat,.19,.19)
    for loop,sign in [(A,-1),(B,1)]:
        group.face([group.point(p,pigment(col,gain*.9),uv(x/(2*w)+.5,y/(2*h)+.5),mat)
                    for p,(x,y) in zip(loop,sect)][::sign])

def box(x,y,z,w,d,h,col,mat=W,yaw=0,b=.012):
    axis=0 if w>=max(d,h) else 1 if d>=h else 2
    dim=(w,d,h)
    l=dim[axis]/2
    a=V((x,y,z))
    vec=V((l*cos(yaw+pi/2*axis),l*sin(yaw+pi/2*axis),0)) if axis!=2 else Z*l
    plank(a-vec,a+vec,d if axis!=1 else w,h if axis!=2 else w,col,mat,b,yaw if axis==2 else 0)

def slab(verts,z,top,color,bev=.02,weather=.04,mat=S):
    # Broken corners and two strata on each flagstone. Plan vertices wind counterclockwise.
    pp=[V(k) for k in verts]
    lo,le=min(k.x for k in pp),min(k.y for k in pp)
    w,d=max(k.x for k in pp)-lo,max(k.y for k in pp)-le
    mid=sum(pp,V((0,0)))/len(pp)
    pts=[]
    for i,k in enumerate(pp):
        for j in [-1,1]:
            direction=pp[(i+j)%len(pp)]-k
            pts.append(k+direction.normalized()*min(rnd(.25,1.45)*weather,direction.length*.23))
    uv=uvrect(mat,w/1.68,d/1.68)
    # Separate projection for the exposed stone sides.
    for pa,pb in zip(pts[-1:]+pts,pts):
        quad([(pa.x,pa.y,z),(pb.x,pb.y,z),(pb.x,pb.y,top-bev),(pa.x,pa.y,top-bev)],
             pigment(color,.903),S,(pb-pa).length/.79,(top-z)/.85)
    prev=None
    for h,inset,gain in [(z,0,.70),(top-bev,0,.84),(top,bev,1.0)]:
        face=[]
        for p in pts:
            q=p+(mid-p).normalized()*inset
            face.append(group.point((q.x,q.y,h),pigment(color,gain*rnd(.965,1.04)),uv((q.x-lo)/w,(q.y-le)/d),mat))
        if h==top:group.strip(prev,face)
        if h==z:group.face(face[::-1])
        prev=face
    group.face(face)

def brick(x,y,z,w,d,h,col,cut=.029):
    slab([(x+i*w*.5,y+j*d*.5) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]],
         z,z+h,col,min(cut*.52,.024),cut)

def grid(func,nx,ny,col,mat=L,stretch=(1,1),gain=None,flip=False):
    uv=uvrect(mat,*stretch)
    prev=None
    for j in range(ny+1):
        row=[]
        for i in range(nx+1):
            x,y=i/nx,j/ny
            c=pigment(col,gain(x,y) if gain else 1)
            row.append(group.point(func(x,y),c,uv(x,y),mat))
        if prev:group.strip(prev,row,True,False,flip)
        prev=row

# Staggered courses follow the slope of the adjoining stair lip.
Part("WornFlags")
def ground(x,t):
    return V((x+.155*t,-4.053-.158*x+t))
def corner(x,t):
    return tuple(ground(x,t))
slab([corner(-4.48,0),corner(4.36,0),corner(4.36,5.1),corner(-4.48,5.1)],.008,.151,"6c5b4b",.01,.01)
edge=[-4.48,-3.41,-2.13,-.86,.68,2.23,3.65,4.8]
courses=[0,.76,1.64,2.45,3.18,4.13,5.10]
for r,(t0,t1) in enumerate(zip(courses,courses[1:])):
    line=[-4.48]+[p+rnd(-.17,.13)+(.5 if r%2 else 0) for p in edge[1:-1]]+[[4.67,5.06,4.78,5.27,4.85,4.49][r]]
    cuts=[rnd(-.055,.055) for _ in line]
    for i,(x1,x2) in enumerate(zip(line,line[1:])):
        a=x1+.007;b=x2-.007
        c=t0+.007;d=t1-.008
        tone=pick(["aa9e91","b8a890","9b958b","b1a18c","c0b09a","ada396","aca08e"])
        slab([corner(a,c),corner(b,c),corner(b+cuts[i+1],d),corner(a+cuts[i],d)],.015,rnd(.163,.177),tone,.021,rnd(.042,.093))
# return against house and the street at right
for i in range(6):
    brick(-2.7+i*1.35,1.30,.04,1.34,1.11,.118,"a09786")

Part("TeaHouse")
oak="785338"
umber="593b2a"
flax="bb9159"
# Back plaster, limewashed returns, local exposed stone and patches of old render
box(-.26,1.45,1.72,5.73,.24,3.17,"ded0b4",P)
box(-3.00,-.05,1.465,.22,3.23,2.70,"e0ceb2",P)
box(2.49,.20,1.423,.19,2.61,2.57,"d4c3a6",P)
for x,side,depth in [(-3.0,-1,3.28),(2.49,1,2.7)]:
    start=1.48-depth
    for j in range(3):
        count=[5,6,5][j]
        for i in range(count):
            k=depth/count
            brick(x,start+(i+.5)*k,.14+.24*j,.31,k-.01,.24+(rnd(-.08,.06) if j==2 else 0),
                  pick(["797266","82776a","857e71","686559"]),.045)
    for i in range(2):
        box(x+side*.01, start+.24+i*.86,1.68,.27,.11,2.25,umber)
for i in range(9):
    brick(-2.79+.63*i,1.19,.12,.624,.4,.4,"7a7262")
for x,z in [(-2.88,1.23),(2.53,1.23),(-2.88,-1.66),(2.63,-1.40)]:
    h=3.325 if z>0 else 2.846
    brick(x,z,.116,.349,.345,.237,"7c7263")
    plank((x,z,.303),(x-.018,z+.033,h),.202,.21,oak,bevel=.021)
    side=-1 if x>0 else 1
    if z<0:
        plank((x,z,2.10),(x+side*.57,z+.042,2.73),.111,.118,umber)
        plank((x,z,2.24),(x,z+.67,2.83),.12,.11,oak)
        for j in range(4):
            hoop(x-.016,z+.026,2.53+.033*j,.143,.019,flax,W,12)
        for j in range(4):
            h0=rnd(.38,2.27);d0=rnd(-.075,.075)
            path([(x+d0,z-.095,h0),(x+d0+.007,z-.092,h0+.112),(x+d0+.004,z-.089,h0+.23)],
                 [.001,.006,.001],"493326",P,4)
plank((-3.2,-1.65,2.785),(2.87,-1.365,2.835),.154,.175,"68442c",bevel=.018)
plank((-3.25,1.31,3.316),(2.88,1.31,3.316),.18,.2,umber)
for x in [-2.92,2.63]:
    plank((x,-1.98+.048*x,2.815),(x,1.46,3.443),.126,.118,oak)
# Pegs, counter and wall cupboard
for i in range(14):
    x=-1.85+i*.264
    box(x,.664,.755,.258,.073,1.07,pick(["69452f","765039","865839"]),yaw=rnd(-.012,.012))
for x in [-2.021,-.135,1.74]:
    box(x,.629,1.737,.136,.166,2.904,umber)
    for z in [.41,1.12,1.53,2.3,3.11]:
        path([(x,.55,z),(x,.522,z)],.022,"312420",S,8)
for z in [.275,1.31,2.33]:
    box(-.13,.952,z,3.79,.824,.106,"865937")
box(-.16,.612,.41,3.81,.081,.099,umber)
for z in [1.47,2.59]:
    box(-.14,1.20,z,3.84,.095,.071,"684634")
# A single sheet pulled at its corners, with a loose central belly and hand-stitched edges.
Part("FlaxAwning")
def canopy(u,v):
    x=-3.16+6.07*u
    slack=sin(pi*u)**2
    z=3.096+.063*u+.78*v-.144*sin(pi*v)-.107*slack
    z+=.052*sin(10.8*u-.25)*cos(3*v)+.039*sin(16.2*u)*sin(6*v+1)
    z+=.018*sin(42*u+2.1*v)*(.45+.55*cos(pi*v))+.011*sin(21*v+2.6*u)
    y=-1.847+.31*(u-.5)+v*(3.5-.31*(u-.5))-.11*sin(3*pi*u+.42)*(1-v)**2
    return V((x,y,z))
def veil(s,t):return .98+.035*sin(s*32+t*.93)+.045*cos(13*s+t*2)-.088*sin(t*pi)-.05*(1-t)**12
# Warp and weft at a scale suitable for the close camera. Mirror at the four selvedges.
for panel in range(4):
    for course in range(2):
        def sheet(s,t):
            return canopy((panel+(s if not panel%2 else 1-s))*.25,(course+(t if not course else 1-t))*.5)
        def value(s,t):
            return veil((panel+(s if not panel%2 else 1-s))*.25,(course+(t if not course else 1-t))*.5)
        grid(sheet,17,13,"cda572",L,gain=value,flip=(panel%2!=course))
for v in [0,.027,.649,.973,1]:
    path([canopy(j/52,v)+Z*.006 for j in range(53)],.01 if v in [0,1] else .005,"b2976f",L,5)
for u in [0,.25,.50,.75,1]:
    path([canopy(u,j/20)+Z*.003 for j in range(21)],.009 if u in [0,1] else .004,"aa906e",L,5)
def patch(s,t):
    return canopy(.76+.079*s-.015*t,.095+.031*s+.131*t)+Z*.022
grid(patch,7,6,"3e5369",L,(.39,.37))
for i in range(6):
    q=(i+.5)/6
    for a,b in [((q,-.044),(q+.015,.047)),((q,.957),(q+.012,1.048)),((-.037,q),(.041,q+.018)),((.96,q),(1.043,q-.02))]:
        path([patch(*a)+Z*.004,patch(*b)+Z*.004],.006,"ead2a5",L,5)
for side in (-1,1):
    x=-2.89 if side<0 else 2.63
    y=-1.64 if side<0 else -1.38
    path([(x+side*.13,y-.27,3.17),(x+side*.19,y-.364,2.85),(x+side*.2,y-.32,2.67),
          (x+side*.153,y-.24,2.565),(x+side*.066,y-.19,2.513),(x-side*.08,y-.159,2.526),
          (x-side*.19,y-.074,2.69),(x-side*.17,y,3.169)],.026,"b38a52",W,8)

# Reed shade, rolled at the bottom; ties wrap the cane instead of ending in air.
Part("ReedShade")
for i in range(18):
    y=-1.278+i*.004
    z=2.814-i*.045
    path([(1.244+rnd(-.017,.012),y,z),(1.91,y+.017,z-.017),(2.511+rnd(-.009,.014),y+.034,z-.011)],
         .021,pick(["a06c36","ac7b43","bd8a51","ae7645"]),W,7)
path([(1.205,-1.28,1.988),(2.521,-1.236,1.974)],.091,"b47b3e",W,16)
for i in range(9):
    a=i*pi*2/9
    path([(1.219,-1.28+.083*sin(a),1.988+.083*cos(a)),(2.513,-1.236+.083*sin(a),1.974+.083*cos(a))],
        .019,pick(["bb8240","995a2e","bc8750"]),W,6)
for x in [1.318,1.54,1.819,2.104,2.369,2.455]:
    y=-1.28+.033*(x-1.25)
    path([(x,y-.032,2.831),(x,y+.016,2.128),(x,y-.039,2.061)]+
         [(x,y-.108*cos(j*pi/6),1.981-.107*sin(j*pi/6)) for j in range(8)]+[(x,y+.11,2.79)],.009,"493323",P,5)
# Low table, irregular plank widths and end grain
Part("TeaTable")
for x in [.137,1.989]:
    for y in [-1.528,-2.228]:
        box(x,y,.472,.125,.123,.623,"745034")
        box(x,y-.069,.70,.049,.031,.055,"503521")
    box(x,-1.88,.362,.071,.649,.066,"5b3b28")
    box(x,-1.88,.727,.113,.946,.085,umber)
for y in [-2.213,-1.549]:
    box(1.085,y,.708,1.86,.092,.122,"65442e")
for i,(y,d) in enumerate([(-2.249,.263),(-1.983,.263),(-1.729,.239),(-1.469,.276)]):
    plank((-.03+rnd(-.021,.021),y,.801),(2.188+rnd(-.015,.029),y,.801+rnd(-.004,.007)),d,.08,
          ["926643","825238","8d6043","795338"][i],bevel=.013)
    for x in [.115,2.026]:
        lathe(x,y,.837,[(.014,0),(.013,.009)],"4c3126",P,8)
for x,z,k in [(.32,.83,.24),(.16,.776,.12),(.94,.835,.19),(1.64,.813,.43),(1.45,.782,.115)]:
    path([(x,-2.383,z),(x+k*.37,-2.386,z+.003),(x+k,-2.383,z-.005)],[.001,.006,.001],"c79866",W,4)
# Inverted ivory ware and the celadon serving bowl
lathe(1.776,-1.942,.842,[(.143,0),(.148,.016),(.139,.049),(.106,.094),(.071,.111),(.067,.129),(.049,.129),(.045,.109)],"e7d8bc")
hoop(1.776,-1.942,.872,.143,.005,"788774",P)
Part("Celadon")
cx,cy=.12,-2.069
lathe(cx,cy,.843,[(.07,0,.63),(.074,.015),(.068,.027),(.102,.045),(.13,.077),(.144,.114),
                   (.151,.16),(.144,.166,1.2),(.136,.158),(.123,.109),(.099,.06),(.046,.039,.72)],"9fbcaa",G,32)
hoop(cx,cy,1.004,.146,.006,"ffefc6",G,32)
lathe(cx,cy,.97,[(.129,0),(.13,.008)],"99551c",G,32)
hoop(cx,cy,.978,.128,.003,"dfa540",G)
Part("LowSeat")
group.angle=.13
group.origin=V((1.23,-2.829,0))
for x,step in [(.585,-.073),(1.914,.073)]:
    for s in [-1,1]:
        plank((x+step,-2.829+.151*s,.159),(x,-2.829+.084*s,.56),.084,.092,oak)
    box(x,-2.829,.523,.092,.34,.075,umber)
    box(x+step*.55,-2.829,.319,.071,.228,.052,"684432")
box(1.23,-2.829,.581,1.758,.308,.077,"9a7049")
box(1.23,-2.854,.471,1.332,.069,.063,"5c3e2a")
for x in [.605,1.876]:
    lathe(x,-2.83,.613,[(.017,0),(.016,.011)],"553723",P,9)
def towel(s,t):
    u=t*.72-.304
    z=.631+min(u+.151,.151-u,0)*.946
    y=-2.829+max(-.171,min(.171,u))
    fold=sin(s*14+.4*t)+.44*sin(26*s+1)
    y+=(.011*fold+.013*sin(t*3))*max(0,1-(z-.32)/.31)
    return V((1.145+.356*s+.05*t,y,z+.0045*fold+.014*cos(9*s)*t**4))
grid(towel,13,18,"44567a",L,(.67,.83),lambda s,t:.92+.081*sin(s*14+t))
for s in [.066,.106,.916,.95]:
    path([towel(s,t/18)+V((0,-.003,.003)) for t in range(19)],.0026,"9ba3b1",L,4)
for i in range(21):
    a=towel(i/20,0)
    path([a,a+V((rnd(-.009,.009),-.006,-rnd(.034,.065)))],.0037,"6b7991",L,4)
# Fired brick stove. Firebox and upper ring are open on their inner faces.
Part("Hearth")
sx,sy=-1.962,-1.996
brick(sx,sy,.12,.981,.917,.178,"7f7868",.059)
reds=["886350","9d7059","a47659","885d4a","91644c","987762"]
for i in range(5):
    z=.298+.127*i
    for side in [-1,1]:
        for k in [-1,1]:
            brick(sx+.323*side,sy+k*.188,z,.151,.364,.122,pick(reds),.016)
    for j in [-1,1]:
        if i in [1,2]:
            brick(sx+j*.191,sy-.297,z,.102,.159,.122,pick(reds),.016)
        else:
            offset=.017 if i%2 else -.064
            brick(sx+j*.123+offset*.5,sy-.297,z,.241-j*offset,.158,.122,pick(reds),.016)
        brick(sx+j*.123,sy+.301,z,.241,.152,.122,pick(reds),.016)
box(sx,sy-.151,.54,.46,.031,.441,"201a18",S)
lathe(sx,sy,.835,[(.237,0),(.241,.067)],"291d1c",S)
for j in range(3):
    a=j*2*pi/3-.31
    brick(sx+.231*cos(a),sy+.234*sin(a),.916,.085,.081,.077,"403331",.01)
for i in range(24):
    a=i*2.4;r=sqrt(i/24)*.22
    x=sx+cos(a)*r;y=sy+sin(a)*r
    lathe(x,y,.888,[(.041,0),(.048,.025),(.027,rnd(.057,.077))],pick(["d93716","ee6414","ba2912","ff9329"]),HOT,7,False)
for i in range(6):
    path([(sx+rnd(-.094,.094),sy-.322,.464),(sx+rnd(-.088,.088),sy-.27,rnd(.512,.589))],[.031,.025],pick(["f7971d","912108","f25518"]),HOT,6)
# Kettle, spout and woven handle
Part("IronKettle")
lathe(sx,sy,.977,[(.202,0,.54),(.251,.017,.67),(.285,.066,.76),(.301,.139,.87),(.287,.217),(.25,.283),
                   (.191,.337),(.161,.345),(.165,.369),(.17,.382),(.12,.382)],"514035",S,32)
hoop(sx,sy,1.343,.167,.012,"342820",S,28)
lathe(sx,sy,1.355,[(.19,0),(.188,.018),(.144,.039),(.054,.05),(.034,.066),(.046,.096),(.036,.107)],"5e4738",G)
hoop(sx,sy,1.381,.168,.005,"937056",S,26)
path([(sx+.203,sy,1.122),(sx+.304,sy-.015,1.158),(sx+.363,sy-.013,1.232),
      (sx+.41,sy-.005,1.308),(sx+.467,sy,1.345)],[.086,.081,.06,.04,.044],"594439",S,12,False)
path([(sx+.45,sy,1.334),(sx+.469,sy,1.347)],.031,"211b19",S,12)
def arch(t,r=.273):
    return V((sx+r*cos(t),sy-.108*cos(t),1.238+.411*sin(t)))
for a in [0,pi]:
    p=arch(a,.239)
    path([p,arch(a,.292)],.037,"4a382e",S,9)
path([arch(pi*i/22) for i in range(23)],.017,"372b25",G,9)
path([arch(pi*(.24+.52*i/15)) for i in range(16)],.028,"b3824a",W,10)
path([arch(pi*(.248+.505*i/120)) + .029*V((cos(i*1.1)*cos(pi*(.248+.505*i/120)),
       sin(i*1.1),cos(i*1.1)*sin(pi*(.248+.505*i/120)))) for i in range(121)],.0058,"805438",W,5)
# Ceramic food jars, steamers and willow basket.
Part("ShopWares")
def vessel(x,y,z,r,h,col):
    shape=[(.61,0,.63),(.78,.026,.74),(.97,.34,.94),(1,.61,1),(.95,.81,1),(.76,.914,1),(.71,.956,1),
           (.84,.962,1.13),(.84,1,1.03),(.71,1,.91),(.68,.951,.62),(.86,.65,.42),(.7,.23,.29)]
    lathe(x,y,z,[(u*r,v*h,k) for u,v,k in shape],col,G,18)
    hoop(x,y,z+.805*h,r*.943,r*.028,pigment(col,1.29),P)
vessel(-2.45,.303,.16,.421,.953,"594031")
vessel(-2.402,-.603,.17,.287,.576,"706041")
vessel(-1.675,.943,1.366,.201,.363,"897063")
vessel(-1.109,.891,1.366,.248,.567,"593f2b")
vessel(-.472,.851,1.366,.167,.311,"92816e")
for x,r in [(.705,.195),(1.238,.178),(-1.533,.238)]:
    vessel(x,.964,2.39,r,.379,"666952")
for i in range(4):
    x=1.171+.042*sin(i*2.)
    z=1.369+.107*i
    rad=.349-i*.023
    lathe(x,.953,z,[(rad,0,.76),(rad,.084),(rad,.113,1.08),(rad-.016,.113),(rad-.016,.017,.72)],
          "aa7540",W,24,False)
    hoop(x,.953,z+.013,rad,.007,"70492d",W)
def basket(x,y,z,r,h):
    lathe(x,y,z,[(r*.757,0),(r,.87*h),(r,h),(r*.888,h),(r*.696,.16*h)],"6e4725",W,20,False)
    for i in range(6):
        hoop(x,y,z+h*(i+.5)/6,r*(.78+i*.045),h*.074,pick(["c99858","b38749","9a693b"]),W,18)
    for i in range(13):
        a=i*2*pi/13
        path([(x+cos(a)*r*k,y+sin(a)*r*k,z+h*t) for k,t in [(.796,0),(1.075,1)]],.009,"855931",W,5)
    hoop(x,y,z+h,r*1.016,.017,"c79756",W)
basket(.195,.911,1.363,.239,.295)
basket(2.083,.393,.164,.311,.446)
basket(1.491,-.026,.164,.251,.36)
for i in range(14):
    x=rnd(-2.46,-1.02);y=rnd(-.10,.366)
    path([(x,y,.254),(x+rnd(-.185,.087),y-.45,.309+(.073*(i%3)))],rnd(.039,.06),pick([umber,oak,"aa6c43"]),W,6)
# Completed quest leaves a tacked paper on the right-hand post.
Part("Notice")
def paper(s,t):
    return V((2.572+.402*(s-.5)+.022*t,-1.518-.041*(1-t)**3+.009*sin(s*11+t*3),1.158+.628*t+.021*s))
grid(paper,8,7,"f5e4bb",P,(.42,.6))
path([(2.594,-1.504,1.743),(2.594,-1.55,1.743)],.016,"4c3325",W)
# Right-to-left columns reproduce the actual solved phrase with the game's licensed type.
# Bake the outlines to the folded page once, instead of creating a second UI canvas.
face = bpy.data.fonts.load(str(assets.parents[2]/"ComputerUI/Fonts/ChillHuoSong_F_Bold.otf"))
def ink_letter(c,s,t):
    glyph=bpy.data.curves.new("Ink",type="FONT")
    glyph.font=face
    glyph.body=c
    glyph.resolution_u=1
    ob=bpy.data.objects.new("Ink",glyph)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.update()
    mesh=ob.to_mesh()
    try:
        points=[v.co for v in mesh.vertices]
        assert len(points)>12, "Missing glyph "+c
        xmin,xmax=min(p.x for p in points),max(p.x for p in points)
        ymin,ymax=min(p.y for p in points),max(p.y for p in points)
        size=.063/max(xmax-xmin,ymax-ymin)
        uv=uvrect(P,.12,.12)
        ids=[]
        for pt in points:
            x=s+size*(pt.x-.5*(xmin+xmax))/.402
            y=t+size*(pt.y-.5*(ymin+ymax))/.628
            ids.append(group.point(paper(x,y)-V((0,.009,0)),pigment("302019"),uv(x,y),P))
        for poly in mesh.polygons:
            group.face(tuple(ids[j] for j in poly.vertices))
    finally:
        ob.to_mesh_clear()
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.curves.remove(glyph)
for i,line in enumerate(["请乡亲们留意","以鉴宝为由","骗走旧物的人"]):
    for j,c in enumerate(line):
        ink_letter(c,.757-i*.256,.814-j*.115)
bpy.data.fonts.remove(face)
box(2.486,-1.57,1.232,.065,.009,.06,"bc4029",P,b=.001)

# Light from the afternoon side will pick out the central vein of each leaf.
def leaf(a,b,width,tint,tilt=0):
    a,b=V(a),V(b)
    vec=b-a
    right=vec.cross(Z).normalized()*width
    right=Matrix.Rotation(tilt,3,vec)@right
    ids=[]
    uv=uvrect(P,.16,.18)
    for u,v,k,h in [(0,0,.61,0),(.4,-1,.78,.23),(.74,-.7,.93,.15),(1,0,1,0),
                    (.74,.7,1.09,.15),(.4,1,1.01,.23),(.47,0,1.19,.58)]:
        ids.append(group.point(a+u*vec+v*right+h*width*Z,pigment(tint,k),uv(u,.5+.5*v),F))
    for i in range(6):group.face((ids[6],ids[i],ids[(i+1)%6]))
Part("Camellia")
def cluster(tip,r=1):
    p=V(tip)
    for i in range(13):
        t=i*2.4
        b=p+r*V((cos(t)*rnd(.16,.44),sin(t)*rnd(.19,.43),rnd(-.26,.153)))
        leaf(p,b,r*rnd(.064,.103),pick(["708540","87983d","4e692d","3e562f","648339"]),rnd(-.94,.94))
# The tree grows from the west bank, leaving the playable landing open.
path([(-4.10,-1.36,.113),(-4.067,-1.42,.84),(-3.862,-1.467,1.56),(-3.946,-1.633,2.14),
      (-3.527,-1.891,2.78),(-3.489,-2.137,3.385)], [.204,.159,.131,.115,.092,.043],"544333",W,9)
for i in range(5):
    a=2*pi*i/5
    path([(-4.087,-1.37,.55),(-4.087+.193*cos(a),-1.37+.191*sin(a),.216),
          (-4.09+.433*cos(a),-1.37+.423*sin(a),.133)],[.098,.082,.014],"604431",W,7)
for start,tip,scale in [((-3.98,-1.56,1.83),(-4.67,-2.13,2.81),1.23),((-3.666,-1.8,2.59),(-3.024,-2.85,3.35),1.01),
        ((-3.54,-2.13,3.28),(-1.631,-2.876,3.65),1.13),((-3.536,-2.12,3.19),(-2.383,-1.96,3.92),1.42),
        ((-3.83,-1.7,2.37),(-4.052,-.83,3.756),1.57),((-3.948,-1.6,2.086),(-4.351,-2.968,2.424),1.13)]:
    a=V(start);b=V(tip)
    c=a.lerp(b,.45)+V((-.051,-.06,.163))
    path([a,c,b],[.081,.049,.012],"61462c",W,7)
    for i in range(6):
        u=i/6
        base=(a.lerp(c,u*2) if u<.5 else c.lerp(b,u*2-1))
        end=base+V((rnd(-.46,.46),rnd(-.48,.48),rnd(.116,.492)))
        path([base,end],[.022,.007],"62472b",W,5)
        cluster(end,scale)
    cluster(tip,scale)
Part("FernAndMoss")
for x,y,z in [(-4.196,-2.067,.16),(-3.261,-1.98,.16),(-2.671,-1.48,.16),(-2.433,-2.187,.155),
              (2.84,-1.217,.152),(2.947,-.274,.163),(3.36,.978,.16),(3.695,1.467,.14),(-3.54,-.403,.162)]:
    for i in range(6):
        a=rnd(-pi,pi);s=rnd(.23,.55)
        d=V((cos(a),sin(a),0))*s
        p=V((x,y,z))
        points=[p+d*(k/6)**1.29+Z*s*(.383*sin(k*.43)+.037*k) for k in range(7)]
        path(points,.006,"75802c",F,4)
        for k in range(1,6):
            for side in [1,-1]:
                leaf(points[k],points[k]+d*.135+side*d.cross(Z)*(.284-k*.028)+Z*.021,
                     s*.047,pick(["849b40","8a9439","52682c","627c39"]),side*.36)
    for i in range(6):
        r=rnd(.041,.158)
        lathe(x+rnd(-.22,.22),y+rnd(-.21,.21),z-.011,[(r,0),(r*.86,r*.48),(r*.37,r*.65)],pick(["5d6b2c","898738","4f5c27"]),F,7)
# A small enclosed lantern on a bent peg, lined with ochre paper.
Part("TeaLantern")
lx,ly=-2.38,-1.884
plank((lx,-1.48,2.775),(lx,-1.973,2.765),.055,.049,umber)
path([(lx,ly,2.77),(lx,ly,2.591)],.012,"342323",P,7)
for z in [2.173,2.561]:
    lathe(lx,ly,z,[(.123,0),(.155,.019),(.153,.046),(.118,.058)],"4d3021",W,10,False)
lathe(lx,ly,2.219,[(.122,0),(.155,.047),(.154,.311),(.123,.353)],"e6b475",L,10,False)
for i in range(10):
    a=i*pi/5
    path([(lx+r*cos(a),ly+r*sin(a),z) for r,z in [(.122,2.209),(.157,2.264),(.156,2.53),(.122,2.569)]],.008,"714531",W,5)
for z in [2.274,2.52]:
    hoop(lx,ly,z,.156,.007,"63432c",W,10)
lathe(lx,ly,2.128,[(.027,0),(.04,.022),(.03,.044)],"933e25",W,9)
path([(lx,ly,2.13),(lx+.006,ly,2.033)],[.013,.033],"873125",L,9)

# Lower camellias and weathered stones hold the west corner and the verge by the steps.
Part("StoneBank")
for x,y,h,r in [(-3.728,-2.872,.435,.426),(-3.273,-3.107,.29,.303),(-4.052,-2.551,.33,.414),
                (3.225,1.24,.51,.394),(3.723,1.185,.35,.37),(4.107,1.39,.257,.264)]:
    lathe(x,y,.115,[(r*.86,0,.6),(r,.121,.78),(r*.827,h*.87),(.51*r,h)],pick(["716f5d","85765b","69674d"]),S,8,False)
    for i in range(6):
        a=i*2.4
        cluster((x+.6*r*cos(a),y+.68*r*sin(a),.13+h+rnd(-.073,.084)),rnd(.61,.89))
    for i in range(9):
        a=rnd(-pi,pi)
        p=V((x+rnd(-.1,.1),y+rnd(-.1,.1),.092+h))
        b=p+V((cos(a)*r,sin(a)*r,rnd(.117,.343)))
        path([p,b],[.017,.005],"6c5531",W,4)
        leaf(p.lerp(b,.41),b,.043,pick(["8a912e","bdaf3d","8a953f"]),rnd(-.7,.6))
# Several tea leaves have fallen on the bench and near the stove.
for x,y,z,s in [(-2.66,-2.551,.18,.102),(-2.78,-2.431,.18,.096),(-2.43,-2.938,.178,.123),
                (1.771,-2.839,.625,.087),(2.483,-1.903,.18,.084),(2.618,-2.15,.18,.11)]:
    a=rnd(0,2*pi)
    leaf((x,y,z),(x+cos(a)*s,y+sin(a)*s,z+.005),s*.28,pick(["a88a40","838a37","b49442"]))

# Steam is a small world-space ribbon; only the steam pass uses unscaled UVs.
Part("Steam")
for i in range(11):
    t=i/10
    ring=[group.point((sx+.471+(s-.5)*.63,sy+.005,1.344+t*.932),V((1,1,1)),(s,t),P) for s in [0,1]]
    if i:group.strip(prev,ring)
    prev=ring

# Trace short skylight rays in local space once. Store the contact value in the paint,
# retaining the broader moving sun and time of day in Unity.
solids=[p for p in objects if p.name not in {"Steam","Notice","Celadon"}]
coords,polys=[],[]
for part in solids:
    start=len(coords)
    coords.extend(part.points)
    polys.extend(tuple(start+i for i in f) for f in part.faces)
bvh=BVHTree.FromPolygons(coords,polys,all_triangles=False)
rayCount=22
sky=[V((sqrt(1-t*t)*cos(2.4*i),sqrt(1-t*t)*sin(2.4*i),t))
    for i in range(rayCount) for t in [(i+.5)/rayCount]]
def skylight(p):
    blocked=0
    for r in sky:
        d=bvh.ray_cast(p+r*.012,r,.80)[3]
        if d is not None: blocked+=1-d*.87
    return 1-.46*blocked/rayCount

# Editable Blender source with packed maps. Unity also uses the SRGB paint attribute
# and material category stored in the colour alpha, so there is one opaque draw per part.
image=bpy.data.images.load(str(assets/"WangSurfaces.png"))
image.pack()
mat=bpy.data.materials.new("Tea | clay, grain and flax")
mat.use_nodes=True
nodes=mat.node_tree.nodes
links=mat.node_tree.links
tex=nodes.new("ShaderNodeTexImage")
tex.image=image
tex.location=(-710,420)
color=nodes.new("ShaderNodeVertexColor")
color.layer_name="Pigment"
color.location=(-710,120)
mix=nodes.new("ShaderNodeMixRGB")
mix.blend_type='OVERLAY'
mix.location=(-360,230)
mix.inputs[0].default_value=.47
links.new(color.outputs["Color"],mix.inputs[1])
links.new(tex.outputs["Color"],mix.inputs[2])
links.new(mix.outputs[0],nodes.get("Principled BSDF").inputs["Base Color"])
for part in objects:
    me=bpy.data.meshes.new(part.name)
    me.from_pydata(part.points,[],part.faces)
    me.update()
    uv=me.uv_layers.new(name="Surface")
    layout=me.uv_layers.new(name="Courtyard")
    uv=me.uv_layers["Surface"]
    me.uv_layers.active_index=0
    paint=me.color_attributes.new(name="Pigment",type='BYTE_COLOR',domain='POINT')
    ao={}
    for i,(p,(c,st,kind)) in enumerate(zip(part.points,part.data)):
        if part.name in ("Camellia","FernAndMoss","StoneBank","Steam","Notice","Celadon","FlaxAwning","ReedShade"):
            k=1
        else:
            key=tuple(round(a,2) for a in p)
            if key not in ao:ao[key]=skylight(p)
            k=ao[key]
        paint.data[i].color_srgb=(*[min(1,v*k) for v in c],(kind+1)/8.)
    for i,face in enumerate(me.polygons):
        face.use_smooth=part.smooth[i]
        for j in face.loop_indices:
            index=me.loops[j].vertex_index
            uv.data[j].uv=part.data[index][1]
            p=part.points[index]
            layout.data[j].uv=((p.x+5.)/11,(p.y+5.2)/7.2)
    obj=bpy.data.objects.new(part.name,me)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    print(part.name,len(part.points),sum(len(f)-2 for f in part.faces))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/"WangTea.blend"))
bpy.ops.export_scene.fbx(filepath=str(assets/"WangTea.fbx"),object_types={'MESH'},axis_forward='-Z',
    axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,
    mesh_smooth_type='OFF',colors_type='SRGB',path_mode='STRIP',bake_anim=False,add_leaf_bones=False)

# Visibility for the worn flags, independent of Unity shadow cascade resolution.
# Store short-range sky visibility, a broad penumbra and grazing occlusion as linear data.
# These are lighting coefficients, never a photograph of the rendered scene.
if "rebake" in sys.argv or not (assets/"CourtyardAO.png").exists():
    # Stationary owner: include contact of his shoes without freezing waving arms or the player.
    Part("FootContact")
    for side in (-1,1):
        lathe(-.546+side*.157,-1.934,.163,[(.12,0),(.136,.077),(.123,.36),(.103,.51)],"ffffff",S,10)
    lathe(-.546,-1.91,.695,[(.24,0),(.221,.54),(.417,.74),(.459,1.02),(.225,1.34)],"ffffff",S,14)
    coords=[];polys=[]
    for part in objects:
        if part.name in ("Steam","Notice","WornFlags"):continue
        start=len(coords)
        coords.extend(part.points)
        polys.extend(tuple(start+i for i in f) for f in part.faces)
    cast=BVHTree.FromPolygons(coords,polys,all_triangles=False)
    size=(512,336)
    data=[]
    rays=[V((.411+.163*cos(i*2.4),-.619+.153*sin(i*2.4),1)).normalized() for i in range(11)]
    for j in range(size[1]):
        y=(j+.5)*7.2/size[1]-5.2
        for i in range(size[0]):
            x=(i+.5)*11/size[0]-5
            p=V((x,y,.186))
            reach=low=side=0.
            for v in sky:
                dist=cast.ray_cast(p,v,1.65)[3]
                if dist is not None:
                    reach+=1-dist*.599
                    low+=max(0,1-dist*3.38)
            for v in rays:
                if cast.ray_cast(p,v,4.6)[3] is not None:side+=1
            data.extend((1.-reach/rayCount,1.-side/len(rays),1.-low/rayCount,1.))
    field=bpy.data.images.new("CourtyardAO",width=size[0],height=size[1],alpha=False,float_buffer=False,is_data=True)
    field.pixels.foreach_set(data)
    field.file_format='PNG'
    field.filepath_raw=str(assets/"CourtyardAO.png")
    field.save()
