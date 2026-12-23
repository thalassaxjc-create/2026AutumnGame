"""Measured street elevations for HewanScenery. Local X runs along a facade, -Y faces the lane.
One local frame per building or courtyard, shared eave profiles and materials.
Doorways that carry gameplay remain in the existing Unity scene.
"""
from HewanScenery import *
from math import atan2, degrees, hypot
from bisect import bisect_right

milk='efe6d3'; old='d4c6ac'; smoke='49525b'; claywall='eadbc4'; umber='573727'
ridge='867c6a'; pine='99643e'; stone='998f78'; basalt='737262'; sootwood='48302a'
porcelain='e8e3cc'; turquoise='447775'
ochres=('a28e70','928369','ada486','9a947c','97886e')
tiles=('48525a','434e55','404c54','4a5256','414851','4b5358')
walls=(milk,'f1e7d7','e7dfcf','ebddc4')
signs=(-1,1)

def panel(points,c,k=1):
    face([vertex(p,c,k) for p in points])

def line(a,b,draw):
    x,y=a; u,v=b
    with frame(x,y,0,degrees(atan2(v-y,u-x))):draw(hypot(u-x,v-y))

def render_wall(x,y,w,d,z0,h,c=milk):
    # Low cool stain, narrow dry band and soft eave shadow are painted into the facade.
    base=min(.55,h*.28)
    rows=[]
    for z,g in ((z0-.025,.62),(z0+base,.824),(z0+base+.32,1.01),
                (z0+h-.27,.986),(z0+h,.773)):
        rows.append([vertex((x+u*w*.5,y+v*d*.5,z),c,g) for u,v in ((-1,-1),(1,-1),(1,1),(-1,1))])
    strips(rows,False,True)
    face(rows[0][::-1]);face(rows[-1])

def masonry(x,y,z,w,d,h=.36,c=None):
    n=max(1,round(w/1.04))
    for j in range(n):
        box((x+w*((j+.5)/n-.5),y,z+h*.5),w/n-.009,d,h+roll(-.018,.018),c or pick(ochres))
    box((x,y-.016,z+h+.029),w+.055,d+.032,.062,basalt)

def roof(x,y,z,w,d,rise,style=0,far=False):
    # Slightly lifted outer corners and a shallow concave sweep over a real fascia.
    half=w*.5;depth=d*.5;lift=min(w*.029,.236) if style!=2 else .063
    gutter=joint if style!=2 else '4e4440'
    cap=pick(('827869','968364','7b7468')) if style==0 else '596062'
    count=max(6,round(w/(.553 if far else .362)))
    for side in signs:
        def p(u,v,h=0):
            return (x+u*half,y+side*v*depth,z+h+rise*max(0.,1.-v)**1.43+lift*abs(u)**5*(.24+.76*v))
        n=2 if far else 4
        for j in range(count):
            a=-1.+2.*j/count;b=a+2./count
            shade=pick(tiles)
            row=[]
            for l in range(n+1):
                v=l/n
                row.append([vertex(p(u,v,h),shade,f)for u,h,f in
                    [(a,.036,.74),((a+b)/2,-.012,1.055),(b,.036,.91)]])
            strips(row)
            panel([p(a,1,.036),p(b,1,.036),p(b,1,-.09),p(a,1,-.09)],shade,.77)
            if not far or j%2==0:
                sweep([p(a,k/n,.063) for k in range(n+1)],.056 if w>2.75 else .037,shade,5)
            if not far:
                rod(p(a,.924,.066),p(a,1.011,.064),.069,'575957',7)
                if j%2==0:
                    rod(p((a+b)/2,.724,-.138),p((a+b)/2,.972,-.147),.075,oak,5)
        for u in signs:
            for k in range(n):
                v=k/n;t=(k+1)/n
                panel([p(u,v,.047),p(u,t,.047),p(u,t,-.162),p(u,v,-.162)],slate)
            sweep([p(u,k/n,.089)for k in range(n+1)],.098,cap,6)
        sweep([p(f,.961,-.098) for f in (-1,-.82,-.56,0,.56,.82,1)],.107,gutter,6)
    rod((x-half-.062,y,z+rise+.053),(x+half+.062,y,z+rise+.053),.149,cap,7)
    if not far and w>3:
        for u in signs:
            a=x+u*half
            sweep([(a-u*.55,y,z+rise+.076),(a,y,z+rise+.149),(a+u*.185,y,z+rise+.291)],
                  [.115,.152,.076],cap,6)

def gable(x,y,z,d,h,rise,side,c,steps=0,vent=False):
    # Entire triangular end closes under the purlins. A stepped fire wall grows from this panel.
    q=d*.5
    for sgn in signs:
        panel([(x,y,z+h-.11),(x,y+sgn*q,z+h-.11),(x,y+sgn*q,z+h+.047),
               (x,y,z+h+rise+.024)],c,.881)
    if steps:
        span=d+.59
        sections=[(.36,1),(.19,.5),(.14,.155)] if steps>=3 else [(.49,1),(.265,.31)]
        a=0
        for i,(f,r) in enumerate(sections):
            wid=span*f
            for sgn in (signs if i else (0,)):
                b=y+sgn*(a+wid*.5)
                top=z+h+rise*r+(.445 if steps==3 else .328)
                low=z-.172
                box((x+side*.052,b,(top+low)*.5),.236,wid+.028,top-low,c)
                box((x+side*.072,b,z+.145),.275,wid+.022,.399,basalt)
                box((x+side*.047,b,top-.022),.341,wid+.193,.111,'836f55')
                box((x+side*.043,b,top+.075),.487,wid+.218,.119,smoke)
                rod((x+side*.041,b-wid*.5-.129,top+.156),(x+side*.041,b+wid*.5+.129,top+.156),.101,'50565b',6)
                if i and steps==3:
                    xx=x+side*.04;yy=b+sgn*(wid*.5+.08)
                    rod((xx,yy,top+.151),(xx,yy+.159*sgn,top+.325),(.104,.054),slate,5)
            a+=wid*.5 if not i else wid
    if vent:
        with frame(x+side*(.188 if steps else .029),y,z,side*90):
            sash(0,0,h*.72,.745,.922,'966a43',.31,False)
            plank((0,-.106,h*.72+.598),1.049,.327,.114,slate)
            box((0,-.098,h*.72-.568),.996,.29,.096,stone)

