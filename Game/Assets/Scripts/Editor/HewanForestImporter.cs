using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

// Stable subasset names keep edits on scene instances and prefabs intact when
// the brush style or grass density triggers a fresh import.
[ScriptedImporter(3, "hewanforest")]
public sealed class HewanForestImporter : ScriptedImporter
{
    internal const string Source = "Assets/Art/HewanVillage/HewanTrees.hewanforest";
    internal const string World = "Assets/Resources/Rendering/HewanScenery.fbx";
    internal const string Lots = "Assets/Art/HewanVillage/HewanBuildingLots.fbx";

    internal const string LibraryPath = "Assets/Editor/Rendering/HewanTreeLibrary.json";

    // The original sweeps stay in the source file. Enable only when recovering
    // a pre-library layout or picking an additional prototype from the survey.
    [SerializeField, Tooltip("导入全部原始树形，用于恢复旧场景或补充原型。")]
    bool importAllSourceTrees;

    [Serializable]
    internal sealed class Library
    {
        public string[] basic;
        public string[] landmarks;

        public static Library Read() => JsonUtility.FromJson<Library>(File.ReadAllText(LibraryPath));
    }

    [Serializable]
    internal sealed class Layout
    {
        public List<Batch> batches = new();
    }

    [Serializable]
    internal sealed class Batch
    {
        public string key;
        public bool far;
        public List<Tree> trees = new();
    }

    [Serializable]
    internal sealed class Tree
    {
        public string id;
        public Vector3 root;
        public int form;
        public bool pink, sample;
        public Vector3[] tips;
        [NonSerialized] public Vector3[] wood, cards;
        [NonSerialized] public bool omitGeometry;
    }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        ctx.DependsOnSourceAsset(LibraryPath);
        var library = Library.Read();
        var pending = new HashSet<string>(library.basic, StringComparer.Ordinal);
        pending.UnionWith(library.landmarks);
        if (pending.Count == 0 || pending.Count != library.basic.Length + library.landmarks.Length)
            throw new InvalidDataException("树形编号为空或重复 " + LibraryPath);

