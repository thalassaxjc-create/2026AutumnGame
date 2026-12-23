"""Small trades along the river. Blender 5.x, in metres, Z up.
blender -b --factory-startup --python Tools/RiverTrades.py -- [directory]
Each named mesh has its origin at a scene anchor. UV.x is wind, UV.y lamp light.
"""
import bpy, math, random, sys
from math import pi,sin,cos,tau
from mathutils import Vector as V
from pathlib import Path

project=Path(__file__).resolve().parent.parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
out=Path(args[0]).resolve() if args else project/'Assets/Resources/Rendering'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
rng=random.Random(3935)
roll,pick=rng.uniform,rng.choice
objects=[]
oak='865034';joint='563126';split='c08b4d';gold='daa55a';flax='f4e0b1';plum='b53b2b'
blue='274564';deep='192e42';celadon='85aa9b';jade='3e7363';iron='393c45'
up=V((0,0,1))
def tone(c,g=1.):
    return tuple(min(1,int(c[i:i+2],16)/255*g) for i in (0,2,4))+(1.,)

class Layer:
    def __init__(self,name):
        global active
        self.points=[];self.pigment=[];self.uv=[];self.polys=[];self.smooth=[]
        self.name=name;objects.append(self);active=self
    def finish(self,paint):
        me=bpy.data.meshes.new(self.name)
        me.from_pydata(self.points,[],self.polys)
        if me.validate():raise ValueError('Invalid faces on '+self.name)
        me.update()
        uv=me.uv_layers.new(name='Hem')
        col=me.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='POINT')
        for i,c in enumerate(self.pigment):col.data[i].color_srgb=c
        for i,p in enumerate(me.polygons):
            p.use_smooth=self.smooth[i]
            for j in p.loop_indices:uv.data[j].uv=self.uv[me.loops[j].vertex_index]
        ob=bpy.data.objects.new(self.name,me)
        bpy.context.collection.objects.link(ob);ob.data.materials.append(paint)
        print(self.name,len(me.vertices),len(me.loop_triangles))
        return ob

def vertex(p,c,k=1,wind=0,glow=0):
    active.points.append(tuple(p));active.pigment.append(tone(c,k));active.uv.append((wind,glow))
    return len(active.points)-1
def face(indices,smooth=False):
    active.polys.append(indices);active.smooth.append(smooth)
def strips(rows,smooth=False,closed=False):
    for a,b in zip(rows,rows[1:]):
        for j in range(len(a)-(0 if closed else 1)):
            h=(j+1)%len(a);face((a[j],a[h],b[h],b[j]),smooth)

