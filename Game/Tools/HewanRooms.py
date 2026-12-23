"""Interior joinery, woven rush mats, hearth and sleeping alcove for the two cutaway sets."""
from HewanHouses import *

def rush(x,y,z,w,d,c,edge,inlay=True):
    # The warp runs lengthwise. A dyed hem and paired rows of little diamond knots run around it.
    box((x,y,z),w,d,.012,c)
    for k in signs:
        box((x+k*(w*.5-.062),y,z+.009),.124,d,.008,edge)
        box((x,y+k*(d*.5-.064),z+.011),w,.125,.008,edge)
        box((x+k*(w*.5-.168),y,z+.012),.023,d-.265,.007,sand)
        box((x,y+k*(d*.5-.164),z+.013),w-.277,.025,.006,sand)
        for j in range(int(w/.113)):
            xx=x+(j+.5)*.113-w*.5
            box((xx,y+k*(d*.5+.041),z-.002),.027,roll(.069,.154),.008,sand)
        if inlay:
            n=max(3,round((w-.639)/.36))
            for j in range(n):
                xx=x+(j+.5-n*.5)*(w-.479)/n;yy=y+k*(d*.5-.322)
                panel([(xx+u,yy+v,z+.012)for u,v in [(0,.088),(.147,0),(0,-.088),(-.147,0)]],edge)
                panel([(xx+u,yy+v,z+.014)for u,v in [(0,.04),(.062,0),(0,-.04),(-.062,0)]],sand)
    for i in range(int(d/.083)):
        yy=y-d*.5+.182+.083*i
        if yy<y+d*.5-.181:box((x,yy,z+.008),w-.413,.009,.002,'b69863')
def boarded(x,y,w,d,shade):
    box((x,y,.046),w,d,.015,'593c30')
    n=round(d/.501)
    for i in range(n):
        u=-w*.5
        while u<w*.5-.01:
            v=min(u+(roll(1.659,4.012) if u==-w*.5 else roll(3.12,5.496)),w*.5)
            if w*.5-v<.859:v=w*.5
            box((x+(u+v)/2,y+(i+.5-n*.5)*d/n,.061),v-u-.009,d/n-.006,.016,pick(shade))
            u=v
def joinery(x,y,span,yaw,posts=4,c=timber):
    with frame(x,y,0,yaw):
        box((0,0,3.296),span,.213,.293,c)
        box((0,-.075,3.088),span,.136,.079,pine)
        box((0,0,.281),span,.085,.462,'705340')
        for j in range(posts):
            u=(j/(posts-1)-.5)*(span-.159)
            box((u,-.053,1.734),.184,.199,3.448,c)
            box((u,-.051,.242),.281,.296,.427,basalt)
            for h,w in [(2.746,.25),(2.895,.34),(3.01,.51)]:box((u,-.087,h),w,w*.401+.113,.091,oak)
            for k in signs:
                if j+k<0 or j+k>=posts:continue
                rod((u,-.116,2.537),(u+k*.617,-.116,3.087),.073,c,5)
def portal(x,y,w,cloth=False):
    # An open timber transom stands above the walk-through height.
    for u in signs:
        xx=x+u*(w*.5+.074)
        box((xx,y,1.718),.215,.418,3.431,joint)
        box((xx,y,.313),.272,.486,.508,basalt)
        rod((xx,y,2.265),(xx-.525*u,y,2.848),.071,timber,6)
    for z in (2.849,3.309):
        box((x,y,z),w+.423,.311,.164,timber)
        box((x,y-.142,z-.053),w+.519,.098,.052,'c0905a')
    for j in range(9):
        knot((x+(j-4)*w/9,y,3.087),.163,oak)
    if cloth:
        for k in (-1,1):
            textile(x+k*w*.365,y-.247,2.845,w*.271,.574,indigo)

