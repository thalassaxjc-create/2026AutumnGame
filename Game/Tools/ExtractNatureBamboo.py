"""Extract meshes from voxelbunny Nature bamboo (Blender 2.51) into OBJ files."""
from __future__ import annotations

import gzip
import pathlib
import struct
from collections import defaultdict

BLEND = pathlib.Path(r"D:\浏览器下载\Nature bamboo rc1\voxelbunny_voxelbunny_nature_bamboo.blend")
OUT = pathlib.Path(r"D:\AutumnGame\Game\Assets\Art\NatureBamboo")


def align(offset: int, size: int) -> int:
    return (offset + size - 1) // size * size


def parse_dna(payload: bytes, endian: str) -> tuple[list[str], list[str], list[int], list[tuple[str, list[tuple[str, str, int]]]]]:
    assert payload[:4] == b"SDNA"
    off = 4
    assert payload[off:off + 4] == b"NAME"
    off += 4
    name_count = struct.unpack_from(endian + "I", payload, off)[0]
    off += 4
    names = []
    for _ in range(name_count):
        end = payload.index(b"\x00", off)
        names.append(payload[off:end].decode("latin1"))
        off = end + 1
    off = align(off, 4)
    assert payload[off:off + 4] == b"TYPE"
    off += 4
    type_count = struct.unpack_from(endian + "I", payload, off)[0]
    off += 4
    types = []
    for _ in range(type_count):
        end = payload.index(b"\x00", off)
        types.append(payload[off:end].decode("latin1"))
        off = end + 1
    off = align(off, 4)
    assert payload[off:off + 4] == b"TLEN"
    off += 4
    lengths = list(struct.unpack_from(endian + f"{type_count}H", payload, off))
    off += 2 * type_count
    off = align(off, 4)
    assert payload[off:off + 4] == b"STRC"
    off += 4
    struct_count = struct.unpack_from(endian + "I", payload, off)[0]
    off += 4
    structs = []
    for _ in range(struct_count):
        type_index, field_count = struct.unpack_from(endian + "HH", payload, off)
        off += 4
        fields = []
        for _ in range(field_count):
            field_type, field_name = struct.unpack_from(endian + "HH", payload, off)
            off += 4
            fields.append((types[field_type], names[field_name], lengths[field_type]))
        structs.append((types[type_index], fields))
    return names, types, lengths, structs


def field_size(name: str, type_len: int, ptr: int) -> int:
    n = name
    while n.startswith("*"):
        return ptr
    if n.startswith("("):
        return ptr
    count = 1
    while "[" in n:
        start = n.rfind("[")
        end = n.rfind("]")
        count *= int(n[start + 1:end])
        n = n[:start]
    return type_len * count


def struct_map(structs, types, lengths, ptr: int):
    lookup = {}
    for index, (name, fields) in enumerate(structs):
        offsets = {}
        off = 0
        for type_name, field_name, type_len in fields:
            offsets[field_name] = (off, type_name, type_len)
            off += field_size(field_name, type_len, ptr)
        lookup[name] = (index, off, offsets)
    return lookup


def read_ptr(data: bytes, off: int, endian: str, ptr: int) -> int:
    fmt = endian + ("Q" if ptr == 8 else "I")
    return struct.unpack_from(fmt, data, off)[0]


def cstring(data: bytes, off: int, length: int) -> str:
    raw = data[off:off + length]
    return raw.split(b"\x00", 1)[0].decode("latin1", "replace")