def shell(w,d,h,c=milk,ends=(0,0),over=.49,style=0,far=False):
    # Wall dimensions follow the collider at ground level, never the bounding box of the eaves.
    rise=min(2.06,.278*d+.18)
    render_wall(0,0,w,d,0,h,c)
    box((0,0,-.192),w+.061,d+.038,.645,basalt)
    masonry(0,-d/2-.024,.014,w+.051,.121,.288)
    box((0,d/2,.127),w,.104,.355,basalt)
    for k,f in zip(signs,ends):
        box((w*k/2,0,.142),.126,d,.367,basalt)
        gable(k*(w*.5+.005),0,0,d,h,rise,k,c,f,w>4 and (f or h>3.11))
    for k in signs:
        box((0,k*(d*.5+.044),h-.161),w+.273,.168,.167,umber)
    left,right=(.038 if e else over*.85 for e in ends)
    roof((right-left)*.5,0,h+.014,w+left+right,d+over*2,rise,style,far)
    for j in signs:
        box((w*j*.231,d*.5+.013,h*.565),w*.191,.061,h*.242,'765540')
        for u in (-1,0,1):box((w*(j*.231+u*.048),d*.5+.063,h*.565),.046,.073,h*.246,joint)
        box((w*j*.231,d*.5+.107,h*.688),w*.221,.305,.079,slate)

def door(x,y,z,w=1.44,h=2.25,c=pine,brass=False):
    box((x,y-.061,z+h*.5),w+.227,.171,h+.14,sootwood)
    for j in range(8):
        xx=x+((j+.5)/8-.5)*w
        box((xx,y-.161,z+h*.49),w/8-.013,.093,h*.955,c)
    for sgn in signs:
        box((x+sgn*(w*.5+.041),y-.125,z+h*.494),.136,.227,h+.024,joint)
        u=x+sgn*w*.127
        rod((u,y-.218,z+h*.493),(u,y-.25,z+h*.493),w*.055,gold if brass else iron,8)
        wheel(u,y-.277,z+h*.464,w*.047,'deb675' if brass else '958468',.017)
        if brass:
            for a in range(3):
                for v in (.19,.73,.815):
                    bead((x+sgn*w*(.094+a*.145),y-.216,z+h*v),.034,gold,n=5)
    box((x,y-.106,z+h+.033),w+.482,.275,.158,joint)
    plank((x,y-.194,z+.04),w+.35,.418,.128,stone)
    plank((x,y-.303,z-.053),w+.482,.592,.088,'a59983')

def capwall(x,y,z,l,h,angle=0,c=milk):
    with frame(x,y,z,angle):
        box((0,0,h*.43-.083),l,.226,h*1.13+.148,c)
        masonry(0,0,-.033,l,.257,.299)
        box((0,0,h+.016),l+.097,.386,.111,slate)
        rod((-l*.5-.038,0,h+.111),(l*.5+.038,0,h+.111),.074,'636159',6)
        for i in signs:
            box((i*(l/2-.089),0,h*.5),.27,.29,h+.081,c)
            box((i*(l/2-.089),0,h+.113),.363,.413,.116,smoke)
def flue(x,y,h):
    box((x,y,h-.621),.531,.584,1.393,'807464')
    for i in range(5):box((x,y,h-.227*i),.551,.611,.039,ash)
    box((x,y,h+.088),.666,.693,.141,slate)
    box((x,y,h+.185),.492,.512,.107,'302d2b')

def logstack(x,y,z,w=1.69):
    box((x,y,z+.076),w,.712,.144,umber)
    for k in range(4):
        for j in range(int(w/.233)-k%2):
            u=x-w*.5+.124+.234*j+(k%2)*.109;t=z+.243+k*.212
            v=y-.387+roll(-.079,.079);rad=roll(.098,.132)
            rod((u,v,t),(u,y+.406,t),rad,pick((timber,joint,'765334')),7)
            rod((u,v-.01,t),(u,v-.019,t),rad*.858,pick(('b88048','b88755','d19c69')),7)
def apron(x,y,z,w,d):
    n=max(1,round(d/.63))
    for j in range(n):
        a=-.5*w
        while a<w*.5-.021:
            b=min(w*.5,a+roll(.791,1.384))
            if w*.5-b<.29:b=w*.5
            plank((x+(a+b)*.5,y+(j+.5-n*.5)*d/n,z-.037),b-a-.012,d/n-.009,.112,pick(ochres),.019)
            a=b

def hood(x,y,z,w,proj=.58,c=slate):
    panel([(x+u*w,y+v*proj,z+.237*v) for u,v in [(-.5,0),(.5,0),(.5,-1),(-.5,-1)]],c)
    box((x,y-proj,z-.249),w+.067,.121,.104,joint)
    for i in range(round(w/.309)+1):
        xx=x+w*(i/round(w/.309)-.5)
        rod((xx,y,z+.024),(xx,y-proj-.061,z-.207),.044,c,5)
    for u in signs:
        xx=x+u*w*.363
        rod((xx,y,z-.665),(xx,y-proj*.811,z-.301),.051,timber,5)

def gallery(x,y,z,w,h,scheme=0):
    # Post-and-beam loggia with exposed joists set against recessed lattice windows.
    with frame(x,y,z):
        box((0,-.344,.011),w,.93,.144,umber)
        for v in (.151,.796):box((0,-.763,v),w+.14,.11,.093,pine)
        bays=3 if w>4.9 else 2
        b=(w-.166)/bays
        for i in range(bays+1):
            xx=(i-bays*.5)*b
            box((xx,-.688,h*.51),.147,.169,h+.077,timber)
            box((xx,-.389,-.105),.153,1.084,.166,pine)
            rod((xx,.027,-.689),(xx,-.692,-.152),.079,joint,5)
            for k in signs:
                if i+k<0 or i+k>bays: continue
                rod((xx,-.702,h-.591),(xx+.419*k,-.702,h-.129),.066,oak,5)
            if i==bays:break
            u=xx+b*.5
            sash(u,-.077,h*.488,b*.808,h*.797,'956543',.269 if (i+scheme)%3 else .743,False)
            for j in range(1,7):box((xx+j*b/7,-.751,.469),.045,.064,.618,timber)
            if i==scheme:
                blind(u,-.829,h-.117,b*.827,h*.47)
            if scheme==3:
                knot((u,-.791,.464),.242,'bf8955')
        box((0,-.663,h-.086),w+.06,.22,.196,umber)
        if scheme==0:linen(w*.108,-.861,h-.285,3,.813)
        if scheme==1:
            box((-w*.239,-.877,.457),1.513,.289,.355,oak)
            for i in range(3):spray(-w*.239+(i-1)*.506,-.91,.695,.833,.71,2,0,.275)
            frond(-w*.345,-.938,.713,1.628)
        hood(0,.093,h+.238,w+.337,1.166)