def scroll(x,y,z,w,h,flip=1):
    # Brushwork on rice paper: hazy mountain silhouettes, a red seal and a leaning sprig of bamboo.
    with frame(x,y,z,0):
        box((0,0,0),w,.056,h,'716046')
        box((0,-.046,0),w*.841,.045,h*.843,'dfcda6')
        for side in signs:rod((-w*.562,0,side*h*.5),(w*.562,0,side*h*.5),.048,umber)
        for q,c in enumerate(('b2af89','959c83','6a806e')):
            for j in range(5):
                a=w*(-.407+.151*j)
                pts=[(a,-.077-.009*q,-.309*h),(a+w*.104,-.077-.009*q,h*(roll(-.059,.127)-q*.093)),(a+w*.187,-.077-.009*q,-.309*h)]
                panel(pts,c)
        for j in range(6):
            u=(-.286+.067*j)*w*flip;v=-.32*h+.105*j*h
            rod((u,-.114,v),(u+.067*w*flip,-.114,v+.105*h),.012,'43574a',5)
            for k in signs:
                b=u+.121*k*w
                panel([(u,-.124,v),(b,-.124,v+.053*h),(b+.057*k*w,-.124,v+.132*h),(b-.056*k*w,-.124,v+.071*h)],'455e49')
        box((w*.303*flip,-.103,-h*.339),.096,.015,.124,red)
def spool(x,y,z,w,c):
    rod((x,y,z),(x,y,z+.337),w*.88,flax,10)
    for i in range(7):loop((x,y,z+.042+.04*i),w,.022,c,10)
    for h in (0,.319):vessel((x,y,z+h),[(0,w*1.131),(.018,w*1.131)],timber,10)
def stringrack():
    batch('Workshop_Spindles')
    # A wall bobbin rack, cotton skeins and bundles along the loom. No cross-room overhead beams.
    with frame(-14.453,-4.31,.059,90):
        box((0,0,1.894),3.694,.135,1.76,timber)
        for j in range(7):
            x=(j-3)*.472
            rod((x,0,2.396),(x,-.442,2.396),.042,pine,6)
            c=pick((sand,flax,'e8ddc9','cfac78'))
            for v in range(3):
                path=[(x+.134*sin(tau*i/22),-.282-.035*v,1.893+.552*cos(tau*i/22))for i in range(23)]
                sweep(path,.026,c,5)
            box((x,-.323,1.683),.311,.186,.049,red if j%3==2 else 'b08750')
    for j in range(5):
        spool(-9.988,-4.81+.259*j,1.232,.108,(flax,jade,flax,indigo,red)[j])
    basket(-10.867,-5.856,.105,.359,.506,False)
    for i in range(3):bead((-10.9+.209*cos(i*2.1),-5.865+.204*sin(i*2.1),.561),.159,flax,n=9)
    # Partly opened roll with hand-cut silk bands.
    rod((-11.03,-.875,.226),(-10.012,-.875,.226),.147,flax,10)
    for u in (-10.91,-10.367):rod((u,-.875,.226),(u+.053,-.875,.226),.15,indigo,10)
