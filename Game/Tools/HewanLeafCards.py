"""Blender 4.5+. Run from Game: blender -b --factory-startup -t 2 -P Tools/HewanLeafCards.py
Re-export an edited blend: blender -b <file.blend> -t 2 -P Tools/HewanLeafCards.py -- --export
Templates are in local Z-up space. Blender's meshes and Unity consume the same loop normals and AO.
"""
import bpy, math, random, sys, struct
from pathlib import Path
from math import sin, cos, sqrt, pi, tau
from mathutils import Vector as V, geometry
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
DEST = ROOT / "场景设计" / "面片树"
MASK = ROOT / "Assets/Resources/Rendering/HewanLeafMask.png"
PACK = ROOT / "Assets/Editor/Rendering/HewanLeafCards.bytes"
TYPES = ("Leader", "Lateral", "Fork", "Hillside", "Spire", "Fan")
Z = V((0, 0, 1))
SUN = V((.72, -.39, .77)).normalized()
UV = [(0,0), (1,0), (1,1), (0,1)]
def rgb(h):
    def lin(x):
        x = int(x,16)/255
        return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
    return tuple(lin(h[i:i+2]) for i in (0,2,4))+(1,)
def sat(x): return max(0., min(x, 1.))
def unit(h,a): return V((sqrt(max(0,1-h*h))*cos(a),sqrt(max(0,1-h*h))*sin(a),h))
def axes(n):
    u = n.cross(Z if abs(n.z)<.94 else V((0,1,0))).normalized()
    return u, n.cross(u)
def collection(label):
    c = bpy.data.collections.new(label)
    scene.collection.children.link(c)
    return c
def mesh_object(name, verts, faces, group):
    m = bpy.data.meshes.new(name)
    m.from_pydata(verts, [], faces)
    m.update()
    ob = bpy.data.objects.new(name,m)
    group.objects.link(ob)
    return ob
def export():
    # One record per quad corner, including split normals and hand-edited UVs.
    out = bytearray(b'HLC1' + struct.pack('<I', len(TYPES)))
    for name in TYPES:
        m = bpy.data.meshes['Template.'+name]
        color = m.color_attributes['LeafData']
        if color.domain != 'POINT' or any(p.loop_total!=4 for p in m.polygons):
            raise ValueError(name+': keep untriangulated cards and POINT colours.')
        out.extend(struct.pack('<I', len(m.polygons)))
        for loop in m.loops:
            i=loop.vertex_index
            p=m.vertices[i].co
            n=m.corner_normals[loop.index].vector
            tex=m.uv_layers.active.data[loop.index].uv
            packed=[round(sat(x)*255) for x in color.data[i].color]
            out.extend(struct.pack('<8f4B', p.x,p.z,p.y, n.x,n.z,n.y, *tex, *packed))
    if not PACK.exists() or PACK.read_bytes()!=out: PACK.write_bytes(out)
    print('Card library:', PACK, len(out), flush=True)

# Ellipsoids are kept as a single editable multi-sphere guide, hidden in the beauty pass.
def make_guide(name, lobes):
    verts, faces = [], []
    for center,extent in lobes:
        rows=[]
        for j in range(17):
            row=[]
            for k in range(32 if j not in (0,16) else 1):
                n=unit(cos(j*pi/16), k*tau/32)
                row.append(len(verts)); verts.append(center+V([n[i]*extent[i] for i in range(3)]))
            rows.append(row)
        for a,b in zip(rows,rows[1:]):
            for k in range(32):
                v=(a[k%len(a)], b[k%len(b)], b[(k+1)%len(b)], a[(k+1)%len(a)])
                v=list(dict.fromkeys(v))
                faces.append(v[:3])
                if len(v)==4: faces.append([v[0],v[2],v[3]])
    obj=mesh_object('Normal source.'+name,verts,faces,guides)
    obj.display_type='WIRE'
    for p in obj.data.polygons: p.use_smooth=True
    normals=[v.normal.copy() for v in obj.data.vertices]
    bvh=BVHTree.FromPolygons(verts,faces,all_triangles=True)
    def sample(p):
        hit,_,fi,_=bvh.find_nearest(p)
        i,j,k=faces[fi]
        return geometry.barycentric_transform(hit,verts[i],verts[j],verts[k],
                                               normals[i],normals[j],normals[k]).normalized()
    return sample

