using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class OcclusionPaint
{
    // Only called at scene binding. Opaque materials remain shared with the other buildings.
    internal static Material Create(Material original)
    {
        var transparent=new Material(original){name=original.name+" (occlusion)",hideFlags=HideFlags.HideAndDontSave};
        if (original.HasProperty("_Surface"))
        {
            transparent.SetFloat("_Surface",1);
            transparent.SetFloat("_Blend",0);
            transparent.SetFloat("_BlendModePreserveSpecular",0);
            transparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            transparent.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            transparent.DisableKeyword("_ALPHAMODULATE_ON");
        }
        transparent.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        transparent.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        transparent.SetFloat("_ZWrite",0);
        transparent.SetOverrideTag("RenderType","Transparent");
        transparent.renderQueue=OcclusionDepthPass.Queue;
        return transparent;
    }

    internal static void Release(Material material)
    {
        if (!material) return;
        if (Application.isPlaying) Object.Destroy(material);
        else Object.DestroyImmediate(material);
    }
}

// The controller pivot is around the waist. Require a blocked chest and at least
// one adjacent point. Hair, feet and the space directly overhead do not count.
internal static class PlayerSightline
{
    internal const float Chest = .12f;
    internal const float Head = .56f;
    internal const float Waist = -.24f;
    internal const float Clearance = .20f;

    internal static bool Hits(Bounds box, Vector3 eye, Vector3 point)
    {
        var d = point - eye;
        return box.IntersectRay(new Ray(eye, d), out float distance) && distance < d.magnitude - Clearance;
    }

    internal static bool CoversBody(Bounds box, Vector3 eye, Vector3 player, Vector3 up)
    {
        return Hits(box, eye, player + up * Chest) &&
            (Hits(box, eye, player + up * Head) || Hits(box, eye, player + up * Waist));
    }
}

/// <summary>One binding per exterior. Each house and each editable tree fades independently.</summary>
internal sealed class CourtyardOcclusion : IDisposable
{
    internal const float FadeOutSeconds = .48f;
    internal const float FadeInSeconds = .62f;
    static readonly int Veil = Shader.PropertyToID("_Veil");
    static readonly int Tint = Shader.PropertyToID("_BaseColor");
    readonly Dictionary<Transform, Group> groups = new();
    readonly Dictionary<Material, Material> paints = new();
    readonly List<MeshRenderer> roofDetails = new();
    readonly List<(Transform house, Bounds shell)> terraces = new();
    readonly MaterialPropertyBlock block = new();

    public bool HallObstructsView { get; private set; }
    internal bool Fading { get; private set; }

    sealed class Part
    {
        internal MeshRenderer renderer;
        internal Material[] original, transparent;
        internal MaterialPropertyBlock saved;
        internal bool leaves;
    }

    sealed class Group
    {
        internal readonly List<Part> parts = new();
        internal readonly List<Silhouette> shapes = new();
        internal Bounds bounds;
        internal Bounds? building;
        internal bool tree, hall, obscuring;
        internal float fade;

        internal bool Covers(Vector3 eye, Vector3 player, Vector3 view)
        {
            if (building is Bounds shell)
            {
                // Ignore the near side of the house even inside projecting eaves.
                // The family home wraps an open courtyard that runs to the rear hall.
                float depth = Vector3.Dot(player - shell.center, view);
                if (depth <= (hall ? shell.extents.z : 0)) return false;
            }
            foreach (var shape in shapes)
                if (shape.Covers(eye, player, obscuring)) return true;
            return false;
        }
    }

