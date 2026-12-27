using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GuiLian.Riverside
{
    [Serializable]
    internal sealed class RiversideRoad
    {
        public string name;
        public Vector2[] nodes;
        public float[] widths;
        public float roughness = 1f;
        internal const float MinWidth = .8f, MaxWidth = 14f;

        internal RiversideRoad(string name, float width, Vector2[] nodes)
        {
            this.name = name;
            this.nodes = nodes;
            widths = Enumerable.Repeat(width, nodes.Length).ToArray();
        }

        internal RiversideRoad Copy()
        {
            var copy = (RiversideRoad)MemberwiseClone();
            copy.nodes = (Vector2[])nodes.Clone();
            copy.widths = (float[])widths.Clone();
            return copy;
        }

        internal bool SameAs(RiversideRoad other) => roughness == other.roughness &&
            nodes.SequenceEqual(other.nodes) && widths.SequenceEqual(other.widths);

        internal void InsertAfter(int i)
        {
            ArrayUtility.Insert(ref nodes, i+1, (nodes[i]+nodes[i+1])*.5f);
            ArrayUtility.Insert(ref widths, i+1, (widths[i]+widths[i+1])*.5f);
        }

        internal void Remove(int i)
        {
            ArrayUtility.RemoveAt(ref nodes, i);
            ArrayUtility.RemoveAt(ref widths, i);
        }

        // Conservative bound for the miter, chipped edge and junction returns.
        internal Bounds Area(Vector2 offset = default)
        {
            var box = new Bounds(nodes[0], Vector3.zero);
            foreach (var p in nodes) box.Encapsulate((Vector3)p);
            box.center += (Vector3)offset;
            box.Expand(widths.Max()/.78f + 3f);
            return box;
        }
    }

    // Only overrides are saved. No editor components or authoring data in the player.
    internal sealed class RiversideRoadProfiles : ScriptableObject
    {
        const string Folder = "Assets/Art/Riverside/Editor";
        const string FilePath = Folder + "/RoadProfiles.asset";
        [SerializeField, HideInInspector] List<RiversideRoad> overrides = new();

        internal static RiversideRoadProfiles Load() =>
            AssetDatabase.LoadAssetAtPath<RiversideRoadProfiles>(FilePath);

        internal static RiversideRoadProfiles Create()
        {
            if (System.IO.File.Exists(FilePath))
                throw new InvalidOperationException("道路配置存在但无法读取，已停止写入。");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Art/Riverside", "Editor");
            var asset = CreateInstance<RiversideRoadProfiles>();
            try
            {
                AssetDatabase.CreateAsset(asset, FilePath);
                if (!AssetDatabase.Contains(asset)) throw new InvalidOperationException("无法创建道路配置。");
                return asset;
            }
            catch
            {
                if (!AssetDatabase.Contains(asset)) DestroyImmediate(asset);
                throw;
            }
        }

        internal RiversideRoad Find(string name) => overrides.Find(r => r.name == name);

        internal void Store(RiversideRoad road, RiversideRoad original)
        {
            overrides.RemoveAll(r => r.name == road.name);
            if (!road.SameAs(original)) overrides.Add(road.Copy());
        }
    }

    internal sealed partial class RiversideLayout
    {
        // No village constructor, terrain rebuild, navigation bake or scene save.
        RiversideLayout() { }

        internal static List<RiversideRoad> DefaultRoads()
        {
            var result = new List<RiversideRoad>();
            DefineRoads((name, width, nodes) => result.Add(new RiversideRoad(name, width, nodes)));
            return result;
        }

        internal static Vector3 RoadPoint(Vector2 p) => At(p, .16f);

        internal static bool FixedLanding(Vector2 p) => p == BridgeA || p == BridgeB ||
            Array.Exists(Flights, f => p == f.Head || p == f.Foot);

        internal static bool FixedJunction(List<RiversideRoad> roads, string street, Vector2 p) =>
            roads.Exists(r => r.name != street && Array.Exists(r.nodes, q => q == p));

        internal static string RoadProblem(RiversideRoad road)
        {
            var points = road.nodes;
            if (!float.IsFinite(road.roughness) || road.roughness < 0 || road.roughness > 2)
                return "路沿起伏请填 0 到 2 之间的数值。";
            if (points.Length < 2 || points.Length != road.widths.Length) return "道路控制点数据不完整。";
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || p.sqrMagnitude > 180*180 ||
                    !float.IsFinite(road.widths[i]) || road.widths[i] < RiversideRoad.MinWidth ||
                    road.widths[i] > RiversideRoad.MaxWidth) return "请检查控制点坐标和路宽。";
                if (i > 0 && (p-points[i-1]).sqrMagnitude < .25f*.25f)
                    return $"第 {i}、{i+1} 点太近，请留出至少 0.25 米。";
            }
            for (int i = 0; i < points.Length-1; i++)
            {
                var a = points[i];
                var b = points[i+1];
                if (StairSpan(a,b)) continue;
                var start = RoadAcross(points,i) * (road.widths[i]*.5f);
                var end = RoadAcross(points,i+1) * (road.widths[i+1]*.5f);
                var corners = new[] { a-start, a+start, b+end, b-end };
                for (int j = 0; j < 4; j++)
                    if (SideOf(corners[j],corners[(j+1)%4],corners[(j+2)%4]) <= .0001f)
                        return $"第 {i+1} 段路边发生折叠，请拉开控制点或减小宽度。";
                for (int j = 0; j < i-1; j++)
                    if (SideOf(a,b,points[j])*SideOf(a,b,points[j+1]) < 0 &&
                        SideOf(points[j],points[j+1],a)*SideOf(points[j],points[j+1],b) < 0)
                        return "这条路的中心线发生了自交，请调整转弯。";
            }
            return null;
        }

        // Keep scene translations out of saved control points and mesh-local vertices.
        // Only handles and the junction cutting polygons use the placed positions.
        internal static Vector2 RoadShift(Transform streets, RiversideRoad original)
        {
            var model = streets.Find(original.name + "/Model");
            if (!model) return Vector2.zero;
            var shift = model.parent.localPosition - At(original.nodes[0]) + model.localPosition;
            return new Vector2(shift.x, shift.z);
        }

        static bool SameGeometry(Mesh a, Mesh b) =>
            a.vertexCount == b.vertexCount && a.vertices.SequenceEqual(b.vertices) &&
            a.uv.SequenceEqual(b.uv) && a.triangles.SequenceEqual(b.triangles);

        // Validate only meshes that this gesture actually writes.
        static Mesh RoadTarget(Transform streets, RiversideRoad original)
        {
            var model = streets.Find(original.name + "/Model");
            var target = model ? model.GetComponent<MeshFilter>()?.sharedMesh : null;
            if (!target || AssetDatabase.GetAssetPath(target) != ArtPath+"/Meshes/"+original.name+".asset")
                throw new InvalidOperationException(original.name+" 的道路模型已更换，已停止写入。");
            var pivot = model.parent;
            if (Mathf.Abs(pivot.localPosition.y + model.localPosition.y - At(original.nodes[0]).y) > .0001f ||
                pivot.localRotation != Quaternion.identity || pivot.localScale != Vector3.one ||
                model.localRotation != Quaternion.identity || model.localScale != Vector3.one)
                throw new InvalidOperationException(original.name+" 的高度、旋转或缩放已改变，请先核对该路的 Transform。");
            return target;
        }

        static void WriteRoadMesh(Mesh source, Mesh target)
        {
            target.Clear(false);
            target.indexFormat = source.indexFormat;
            target.vertices = source.vertices;
            target.colors32 = source.colors32;
            target.uv = source.uv;
            target.normals = source.normals;
            target.tangents = source.tangents;
            target.triangles = source.triangles;
            target.bounds = source.bounds;
        }

        internal static int ApplyRoad(Transform streets, List<RiversideRoad> originals, int index,
            RiversideRoad previous, RiversideRoad draft)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !streets ||
                streets.gameObject.scene.path != SceneTransitionState.WorldScenePath)
                throw new InvalidOperationException("请在编辑模式打开 WorldScene。");
            var profiles = RiversideRoadProfiles.Load();
            var basis = originals[index];
            var current = profiles?.Find(basis.name) ?? basis;
            if (basis.name != draft.name || !current.SameAs(previous))
                throw new InvalidOperationException("道路配置已更改，已重新读取，请再试一次。");
            if (current.SameAs(draft)) return 0;
            string problem = RoadProblem(draft);
            if (problem != null) throw new InvalidOperationException(problem);
            // Keep fixed spans intact even when editing through numeric fields.
            for (int i = 0; i < basis.nodes.Length; i++)
            {
                var p = basis.nodes[i];
                bool landing = FixedLanding(p);
                if (!landing && !FixedJunction(originals, basis.name, p)) continue;
                int j = Array.IndexOf(draft.nodes, p);
                if (j < 0 || (landing && draft.widths[j] != basis.widths[i]) ||
                    (i+1 < basis.nodes.Length && StairSpan(p,basis.nodes[i+1]) &&
                     (j+1 >= draft.nodes.Length || draft.nodes[j+1] != basis.nodes[i+1])))
                    throw new InvalidOperationException("请保留台阶、桥头和共用路口的位置。");
            }

            var layout = new RiversideLayout();
            var changed = new List<(Mesh target, Mesh source)>();
            var temporary = new List<Mesh>();
            try
            {
                // A bounding-box hit alone does not imply an edited junction.
                // Compare procedural cuts before/after, never a neighbour's possibly
                // hand-edited asset against a newly generated mesh.
                var lanes = originals.Select(r => profiles?.Find(r.name) ?? r).ToArray();
                var shifts = originals.Select(r => RoadShift(streets, r)).ToArray();
                var area = previous.Area(shifts[index]);
                area.Encapsulate(draft.Area(shifts[index]));
                var before = new Mesh[lanes.Length];
                layout.WithRoadMask(() => {
                    void Build(bool edited)
                    {
                        layout.paved.Clear();
                        layout.pavedReach.Clear();
                        for (int i = 0; i < lanes.Length; i++)
                        {
                            var lane = edited && i == index ? draft : lanes[i];
                            Mesh buffer = null;
                            if ((edited && i == index) || (i > index && area.Intersects(lane.Area(shifts[i]))))
                            {
                                buffer = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                                temporary.Add(buffer);
                            }
                            layout.Path(null, lane, At(originals[i].nodes[0]), buffer, shifts[i]);
                            if (!buffer) continue;
                            if (!edited) { before[i] = buffer; continue; }
                            if (i != index && SameGeometry(before[i], buffer)) continue;
                            changed.Add((RoadTarget(streets, originals[i]), buffer));
                        }
                    }
                    Build(false);
                    Build(true);
                });

                if (!profiles) profiles = RiversideRoadProfiles.Create();
                var assets = new List<Object> { profiles };
                assets.AddRange(changed.Select(pair => pair.target));
                const string label = "编辑石板路";
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(label);
                Undo.RegisterCompleteObjectUndo(assets.ToArray(), label);
                try
                {
                    profiles.Store(draft, basis);
                    foreach (var pair in changed) WriteRoadMesh(pair.source, pair.target);
                    foreach (var asset in assets) EditorUtility.SetDirty(asset);
                    foreach (var asset in assets) AssetDatabase.SaveAssetIfDirty(asset);
                    Undo.CollapseUndoOperations(group);
                }
                catch
                {
                    Undo.RevertAllDownToGroup(group);
                    foreach (var asset in assets) AssetDatabase.SaveAssetIfDirty(asset);
                    throw;
                }
                return changed.Count;
            }
            finally
            {
                foreach (var mesh in temporary) Object.DestroyImmediate(mesh);
            }
        }
    }
}