def porchshed(x,y,z,w,d,h,c=timber):
    # Deep front opening and thin return walls. All props sit on the raised work shelf.
    with frame(x,y,z):
        box((0,0,-.253),w,d,.624,basalt)
        box((0,d*.444,h*.48),w,.149,h,old)
        for j in range(max(4,round(w/.31))):
            b=w/round(w/.31)
            box((-w*.5+b*(j+.5),d*.41,h*.42),b-.019,.122,h*.855,pick((joint,'684531','745038')))
        for i in signs:
            xx=(w*.5-.15)*i
            for j in signs:
                yy=j*(d*.5-.152)
                box((xx,yy,h*.5),.142,.164,h,c)
                box((xx,yy,.179),.282,.262,.313,stone)
                rod((xx,yy,h-.727),(xx-i*.513,yy,h-.183),.078,oak,5)
            box((0,i*(d*.5-.167),h-.127),w,.177,.214,c)
            box((xx,0,h),.159,d,.152,c)
        roof(0,0,h+.029,w+.623,d+.754,.226*d,1)
def cottage(w,d,h,kind,c=milk,ends=(0,0),side=-1):
    isHigh=kind in ('porcelain','linen','cedar','manor','courtyard')
    dark=kind in ('cedar','store','kiln')
    shell(w,d,h,c,ends,style=int(dark))
    y=-d*.5
    if kind=='manor':
        for i in signs:
            sash(i*w*.308,y-.073,1.74,w*.172,1.31,'784530',.233)
            box((i*w*.303,y-.083,2.72),w*.22,.342,.143,smoke)
        gallery(0,y,3.163,w-.515,h-3.114,3)
        door(0,y-.144,0,2.361,2.528,'75362b',True)
        for i in signs:
            xx=i*1.621
            box((xx,y-.451,1.459),.341,.493,2.886,basalt)
            box((xx,y-.451,.301),.479,.632,.598,stone)
            box((xx,y-.457,2.645),.584,.679,.261,stone)
            lamp(xx,y-.87,2.654,1.112)
        hood(0,y-.08,3.17,4.525,1.093)
        for i in range(7):box(((i-3)*.427,y-.57,2.826),.151,.466,.218,oak)
        return
    dx=w*(.208 if side>0 else -.217)
    if kind in ('old','herb'):dx=.1*w*side
    door(dx,y,0,1.512 if w>6.4 else 1.31,min(2.236,h-.492),joint if dark else pine)
    if kind in ('old','tea','kiln','home'):hood(dx,y,2.645,2.189,.73)
    u=-w*side*.217
    sash(u,y-.048,1.524,w*.303,1.153,'946244' if dark else 'c58e57',.445 if dark else .559,kind not in ('store','old','kiln'))
    if kind in ('herb','home','cedar','tea','store'):blind(u,y-.203,2.223,w*.336,.524 if kind!='store' else 1.16)
    if isHigh:
        gallery(0,y,h-2.281,w-.401,2.254,dict(porcelain=1,linen=0,cedar=2,courtyard=3)[kind])
    elif h>3.101:
        if kind in ('old','kiln','tea'):
            u=side*(w*.319)
            box((u,y-.045,h-.589),.836,.139,.417,umber)
            for j in (-1,0,1):box((u+j*.201,y-.122,h-.589),.059,.066,.427,pine)
        else:box((0,y-.114,h-.431),w*.945,.178,.129,timber)
    for u in signs:
        xx=u*(w*.5-.226)
        box((xx,y-.059,h*.496),.144,.166,h-.11,joint)
        box((xx,y-.143,.23),.235,.223,.413,basalt)
    if kind in ('cedar','porcelain','herb','home','linen'):
        xx=side*(w*.5-.32)
        rod((xx,y,h*.712),(xx,y-.664,h*.712),.041,umber,5)
        lamp(xx,y-.599,h*.714,.937)

def flag(points,c,k=1):
    # A negative second UV marks limestone for the same mineral wash as the street.
    face([vertex(p,c,k,0,-1) for p in points])

def lane(points,w,rows=3,step=.75):
    # Shared edge samples keep the paving continuous as the path turns and slopes.
    path=list(map(V,points))
    seg=[0]
    for a,b in zip(path,path[1:]):seg.append(seg[-1]+(b-a).length)
    def pos(t):
        i=min(len(path)-2,max(0,bisect_right(seg,t)-1))
        return path[i].lerp(path[i+1],(t-seg[i])/(seg[i+1]-seg[i]))
    n=max(1,round(seg[-1]/step))
    def pt(t,j):
        f=t*seg[-1]/n
        p=pos(f)
        v=(pos(f+.727)-pos(f-.727)).cross(up).normalized()
        return p+v*(w*(j/rows-.5))
    for i in range(n):
        for j in range(rows):
            f=.009
            a=pt(i+f,j+f);b=pt(i+f,j+1-f);c=pt(i+1-f,j+1-f);d=pt(i+1-f,j+f)
            shade=pick(ochres)
            r=[a,b,c,d]
            flag(r,shade,1.13)
            for k in range(4):
                if k in [1,3] and ((k==1 and j!=rows-1)or(k==3 and j!=0)):continue
                v=r[(k+1)%4];u=r[k]
                panel((v,u,u-up*.134,v-up*.134),shade,.734)

def footgarden(x,y,z,span,yaw=0):
    # Low ferns at moist corners and rock outcrops, stopping short of the threshold.
    with frame(x,y,z,yaw):
        n=max(2,round(span/.59))
        for j in range(n):
            u=span*((j+.39)/n-.5);v=roll(-.244,.251)
            if j%3==0:rock(u+.153,v+.078,-.096,roll(.241,.486))
            tuft(u,v,.012,roll(.883,1.556),2 if j%5 else 3)
            if j%3==1:tuft(u-.126,v-.336,.009,roll(.661,.962),3)