def bake(verts,faces,normals):
    # Deterministic cosine sampling. Continue through empty texels, skip the originating card.
    # The foliage mask is read directly from the packed Blender image.
    bvh=BVHTree.FromPolygons(verts,faces)
    frames=[]
    for a,b,c,d in faces:
        u,v=verts[b]-verts[a], verts[d]-verts[a]
        frames.append((verts[a],u/u.length_squared,v/v.length_squared))
    directions=[unit(sqrt(1-(j+.5)/80),j*2.39996323) for j in range(80)]
    result=[]
    for i,(p,n) in enumerate(zip(verts,normals)):
        u,v=axes(n)
        total=0.
        for s in directions:
            d=u*s.x+v*s.y+n*s.z
            start=p+d*.006
            for bounce in range(12):
                hit,_,fi,dist=bvh.ray_cast(start,d,1.65)
                if hit is None: break
                if fi!=i//4:
                    origin,x,y=frames[fi]
                    q=hit-origin
                    tx=int(sat(q.dot(x))*(w-1))
                    ty=int(sat(q.dot(y))*(h-1))
                    if pixels[(ty*w+tx)*4]>.44:
                        total+=1.-.40*sat((hit-p).length/1.65)
                        break
                start=hit+d*.001
        result.append(sat(1-total/len(directions)))
    return result

