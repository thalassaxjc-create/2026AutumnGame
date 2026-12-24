"""Hand-set slope above the family's back lane. World metres (east, north, height).
The two mature tree trunks, landing and alley are fixed WorldScene landmarks.
"""
from math import cos, sin, tau, hypot, exp
from RiverTrades import V, up, vertex, face, strips, sweep, rng, pick, roll
from HewanScenery import batch, spray

# Surveyed contours at the paving. The top left edge follows the diagonal
# terrace above the grove. The hollows leave the worn route to the steps.
BANK = (
    (-56.54,21.18,21.36),(-56.05,20.69,21.78),(-55.30,20.13,22.42),
    (-54.27,20.32,23.20),(-53.33,19.92,23.95),(-52.48,19.86,24.87),
    (-51.68,20.08,25.76),(-50.69,19.76,26.72),(-49.76,19.64,27.01),
    (-48.76,19.39,26.84),(-47.82,19.12,26.87),(-47.20,19.24,26.30),
    (-46.88,19.32,25.27),(-46.26,19.50,24.87),(-45.67,19.49,24.41),
    (-44.73,19.95,23.92),(-44.13,20.72,23.44),(-43.89,21.45,22.67),
    (-43.73,21.93,22.18))
# Low growth collects in drifts under the cherry and along the east bank.
# Several heights and slants make interlocking, uneven crowns.
BOUGHS = (
    (-54.05,21.62,1.32),(-53.28,22.02,1.71),(-52.16,22.41,2.28),
    (-51.28,22.78,2.83),(-50.35,22.75,2.02),(-52.25,21.72,1.43),
    (-51.32,21.63,1.84),(-50.09,21.67,1.40),(-50.69,24.12,2.40),
    (-49.35,24.66,1.94),(-48.16,24.24,1.10),(-47.28,23.42,1.38),
    (-46.68,22.97,1.99),(-45.77,22.42,1.78),(-46.42,22.06,1.53),
    (-47.35,22.22,1.49),(-48.20,22.64,1.86),(-49.26,22.59,2.13))
SHADE = ((-53.61,21.66),(-52.08,22.23),(-50.0,22.12),(-46.57,22.33))

def sat(v):
    return min(1.,max(0.,v))

def smooth(v):
    u=sat(v)
    return u*u*(3.-2.*u)

def boundary(x):
    for a,b in zip(BANK,BANK[1:]):
        if x<=b[0]:
            t=sat((x-a[0])/(b[0]-a[0]))
            return (a[1]+(b[1]-a[1])*t, a[2]+(b[2]-a[2])*t)
    return BANK[-1][1:]

def inset(x,y):
    front,back=boundary(x)
    return min(y-front,back-y,x-BANK[0][0],BANK[-1][0]-x)

def relief(x,y):
    # Low saddle in the middle, the upper shoulder slopes under the mature trees.
    west=exp(-.14*(x+51.8)**2-.32*(y-22.66)**2)
    east=exp(-.29*(x+46.56)**2-.34*(y-22.14)**2)
    finger=exp(-.34*(x+48.4)**2-.74*(y-20.27)**2)
    folds=.037*sin(x*3.34+y*2.82)+.024*cos(y*4.7-x*2.1)+.035*sin(y*1.5+x)
    margin=inset(x,y)
    return 1.018+.128*smooth(margin/.25)+smooth(margin/1.17)*(.134+.53*west+.36*east+.22*finger+folds)