        var sources = new Dictionary<string, MeshFilter>();
        foreach (var path in new[] { World, Lots })
        {
            ctx.DependsOnArtifact(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) throw new InvalidDataException(path);
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                sources[mf.name] = mf;
        }
        ctx.DependsOnSourceAsset(HewanTreeStyle.Source);
        var result = new Layout();
        var brush = new HewanFoliageImporter.TreeBrush(ctx);
        foreach (var batch in ReadBatches(ctx.assetPath))
        {
            result.batches.Add(batch);
            if (!batch.far)
                foreach (var tree in batch.trees)
                    tree.omitGeometry = !pending.Remove(tree.id) && !importAllSourceTrees;

            var wood = sources["Town_" + batch.key];
            var leaves = sources["Town_" + batch.key + "_Leaves"];
            var fix = Matrix4x4.Rotate(Quaternion.Euler(0,180,0));
            var frame = fix * wood.transform.localToWorldMatrix;
            if ((frame.MultiplyPoint3x4(batch.trees[0].wood[0]) - batch.trees[0].root).sqrMagnitude > 4)
                throw new InvalidDataException("FBX axes changed: " + batch.key);
            Split(ctx, batch, wood.sharedMesh, frame, false);
            Split(ctx, batch, leaves.sharedMesh, frame, true);
            if (!batch.far) brush.Crowns(batch, wood.transform.localToWorldMatrix, fix);
        }
        if (pending.Count > 0) throw new InvalidDataException("树形编号不在模型中 " + string.Join(", ",pending));
        var catalog = new TextAsset(JsonUtility.ToJson(result)) { name = "HewanTrees" };
        ctx.AddObjectToAsset("index", catalog);
        ctx.SetMainObject(catalog);
    }

    // Shared survey parser. The FBX importer only depends on the raw source.
    internal static IEnumerable<Batch> ReadBatches(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "HWF1") throw new InvalidDataException(path);
        int count = reader.ReadInt32();
        for (int n = 0; n < count; n++)
        {
            var batch = new Batch { key = reader.ReadString(), far = reader.ReadBoolean() };
            int size = reader.ReadInt32();
            for (int i = 0; i < size; i++)
            {
                var tree = new Tree {
                    id = batch.key + "_" + (i+1).ToString("D2"),
                    root = Point(reader, false), pink = reader.ReadBoolean(),
                    form = reader.ReadInt32(), sample = reader.ReadBoolean(),
                    wood = new Vector3[227], tips = new Vector3[batch.far ? 0 : 5]
                };
                // FBX stores Blender XYZ. Unity mirrors local X and applies the
                // up-axis rotation at the model level, before the village's half turn.
                for (int j = 0; j < tree.wood.Length; j++) tree.wood[j] = Point(reader, true);
                if (!batch.far)
                {
                    tree.cards = new Vector3[45];
                    for (int j = 0; j < tree.cards.Length; j++) tree.cards[j] = Point(reader, true);
                }
                batch.trees.Add(tree);
            }
            yield return batch;
        }
    }

    static Vector3 Point(BinaryReader r, bool local)
    {
        float x = r.ReadSingle(), z = r.ReadSingle(), h = r.ReadSingle();
        return local ? new Vector3(-x,z,h) : new Vector3(x,h,z);
    }

    // Use vertex membership from the original sweep, not a distance to a
    // trunk. Overlapping branches, nearby boulders and bamboo stay distinct.
    internal static Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 1000f);

    sealed class Part
    {
        public readonly List<int> triangles = new();
        public readonly List<int> vertices = new();
    }

    static void Split(AssetImportContext ctx, Batch batch, Mesh source, Matrix4x4 frame, bool foliage)
    {
        if (source.subMeshCount != 1) throw new InvalidDataException(source.name);
        using var view = MeshUtility.AcquireReadOnlyMeshData(source);
        var data = view[0];
        int n = data.vertexCount;
        using var points = new NativeArray<Vector3>(n, Allocator.Temp);
        using var normals = new NativeArray<Vector3>(n, Allocator.Temp);
        using var colors = new NativeArray<Color32>(n, Allocator.Temp);
        using var uv = new NativeArray<Vector2>(n, Allocator.Temp);
        bool hasTreeTone = batch.far && !foliage && data.HasVertexAttribute(VertexAttribute.TexCoord2);
        using var tone = new NativeArray<Vector2>(hasTreeTone ? n : 0, Allocator.Temp);
        using var shape = new NativeArray<Vector2>(foliage ? n : 0, Allocator.Temp);
        using var indices = new NativeArray<int>(data.GetSubMesh(0).indexCount, Allocator.Temp);
        data.GetVertices(points);
        data.GetNormals(normals);
        data.GetColors(colors);
        data.GetUVs(0, uv);
        if (foliage) data.GetUVs(1, shape);
        if (hasTreeTone) data.GetUVs(2, tone);
        data.GetIndices(indices, 0);

        var owners = new Dictionary<Vector3Int,int>();
        if (!foliage)
            for (int i = 0; i < batch.trees.Count; i++)
                foreach (var point in batch.trees[i].wood) owners[Key(point)] = batch.far ? 1 : i+1;
        var parts = new Part[1 + (batch.far || foliage ? 1 : batch.trees.Count)];
        for (int i = 0; i < parts.Length; i++) parts[i] = new Part();
        var ids = new int[n];
        var remap = new int[n];
        for (int i = 0; i < n; i++)
        {
            if (foliage) ids[i] = shape[i].x >= 0 && Mathf.Abs(shape[i].y) > .875f ? 1 : 0;
            else owners.TryGetValue(Key(points[i]), out ids[i]);
            var part = parts[ids[i]];
            remap[i] = part.vertices.Count;
            part.vertices.Add(i);
        }
        for (int i = 0; i < indices.Length; i+=3)
        {
            int a = indices[i], b = indices[i+1], c = indices[i+2];
            if (ids[a] != ids[b] || ids[b] != ids[c]) throw new InvalidDataException("Mixed triangle " + source.name);
            var tris = parts[ids[a]].triangles;
            tris.Add(remap[a]); tris.Add(remap[b]); tris.Add(remap[c]);
        }

        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (i > 0 && foliage && !batch.far) continue; // Rebuild exactly five anchored crowns below.
            bool local = i > 0 && !batch.far;
            if (i > 0 && !foliage && part.triangles.Count != 394*3*(batch.far ? batch.trees.Count : 1))
                throw new InvalidDataException("Incomplete tree " + source.name + " " + i + " " + part.triangles.Count/3);
            // Partition every source tree first so discarded trunks never leak
            // into the ground, building or far-forest mesh.
            if (local && batch.trees[i-1].omitGeometry) continue;
            string key = i == 0 ? batch.key + (foliage ? "_Ground" : "_Scenery")
                : batch.far ? batch.key + (foliage ? "_Leaves" : "_Forest")
                : batch.trees[i-1].id + "_Trunk";
            var root = local ? batch.trees[i-1].root : Vector3.zero;
            var mesh = new Mesh { name = key };
            ctx.AddObjectToAsset(key, mesh);
            int count = part.vertices.Count;
            if (count == 0) continue;
            var pos = new Vector3[count];
            var norm = new Vector3[count];
            var dye = new Color32[count];
            var coord = new Vector2[count];
            var extra = foliage || (hasTreeTone && i > 0) ? new Vector2[count] : null;
            for (int j = 0; j < count; j++)
            {
                int v = part.vertices[j];
                pos[j] = local ? frame.MultiplyPoint3x4(points[v]) - root : points[v];
                norm[j] = local ? frame.MultiplyVector(normals[v]).normalized : normals[v];
                dye[j] = colors[v];
                coord[j] = uv[v];
                if (foliage) extra[j] = shape[v];
                else if (extra != null) extra[j] = tone[v];
            }
            if (count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = pos;
            mesh.normals = norm;
            mesh.colors32 = dye;
            mesh.uv = coord;
            if (foliage) mesh.uv2 = extra;
            else if (extra != null) mesh.uv3 = extra;
            mesh.SetTriangles(part.triangles, 0);
            if (foliage) mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one*.28f);
        }
    }
}