def main() -> None:
    raw = BLEND.read_bytes()
    data = gzip.decompress(raw)
    header = data[:12]
    endian = "<" if header[7:8] == b"_" else ">"
    ptr = 8 if header[8:9] == b"-" else 4
    off = 12
    blocks = []
    by_old = {}
    dna_payload = None
    while off + 16 < len(data):
        code = data[off:off + 4]
        size = struct.unpack_from(endian + "I", data, off + 4)[0]
        p = off + 8
        old = read_ptr(data, p, endian, ptr)
        p += ptr
        sdna, count = struct.unpack_from(endian + "II", data, p)
        p += 8
        payload = data[p:p + size]
        blocks.append((code, old, sdna, count, payload))
        by_old[old] = (code, sdna, count, payload)
        if code == b"DNA1":
            dna_payload = payload
        if code == b"ENDB":
            break
        off = p + size

    names, types, lengths, structs = parse_dna(dna_payload, endian)
    lookup = struct_map(structs, types, lengths, ptr)
    sdna_to_name = {index: name for name, (index, _, _) in lookup.items()}

    def view(struct_name: str, blob: bytes, index: int = 0):
        _, size, fields = lookup[struct_name]
        start = index * size
        return blob[start:start + size], fields

    def get(blob: bytes, fields: dict, field: str, fmt: str):
        off, _, _ = fields[field]
        return struct.unpack_from(endian + fmt, blob, off)[0]

    objects = []
    meshes = {}
    for code, old, sdna, count, payload in blocks:
        kind = sdna_to_name.get(sdna, "")
        if kind == "Object":
            blob, fields = view("Object", payload)
            name = cstring(blob, fields["id"][0] + lookup["ID"][2]["name[24]"][0], 24)
            loc = struct.unpack_from(endian + "3f", blob, fields["loc[3]"][0])
            size = struct.unpack_from(endian + "3f", blob, fields["size[3]"][0])
            rot = struct.unpack_from(endian + "3f", blob, fields["rot[3]"][0])
            obmat = struct.unpack_from(endian + "16f", blob, fields["obmat[4][4]"][0])
            data_ptr = get(blob, fields, "*data", "I")
            obtype = get(blob, fields, "type", "h")
            objects.append((name, loc, size, rot, obmat, data_ptr, obtype))
        elif kind == "Mesh":
            blob, fields = view("Mesh", payload)
            name = cstring(blob, fields["id"][0] + lookup["ID"][2]["name[24]"][0], 24)
            totvert = get(blob, fields, "totvert", "i")
            totface = get(blob, fields, "totface", "i")
            mvert = get(blob, fields, "*mvert", "I")
            mface = get(blob, fields, "*mface", "I")
            meshes[old] = (name, totvert, totface, mvert, mface, payload)

    print("objects", len(objects), "meshes", len(meshes))
    for name, loc, size, rot, obmat, data_ptr, obtype in objects:
        mesh_name = meshes.get(data_ptr, ("?",))[0]
        print(f"{name:24} type={obtype} loc={loc} size={size} mesh={mesh_name}")

    def load_verts(ptr_value: int, count: int):
        _, _, _, payload = by_old[ptr_value]
        _, vsize, vfields = lookup["MVert"]
        verts = []
        for i in range(count):
            blob = payload[i * vsize:(i + 1) * vsize]
            co = struct.unpack_from(endian + "3f", blob, vfields["co[3]"][0])
            verts.append(co)
        return verts

    def load_faces(ptr_value: int, count: int):
        _, _, _, payload = by_old[ptr_value]
        _, fsize, ffields = lookup["MFace"]
        faces = []
        for i in range(count):
            blob = payload[i * fsize:(i + 1) * fsize]
            v1 = struct.unpack_from(endian + "i", blob, ffields["v1"][0])[0]
            v2 = struct.unpack_from(endian + "i", blob, ffields["v2"][0])[0]
            v3 = struct.unpack_from(endian + "i", blob, ffields["v3"][0])[0]
            v4 = struct.unpack_from(endian + "i", blob, ffields["v4"][0])[0]
            if v4 != 0:
                faces.append((v1, v2, v3, v4))
            else:
                faces.append((v1, v2, v3))
        return faces

    OUT.mkdir(parents=True, exist_ok=True)
    mesh_cache = {}
    for old, (name, totvert, totface, mvert, mface, _) in meshes.items():
        verts = load_verts(mvert, totvert)
        faces = load_faces(mface, totface)
        mesh_cache[old] = (name, verts, faces)
        safe = "".join(ch if ch.isalnum() or ch in "._-" else "_" for ch in name.strip())
        obj_path = OUT / f"{safe}.obj"
        with obj_path.open("w", encoding="utf-8") as handle:
            handle.write(f"# {name} from voxelbunny Nature bamboo\n")
            for x, y, z in verts:
                handle.write(f"v {x:.6f} {z:.6f} {y:.6f}\n")
            for face in faces:
                handle.write("f " + " ".join(str(i + 1) for i in face) + "\n")
        print("wrote", obj_path.name, "verts", totvert, "faces", totface)

    # Combined clump using object transforms (Blender XYZ -> Unity X Z Y, rot is Euler XYZ).
    combined = OUT / "NatureBambooClump.obj"
    with combined.open("w", encoding="utf-8") as handle:
        handle.write("# combined Nature bamboo clump, credit voxelbunny CC-BY 3.0\n")
        voff = 0
        used = 0
        for name, loc, size, rot, obmat, data_ptr, obtype in objects:
            if data_ptr not in mesh_cache or obtype != 1:
                continue
            mesh_name, verts, faces = mesh_cache[data_ptr]
            handle.write(f"o {name.strip()}\n")
            for x, y, z in verts:
                wx = obmat[0] * x + obmat[4] * y + obmat[8] * z + obmat[12]
                wy = obmat[1] * x + obmat[5] * y + obmat[9] * z + obmat[13]
                wz = obmat[2] * x + obmat[6] * y + obmat[10] * z + obmat[14]
                handle.write(f"v {wx:.6f} {wz:.6f} {wy:.6f}\n")
            for face in faces:
                handle.write("f " + " ".join(str(voff + i + 1) for i in face) + "\n")
            voff += len(verts)
            used += 1
        print("combined objects", used, "verts", voff)


if __name__ == "__main__":
    main()