def atelier():
    batch('Workshop_SouthSill')
    # Two low cutaway sections stop at the door's surveyed 9.6 and 12.4 metre jambs.
    for lo,hi in [(-15,9.6),(12.4,15)]:
        x=(lo+hi)*.5;w=hi-lo
        box((x,-9.87,.411),w,.269,.833,claywall)
        box((x,-9.87,.125),w,.325,.239,basalt)
        box((x,-9.87,.851),w,.346,.109,timber)
        box((x,-9.87,.938),w,.381,.083,oak)
        n=round(w/2.913)
        for j in range(n+1):
            u=lo+.074+(w-.148)*j/n
            box((u,-9.876,.512),.156,.362,1.021,joint)
            box((u,-9.881,1.006),.214,.421,.097,timber)
    # Replace the old one-piece trim which also ran across the removed high wall.
    for x,y,w,d in [(0,9.864,30.014,.331),(-14.881,0,.361,19.851),(14.881,0,.361,19.851)]:
        box((x,y,3.471),w,d,.105,joint)
    batch('Workshop_Joinery')
    joinery(0,9.623,29.793,0,7)
    joinery(14.637,0,19.713,-90,5)
    joinery(-14.637,-2.39,14.849,90,4)
    # Thresholds are on the actual west and south door axes, never at room centre.
    with frame(-14.883,6.5,0,90):portal(0,0,2.801)
    # Work islands leave wide bands of quiet floor at the central turn.
    rush(-10.379,-3.146,.087,3.735,5.752,'48716a','254948')
    rush(.647,6.693,.089,6.031,3.656,'c7a572','885738',False)
    rush(2.272,-4.592,.089,7.241,3.834,'c78e5a','702e24')
    rush(11.876,.988,.081,2.751,4.067,'86977a','435853',False)
    rush(12.082,6.493,.083,3.267,2.67,'b5956c','604f3e',False)
    for dx,dz,c in [(-.287,-3.581,'8d3727'),(.632,-3.727,'415546')]:
        p=V((dx,dz,.953))
        vessel(p,[(0,.143),(.076,.211),(.127,.214),(.137,.166)],joint,12)
        bead(p+V((0,0,.117)),.172,c,.132,n=12)
    for i in range(5):
        xx=2.258+.287*i
        box((xx,-3.653,.967),.227,.719,.054,('82362b','d1ad64','585044','8e4b3b','314767')[i])
    with frame(14.427,1.834,.044,-90):
        box((0,0,1.916),3.324,.126,1.903,timber)
        for j,c in enumerate(('a8402b','debd68','507255','37465c')):
            xx=(j-1.5)*.752
            box((xx,-.097,1.95),.638,.099,1.61,c)
            for k in range(10):box((xx+.051*(k-4.5),-.153,1.909),.039,.031,1.29,'b8a064')
            for k in range(4):box((xx,-.173,1.444+.327*k),.509,.023,.031,flax)
    # Double rack on the wet side, with several newly lacquered slats clipped to it.
    with frame(14.269,-6.458,.063,-90):
        for j in range(2):
            x=-.81+j*1.71
            box((x,0,1.749),1.526,.128,2.242,indigo if j else '7b382b')
            for k in range(28):box((x,-.09,.834+k*.067),1.367,.073,.05,'b88042' if j else 'a96c38')
            for k in (-1,0,1):box((x+.558*k,-.14,1.751),.034,.024,1.821,sand)
        rod((-1.936,-.076,2.946),(1.936,-.076,2.946),.093,timber,8)
    # A bamboo cradle behind the stock table and a tied bundle of sample slats.
    with frame(-4.931,8.05,.069):
        basket(-1.615,.279,0,.352,.561,False)
        for i in range(7):
            xx=-1.83+.068*i
            rod((xx,.261,.124),(xx+.056*i,.226,1.328+.156*sin(i)),.026,'d3ac64',5)
    with frame(8.841,9.069,.059):
        for i,c in enumerate((old,jade,slate)):textile(-.81+.921*i,0,2.763,.763,1.323+i*.224,c)
        rod((-1.332,0,2.799),(1.47,0,2.799),.053,oak)
        for i in range(5):
            rod((-1.74,0,.189+i*.173),(1.42+roll(-.226,.216),0,.189+i*.173),.083,pick(('778444','818e4b','af9c57')),7)
    stringrack()
    scuff(-1.734,4.861,.115,12)
    scuff(-9.27,-1.132,.112,16)
    # Keep the three trial samples readable from the walk-in camera.
    for j in range(3):
        x=-11.37+j*.498
        wheel(x,9.165,1.218,.277,'915a2f',.042)
        wheel(x,9.162,1.218,.235,split,.031)
    with frame(-14.358,3.742,1.926,90):scroll(0,0,0,1.293,2.162)

