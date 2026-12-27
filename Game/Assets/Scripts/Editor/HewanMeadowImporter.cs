using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Reimporting the density settings only updates the mesh subassets. Placement,
// deletion and prefab overrides are owned by WorldScene, never by the importer.
[ScriptedImporter(4, "hewanmeadow")]
public sealed class HewanMeadowImporter : ScriptedImporter
{
    internal const string Source = "Assets/Art/HewanVillage/HewanGrass.hewanmeadow";
    internal const string Library = "Assets/Art/HewanVillage/Grass";

    public override void OnImportAsset(AssetImportContext ctx)
    {
        ctx.DependsOnSourceAsset(HewanMeadowSettings.Source);
        var settings = HewanMeadowSettings.Read();
        var models = new Dictionary<string, MeshFilter>();
        foreach (var path in new[] { HewanForestImporter.World, HewanForestImporter.Lots })
        {
            ctx.DependsOnArtifact(path);
            foreach (var f in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name == "Town_CherryBank")
                    HewanFoliageImporter.GrassPatch.KeepBank(ctx, f);
                else if (f.name.StartsWith("Town_Bracken_", StringComparison.Ordinal) || f.name is
                    "Town_Rest_Balcony_Leaves" or "Town_Hills_-4_0_Leaves" or "Town_Hills_-4_1_Leaves")
                    models.Add(f.name, f);
            }
        }

        foreach (string line in File.ReadLines(ctx.assetPath))
        {
            // Each row starts with a stable id and the pivot in village coordinates.
            // Subsequent groups of eight floats are original pre-optimization FBX
            // planting bounds (centre, extents), wind weight and path clearance.
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string key = words[0];
            bool forest = key.StartsWith("Bracken_", StringComparison.Ordinal);
            int header = forest ? 7 : 4;
            if (words.Length <= header || (words.Length - header) % 8 != 0) throw new InvalidDataException(key);
            int i = 1;
            float Next() => float.Parse(words[i++], CultureInfo.InvariantCulture);
            Vector3 Point() => new(Next(), Next(), Next());
            var pivot = Point();
            // The existing FBX bed may have been moved independently of the moss and bamboo fringe.
            var offset = forest ? Point() : Vector3.zero;
            var patch = new HewanFoliageImporter.GrassPatch(pivot);
            while (i < words.Length)
            {
                var bounds = new Bounds(Point(), Point() * 2);
                patch.Plant(bounds, Next(), settings, Next());
            }
            if (forest) patch.AddForest(models["Town_" + key + "_Leaves"], pivot - offset);
            patch.Save(ctx, "Grass_" + key);
        }

        // These three scene objects include hanging planters or distant tree crowns.
        foreach (var pair in models)
            if (!pair.Key.StartsWith("Town_Bracken_", StringComparison.Ordinal))
                HewanFoliageImporter.GrassPatch.KeepCanopy(ctx, pair.Value);

        foreach (var shape in Courtyard)
        {
            var patch = new HewanFoliageImporter.GrassPatch();
            foreach (var shoot in shape.Value) patch.Shoot(shoot, settings);
            patch.Save(ctx, "Grass_" + shape.Key);
        }
        var catalog = new TextAsset(string.Join("\n", Courtyard.Keys)) { name = "HewanGrass" };
        ctx.AddObjectToAsset("catalog", catalog);
        ctx.SetMainObject(catalog);
    }

    // Sparse, hand-placed crowns. Dimensions are in metres. Keep the central
    // gaps open at higher density by adding blades only at existing roots.
    internal readonly struct Shoot
    {
        public readonly float x, z, width, height, seed, flower;
        public Shoot(float x, float z, float w, float h, float seed, float flower = -1)
        {
            this.x = x; this.z = z; width = w; height = h; this.seed = seed; this.flower = flower;
        }
    }

    internal static readonly Dictionary<string, Shoot[]> Courtyard = new()
    {
        ["石缝短芽"] = new Shoot[] { new(0, 0, .29f, .18f, .23f), new(.16f, .03f, .13f, .11f, .82f) },
        ["三两丛"] = new Shoot[] {
            new(-.28f, -.06f, .22f, .17f, .31f), new(.02f, .08f, .36f, .26f, .65f),
            new(.31f, -.07f, .14f, .13f, .09f) },
        ["零星白花"] = new Shoot[] {
            new(-.44f, .17f, .24f, .18f, .29f), new(-.12f, .04f, .38f, .26f, .86f, .78f),
            new(.05f, -.16f, .21f, .13f, .11f), new(.44f, .06f, .18f, .14f, .68f) }
    };
}

sealed partial class HewanFoliageImporter
{
    internal sealed class GrassPatch
    {
        enum Part { Grass, Canopy, Bank }
        readonly FoliageMesh data;

        public GrassPatch(Vector3 pivot)
        {
            var flip = Matrix4x4.Scale(new Vector3(-1, 1, -1));
            data = new FoliageMesh(Matrix4x4.Translate(-pivot) * flip, flip);
        }

        public GrassPatch() => data = new FoliageMesh(Matrix4x4.identity, Matrix4x4.identity);

        public void Plant(Bounds bounds, float wind, HewanMeadowSettings settings, float clearance)
            => data.AddGround(bounds, wind, false, settings, clearance);