def template(index, lobes, counts):
    name=TYPES[index]
    rng=random.Random(8269+index)
    randomf=rng.uniform
    verts,faces,normal,colors=[],[],[],[]
    lobes=[(V(p),V(s)) for p,s in lobes]
    sample=make_guide(name,lobes)
    for layer,((center,extent),amount) in enumerate(zip(lobes,counts)):
        # Retain the silhouette. Fill windows from the inside with a separate
        # low-discrepancy set of crossing cards, biased toward the branch fork.
        extra=(5 if layer==0 else 2) if index==3 else (9 if layer==0 else 4)
        fill=random.Random(17401+index*47+layer)
        for j in range(amount+extra):
            inner=j>=amount
            randomf=fill.uniform if inner else rng.uniform
            radial=unit(1-2*((j-amount if inner else j)+randomf(.23,.77))/(extra if inner else amount),
                        j*2.39996323+layer*1.67+index*.95)
            r=randomf(.15,.48) if inner else randomf(.58,1.00) if j%5 else randomf(.27,.59)
            pos=center+V([radial[i]*extent[i]*r for i in range(3)])
            u,v=axes(radial)
            a=randomf(0,tau)
            side=u*cos(a)+v*sin(a)
            card_n=(radial*randomf(.36,.94)+radial.cross(side)*randomf(-1.18,1.18)).normalized()
            if inner:
                # Use opposing slants to avoid looking through an entire stack at once.
                card_n=unit(.38 if j%2 else -.57, j*2.39996323+index*.70)
                side=card_n.cross(Z).normalized()
            up=card_n.cross(side)
            size=(1.20 if index==3 else (.97 if layer==0 else .82))*randomf(.86,1.12)
            if inner: size*=1.09
            breadth=size*randomf(.85,1.14)
            tone=randomf(.13,.87)
            root=len(verts)
            for x,y in UV:
                p=pos+side*((x-.5)*breadth)+up*((y-.5)*size)
                verts.append(p)
                # Smooth nearest-surface normal transfer. The card's original flat normal
                # only sets its physical orientation, never the diffuse lighting.
                field=sample(p)
                local=(p-center).normalized()
                if field.dot(local)<-.1: field=local
                n=(field*.48+local*.10+p.normalized()*.62+Z*.12).normalized()
                normal.append(n)
                colors.append([1.,sat(.15+.23*p.length+.11*p.z),tone,1.])
            faces.append(tuple(range(root,root+4)))
    visibility=bake(verts,faces,normal)
    obj=mesh_object('Template.'+name,verts,faces,masters)
    # The six masters and their guides share a front-view editing layout.
    # Linked instances and the Unity exporter use local coordinates only.
    obj.location = ((index % 3 - 1) * 2.65, -2.1, 4.18 - 2.48 * (index // 3))
    obj.show_name = True
    guides.objects['Normal source.' + name].location = obj.location
    m=obj.data
    for f in m.polygons: f.use_smooth=True
    m.normals_split_custom_set_from_vertices(normal)
    uv=m.uv_layers.new(name='LeafMask')
    for l in m.loops: uv.data[l.index].uv=UV[l.vertex_index%4]
    attr=m.color_attributes.new(name='LeafData',type='FLOAT_COLOR',domain='POINT')
    for i,c in enumerate(colors):
        c[0]=visibility[i]
        attr.data[i].color=c
    m.materials.append(leaves)
    obj['channels']='R = baked AO visibility, G = breeze, B = tint, A = reserved'
    print(name,len(faces),'cards. AO min/mean/max:',min(visibility),sum(visibility)/len(visibility),max(visibility),flush=True)
    return m

# Cycles look development. The Unity version uses temporal coverage; this offline
# preview integrates the same coverage with transparent camera rays.
def foliage_material(flower=False):
    name = "Peach" if flower else "Willow"
    mat=bpy.data.materials.new(name + " | sunlight · two shadows · AO")
    mat.use_nodes=True
    mat.use_fake_user=flower
    # Same four stops and green-leaf softness as HuiOrchardPaint.
    local, mid, dark, inner = (("f6bda0","e9a08d","bc8679","6a465f") if flower
                              else ("9ec77a","5a9366","345e4c","28493d"))
    mat.diffuse_color=rgb(mid)
    feather=0. if flower else .75
    spread=.24*feather
    nodes=mat.node_tree.nodes
    nodes.clear()
    def node(typ,label,x,y):
        n=nodes.new('ShaderNode'+typ)
        n.location=x,y
        n.label=label
        return n
    def put(a,b):
        if isinstance(a,bpy.types.NodeSocket): mat.node_tree.links.new(a,b)
        else: b.default_value=a
    def mathnode(op,a,b,x,y,label=''):
        n=node('Math',label,x,y);n.operation=op
        put(a,n.inputs[0]);put(b,n.inputs[1]);return n.outputs[0]
    def vec(op,a,b,x,y):
        n=node('VectorMath',op,x,y);n.operation=op
        put(a,n.inputs[0]);put(b,n.inputs[3 if op=='SCALE' else 1])
        return n.outputs[1 if op=='DOT_PRODUCT' else 0]
    def fit(a,lo,hi,x,y,label):
        n=node('MapRange',label,x,y);n.interpolation_type='SMOOTHSTEP'
        put(a,n.inputs[0]);put(lo,n.inputs[1]);put(hi,n.inputs[2])
        return n.outputs[0]
    def mix(f,a,b,x,y,label):
        n=node('MixRGB',label,x,y)
        put(f,n.inputs[0]);put(rgb(a) if isinstance(a,str) else a,n.inputs[1])
        put(rgb(b) if isinstance(b,str) else b,n.inputs[2])
        return n.outputs[0]
    g=node('NewGeometry','Transferred normal',-1600,560)
    sign=mathnode('SUBTRACT',1,mathnode('MULTIPLY',2,g.outputs['Backfacing'],-1390,340),-1190,340)
    n=vec('SCALE',g.outputs['Normal'],sign,-970,550)
    nl=vec('DOT_PRODUCT',n,SUN,-770,550)
    first=fit(nl,-.38-spread,.28+spread,-550,600,'Shadow 2 → 1')
    second=fit(nl,.10-spread,.83+spread,-340,570,'Shadow 1 → local')
    deep=mix(first,dark,mid,-300,280,'Indirect cool')
    base=mix(second,deep,local,-60,360,'Pale sun')
    vc=node('VertexColor','LeafData',-1150,-120);vc.layer_name='LeafData'
    split=node('SeparateColor','R · visibility   B · tint',-910,-120)
    put(vc.outputs[0],split.inputs[0])
    inv=mathnode('SUBTRACT',1,split.outputs[0],-685,-90,'1 - AO')
    ao=mathnode('MULTIPLY',fit(inv,.07,.78+.16*feather,-460,-45,'Inner crown'),.78,-185,-40)
    shade=mix(ao,base,inner,160,330,'Baked AO shade')
    variation=.32 if flower else (.62-.24*feather)*.51
    dye=mathnode('ADD',1.-.5*variation,mathnode('MULTIPLY',variation,split.outputs[2],0,-130),210,-85)
    light=vec('SCALE',shade,dye,393,330)
    tex=node('TexImage','Brush mask',-1090,-520);tex.image=image;tex.extension='CLIP'
    view=vec('DOT_PRODUCT',g.outputs['True Normal'],g.outputs['Incoming'],-820,-870)
    q=mathnode('SUBTRACT',1,mathnode('ABSOLUTE',view,0,-620,-880),-420,-885)
    edge2=mathnode('MULTIPLY',q,q,-210,-910)
    grazing=mathnode('SUBTRACT',1,mathnode('MULTIPLY',edge2,q,0,-900),190,-830)
    veil=mathnode('ADD',.945,mathnode('MULTIPLY',inv,.055,-460,-345),-210,-340,'Inverse AO opacity')
    mask=mathnode('MULTIPLY',fit(tex.outputs[0],.19,.51,-620,-550,'Leaf edges'),veil,0,-370)
    alpha=mathnode('MULTIPLY',mask,grazing,210,-510,'Coverage')
    em=node('Emission','Leaf colour',630,320);put(light,em.inputs[0])
    trans=node('BsdfTransparent','Openings',620,5)
    m=node('MixShader','Cycles coverage',850,160)
    put(alpha,m.inputs[0]);put(trans.outputs[0],m.inputs[1]);put(em.outputs[0],m.inputs[2])
    out=node('OutputMaterial','Leaf surface',1090,165);put(m.outputs[0],out.inputs[0])
    # Avoid treating every bright leaf as a sampled area light.
    mat.cycles.emission_sampling='NONE'
    return mat

def diffuse(name,hexcolor):
    m=bpy.data.materials.new(name);m.use_nodes=True;m.diffuse_color=rgb(hexcolor)
    bs=m.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=m.diffuse_color
    bs.inputs['Roughness'].default_value=.94
    bs.inputs['Specular IOR Level'].default_value=.09
    return m
def stem(name,path,material,sides=9):
    pts=[V(p[:3]) for p in path];vs=[];fs=[]
    side=V((1,0,0))
    for i,(p,point) in enumerate(zip(pts,path)):
        axis=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        side=(side-axis*side.dot(axis)).normalized()
        across=axis.cross(side)
        for k in range(sides):
            a=tau*k/sides
            vs.append(p+(cos(a)*side+sin(a)*across)*point[3]*(1+.052*sin(k*1.61+i*.53)))
            if i:
                x=i*sides+k;y=i*sides+(k+1)%sides
                fs.append((x-sides,y-sides,y,x))
    fs.extend([tuple(reversed(range(sides))),tuple(range(len(vs)-sides,len(vs)))])
    obj=mesh_object(name,vs,fs,wood)
    obj.data.materials.append(material)
    for p in list(obj.data.polygons)[:-2]:p.use_smooth=True
    return obj
def instance(name,idx,location,size,yaw,group):
    o=bpy.data.objects.new(name,templates[idx]);group.objects.link(o)
    o.location=location;o.scale=(size,)*3;o.rotation_euler.z=yaw
    return o
def assemble():
    bark=diffuse("Chestnut · bark","614035")
    branch=diffuse("Chestnut · branches","493237")
    stem("Trunk",[(0,0,-.10,.26),(.045,0,.21,.178),(.02,.025,.88,.157),(-.055,.06,1.63,.139),(-.01,.09,2.19,.118),(.08,.05,2.61,.099),(.22,.03,3.09,.076),(.19,.04,3.65,.054),(.08,.11,4.13,.028),(.13,.12,4.73,.008)],bark,12)
    for j in range(6):
        a=tau*j/6+.21
        stem('Root.%d'%j,[(.02,0,.35,.09),(.18*cos(a),.18*sin(a),.095,.13),(.48*cos(a),.48*sin(a),-.015,.039)],bark,7)
    boughs=[
        (0,(.13,.12,4.69),1.04,1.03,[(.18,.04,3.65),(.12,.09,4.04)]),
        (1,(-1.06,.11,3.91),.98,2.84,[(0,.065,2.19),(-.50,.12,2.9),(-.91,.17,3.31)]),
        (2,(1.01,.24,3.86),1.01,-.12,[(.11,.03,2.8),(.66,.11,3.22)]),
        (1,(1.34,-.23,2.78),.87,-.95,[(-.046,.064,1.61),(.27,0,1.90),(.93,-.10,2.12)]),
        (2,(-1.13,-.32,2.55),.92,3.92,[(-.045,.055,1.51),(-.46,-.11,1.69),(-.91,-.24,2.00)]),
        (1,(-.26,.86,3.29),.81,1.48,[(0,.07,2.14),(-.16,.53,2.62)]),
        (0,(.06,-.64,3.78),.67,4.57,[(.16,.04,3.00),(.11,-.38,3.37)])]
    for i,(idx,p,s,yaw,path) in enumerate(boughs):
        # Align each leaf mass with its supporting fork. Local X follows the
        # branch in plan, local Z rises out of it.
        growth=[(0,1.06,1.02,1.08,.04),(1,1.13,1.05,1.03,.19),
                (2,1.06,1.03,1.10,.22),(5,1.10,1.06,.96,.12),
                (2,1.08,1.02,.98,.07),(1,1.02,1.04,1.05,.14),(0,1.05,1.08,.99,.10)]
        idx,l,d,hgt,pitch=growth[i]
        ob=instance('Bough.%02d'%i,idx,p,s,yaw,tree)
        ob.scale=(s*l,s*d,s*hgt)
        ob.rotation_euler.y=-pitch
        ob['bough']=i
        points=path+[p]
        stem('Branch.%02d'%i,[(*q,.012+(.072 if i<5 else .04)*(1-j/(len(points)-1))) for j,q in enumerate(points)],branch,8)
        for j,sign in enumerate((-1,1)):
            src=V(points[-2]).lerp(V(p),.12+.22*j)
            end=V(p)+V((sign*.37,.16*sin(i*3+j),-.04))*s
            stem('Twig.%02d.%d'%(i,j),[(*src,.035),(*((src+end)*.5+V((.08*sign,0,-.065))),.019),(*end,.004)],branch,6)
    for i,(p,s) in enumerate([((-.71,.09,.27),.44),((.75,.11,.36),.57),((1.18,.17,.23),.36),((-.45,-.25,.16),.22)]):
        instance('Understory.%02d'%i,2,p,s,i*1.77,bushes)

def studio_setup():
    scene.render.engine='CYCLES'
    scene.cycles.samples=40;scene.cycles.use_denoising=True
    scene.cycles.max_bounces=2;scene.cycles.transparent_max_bounces=40
    scene.render.resolution_x=1024;scene.render.resolution_y=1024
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Daylight')
    scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=rgb('cee1ff');bg.inputs[1].default_value=.87
    sun=bpy.data.lights.new("Sun",'SUN');sun.energy=3.10;sun.angle=.037;sun.color=rgb("fff1d6")[:3]
    lamp=bpy.data.objects.new("Sun",sun);studio.objects.link(lamp)
    lamp.location=SUN*8;lamp.rotation_euler=(-SUN).to_track_quat('-Z','Y').to_euler()
    floor=mesh_object("Backdrop",[(-80,-80,0),(80,-80,0),(80,80,0),(-80,80,0)],[(0,1,2,3)],studio)
    floor.data.materials.append(diffuse("Pale blue limestone","a5bfcc"))
    camera=bpy.data.cameras.new("Ortho")
    ob=bpy.data.objects.new('Preview camera',camera);studio.objects.link(ob)
    camera.type='ORTHO';camera.ortho_scale=7.22
    target=V((-.14,0,2.88))
    ob.location=target+V((3.4,-16.5,4.45))
    ob.rotation_euler=(target-ob.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=ob
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.region_3d.view_perspective='CAMERA'
            space.region_3d.view_camera_zoom=10
            space.overlay.show_overlays=False
            space.shading.type='MATERIAL'
            space.shading.use_scene_world=True
            space.shading.use_scene_lights=True

def gallery():
    # The comparison set shares each template with the main tree. Deform the
    # wooden paths and their card anchors together so no fork is detached.
    group=collection('07 · Crown studies')
    group.hide_viewport=True
    group.hide_render=True
    for k,(x,profile) in enumerate([(-5.85,'Ascending'),(0.,'Spreading'),(5.65,'Swept')]):
        def path(point):
            a,b,c=point
            t=sat(c/4.7)
            if k==0: return (x+.83*a-.47*t*t,b,1.055*c)
            if k==1: return (x+1.18*a+.22*sin(c*1.1),b,.88*c)
            return (x+.90*a+1.04*t*t-.43,b,c+.14*a*t)
        for source in (wood,tree,bushes):
            for src in source.objects:
                obj=src.copy()
                obj.name=profile+' · '+src.name
                group.objects.link(obj)
                if source==wood:
                    obj.data=src.data.copy()
                    for v in obj.data.vertices: v.co=path(v.co)
                    continue
                obj.location=path(src.location)
                if source==bushes: continue
                i=src['bough']
                if k==0:
                    obj.data=templates[(4,2,4,1,2,4,1)[i]]
                    obj.scale.x*=.93
                    obj.scale.z*=1.14 if i!=3 else .97
                    obj.rotation_euler.y-=.12
                elif k==1:
                    obj.data=templates[(0,5,5,1,5,2,0)[i]]
                    obj.scale.x*=1.13
                    obj.scale.z*=.84
                    obj.rotation_euler.y*=.4
                    obj.material_slots[0].link='OBJECT'
                    obj.material_slots[0].material=blossom
                else:
                    obj.data=templates[(1,2,5,5,1,0,2)[i]]
                    obj.scale.x*=1.17 if i in (0,2,3) else .94
                    obj.rotation_euler.z*=.68 if i in (0,2,3) else 1.
                    obj.rotation_euler.y+=.15 if i in (2,3) else -.11
    cam=scene.camera.copy()
    cam.data=scene.camera.data.copy()
    group.objects.link(cam)
    cam.name='Crown studies camera'
    cam.data.ortho_scale=18.65
    target=V((.16,0,3.16))
    cam.location=target+V((0,-20,4.45))
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    return group,cam

if '--export' in sys.argv:
    export()
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    DEST.mkdir(parents=True,exist_ok=True)
    scene=bpy.context.scene
    bpy.context.preferences.filepaths.save_version=0
    tree=collection('01 · Leaf cards')
    wood=collection('02 · Trunk and forks')
    bushes=collection('03 · Ground accents')
    masters=collection('04 · Editable templates')
    guides=collection('05 · Normal transfer guides')
    studio=collection('06 · Preview studio')
    for group in (masters,guides):
        group.hide_render=True;group.hide_viewport=True
    image=bpy.data.images.load(str(MASK))
    image.colorspace_settings.name='Non-Color'
    image.pack()
    w,h=image.size
    from array import array
    pixels=array('f',[0])*(w*h*4)
    image.pixels.foreach_get(pixels)
    leaves=foliage_material()
    blossom=foliage_material(flower=True)
    templates=[
        template(0,[((.02,0,.13),(.68,.65,.68)),((-.51,.03,-.13),(.46,.54,.45)),((.48,-.03,-.09),(.43,.49,.48))],[46,23,22]),
        template(1,[((-.08,.03,0),(.70,.62,.56)),((.55,.13,.10),(.49,.44,.43)),((.17,-.43,-.10),(.48,.39,.35))],[43,21,17]),
        template(2,[((0,0,.04),(.62,.56,.55)),((.51,-.16,-.17),(.44,.48,.36)),((-.40,.19,.22),(.46,.44,.39))],[43,21,19]),
        template(3,[((0,0,.03),(.77,.70,.57)),((.45,.07,-.12),(.39,.45,.41))],[27,10]),
        template(4,[((0,0,-.13),(.57,.59,.56)),((.08,.04,.47),(.42,.46,.53)),((-.42,-.08,.08),(.38,.38,.39))],[44,27,17]),
        template(5,[((-.12,0,.06),(.69,.63,.43)),((.63,.12,.01),(.54,.47,.33)),((.19,-.46,-.15),(.46,.41,.31))],[42,26,19])]
    assemble()
    studio_setup()
    variants,wide=gallery()
    bpy.context.view_layer.update()
    export()
    scene.render.filepath='//面片树预览.png'
    bpy.ops.wm.save_as_mainfile(filepath=str(DEST/'河湾面片树.blend'))
    if '--gallery' in sys.argv or '--comparison' in sys.argv:
        for group in (tree,wood,bushes): group.hide_render=True
        variants.hide_render=False
        variants.hide_viewport=False
        scene.render.resolution_x=1620
        scene.render.resolution_y=690
        scene.camera=wide
        scene.cycles.samples=32
        scene.render.filepath='//树形对照.png'
        bpy.ops.render.render(write_still=True)
    if '--gallery' in sys.argv:
        scene.camera=bpy.data.objects['Preview camera']
        scene.render.resolution_x=scene.render.resolution_y=1024
        variants.hide_render=True
        for group in (tree,wood,bushes): group.hide_render=False
        scene.cycles.samples=40
        scene.render.filepath='//面片树预览.png'
        bpy.ops.render.render(write_still=True)
    if '--blossom' in sys.argv or '--gallery' in sys.argv:
        for obj in tree.objects:
            obj.material_slots[0].link='OBJECT'
            obj.material_slots[0].material=blossom
        scene.render.filepath='//花树预览.png'
        scene.cycles.samples=36
        bpy.ops.render.render(write_still=True)
    elif '--skip-render' not in sys.argv and '--comparison' not in sys.argv:
        bpy.ops.render.render(write_still=True)
