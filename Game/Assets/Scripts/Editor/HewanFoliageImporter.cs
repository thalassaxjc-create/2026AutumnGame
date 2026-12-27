using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The FBX combines hundreds of unrelated plants per mesh. Work on connected
// cards while the importer owns the readable data, before vertex optimization.
sealed partial class HewanFoliageImporter : AssetPostprocessor
{
    const string Scenery = "Assets/Resources/Rendering/HewanScenery.fbx";

    sealed class Card
    {
        public readonly List<int> vertices = new(9);
        public Bounds bounds;
    }

    // Blender exports local Y-up corner data. Read once per import, never in play.
    const string BrushLibrary = "Assets/Editor/Rendering/HewanLeafCards.bytes";
    readonly struct Corner
    {
        public readonly Vector3 point, normal;
        public readonly Vector2 uv;
        public readonly Color32 data;

        public Corner(BinaryReader file)
        {
            point = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            normal = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            uv = new Vector2(file.ReadSingle(), file.ReadSingle());
            data = new Color32(file.ReadByte(), file.ReadByte(), file.ReadByte(), file.ReadByte());
        }
    }

    // Order matches TYPES in Tools/HewanLeafCards.py.
    enum Brush { Leader, Lateral, Fork, Hillside, Spire, Fan }
    const int BrushCount = (int)Brush.Fan + 1;

    static Corner[][] ReadBrushes()
    {
        using var file = new BinaryReader(File.OpenRead(BrushLibrary));
        if (new string(file.ReadChars(4)) != "HLC1" || file.ReadInt32() != BrushCount)
            throw new InvalidDataException("Re-export HewanLeafCards.bytes with Tools/HewanLeafCards.py.");
        var result = new Corner[BrushCount][];
        for (int i = 0; i < result.Length; ++i)
        {
            int count = file.ReadInt32();
            if (count <= 0 || count > 4096) throw new InvalidDataException("Invalid leaf card count.");
            var vertices = result[i] = new Corner[4 * count];
            for (int j = 0; j < vertices.Length; ++j) vertices[j] = new Corner(file);
        }
        return result;
    }

    public override uint GetVersion() => 28;

    void OnPostprocessModel(GameObject root)
    {
        bool lots = assetPath == "Assets/Art/HewanVillage/HewanBuildingLots.fbx";
        if (!lots && assetPath != Scenery) return;
        context.DependsOnSourceAsset(HewanTreeStyle.Source);
        bool cards = HewanTreeStyle.UsesCards;
        if (cards) context.DependsOnSourceAsset(BrushLibrary);
        context.DependsOnSourceAsset(HewanMeadowSettings.Source);
        var meadow = HewanMeadowSettings.Read();
        var brushes = cards ? ReadBrushes() : null;
        var meshes = root.GetComponentsInChildren<MeshFilter>(true);
        var batches = new Dictionary<string, MeshFilter>(StringComparer.Ordinal);
        foreach (var part in meshes) batches[part.name] = part;
        // Read only the survey file, not the forest artifact built from this FBX.
        var far = new Dictionary<string, HewanForestImporter.Batch>();
        if (!lots)
        {
            context.DependsOnSourceAsset(HewanForestImporter.Source);
            foreach (var batch in HewanForestImporter.ReadBatches(HewanForestImporter.Source))
                if (batch.far) far.Add("Town_" + batch.key + "_Leaves", batch);
        }
        // The fence boulders are four rings of seven vertices, in a separate
        // batch overlapping the ground cover from several adjacent tiles.
        batches.TryGetValue("Town_SpottedGarden", out var garden);
        var rocks = IslandBounds(garden, 28);
        // Match the half turn applied by HewanScenery to older model exports.
        string reference = lots ? "Town_GateWalls" : "Town_Brocade";
        float worldSign = batches.TryGetValue(reference, out var referenceMesh) && referenceMesh.sharedMesh &&
            (referenceMesh.transform.TransformPoint(referenceMesh.sharedMesh.bounds.center).x > 0f) != lots ? -1f : 1f;
        foreach (var filter in meshes)
        {
            if (!filter.name.StartsWith("Town_", StringComparison.Ordinal) ||
                !filter.name.EndsWith("_Leaves", StringComparison.Ordinal) || !filter.sharedMesh) continue;
            batches.TryGetValue(filter.name.Substring(0, filter.name.Length - "_Leaves".Length), out var wood);
            far.TryGetValue(filter.name, out var survey);
            Paint(filter.sharedMesh, filter.name, filter.transform, wood, rocks, brushes, meadow, worldSign, survey);
        }
    }