        public void Shoot(HewanMeadowImporter.Shoot s, HewanMeadowSettings settings)
            => data.AddShortGrass(s, settings);

        public void AddForest(MeshFilter source, Vector3 pivot)
        {
            var flip = Matrix4x4.Scale(new Vector3(-1, 1, -1));
            Append(source.sharedMesh, Matrix4x4.Translate(-pivot) * flip * source.transform.localToWorldMatrix, Part.Grass);
        }

        public static void KeepCanopy(AssetImportContext ctx, MeshFilter source)
        {
            var patch = new GrassPatch();
            patch.Append(source.sharedMesh, Matrix4x4.identity, Part.Canopy);
            patch.Save(ctx, "Canopy_" + source.name);
        }

        // The editable shrubs supply their own stems. Keep the source FBX intact
        // and retain the mesh name used by HewanScenery.SurfaceKind for this bank.
        public static void KeepBank(AssetImportContext ctx, MeshFilter source)
        {
            var patch = new GrassPatch();
            patch.Append(source.sharedMesh, Matrix4x4.identity, Part.Bank);
            patch.Save(ctx, source.name);
        }

        // FBX mesh optimization can reorder vertices. Preserve UV2, colour and normals
        // by following the index buffer, even with Read/Write disabled on the FBX.
        void Append(Mesh mesh, Matrix4x4 transform, Part part)
        {
            if (mesh.subMeshCount != 1) throw new InvalidDataException(mesh.name);
            using var view = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var m = view[0];
            int count = m.vertexCount;
            using var points = new NativeArray<Vector3>(count, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(count, Allocator.Temp);
            using var colors = new NativeArray<Color32>(count, Allocator.Temp);
            using var uv = new NativeArray<Vector2>(count, Allocator.Temp);
            bool bank = part == Part.Bank;
            using var shape = new NativeArray<Vector2>(bank ? 0 : count, Allocator.Temp);
            using var indices = new NativeArray<int>(m.GetSubMesh(0).indexCount, Allocator.Temp);
            m.GetVertices(points);
            m.GetNormals(normals);
            m.GetColors(colors);
            m.GetUVs(0, uv);
            if (!bank) m.GetUVs(1, shape);
            m.GetIndices(indices, 0);
            var normalMatrix = transform.inverse.transpose;
            var map = new int[count];
            for (int i = 0; i < count; i++)
            {
                // HewanBackLane.py tags rocks with -1 and turf, blades and petals
                // with -2 in UV0.y. The old woody sweeps alone use zero.
                bool keep = bank ? uv[i].y < -.5f : (shape[i].x < 0) == (part == Part.Grass);
                if (!keep) { map[i] = -1; continue; }
                map[i] = data.positions.Count;
                data.positions.Add(transform.MultiplyPoint3x4(points[i]));
                data.normals.Add(normalMatrix.MultiplyVector(normals[i]).normalized);
                data.colors.Add(colors[i]);
                data.uv.Add(uv[i]);
                if (!bank) data.shape.Add(shape[i]);
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = map[indices[i]], b = map[indices[i + 1]], c = map[indices[i + 2]];
                if (a < 0 && b < 0 && c < 0) continue;
                if (a < 0 || b < 0 || c < 0) throw new InvalidDataException(mesh.name);
                data.indices.Add(a); data.indices.Add(b); data.indices.Add(c);
            }
        }

        public void Save(AssetImportContext ctx, string key)
        {
            if (data.indices.Count == 0) throw new InvalidDataException(key);
            var mesh = new Mesh { name = key };
            ctx.AddObjectToAsset(key, mesh);
            if (data.positions.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(data.positions);
            mesh.SetNormals(data.normals);
            mesh.SetColors(data.colors);
            mesh.SetUVs(0, data.uv);
            if (data.shape.Count > 0) mesh.SetUVs(1, data.shape);
            mesh.SetTriangles(data.indices, 0);
            var bounds = mesh.bounds;
            bounds.Expand(.10f);
            mesh.bounds = bounds;
        }
    }

    sealed partial class FoliageMesh
    {
        public void AddShortGrass(HewanMeadowImporter.Shoot s, HewanMeadowSettings settings)
        {
            var foot = new Vector3(s.x, 0, s.z);
            float angle = (s.seed - .5f) * 1.45f;
            float width = s.width * settings.spread;
            float tone = .27f + s.seed * .23f;
            // Cross the two smallest planes too, so the thin fringe survives a turn along a wall.
            int blades = Mathf.Clamp(Mathf.RoundToInt(settings.density * (s.width >= .32f ? 3 : 2)), 1, 4);
            for (int i = 0; i < blades; i++)
            {
                float a = angle + i * 1.72f;
                var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var lean = Vector3.Cross(side, Vector3.up) * (i == 0 ? -1.24f : 1.38f);
                AddGrass(foot + lean * (i * width * .08f), side, lean, width * (1 - .17f * i),
                    s.height * (1.10f - .13f * i), Mathf.Repeat(s.seed + .39f * i, 1), tone + .095f * i);
            }
            if (s.flower >= 0 && settings.flowers > 0)
                AddGrass(foot + Vector3.forward * .04f, Vector3.right, Vector3.forward,
                    .28f * settings.spread, s.height * 1.56f, s.flower, tone, -3);
        }
    }
}
