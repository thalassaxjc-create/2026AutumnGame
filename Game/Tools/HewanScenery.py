"""Hewan Valley. Blender 5.1, from project root: blender -b -t 2 -P Tools/HewanScenery.py -- <staging> --source
Positions in metres: river east = X, uphill = Y, elevation = Z. Sites are surveyed from the playable
scene (not collision proxies); regenerate only when moving a neighbourhood. UV0 supplies motion and
glow on solids. Foliage uses UV0 for the orchard atlas and vertex channels for wind and shade.
"""
from pathlib import Path
import sys, json, math, bpy
sys.path.insert(0,str(Path(__file__).resolve().parent))
import RiverTrades as G
from RiverTrades import *
from contextlib import contextmanager
sites=json.loads(Path(__file__).with_name('HewanSites.json').read_text('utf8'))
rng.seed(9322)
groups={}
indigo='334c71'; navy='1d354b'; red='be5034'; soot='312c30'; timber='68412e'; ash='625b55'
slate='424751'; lime='ece2ce'; clay='a75b3f'; terra='87442f'; sand='c8ac76'
def batch(name):
    if name not in groups:groups[name]=Layer(name)
    G.active=groups[name]
def box(o,w,d,h,c):
    x,y,z=o;w*=.5;h*=.5;d*=.5
    rows=[[vertex((x+i*w,y+j*d,z+h*k),c,1 if k>0 else .78) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))] for k in (-1,1)]
    strips(rows,False,True);face(rows[0][::-1]);face(rows[1])
@contextmanager
def frame(x,y,z,angle=0):
    # A local architectural frame may contain both solids and leaf clusters.
    old={k:len(ob.points) for k,ob in groups.items()}
    c=cos(math.radians(angle));s=sin(math.radians(angle))
    yield
    for key,ob in groups.items():
        for i in range(old.get(key,0),len(ob.points)):
            a,b,h=ob.points[i]
            ob.points[i]=(x+c*a-s*b,y+s*a+c*b,z+h)
def spray(x,y,z,w,h,q=0,angle=0,pitch=.5,shade=1.,wind=.6):
    old=G.active
    batch(old.name+'_Leaves')
    a=math.radians(angle);u=V((cos(a),sin(a),0));v=V((-sin(a),cos(a),0))
    dx=(q%2)*.5;dy=.5 if q<2 else 0
    flip=roll(0,1)<.5; skew=roll(-.10,.10)
    rows=[]
    for k in range(3):
        t=k*.5
        row=[]
        for j in range(3):
            f=j*.5
            p=V((x,y,z))+w*u*(f-.5+skew*(t-.5))+h*v*((t-.5)*pitch+.10*(j-1)**2)+up*h*((t-.5)*math.sqrt(1-pitch**2)-.06*(j-1)**2)
            idx=vertex(p,'ffffff',1,dx+.009+.482*(1-f if flip else f),dy+.009+.482*t)
            G.active.pigment[idx]=(min(1,.5*shade*(.62+.49*t)),.04+t*.87*wind,.3 if q<2 else .88,1)
            row.append(idx)
        rows.append(row)
    strips(rows,True)
    G.active=old
def tuft(x,y,z,w=1.1,q=2):
    spray(x,y,z+.264*w,w,.76*w,q,roll(-34,34),roll(.25,.51),roll(.85,1.18),.54)
def wheel(x,y,z,r,c,wire=.022):
    sweep([(x+cos(tau*i/16)*r,y,z+r*sin(tau*i/16)) for i in range(17)],wire,c,5)
def jar(x,y,z,h,c):
    vessel((x,y,z),[(a*h,b*h,d) for a,b,d in [(0,.24,.48),(.07,.29,.64),(.42,.41,.96),(.70,.396,1.03),(.87,.27,1),(.92,.20,.9),(.95,.247,1),(1,.244,1.25),(1,.18,.64),(.89,.177,.27)]],c,12)
    loop((x,y,z+.72*h),.389*h,.017*h,flax,14)
def lamp(x,y,z,k=1):
    rod((x,y,z+.04),(x,y,z-.25*k),.018,joint,4)
    for t in [-.24,-.92]:vessel((x,y,z+t*k),[(0,.13*k),(.071*k,.13*k)],joint,10)
    vessel((x,y,z),[(t*k,r*k,b) for t,r,b in [(-.87,.125,.66),(-.78,.217,.85),(-.63,.25,1.2),(-.41,.24,1.22),(-.30,.208,.92),(-.21,.126,.71)]],'e96732',12,glow=.89)
    for t in [-.76,-.32]:loop((x,y,z+t*k),.225*k,.012*k,gold,12)
    rod((x,y,z-.89*k),(x+.033,y,z-1.2*k),(.025*k,.053*k),red,6,wind=(0,.65))
    bead((x,y,z-.97*k),.052*k,gold,n=6)
def blind(x,y,z,w,h):
    for j in range(23):
        zz=z-h*(j+.5)/23
        box((x,y,zz),w,.05,h*.039,pick(('c5894d','ce9852','e1af63','b4783c')))
    rod((x-w*.53,y,z),(x+w*.53,y,z),.06,joint)
    rod((x-w*.505,y-.066,z-h),(x+w*.505,y-.066,z-h),.131,split,10)
    for k in (-.38,-.33,.33,.38):
        rod((x+w*k,y-.036,z),(x+w*k,y-.049,z-h),.012,joint,4)
        rod((x+w*k,y-.066,z-h),(x+w*k+.022,y-.066,z-h),.138,timber,10)
def sash(x,y,z,w,h,c='ba7841',light=.52,fancy=True):
    # Recessed oiled paper with two staggered lattice registers.
    pts=[vertex((x+a*w,y,z+b*h),c,d,0,light) for a,b,d in [(-.5,-.5,.65),(.5,-.5,.67),(.5,.5,1),(-.5,.5,.94)]]
    face(pts)
    for i in (-1,1):
        box((x+w*.5*i,y-.057,z),.107,.117,h+.17,timber)
        box((x,y-.076,z+h*.5*i),w+.23,.18,.112,timber)
    for j in range(1,8 if fancy else 5):
        box((x+w*(j/(8 if fancy else 5)-.5),y-.06,z),.037 if j!=4 else .073,.056,h,joint)
    for b in [-.317,.317,0] if fancy else [0]:
        box((x,y-.071,z+b*h),w,.059,.047,joint)
    if fancy:
        for k in (-3,-1,1,3):
            for i in (-1,1):
                for j in (-1,1):rod((x+k*w/8,y-.1,z+.181*h*j),(x+(k+i)*w/8,y-.1,z),.024,joint,4)
def textile(x,y,z,w,h,c):
    def pt(u,v,off=0):
        return (x+w*(u-.5)+v*v*.037,y+.043*cos(u*15+v)-.071*sin(3*v)-off,z-v*(h+.054*cos(8*u)+.037*sin(16*u)))
    rows=[]
    for j in range(6):
        v=j/5
        rows.append([vertex(pt(u,v),c,.904+.126*sin(u*16+v),v*v*.67) for u in [i/12 for i in range(13)]])
    strips(rows,True)
    for v in (.86,.92):
        sweep([pt(i/12,v,.012) for i in range(13)],.009,flax if c!=flax else gold,4,v*v*.67)
