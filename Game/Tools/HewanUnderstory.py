"""The west grove floor. Run via HewanScenery.py, in world metres.
The harvest circles, farmhouse and flagstones are negative spaces in the planting."""
from HewanScenery import (V, vertex, face, strips, batch, spray, roll, rng, pick, up,
                         tau, cos, sin, math, sites)
from math import hypot

# First-day and rotating harvest locations, plus the pair of variegated canes.
harvest=sites["cutSites"] + [[-70.07,46.50],[-68.93,46.50]]
lanes = (
    ((-91.33,14.5),(-92.52,12.05),(-93.34,14.28),(-93.15,18.3),(-92.6,22.3),(-90.9,24.8)),
    ((-63.9,18.34),(-66.15,21.18),(-67.1,23.9),(-69,29.5),(-78,36)),
    ((-50.5,35.4),(-58.4,41.4),(-62.8,43.9)),
    ((-55.65,43.14),(-58.4,41.4)))
edges = []
for line in lanes:
    for (x,y),(u,v) in zip(line,line[1:]):
        edges.append((x,y,u-x,v-y,(u-x)**2+(v-y)**2))
def saturate(a):
    return min(1., max(0.,a))

def cover(x,y):
    # Boundary of the bamboo slope, broken up by local light and rising terraces.
    u,v=(x+87)/34,(y-46)/27
    a=math.atan2(v,u)
    depth=1+.10*sin(3*a+.6)+.065*sin(5*a+1.2)-hypot(u,v)
    density=saturate(1.24+depth*9)
    density=max(density,saturate((x+85)*.33)*saturate((y-25)*.22)*saturate((-52.6-x)*.38)*saturate((58-y)*.26))
    # Make a ragged edge under the walls rather than letting grass grow through paving.
    if not density or (y<20.7 and -91.1<x<-67.5):return 0.
    if y<33 and x>-56+(y-32)*.41:return 0.
    if -55.4<x and y>33 and y<54: return 0.
    if -64.45<x<-60.62 and 41.10<y<46.8:return 0.
    if -75.6<x<-63.3 and 41.8<y<51.6:
        # The dog's worn circuit through the fenced garden.
        density *= (.29+.68*saturate((hypot((x+69.5)*.85,y-46.4)-2.4)*.52))
    for a,b in harvest:
        if abs(x-a)<1.57 and abs(y-b)<1.57:
            density *= saturate((hypot(x-a,y-b)-.88)*1.68)
    for a,b,u,v,s in edges:
        dx,dy=x-a,y-b
        t=saturate((u*dx+v*dy)/s)
        d=hypot(dx-u*t,dy-v*t)
        if d<2.47:density*=saturate((d-1.61)*1.22)
    return density

def stone(x,y,r):
    # Low, broad strata with lichen catching light on the broken upper face.
    a=roll(0,tau);u=V((cos(a),sin(a),0));v=V((-u.y,u.x,0))
    n=7
    c=pick(('606a64','80857b','74797a','8e8d78','576668'))
    moss=pick(('788242','889953','657439','769050'))
    tall=roll(.44,.89);flat=roll(.49,.87)
    ring=[(u*cos(i*tau/n)+v*flat*sin(i*tau/n))*r*roll(.76,1.29) for i in range(n)]
    rows=[]
    for k,(e,s,g) in enumerate(((-.3,.955,.64),(.32,.97,.84),(.75,.82,.99),(.96,.57,1.18))):
        row=[]
        for i,d in enumerate(ring):
            m=V((x,y,.039))+s*d+up*r*tall*(e+roll(-.105,.09))+u*r*.21*e
            row.append(vertex(m,moss if k==3 or k==2 and i in (1,2,3) else c,g))
        rows.append(row)
    strips(rows,False,True)
    face(rows[-1])

def grass(x,y,h,tone,damp):
    base=V((x,y,.034))
    theta=roll(0,tau)
    for j in range(9):
        angle=theta+j*2.4
        d=V((cos(angle),sin(angle),0))
        foot=base+d*h*roll(.05,.68)
        lean=h*roll(.26,.94)
        w=V((-d.y,d.x,0))*h*roll(.081,.167)
        height=h*roll(.47,1.26)
        crest=foot+d*lean*.4+up*height*.74
        tip=foot+d*lean+up*height
        # The bend and cool root shadow remain legible at playing distance.
        i=vertex(foot-w*.71,tone,.54,0,-2)
        j=vertex(foot+w*.71,tone,.54,0,-2)
        k=vertex(crest+w*.83,tone,.94,.174,-2)
        l=vertex(crest-w*.83,tone,1.,.182,-2)
        tipColor=pick(('c3ce70','d6cd72','bed06e')) if not damp else '9bb962'
        m=vertex(tip,tipColor,roll(.9,1.18),.44,-2)
        face([i,j,k,l],True);face([l,k,m],True)

def litter(x,y):
    a=roll(0,tau)
    l=V((cos(a),sin(a),0))*roll(.104,.228)
    w=V((-l.y,l.x,0))*.19
    v=V((x,y,roll(.061,.08)))
    c=pick(('e0be68','9b7e43','c3b25c','db9953','ae8548'))
    face([vertex(p,c,g,0,-2) for p,g in [(v-l,.76),(v+w,.98),(v+l,.86),(v-w+up*.021,1.1)]])

def paint():
    rng.seed(44816)
    # Rocks weather into families, not an evenly spaced grid of lone spheres.
    for i in range(315):
        x,y=roll(-123,-52),roll(17,74)
        if cover(x,y)<.94 or x>-61 and y<51:continue
        batch('Town_Moss_%d_%d'%(x//20,y//21))
        r=roll(.34,.95)
        ax=roll(0,tau)
        for j in range(5):
            X,Y=x+r*.38*j*cos(ax)+roll(-.21,.21),y+r*.38*j*sin(ax)+roll(-.2,.2)
            if cover(X,Y)<.86:continue
            stone(X,Y,r*roll(.75,1.19))
            spray(X+.28*r,Y-.36*r,.081+r*.31,r*1.39,r*.946,3,roll(-48,48),.56,.94,.34)
            r*=.718

    for i in range(16700):
        x,y=roll(-124,-51),roll(16,75)
        k=cover(x,y)
        if not k:continue
        g=.46+.23*sin(.68*x+.71*y)+.17*cos(.912*y-.31*x)+.19*sin(x*1.8+.4*cos(y*2))
        batch('Town_Bracken_%d_%d'%(x//18,y//18))
        height=(.32+.26*g)*roll(.49,1.14)*(.46+.54*k)
        c=pick(('789645','79974b','a1b759','8da54b','a9ae54')) if g>.43 else pick(('66894b','56805a','649451','6f914c'))
        if i%2 or g<.48:
            grass(x,y,height,c,g<.52)
        else:
            litter(x,y)
        if roll(0,1)<(.24+.43*g)*(.65+.35*k):
            # Ground rosettes make a continuous understory, with taller fronds in the shade.
            width=roll(.76,1.64)*(.42+.55*k)
            h=width*roll(.57,.83)
            spray(x,y,.048+h*roll(.18,.29),width,h,3,roll(-81,81),roll(.59,.891),roll(.63,.947),.26)
            if g>.64:
                spray(x+.11,y-.11,.047+h*.328,width*.841,h*.932,3,roll(-38,38),.369,roll(.85,1.08),.46)
        if i%7==0:
            for j in range(7):litter(x+roll(-.8,.81),y+roll(-.7,.78))
        if i%36==0 and k>.71:
            spray(x,y,.214,.89,.62,2,roll(-28,28),.34,1.05,.42)
