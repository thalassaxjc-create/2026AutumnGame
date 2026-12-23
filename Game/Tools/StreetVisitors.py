"""Visitors to North Street. Rebuild with Blender 5.1 -b -P Tools/StreetVisitors.py -- <work dir>.
Uses the palette brush and the Idle/Talk rig of the Riverside cast, with a separate dye atlas.
"""
import sys,bpy,math
from pathlib import Path
from math import tau,sin,cos
sys.path.insert(0,str(Path(__file__).resolve().parent))
import RiversideVillagers as loom
from RiversideVillagers import (configure,face,ear,hairline,arm,feet,torso,neck,bind,
    extra,side,rope,line,hoop,patch,blush,iris,ball,loft,oval,stud,leaf,seam,ink,eye,
    gold,cream,white,eyelid,dry_stroke,SIDES)
if '--staging' not in sys.argv:loom.OUT=Path(__file__).resolve().parents[1]/'Assets/Resources/StreetVisitors'
loom.OUT.mkdir(exist_ok=True,parents=True)
loom.WORK=loom.WORK/'NorthStreet';loom.WORK.mkdir(parents=True,exist_ok=True)
def visitor(who):
    xu=who=='MadamXu';wang=who=='AhWang';clerk=who=='Clerk';silk=who=='Collector'
    idx=['MadamXu','AhWang','Clerk','Collector'].index(who)
    top=[187,276,295,251][idx]
    chin=706
    sleeve=[(84,769,-3),(144,888,9),(170,1008,33)]
    if clerk:sleeve=[(84,769,-3),(128,878,-5),(133,984,-42)]
    if silk:sleeve=[(103,764,1),(169,886,14),(172,972,56)]
    configure(0,top,1224,chin,978,66,1183,sleeve)
    cloth=['40867a','a44030','435874','623555'][idx]
    trim=['e8b669','543b35','b6c5c6','d69548'][idx]
    cole=['f7c4a0','d6986d','ecc39e','e1aa7d'][idx]
    hair=['412f3d','302931','24263b','47302b'][idx]
    hue=['7b565c','594140','454b66','755342'][idx]
    w=[203,210,189,224][idx]
    prof=[(309,40,48),(332,122,120),(381,w*.837,169),(451,w*.958,189),(511,w,198),
          (583,w,193),(641,w*.96,167),(684,w*.81,126),(700,w*.54,83),(706,60,43)]
    f=face(prof,cole,[.83,.68,.76,.74][idx])
    fringe=[(-230,606),(-189,545),(-162,463),(-104,423),(-28,397),(16,379),(84,428),(165,457),(208,564)]
    if wang:fringe=[(-225,575),(-169,473),(-26,425),(82,433),(158,473),(219,555)]
    hairline(prof,fringe,603,hair,hue,4)
    for s in SIDES:
        ear((w+5)*s,594,s)
        x=s*(w*.515); y=554
        blush(f,s*w*.68,615,33 if not xu else 46,['ef9a78','cf7953','e8a482','d98c64'][idx])
        if xu:
            line(f,[(x-39,555),(x-18,529),(x+7,525),(x+32,542),(x+44,562)],[1,7,7,5,1],eye,9)
            line(f,[(x+15*s,535),(x+39*s,540),(x+53*s,530)],[3,5,.8],eye,11)
            ball(((w+20)*s,629,22),(12,19,11),'57ad98')
            stud(((w+20)*s,613,22),7,gold)
        else:
            eyelid(s,x,y,f(x,y))
            width=26 if silk else 30
            iris(f,x,y,width,32 if silk else 42,['','994e25','518687','9e7431'][idx],hair,'efc672',.06*s)
            y0=524 if silk else 516
            extra('lash'+side(s),(x,y0,f(x,y0)),(x,y0-24,f(x,y0)))
            line(f,[(x-37*s,y0+15),(x-21*s,y0+1),(x+10*s,y0-3),(x+40*s,y0+5)],[2,6,7,1],eye,18)
            bind('head')
        if clerk:
            hoop((x,559,212),61,5,'463d40',.87)
            line(213,[(x-45,552),(x-28,532)],[4,1],white,4)
            rope([(x+s*58,552,209),(s*178,544,148),(s*198,566,22)],4,'463d40')
        extra('brow'+side(s),(x,476,f(x,476)),(x,449,f(x,476)))
        delta=16 if wang else (-11 if clerk or xu else 5)*s
        line(f,[(x-40*s,474+delta),(x-9*s,467),(x+21*s,464-delta),(x+46*s,471-delta)],
             [6,9,6,1] if not wang else [15,13,9,1],hair,10)
        bind('head')
    if clerk:
        line(215,[(-43,553),(-12,548),(12,548),(43,553)],4,'463d40',0)
        rope([(-109,355,60),(-70,341,110),(24,362,133),(112,432,171)],[55,70,55,1],hair,18,4)
        dry_stroke(f,[(-80,357),(18,374),(90,414)],5,hue,21)
        # A brush rather than another cap.
        rope([(178,599,37),(201,450,41),(206,375,40)],[7,9,7],gold)
        rope([(206,378,40),(208,357,39),(215,326,40)],[9,12,.5],ink)
    if xu:
        ball((-43,270,-39),(118,81,93),hair,28,15,.8)
        rope([(-191,347,-22),(-24,269,5),(141,220,12)],[4,7,10],'aa623e')
        for j in range(4):
            a=tau*j/4
            ball((142+sin(a)*19,219+cos(a)*19,17),(15,17,9),'f6c56e')
        stud((142,218,29),10,'ad4630')
        for s in SIDES:
            rope([(11,371,117),(s*80,382,151),(s*155,426,129),(s*197,549,76)],
                 [25,42,41,2],hair,18,4)
            rope([(s*188,475,63),(s*187,578,91),(s*170,668,81),(s*197,728,53)],
                 [14,20,15,1],hair,14,4)
            dry_stroke(f,[(22*s,342),(72*s,350),(119*s,364)],5,hue,23)
    if wang:
        for s in SIDES:
            rope([(92*s,367,42),(161*s,321,49),(224*s,297,20)],[51,43,1],hair,16,3)
        rope([(57,353,53),(-7,296,66),(-56,278,64)],[75,23,1],hair,18,4)
        band=loft([(379,198,186),(394,211,204),(421,222,211),(449,218,201)],'b3402c',.94,42)
        line(band,[(-179,439),(-80,431),(15,434),(100,428),(199,417)],2.6,gold,5,4)
        for x in (-33,0,33):patch(band,[(x-9,405),(x,393),(x+9,405),(x,419)],cream,6)
        ball((-213,416,-57),(33,31,24),cloth,17,9)
        for j in (-1,1):
            rope([(-213,416,-57),(-260,412+j*24,-59),(-304,460+j*41,-67)],[17,24,.7],cloth,11,3)
        for j in (-1,1):
            dry_stroke(f,[(128+j*11,585),(146+j*11,607),(149+j*11,619)],2,'92492e',11)
    if silk:
        cap=loft([(257,49,40),(268,124,109),(305,183,161),(379,222,209),(432,229,213)],'332731',.91,48)
        h=loft([(403,230,215),(419,233,217),(446,230,211)],cloth,.91,48)
        for y in (406,442):line(h,[(-193,y),(-80,y+3),(52,y+1),(190,y)],3,trim,6)
        for s in SIDES:
            line(cap,[(s*34,262),(s*83,302),(s*119,355),(s*128,406)],1.6,hue,5)
            rope([(0,614,198),(36*s,614,193),(68*s,637,189),(99*s,617,175)],[10,17,10,.8],hair,14,4)
        ball((0,419,222),(28,28,10),gold)
        ball((0,419,232),(19,21,8),'52967c')
    for s in SIDES:
        feet(s,s*66,1183,54,hair,('29384b' if not xu else '345952'),953,57)
        arm(s,loom.arms[s],[34,43,46] if not silk else [43,55,54],cloth,trim,29)
    neck(712,cole)
    half=131 if silk else 103
    g=torso([(710,57,56),(739,half*.91,74),(789,half,83),(885,half+2,95),
             (931,half+4,99),(991,half+13,102),(1010,half+11,101)],cloth,.87,.01)
    if xu:
        line(g,[(-66,733),(-13,785),(61,846),(76,922)],[6,8,6,2],trim,6,4)
        line(g,[(55,735),(23,760),(-8,789),(-46,841),(-91,925)],9,trim,8,4)
        for j in range(3):
            leaf(g,-37-j*13,844+j*24,6,14,.56,cream,12)
        dry_stroke(g,[(91,875),(67,900),(37,912)],3,'245953')
    if wang:
        # Open collar, knotted brick-red scarf, rough cuffs and reinforced seams.
        patch(g,[(-46,724),(39,725),(9,794)],'ebcd96',4,3,(1,750))
        rope([(-70,739,58),(-5,785,109),(82,731,52)],[18,27,19],'c25133',18,4,.75)
        rope([(-11,780,112),(-51,809,126),(-77,878,81)],[20,19,2],'c25133',14,4)
        ball((-19,781,130),(23,19,12),'d97e40')
        line(g,[(39,819),(19,870),(16,928)],3.5,trim,4)
        seam(g,(65,837),(61,908),7,'e8aa65',7)
        for j in range(2):
            dry_stroke(g,[(-92,864+j*14),(-66,902+j*9),(-27,923+j*6)],3,'772d25',6)
    if clerk:
        loft([(700,57,58),(706,60,60),(739,67,67),(745,70,68)],'24394c',.89,22)
        line(g,[(-6,736),(-7,816),(-6,928)],5,'2b3c53',6)
        for j in range(4):
            y=769+j*42
            line(g,[(-29,y),(-4,y+1),(25,y)],3,trim,8,1)
            stud((23,y,g(23,y)+10),5,cream)
        seam(g,(49,829),(81,822),6,trim,5)
        line(g,[(50,836),(50,883),(77,888),(83,833)],[1,2,2,1],'35445b',6,2)
    if silk:
        line(g,[(-57,735),(-19,775),(4,793)],[16,14,9],trim,6)
        line(g,[(57,734),(26,776),(-38,816),(-88,906),(-92,954)],17,trim,9)
        line(g,[(57,734),(26,776),(-38,816),(-88,906),(-92,954)],6,'8f503c',22)
        for j in range(3):
            oval(g,41+j*23,873-25*sin(j*1.5),7,7,gold,5,2,n=10)
        dry_stroke(g,[(7,881),(30,880),(66,863),(99,885)],2,'c58253',6)
    bind('pelvis')
    loft([(928,half+11,106),(936,half+12,109),(974,half+12,109),(978,half+10,108)],hair,.88)
    if wang:
        rope([(39,944,100),(68,1002,127),(116,1073,121)],[19,22,11],trim,12,3,.56)
        ball((38,951,114),(21,16,11),trim)
    else:
        skirt=loft([(970,half+16,109),(1001,half+19,112),(1105,half+30,116),(1136,half+31,114)],'255554' if xu else cloth,.87,40,fold=.014)
        seam(skirt,(-111,1110),(111,1110),7,trim,18)
        if xu:
            for x,y in ((45,1049),(78,1072),(89,1027)):
                for j in range(5):
                    a=tau*j/5
                    oval(skirt,x+10*cos(a),y+10*sin(a),5.3,6,'fff0bd',7,1,n=9)
                oval(skirt,x,y,4,4,gold,8,1,n=8)
        if clerk:
            # Seal and folded list tucked in the sash.
            patch(116,[(10,922),(79,907),(96,1013),(23,1024)],cream,4,3,(48,956))
            for x in (27,35,45,52):line(125,[(x,943),(x+6,979)],1,hair,1,1)
            oval(126,72,991,9,9,'ba3927',2,1,e=.25,n=12)
        if silk:
            for dx in (-93,-36,22):
                dry_stroke(skirt,[(dx-17,1079),(dx,1061),(dx+18,1079),(dx,1097),(dx-17,1079)],3,trim,8)
            ball((91,1021,111),(41,51,24),'904257',18,12,.69)
            rope([(74,955,101),(95,981,127),(109,994,138)],5,gold)
            hoop((92,1023,137),18,4,gold)
            stud((92,1023,137),6,gold)
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps=30
    m=bpy.data.materials.new('StreetDyes');m.use_nodes=True
    actors=[]
    for idx,(id,pose) in enumerate((('MadamXu',4),('AhWang',2),('Clerk',0),('Collector',6))):
        rig=loom.create(id,lambda:visitor(id),pose,m)
        rig.location.x=(idx-1.5)*1.66
        actors.append(rig)
    loom.atlas(m);loom.studio(actors)
if __name__=='__main__':main()