def screenbamboo(x,y,z,h,count):
    # Slightly splayed culms, with the growth joints following each stem.
    with frame(x,y,z):
        for k in range(count):
            v=V((roll(-.719,.684),roll(-.469,.522),-.227))
            tip=v+V((roll(-.875,.877),roll(-.48,.612),h*roll(.692,1.091)))
            col=pick(('768946','6a8345','85964f','577046'))
            rod(v,tip,(.076,.037),col,7)
            for i in range(1,7):
                p=v.lerp(tip,i/7)
                rod(p,p+up*.047,.086-.006*i,'a4a561',7)
                if i<3:continue
                a=2.4*i+k
                end=p+V((.677*cos(a),.573*sin(a),roll(.372,.657)))
                rod(p,end,(.026,.007),col,5)
                for f in range(5):
                    b=a+(f-2)*.667
                    q=end.lerp(p,(f%3)*.108)
                    leaf(q,q+V((.562*cos(b),.504*sin(b),roll(-.463,.117))),.075,.154,
                         pick(('557440','6a833f','759946','9cab54')),.59)
        footgarden(0,0,.04,2.293)

def entrance():
    batch('Town_LanternLane')
    # Link the old raised landing to contiguous garden terraces behind its collision boundary.
    box((7.829,74.872,.081),19.778,18.715,2.831,'81865a')
    box((8.39,67.67,.271),12.097,5.474,3.125,'879362')
    lane([(9.52,62.861,2.332),(9.59,65.7,2.302),(9.35,68.427,1.954),
          (10.121,70.818,1.878),(10.823,74.748,1.862),(9.86,77.722,1.775),(8.05,80.86,1.661)],2.104)
    # A walled compound: the balcony, kitchen and recessed gate share one landing.
    with frame(4.305,72.05,1.894,4):
        box((-1.236,-.06,-.688),12.042,10.736,1.307,'948969')
        cottage(7.452,4.958,5.43,'linen',milk,(2,0))
        with frame(-5.371,-1.285,-.021):
            cottage(3.435,4.42,2.958,'old',claywall,(0,0),1)
            flue(-.762,.573,5.014)
            logstack(-.67,-2.67,.041,1.404)
        apron(.23,-3.92,.008,8.671,2.853)
        capwall(-3.461,-5.18,0,6.654,1.288)
        capwall(2.912,-5.169,0,2.759,1.41)
        capwall(4.183,-.72,0,8.984,1.584,90)
        for x in [-.16,1.59]:box((x,-5.162,1.183),.257,.329,2.356,milk)
        roof(.711,-5.16,2.333,2.631,1.069,.337,2)
        for k in range(2):plank((.712,-5.549-.227*k,-.056-.125*k),2.02,.391,.217,stone)
        jar(3.38,-3.798,.048,.9,terra)
    # A high, deliberately quiet end wall punctuates the other side of the bend.
    with frame(15.32,72.146,1.934,-77):
        cottage(6.729,5.423,5.531,'old',walls[1],(0,3),1)
        with frame(1.823,-3.191,0):
            porchshed(0,0,0,2.647,1.664,2.082)
            basket(-.626,-.156,.049,.371,.72)
            jar(.584,-.408,.052,.768,terra)
    capwall(12.764,76.337,1.583,4.221,1.677,71)
    camphor(12.758,64.714,1.659,4.826,True)
    camphor(-.655,65.649,.542,5.563)
    # Face the terrace with stone rather than ending the grass in a right angle.
    masonry(14.988,65.52,.43,5.597,.299,.982,basalt)
    capwall(15.307,65.893,1.474,4.723,1.124,5,claywall)
    footgarden(15.354,65.369,1.44,4.837,3)
    footgarden(11.436,67.706,1.837,2.152,73)
    footgarden(6.98,66.707,1.85,1.912,4)
    screenbamboo(15.685,66.767,1.474,4.947,6)
    screenbamboo(7.802,76.666,1.48,4.239,4)
    jar(13.663,67.783,1.511,.976,jade)
    jar(13.014,67.767,1.547,.664,terra)
    footgarden(13.211,67.457,1.527,1.494)
    with frame(11.41,82.238,1.505,17):
        cottage(6.725,4.882,4.94,'porcelain',old,(0,2))
        footgarden(1.681,-2.87,0,2.723)
    # Rear roofs are seen in partial silhouette at the turn.
    for x,y,z,a,w,d,h in [(4.145,81.063,1.527,-8,6.451,4.62,4.306),
                            (18.48,79.53,2.461,36,7.513,4.164,4.879),(22.1,68.707,2.23,53,6.917,4.243,3.3),
                            (-4.45,78.61,-.524,3,7.24,5.33,4.131)]:
        with frame(x,y,z,a):shell(w,d,h,old,(0,2),far=True)
    # Rooftops behind the tea market have a different roof direction and height at each end.
    batch('Town_TeaHills')
    for x,y,w,d,h,angle in [(-45,71,8,5,5.127,-6),(-51.92,70.79,5.442,4.638,3.807,3),
                              (-41,76,6.38,5.266,4.14,85),(-25.65,73.93,7.217,4.025,3.685,22)]:
        with frame(x,y,.16,angle):shell(w,d,h,claywall,(2,0),far=True)

def landing(x,y,z,yaw):
    # The lower lip sits just below the water. Drops are only 17 cm per tread.
    with frame(x,y,z,yaw):
        for j in range(6):
            yy=-.32*(j+.5)
            box((0,yy,-.744-.085*j),3.298,.337,1.404-.174*j,'555749')
            for k in range(3):
                plank(((k-1)*1.049,yy,-.131-j*.174),1.037,.345,.259,
                      ('a4997d','928875','878675','777a66','5b6b61','465957')[j],.027)
            for k in signs:
                box((k*1.641,yy,-.662-.076*j),.168,.341,1.585-.191*j,basalt)
        vessel((1.1,.227,.027),[(0,.187),(.38,.244),(.397,.221),(.151,.184)],pine,12)
        for h,r in ((.099,.208),(.32,.245)):loop((1.1,.227,h),r,.016,iron,14)
        sweep([(1.1+.232*cos(j*pi/9),.227,.346+.244*sin(j*pi/9))for j in range(10)],.019,umber,5)
        for i in range(5):
            xx=-2.04+roll(-.233,.21);yy=roll(-.846,-.154)
            rod((xx,yy,-.911),(xx+.196,yy+.173,.102+i*.109),(.054,.009),'999046',5)