def sweep(points,r,c,n=7,wind=0,glow=0,smooth=False):
    points=list(map(V,points))
    rows=[];u=None
    for i,p in enumerate(points):
        axis=(points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
        u=axis.orthogonal().normalized() if u is None else (u-axis*axis.dot(u)).normalized()
        v=axis.cross(u)
        w=wind[i] if type(wind) in (tuple,list) else wind
        rad=r[i] if type(r) in (tuple,list) else r
        rows.append([vertex(p+rad*(cos(tau*j/n)*u+sin(tau*j/n)*v),c,1-.085*(j%3==0),w,glow) for j in range(n)])
    strips(rows,smooth,True)
    face(rows[0][::-1]);face(rows[-1])

def rod(a,b,r,c,n=7,**kw):sweep((a,b),r,c,n,**kw)
def vessel(o,profile,c,n=18,wind=0,glow=0):
    rows=[]
    for i,row in enumerate(profile):
        z,r=row[:2]
        rows.append([vertex(V(o)+V((r*cos(tau*j/n),r*sin(tau*j/n),z)),c,row[2] if len(row)>2 else .91+.08*i/len(profile),wind,glow) for j in range(n)])
    strips(rows,True,True)
    face(rows[0][::-1]);face(rows[-1])
def bead(o,r,c,h=1,wind=0,glow=0,n=10):
    vessel(o,[(r*h*sin(t*pi/8),r*cos(t*pi/8),.93+t*.04) for t in range(-3,4)],c,n,wind,glow)
def loop(o,R,r,c,n=20,wind=0):
    points=[V(o)+V((R*cos(tau*i/n),R*sin(tau*i/n),0)) for i in range(n+1)]
    sweep(points,r,c,5,wind)
def plank(o,w,d,h,c,ch=.02,yaw=0):
    a=w*.5;b=d*.5;ch=min(a*.8,b*.8,h*.37,ch)
    def corner(x,y,z):return V(o)+V((x*cos(yaw)-y*sin(yaw),y*cos(yaw)+x*sin(yaw),z))
    rows=[]
    for z,sl,k in ((-h*.5,ch,.65),(-h*.5+ch,0,.76),(h*.5-ch,0,.97),(h*.5,ch,1.12)):
        x=a-sl;y=b-sl;l=min(ch,x*.56,y*.56)
        rows.append([vertex(corner(u,v,z),c,k) for u,v in ((-x+l,-y),(x-l,-y),(x,-y+l),(x,y-l),(x-l,y),(-x+l,y),(-x,y-l),(-x,-y+l))])
    strips(rows,False,True);face(rows[0][::-1]);face(rows[-1])
def leaf(a,b,width,arch,c,wind=0):
    a,b=V(a),V(b);cross=(b-a).cross(up).normalized()*width
    rows=[]
    for j,t in enumerate((0,.29,.63,.88,1)):
        mid=a.lerp(b,t)+up*(sin(t*pi)*arch)
        w=.035+sin(t*pi)**.8
        rows.append([vertex(mid+cross*(w*i)+up*(.31*width*w*(1-abs(i))),c,(.67+.45*t)*(1-.085*i),wind*t) for i in (1,0,-1)])
    strips(rows)
def basket(x,y,z,r,h,fill=True):
    vessel((x,y,z),[(0,.72*r,.64),(h*.46,.887*r,.92),(h,r,1),(h,r*.91,.89),(.09*h,.68*r,.5)],'bb7f44')
    for i in range(7):
        w=(i+.52)/7
        loop((x,y,z+w*h),r*(.73+.315*w-.038*w*w),.012,pick(('a96a39','d7a159','916039')),20)
    for j in range(14):
        a=tau*j/14;dx,dy=cos(a)*r,sin(a)*r
        sweep([(x+dx*k,y+dy*k,z+h*t) for t,k in ((0,.714),(.44,.893),(1,1))],.011,'e4b571',4)
    loop((x,y,z+h),r,.027,'e9b976',24)
    if fill:
        for j in range(18):
            a=j*2.4;l=r*roll(.15,.78)
            b=V((x+cos(a)*l,y+sin(a)*l,z+h*.62))
            e=b+V((l*.41*cos(a),l*.41*sin(a),roll(.24,1.02)))
            rod(b,e,(.035,.026),pick((gold,'f1d281','d8ad6d','b8b266')),4)
def plant(x,y,z,size,china='597e79',flowers=True):
    o=V((x,y,z));r=.33*size
    vessel(o,[(h*r,w*r,k) for h,w,k in [(0,.64,.53),(.18,.76,.73),(.51,.99,1),(1.13,1.04,1),(1.27,.81,.91),(1.52,.82,1),(1.54,.70,.78),(1.38,.68,.49)]],china)
    for h,w in ((1.2,.964),(1.51,.82)):loop(o+up*h*r,w*r,.015*size,flax)
    top=o+up*1.42*r
    vessel(top,[(0,.69*r),(.023,.685*r)],'54362e')
    for j in range(23):
        t=j*2.399;l=roll(.22,.58)*size
        end=top+V((cos(t)*l,sin(t)*l,roll(-.17,.44)*size))
        leaf(top,end,.10*size,roll(.10,.285)*size,pick(('337260','759143','528849','9baa53','b7be5e')),.33)
    if not flowers:return
    for j in range(5):
        t=j*2.399;b=top+V((.29*cos(t),.29*sin(t),roll(.32,.72)))*size
        rod(top,b,.014*size,jade,5,wind=(0,.12))
        for k in range(5):
            a=k*tau/5
            bead(b+V((.079*cos(a),.079*sin(a)*.69,.067*sin(a)))*size,.066*size,'fff1c9' if j%2 else 'e77c50',.86,.12,n=6)
        bead(b+V((0,-.045,.03))*size,.052*size,'ecad47',.85,.12,n=7)
def pennant(x,y,z,w,h,c,motif):
    # The batik borders, linework and tassels have the same deformation as the cloth.
    def cloth(u,v,ink=0):
        return V((x+(u-.5)*w+.074*v*v,
                  y-.042*sin(11*u+.53*v)-.024*cos(19*u+v*2.8)*v-.079*sin(4*v)-ink,
                  z-v*(h+.043*cos(7*u+.35)+.018*sin(u*32))))
    def field(a,b,d,e,color,lift=0,n=14,m=10):
        rows=[]
        for j in range(m+1):
            t=d+(e-d)*j/m
            row=[]
            for i in range(n+1):
                u=a+(b-a)*i/n
                row.append(vertex(cloth(u,t,lift),color,.925+.045*cos(10*u+t)+.038*sin(16*t-2*u),t*t))
            rows.append(row)
        strips(rows,True)
    def draw(pts,r,color):
        vals=[]
        for a,b in zip(pts,pts[1:]):
            for j in range(3):vals.append((a[0]+(b[0]-a[0])*j/3,a[1]+(b[1]-a[1])*j/3))
        vals.append(pts[-1])
        sweep([cloth(u,t,.035) for u,t in vals],[r*(.33 if k in (0,len(vals)-1) else 1.) for k in range(len(vals))],color,5,[v*v for u,v in vals])
    field(0,1,0,1,c)
    for a,b in ((.064,.088),(.889,.923),(.938,.95)):
        field(0,1,a,b,flax,.012,m=1)
    for a,b in ((.045,.061),(.939,.955)):
        field(a,b,0,1,flax,.016,n=1)
    for s in (-1,1):
        p=cloth(.5+s*.415,.986)
        sweep([p,p+V((.012,0,-.062)),p+V((.025,.003,-.19))],[.02,.013,.043],plum,7,wind=1)
        bead(p+V((.012,0,-.055)),.024,gold,1.13,1)
    rod((x-.62*w,y,z+.036),(x+.62*w,y,z+.036),.037,oak)
    for sx in (-.46,-.15,.15,.46):
        rod((x+w*sx,y-.04,z+.06),(x+w*sx,y-.04,z-.033),.025,flax)
    if motif=='tea':
        # 茶, hand-lettered in the white reserve.
        paths=[[(.167,.291),(.45,.277),(.831,.268)],[(.31,.192),(.373,.37)],[(.657,.18),(.598,.367)],
               [(.508,.335),(.379,.463),(.138,.571)],[(.495,.354),(.688,.465),(.87,.51)],
               [(.254,.586),(.72,.566)],[(.50,.467),(.503,.796),(.416,.77)],
               [(.41,.62),(.22,.76)],[(.6,.615),(.78,.739)]]
        for line in paths:draw(line,w*.026,flax)
    if motif=='plum':
        draw([(.1,.775),(.395,.671),(.59,.432),(.745,.198)],w*.016,flax)
        draw([(.42,.65),(.694,.564),(.824,.432)],w*.011,flax)
        for u,v in [(.299,.698),(.625,.347),(.767,.499),(.468,.52),(.391,.222)]:
            for k in range(5):
                a=tau*k/5;f=u+.054*sin(a);g=v+.042*cos(a)
                bead(cloth(f,g,.036),.037*w,flax,1,g*g,n=6)
            bead(cloth(u,v,.058),.023*w,'dba05c',1,v*v,n=6)
def bell(x,y,z,s):
    rod((x,y,z),(x,y,z-.21*s),.016*s,joint)
    vessel((x,y,z-.40*s),[(.0,.143*s,.82),(.04*s,.145*s,1.15),(.071*s,.106*s,.81),(.154*s,.095*s,1),(.216*s,.041*s,1.2)],'8d6740',10)
    bead((x,y,z-.416*s),s*.04,gold)
    q=V((x,y,z-.434*s));e=q+V((.063*s,.017*s,-.42*s))
    rod(q,e,.008*s,plum,5,wind=(0,1))
    rod(q.lerp(e,.22),e,(.028*s,.061*s),plum,5,wind=(.25,1))
    rod(q.lerp(e,.27),q.lerp(e,.33),.041*s,gold,6,wind=(.27,.33))
def straw(x,y,z,w,d):
    for k in range(14):
        t=roll(-1.6,1.6)
        o=V((x+roll(-w,w),y+roll(-d,d),z))
        e=V((cos(t),sin(t),0))*roll(.08,.29)
        sweep([o,o+e*.5+up*roll(.008,.02),o+e],[.003,.016,.006],pick(('eac577','d19847','b88440')),4)
    for j in range(4):
        t=roll(-1.7,.7);r=roll(.043,.094)
        o=V((x+roll(-w,w),y+roll(-d,d),z+r))
        pts=[]
        for k in range(18):
            a=.48*k
            pts.append(o+V((cos(t)*(r*cos(a)),sin(t)*(r*cos(a)),r*sin(a)))+V((-sin(t),cos(t),0))*k*.012)
        sweep(pts,.012,'e6b062',4)
def weaver():
    Layer('Weaver')
    # Local to the existing frame. The doorway remains empty across the entire span.
    basket(-3.96,-.02,.082,.45,.58)
    basket(-3.24,-.317,.094,.284,.295,False)
    straw(-3.802,-.328,.117,.59,.21)
    for j in range(9):
        a=j*2.4
        base=V((-4.72+.16*cos(a),.07+.16*sin(a),.073))
        end=base+V((-.37+cos(a)*.064,.512+sin(a)*.16,roll(1.82,2.7)))
        rod(base,end,(.06,.049),pick(('e4bd73','dab363','a0a44c','928944')),7)
    for x,y,z in [(-4.814,.207,.652),(-4.986,.442,1.65)]:
        for i in range(3):loop((x,y,z+i*.049),.235+i*.003,.026,plum if i!=1 else 'e19941')
    # Suspend the timber from the lintel with hemp ties and turned wooden stops.
    for x in (-3.415, 2.867):
        for sign in (-1,1):
            sweep([(x+sign*.057,.003,3.114),(x+sign*.067,.04,3.33),
                   (x+sign*.069,.109,4.53),(x+sign*.083,.197,4.997)],.023,'a27a45',6)
        for j in range(3):
            rod((x-.084,-.035,3.274+j*.033),(x+.087,-.035,3.274+j*.033),.021,flax,5)
        bead((x,.044,3.421),.082,joint,1.52)
        loop((x,.044,3.421),.083,.014,gold,12)
    for x in (-3.53,-1.61,1.61,3.53):
        for j in range(3):
            rod((x+j*.04,-.048,3.20),(x+j*.04,-.048,3.038),.018,flax,5)
    for x in (-2.60,-2.01,-1.46,-.34,.35,1.46,2.12,2.61):
        length=1.67 if abs(x)<1 else 1.10
        rod((x,-.012,3.12),(x,-.012,length),.009,'f6dca5',5)
    for x in (-3.24,3.24):
        bell(x,-.014,1.063,.70)
    plant(4.34,.15,.094,1.12)
    # Worn Huizhou sill in front of the sliding door at local x=6.99.
    plank((6.99,.59,.103),2.91,.77,.138,'967151',.053)
    for j in range(13):
        x=roll(5.68,8.1);y=roll(.273,.84)
        sweep([(x,y,.174),(x+.112,y-.007,.175),(x+.199,y,.174)],[.002,.009,.002],pick(('653e28','d9aa6b','be8654')),4)
    for x in (5.685,8.29):
        plank((x,.595,.178),.098,.61,.024,iron,.009)
        for y in (.385,.788):bead((x,y,.195),.023,gold,.41,n=7)
def gate():
    Layer('EastGate')
    for sign in (-1,1):
        x=sign*2.0
        for h in (.717,.811,3.25):plank((x,0,h),.534,.534,.068,'684128')
        for j in range(3):
            px=x+sign*.232
            sweep([(px,-.25,.976+j*.112),(px-.049*sign,-.25,1.14+j*.12),(px,-.25,1.52+j*.155)], [.008,.018,.004],'c18755',5)
        # The red silk lanterns of the original gate have no hanging chains.
        dx=sign*1.35
        rod((dx,-.32,3.15),(dx,-.262,3.734),.021,joint,7)
        rod((dx,-.263,3.72),(dx,.065,3.72),.056,joint,8)
        silk=[(-.254,.16,.54),(-.222,.225,.73),(-.181,.274,.85),(-.10,.313,1.0),(0,.328,1.06),
              (.10,.313,1.09),(.181,.274,1.02),(.222,.225,.91),(.254,.16,.79)]
        vessel((dx,-.32,2.95),silk,'d6462c',16,glow=1)
        for j in range(12):
            a=j*tau/12
            sweep([(dx+r*cos(a),-.32+r*sin(a),2.95+z) for z,r,k in silk],.0075,'a02d22',4,glow=.36)
        for j in (-1,1):
            loop((dx,-.32,2.95+j*.215),.238,.014,'e8a342',20)
        loop((dx,-.32,2.95),.329,.009,'eeb768',20)
        bead((dx,-.32,2.592),.05,gold,.77)
        for j in (-1,0,1):
            rod((dx,-.32,2.533),(dx+.051*j,-.309,2.34-.047*(1-abs(j))),(.008,.022),plum,5,wind=(.08,.71))
        # Lacquer keys on stone footings.
        plank((x,-.539,.295),.46,.057,.328,'76664d',.023)
        for u in (-1,1):
            sweep([(x+.194*u,-.578,.231),(x+.134*u,-.578,.364),(x+.062*u,-.578,.283),(x,-.578,.397)],
                  [.01,.016,.018,.009],'e3d3a6',5)
    # A gilded landscape on the central board, recognisable at street scale.
    plank((0,-.245,3.479),1.42,.061,.346,deep,.019)
    sweep([(-.626,-.284,3.405),(-.42,-.284,3.551),(-.24,-.284,3.468),(-.076,-.284,3.589),(.12,-.284,3.467),(.28,-.284,3.532),(.548,-.284,3.414)],
          [.008,.019,.018,.022,.018,.018,.007],gold,6)
    sweep([(-.414,-.286,3.39),(-.246,-.286,3.42),(.12,-.286,3.382),(.516,-.286,3.402)],
          [.006,.011,.018,.004],flax,6)
    bead((.488,-.293,3.559),.049,'f1c074')
    # Clear centre, one wind bell and white tea flowers in an ash glaze jar.
    bell(-2.305,-.212,3.695,1.32)
    plant(-2.526,-.521,.088,1.10,'35646b')
    for j in range(19):
        x,y=roll(-2.24,-.94),roll(-1.8,-.62)
        leaf((x,y,.103),(x+roll(.045,.26),y+roll(-.17,.17),.095),.043,.021,pick(('cb752f','be9242','a4a844')))
def home():
    Layer('Doorstep')
    for sign in (-1,1):
        x=sign*1.53
        for j in range(3):
            rod((x-.121+j*.11,-.012,1.609),(x-.09+j*.08,-.038,1.394-.058*(j%2)),(.018,.031),plum,6,wind=(0,.7))
        bead((x,-.026,1.561),.04,gold)
    # The paving is 1.353 m below the private court.
    plant(-3.297,.44,-1.243,1.12,'32545d')
    plant(-2.546,.27,-1.243,.78,'ab6043',False)
    basket(3.02,.354,-1.241,.369,.448,False)
    for j in range(9):
        a=2.4*j
        bead((3.02+.183*cos(a),.354+.18*sin(a),-.924+.025*j),.119,pick(('cf6531','e58931','eaab45')),.85,n=8)
def tea():
    Layer('Teahouse')
    pennant(1.955,-1.986,3.026,.77,1.,'2f6154','tea')
    for x in (1.66,2.26):
        rod((x,-1.952,3.07),(x,-1.535,3.073),.027,oak)
    # A few loose leaves beside the celadon bowl.
    for j in range(6):
        x,y=roll(.51,.842),roll(-2.229,-2.09)
        leaf((x,y,.849),(x+.076,y+roll(-.066,.043),.85),.016,.011,pick(('405337','71864a','7e6437')))
def arcade():
    Layer('Arcade')
    # Same reference frame as the North Market. Independent stall motifs.
    y=-8.077;z=.470
    for x,r,c in ((.126,.34,'789491'),(.786,.276,'a95a3b'),(1.277,.175,'e3bf82'),(4.485,.331,'355253')):
        vessel((x,y,z),[(r*a,r*b,k) for a,b,k in [(0,.57,.47),(.24,.76,.81),(.66,1,1),(1.01,.96,1.03),(1.37,.56,1.11),(1.59,.48,1)]],c)
        for h,diam in ((.68,1.01),(.89,.982)):loop((x,y,z+h*r),r*diam,.012,'e1d3a7')
        vessel((x,y,z+1.59*r),[(0,.56*r),(.079,.58*r),(.109,.26*r)],'82532e')
        bead((x,y,z+1.59*r+.122),.063,gold,.6)
    for j in range(3):
        plank((3.328,y-.066,z+.065+j*.137),1.155-j*.094,.61,.14,(blue,'c47659','eac477')[j],.044,roll(-.051,.066))
        rod((3.063,y-.386,z+.089+j*.135),(3.59,y-.386,z+.092+j*.135),.013,flax)
    pennant(.223,-9.09,2.407,.914,1.255,blue,'plum')
    for x in (-.161,.636):rod((x,-9.09,2.43),(x,-8.689,2.56),.038,joint)
    # A short indigo counter runner with hand-resist gables and double woven edges.
    def drape(u,v,dy=0):
        return (1.655+u*1.395,-8.977-.037*cos(16*u)*v-.077*sin(v*4.7)-dy,.578-v*.926-.028*cos(7*u)*v)
    def inkline(p,c,r=.014):
        sweep([drape(u,v,.023) for u,v in p],r,c,5,[.36*v*v for u,v in p])
    plank((2.35,-8.493,.562),1.402,.986,.037,blue,.014)
    rows=[]
    for j in range(11):
        v=j/10
        rows.append([vertex(drape(i/18,v),blue,.96+.071*sin(i*.9),.36*v*v) for i in range(19)])
    strips(rows,True)
    for j in (.098,.873,.925):inkline([(i/18,j) for i in range(19)],flax)
    for j in range(8):
        x=.041+j*.127
        rod(drape(x,.982),drape(x,1.096),.017,flax,5,wind=(.34,.41))
    for u in (.272,.499,.718):
        v=.496 if u>.6 else .237 if u>.45 else .387
        inkline([(u-.127,.737),(u-.127,v+.143),(u-.073,v+.143),(u-.073,v+.06),
                 (u-.027,v+.06),(u-.027,v),(u+.027,v),(u+.027,v+.06),
                 (u+.073,v+.06),(u+.073,v+.143),(u+.127,v+.143),(u+.127,.737)],flax,.016)
    inkline([(.121,.74),(.23,.731),(.45,.74),(.619,.753),(.88,.741)],flax,.015)
    bead(drape(.758,.267,.032),.05,'efc27a',1,.03)
    # Blacksmith's trestle, display tongs, mallets and hot copper.
    for x in (7.41,8.847):plank((x,y,z+.412),.128,.21,.814,oak)
    for b in (z+.164,z+.613):
        plank((8.116,y-.064,b),1.74,.193,.119,'603a29')
    for j in range(3):
        x=7.665+j*.463
        rod((x,y-.259,z+.113),(x+.089,y-.259,z+.894),(.049,.041),split,8)
        plank((x+.083,y-.259,z+.857),.395,.232,.224,(iron,'915737','434655')[j],.036,.092)
        plank((x-.10,y-.259,z+.857),.041,.235,.223,'787579')
        plank((x,y-.228,z+.229),.142,.116,.087,joint)
    # Crossed tools and two small sparks, fitted into the recess of the sign.
    x,y0,z0=10.023,-9.261,-.249
    for direction in (-1,1):
        rod((x-direction*.182,y0,z0-.153),(x+direction*.122,y0,z0+.116),.026,'f7c66f',6)
        rod((x+direction*.067,y0,z0+.173),(x+direction*.183,y0,z0+.062),.054,flax,6)
        for j in (0,1):bead((x+direction*(.35+.135*j),y0,z0+.013*j),.025,gold,1.44)
        rod((x+direction*.588,y0,z0),(x+direction*1.044,y0,z0),(.016,.003),gold)
    for j in range(5):
        rod((11.326,y-.031+j*.074,z+.069),(12.28,y+.022+j*.074,z+.079),.052,iron,8)
    for j in range(3):loop((11.849,y+.023,z+.164+j*.093),.313-j*.055,.037,'b56937')
    for j in range(3):
        x=12.433-j*.291
        rod((x,-8.894,2.325),(x,-8.91,1.72+j*.107),.014,joint,5)
        rod((x,-8.906,2.325),(x,-8.648,2.379),.018,iron,5)
        vessel((x,-8.909,1.63+j*.107),[(0,.093),(.036,.084),(.141,.053)],'d29246',8)
        bead((x,-8.91,1.618+j*.107),.032,'ebc176')
def build():
    for part in (weaver,gate,home,tea,arcade):part()
    mat=bpy.data.materials.new('HuiPigment')
    mat.use_nodes=True;n=mat.node_tree.nodes;links=mat.node_tree.links
    ink=n.new('ShaderNodeVertexColor');ink.layer_name='Pigment'
    links.new(ink.outputs[0],n.get('Principled BSDF').inputs['Base Color'])
    n.get('Principled BSDF').inputs['Roughness'].default_value=.76
    rows=[layer.finish(mat) for layer in objects]
    bpy.ops.export_scene.fbx(filepath=str(out/'RiverTrades.fbx'),object_types={'MESH'},axis_forward='-Z',
        axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,
        mesh_smooth_type='OFF',colors_type='SRGB',path_mode='STRIP',bake_anim=False,add_leaf_bones=False)
    if '--source' in args:
        for i,ob in enumerate(rows):ob.location=(0.,i*12.,0.)
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'RiverTrades.blend'))
if __name__=='__main__':build()