sealed partial class HewanFoliageImporter
{
    // Run the existing painted/card brushes on each branch separately. World-space
    // seeds and normals stay identical, only the pivot moves to the branch tip.
    internal sealed class TreeBrush
    {
        readonly AssetImportContext ctx;
        readonly Corner[][] brushes;
        internal TreeBrush(AssetImportContext context)
        {
            ctx = context;
            if (HewanTreeStyle.UsesCards)
            {
                ctx.DependsOnSourceAsset(BrushLibrary);
                brushes = ReadBrushes();
            }
        }

        internal void Crowns(HewanForestImporter.Batch batch, Matrix4x4 importerFrame, Matrix4x4 fix)
        {
            var stems = new List<Bounds>();
            foreach (var tree in batch.trees)
            {
                var bounds = new Bounds(importerFrame.MultiplyPoint3x4(tree.wood[0]),Vector3.zero);
                for (int i = 1; i < 42; i++) bounds.Encapsulate(importerFrame.MultiplyPoint3x4(tree.wood[i]));
                if (bounds.size.y > 1.2f && bounds.size.y > 2 * Mathf.Max(bounds.size.x,bounds.size.z)) stems.Add(bounds);
            }

            foreach (var tree in batch.trees)
            {
                WoodAxis Axis(int start,int count,int sides)
                {
                    var points = new List<Vector3>(count);
                    for (int j = 0; j < count; j++) points.Add(importerFrame.MultiplyPoint3x4(tree.wood[start+j]));
                    return new WoodAxis(points,sides);
                }
                var stem = Axis(0,42,7);
                for (int i = 0; i < 5; i++)
                {
                    var tip = importerFrame.MultiplyPoint3x4(tree.cards[i*9+4]);
                    var bounds = new Bounds(tip,Vector3.zero);
                    for (int j = 0; j < 9; j++) bounds.Encapsulate(importerFrame.MultiplyPoint3x4(tree.cards[9*i+j]));
                    float radius = Mathf.Max(.12f, Mathf.Max(bounds.size.x,bounds.size.z)*.542f);
                    Vector3 pivot = fix.MultiplyPoint3x4(tip);
                    tree.tips[i] = pivot - tree.root;
                    if (tree.omitGeometry) continue;
                    var outMesh = new FoliageMesh(Matrix4x4.Translate(-pivot)*fix,fix);
                    if (brushes == null)
                        outMesh.AddPaintedCluster(FitPaintedCluster(stems,bounds.center,radius,tree.pink));
                    else
                    {
                        var limb = Axis(102+25*i,15,5);
                        float r = Mathf.Clamp(radius*.88f, .235f*stem.Height,.32f*stem.Height);
                        outMesh.AddCluster(new Cluster(bounds.center,limb.root,r,tree.pink,false,limb.tip-limb.joint,stem),brushes);
                    }
                    var mesh = new Mesh { name = tree.id + "_Crown" + i };
                    ctx.AddObjectToAsset(mesh.name,mesh);
                    mesh.SetVertices(outMesh.positions);
                    mesh.SetNormals(outMesh.normals);
                    mesh.SetColors(outMesh.colors);
                    mesh.SetUVs(0,outMesh.uv);
                    mesh.SetUVs(1,outMesh.shape);
                    mesh.SetTriangles(outMesh.indices,0);
                    mesh.bounds = new Bounds(mesh.bounds.center,mesh.bounds.size + Vector3.one*.28f);
                }
            }
        }
    }
}