def knot(o,w,c):
    x,y,z=o
    for i in [-1,1]:
        for j in [-1,1]:rod((x+i*w,y,z),(x,y,z+j*w),.018,c,4)
    bead(o,w*.33,c,n=6)
def linen(x,y,z,n,w=1):
    span=w*n*1.25
    rod((x-span*.5,y,z-.19),(x+span*.5,y,z-.19),.016,joint,4)
    for i in range(n):
        xx=x+(i-(n-1)*.5)*w*1.25
        c=[flax,'dec394',indigo,'7f9c8d',flax][i%5];h=roll(.70,1.41)*w
        textile(xx,y,z-.19,w,h,c)
        for k in (-.31,.31):box((xx+k*w,y-.02,z-.219),.045,.11,.17,split)
def bundle(x,y,z,h=2.55):
    for j in range(11):
        a=j*2.39;r=.20*(j/10)**.5
        low=V((x+r*cos(a),y+r*sin(a),z));high=low+V((-.15+r*cos(a)*.45,.18,h*roll(.75,1.12)))
        rod(low,high,.071,pick(('979344','d4b957','767e36','beab5e')),7)
        for i in (.28,.64,.91):
            p=low.lerp(high,i);rod(p,p+up*.034,.077,'dfc477',7)
    for i in (.17,.59):loop((x-.15*i,y+.18*i,z+h*i),.275+.094*i,.035,red if i<.2 else flax,14)
def worktop(x,y,z,w,d,height=.94):
    for a in (-1,1):
        for b in (-1,1):
            xx=x+a*(w*.5-.18);yy=y+b*(d*.5-.18)
            plank((xx,yy,z+height*.5),.143,.148,height,timber)
            box((xx,yy,z+height*.78),.187,.192,.09,joint)
        box((x,y+a*(d*.5-.18),z+height-.166),w-.16,.087,.17,timber)
    for j in range(4):plank((x,y+(j-1.5)*d*.25,z+height-.061),w+roll(-.066,.075),d*.25-.008,.121,pick(('87502d','a36a42','8c5535')),ch=.019)
def potrow(x,y,z,n,scale=.54):
    for i in range(n):jar(x+i*.57,y,z,scale*roll(.66,1.25),pick((jade,'694434','88644b','415e65','b79268')))
def scuff(x,y,z,n=14):
    for i in range(n):
        a=roll(0,tau);w=roll(.08,.294)
        b=V((x+roll(-1,1),y+roll(-.4,.4),z+roll(.002,.012)))
        u=V((cos(a)*w,sin(a)*w,0));d=u.cross(up)*.13
        face([vertex(v,pick(('deb368','f6dd8d','e6b475'))) for v in [b,b+u*.55+d+up*.012,b+u,b+u*.46-d]])
def frond(x,y,z,h):
    pts=[]
    for i in range(9):
        p=V((x+.12*sin(1.27*i),y-.05*sin(i),z-h*i/8))
        pts.append(p)
        spr=roll(.42,.93)
        spray(*p,spr,spr*.8,0,roll(-19,19),.18,.96,.25)
    sweep(pts,.026,timber,5)

def shop_frame(w,d,front,back):
    for i in (-1,1):
        for j,height in ((-1,front),(1,back)):
            x=i*(w/2-.22);y=j*(d/2-.26)
            plank((x,y,height/2),.21,.225,height,timber)
            plank((x,y,.198),.373,.356,.465,'64645a')
            for zz in (.42,height-.31,height-.22):box((x,y,zz),.254,.269,.054,joint)
            rod((x,y,height-.75),(x-i*.72,y,height-.106),.098,oak,5)
        plank((0,i*(d/2-.26),(back if i==1 else front)-.085),w+.32,.214,.18,joint)
    for k in range(18):
        plank(((k-8.5)*(w-.44)/18,d/2-.203,back*.486),(w-.44)/18-.008,.092,back*.958,pick(('493128','604035','513629')),ch=.014)
def grocery():
    batch('Town_Brocade')
    shop_frame(6,3.46,3.29,4.81)
    for x in (-2.735,2.735):
        rod((x,-1.785,3.29),(x,1.88,4.96),.108,joint,7)
        lamp(x,-1.71,3.24,1.01)
    def canvas(u,v,d=0):
        wave=.052*sin(12*pi*u+.31*v)
        return V(((u-.5)*6.65,1.97-3.44*min(v,1)-.044*max(0,v-1)-d,
                  5.05-1.61*min(1,v)-.214*sin(pi*min(1,v))-.13*sin(u*pi)+wave
                    -max(0,v-1)*(.278+.253*abs(sin(6*pi*u)))+d*.67))
    rows=[]
    for v in [k/9 for k in range(10)]+[1.5,2.]:
        rows.append([vertex(canvas(i/84,v),indigo if i%14 else '456384',.94+.073*sin(i*.47),max(0,v-1)*.64)for i in range(85)])
    strips(rows,True)
    for v in (.973,1.95):
        sweep([canvas(i/96,v,.024) for i in range(97)],.018,flax,4,max(0,v-1)*.64)
    for b in range(6):
        for j in range(3):
            sweep([canvas((b+k/10)/6,.958-(.132-j*.048)*sin(pi*k/10),.019)for k in range(11)],.014,flax,4)
    for x in (-2.11,-.86,.36,1.68):
        plank((x,1.13,1.73),.123,.52,3.33,oak)
    for z in (.91,1.72,2.59):
        plank((0,1.110,z),5.45,.62,.105,oak)
        potrow(-2.42,.998,z+.055,9,.556)
    worktop(-.22,-1.34,0,4.628,1.16,1.057)
    for j in range(15):plank((-2.33+j*.302,-1.78,.51),.301,.137,.916,pick((oak,timber,'926240')))
    for j in (0,1):
        x=-1.78+1.246*j;y=-1.435
        for i in (-1,1):
            box((x+i*.567,y,1.205),.092,.963,.264,split)
            box((x,y+i*.463,1.205),1.22,.084,.264,oak)
        for m in range(4):
            for k in range(3):
                p=(x-.385+m*.26+roll(-.027,.027),y-.254+k*.27+roll(-.035,.035),1.323+roll(-.03,.075))
                bead(p,.143,pick(('ec671d','f19719','ffb626') if j==0 else ('bebb53','9eaa50','ced070')),1,n=8)
                leaf(p,(p[0]+.115,p[1]+.014,p[2]+.17),.05,.06,jade)
    textile(.29,-1.998,1.066,.86,.729,indigo)
    jar(.38,-1.32,1.057,.48,'74968e')
    # Brass scale, hook, needles and suspended bronze dishes.
    x=1.43;y=-1.415
    rod((x,y,1.052),(x,y,2.42),.045,gold)
    vessel((x,y,1.057),[(0,.263),(.08,.22),(.15,.077)],'a96728')
    rod((x-.62,y,2.32),(x+.62,y,2.41),.032,'e0af50')
    wheel(x,y,2.355,.11,gold)
    for i in (-1,1):
        xx=x+i*.54;zz=1.68+i*.045
        vessel((xx,y,zz),[(0,.116),(.096,.249),(.12,.25),(.12,.231),(.044,.116)],'db9f46')
        for a in range(3):rod((xx,y,zz+.684),(xx+cos(a*2.094)*.23,y+sin(a*2.094)*.23,zz+.105),.012,flax,4)
    for x,y,h in ((-3.04,-1.45,.834),(-2.63,-2.05,.56),(2.39,-1.42,.83),(2.94,-1.86,1.02)):
        vessel((x,y,0),[(0,.314),(.22*h,.394),(.66*h,.37),(.871*h,.302),(.95*h,.202),(h,.312),(h,.282),(.89*h,.24)],'d3b486',10)
        bead((x,y,h*.929),.247,flax,.52,n=8)
        loop((x,y,h*.89),.288,.024,timber,12)
    basket(-2.061,-2.28,0,.344,.386,False)
    for i in range(3):loop((-2.061,-2.28,.37+i*.04),.286,.03,split)
    spray(-3.03,-.99,.594,1.33,1.21,2)
    plant(3.016,-.322,0,.94)