    // Use oriented, metre-scaled boxes for rotated houses. Roof eaves can cover the
    // player even when the line of sight never crosses a physics collider.
    readonly struct Silhouette
    {
        readonly Vector3 center, extents;
        readonly Quaternion inverse;
        readonly bool crown;

        internal Silhouette(Transform t, Vector3 localCenter, Vector3 half)
        {
            center = t.TransformPoint(localCenter);
            extents = Vector3.Scale(half, t.lossyScale);
            inverse = Quaternion.Inverse(t.rotation);
            crown = false;
        }

        internal Silhouette(MeshRenderer renderer, bool crown, bool trunk)
        {
            this.crown = crown;
            var t = renderer.transform;
            center = renderer.bounds.center;
            inverse = Quaternion.Inverse(t.rotation);
            var s = t.lossyScale;
            extents = Vector3.Scale(renderer.localBounds.extents,
                new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
            if (trunk)
            {
                // Branch tips make the full mesh much wider than the lower trunk.
                center = t.position + Vector3.up * renderer.bounds.extents.y;
                extents = new Vector3(.26f, renderer.bounds.extents.y, .26f);
                inverse = Quaternion.identity;
            }
        }

        internal bool Covers(Vector3 eye, Vector3 player, bool obscuring)
        {
            var p = inverse * (player - center);
            var e = inverse * (eye - center);
            Vector3 up = inverse * Vector3.up;
            if (crown)
            {
                // The outermost leaf cards are sparse. Stay slightly inside the
                // crown even on release to avoid oscillation at its edge.
                var half = Vector3.Max(extents * (obscuring ? .90f : .80f), Vector3.one * .001f);
                var scale = new Vector3(1f / half.x, 1f / half.y, 1f / half.z);
                p = Vector3.Scale(Vector3.MoveTowards(p, e, PlayerSightline.Clearance), scale);
                e = Vector3.Scale(e, scale);
                up = Vector3.Scale(up, scale);
                return CrossesCrown(p + up * PlayerSightline.Chest, e) &&
                    (CrossesCrown(p + up * PlayerSightline.Head, e) ||
                     CrossesCrown(p + up * PlayerSightline.Waist, e));
            }

            // Recess the edges of eaves and broad mesh bounds. Keep narrow posts intact.
            var inset = Vector3.Min(extents * .16f, Vector3.one * (obscuring ? .04f : .14f));
            var box = new Bounds(Vector3.zero, 2 * (extents - inset));
            return PlayerSightline.CoversBody(box, e, p, up);
        }

        static bool CrossesCrown(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float t = Mathf.Clamp01(-Vector3.Dot(a, d) / Mathf.Max(d.sqrMagnitude, .00001f));
            return (a + t * d).sqrMagnitude <= 1;
        }
    }

    // Identify instances by their hierarchy, so copied houses do not affect their
    // originals. Keep the courtyard ground, paving, quest triggers and bamboo separate.
    internal void Bind(MeshRenderer r, string mesh, Transform village)
    {
        var t = r.transform;
        Transform frame = null;
        bool trunk = mesh.EndsWith("_Trunk", StringComparison.Ordinal) && t.name == "树干";
        bool crown = mesh.Contains("_Crown") && t.parent && t.parent.name == "树冠";
        bool hall = mesh is "Town_StoveWing" or "V4_Roofs" or "V4_DoorsAndWindows" or "V4_HouseWalls" or "HomeWallWithWicket";
        bool probe = true;
        if (mesh is "StoneBank" or "FernAndMoss" or "WornFlags") return;
        if (mesh.StartsWith("Part_", StringComparison.Ordinal) || mesh.StartsWith("Ware_", StringComparison.Ordinal) ||
            mesh is "NightStand" or "JadePlanter" or "橘子果盘" or "ClimbingIvy" or "WallTopIvy" or
                "HangingGreenVine" or "HangingFlowerVine" or "Town_TwinHome_Leaves")
        {
            roofDetails.Add(r);
            return;
        }
        if (trunk || crown) frame = trunk ? t.parent : t.parent.parent;
        else if (hall)
        {
            frame = village;
            for (var a = t.parent; a; a = a.parent)
                if (a.Find("Town_StoveWing")) { frame = a; break; }
            probe = mesh == "V4_Roofs";
        }
        else if (mesh.StartsWith("SQ_", StringComparison.Ordinal))
        {
            frame = t.parent;
            probe = mesh is "SQ_01_Plaster" or "SQ_02_RoofTile";
            if (mesh == "SQ_01_Plaster") terraces.Add((frame, r.bounds));
        }
        else if (mesh == "PavilionFrame") frame = t.parent;
        else if ((mesh is "飞檐与青瓦" or "榫木亭架与柱础" or "辘轳与摇柄" or "麻绳" or "提梁吊桶") && t.name != "备用木桶")
        {
            frame = t.parent.parent;
            probe = mesh == "飞檐与青瓦";
        }
        else if (mesh is "HomeInnerGate" or "CourtyardWicket" or "Camellia" ||
                 mesh.StartsWith("IndigoLine_", StringComparison.Ordinal)) frame = t;
        else
        {
            for (var a = t; a && a != village; a = a.parent)
            {
                if (a.name == "可编辑摆件" && mesh is not ("SilkCore" or "Prop_Lamp" or "Prop_Bell")) return;
                if (a.name.StartsWith("晾晒帘架", StringComparison.Ordinal)) { frame = a; break; }
                if (a.name == "王家茶棚" || a.name.EndsWith(" | MODULE ROOT", StringComparison.Ordinal))
                { frame = a; break; }
                if (!a.name.StartsWith("建筑 · ", StringComparison.Ordinal)) continue;
                if (a.Find("Town_StoveWing")) return;
                frame = a;
                break;
            }
            // Broad trim meshes often include the entire front garden and its path.
            probe = !mesh.StartsWith("Trim_", StringComparison.Ordinal) && !mesh.EndsWith("_Leaves", StringComparison.Ordinal)
                && !mesh.EndsWith("_Front", StringComparison.Ordinal) && !mesh.EndsWith("_Gallery", StringComparison.Ordinal)
                && !mesh.StartsWith("Prop_", StringComparison.Ordinal) && mesh is not ("SilkCore" or "shed_Frame");
            if (frame && frame.name.StartsWith("建筑 · 宣纸帘工坊", StringComparison.Ordinal)) probe = mesh == "House_Clean_Closed";
            if (frame && frame.name == "建筑 · 村口牌楼") probe = false;
            if (frame && frame.name == "王家茶棚" && mesh is not ("TeaHouse" or "FlaxAwning" or "ReedShade")) return;
        }
        if (!frame) return;
        Add(r, frame, probe, hall, trunk, crown, mesh == "Camellia");
        // The well's two columns share one mesh with a large gap in the middle.
        if (mesh == "榫木亭架与柱础" && groups.TryGetValue(frame, out var well))
            foreach (var post in r.GetComponents<BoxCollider>())
                if (post.enabled && !post.isTrigger)
                    well.shapes.Add(new Silhouette(t, post.center, post.size * .5f));
        // Doors, steps and lamps fade with the structure, but cannot move the depth
        // threshold toward the camera. Open sheds and gates have no solid facade.
        if (probe && (hall || mesh.EndsWith("_Wall", StringComparison.Ordinal) ||
            mesh is "SQ_01_Plaster" or "House_Clean_Closed" or "TeaHouse" or
                "A | curved front gable" or "B | lower plaster walls" ||
            mesh.StartsWith("Town_", StringComparison.Ordinal)) && groups.TryGetValue(frame, out var house))
            house.building = r.bounds;
        if (mesh == "GateFrame" && groups.TryGetValue(frame, out var gate))
        {
            // Leave the opening clear between the two pillars.
            gate.shapes.Add(new Silhouette(t, new Vector3(0, 4.84f, 0), new Vector3(3.05f, 1.05f, 1.56f)));
            for (int side = -1; side <= 1; side += 2)
                gate.shapes.Add(new Silhouette(t, new Vector3(side * 2, 2, 0), new Vector3(.27f, 2, .27f)));
        }
    }

    // Furniture on the two drying terraces was placed independently, often under
    // other prefab roots. Fade it with the house, without enlarging its silhouette.
    internal void BindRoofDetails()
    {
        foreach (var r in roofDetails)
        {
            Transform house = null;
            foreach (var (frame, shell) in terraces)
                if (r.bounds.center.y > shell.center.y - shell.extents.y * .45f && shell.Intersects(r.bounds))
                {
                    house = frame;
                    break;
                }
            if (house) Add(r, house, false);
            else if (r.GetComponent<MeshFilter>().sharedMesh.name == "NightStand") Add(r, r.transform, true);
        }
        roofDetails.Clear();
        terraces.Clear();
    }

    void Add(MeshRenderer r, Transform frame, bool probe, bool hall = false, bool trunk = false,
        bool crown = false, bool camellia = false)
    {
        var original = r.sharedMaterials;
        var transparent = new Material[original.Length];
        for (int i = 0; i < original.Length; i++)
        {
            var source = original[i];
            if (!source || !source.HasProperty("_SrcBlend") || (!source.HasProperty(Veil) && !source.HasProperty(Tint))) return;
            if (!paints.TryGetValue(source, out var paint))
                paints.Add(source, paint = OcclusionPaint.Create(source));
            transparent[i] = paint;
        }
        if (!groups.TryGetValue(frame, out var g))
            groups.Add(frame, g = new Group { tree = trunk || crown || camellia, hall = hall, bounds = r.bounds });
        var part = new Part { renderer = r, original = original, transparent = transparent, leaves = crown || camellia };
        if (r.HasPropertyBlock())
        {
            part.saved = new MaterialPropertyBlock();
            r.GetPropertyBlock(part.saved);
        }
        g.parts.Add(part);
        g.bounds.Encapsulate(r.bounds);
        if (probe && (trunk || crown || hall || r.bounds.size.y > .35f))
            g.shapes.Add(new Silhouette(r, crown || camellia, trunk));
    }

    internal void Evaluate(Vector3 eye, Vector3 player, float seconds, HewanTreeBatches trees)
    {
        HallObstructsView = false;
        Fading = false;
        var ray = new Ray(eye, player - eye);
        var view = Vector3.ProjectOnPlane(player - eye, Vector3.up).normalized;
        foreach (var pair in groups)
        {
            var g = pair.Value;
            var bounds = g.bounds;
            bounds.Expand(Vector3.up * (2 * PlayerSightline.Head));
            bool hit = bounds.IntersectRay(ray) &&
                pair.Key && pair.Key.gameObject.activeInHierarchy && g.Covers(eye, player, view);
            g.obscuring = hit;
            HallObstructsView |= hit && g.hall;
            float duration = hit ? (g.tree ? .31f : FadeOutSeconds) : FadeInSeconds;
            float next = Mathf.MoveTowards(g.fade, hit ? 1 : 0, Mathf.Max(0, seconds) / duration);
            Fading |= next > 0;
            if (next == g.fade) continue;
            if (next == 0 || g.fade == 0)
                foreach (var part in g.parts)
                {
                    if (!part.renderer) continue;
                    if (g.tree) trees?.SetFading(part.renderer, next > 0);
                    part.renderer.sharedMaterials = next > 0 ? part.transparent : part.original;
                }
            g.fade = next;
            TintGroup(g,next);
        }
    }

    internal void AtlasView(bool overhead)
    {
        if (!Fading) return;
        foreach (var g in groups.Values)
        {
            if (g.fade<=0) continue;
            foreach (var part in g.parts)
                if (part.renderer) part.renderer.sharedMaterials = overhead ? part.original : part.transparent;
            TintGroup(g, overhead ? 0 : g.fade);
        }
    }

    void TintGroup(Group g,float next)
    {
        float progress = Mathf.SmoothStep(0, 1, next);
        float solid = Mathf.Lerp(1, g.tree ? .28f : .46f, progress);
        // Several overlapping leaf cards can obscure a whole face even at 40% each.
        float foliage = Mathf.Lerp(1, .095f, progress);
        foreach (var part in g.parts)
        {
            if (!part.renderer) continue;
            if (next == 0) RestoreBlock(part);
            else Apply(part, part.leaves ? foliage : solid);
        }
    }

    void Apply(Part part, float alpha)
    {
        var r = part.renderer;
        for (int i = 0; i < part.original.Length; i++)
        {
            var source = part.original[i];
            if (part.saved != null) r.GetPropertyBlock(block);
            else block.Clear();
            if (source.HasProperty(Veil)) block.SetFloat(Veil, alpha);
            else
            {
                var c = source.GetColor(Tint);
                c.a *= alpha;
                block.SetColor(Tint, c);
            }
            if (part.original.Length == 1) r.SetPropertyBlock(block);
            else r.SetPropertyBlock(block, i);
        }
    }

    static void RestoreBlock(Part part)
    {
        if (part.original.Length == 1) part.renderer.SetPropertyBlock(part.saved);
        else for (int i = 0; i < part.original.Length; i++) part.renderer.SetPropertyBlock(null, i);
    }

    public void Dispose()
    {
        foreach (var group in groups.Values)
            if (group.fade > 0)
                foreach (var part in group.parts)
                    if (part.renderer)
                    {
                        part.renderer.sharedMaterials = part.original;
                        RestoreBlock(part);
                    }
        foreach (var paint in paints.Values) OcclusionPaint.Release(paint);
        paints.Clear();
        groups.Clear();
    }
}
