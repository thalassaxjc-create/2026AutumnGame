"""Export individual building meshes. Run from Game with Blender in a clean process:
blender -b --factory-startup -t 2 --python-exit-code 1 -P Tools/HewanBuildingLots.py -- Logs/BuildingExport

Use the same construction functions, units, colour attributes and RNG sequence as
HewanScenery. Split the drawing layers while the local house frames are known.
The original FBX and Blender sources are never edited.
"""
from contextlib import contextmanager
from pathlib import Path
import sys
import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import HewanScenery as village
import HewanHouses as houses
import RiverTrades as drawing

# Only multi-house layers and the freestanding porch details need splitting.
# The remainder of each layer contains shared landscaping and street furniture.
lots = {
    "LanternLane": ["LanternCourt", "LanternEast", "LanternNorth",
                    "LanternBackA", "LanternBackB", "LanternBackC", "LanternBackD"],
    "TeaHills": ["RidgeA", "RidgeB", "RidgeC", "RidgeD"],
    "RiverHouse": ["RiversideA", "RiversideB", "RiversideC"],
    "Cove": ["CoveA", "CoveB", "CoveC", "CoveD", "CoveE", "CoveShed"],
    "MillTerrace": ["MillA", "MillB", "MillC", "MillD"],
    "StewardsHouse": ["Steward", "StewardKitchen"],
    "WashYard": ["CreekBack", "QuayHouse", "DyeHouse"],
    "TwinCreeks": ["TwinHome", "AlleyHome", "AlleyEnd"],
    "TeaCourt": ["SunTea", "LotusHome"],
    "LotusCourt": ["CreekHome", "SouthHome", "ForestHome", "WestHome"],
    "FirstLight": ["GateWalls", "BridgeLights"],
    "Balcony": ["MarketTerrace", "TeaGarden"],
}
order = {key: iter(names) for key, names in lots.items()}
frames = {}
original = village.frame

@contextmanager
def draw(name, x, y, z, angle):
    parent = drawing.active
    village.batch("Town_" + name)
    frames[name] = (x, y, z, angle)
    try:
        with original(x, y, z, angle):
            yield
    finally:
        drawing.active = parent

def separate(x, y, z, angle=0):
    caller = sys._getframe(1).f_code.co_name
    key = drawing.active.name.removeprefix("Town_") if getattr(drawing, "active", None) else ""
    if key in order and caller in ("entrance", "quay", "streets", "villagegate", "bazaar"):
        return draw(next(order[key]), x, y, z, angle)
    if key == "LanternCourt" and caller == "entrance" and x == -5.371:
        return draw("LanternKitchen", x, y, z, angle)
    return original(x, y, z, angle)

def build():
    houses.frame = village.frame = separate
    village.bazaar()
    village.workshop()
    village.court()
    drawing.rng.seed(7583)
    houses.entrance()
    houses.quay()
    houses.streets()
    drawing.rng.seed(8852)
    village.villagegate()
    for key, seq in order.items():
        assert next(seq, None) is None, key
    assert "LanternKitchen" in frames
    material = bpy.data.materials.new("Mineral")
    for layer in drawing.objects:
        key = layer.name.removeprefix("Town_").removesuffix("_Leaves")
        if key not in frames and key not in lots or not layer.polys:
            continue
        if key in lots:
            layer.name = layer.name.replace("Town_", "Town_Rest_")
        print(layer.name, len(layer.points), frames.get(key))
        layer.finish(material)
    bpy.ops.export_scene.fbx(filepath=str(drawing.out/"HewanBuildingLots.fbx"),
        object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS', use_mesh_modifiers=True, mesh_smooth_type='OFF',
        colors_type='SRGB', path_mode='STRIP', bake_anim=False, add_leaf_bones=False)

if __name__ == "__main__":
    build()
