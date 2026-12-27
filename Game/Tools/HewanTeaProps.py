"""Export the tea stall accessories with their original glaze, UVs and lighting.
blender -b --factory-startup -t 1 --python-exit-code 1 -P Tools/HewanTeaProps.py -- Logs/Props
Run after WangTea.py, in an isolated process. Never save over the tea stand.
"""
from pathlib import Path
import json
import math
import sys
import bmesh
import bpy
from mathutils import Matrix

out = Path(sys.argv[sys.argv.index('--') + 1])
out.mkdir(parents=True, exist_ok=True)
file = Path(__file__).resolve().parents[1] / 'Assets/Art/Riverside/Tea/WangTea.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(file), use_anim=False, use_image_search=False)
source = {o.name: o.data for o in bpy.context.scene.objects if o.type == 'MESH'}
bpy.ops.object.select_all(action='DESELECT')
samples = {}
plan = []
counts = {}


def part(key, count, kind, x, y, bottom, radius=1, height=1):
    # Match the order in WangTea.py. Reject ranges cutting through faces.
    original = source[key]
    start = counts.get(key, 0)
    end = start + count
    assert end <= len(original.vertices), (key, end, len(original.vertices))
    counts[key] = end
    for face in original.polygons:
        flags = [start <= i < end for i in face.vertices]
        assert not any(flags) or all(flags), (key, kind, start, end)
    first = kind not in samples
    r, h = samples.setdefault(kind, (radius, height))
    plan.append(dict(mesh=key, kind=kind, pivot=(x, bottom, y), size=(radius/r, height/h, radius/r)))
    # Jars and baskets use the same scalable bodies as the rest of the town.
    # Keep their ranges in the placement survey and validate every source face.
    if not first or kind in ('TeaJar', 'SmallJar', 'Willow'):
        return
    me = original.copy()
    model = bmesh.new()
    try:
        model.from_mesh(me)
        discard = [v for v in model.verts if not start <= v.index < end]
        bmesh.ops.delete(model, geom=discard, context='VERTS')
        model.to_mesh(me)
    finally:
        model.free()
    assert len(me.vertices) == count and len(me.uv_layers) == 2 and me.color_attributes
    me.name = 'Ware_' + kind
    me.transform(Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Translation((-x, -y, -bottom)))
    obj = bpy.data.objects.new(me.name, me)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)


for x, y, z, r, h in [(-2.45,.303,.16,.421,.953),(-2.402,-.603,.17,.287,.576),
                       (-1.675,.943,1.366,.201,.363),(-1.109,.891,1.366,.248,.567),
                       (-.472,.851,1.366,.167,.311),(.705,.964,2.39,.195,.379),
                       (1.238,.964,2.39,.178,.379),(-1.533,.964,2.39,.238,.379)]:
    part('ShopWares', 339, 'TeaJar' if h > .45 else 'SmallJar', x, y, z, r, h)
for i in range(4):
    part('ShopWares', 225, 'Steamer', 1.171+.042*math.sin(i*2), .953, 1.369+.107*i, .349-i*.023)
for x, y, z, r, h in [(.195,.911,1.363,.239,.295),(2.083,.393,.164,.311,.446),
                       (1.491,-.026,.164,.251,.36)]:
    part('ShopWares', 905, 'Willow', x, y, z, r, h)
part('ShopWares', 168, 'Kindling', -1.774, -.12, .198)
part('TeaTable', 1052, 'Table', 1.085, -1.88, .1605)
part('TeaTable', 297, 'Cup', 1.776, -1.942, .842)
part('LowSeat', 1254, 'Seat', 1.23, -2.829, .14604)
part('TeaLantern', 537, 'Light', -2.38, -1.48, 2.775)
for key, count in counts.items():
    assert count == len(source[key].vertices), key
(out/'HewanTeaProps.json').write_text(json.dumps(dict(wares=plan), indent=2), encoding='utf8')
bpy.ops.export_scene.fbx(filepath=str(out/'HewanTeaProps.fbx'), object_types={'MESH'},
    use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, use_mesh_modifiers=True,
    mesh_smooth_type='OFF', colors_type='SRGB', path_mode='STRIP', bake_anim=False, add_leaf_bones=False)