def quay():
    # The riverside line is taken from BendingStream, independent of the old houses.
    batch('Town_QuayLane')
    bank={int(y):x for x,y,z,side in sites['bank'] if side>0}
    def edge(t):
        i=math.floor(t)
        return bank[i]+(bank[i+1]-bank[i])*(t-i)
    for lo,hi in [(-33,42)]:
        # Level curving stone footway with an exposed staggered revetment on the wet side.
        for i in range(lo,hi):
            start=edge(i);end=edge(i+1)
            # Mortar supports the whole bend. Inner joints vary, both path edges stay continuous.
            flag([(start+.091,i,-.468),(start+4.691,i,-.468),
                  (end+4.691,i+1,-.468),(end+.091,i+1,-.468)],'555843')
            offsets=[.104,.802,1.612,2.455,3.22,4.034,4.692]
            if i%2:offsets=[.104,.802,1.306,2.077,2.862,3.781,4.692]
            for j,(off,right) in enumerate(zip(offsets,offsets[1:])):
                quad=[(start+off+.011,i+.009,-.435),(start+right-.01,i+.009,-.435),
                      (end+right-.01,i+.99,-.435),(end+off+.011,i+.99,-.435)]
                flag(quad,pick(('b1a78b','9d9986','bcb29d','a8a693','b9b5a1','b8ab96')))
                if j>0:continue
                if (16<=i<20 or 32<=i<36):continue
                for k in range(3):
                    zz=-.567-k*.341
                    rad=math.atan2(end-start,1)
                    plank(((start+end)/2+.198,i+.5,zz),.366,hypot(1,end-start)-.015,.338,
                          pick(ochres) if not k else ('787a68','555d53')[k-1],.023,-rad)
        for j in range(lo,hi,3):
            if 16<=j<=19 or 32<=j<=35:continue
            yy=j+.317;x=edge(yy)
            tuft(x+.081,yy,-.517,roll(.609,1.353),3)
            if j%2==1:
                tuft(x-.034,yy+.496,-.634,1.318,2)
                for k in range(6):
                    a=k*2.419
                    leaf((x-.11,yy,-.854),(x-.18+.402*cos(a),yy+.413*sin(a),roll(-.347,.017)),
                         .052,.146,pick(('6f854a','95a641','577741')),.647)
    landing(5.149,18,-.431,-83)
    landing(5,34,-.431,-98)
    # The near shed is deliberately open so the water remains visible through it.
    batch('Town_ReedQuay')
    with frame(8.648,11.202,-.404,-76):
        box((.682,.114,-.395),9.016,4.307,.744,'827a61')
        apron(.68,-.39,0,8.6,3.326)
        porchshed(0,0,0,6.701,3.211,2.643)
        for x in [-2.68,-1.956,-1.319]:bundle(x,-.23,.077,2.193)
        # The screen hangs on the shed beam, with its top below the eaves.
        rod((-.32,-1.674,2.39),(2.251,-1.674,2.39),.058,timber,7)
        for xx in (-.263,2.198):rod((xx,-1.431,2.465),(xx,-1.699,2.253),.044,oak,6)
        blind(.966,-1.699,2.377,2.262,1.861)
        for j in range(4):rod((-.182,-1.628+j*.149,.178),(2.147,-1.628+j*.149,.178),.076,'839653',7)
        basket(2.6,-1.493,.063,.43,.58,False)
        capwall(3.887,.79,0,1.88,1.719)
    batch('Town_RiverHouse')
    with frame(11.928,22.697,-.39,-87):
        box((-.184,-.275,-.384),10.133,7.217,.733,basalt)
        cottage(8.42,5.46,5.632,'linen',milk,(3,0),1)
        apron(-.269,-3.376,0,9.771,1.488)
        capwall(-3.87,-2.993,0,1.97,1.597,90)
        jar(-2.921,-3.054,.037,.944,'a15939')
    with frame(12.921,29.898,-.408,1):
        shell(5.952,5.967,3.529,claywall,(3,0))
        door(1.423,-3,0)
        sash(-1.063,-3.022,1.632,1.58,1.172)
        capwall(-3.653,.854,0,4.681,1.691,90)
        with frame(-.716,4.881,0,-93):
            porchshed(0,0,0,4.321,3.434,2.604)
            logstack(0,-.661,.093,2.756)
    with frame(10.12,39.94,-.431,-104):
        cottage(6.76,4.061,3.535,'tea',old,(0,2))
        apron(0,-2.668,0,7.03,1.528)
        flue(2.106,.35,5.241)
    # Shared court behind the willow, a white return and washed-cloth line.
    capwall(12.399,16.58,-.415,6.143,1.432,-4)
    capwall(15.426,19.574,-.412,6.544,1.727,90)
    capwall(15.308,28.588,-.422,7.571,1.564,90)
    footgarden(12.518,16.091,-.443,4.913,-4)
    footgarden(14.95,17.224,-.398,2.865,6)
    footgarden(10.198,26.68,-.414,1.578,76)
    screenbamboo(14.644,15.331,-.462,4.435,6)
    screenbamboo(16.592,30.727,-.486,5.372,4)
    screenbamboo(9.019,43.079,-.532,4.711,5)
    for x in (9.647,12.703):rod((x,15.754,-.441),(x,15.754,1.802),.059,timber,7)
    rod((9.544,15.754,1.656),(12.83,15.754,1.656),.026,pine,6)
    linen(11.218,15.758,1.649,3,1.121)
    camphor(8.201,16.172,-.529,4.639)
    camphor(7.886,36.951,-.529,4.022)
    for x,y,h in [(8.43,15.61,.873),(9.345,17.444,1.34),(9.2,26.501,1.349),(9.56,33.747,.882),(7.173,8.937,1.189)]:
        tuft(x,y,-.395,h,3)
    batch('Town_Cove')
    with frame(8.987,3.794,-.433,-69):
        cottage(7.254,4.479,4.852,'porcelain',walls[1],(0,2))
        apron(0,-3.042,0,7.56,1.486)
        capwall(-4.193,-1.161,0,3.467,1.58,90)
    with frame(5.677,-3.77,-.436,-68):
        shell(6.352,4.564,2.986,old,(0,0))
        sash(-1.309,-2.301,1.532,1.518,1.177)
        door(1.196,-2.302,0)
        apron(0,-3.164,0,6.69,1.86)
    with frame(-5.059,-14.794,-.44,-137):
        cottage(7.012,5.135,3.49,'old',old,(2,0))
        apron(0,-3.571,0,7.932,2.175)
        flue(1.83,.478,5.68)
    with frame(-19.865,-24.393,-.441,-143):
        cottage(7.694,4.628,5.532,'cedar',milk,(0,2))
        apron(0,-3.183,0,7.68,2.123)
        porchshed(5.66,0,0,3.574,3.83,2.456)
        logstack(5.73,-.711,.091,2.349)
    with frame(-31.679,-33.776,-.421,-114):
        cottage(6.339,4.859,3.301,'home',claywall,(2,0),1)
        apron(0,-3.123,0,6.759,1.775)
    # Bring the one unparented block on the near shore back behind the high-water line.
    with frame(-8.743,4.056,.96,-13):
        porchshed(0,0,0,4.827,2.386,2.17)
        bundle(-1.371,-.426,.05,1.942)
        blind(.741,-1.138,2.054,1.969,1.433)
        basket(.1,-.419,.06,.31,.472,False)
        box((0,0,-1.118),4.856,2.619,2.221,basalt)
    # A washing bench on the inner bank replaces a detached model that hung over the channel.
    batch('Town_WashSteps')
    with frame(-4.622,19.16,1.039,86):
        box((0,0,-.831),5.806,2.189,1.575,basalt)
        apron(0,0,-.014,5.824,2.21)
        for x in (-2.717,-1.569,-.417,.744,1.894,2.712):
            box((x,-1.119,-.669),.199,.281,1.463,'6a6861')
        for i in signs:
            x=2.618*i
            box((x,-.976,.532),.174,.162,1.065,umber)
            box((x,-.982,1.091),.231,.226,.105,oak)
        for z in (.463,.937):box((0,-.99,z),5.288,.108,.118,timber)
        worktop(.695,-.389,.011,2.417,.74,.812)
        textile(.913,-.841,.884,.756,.511,indigo)
        plank((.913,-.405,.868),.742,.834,.052,indigo)
        basket(-1.743,0,.019,.382,.566,False)
        jar(-1.024,-.126,.041,.826,jade)
    # Stepped ridgeline, kitchen volumes and paired yards beyond the southern garden.
    batch('Town_MillTerrace')
    for i,(x,y,a,w,d,h,k) in enumerate([(-94.3,-50.178,159,7.6,5.71,4.89,'cedar'),(-86.81,-51.353,176,6.919,4.481,2.987,'kiln'),
                              (-69.337,-52.72,-177,7.9,4.44,5.636,'courtyard'),(-60.526,-51.31,-163,6.91,4.612,3.547,'old')]):
        with frame(x,y,-.275,a):
            cottage(w,d,h,k,walls[i],(2 if i%2 else 0,3 if i==2 else 0))
            if i==1:flue(-1.236,0,4.758)
            if i%2==0:capwall(-w*.5-1.023,-1.497,0,2.681,1.529)
    lane([(-98,-46.704,-.236),(-92,-47.143,-.214),(-78,-47.624,-.223),(-65,-48.195,-.207),(-57.3,-47.61,-.228)],1.646,2)
    porchshed(-76.686,-50.859,-.244,5.23,3.946,2.411)

