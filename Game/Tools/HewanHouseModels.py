"""Export shared village house parts and the trim unique to each site.
Run from Game in an isolated Blender process (RiverTrades clears the scene):
blender -b --factory-startup -t 2 --python-exit-code 1 -P Tools/HewanHouseModels.py -- Logs/HouseModels

Only the FBX belongs in Assets/Art/HewanVillage. The JSON lists the dimensions
used by existing nested instances. Re-exporting meshes doesn't move any house.
"""
from pathlib import Path
import sys
import json
import math
import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import HewanBuildingLots as lots
import HewanHouses as houses
import HewanScenery as village
import RiverTrades as drawing

# Pick a real elevation of typical proportions for each repeated design.
samples = dict(old='CreekBack', tea='SunTea', home='SouthernGate', kiln='AlleyEnd',
               store='ForestHome', porcelain='LanternNorth', cedar='CreekHome',
               courtyard='TwinHome', linen='LanternCourt', distant='LanternBackA',
               shed='ReedQuay')
records = {}
parts = {}
cottage, shell, roof, gable = houses.cottage, houses.shell, houses.roof, houses.gable
gallery, shed = houses.gallery, houses.porchshed


def key():
    return drawing.active.name.removeprefix('Town_')


def cursor():
    return len(drawing.active.points)


def capture(draw, label, *args, **kwargs):
    start = cursor()
    draw(*args, **kwargs)
    parts.setdefault(key(), {})[label] = [(start, cursor())]


def traced_cottage(w, d, h, kind, c=houses.milk, ends=(0, 0), side=-1):
    # The narrow kitchen and unusually tall east house have different elevations.
    if kind in samples and key() not in ('LanternKitchen', 'LanternEast'):
        records[key()] = (kind, w, d, h, side, ends)
    capture(cottage, 'Front', w, d, h, kind, c, ends, side)


def traced_shell(w, d, h, c=houses.milk, ends=(0, 0), over=.49, style=0, far=False):
    if far:
        records[key()] = ('distant', w, d, h, 1, ends)
    capture(shell, 'Wall', w, d, h, c, ends, over, style, far)


def traced_gable(*args, **kwargs):
    # The first two quads seal the roof. Stepped fire walls and side windows
    # stay at their surveyed locations, together with the courtyard furniture.
    start = cursor()
    gable(*args, **kwargs)
    group = parts.setdefault(key(), {})
    group.setdefault('Gable', []).append((start, start + 8))
    group.setdefault('Trim', []).append((start + 8, cursor()))


def traced_roof(*args, **kwargs):
    caller = sys._getframe(1).f_code
    if caller == shell.__code__ or (caller == shed.__code__ and key() in ('CoveShed', 'ReedQuay')):
        capture(roof, 'Roof', *args, **kwargs)
    else:
        roof(*args, **kwargs)


def traced_shed(x, y, z, w, d, h, *args):
    if key() in ('CoveShed', 'ReedQuay'):
        assert (x, y, z) == (0, 0, 0)
        records[key()] = ('shed', w, d, h, 1, (0, 0))
        capture(shed, 'Frame', x, y, z, w, d, h, *args)
    else:
        shed(x, y, z, w, d, h, *args)


def classify(layer, name):
    labels = ['Trim'] * len(layer.points)
    for part in ('Front', 'Wall', 'Frame', 'Roof', 'Gable', 'Gallery', 'Trim'):
        for start, end in parts[name].get(part, []):
            labels[start:end] = [part] * (end - start)
    for poly in layer.polys:
        assert all(labels[i] == labels[poly[0]] for i in poly), (name, poly)
    return labels


def emit(layer, labels, label, mesh_name, frame, origin, material):
    # Convert the source drawing's world-space vertices into a local piece
    # about its hinge (eave, wall base, porch). Unity uses +Y up and -Z front.
    x, y, z, angle = frame
    co, si = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    ox, oy, oz = origin
    mesh = drawing.Layer(mesh_name)
    index = {}
    for i, group in enumerate(labels):
        if label != group:
            continue
        a, b, height = layer.points[i]
        u, v = a - x, b - y
        index[i] = len(mesh.points)
        mesh.points.append((ox - (u*co + v*si), oz - (v*co - u*si), height - z - oy))
        mesh.pigment.append(layer.pigment[i])
        mesh.uv.append(layer.uv[i])
    for poly, smooth in zip(layer.polys, layer.smooth):
        if poly[0] in index:
            mesh.polys.append([index[i] for i in poly])
            mesh.smooth.append(smooth)
    assert mesh.polys, mesh_name
    mesh.finish(material)


def anchors(record):
    kind, w, d, h, side, ends = record
    if kind == 'shed':
        return {'Frame': ((0, 0, 0), (w, h, d)),
                'Roof': ((0, h+.029, 0), (w+.623, .226*d, d+.754))}
    left, right = (.038 if e else .49*.85 for e in ends)
    rise = min(2.06, .278*d + .18)
    # The local bases fit each house to its original footprint. Scaling the
    # roof separately from the storey preserves the pitch at the chimney.
    return {
        'Wall': ((0, 0, 0), (w, h, d)),
        'Roof': (((right-left)*.5, h+.014, 0), (w+left+right, rise, d+.98)),
        'Gable': ((0, h, 0), (w+.01, rise, d)),
        'Front': ((0, 0, -d*.5), (w*side, h, 1)),
        'Gallery': ((0, h-2.281, -d*.5), (w-.401, 1, 1)),
    }


def build():
    houses.frame = village.frame = lots.separate
    houses.cottage, houses.shell = traced_cottage, traced_shell
    houses.gable, houses.roof = traced_gable, traced_roof
    houses.gallery = lambda *a, **kw: capture(gallery, 'Gallery', *a, **kw)
    houses.porchshed = traced_shed
    drawing.rng.seed(7583)
    houses.entrance()
    houses.quay()
    houses.streets()
    lots.frames.update(SouthernGate=(-58.5, -21.35, .074, 3), ReedQuay=(8.648, 11.202, -.404, -76))
    material = bpy.data.materials.new('Mineral')
    plan = []
    for name, record in records.items():
        kind, sample = record[0], samples[record[0]]
        layer = village.groups['Town_'+name]
        frame = lots.frames[name]
        labels = classify(layer, name)
        poses = anchors(record)
        bases = anchors(records[sample])
        pieces = []
        for part in sorted(set(labels) - {'Trim'}):
            pivot, size = poses[part]
            scale = [a/b for a, b in zip(size, bases[part][1])]
            pieces.append(dict(part=part, position=pivot, scale=scale))
            if name == sample:
                emit(layer, labels, part, kind+'_'+part, frame, pivot, material)
        if 'Trim' in labels:
            emit(layer, labels, 'Trim', 'Trim_'+name, frame, (0, 0, 0), material)
        plan.append(dict(key=name, kind=kind, sample=sample, frame=frame, pieces=pieces,
                         trim='Trim' in labels, count=len(layer.points)))
    assert set(samples.values()) <= set(records)
    (drawing.out/'HewanHouseModels.json').write_text(json.dumps(dict(houses=plan), indent=2), 'utf8')
    bpy.ops.export_scene.fbx(filepath=str(drawing.out/'HewanHouseModels.fbx'),
        object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS', use_mesh_modifiers=True, mesh_smooth_type='OFF',
        bake_space_transform=True, colors_type='SRGB', path_mode='STRIP',
        bake_anim=False, add_leaf_bones=False)


if __name__ == '__main__':
    build()
