"""Export the exterior prop library from the original drawing layers.
Run in a clean process because RiverTrades resets the Blender scene:
blender -b --factory-startup -t 1 --python-exit-code 1 -P Tools/HewanProps.py -- Logs/Props

Only HewanProps.fbx goes into Assets/Art/HewanVillage. The adjacent JSON is
a placement survey, never applied on reimport. Unity owns edited instances.
"""
from collections import defaultdict
from pathlib import Path
import json
import math
import sys
import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import RiverTrades as art
import HewanScenery as village
import HewanHouses as houses
import HewanBuildingLots as lots
import HewanHouseModels as models

groups = defaultdict(list)
trees = defaultdict(set)
samples = {}
batches = []


def cursor():
    return len(art.active.points)


def mark(kind, start, end, pivot, scale=(1, 1, 1)):
    # The surrounding frame() calls run after their contents are drawn.
    # Keep two points to recover each item's final local rotation and origin.
    src = art.active
    x, y, z = src.points[start]
    i = next(i for i in range(start+1, end)
             if math.hypot(src.points[i][0]-x, src.points[i][1]-y) > .06)
    u, v, _ = src.points[i]
    groups[src.name].append((start, end, kind, pivot, scale, i, (x, y, z), math.atan2(v-y, u-x)))


def item(fn):
    def draw(x, y, z, *args, **kwargs):
        caller = sys._getframe(1).f_code.co_name
        name = art.active.name
        start = cursor()
        fn(x, y, z, *args, **kwargs)
        if not name.startswith('Town_') and name not in ('Weaver', 'Doorstep', 'EastGate'):
            return
        kind, scale, end = fn.__name__, (1, 1, 1), cursor()
        if kind == 'plant':
            size = args[0]
            color = args[1] if len(args) > 1 else '597e79'
            flowers = args[2] if len(args) > 2 else True
            kind = 'Flower' if flowers else 'Leaf'
            if color in (village.terra, 'ab6043'):
                kind += 'Clay'
            elif color == village.ash:
                kind += 'Stone'
            scale = (size,)*3
        elif kind == 'lamp':
            k = args[0] if args else 1
            kind = 'WallLamp' if caller == 'cottage' and name != 'Town_Steward' else 'Lamp'
            if kind == 'WallLamp':
                start -= 10  # Include the five-sided wall arm.
                y += .599
            scale = (k,)*3
        elif kind == 'basket':
            r, h = args[:2]
            kind = 'CaneBasket' if len(args) == 2 or args[2] else 'Basket'
            scale = (r, h, r)
            if name == 'Doorstep':
                kind, end = 'FruitBasket', end + 9*7*8
            elif name == 'Town_Brocade':
                kind, end = 'HoopBasket', end + 3*21*5
            elif name == 'Town_Yard':
                kind, end = 'Laundry', end + 6*13 + 2*13*4
        elif kind == 'jar':
            h, color = args
            kind = {'3e7363':'Jade', '477e76':'Jade', '74968e':'Jade', '415e65':'Blue',
                    'b79268':'Sand', '87442f':'Clay', 'a15939':'Clay'}.get(color, 'Brown')
            scale = (h,)*3
            if caller == 'benchwork':
                kind, end = 'BrushPot', end + 4*10
            elif name == 'Town_BambooHouse':
                kind, end = 'CanePot', end + 8*10
            elif name == 'Town_Forgemaster':
                kind, end = 'IronPot', end + 6*10
        elif kind == 'bundle':
            kind, scale = 'Bamboo', (1, args[0], 1)
        elif kind == 'logstack':
            kind, scale = 'Logs', (args[0] if args else 1.69, 1, 1)
        elif kind == 'bell':
            kind, scale = 'Bell', (args[0],)*3
        mark(kind, start, end, (x, y, z), scale)
    return draw


def vessels(fn):
    def draw(o, profile, color, *args, **kwargs):
        start = cursor()
        caller = sys._getframe(1).f_code.co_name
        fn(o, profile, color, *args, **kwargs)
        end = cursor()
        # The secondary loops, handles and contents are drawn immediately
        # after the vessel. Include them so that nothing floats when moved.
        if caller == 'landing':
            mark('Bucket', start, end + 2*15*5 + 10*5, o)
        elif caller == 'streets' and color == '645345':
            mark('DyeVat', start, end + 13*5 + 7*10, o)
        elif caller == 'rice_trays':
            kind = {'Town_Herbalist':'Herbs', 'Town_SunTea':'Tea'}.get(art.active.name, 'Grain')
            mark(kind, start, end + 12*7*5, o)
        elif caller == 'court':
            mark('WaterDish' if color == village.terra else 'RiceDish', start, end+15*5+7*8, o)
        elif caller == 'grocery' and color == 'd3b486':
            mark('Sack', start, end + 7*8 + 13*5, o, (1, profile[5][0], 1))
        elif caller == 'gate':
            x, y, z = o
            mark('SilkLamp', start-14-16, end+12*9*4+3*21*5+7*10+3*10, (x, .065, 3.72))
    return draw