def guardian():
    # Small laughing stone lion with twin brows, three-toed paws and stone drum relief.
    gray='a19481'; curl='8d8579'; warm='b5a893'; crack='574e45'
    def lump(x,y,z,w,d,h,c,facets=11):
        rows=[]
        for i in range(7):
            a=(i-3)*1.536/3
            rows.append([vertex((x+w*cos(a)*cos(j*tau/facets),y+d*cos(a)*sin(j*tau/facets),z+h*sin(a)),c,.885+.119*sin(a))for j in range(facets)])
        strips(rows,True,True);face(rows[0][::-1]);face(rows[-1])
    for z,w,h,c in [(.058,.917,.116,'827a68'),(.178,.833,.162,gray),(.288,.922,.091,warm)]:
        plank((0,0,z),w,w*.918,h,c,.031)
    for u in signs:
        sweep([(u*(.224+.112*cos(j*.473)),-.388,.184+.059*sin(j*.473))for j in range(11)],.016,warm,5)
    lump(0,.076,.644,.362,.315,.411,gray)
    lump(0,-.044,1.04,.378,.352,.338,gray)
    for u in signs:
        lump(.266*u,.071,.536,.185,.237,.191,curl)
        lump(.178*u,-.198,.568,.109,.108,.223,warm)
        lump(.181*u,-.276,.411,.151,.130,.106,gray)
        for j in (-1,0,1):lump(.183*u+.073*j,-.371,.398,.042,.058,.052,warm,7)
        lump(.313*u,-.083,1.235,.105,.114,.133,curl)
        lump(.164*u,-.331,.982,.164,.088,.116,warm)
        sweep([(u*(.073+.145*t),-.399+.051*t,1.066+.043*sin(t*pi))for t in (0,.25,.5,.75,1)],.014,crack,6)
        sweep([(u*(.051+.203*t),-.374+.058*t,1.135+.067*sin(t*pi))for t in (0,.24,.5,.75,1)],.039,warm,6)
        for k in range(4):
            q=.371*u+.037*cos(k*1.8)*u
            lump(q,-.148,.825+k*.106,.097,.108,.091,curl,8)
    for k in range(7):
        x=(k-3)*.094
        lump(x,-.157+.044*abs(k-3),1.323-.011*(k-3)**2,.094,.116,.091,curl,8)
    lump(0,-.411,.958,.191,.084,.102,'baa992')
    lump(0,-.474,1.007,.087,.067,.059,'847362')
    sweep([(i*.049,-.467+.022*abs(i),.882+.006*i*i)for i in range(-3,4)],.012,crack,5)
    loop((0,.014,.765),.338,.034,'796855',15)
    bead((0,-.353,.703),.092,'998269',n=9)
    sweep([(.316+.147*cos(t*.357),.143,.681+.173*sin(t*.357)) for t in range(15)],.067,gray,7)