def homestead():
    batch('Home_TimberFloors')
    timberfloor=('94643f','935f3b','9b6b47','a16c45','a97046')
    boarded(0,0,17.551,13.62,timberfloor)
    boarded(-2,-12.498,9.524,10.597,('8b5a41','906045','8f5b40','946543'))
    # Offset cool flagstones in the kitchen.
    box((0,10.855,.049),11.487,7.88,.021,'625144')
    for j in range(10):
        x=-5.734
        while x<5.73:
            nx=min(5.734,x+(.612 if x==-5.734 and j%2 else 1.278))
            if nx>5.49:nx=5.734
            box(((nx+x)*.5,7.331+.784*j,.065),nx-x-.012,.774,.025,pick(('aca081','b3a58a','b0a486','a89c84')))
            x=nx
    batch('Home_MainHall')
    joinery(-5.384,6.577,6.718,0,3)
    joinery(5.384,6.577,6.718,0,3)
    for k in signs:joinery(8.622*k,0,13.51,-90*k,4)
    portal(0,6.845,4.006,True)
    portal(-2,-6.835,2.796)
    # Faded hand-braided rug. Leave both doors unframed at ground height.
    rush(.031,-.13,.086,5.954,5.272,'b98056','784232')
    for k in signs:
        with frame(k*8.508,-.283,0,-90*k):
            scroll(.346,-.062,1.934,1.564,2.318,k)
            for u in signs:sash(3.693*u,-.112,1.876,1.91,1.551,'b78344',.422,False)
            if k==1:
                with frame(-4.591,-.217,.081):
                    plant(.516,-.216,0,1.243,jade,False)
                    jar(-.371,0,0,.813,terra)
    # Carved sideboard, enamel thermos and a pair of cups in their own little niche.
    box((6.397,4.883,.6),1.647,.077,1.039,joint)
    plank((6.4,5.186,1.133),1.736,.709,.108,pine)
    for i in signs:
        plank((6.403+i*.389,4.818,.622),.716,.076,.857,'8d5a37')
        wheel(6.402+i*.184,4.757,.626,.066,gold,.011)
    vessel((6.831,5.069,1.181),[(0,.139),(.47,.152),(.522,.107),(.588,.087)],'783124',14)
    loop((6.831,5.069,1.66),.142,.02,gold,12)
    for j in range(2):
        vessel((6.111+j*.251,5.145,1.189),[(0,.063),(.151,.092),(.164,.073),(.103,.062)],porcelain,12)
    for k in (1,-1):
        xx=.761*k
        vessel((xx,-.291,.862),[(0,.079),(.076,.152),(.091,.145),(.03,.077)],porcelain,12)
        loop((xx,-.291,.939),.151,.007,indigo,14)
        for j in range(2):rod((xx+.181+.046*j,-.499,.868),(xx+.164+.045*j,-.123,.867),.012,joint,5)
    # Bamboo fans on hooks by the entry bench.
    for i in range(2):
        x=3.077; y=6.317; z=1.557+i*.742
        for radius in (.301,.251,.204,.151,.096):wheel(x,y,z,radius,split,.024)
        rod((x,y,z-.453),(x,y,z+.111),.034,oak,5)
    batch('Home_Kitchen')
    joinery(0,14.604,11.5,0,4)
    for k in signs:joinery(k*5.612,10.786,7.61,-90*k,3)
    # A carved sink with a short spout and its own waste board.
    box((1.594,13.561,.93),1.203,.641,.116,basalt)
    box((1.594,13.561,.991),.996,.438,.016,'62827d')
    for u in signs:
        box((1.594+.568*u,13.561,1.009),.091,.664,.166,stone)
        box((1.594,13.561+.291*u,1.009),1.061,.079,.166,stone)
    sweep([(1.813,13.888,1.081),(1.813,13.888,1.323),(1.813,13.809,1.398),
           (1.813,13.612,1.401),(1.813,13.566,1.31)],.031,'9e7546',7)
    for x,c,h in [(-3.576,jade,.517),(-3.958,terra,.296),(2.616,terra,.431)]:
        jar(x,13.522,.913,h,c)
        bead((x,13.522,.916+h),h*.238,timber,.261,n=10)
    rod((-4.941,14.218,2.233),(-3.411,14.218,2.233),.037,timber,7)
    for x,c,yy in [(-4.772,ash,1.531),(-4.325,pine,1.626),(-3.863,oak,1.445)]:
        rod((x,14.193,2.245),(x,14.132,yy),.035,c,7)
        bead((x,14.129,yy),.134,c,1.312,n=10)
        wheel(x,14.162,2.205,.058,gold,.013)
    # Limewashed firebox with a sooted flue and warm embers.
    for xx in (-2.906,-1.506):box((xx,13.405,.501),.241,.883,.928,'877862')
    box((-2.203,13.127,.414),1.31,.133,.521,'352924')
    for i in range(4):
        rod((-2.612+.241*i,13.261,.261),(-2.622+.245*i,12.992,.312),.101,'50342c',6)
        bead((-2.615+.24*i,13.008,.358),.062,'c75425',.663,0,.834,n=7)
    for i in signs:
        box((-2.214+i*.692,13.326,.511),.262,.748,.873,'b49c79')
        box((-2.214+i*.692,13.313,.206),.29,.77,.207,'826f57')
        wheel(-2.214+i*.464,13.531,1.146,.105,ash,.024)
    box((-2.201,12.941,.791),1.681,.244,.217,'927a61')
    for k in range(4):
        box((-2.24,14.279,1.164+k*.409),1.574-.219*k,.619,.432,'9c8775')
        box((-2.24,14.252,1.323+k*.409),1.594-.228*k,.681,.057,'645544')
    box((-2.228,14.266,3.026),.63,.653,.929,'725c4e')
    for u in (1.119,2.583,3.919):
        box((u,13.211,.475),1.309,.12,.804,oak)
        box((u,13.108,.471),1.141,.085,.698,timber)
        bead((u,13.052,.685),.048,gold,n=7)
    # Cloves and dry peppers hung on the wall by the stove. Keep the wash basin uncovered.
    rod((2.064,14.059,2.686),(4.22,14.059,2.686),.047,timber)
    for j in range(5):
        x=2.33+j*.42
        rod((x,14.052,2.678),(x,14.052,2.001),.017,split,5)
        for i in range(7):
            p=V((x+.063*cos(i*2.4),14.028+.06*sin(i*2.412),2.544-.106*i))
            if j%2:bead(p,.104,'efe0bd',1.15,n=6)
            else:sweep((p,p+V((.094*cos(i),-.047,-.137)),p+V((.152*cos(i),-.058,-.264))),[.045,.074,.011],pick(('bd3921','8a3022','bb431d')),7)
    with frame(4.166,11.204,.071,-90):
        box((0,0,1.094),2.558,.221,2.212,joint)
        for j in range(3):
            box((0,-.225,.497+.652*j),2.578,.461,.093,pine)
            for k in range(4):
                jar(-.908+k*.604,-.243,.547+.655*j,roll(.318,.526),pick((jade,terra,old,ash)))
    with frame(-5.167,10.554,.074,90):
        logstack(0,0,0,2.36)
        box((0,0,1.045),2.61,.988,.165,oak)
        for i in signs:basket(.554*i,0,1.122,.363,.465,False)
        sash(0,.397,2.221,1.634,.947,'bd935e',.445,False)
    rush(.184,11.644,.092,3.765,1.528,'a0844d','705335',False)
    batch('Home_Cot')
    joinery(-4.997,-7.398,3.372,0,2)
    joinery(1.042,-7.398,3.231,0,2)
    joinery(-6.598,-12.376,10.21,90,4)
    joinery(2.605,-12.376,10.21,-90,4)
    with frame(1.043,-12.148,.054,-90):
        for i in signs:
            xx=i*.544
            plank((xx,-.044,1.118),1.042,.173,2.102,'734836')
            for zz in (.666,1.655):plank((xx,-.139,zz),.896,.083,.846,oak)
            wheel(i*.161,-.192,1.197,.075,gold,.014)
        box((0,.163,2.229),2.351,.962,.128,joint)
        for j in range(3):
            plank((-.462,.173,2.344+j*.146),1.083,.696,.166,('776962','457471','475e7c')[j],.052)
        jar(.626,.193,2.294,.484,ash)
    # Wood bed canopy with tied indigo drapes, open toward the approach and camera.
    for i in signs:
        x=-2+1.168*i
        for y in (-13.259,-16.535):
            box((x,y,1.211),.092,.093,2.377,joint)
            bead((x,y,2.455),.091,oak,n=7)
        box((x,-14.881,2.307),.107,3.384,.147,timber)
        for j in range(3):
            textile(x+(j-1)*.091,-13.301,2.311,.119,1.368,indigo if j!=1 else '3a6377')
        box((x,-13.328,1.111),.343,.174,.077,split)
    box((-2,-13.253,2.327),2.429,.119,.188,oak)
    textile(-2,-13.308,2.387,2.454,.316,'314a69')
    rush(-2.016,-11.556,.088,3.328,2.327,'7d8d83','365152',False)
    with frame(-6.442,-9.617,1.889,90):scroll(0,0,0,1.222,2.167,-1)
    scroll(1.108,-7.519,1.983,1.269,2.154)
    vessel((-3.614,-15.985,.726),[(0,.133),(.036,.163),(.257,.063),(.369,.148)],timber,10)
    bead((-3.614,-15.985,1.163),.136,'ffb463',1.56,0,.714,n=9)

# Interior cutaways end at the door sills. The village and its yards belong to Town.
def furnish():
    rng.seed(1543)
    atelier()
    homestead()