def smith():
    batch('Town_Forgemaster')
    shop_frame(6.31,3.29,3.11,3.11)
    # Two swept tile planes. Keep the eave clear of the anvil in the walk camera.
    for i in (-1,1):
        for k in range(6):
            def roof(t,y):return V((i*t*3.59,y,5.26-2.83*t+.82*t*t+.047*cos(y*1.69)))
            for j in range(12):
                y0=-1.58+j*.299
                a0=k/6;a1=(k+1)/6
                ps=[roof(a0,y0),roof(a1,y0),roof(a1,y0+.328),roof(a0,y0+.328)]
                c=pick(('404650','545760','42454a','414950'))
                face([vertex(p,c) for p in ps])
                rod(ps[0]+up*.045,ps[1]+up*.045,.081,'505362',7)
                rod(ps[1],ps[2],.049,'37333b',5)
        sweep([roof(t/8,-1.62)-up*.115 for t in range(9)],.152,timber,6)
        rod((i*3.534,-1.69,3.13),(i*3.534,2.09,3.13),.14,joint)
        rod((0,-1.42,3.14),(i*1.14,-1.42,4.277),.115,oak,5)
        for j in range(9):
            x=i*(.19+j*.348);h=1.97-.54*abs(x)
            box((x,-1.29,3.107+h*.5),.335,.095,h,pick((timber,'563a31','3d2d29')))
    rod((0,-1.65,5.31),(0,2.08,5.31),.135,'585157')
    rod((0,-1.56,3),(0,-1.56,5.14),.144,oak,6)
    rod((0,-1.8,3.98),(0,-1.585,3.98),.531,timber,16)
    wheel(0,-1.816,3.98,.431,gold,.032)
    for i in (-1,1):
        rod((i*.204,-1.836,3.753),(-i*.208,-1.836,4.17),.038,gold)
        rod((-i*.31,-1.842,4.069),(-i*.107,-1.842,4.278),.061,flax)
    lamp(-2.99,-1.53,3.09,.95)
    for j in range(15):
        h=.31+j*.372;r=1.094-.60*min(1,max(0,(j-4)/6))
        plank((1.90,.78,h),2*r,1.14,.37,pick(('59443c','654942','5a4641','44393a')))
    for z in (5.86,6.19):plank((1.9,.78,z),1.35,1.54,.176,soot)
    # Refractory bricks around an incandescent, recessed kiln.
    for i in range(12):
        theta=i*pi/11
        rod((1.13+.85*cos(theta),-1.31,1.272+.862*sin(theta)),(1.13+1.23*cos(theta),-1.31,1.272+1.244*sin(theta)),(.157,.19),pick(('835844','98623d','755045','916351')),5)
    for j in range(4):
        for i in (-1,1):
            plank((1.13+i*1.04,-.512,.18+.322*j),.456,1.58,.317,pick(('704838','8b5342','784739')))
    rod((1.13,-1.119,1.239),(1.13,.15,1.239),1.038,'302528',16)
    plank((1.13,-.91,.705),2.56,1.62,.68,'514549')
    plank((1.13,-1.09,1.024),2.79,1.73,.176,soot)
    # Irregular split firewood and coal across the kiln lip.
    for j in range(8):
        x=.351+j*.218
        rod((x,-1.868,1.192),(x+.394,-1.516,1.242),(.072,.099),pick(('3e2422','412421','78412a')),6)
    for j in range(15):
        x=roll(.46,1.82);h=roll(.227,.842)*(1.-.64*abs(x-1.1))
        sweep([(x,-1.474,1.101),(x+.08*cos(11*j),-1.54,1.172+h*.41),(x+.144*sin(5*j),-1.523,1.202+h)],(.15,.084,.007),pick(('ff8827','ff5316','ffd366')),6,glow=2.12)
        bead((x,roll(-1.932,-1.679),1.16),.13,pick(('582d22','54201e','d33f16')),.62,glow=1.16,n=6)
    for i in range(3):
        x=-2.29+i*.48
        rod((x,-1.24,3.06),(x,-1.24,2.31),.024,timber,5)
        wheel(x,-1.26,2.18,.127,iron,.037)
        rod((x,-1.26,2.058),(x,-1.30,1.37),.048,'888577',5)
        rod((x,-1.32,1.359),(x+.2,-1.27,1.749),.072,iron)
    x=-1.41;y=-1.969
    vessel((x,y,0),[(0,.49),(.66,.42),(.74,.466)],'754530',12)
    for k in range(2):loop((x,y,.123+k*.486),.48-k*.029,.034,iron,12)
    plank((x,y,.79),.86,.545,.12,soot)
    vessel((x,y,.82),[(0,.35),(.224,.166),(.48,.341)],iron,8)
    plank((x,y,1.36),1.076,.518,.235,'646270')
    rod((x+.49,y,1.349),(x+.948,y,1.426),(.179,.012),'918e86',7)
    rod((x-.47,y-.13,1.496),(x+.17,y-.033,1.531),.046,split)
    rod((x+.17,y-.192,1.551),(x+.17,y+.179,1.559),.123,'534a4b',6)
    worktop(-1.37,.21,0,2.459,.78,.931)
    for i in range(6):
        rod((-2.29,.13,1.01+i*.082),(-.84,.13,1.01+i*.082),.046,'766c64',6)
    for i in range(10):
        y=.03+.052*i
        rod((-.932,y,1.77),(-2.472,y,1.185+i*.129),.13,red if i%2 else terra)
    jar(2.791,-1.882,0,.736,'545a53')
    for i in range(6):rod((2.796,-1.812,.56),(2.85+roll(-.34,.34),-1.88,roll(1.24,1.985)),.033,iron,5)