    static IEnumerable<Card> Cards(Mesh mesh, Vector3[] weld = null)
    {
        var links = new int[mesh.vertexCount];
        for (int i = 0; i < links.Length; i++) links[i] = i;
        int Root(int index)
        {
            while (index != links[index])
            {
                links[index] = links[links[index]];
                index = links[index];
            }
            return index;
        }
        // Trunk UV and hard-normal seams may split an otherwise continuous ring.
        if (weld != null)
        {
            var first = new Dictionary<Vector3,int>();
            for (int i = 0; i < weld.Length; i++)
            {
                if (first.TryGetValue(weld[i], out int index)) links[i] = index;
                else first.Add(weld[i], i);
            }
        }
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int parent = Root(triangles[i]);
            links[Root(triangles[i+1])] = parent;
            links[Root(triangles[i+2])] = parent;
        }
        var cards = new Dictionary<int, Card>();
        for (int i = 0; i < links.Length; i++)
        {
            int parent = Root(i);
            if (!cards.TryGetValue(parent, out var card)) cards.Add(parent, card = new Card());
            card.vertices.Add(i);
        }
        return cards.Values;
    }

    // The matching wood batch also contains rocks, branches and architecture.
    static List<Bounds> IslandBounds(MeshFilter wood, int count)
    {
        var result = new List<Bounds>();
        if (!wood || !wood.sharedMesh) return result;
        var mesh = wood.sharedMesh;
        var p = mesh.vertices;
        var toWorld = wood.transform.localToWorldMatrix;
        foreach (var island in Cards(mesh, p))
        {
            if (island.vertices.Count < count) continue;
            var bounds = new Bounds(toWorld.MultiplyPoint3x4(p[island.vertices[0]]), Vector3.zero);
            var unique = new HashSet<Vector3>();
            foreach (int index in island.vertices)
            {
                unique.Add(p[index]);
                if (unique.Count > count) break;
                bounds.Encapsulate(toWorld.MultiplyPoint3x4(p[index]));
            }
            if (unique.Count == count) result.Add(bounds);
        }
        return result;
    }

    // The original sweep in Tools/HewanScenery.py has six rings of seven
    // vertices per trunk and three rings of five per bough. Recover centres
    // from the wood, independently of FBX vertex ordering and UV seams.
    readonly struct WoodAxis
    {
        public readonly Vector3 root, joint, tip;
        public float Height => tip.y - root.y;

        public WoodAxis(List<Vector3> points, int sides)
        {
            points.Sort((a,b) => a.y.CompareTo(b.y));
            Vector3 Ring(int index)
            {
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < sides; i++) sum += points[index + i];
                return sum / sides;
            }
            root = Ring(0);
            joint = Ring(sides == 7 ? 21 : 5);
            tip = Ring(points.Count - sides);
        }
    }

    sealed class TreeAxes
    {
        readonly List<WoodAxis> trunks = new(), limbs = new();

        public TreeAxes(MeshFilter wood)
        {
            if (!wood || !wood.sharedMesh) return;
            Mesh mesh = wood.sharedMesh;
            var p = mesh.vertices;
            var matrix = wood.transform.localToWorldMatrix;
            var unique = new HashSet<Vector3>();
            var points = new List<Vector3>(42);
            foreach (var island in Cards(mesh, p))
            {
                if (island.vertices.Count < 15) continue;
                unique.Clear();
                points.Clear();
                foreach (int i in island.vertices)
                {
                    if (!unique.Add(p[i])) continue;
                    if (unique.Count > 42) break;
                    points.Add(matrix.MultiplyPoint3x4(p[i]));
                }
                if (unique.Count == 42)
                {
                    var stem = new WoodAxis(points, 7);
                    if (stem.Height > 1.2f && (stem.tip - stem.root).sqrMagnitude < 1.25f * stem.Height * stem.Height)
                        trunks.Add(stem);
                }
                else if (unique.Count == 15)
                {
                    var limb = new WoodAxis(points, 5);
                    if (limb.Height > .12f) limbs.Add(limb);
                }
            }
        }

        public Cluster Fit(Vector3 centre, float radius, bool blossom)
        {
            WoodAxis limb = default, stem = default;
            // The last branch ring is just below the original card centre.
            float nearest = .09f * radius * radius;
            foreach (var candidate in limbs)
            {
                float d = (candidate.tip - centre).sqrMagnitude;
                if (d >= nearest) continue;
                nearest = d;
                limb = candidate;
            }
            bool matched = limb.Height > 0;
            float best = matched ? .035f : .49f;
            foreach (var t in trunks)
            {
                // Match at the fork when possible. Nearby trees can overlap at their tips.
                Vector3 delta = matched ? limb.root - t.joint : centre - t.tip;
                float score = delta.sqrMagnitude / (t.Height * t.Height);
                if (score >= best) continue;
                stem = t;
                best = score;
            }
            if (stem.Height > 0)
                radius = Mathf.Clamp(radius * .88f, .235f * stem.Height, .32f * stem.Height);
            Vector3 origin = matched ? limb.root : stem.Height > 0 ? stem.joint : centre;
            Vector3 last = matched ? limb.tip - limb.joint : centre - origin;
            return new Cluster(centre, origin, radius, blossom, false, last, stem);
        }
    }

    // 255 is the ungraded default. Combine a fine per-tree variation with
    // a broader wash so that neighbouring crowns occasionally form a group.
    static byte ForestTone(Vector3 anchor)
    {
        float single = Mathf.Sin(4.37f * anchor.x + 7.13f * anchor.z + 2.51f * anchor.y);
        float wash = 2f * Mathf.PerlinNoise(37f + anchor.x * .13f, 53f + anchor.z * .13f) - 1f;
        float tone = Mathf.Clamp(.79f * single + .52f * wash, -1f, 1f);
        return (byte)Mathf.RoundToInt(127f + 126f * tone);
    }

    // A planted tree has five primary sprays. Match their original centre
    // vertices to the last branch rings, before either brush moves the tips.
    static List<(Vector3 tip, byte tone)> MarkForest(HewanForestImporter.Batch survey, MeshFilter wood)
    {
        var tips = new List<(Vector3, byte)>(5 * survey.trees.Count);
        var owners = new Dictionary<Vector3Int,byte>();
        var frame = wood.transform.localToWorldMatrix;
        foreach (var tree in survey.trees)
        {
            var root = tree.root;
            byte tone = ForestTone(frame.MultiplyPoint3x4(new Vector3(-root.x, root.z, root.y)));
            foreach (var p in tree.wood) owners[HewanForestImporter.Key(p)] = tone;
            for (int j = 0; j < 5; j++)
            {
                Vector3 end = Vector3.zero;
                for (int k = 0; k < 5; k++) end += tree.wood[102 + j*25 + 10 + k];
                tips.Add((frame.MultiplyPoint3x4(end / 5f), tone));
            }
        }
        // The bark shader already uses colour alpha for trim. Reserve a tagged
        // UV3 only on these five wood batches, leaving stones and banks untagged.
        var mesh = wood.sharedMesh;
        if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2))
            throw new InvalidDataException("Forest UV3 already in use: " + mesh.name);
        var vertices = mesh.vertices;
        var tags = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            if (owners.TryGetValue(HewanForestImporter.Key(vertices[i]), out byte tone))
                tags[i] = new Vector2(tone / 255f, -8f);
        mesh.uv3 = tags;
        return tips;
    }

    static void Paint(Mesh mesh, string name, Transform transform, MeshFilter wood, List<Bounds> rocks, Corner[][] brushes,
        HewanMeadowSettings meadow, float worldSign, HewanForestImporter.Batch survey)
    {
        var points = mesh.vertices;
        var uv = mesh.uv;
        var normal = new Vector3[points.Length];
        var data = new Vector2[points.Length];
        if (uv.Length != points.Length || mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1))
            throw new InvalidOperationException($"Check foliage UV layout on {name} before baking.");
        var toWorld = transform.localToWorldMatrix;
        var toMesh = toWorld.inverse;
        var toLocalNormal = toWorld.transpose;
        for (int i = 0; i < points.Length; i++) points[i] = toWorld.MultiplyPoint3x4(points[i]);

        var crowns = new List<Card>();
        var shrubs = new List<Bounds>();
        var ground = new List<(Bounds bounds, float wind)>();
        var colors = mesh.colors;
        // Keep the hanging baskets on the buildings. The garden batches also
        // use a green tree swatch as a third layer on top of the low bushes.
        bool garden = name.StartsWith("Town_Gardens_", StringComparison.Ordinal);
        bool planter = name is "Town_NorthRoof_Leaves" or "Town_Brocade_Leaves";
        var removed = new HashSet<int>();
        foreach (var card in Cards(mesh))
        {
            int first = card.vertices[0];
            card.bounds = new Bounds(points[first], Vector3.zero);
            foreach (int i in card.vertices) card.bounds.Encapsulate(points[i]);
            bool balcony = (name is "Town_Balcony_Leaves" or "Town_MarketTerrace_Leaves" or "Town_Rest_Balcony_Leaves")
                && card.bounds.min.y > 8f;
            bool isGround = garden || (!planter && !balcony && uv[first].y < .5f);
            if (!isGround) { crowns.Add(card); continue; }

            removed.UnionWith(card.vertices);
            var b = card.bounds;
            // The gate landing, workshop threshold and adjacent steps were
            // paved over the old garden patches. Keep the planted margins.
            float x = Mathf.Abs(b.center.x), z = Mathf.Abs(b.center.z);
            if (name == "Town_Gardens_0_1_Leaves" && x < 13f && z > 50f && z < 60f) continue;
            if (name == "Town_Gardens_-2_0_Leaves" && x > 39f && x < 44f && z > 33f && z < 36f) continue;
            if (name == "Town_Gardens_-2_1_Leaves" && x > 44f && x < 48.5f && z > 42f && z < 43.5f) continue;
            float wind = 0;
            if (colors.Length == points.Length)
                foreach (int i in card.vertices) wind = Mathf.Max(wind, colors[i].g);
            bool buried = false;
            foreach (var rock in rocks)
            {
                Vector3 delta = b.center - rock.center;
                if (Mathf.Abs(delta.y) > rock.extents.y + b.extents.y) continue;
                float dx = delta.x / Mathf.Max(.01f, rock.extents.x);
                float dz = delta.z / Mathf.Max(.01f, rock.extents.z);
                if (dx * dx + dz * dz > 1.1f) continue;
                buried = true;
                break;
            }
            if (!buried) ground.Add((b, wind));
        }

        bool painted = brushes == null;
        var axes = !painted && crowns.Count > 0 ? new TreeAxes(wood) : null;
        var stems = painted && crowns.Count > 0 ? PaintedStems(wood) : null;
        var tips = survey == null ? null : MarkForest(survey, wood);
        var clusters = new List<(Cluster crown, byte tone)>();
        foreach (var card in crowns)
        {
            Vector3 centre = card.bounds.center;
            float bend = 0, u = 0;
            foreach (int i in card.vertices)
            {
                if (colors.Length == points.Length) bend = Mathf.Max(bend, colors[i].g);
                u += uv[i].x;
            }
            u /= card.vertices.Count;
            // Each branch in HewanScenery consists of three intersecting sprays.
            // Their wind weights are .80 (primary), .64 and .86 (fillers).
            bool primary = Mathf.Abs(bend - .80f) < .015f;
            bool branch = primary || Mathf.Abs(bend - .64f) < .015f || Mathf.Abs(bend - .86f) < .015f;
            // The back-lane shrubs use the tree atlas, but the shorter
            // sprays in HewanBackLane.BOUGHS carry a distinct wind weight.
            if (name == "Town_Hills_-2_0_Leaves" && Mathf.Abs(bend - .397f) < .012f)
            {
                removed.UnionWith(card.vertices);
                shrubs.Add(card.bounds);
                continue;
            }
            bool distant = name.StartsWith("Town_Hills_", StringComparison.Ordinal) && Mathf.Abs(bend - .44f) < .015f;
            if (branch || distant)
            {
                removed.UnionWith(card.vertices);
                if (!primary && !distant) continue;
                float span = Mathf.Max(card.bounds.size.x, card.bounds.size.z);
                float radius = Mathf.Max(.12f, span * (distant ? .355f : .542f));
                byte tone = distant ? ForestTone(centre) : byte.MaxValue;
                if (primary && tips != null)
                {
                    // A spray is a 3x3 grid in one atlas quadrant. Only its
                    // middle vertex coincides with the original branch anchor.
                    int mid = card.vertices.FindIndex(i => Mathf.Abs(uv[i].y - .75f) < .01f &&
                        Mathf.Abs(Mathf.Abs(uv[i].x - .5f) - .25f) < .01f);
                    if (mid < 0) throw new InvalidDataException("Missing spray centre: " + name);
                    Vector3 tip = points[card.vertices[mid]];
                    float best = .12f * .12f;
                    int match = -1;
                    for (int j = 0; j < tips.Count; j++)
                    {
                        float d = (tip - tips[j].tip).sqrMagnitude;
                        if (d >= best) continue;
                        best = d;
                        match = j;
                    }
                    if (match < 0) throw new InvalidDataException("Unmatched far crown: " + name);
                    tone = tips[match].tone;
                    tips.RemoveAt(match);
                }
                var crown = distant ? new Cluster(centre, centre, radius, u > .5f, true)
                    : painted ? FitPaintedCluster(stems, centre, radius, u > .5f)
                    : axes.Fit(centre, radius, u > .5f);
                clusters.Add((crown, tone));
                continue;
            }

            // Potted and hanging foliage keeps its original cutout and UVs.
            foreach (int i in card.vertices)
            {
                var radial = points[i] - centre + Vector3.up * (.18f * card.bounds.extents.y);
                normal[i] = toLocalNormal.MultiplyVector(radial).normalized;
                data[i] = new Vector2(Mathf.Clamp01(.46f + .5f * radial.y / Mathf.Max(.05f, card.bounds.extents.y)), 0);
            }
        }

        // Keep one batched mesh and the original material. No runtime objects.
        var output = new FoliageMesh(toMesh, toLocalNormal);
        var remap = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            if (removed.Contains(i)) continue;
            remap[i] = output.positions.Count;
            output.positions.Add(toMesh.MultiplyPoint3x4(points[i]));
            output.normals.Add(normal[i]);
            output.uv.Add(uv[i]);
            output.shape.Add(data[i]);
            output.colors.Add(colors.Length == points.Length ? colors[i] : Color.white);
        }
        foreach (int i in mesh.triangles)
            if (!removed.Contains(i)) output.indices.Add(remap[i]);
        bool grove = name.StartsWith("Town_Bracken_", StringComparison.Ordinal);
        foreach (var plant in ground)
        {
            var p = plant.bounds.center;
            float clearance = GrovePathClearance(worldSign * new Vector2(p.x, p.z));
            if (clearance > .1f) output.AddGround(plant.bounds, plant.wind, grove, meadow, clearance);
        }
        foreach (var shrub in shrubs) output.AddBankShrub(shrub);
        if (tips != null && tips.Count != 0) throw new InvalidDataException("Missing far crowns: " + name);
        foreach (var (cluster, tone) in clusters)
        {
            int start = output.colors.Count;
            if (painted) output.AddPaintedCluster(cluster);
            else output.AddCluster(cluster, brushes);
            if (tone == byte.MaxValue) continue;
            for (int i = start; i < output.colors.Count; i++)
            {
                var c = output.colors[i];
                c.a = tone;
                output.colors[i] = c;
            }
        }
        // Keep the import buffer alive even when Read/Write is disabled on the FBX.
        mesh.SetTriangles(Array.Empty<int>(), 0, false);
        if (output.positions.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(output.positions);
        mesh.SetNormals(output.normals);
        mesh.SetColors(output.colors);
        mesh.SetUVs(0, output.uv);
        mesh.SetUVs(1, output.shape);
        mesh.SetTriangles(output.indices, 0);
        mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one * .28f);
    }

    readonly struct Cluster
    {
        public readonly Vector3 centre, origin;
        public readonly float radius;
        public readonly bool blossom, distant;

        public readonly WoodAxis stem;
        public readonly Vector3 last;

        public Cluster(Vector3 centre, Vector3 origin, float radius, bool blossom, bool distant,
            Vector3 last = default, WoodAxis stem = default)
        {
            this.last = last;
            this.stem = stem;
            this.centre = centre;
            this.origin = origin;
            this.radius = radius;
            this.blossom = blossom;
            this.distant = distant;
        }
    }

    // Same centre lines as Tools/HewanUnderstory.py. Some garden and hillside
    // batches overlap the grove, so apply this margin to all ground cover.
    static readonly (float halfWidth, Vector2[] path)[] GrovePaths =
    {
        (1.275f, new Vector2[] { new(-91.33f,14.5f), new(-92.52f,12.05f), new(-93.34f,14.28f),
            new(-93.15f,18.3f), new(-92.6f,22.3f), new(-90.9f,24.8f) }),
        (1.32f, new Vector2[] { new(-63.9f,18.34f), new(-66.15f,21.18f), new(-67.1f,23.9f),
            new(-69f,29.5f), new(-78f,36f) }),
        (1.35f, new Vector2[] { new(-50.5f,35.4f), new(-58.4f,41.4f), new(-62.8f,43.9f) }),
        (1.325f, new Vector2[] { new(-55.65f,43.14f), new(-58.4f,41.4f) })
    };

    static float GrovePathClearance(Vector2 p)
    {
        float clearance = float.PositiveInfinity;
        if (p.x < -97f || p.x > -47f || p.y < 9f || p.y > 47f) return clearance;
        foreach (var (halfWidth, path) in GrovePaths)
        {
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 delta = p - path[i - 1], edge = path[i] - path[i - 1];
                float t = Mathf.Clamp01(Vector2.Dot(delta, edge) / edge.sqrMagnitude);
                clearance = Mathf.Min(clearance, (delta - edge * t).magnitude - halfWidth);
            }
        }
        return clearance;
    }

    sealed partial class FoliageMesh
    {
        public readonly List<Vector3> positions = new(), normals = new();
        public readonly List<Vector2> uv = new(), shape = new();
        public readonly List<Color32> colors = new();
        public readonly List<int> indices = new();
        readonly Matrix4x4 toMesh, toLocalNormal;

        public FoliageMesh(Matrix4x4 toMesh, Matrix4x4 toLocalNormal)
        {
            this.toMesh = toMesh;
            this.toLocalNormal = toLocalNormal;
        }

        // Keep the individual tips from the sloping bank, including
        // the gap between the two stone outcrops. Reuse the tree normals
        // for the broad silhouette and meadow sprigs for the loose edges.
        public void AddBankShrub(Bounds b)
        {
            float phase = Vector3.Dot(b.center, new Vector3(4.72f, 1.35f, 7.16f));
            float radius = .43f * Mathf.Max(b.size.x, b.size.z);
            float height = Mathf.Clamp(b.extents.y, .33f, .97f);
            var centre = b.center - Vector3.up * (.09f * height);
            var cluster = new Cluster(centre, centre, radius, false, false);
            float tone = .33f + .18f * Mathf.Cos(phase);
            AddTuft(cluster, Vector3.zero, new Vector3(1f, height / radius, .86f), phase, tone, 10, 4, 24, shrub: true);
            for (int j = 0; j < 8; j++)
            {
                float a = phase + j * 2.4f;
                float seed = Mathf.Repeat(a * .71f, 1f);
                var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = Vector3.Cross(radial, Vector3.up);
                var root = centre + radial * (.79f * radius) - Vector3.up * (.37f * height);
                AddGrass(root, side, radial, radius * .55f, height * (.92f + .52f * seed),
                    seed, tone + .18f, -2f);
            }
        }

        // Use the same continuous field across tile boundaries. Clusters only
        // grow from authored planting sites, leaving gaps for paths and harvest.
        public void AddGround(Bounds bounds, float wind, bool grove, HewanMeadowSettings settings, float clearance)
        {
            Vector3 foot = bounds.center - Vector3.up * bounds.extents.y;
            // Keep a low, irregular fringe even at the widest spread setting.
            float spread = Mathf.Min(settings.spread, .22f + clearance);
            float phase = Vector3.Dot(foot, new Vector3(5.62f, 2.1f, 7.49f));
            float seed = Mathf.Repeat(Mathf.Sin(phase) * 4375f, 1f);
            // Projected rosettes in the west grove dip below the flat forest floor.
            // Raised rock gardens and the sloped bank keep their own root elevation.
            if (grove) foot.y = Mathf.Max(foot.y, .025f);
            float broad = Mathf.PerlinNoise(foot.x * .31f + 32f, foot.z * .31f + 19f);
            float detail = Mathf.PerlinNoise(foot.x * .78f + 8f, foot.z * .78f + 47f);
            float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .65f, .68f * broad + .32f * detail));
            float lush = Mathf.Lerp(.5f, patch, settings.clustering);
            float span = Mathf.Max(bounds.size.x, bounds.size.z);
            float size = Mathf.Clamp(span * .74f, .28f, 1.15f);
            float height = Mathf.Clamp(bounds.size.y * .83f, .16f, .62f);
            height *= Mathf.Lerp(.5f, 1f, clearance);
            bool bush = clearance > .5f && (wind > .54f || (wind > .38f && height > .38f &&
                seed < (wind > .48f ? .38f : .14f)));
            var side = new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase));
            var across = Vector3.Cross(side, Vector3.up);
            if (bush)
            {
                float radius = Mathf.Clamp(size * .51f, .29f, .62f) * spread;
                float rise = height * (.94f + .82f * lush + .52f * Mathf.Sin(phase * 2.37f));
                rise = Mathf.Clamp(rise, .54f, 1.32f);
                int stems = Mathf.FloorToInt((6f + 5f * lush) * settings.density + seed);
                for (int j = 0; j < stems; j++)
                {
                    float a = phase + j * 2.4f;
                    float t = j / (float)Mathf.Max(1, stems - 1);
                    var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    var tangent = Vector3.Cross(radial, Vector3.up);
                    float variation = Mathf.Repeat(seed + j * .618f, 1);
                    var start = foot + radial * (t * radius * .77f);
                    AddGrass(start, tangent, radial, radius * (1.08f + .36f * variation),
                        rise * (1.08f - .51f * t + .21f * variation), variation,
                        .13f + .34f * t + .19f * seed, -2f);
                }
                size *= 1.26f;
                height = .68f * rise;
            }
            else
            {
                height *= (grove ? .89f : .74f) + .62f * lush;
                size *= 1.13f;
            }

            // Elongated tufts with a tall centre and irregular shorter shoulders.
            // Density adds cards in a stable sequence, keeping the first shoots in place.
            float width = size * spread * (.84f + .39f * lush);
            float radiusX = width * (grove ? .68f : .42f);
            float radiusZ = radiusX * (.48f + .35f * seed);
            float count = (1.3f + (grove ? 9.5f : 5.6f) * lush) * settings.density;
            int shoots = Mathf.Max(1, Mathf.FloorToInt(count + Mathf.Repeat(phase * .713f, 1f)));
            float tone = .35f + .15f * broad + .14f * Mathf.Sin(.91f * phase);
            for (int j = 0; j < shoots; j++)
            {
                float a = j * 2.4f + seed * 1.7f;
                float v = Mathf.Repeat(seed + j * .381966f, 1f);
                float t = j == 0 ? 0f : Mathf.Sqrt(Mathf.Repeat(j * .754878f + .32f * seed, 1f));
                var offset = side * (radiusX * Mathf.Cos(a)) + across * (radiusZ * Mathf.Sin(a));
                var lean = j == 0 ? across : offset.normalized;
                // Stagger the planes so a pair of edge-on blades cannot empty a tuft.
                float yaw = phase + j * 1.91f;
                var tangent = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                float w = width * (j == 0 ? 1f : .55f + .27f * v);
                float h = height * (1.14f - .40f * t + .24f * (v - .5f));
                AddGrass(foot + t * offset, tangent, lean, w, h, v, tone + .24f * (v - .5f));
            }

            // A separate drifting flower field makes little pockets of colour.
            // Flower count has no effect on the surrounding grass placement.
            float bloom = Mathf.PerlinNoise(foot.x * .53f + 57f, foot.z * .53f + 4f);
            float drift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.37f, .68f, bloom));
            float chance = (.065f + .66f * drift) * (.50f + .92f * lush);
            float roll = Mathf.Repeat(Mathf.Sin(phase * 4.27f) * 2531f, 1f);
            if (height < .19f || settings.flowers <= 0f) return;
            int flowers = Mathf.CeilToInt(settings.flowers * chance - roll);
            for (int j = 0; j < flowers; j++)
            {
                float hue = Mathf.Repeat(.33f * seed + 2.9f * detail + .43f * j, 1f);
                float reach = hue < .36f ? 1.3f : 1.05f;
                float tall = Mathf.Clamp(height * reach + .16f, .36f, 1.03f);
                var axis = (Vector3.right + .48f * side).normalized;
                var start = foot + across * ((j % 2 == 0 ? .65f : -.61f) * radiusZ)
                    + side * ((Mathf.Repeat(seed + j * .52f, 1f) - .5f) * radiusX);
                AddGrass(start, axis, Vector3.forward, .86f * tall, tall, hue, tone, -3f);
            }
        }

        void AddGrass(Vector3 foot, Vector3 side, Vector3 lean, float width, float height, float seed, float tone, float kind = -1f)
        {
            int first = positions.Count;
            for (int j = 0; j < 4; j++)
            {
                int u = j % 2, v = j / 2;
                var p = foot + width * (side * (u - .5f) + lean * (.19f * v))
                    + Vector3.up * (height * v - .04f * (1 - v));
                var n = Vector3.up * (.53f + .67f * v) + side * (u - .5f) * 1.5f + lean * .39f;
                positions.Add(toMesh.MultiplyPoint3x4(p));
                normals.Add(toLocalNormal.MultiplyVector(n).normalized);
                uv.Add(new Vector2(u, v));
                shape.Add(new Vector2(kind, seed));
                colors.Add(new Color(tone, 0, seed, 1));
            }
            Triangle(first, first + 1, first + 2);
            Triangle(first + 2, first + 1, first + 3);
        }

        // Only the existing branch anchors get the new cards. UV2.y 3 and 4
        // distinguish green and flowering cards from old planters and ground cover.
        public void AddCluster(Cluster c, Corner[][] brushes)
        {
            var branch = c.centre - c.origin;
            float phase = Vector3.Dot(c.centre, new Vector3(3.73f, 4.86f, 2.67f));
            // Give each trunk one growth habit. The last segment decides how
            // each separate crown rises, reaches out or folds back toward it.
            Vector3 root = c.stem.Height > 0 ? c.stem.root : c.origin;
            Vector3 lean = c.stem.Height > 0 ? Vector3.ProjectOnPlane(c.stem.tip - root, Vector3.up) : Vector3.zero;
            float treeSeed = Mathf.Repeat(Vector3.Dot(root, new Vector3(.7549f,.413f,.5698f)), 1f);
            bool swept = c.stem.Height > 0 && lean.magnitude > .135f * c.stem.Height;
            bool spreading = !swept && treeSeed < .45f;
            bool upright = !swept && treeSeed > .66f;
            Vector3 radial = Vector3.ProjectOnPlane(branch, Vector3.up);
            bool leader = !c.distant && branch.y > .45f * c.radius && radial.magnitude < .64f * c.radius;
            bool lower = !leader && branch.y < .93f * c.radius;
            Vector3 axis = leader ? lean : Vector3.ProjectOnPlane(Vector3.Lerp(branch, c.last, .56f), Vector3.up);
            if (swept) axis += lean * .33f;
            float yaw = axis.sqrMagnitude < .0001f ? phase : Mathf.Atan2(-axis.z, axis.x);
            float alongLean = swept ? Vector3.Dot(radial.normalized, lean.normalized) : 0f;
            float slope = Mathf.Clamp01(c.last.normalized.y);
            float pitch = leader ? .04f : Mathf.Lerp(-.09f, .23f, slope);
            float width = 1f, height = 1f, depth = 1f;
            Brush variant;
            if (c.distant)
            {
                variant = Brush.Hillside;
                width = .96f + .08f * Mathf.Cos(phase);
                height = .95f + .11f * Mathf.Sin(phase);
                depth = .94f;
                pitch = .08f * Mathf.Sin(phase);
            }
            else if (branch.sqrMagnitude < .0001f)
            {
                // Standalone branch cards without a matching wood batch.
                variant = upright ? Brush.Spire : spreading ? Brush.Fan : Brush.Fork;
                width = 1.04f + .06f * Mathf.Sin(phase);
                height = upright ? 1.10f : 1f;
                pitch = .14f * Mathf.Cos(phase);
            }
            else if (leader)
            {
                variant = upright ? Brush.Spire : swept ? Brush.Lateral : Brush.Leader;
                width = spreading ? 1.14f : swept ? 1.13f : 1.03f;
                height = upright ? 1.12f : spreading ? .96f : 1.07f;
                depth = 1.06f;
            }
            else
            {
                variant = spreading || alongLean > .56f ? Brush.Fan :
                    lower ? Brush.Fork : upright && slope > .88f ? Brush.Spire : Brush.Lateral;
                width = 1.04f + (spreading ? .09f : 0f) + .12f * alongLean + .04f * Mathf.Sin(phase);
                height = spreading ? .93f : lower ? 1.01f : upright ? 1.11f : 1.06f;
                depth = 1.04f + .05f * Mathf.Cos(phase * 1.87f);
                pitch += (upright ? .12f : spreading ? -.11f : 0f) - .10f * alongLean;
            }
            Quaternion rotate = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up)
                * Quaternion.AngleAxis(pitch * Mathf.Rad2Deg, Vector3.forward);
            var scale = new Vector3(width, height, depth);
            // Inverse transpose for the transferred normals under nonuniform scaling.
            var inverse = new Vector3(1f/width, 1f/height, 1f/depth);
            float kind = c.blossom ? 4f : 3f;
            int start = positions.Count;
            foreach (var vertex in brushes[(int)variant])
            {
                var p = c.centre + rotate * Vector3.Scale(vertex.point, scale) * c.radius;
                positions.Add(toMesh.MultiplyPoint3x4(p));
                normals.Add(toLocalNormal.MultiplyVector(rotate * Vector3.Scale(vertex.normal, inverse)).normalized);
                uv.Add(vertex.uv);
                shape.Add(new Vector2(Mathf.Clamp01(.5f + .36f * (p.y - c.origin.y) / c.radius), kind));
                colors.Add(vertex.data);
            }
            for (int i = start; i < positions.Count; i += 4)
            {
                Triangle(i, i + 2, i + 1);
                Triangle(i, i + 3, i + 2);
            }
        }

        // Use the same skewed ellipsoid for the mesh and the roots of its
        // painted sprays. This keeps their silhouettes together at any angle.
        void AddTuft(Cluster c, Vector3 centre, Vector3 extent, float phase, float tone, int sides, int rings, int count, bool shrub = false)
        {
            // UV2.y +/-0.75 keeps river shrubs on the meadow-era lighting path.
            float kind = shrub ? .75f : c.blossom ? 2f : 1f;
            float slope = .17f * Mathf.Sin(phase * 3.7f);
            Vector3 Surface(Vector3 dir)
            {
                var p = Vector3.Scale(dir, extent);
                p.y += slope * p.x;
                p.x += extent.x * .14f * dir.y * Mathf.Cos(phase);
                return centre + p;
            }

            Vector3 LeafNormal(Vector3 p, Vector3 dir)
            {
                var outward = (p - c.origin).normalized;
                var clusterNormal = (p - c.centre).normalized;
                var n = (.31f * outward + .39f * clusterNormal + .30f * dir).normalized;
                return toLocalNormal.MultiplyVector(n).normalized;
            }

            // Scatter cutouts in a deterministic spiral, with the same
            // lighting normals as the carrier, including on the back face.
            for (int k = 0; k < count; k++)
            {
                float az = phase + 2.399963f * k;
                float h = 1f - 2f * (k + .5f) / count;
                float w = Mathf.Sqrt(1f - h * h);
                Vector3 radial = new Vector3(Mathf.Cos(az) * w, h, Mathf.Sin(az) * w);
                Vector3 tangent = new Vector3(-Mathf.Sin(az), 0, Mathf.Cos(az));
                Vector3 across = Vector3.Cross(radial, tangent);
                float spin = az * 3.7f;
                Vector3 side = tangent * Mathf.Cos(spin) + across * Mathf.Sin(spin);
                Vector3 axis = (radial + .55f * Vector3.Cross(radial, side) + Vector3.up * .19f).normalized;
                float seed = Mathf.Repeat(.7548777f * k + phase, 1);
                float span = (c.distant ? .36f : .17f + .22f * extent.x) * (.77f + .44f * seed);
                var root = Surface(radial) - radial * (.54f * span);
                int first = positions.Count;
                for (int j = 0; j < 4; j++)
                {
                    int u = j % 2, v = j / 2;
                    Vector3 delta = root + span * (axis * v + side * (u - .5f) * 1.22f);
                    var p = c.centre + delta * c.radius;
                    positions.Add(toMesh.MultiplyPoint3x4(p));
                    normals.Add(LeafNormal(p, radial));
                    uv.Add(new Vector2(u, v));
                    shape.Add(new Vector2(Mathf.Clamp01(.5f + .36f * (p.y - c.origin.y) / c.radius), kind));
                    colors.Add(new Color(tone, .21f + .07f * delta.y + .12f * v, seed, 1));
                }
                Triangle(first, first + 1, first + 2);
                Triangle(first + 2, first + 1, first + 3);
            }

            int start = positions.Count;
            for (int row = 0; row <= rings + 1; row++)
            {
                float angle = Mathf.PI * row / (rings + 1);
                float h = Mathf.Cos(angle), w = Mathf.Sin(angle);
                bool pole = row == 0 || row == rings + 1;
                for (int col = 0; col < (pole ? 1 : sides); col++)
                {
                    float az = (col + .5f * row) * 2f * Mathf.PI / sides + phase;
                    var dir = new Vector3(w * Mathf.Cos(az), h, w * Mathf.Sin(az));
                    float bump = Mathf.Sin(phase + dir.z * 5 + dir.x * 3 - h * 5);
                    float scale = 1 + .076f * Mathf.Cos(4 * az + h) * w + .061f * bump;
                    var p = c.centre + Surface(dir * scale) * c.radius;
                    positions.Add(toMesh.MultiplyPoint3x4(p));
                    normals.Add(LeafNormal(p, dir));
                    uv.Add(Vector2.zero);
                    shape.Add(new Vector2(Mathf.Clamp01(.5f + .36f * (p.y - c.origin.y) / c.radius), -kind));
                    colors.Add(new Color(tone, .21f + .07f * (p.y - c.centre.y) / c.radius, .3f, 1));
                }
            }

            int bottom = positions.Count - 1;
            for (int col = 0; col < sides; col++)
            {
                int a = start + 1 + col, b = start + 1 + (col + 1) % sides;
                Triangle(start, b, a);
                for (int row = 1; row < rings; row++)
                {
                    Triangle(a, b, a + sides);
                    Triangle(b, b + sides, a + sides);
                    a += sides;
                    b += sides;
                }
                Triangle(a, b, bottom);
            }
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }
    }
}