def mound():
    rows=[]
    for i in range(33):
        v=i/32
        row=[]
        for j in range(75):
            x=-56.54+12.81*(j+roll(-.33,.33) if j not in (0,74) else j)/74
            left,right=boundary(x)
            y=left+(right-left)*(v+(roll(-.32,.32)/32 if i not in (0,32) else 0))
            d=inset(x,y)
            m=.44+.196*sin(x*1.42+y)+.21*cos(y*2.98-x)+.1*sin(4.11*x)+roll(-.1,.1)
            # Bronze, pine and pale grasses blend across the slope. Shaded root hollows.
            shade=min(hypot(x-a,y-b) for a,b in SHADE+((-48,26),(-52.9,23.7)))
            tint=('786441','7e733b','788041','768a49','91a04d','a4aa5a')[int(sat(m)*5)]
            if d<.19 and m<.67:tint='786544'
            tone=(.62+.45*smooth(shade/1.64))*(.82+.21*smooth(d/.34))*roll(.904,1.132)
            row.append(vertex((x,y,relief(x,y)),tint,tone,0,-2))
        rows.append(row)
    strips(rows,True)

def boulder(x,y,w,d,h,theta):
    # Local bluestone; split faces and irregular chamfers, half buried.
    axis=V((cos(theta),sin(theta),0))
    cross=V((-sin(theta),cos(theta),0))
    p=V((x,y,relief(x,y)-.072))
    rake=roll(-.26,.18)
    warp=roll(.075,.29)
    facets=[(-.96,-.52),(-.61,-.94),(.36,-.84),(.92,-.5),(.97,.26),(.47,.94),(-.59,.92),(-.92,.36)]
    xy=[axis*(w*a*roll(.43,.57))+cross*(d*b*roll(.45,.62)) for a,b in facets]
    col=pick(('7b7a70','7f837c','8d8b79','6e726e','777b79'))
    rows=[]
    for z,r,g in ((-.83,1.01,.48),(.34,1,.81),(.79,.97,.93),(1.,1.-warp,1.13)):
        row=[]
        for a in xy:
            u=p+a*r+up*(z*h+a.x*rake+roll(-.056,.074)*h)
            row.append(vertex(u,col,g,0,-1))
        rows.append(row)
    strips(rows,False,True)
    face(rows[-1])

def orchard():
    # Snaking branches and underleaves hold the tallest sprays above the soil.
    for index,(x,y,f) in enumerate(BOUGHS):
        origin=V((x+.21*sin(index*3.),y+.13,relief(x,y)-.19))
        knee=origin+V((.14*cos(index),-.23,f*.225))
        crown=V((x,y,relief(x,y)+.35*f))
        sweep((origin,knee,crown),(.069,.048,.016),'583e29',6)
        for sign in (-1,1):
            fork=crown+V((sign*f*.245,.11*sign,-.082*f))
            sweep((knee,(fork+knee)*.5+V((.15*sign,0,.065)),fork),(.047,.027,.011),'614530',5)

def grass(x,y,h,shade):
    origin=V((x,y,relief(x,y)-.039))
    col=pick(('5a7b49','648544','739343','869841')) if shade else pick(('abb655','8ea34a','a2ab51','899a49'))
    a=roll(0,tau)
    for i in range(9):
        a+=2.4
        u=V((cos(a),sin(a),0))
        base=origin+h*roll(.08,.54)*u
        w=V((-u.y,u.x,0))*h*roll(.052,.122)
        tip=base+u*roll(.17,.93)*h+up*roll(.5,1.24)*h
        blade=base*.54+tip*.46+up*.21*h
        pts=(base-w,base+w,blade+w,blade-w,tip)
        q=[vertex(p,col,g,t,-2) for p,g,t in zip(pts,(.51,.61,1.01,.92,1.24),(0,0,.08,.1,.22))]
        face(q[:4],True)
        face(q[3:]+[q[2]],True)