def screen(x,y,z,w,h):
    box((x,y,z+h*.5),w,.167,h,joint)
    for i in range(3):
        xx=x+w*(i-1)/3
        sash(xx,y-.119,z+h*.511,w*.284,h*.818,'b68750',.248)
    box((x,y-.076,z+h),w+.218,.314,.135,timber)

def fence(x,y,z,w,yaw=0):
    with frame(x,y,z,yaw):
        n=max(3,round(w/.204))
        for i in range(n+1):
            xx=(i/n-.5)*w
            rod((xx,0,-.093),(xx+roll(-.043,.048),.012,roll(.69,.926)),.033,pick(('b99653','c9a86b','9e7f4d')),5)
        for h in (.213,.579):rod((-w*.5,-.041,h),(w*.5,-.041,h+.064),.042,split,6)
def plots(x,y,z,l):
    box((x,y,z+.061),l,.94,.153,'654e33')
    fence(x,y-.464,z,l+.139)
    for j in range(round(l/.416)):
        u=x-l*.5+.214+j*.416
        for k in range(6):
            a=k*2.393
            leaf((u,y,z+.159),(u+.283*sin(a),y+.315*cos(a),z+roll(.216,.597)),.109,.164,pick(('788451','767a32','85a65c','647646')))
def rice_trays(x,y,z,w,kind):
    worktop(x,y,z,w,.751,.855)
    for n in (-1,0,1):
        a=x+w*n*.322;r=min(.319,w*.147)
        vessel((a,y,z+.856),[(0,r*.888),(.115,r),(.121,r*.825),(.059,r*.712)],split,12)
        for i in range(12):
            b=i*2.4;rad=.176*math.sqrt(i/12)
            bead((a+rad*cos(b),y+rad*sin(b),z+.963),.069,kind,.63,n=5)