def tree(fn):
    def draw(*args, **kwargs):
        start, name = cursor(), art.active.name
        fn(*args, **kwargs)
        if name in ('Town_Yard', 'Town_LanternLane', 'Town_SpottedGarden'):
            # These trees are already represented by HewanTrees.hewanforest.
            assert cursor()-start == 227 + 8*4
            trees[name].update(range(start, start+227))
    return draw


def trace():
    for module in (village, houses, art):
        for name in ('plant', 'lamp', 'basket', 'jar', 'bundle', 'logstack', 'bell'):
            if hasattr(module, name):
                setattr(module, name, item(getattr(module, name)))
        module.vessel = vessels(module.vessel)
    village.camphor = houses.camphor = tree(village.camphor)
    houses.frame = village.frame = lots.separate
    houses.cottage, houses.shell = models.traced_cottage, models.traced_shell
    houses.gable, houses.roof = models.traced_gable, models.traced_roof
    houses.gallery = lambda *a, **kw: models.capture(models.gallery, 'Gallery', *a, **kw)
    houses.porchshed = models.traced_shed
    village.bazaar()
    village.workshop()
    village.court()
    art.rng.seed(7583)
    houses.entrance()
    houses.quay()
    houses.streets()
    lots.frames.update(SouthernGate=(-58.5, -21.35, .074, 3), ReedQuay=(8.648, 11.202, -.404, -76))
    art.rng.seed(8852)
    village.villagegate()
    # Keep the original RNG sequence without retaining all the unrelated
    # vegetation in memory. Only the baskets in SpottedGarden are needed.
    original = village.batch

    def landscaping(name):
        if name.startswith('Town_SpottedGarden'):
            return original(name)
        original('Discard')
        for values in (art.active.points, art.active.pigment, art.active.uv,
                       art.active.polys, art.active.smooth):
            values.clear()

    village.batch = landscaping
    village.garden()
    village.grove()
    village.batch = original
    art.rng.seed(3935)
    art.weaver()
    art.gate()
    art.home()

def local(point, frame, origin=(0, 0, 0)):
    x, y, z, angle = frame
    a, b, c = point
    co, si = math.cos(angle), math.sin(angle)
    return ((a-x)*co+(b-y)*si-origin[0], (b-y)*co-(a-x)*si-origin[2], c-z-origin[1])


def emit(layer, indices, name, transform, material, glaze=0):
    chunk = art.Layer(name)
    remap = {}
    peak = max(layer.pigment[i][0] for i in indices[:glaze]) if glaze else 1
    for i in sorted(indices):
        remap[i] = len(chunk.points)
        chunk.points.append(transform(layer.points[i]))
        color = layer.pigment[i]
        if remap[i] < glaze:
            color = (color[0]/peak,)*3 + (0.,)
        chunk.pigment.append(color)
        chunk.uv.append(layer.uv[i])
    for face, smooth in zip(layer.polys, layer.smooth):
        if face[0] in remap:
            assert all(i in remap for i in face), (layer.name, name, face)
            chunk.polys.append([remap[i] for i in face])
            chunk.smooth.append(smooth)
    assert chunk.polys, name
    chunk.finish(material)