def bazaar():
    with frame(-33.797,53.805,4.734,5):grocery()
    with frame(-25,54.197,4.734,5):smith()
    batch('Town_Balcony')
    with frame(-32.32,56.98,9.95,5):
        for x in (-3.778,3.78):
            lamp(x,-.189,2.395,1.23)
            lamp(x,-1.142,-1.236,1.22)
        for x in (-3.038,2.875):
            plank((x,-.235,.513),1.791,.52,.451,timber)
            for j in (-.17,.17):box((x,-.496,.516+j),1.866,.079,.064,split)
            for k in range(3):spray(x+(k-1)*.53,-.35,.883,1.049,.805,2,k*13,.31,1.16)
            frond(x+.177,-.58,.65,.864)
        linen(0,-.028,2.304,5,1.04)
        for x in (-3.216,-1.081,1.086,3.169):sash(x,2.19,1.274,1.9,2.334,'835434',.39)
    frond(-22.81,57.97,13.006,3.42)
    frond(-23.56,57.799,13.16,1.61)
    frond(-37.34,56.18,8.74,3.909)
    for j in range(5):tuft(-47.71+j*.528,46.986-.152*abs(j-3),4.68,1.07,2 if j%2 else 3)
    for x,y in [(-38.257,53.04),(-29.612,54.41),(-21.543,54.74),(-37.041,48.8),(-18.324,51.382),(-46.76,50.8)]:
        tuft(x,y,4.667,1.322,2)
    with frame(-44.2,51.8,4.58,9):
        frond(-2.749,-1.72,3.174,1.43)
        tuft(-2.958,-2.194,.135,1.19)
        tuft(3.034,-2.03,.14,1.198)
        for j in range(12):
            a=roll(0,tau)
            bead((.752+.38*sin(a),-2.651+.154*cos(a),.17),roll(.03,.123),'554131',.044,n=7)

def benchwork(x,y,z,w=2.57):
    worktop(x,y,z,w,1.096,.93)
    for j in range(14):
        py=y-.411+j*.037
        rod((x-w*.153,py,z+.956),(x+w*.446+roll(-.14,.08),py,z+.968),.019,pick(('ebcb87','ce9646','bcab59')),5)
    for k in range(13):
        a=roll(0,6);sx=x+roll(-w*.401,-w*.183);sy=y+roll(-.35,.18)
        sweep([(sx+.133*cos(a+j*.55),sy+.13*sin(a+j*.55),z+1.079+.105*sin(j*.88))for j in range(14)],.013,pick((flax,'ecc474')),4)
    jar(x+.294,y+.241,z+.936,.434,'477e76')
    for j in range(4):rod((x+.31,y+.243,z+1.227),(x+.31+roll(-.124,.147),y+.22,z+roll(1.481,1.743)),.017,gold,5)
    textile(x-.457,y-.562,z+.926,.553,.518,indigo)
    plank((x-.457,y-.285,z+.94),.552,.579,.015,indigo)
    basket(x-.858,y,z,.323,.397,False)
    scuff(x,y-.838,z+.013,24)