def streets():
    # The tea bar and the smithy remain in front of the market; their back rooms occupy
    # existing stall architecture. No duplicate generic cottage inside either roof.
    batch('Town_LiBamboo')
    with frame(-45.546,38.877,1.068,20):
        # A single low rural eave with a smoky brick stove, sliding bamboo screens and vegetable bed.
        shell(7.764,4.822,3.138,'e5d7b9',(0,2),.52,1)
        flue(-2.76,1.023,4.899)
        door(-.918,-2.434,0,1.549,2.276,'956539')
        sash(1.847,-2.484,1.538,2.006,1.274,'d09955',.622,False)
        blind(1.808,-2.664,2.458,2.307,.496)
        hood(-.908,-2.462,2.813,2.567,.844)
        for u in (-3.565,-1.914,.114,3.57):box((u,-2.514,1.513),.139,.212,3.067,umber)
        for j in range(3):textile(-1.52+j*.587,-3.211,2.54,.588,.453,('a24830','b15431','923e26')[j])
        rod((-1.867,-3.237,2.578),(.013,-3.237,2.578),.037,oak)
        plots(-2.876,-2.916,.018,1.619)
        bundle(3.313,-2.901,.006,2.167)
        basket(2.694,-2.856,.048,.366,.531)
        plant(-1.92,-2.832,.064,.829,terra,False)
        with frame(-3.869,.193,0,-90):sash(.552,-.053,1.715,1.214,.917,'b29352',.563,False)
    # Furrows on the far side of the stone descent. Keep the stair itself clear.
    batch('Town_LiGarden')
    with frame(-57.78,42.102,.061,12):
        plots(0,.34,0,3.228);plots(0,1.659,0,3.228)
        fence(-1.684,1.218,0,2.583,91)
        jar(1.366,2.245,0,.816,terra)
    batch('Town_StewardsHouse')
    with frame(-12.9,35.1,2.274,-17):
        cottage(7.023,6.197,5.687,'manor',walls[1],(3,3))
        # Carved pillars extend beyond the shallow red entrance. Keep a clear bay for the steward.
        for u in signs:
            with frame(2.555*u,-3.684,.024,11*u):guardian()
        capwall(3.615,-1.715,0,3.71,1.663,90)
    with frame(-11.953,39.738,2.267,-6):
        shell(6.593,3.062,5.783,'ded4be',(2,0),.419,2)
        sash(-1.6,-1.574,4.183,1.162,1.308)
        sash(1.632,-1.574,4.183,1.162,1.308)
    batch('Town_Herbalist')
    with frame(-32.9,38.3,2.27,16):
        cottage(6.582,5.518,3.494,'herb',milk,(0,3),1)
        rice_trays(-1.624,-3.191,.021,2.442,'898c3d')
        for u in (-2.651,-2.21,-1.83):
            rod((u,-3.147,3.289),(u,-3.147,2.816),.026,oak,5)
            for i in range(7):
                a=i*tau/7
                leaf((u,-3.155,2.959),(u+.139*cos(a),-3.131+.176*sin(a),2.392+.12*sin(a)),.064,.114,'76803a',.51)
        for x in signs:jar(2.338+.334*x,-3.088,.026,.568+.122*x,'715337')
    batch('Town_WashYard')
    # Offset secondary blocks on the inner bank. Leave the west approach to the long flight open.
    with frame(-9.5,23.5,2.261,-20):
        cottage(6.842,5.368,3.356,'old',old,(0,2))
        logstack(1.237,-3.114,.028,1.821)
        flue(1.886,.531,5.265)
    with frame(-14.9,12.3,1.775,-16):
        cottage(6.67,5.183,5.146,'porcelain',claywall,(2,0),1)
        for i in range(2):jar(-2.783+i*.742,-3.033,.037,.893-.238*i,jade)
    with frame(-21.7,-2.4,1.774,-15):
        shell(8.014,5.36,3.621,milk,(0,3))
        door(2.04,-2.686,0,1.663,2.456)
        screen(-1.57,-2.721,.536,3.572,1.696)
        hood(-1.57,-2.752,3.223,4.57,.822)
        rod((-3.85,-3.554,2.887),(.41,-3.554,2.887),.052,oak)
        for k,c in enumerate([navy,indigo,'496d89','80a5ae',flax]):
            textile(-3.354+.802*k,-3.566,2.906,.718,1.989-.213*k,c)
        for x in (-3.106,-1.883):
            vessel((x,-3.239,0),[(0,.349),(.786,.525),(.894,.491),(.916,.439),(.831,.414)],'645345',12)
            loop((x,-3.239,.668),.511,.024,iron,12)
            bead((x,-3.239,.856),.43,'224368',.063,n=10)
    batch('Town_TwinCreeks')
    with frame(-34.3,22.6,2.27,11):
        cottage(5.945,4.673,4.923,'courtyard',milk,(2,0))
        frond(2.593,-3.043,3.125,1.965)
        jar(2.417,-2.765,.024,.896,jade)
    with frame(-35.38,7.8,1.098,23):
        cottage(6.312,4.625,3.506,'tea',claywall,(0,0),1)
        rice_trays(-1.431,-2.756,0,2.324,'ad783c')
    with frame(-30.7,-15,.062,10):
        cottage(5.711,4.548,2.927,'kiln',old,(2,0),-1)
        logstack(1.384,-2.633,.024,1.984)
        flue(-1.853,.686,4.882)
    batch('Town_SouthernGate')
    with frame(-58.5,-21.35,.074,3):
        cottage(7.733,4.906,3.564,'home',walls[1],(0,2))
        plots(2.36,-3.047,.03,2.251)
        with frame(-3.872,0,0,-90):
            sash(0,-.074,1.804,1.317,.976)
            hood(0,-.068,2.548,1.829,.431)
        apron(-.046,-2.926,-.021,7.39,.933)
        lane([(-1.738,-3.349,-.027),(-1.801,-4.223,-.017)],1.39,2,.483)
        footgarden(.407,-3.523,0,1.258)
    batch('Town_TeaCourt')
    with frame(-69.6,-19.91,.057,14):
        cottage(7.069,4.133,3.127,'tea',old,(0,0))
        rice_trays(1.512,-2.581,0,2.993,'828534')
        flue(2.032,.25,4.817)
        apron(-.015,-2.818,-.022,6.699,1.413)
        lane([(-1.536,-3.54,-.017),(-1.416,-4.501,-.006),(-1.543,-5.677,.037)],1.56,2)
        fence(1.899,-3.972,-.027,2.249)
        footgarden(2.085,-4.303,0,2.611)
        capwall(-3.55,-2.36,-.023,2.568,1.313,90)
        jar(-2.834,-2.612,.009,.871,terra)
        footgarden(-3.699,-3.234,0,1.919,88)
    with frame(-61.18,-29.21,.061,-6):
        cottage(6.14,3.604,3.197,'old',claywall,(0,2),1)
        plant(-2.417,-2.199,.02,1.376,jade)
        capwall(2.925,.981,0,2.143,1.613,90)
        apron(0,-2.316,-.02,5.969,1.024)
        lane([(.643,-2.847,-.016),(.691,-3.668,-.006),(.465,-4.653,.022)],1.359,2)
        fence(-1.994,-3.113,0,1.944)
        footgarden(-1.801,-3.416,0,2.341)
        with frame(-3.694,-.183,-.008):
            porchshed(0,0,0,1.764,2.939,2.253)
            logstack(0,-.83,.072,1.252)
        screenbamboo(2.528,-2.376,0,2.914,3)
    # Opposing facades around the lotus path. One tall return wall remains visible behind the pavilion.
    batch('Town_LotusCourt')
    with frame(-74.78,-33.7,.068,-9):
        cottage(6.816,4.027,4.824,'cedar',milk,(2,0))
        apron(0,-2.687,-.019,6.676,1.342)
        lane([(-1.49,-3.318,-.007),(-1.62,-4.68,.013)],1.53,2)
        capwall(3.402,-2.775,-.04,2.02,1.229,90)
        footgarden(2.808,-3.311,0,1.829)
        basket(1.66,-2.468,0,.338,.642)
    with frame(-84.88,-32.56,.063,-169):
        cottage(6.75,3.971,2.943,'store',old,(0,0),1)
        logstack(-1.683,-2.407,0,2.148)
        flue(-1.501,.334,4.728)
        apron(0,-2.543,-.019,6.68,1.163)
        footgarden(2.343,-3.122,0,1.757)
    with frame(-97.9,1.4,.062,28):
        cottage(7.291,4.314,3.232,'store',old,(0,2))
        bundle(2.551,-2.528,0,2.559)
        apron(0,-2.763,-.014,7.111,1.206)
        blind(.986,-2.605,2.485,1.799,1.559)
        rod((.077,-2.596,2.48),(1.949,-2.596,2.48),.054,joint,6)
        footgarden(-3.362,-3.052,0,1.59)
    with frame(-100.55,-11.02,.062,78):
        cottage(6.401,3.721,4.869,'porcelain',milk,(2,0))
        apron(0,-2.531,-.014,6.201,1.291)
        footgarden(2.512,-3.14,0,1.612)
        jar(1.333,-2.294,.023,.768,jade)
    # A small outbuilding on the sheltered side of the studio; the old south and bamboo doors stay open.
    batch('Town_PaperEaves')
    with frame(-80.51,8.09,.047,17):
        porchshed(-8.349,1.853,0,3.462,3.129,3.038)
        logstack(-9.401,1.533,.076,1.103)
        for j in range(4):bundle(-8.24+.407*j,1.419,.06,2.681-j*.097)
        box((8.94,.593,2.941),3.51,.186,.158,oak)
        hood(8.81,.613,3.313,3.887,1.109,smoke)
        for x in (7.062,10.538):box((x,-.253,1.545),.12,.124,3.081,timber)
    batch('Town_StoveWing')
    # A return roof over the former plain east kitchen wall, set back clear of the dog's tree.
    with frame(-44.785,5.182,2.421):
        hood(.338,1.233,3.505,4.154,1.791)
        for k in signs:
            x=.332+k*1.679
            box((x,-.341,1.632),.149,.172,3.251,oak)
            box((x,-.341,.217),.28,.27,.434,stone)
            rod((x,-.345,2.561),(x-k*.531,-.348,3.124),.065,joint,5)
        logstack(.628,.785,0,1.739)
        jar(-.762,.67,.042,.848,terra)
    flue(-45.747,9.47,10.028)
    # Small eaves over the bedroom grille, preserving the wicket and the central path.
    hood(-56.541,3.316,4.984,3.217,.946)