# The survey describes the original placements. Each reusable shape is exported
# once. Accessories share its pivot and unit size so they scale with the body.
# Alpha zero marks just the glaze in RiverTrades, preserving the painted trim.
def parts(layer, start, end, kind, scale, move, material):
    def piece(name, lo=0, hi=None, factor=(1, 1, 1), glaze=0):
        def point(p):
            x, y, z = move(p)
            return x*factor[0], y*factor[2], z*factor[1]
        emit(layer, range(start+lo, end if hi is None else start+hi),
             'Part_'+name, point, material, glaze)

    def ratio(size):
        return tuple(a/b for a, b in zip(size, scale))

    if kind in ('Jade', 'Blue', 'Clay', 'Sand', 'Brown', 'BrushPot', 'IronPot', 'CanePot'):
        size = ratio((.6,)*3)
        if kind == 'Brown':
            piece('Jar', 0, 195, size, 120)
        if end-start > 195:
            piece(kind, 195, factor=size)
    elif kind in ('Basket', 'CaneBasket', 'FruitBasket', 'HoopBasket', 'Laundry'):
        size = ratio((.36, .44, .36))
        if kind == 'Basket':
            piece('Basket', factor=size)
        else:
            piece(kind, 1118, factor=size)
    elif kind in ('Flower', 'FlowerClay', 'FlowerStone', 'LeafClay'):
        if kind == 'Flower':
            size = ratio((1,)*3)
            piece('Planter', 0, 390, size, 144)
            piece('Leaves', 390, 735, size)
            piece('Flowers', 735, factor=size)
    elif kind in ('Grain', 'Tea', 'Herbs'):
        if kind == 'Grain':
            piece('Tray', 0, 48)
            piece('Harvest', 48, glaze=420)
    elif kind in ('WaterDish', 'RiceDish'):
        if kind == 'WaterDish':
            piece('Bowl', 0, 135, glaze=60)
        piece(kind, 135)
    elif kind == 'WallLamp':
        piece('Bracket', 0, 10)
    else:
        emit(layer, range(start, end), 'Prop_'+kind, move, material)


def separate(layer, material):
    key = layer.name.removeprefix('Town_')
    label = 'Rest_'+key if key in lots.lots else key
    mesh = 'Town_'+label if layer.name.startswith('Town_') else key
    if trees[layer.name]:
        mesh = label+'_Scenery'
    record = models.records.get(key)
    if record:
        tags = models.classify(layer, key)
        x, y, z, deg = lots.frames[key]
        house = (x, y, z, math.radians(deg))
        pose = models.anchors(record)
    else:
        tags = ['Base']*len(layer.points)
    records = defaultdict(list)
    for start, end, kind, pivot, scale, i, a, theta in groups[layer.name]:
        tag = tags[start]
        assert end <= len(tags) and all(t == tag for t in tags[start:end]), (key, tag, kind)
        if tag == 'Front' and key != models.samples[record[0]]:
            continue  # Only the shared model contains the lantern, not each lot.
        assert tag in ('Base', 'Trim', 'Front'), (key, tag)
        p, q = layer.points[start], layer.points[i]
        angle = math.atan2(q[1]-p[1], q[0]-p[0]) - theta
        dx, dy = pivot[0]-a[0], pivot[1]-a[1]
        x = p[0]+math.cos(angle)*dx-math.sin(angle)*dy
        y = p[1]+math.sin(angle)*dx+math.cos(angle)*dy
        z = p[2]+pivot[2]-a[2]
        if kind not in samples:
            samples[kind] = scale

            def move(point):
                u, v, w = local(point, (x, y, z, angle))
                return (-u, -v, w)
            parts(layer, start, end, kind, scale, move, material)

        if record:
            x, y, z = local((x, y, z), house, pose[tag][0] if tag != 'Trim' else (0, 0, 0))
            angle -= house[3]
        item = dict(kind=kind, pivot=[x, z, y], yaw=-math.degrees(angle)%360,
                    size=[a/b for a, b in zip(scale, samples[kind])])
        records[tag].append(item)
        for j in range(start, end):
            tags[j] = kind
    for tag, instances in records.items():
        if tag == 'Trim':
            mesh = 'Trim_'+key
        elif tag == 'Front':
            mesh = record[0]+'_Front'
        keep = {i for i, part in enumerate(tags) if part == tag} - trees[layer.name]

        def retained(p):
            if not record:
                # Baked FBX axes match the old raw FBX node's local space.
                return p[0], -p[2], p[1]
            u, v, w = local(p, house, pose[tag][0] if tag != 'Trim' else (0, 0, 0))
            return -u, -v, w

        emit(layer, keep, mesh, retained, material)
        batches.append(dict(mesh=mesh, baked=bool(record), props=instances))


def build():
    trace()
    paint = bpy.data.materials.new('Mineral')
    for layer in list(art.objects):
        if layer.name in groups:
            separate(layer, paint)
    assert len({b['mesh'] for b in batches}) == len(batches)
    plan = dict(batches=batches, sizes=samples)
    (art.out/'HewanProps.json').write_text(json.dumps(plan, indent=2), 'utf8')
    bpy.ops.export_scene.fbx(filepath=str(art.out/'HewanProps.fbx'), object_types={'MESH'},
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        use_mesh_modifiers=True, mesh_smooth_type='OFF', bake_space_transform=True,
        colors_type='SRGB', path_mode='STRIP', bake_anim=False, add_leaf_bones=False)


if __name__ == '__main__':
    build()
