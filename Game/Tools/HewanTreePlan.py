"""Extract anchored tree geometry for the Unity grove importer. Requires numpy.
From the project root: python Tools/HewanTreePlan.py <output-folder>
Regenerate only after changing either FBX. Do not overwrite placed trees.
"""
from pathlib import Path
from dataclasses import dataclass
import argparse
import struct
import zlib
import numpy as np


def geometry(file, extra):
    """Read Blender FBX vertices before Unity splits hard edges and reorders triangles."""
    data = file.read_bytes()
    header = '<QQQB' if struct.unpack_from('<I', data, 23)[0] >= 7500 else '<IIIB'
    h = struct.calcsize(header)

    def nodes(i):
        while i+h <= len(data):
            end, _, size, n = struct.unpack_from(header, data, i)
            if not end:
                return
            yield data[i+h:i+h+n].decode(), i+h+n, i+h+n+size
            i = end

    def array(i):
        n, compressed, k = struct.unpack_from('<III', data, i+1)
        b = data[i+13:i+13+k]
        dtype = {'d':'<f8', 'i':'<i4', 'f':'<f4'}[chr(data[i])]
        return np.frombuffer(zlib.decompress(b) if compressed else b, dtype=dtype, count=n)

    for n, _, a in nodes(27):
        if n != 'Objects':
            continue
        for kind, b, y in nodes(a):
            if kind != 'Geometry':
                continue
            name = data[b+14:b+14+struct.unpack_from('<I', data, b+10)[0]].split(b'\x00')[0].decode()
            base = name.removesuffix('_Leaves').removeprefix('Town_')
            if extra:
                if base not in ('Rest_FirstLight', 'Rest_LanternLane', 'Rest_RiverHouse'):
                    continue
            elif base not in ('Yard','SpottedGarden') and not base.startswith(('Orchard_', 'Hills_')):
                continue
            items = {k:(i,j) for k,i,j in nodes(y)}
            vs = array(items['Vertices'][0]).reshape(-1,3)
            polys = array(items['PolygonVertexIndex'][0])
            if name.endswith('_Leaves'):
                uv = {k:i for k,i,j in nodes(items['LayerElementUV'][1])}
                # Four quads per nine-vertex spray. Each atlas quadrant identifies the species.
                u = array(uv['UV']).reshape(-1,2)[array(uv['UVIndex'])[::16],0]
                yield base, True, (vs.reshape(-1,9,3), u > .5)
            else:
                yield base, False, (vs, polys)


@dataclass
class Tree:
    root: np.ndarray
    wood: np.ndarray
    cards: np.ndarray
    pink: bool
    form: int = -1
    sample: bool = False

    def features(self):
        tips = self.cards[:,4] - self.root
        spread = np.linalg.norm(tips[:,None,:2]-tips[None,:,:2], axis=2)
        height = tips[0,2]
        width = spread.max() / height
        tilt = np.linalg.norm(tips[0,:2])/height
        # Tall, spreading, leaning, open fork, squat, tiered.
        return [height, width, tilt, np.sort(tips[1:,2])[-2:].mean()/height,
                width / height, tips[:,2].std()/height]


def extract(wood, leaves):
    verts, faces = wood
    cards, pink = leaves
    ends = np.flatnonzero(faces < 0)
    for end in ends[1:][np.diff(ends)==7]:
        j = -int(faces[end])-1
        if end+7 >= len(faces) or faces[end+7] != -j-42 or faces[end+1] != j+35:
            continue
        rings = verts[j:j+42].reshape(6,7,3).mean(axis=1)
        dx, dz, dy = rings[-1]-rings[0]
        s = dy/3.815
        if s < .1 or abs(dz/s-.14) > .0001:
            continue
        # Invert the two endpoint offsets of camphor() in HewanScenery.py.
        x0,z,y0 = rings[0]
        lean = (dx+.421*s)/3.815
        root = np.round([x0-.031*s+.31*lean,z,y0+.31*s], 3)
        # One trunk, four roots, five fork + twig pairs. The following eight
        # fallen leaves are ground decoration and intentionally stay in place.
        points = verts[j:j+227]
        forks = points[102:].reshape(5,25,3)
        axes = forks[:,10:15].mean(axis=1) + [.031*lean,0,.031*s]
        distances = np.linalg.norm(cards[None,:,4,:]-axes[:,None,:], axis=-1)
        hits = distances.argmin(axis=1)
        if distances.min(axis=1).max() > .001 or not np.all(np.diff(hits)==3) or not np.all(pink[hits]==pink[hits[0]]):
            raise ValueError(f'Unmatched boughs at {root}')
        yield Tree(root, points, cards[hits], bool(pink[hits[0]]))


def classify(trees):
    # Relative scores avoid putting every naturally small tree in one group.
    # Select an actual example closest to each group's typical proportions.
    raw = np.array([t.features() for t in trees])
    z = (raw-raw.mean(axis=0))/np.maximum(raw.std(axis=0), .001)
    z[:,0] -= z[:,1]*.28
    z[:,1] -= z[:,2]*.45
    z[:,3] += z[:,1]*.28
    classes = z.argmax(axis=1)
    for form in range(6):
        members = np.flatnonzero(classes==form)
        if not len(members):
            raise ValueError('No sample for form '+str(form))
        for i in members:
            trees[i].form = form
        d = np.linalg.norm(z[members]-np.median(z[members],axis=0), axis=1)
        trees[members[d.argmin()]].sample = True


def build(out):
    out.mkdir(parents=True, exist_ok=True)
    groups = {}
    for extra, file in enumerate(('Assets/Resources/Rendering/HewanScenery.fbx',
                                  'Assets/Art/HewanVillage/HewanBuildingLots.fbx')):
        layers = {(k,leaf):data for k,leaf,data in geometry(Path(file),extra)}
        for key,leaf in sorted(layers):
            if leaf or (key,True) not in layers:
                continue
            trees = list(extract(layers[key,False],layers[key,True]))
            if trees:
                groups[key] = trees
    def distant(k):
        return k.startswith('Hills_') or k == 'SpottedGarden'
    near = [t for k,lots in groups.items() if not distant(k) for t in lots]
    for color in (False,True):
        classify([t for t in near if t.pink == color])
    print('Shapes',[(c,np.bincount([t.form for t in near if t.pink==c])) for c in (False,True)])
    print('Groups',len(groups),'near',len(near),'far',sum(map(len,groups.values()))-len(near))
    with (out/'HewanTrees.hewanforest').open('wb') as f:
        f.write(struct.pack('<4si',b'HWF1',len(groups)))
        for key,trees in groups.items():
            name = key.encode('ascii')
            f.write(struct.pack('B',len(name))+name+struct.pack('<?i',distant(key),len(trees)))
            for t in trees:
                f.write(struct.pack('<3f?i?',*t.root,t.pink,t.form,t.sample))
                f.write(t.wood.astype('<f4').tobytes())
                if not distant(key):
                    f.write(t.cards.astype('<f4').tobytes())


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output',type=Path)
    build(parser.parse_args().output)