def drying(x,y,z,w):
    for i in (-1,1):
        xx=x+i*w*.5
        for j in (-1,1):
            rod((xx,y+j*.681,z),(xx,y-j*.084,z+2.972),.068,split)
            rod((xx-.081,y,z+2.768),(xx+.081,y,z+2.768),.138,timber)
        rod((xx,y-.582,z+.422),(xx,y+.582,z+.422),.053,oak)
    blind(x,y-.197,z+2.734,w*.95,2.057)
    for i in range(6):
        line=V((x-w*.538,y-.52+.097*(i%3),z+.089+.176*(i//3)))
        rod(line,line+V((w,0,0)),.079,pick(('637a3d','919a44','9baf58')),7)
def workshop():
    batch('Town_BambooHouse')
    with frame(-80.51,8.09,0,17):
        benchwork(-.927,-1.14,.088,3.25)
        worktop(-2.381,-2.07,.097,.92,.596,.512)
        for i in range(4):
            x=-2.93+i*1.885
            sash(x,.782,2.126,1.707,1.979,'dea456',.72)
            plank((x,.802,.63),1.872,.24,1.206,timber)
        for j in range(8):
            textile(-3.469+j*.929,-.181,4.007,.96,.632,indigo if j%3 else '273f61')
        rod((-4.141,-.177,4.011),(3.756,-.177,4.011),.074,timber)
        for k in (-3.832,3.465):
            lamp(k,-.025,3.942,1.123)
        jar(2.4,-.756,.099,.826,jade)
        for j in range(8):rod((2.4,-.756,.854),(2.41+roll(-.235,.264),-.75+roll(-.196,.196),roll(1.32,1.891)),.028,split,5)
        frond(-6.26,.94,5.025,3.076)
        tuft(3.923,-.142,.056,.88)
        for j in range(5):
            tuft(-5.936-j*.674,.323+sin(j*1.46)*.573,.042,roll(.99,1.743),j%2+2)
        for x in (-6.19,7.96):lamp(x,.733,4.982,1.23)
def camphor(x,y,z,size,blossom=False,twig=True):
    s=size*.205
    hue=1 if blossom else 0
    t=roll(-.39,.39)
    co=lambda a,b,c:V((x+s*(a+t*c*.33),y+s*b,z+s*c))
    if twig:
        c=pick(('593827','644027','4b3431'))
        sweep([co(.031,0,-.31),co(.018,0,.35),co(-.122,.097,1.23),co(.18,.12,2.058),co(-.021,.12,2.72),co(-.39,.14,3.505)],[.36*s,.265*s,.202*s,.166*s,.113*s,.041*s],c,7)
        for j in range(4):
            a=tau*j/4+.37
            sweep([co(-.04,0,.756),co(.243*cos(a),.243*sin(a),.174),co(.747*cos(a),.747*sin(a),-.042)],(.166*s,.139*s,.026*s),c,5)
    for j in range(5 if twig else 3):
        a=j*2.4+t*4;d=roll(1.11,1.89) if j!=0 else 0
        h=roll(2.35,3.49) if j!=0 else 4.004
        u=cos(a)*d;v=sin(a)*d
        end=co(u,v,h);elbow=co(u*.71+.12,v*.707+.08,h*.74)
        if twig:
            sweep([co(.12,.108,1.918),elbow,co(u,v,h-.031)],(.122*s,.092*s,.031*s),c,5)
            rod(elbow,co(u+.595,v+.161,h-.143),(.065*s,.018*s),c,5)
        width=s*roll(1.89,2.87)
        spray(*end,width,width*roll(.717,.936),hue,roll(-31,32),roll(.21,.71),roll(.818,1.12),.88)
        if twig:
            spray(*co(u+.289,v+.112,h-.113),width*.98,width*.823,hue,roll(48,119),.51,.93,.69)
            spray(*co(u-.171,v-.075,h+.248),width*.86,width*.65,hue,roll(-56,46),.86,1.26,.94)
    if twig:
        for j in range(8):
            a=roll(0,tau);d=roll(.36,1.49)*s
            start=V((x+d*cos(a),y+d*sin(a),z+.041))
            vec=V((cos(a+.67),sin(a+.67),.026))
            side=vec.cross(up)*.046
            face([vertex(p,pick(('e88d5e','ebc25e','948735') if not blossom else ('ffd7bd','f5a495')))for p in [start,start+.09*vec+side+up*.024,start+.193*vec,start+.09*vec-side]])
def court():
    batch('Town_Yard')
    z=2.417
    camphor(-44.07,1.939,z,5.26)
    tuft(-43.266,1.737,z,1.653)
    for x in (-57.242,-52.419):
        rod((x,1.137,z),(x,1.137,z+2.79),.079,timber)
        box((x,1.137,z+.151),.287,.287,.349,ash)
    linen(-54.829,1.137,z+2.66,4,.964)
    basket(-56.047,1.22,z,.479,.68,False)
    textile(-56.126,.746,z+.664,.537,.436,jade)
    # Low blue-glazed pet dish with rice next to the threshold.
    for i in range(2):
        x=-45.14+i*.729
        vessel((x,-.929,z),[(0,.284),(.18,.364),(.217,.352),(.21,.292),(.061,.238)],indigo if i else terra,12)
        loop((x,-.929,z+.209),.331,.023,flax,14)
        bead((x,-.929,z+.153),.257,'e8bf72' if i else '74a4a4',.19,n=8)
    for x in (-59,-54,-46,-43.54):
        tuft(x,-2.993,1.09,1.169)
    for x in (-58.627,-56.181,-45.587,-43.93):
        plant(x,3.116,z,1.09,pick((jade,terra,ash)))
    frond(-58.222,-2.752,3.615,1.664)
    frond(-44.202,-2.743,3.619,1.913)
    for i in range(5):
        x=-60.88+.106*sin(i)
        tuft(x,4+1.37*i,2.41,1.33,3)
def stairwall(x,y,z,d,h,side):
    for j in (-1,1):
        for k in range(3):
            yy=y+j*d*(.155+.286*k)
            zz=z+h*(1.048-.117*k)
            # Return the plaster to the gable and carry the outer pier down to the plinth.
            dh=zz-z
            box((x,yy,z+dh*.5-.107),.261,d*.311,dh+.138,lime)
            box((x-side*.298,yy,z+dh*.251),.49,d*.302,dh*.559,'e6ddcc')
            box((x,yy,z+.162),.328,d*.311,.394,'756955')
            box((x,yy,zz-.015),.318,d*.334,.107,timber)
            box((x,yy,zz+.079),.372,d*.342,.122,slate)
            rod((x,yy-j*d*.17,zz+.176),(x,yy+j*d*.17,zz+.183),.081,'5d5b56',5)
            rod((x,yy+j*d*.16,zz+.168),(x,yy+j*(d*.16+.164),zz+.337),(.089,.057),slate,6)
def rock(x,y,z,r):
    rows=[];c=pick(('656961','515b57','7b7b69','727a70'))
    t=roll(0,2)
    for dz,f,k in ((-.51,1,.58),(.21,.93,.772),(.54,.72,1.0),(.65,.424,1.078)):
        rows.append([vertex((x+cos(a+t)*r*f,y+sin(a+t)*r*f*.805,z+r*dz+roll(-.076,.075)*r),c,k) for a in (j*tau/7 for j in range(7))])
    strips(rows,False,True);face(rows[-1])
def frontage(x,y):
    if -5.5<x<20.8 and 64.3<y<83.3: return True
    if -1.8<x<14.7 and 3.38<y<44: return True
    if -34<y<=3.38 and x>max(-35,y*1.56-2.9) and x<y*1.27+12: return True
    return -16.3<x<-8.3 and 35.1<y<41.618

def garden():
    for i,(x,y,z,h,style) in enumerate(sites['tree']):
        if frontage(x,y) and not (x==6 and y==63.7):continue
        batch('Town_Orchard_%d_%d'%(x//26,y//27))
        if x==6 and y==63.7:h=3.16
        camphor(x,y,z,min(7.91,h), (i%9==3 or (x>-19 and y>51 and y<65 and x<-10) or i==0 or i==2))
        if i%2==0:tuft(x-.36,y-.185,z,1.337,2 if i%4 else 3)
    # Use the original sequence of random draws outside the back lane.
    import HewanBackLane as laneArt
    understory=iter(laneArt.SHADE)
    for i,(x,y,z,h) in enumerate(sites['hedge']):
        if frontage(x,y):continue
        lane=-56<x<-41 and 14<y<23 and z>.9
        if lane:
            x,y=next(understory)
            z=laneArt.relief(x,y)
        batch('Town_Gardens_%d_%d'%(x//36,y//36))
        for j in range(2):
            tuft(x+.56*(j-.56),y+roll(-.336,.232),z,max(.93,h*roll(.76,1.58)),0 if lane else (2 if i%4==0 and not j else 3))
        if i%3:
            spray(x,y,z+h*.336,h*1.727,h*1.097,0,roll(-24,24),.49,.893)
    for i,(x,y,z) in enumerate(sites['edges']):
        if -81<x<-73 and 3<y<6.14 or -36<x<-20 and 43<y<50:continue
        if -84<x<-74 and 1.5<y<6.14:
            x-=2.58;y-=2.64;z=.009
        if frontage(x,y):continue
        batch('Town_Gardens_%d_%d'%(x//36,y//36))
        tuft(x,y,z,roll(.41,1.43),pick((2,2,3)))
        if i%4==0:rock(x+.11,y+.21,z-.073,roll(.26,.71))
    crown=iter(laneArt.BOUGHS)
    for i,(x,y,z) in enumerate(sites['knoll']):
        if frontage(x,y):continue
        batch('Town_Hills_%d_%d'%(x//30,y//32))
        h=roll(2.568,6.646)
        if -14<x<17 and 39<y<57:continue
        if -2<x<20 and 57<=y<69:h*=.64
        if -105<x<-66 and 16<y<66:
            tuft(x,y,z,roll(.672,1.626),3 if i%5 else 2)
            continue
        # Soft atmospheric planes behind the playable boundary, real trunks in the middleground.
        c=pick(('839c80','638474','81a076','527669','426e54'))
        lane = -54 < x < -41 and 14 < y < 26.5
        if lane:
            x,y,h=next(crown)
            z=laneArt.relief(x,y)
        if i%3==1:
            rock(x,y,z-.498,roll(.938,2.724)*(.32 if lane else 1))
        for j in range(3):
            if lane:
                u=x+roll(-.35,.35)
                v=y+roll(-.19,.19)
                f=h*roll(.873,1.104)
                spray(u,v,z+f*(.275+.071*j),f*1.09,f*.86,0,
                      roll(-27,22)+(0,55,-43)[j],.27+j*.195,roll(.67,1.)+.041*j,.41)
            else:
                u=x+roll(-1.684,1.684);v=y+roll(-1.582,1.582);f=h*roll(.783,1.318)
                spray(u,v,z+f*.196,f*1.247,f*.854,0,roll(-27,26),.29,roll(.624,1.016),.454)
        if 46<y<76 and -70<x<28 and i%3==0:
            camphor(x,y,z,h,i%11==0)
    for j,(x,y,z,d) in enumerate(sites['bank']):
        if d>0 and -33<=y<=42:continue
        if -12<x<.1 and 49<=y<57:
            batch("Town_Quay_Reeds")
            for k in range(3):
                rock(x-d*.093,y+.378*k,-1.177,roll(.527,.99))
                if (j+k)%3==0:tuft(x+.181*d,y+.437*k,-.809,1.239,3)
            continue
        batch('Town_Quay_%d'%(y//24))
        if j%4:
            rock(x-.141*d,y,max(-1.479,z-.46),roll(.419,1.15))
        for k in range(2):
            tuft(x+d*roll(.042,.402),y+roll(-.527,.667),max(-1.496,z-.108),roll(.689,1.361),2 if j%7==4 else 3)
        if j%3:
            for n in range(8):
                p=V((x-d*.513+roll(-.156,.147),y+roll(-.431,.369),-1.483))
                rod(p,p+V((roll(-.29,.29),roll(-.19,.21),roll(.519,1.13))),(.023,.002),pick(('949750','527450','bdab59')),4,wind=(0,.88))

def roofline(x,y,z,w,d):
    for k in (-1,1):
        rod((x-w*.559,y+k*d*.572,z-.036),(x+w*.559,y+k*d*.572,z-.036),.124,joint)
        for j in range(12):
            a=x+w*(j-6)*.094;b=a+w*.095
            def p(u,t):return (u,y+k*t*d*.578,z+h*(1-t)**1.431+.225*(abs(u-x)/w*1.75)**4)
            h=.286*d
            for f,g in ((0,.5),(.5,1)):
                face([vertex(v,pick((slate,'3e4851','373f49','474949')))for v in [p(a,f),p(b,f),p(b,g),p(a,g)]])
                rod(p(a,f),p(a,g),.093,'535555',5)
    rod((x-w*.564,y,z+.286*d+.076),(x+w*.564,y,z+.286*d+.076),.127,'645c50')
def villagegate():
    batch('Town_FirstLight')
    for x,y,z,h,b in [(2.8,62.242,2.245,3.49,False),(18.841,53.62,.216,6.712,True),
                      (21.153,60.22,.88,6.913,False),(-3.4,64.44,-.55,5.61,True),(-9.99,48.48,2.225,5.21,False),
                      (-85.945,7.469,.026,6.632,True),(-71.74,15.8,0,6.22,False),
                      (-38.2,46.62,4.61,4.282,True),(-17.654,53.125,4.61,5.62,True)]:
        camphor(x,y,z,h,b)
    with frame(7.802,59.102,2.234,-62):
        for i in (-1,1):
            for j in range(3):
                x=i*(2.507+j*.904)
                for k in range(4):
                    plank((x,.043,.152+k*.303),.923,.685,.314,ash if k==0 else lime)
                for k in range(4):rod((x+.24*k-.355,-.411,1.247),(x+.24*k-.355,.373,1.283),.128,slate,7)
                if j==2:box((x,.037,.802),.441,.862,1.66,lime)
                tuft(x,-.446,0,1.08 if i>0 else 1.44,j%2+2)
            rod((i*1.309,0,3.247),(i*2.02,0,2.569),.096,timber)
            box((i*2.171,-.278,1.821),.256,.14,2.129,'88362c')
            for j in range(4):knot((i*2.171,-.372,1.164+j*.391),.098,gold)
    with frame(-5.65,53.1,2.233,-59.44):
        for i in (-1,1):
            for j in (-1,1):
                x=i*1.747;y=j*5.311
                plank((x,y,.886),.206,.204,1.814,timber)
                rod((x-.305,y,1.786),(x+.321,y,1.786),.059,oak)
                lamp(x+i*.233,y,1.747,.694)
def shelf(x,y,z,w=3.35):
    for side in (-1,1):
        for d in (-.324,.324):plank((x+side*w*.489,y+d,z+1.287),.105,.132,2.63,timber)
    box((x,y+.339,z+1.33),w,.065,2.433,joint)
    for j in range(4):
        zz=z+.167+j*.794
        plank((x,y,zz),w+.077,.83,.117,oak)
        if j==1:
            potrow(x-w*.388,y-.055,zz+.065,int(w/.614),.511)
        elif j==2:
            for k in range(3):
                for l in range(2):
                    rod((x-w*.447,y-.214+.32*l,zz+.137+k*.187),(x+w*.037,y-.214+.32*l,zz+.137+k*.187),.098,pick((flax,sand,'ce9642')),9)
            jar(x+.852,y,zz+.069,.539,jade)
        elif j==0:
            for a in range(3):
                box((x+(a-1)*w*.309,y-.034,zz+.341),w*.287,.725,.553,'916043')
                bead((x+(a-1)*w*.309,y-.457,zz+.353),.053,gold,n=6)
        else:potrow(x-w*.341,y,zz+.058,3,.412)
    textile(x-.684,y-.464,z+2.569,.759,.54,indigo)
def distant():
    # Layer low-contrast brush strokes over the six measured mountain silhouettes.
    for j,(x,y,z) in enumerate(sites['ridge']):
        batch('Town_Ridge_%d'%(x//32))
        h=roll(1.863,4.138)
        spray(x,y,z+.112*h,1.322*h,h,0,roll(-36,33),.488,roll(.579,.827),.266)
    batch('Town_NorthRoof')
    # A dark horseshoe of stepped parapets above the merchant and the market passage.
    stairwall(-21.854,61.196,4.598,5.294,9.142,1)
    stairwall(-36.789,61.029,4.648,4.821,9.526,-1)
    # Group fieldstones and pink saxifrage at the two ends of the market steps.
    for x,y in [(-30.36,43.94),(-18.84,48.916),(-37.76,46.314),(-47.372,47.906)]:
        for i in range(3):
            a=x+roll(-.378,.378);b=y+roll(-.202,.165)
            rock(a,b,4.603,roll(.234,.533))
            tuft(a,b+.076,4.747,roll(.814,1.419),2)

def grove():
    # Dry leaves gather at the foot of each living culm. Stalks are harvested separately.
    for j,(x,y,z) in enumerate(sites["roots"]):
        batch("Town_Glen_%d_%d"%(x//30,y//29))
        is_cut=any(abs(x-a)<.9 and abs(y-b)<.9 for a,b in sites['cutSites'])
        if j%4==0:
            size=roll(.23,.77)
            rock(x+(.982 if is_cut else .413),y+(.818 if is_cut else .251),z-.08,min(.36,size) if is_cut else size)
        for k in range(1 if j%5 else 3):
            dx,dy=roll(-.614,.674),roll(-.547,.531)
            tuft(x+dx+(1.58 if is_cut else 0),y+dy,z,roll(.51,1.43)*(.77 if is_cut else 1),2 if not (j+k)%7 else 3)
        for k in range(9):
            a=roll(0,tau)
            center=V((x+roll(-1.12,1.119),y+roll(-1.181,.87),z+.071))
            l=roll(.086,.207)*V((cos(a),sin(a),0));d=V((-l.y,l.x,0))*.233
            c=pick(('c79445','95863c','9b9c54','d5b962','716b37'))
            face([vertex(v,c,g) for v,g in [(center+l,.91),(center+d,1.18),(center-l,.73),(center-d+up*.034,.886)]])
    batch("Town_SpottedGarden")
    # Face the last 4.4 m west / 2.5 m north stretch of lane. Both posts straddle its edges.
    with frame(-62.8,43.9,0,math.degrees(math.atan2(4.4,2.5))):
        for i in (-1,1):
            x=i*1.465
            rod((x,0,-.046),(x,0,2.69),.108,timber,8)
            rod((x,0,1.503),(x,0,1.721),.127,split,8)
        roofline(0,-.048,2.49,3.73,1.174)
        for i in (2.09,2.344):
            box((0,-.135,i),3.36,.241,.126,joint)
        for i in (-1,1):box((i*1.59,-.132,2.217),.116,.223,.34,oak)
    for j in range(13):
        x=-75.31+j*.879
        tuft(x,41.547+roll(-.48,.22),0,roll(.65,1.438),3 if j%4 else 2)
        if j in (0,3,8,10):rock(x-.168,41.376,-.093,roll(.377,.834))
    for j in range(16):
        y=42.311+j*.776
        tuft(-75.136+roll(-.24,.441),y,0,roll(1.07,2.29),3)
        if y>45.4:tuft(-63.863+roll(-.42,.354),y,0,roll(.816,1.579),3 if j%3 else 2)
    for x,y,f in [(-73.73,42.503,.491),(-72.691,42.408,.374),(-64.66,42.655,.401)]:
        basket(x,y,.028,f,f*1.165)
    for j in range(2):
        bundle(-75.03+.821*j,42.711,.043,1.988-j*.493)
    # Stepped stone lip, two bamboo poles for resting cut culms.
    for j in range(7):
        rock(-75.39+j*.645,52.188+roll(-.317,.31),-.112,roll(.673,1.449))
    for j in (-1,1):
        rod((-72.157+j,52,.014),(-72.157+j,52,1.18),.074,joint)
    for j in range(5):
        rod((-73.98+roll(-.23,.221),51.871,.33+j*.166),(-70.415+roll(-.127,.186),51.851,.33+j*.166),.077,pick(('9e9151','8fa451','687d42')))
    # Foothills behind the village wall above the market.
    for j in range(33):
        x=-67.8+j*1.303
        camphor(x,64.197+roll(1.614,5.19),-.412,roll(5.796,9.93),j in (3,14,15,28))

def toolshelf(x,y,z):
    worktop(x,y,z,3.96,.977,1.014)
    basket(x+1.457,y,z+.093,.376,.529)
    basket(x+.462,y,z+.093,.434,.687,False)
    with frame(x,y,z,0):
        for j in range(6):
            a=-1.489+j*.481
            rod((a,.127,1.385),(a,.127,2.231),.073,oak,7)
            rod((a,.127,2.217),(a,.127,2.284),.088,split,7)
            if j in (0,2,4):
                box((a,.117,1.426),.371,.25,.208,iron)
                box((a-.186,.117,1.426),.057,.256,.213,'8f8d83')
            else:
                box((a-.058,.127,1.601),.186,.088,.708,iron)
                box((a-.149,.127,1.594),.033,.101,.69,'b2ad9f')
        for q in (-1,1):
            rod((q*1.729,.138,.957),(q*1.729,.138,2.288),.073,joint,6)
            rod((q*1.729,.143,2.084),(q*1.729,-.244,1.067),.053,oak,6)
        for h in (1.974,1.822):
            rod((-1.881,.024,h),(1.888,.024,h),.059,timber)
        textile(1.125,-.497,1.042,.832,.537,'486870')
        box((1.125,-.281,1.065),.837,.474,.033,'486870')
        for j in range(4):
            rod((-1.79,-.19-.071*j,1.098),(.08-.067*j,-.19-.071*j,1.098),.036,split,5)
        for j in range(4):plank((-1,.05,.176+j*.129),1.368,.82,.111,pick((timber,split,sand)))

def veranda():
    batch('Town_CourtPorch')
    # Carved vents above the west window, pointed brick sill and little potted chrysanthemums.
    x=-56.495
    y=3.257
    z=6.971
    rod((x,y+.153,z),(x,y-.062,z),.504,'675541',16)
    wheel(x,y-.116,z,.506,'b5ab8d',.051)
    wheel(x,y-.144,z,.447,'796453',.041)
    for j in range(4):
        a=j*.5*pi
        wheel(x+.191*cos(a),y-.124,z+.191*sin(a),.188,'d5c29a',.027)
    rod((x,y-.102,z),(x,y-.162,z),.106,timber,9)
    for i in (-1,1):
        box((x+1.817*i,3.35,4.346),.159,.224,3.562,oak)
        box((x+1.817*i,3.297,2.677),.281,.302,.558,ash)
        rod((x+1.791*i,3.34,5.553),(x+i*1.226,3.34,6.082),.086,joint,5)
    box((x,3.331,6.104),3.866,.266,.136,timber)
    plank((x,3.111,3.383),1.994,.523,.312,timber)
    box((x,2.831,3.516),2.045,.085,.076,split)
    for j in (-1,0,1):
        spray(x+j*.609,3.033,3.7,.931,.719,2,j*14,.617,1)
        if j!=0:rod((x+j*.71,2.981,3.297),(x+j*.71,3.365,2.748),.064,joint,6)
    frond(-58.312,3.21,5.871,1.512)
    # Keep the stone path clear between the central gate and front door.
    for j in range(14):
        theta=roll(-2.15,2.46)
        a=-44.489+cos(theta)*1.397;b=2.181+sin(theta)*1.238
        rock(a,b,2.432,roll(.175,.39))
        if j%3==0:tuft(a,b,2.425,roll(.81,1.192),3)
    for j in range(4):
        tuft(-58.99+.482*j,-1.233,2.416,roll(.758,1.144),3 if j%3 else 2)

def sundust():
    batch('Workshop_Dust')
    for j in range(171):
        x=pick((-12.6,-7.54,-2.48,2.58,7.64,12.7))+roll(-1.317,1.187)
        y=roll(4.218,9.234)
        z=roll(.336,3.206)
        p=V((x,y,z))
        d=roll(.009,.026)
        face([vertex(p+v*d,'f5d9a1',1,0,4+j*.073) for v in [up,V((-1,0,-.7)),V((1,0,-.48))]])

def interior():
    batch('Workshop_EastLight')
    # Aged floorboards are below work mats, all supports keep their original elevations.
    box((0,0,.024),29.621,19.623,.025,'543525')
    for i in range(39):
        y=-9.56+i*.504
        a=-14.808
        while a<14.79:
            b=min(a+roll(3.84,6.919),14.81)
            if b-a<.13:break
            box(((a+b)/2,y,.043),b-a-.007,.499,.022,pick(('92633f','885a3e','7c553b','83593f','895f46')))
            a=b
    for j in range(6):
        x=-12.60+j*5.06
        sash(x,9.51,2.33,2.26,1.30,'edb253',.726)
        blind(x,9.324,3.145,2.53,.491 if j in (1,4) else .856)
        rod((x+1.941,9.49,3.428),(x+1.941,8.464,3.428),.068,oak)
        if j not in (1,4):lamp(x+1.941,8.547,3.423,.948)
        for i in (-1,1):box((x+i*1.24,9.444,1.804),.117,.124,2.964,oak)
    shelf(-5.011,8.84,.056)
    toolshelf(5.14,8.737,.056)
    bundle(-8.477,8.765,.051,2.892)
    bundle(-9.296,8.996,.054,2.229)
    basket(-7.558,8.684,.056,.465,.651)
    plant(-13.939,8.746,.06,1.329)
    with frame(-14.06,1.1,.058,90):shelf(0,0,0,3.891)
    with frame(-14.02,-5.003,.056,90):drying(0,0,0,2.246)
    with frame(14.02,-2.67,.054,-90):shelf(0,0,0,3.824)
    drying(8.223,-7.07,.077,2.809)
    for x,y in [(-12.72,-7.87),(-3.34,8.947),(13.885,-7.97),(13.73,8.375)]:
        bundle(x,y,.059,2.265)
        basket(x-.607,y-.22,.06,.369,.563)
    scuff(-.94,5.515,.078,25)
    scuff(-10.232,-2.115,.08,17)
    # Half-finished linen and tension weights on the playable loom.
    with frame(-10.356,-3.32,.059,90):
        for j in range(28):
            x=-1.812+j*.133
            rod((x,0,2.19),(x,-.156,.753),.011,flax,4)
            rod((x,-.156,.804),(x,-.142,.603),.036,split,5)
        for j in range(14):
            box((0,-.085,1.726+j*.029),3.711,.036,.024,sand)
    for j in range(4):
        jar(-.873+j*.408,-3.14,.957,.245,('452328','973325','573022','293239')[j])
    for j in range(3):box((4.371,-5.78,1.2+.279*j),2.105,.059,.215,('d7a45d','a66a34','b88853')[j])
    batch('Home_Embers')
    for x,y,z in [(-5.17,6.548,2.32),(5.10,6.548,2.32),(0,14.54,2.38),(-4.21,-7.481,2.312)]:
        sash(x,y,z,2.433 if y>0 else 1.67,1.306,'edba72',.647)
        blind(x,y-.136,z+.795,2.511 if y>0 else 1.89,.452)
        lamp(x+1.615,y-.255,3.276,1.177)
    for x in (-7.509,7.49):
        plant(x,5.89,.11,1.664)
        bundle(x+.674,5.861,.11,2.3)
    shelf(-5.368,5.899,.081)
    worktop(4.273,5.821,.082,2.653,.887,.931)
    textile(4.339,5.352,1.076,1.252,.587,'955143')
    plank((4.339,5.817,1.032),1.252,.916,.058,'955143')
    for i in range(2):
        jar(4.035+.342*i,5.774,1.059,(.327,.47,.242)[i],(jade,clay,'f2cd7b')[i])
    basket(5.159,5.886,1.032,.293,.443,False)
    jar(3.766,5.819,.064,.666,terra)
    with frame(-8.119,-1.696,.084,90):shelf(0,0,0,3.84)
    with frame(-5.939,-14.026,.076,90):shelf(0,0,0,3.934)
    with frame(8.107,.913,.076,-90):worktop(0,0,0,3.49,.858,.968);potrow(-1.218,0,.972,5,.46)
    textile(0,-1.347,.878,.653,.55,indigo)
    plank((0,-.69,.879),.664,1.352,.027,indigo)
    # Keep the mandarin basket and its contents on the floor in front of the cabinet.
    basket(2.035,12.564,.085,.37,.53,False)
    for j in range(5):
        a=tau*j/5
        bead((2.035+.205*cos(a),12.564+.205*sin(a),.569),.133,'eda138',n=8)
    bead((2.035,12.564,.704),.147,'db8027',n=8)
    textile(-2.056,-13.191,.727,1.994,.391,'557378')
    plant(-3.807,-16.286,.075,1.203)
def export():
    # Expose the running entry point to the modelling modules without resetting Blender.
    sys.modules['HewanScenery']=sys.modules[__name__]
    import HewanHouses as houses
    bazaar();workshop();court()
    rng.seed(7583)
    houses.entrance();houses.quay();houses.streets()
    rng.seed(8852)
    villagegate();garden();grove();distant();veranda()
    rng.seed(1252)
    interior();sundust()
    import HewanRooms
    HewanRooms.furnish()
    import HewanUnderstory
    HewanUnderstory.paint()
    import HewanBackLane
    HewanBackLane.paint()
    mat=bpy.data.materials.new('Mineral')
    mat.use_nodes=True
    n=mat.node_tree.nodes
    paint=n.new('ShaderNodeVertexColor');paint.layer_name='Pigment'
    mat.node_tree.links.new(paint.outputs[0],n.get('Principled BSDF').inputs['Base Color'])
    for ob in objects:
        if ob.polys: ob.finish(mat)
    bpy.ops.export_scene.fbx(filepath=str(out/'HewanScenery.fbx'),object_types={'MESH'},axis_forward='-Z',
        axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,
        mesh_smooth_type='OFF',colors_type='SRGB',path_mode='STRIP',bake_anim=False,add_leaf_bones=False)
    if '--source' in args:
        leaves=bpy.data.materials.new('Painted sprays')
        leaves.use_nodes=True
        tree=leaves.node_tree
        image=tree.nodes.new('ShaderNodeTexImage')
        image.image=bpy.data.images.load(str(project/'Assets/Resources/Rendering/HuiOrchard.png'))
        image.image.pack()
        for channel,slot in [('Color','Base Color'),('Alpha','Alpha')]:
            tree.links.new(image.outputs[channel],tree.nodes.get('Principled BSDF').inputs[slot])
        for p in list(bpy.context.scene.objects):
            if p.name.endswith('_Leaves'):p.data.materials[0]=leaves
            if not p.name.startswith('Town_'):p.location.x+=220 if p.name.startswith('Home_') else 370
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'HewanScenery.blend'))
if __name__=='__main__':export()