def paint():
    rng.seed(26119)
    batch('Town_CherryBank')
    mound()
    orchard()
    # Two outcrops either side of the hollow. Leave turf visible between them.
    stones=((-55.24,20.96,.74,.66,.27,.47),(-54.25,20.73,1.79,1.03,.45,-.21),
            (-53.25,20.52,.82,.72,.28,.41),(-52.64,20.82,.73,.48,.25,-.19),
            (-53.49,21.17,1.24,.95,.69,.28),(-50.56,20.32,.56,.5,.13,.20),
            (-49.89,20.55,1.37,.66,.16,.79),(-47.87,20.29,.85,.62,.21,-.64),
            (-46.88,20.41,1.71,.98,.39,-.24),(-46.27,20.63,1.23,.94,.61,.31),
            (-45.48,20.56,1.42,.78,.29,.38),(-44.79,21.15,.81,.56,.24,.83),
            (-45.33,23.19,1.31,.78,.55,.32),(-46.36,23.97,1.48,.78,.52,-.27),
            (-48.89,25.77,1.53,.9,.49,.31),(-51.92,23.84,.99,.58,.45,-.48))
    for x,y,w,d,h,t in stones:
        boulder(x,y,w,d,h,t)
        for k in range(3):
            X,Y=x+roll(-w*.6,w*.6),y-d*.5+roll(-.27,.13)
            if inset(X,Y)>.08:
                boulder(X,Y,roll(.23,.49),roll(.19,.34),roll(.07,.19),t+roll(-1,1))
    # Long grass in drifts, with a low apron on the footpath side.
    for i in range(1060):
        x=roll(-56.34,-43.8)
        y=roll(19.1,27)
        d=inset(x,y)
        if d<.04:continue
        density=.5+.28*cos(2.49*x+2.31*y)+.18*sin(2.86*y-.46*x)
        h=(.14+.28*density)*roll(.64,1.24)*(.54+.46*smooth(d/.42))
        if density>.33 or i%3==0:grass(x,y,h,d>.96)
        if i%5==0 and d>.32 and density>.48:
            w=roll(.67,1.46)
            spray(x,y,relief(x,y)+.17*w,w,w*.68,3,roll(-75,67),roll(.37,.83),roll(.74,1.03),.34)
    # Flowering spiraea at two shoulders. Petals settle below the cherry.
    for x,y,w in ((-54.49,21.37,1.42),(-53.69,21.28,1.17),(-52.32,21.22,.89),
                  (-45.34,21.51,1.1),(-45.68,21.37,1.34),(-46.68,23.89,1.04)):
        spray(x,y,relief(x,y)+w*.198,w,w*.71,2,roll(-30,26),.54,.94,.34)
    # Fronds bend across the exposed seams. Keep the centre of the bank low
    # so the two stands read separately even from the upper lane.
    for x,y,h,q in ((-55.67,21.18,.91,3),(-54.90,21.21,1.14,3),
                    (-54.56,21.23,1.37,2),(-54.07,21.31,1.22,2),
                    (-52.89,20.72,.91,3),(-52.38,20.73,1.29,3),
                    (-52.05,20.61,1.02,3),(-51.50,20.87,1.05,3),
                    (-50.60,20.84,.94,3),(-49.71,20.06,.79,3),
                    (-49.28,20.20,.99,3),(-48.85,20.63,1.34,3),
                    (-48.57,20.81,1.16,2),(-48.19,21.04,1.47,2),
                    (-47.66,20.67,1.04,3),(-47.27,20.72,1.21,3),
                    (-45.53,20.78,1.21,2),(-45.01,21.25,1.12,3),
                    (-44.47,21.56,.9,3),(-44.59,22.15,1.3,3)):
        spray(x,y,relief(x,y)+h*.246,h*1.19,h*.71,q,roll(-31,27),.49,roll(.91,1.13),.32)
    for j in range(105):
        x,y=rng.gauss(-52.6,1.22),rng.gauss(22.26,1.07)
        if inset(x,y)<.11:continue
        loc=V((x,y,relief(x,y)+.026))
        a=roll(0,tau)
        u=V((cos(a),sin(a),0))*roll(.027,.067)
        v=up.cross(u)*.52
        c=pick(('e9ba9c','ecb0ad','edbfb0','e7cc9a'))
        face([vertex(p,c,1.,0,-2) for p in (loc-u,loc-v,loc+u,loc+v+up*.013)])
