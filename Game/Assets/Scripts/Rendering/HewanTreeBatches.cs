using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>One runtime snapshot of the editable grove. The scene keeps every transform and collider.</summary>
public sealed class HewanTreeBatches : IDisposable
{
    sealed class Batch
    {
        internal MeshRenderer combined;
        internal List<MeshRenderer> sources;
        internal int fading;
    }

    readonly Dictionary<MeshRenderer, Batch> batches = new();
    readonly List<MeshRenderer> hidden = new();
    readonly List<(GameObject item, Mesh mesh)> created = new();

    public HewanTreeBatches(Transform stand, float cellSize, bool grass = false)
    {
        if (!stand || !stand.gameObject.activeInHierarchy) return;
        // Keep a tree's parts in the same cell, even if a side crown crosses a boundary.
        var groups = new Dictionary<(int x, int z, bool leaves, Material material, int layer,
            uint mask, ShadowCastingMode cast, bool receive), List<MeshRenderer>>();
        cellSize = Mathf.Clamp(cellSize, 6, 24);
        var slots = new List<Material>(1);
        foreach (var part in stand.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.enabled || part.forceRenderingOff || part.isPartOfStaticBatch ||
                part.HasPropertyBlock() || part.additionalVertexStreams || part.lightmapIndex >= 0 ||
                part.realtimeLightmapIndex >= 0 || part.sortingOrder != 0 || part.sortingLayerID != 0 ||
                !part.TryGetComponent<MeshFilter>(out var filter)) continue;
            var mesh = filter.sharedMesh;
            if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1 || mesh.vertexCount == 0) continue;
            Transform anchor;
            bool leaves;
            if (grass)
            {
                if (!mesh.name.StartsWith("Grass_", StringComparison.Ordinal) ||
                    mesh.name.StartsWith("Grass_Bracken_", StringComparison.Ordinal)) continue;
                anchor = part.transform;
                leaves = true;
            }
            else
            {
                anchor = part.transform.parent;
                leaves = anchor && anchor.name == "树冠" && mesh.name.Contains("_Crown");
                if (leaves) anchor = anchor.parent;
                else if (part.name != "树干" || !mesh.name.EndsWith("_Trunk", StringComparison.Ordinal)) continue;
            }
            if (!anchor || part.localToWorldMatrix.determinant <= 0f) continue;

            part.GetSharedMaterials(slots);
            if (slots.Count != 1 || !slots[0] || !slots[0].shader ||
                slots[0].shader.name != (leaves ? "GuiLian/Orchard sprays" : "GuiLian/River Trades")) continue;
            var p = anchor.position;
            var key = (Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.z / cellSize), leaves,
                slots[0], part.gameObject.layer, part.renderingLayerMask, part.shadowCastingMode, part.receiveShadows);
            if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new List<MeshRenderer>());
            group.Add(part);
        }

        try
        {
            foreach (var (key, parts) in groups)
            {
                if (parts.Count < 2) continue;
                string label = (grass ? "散草" : key.leaves ? "树冠" : "树干") + $" · 合批 [{key.x}, {key.z}]";
                Combine(stand, parts, label, grass);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    void Combine(Transform stand, List<MeshRenderer> parts, string label, bool grass)
    {
        var toLocal = stand.worldToLocalMatrix;
        var sources = new CombineInstance[parts.Count];
        int vertices = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var source = part.GetComponent<MeshFilter>().sharedMesh;
            vertices += source.vertexCount;
            sources[i] = new CombineInstance { mesh = source, transform = toLocal * part.localToWorldMatrix };
        }
        if (vertices >= 65535 && !SystemInfo.supports32bitsIndexBuffer) return;

        var first = parts[0];
        var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
        created.Add((null, mesh));
        if (vertices >= 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.CombineMeshes(sources, true, true, false);
        if (mesh.vertexCount != vertices) throw new InvalidOperationException("植被合并顶点数异常 " + label);
        // CombineMeshes derives bounds from the undeformed vertices. Leave room for the shader's breeze.
        var bounds = mesh.bounds;
        bounds.Expand(.30f);
        mesh.bounds = bounds;
        if (Application.isPlaying) mesh.UploadMeshData(true);

        var item = new GameObject(label);
        created[created.Count - 1] = (item, mesh);
        item.transform.SetParent(stand, false);
        item.hideFlags = HideFlags.DontSave;
        item.layer = first.gameObject.layer;
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        var target = item.AddComponent<MeshRenderer>();
        target.sharedMaterial = first.sharedMaterial;
        target.renderingLayerMask = first.renderingLayerMask;
        target.shadowCastingMode = first.shadowCastingMode;
        target.receiveShadows = first.receiveShadows;
        target.lightProbeUsage = first.lightProbeUsage;
        target.reflectionProbeUsage = first.reflectionProbeUsage;
        target.motionVectorGenerationMode = first.motionVectorGenerationMode;
        target.allowOcclusionWhenDynamic = first.allowOcclusionWhenDynamic;

        var batch = grass ? null : new Batch { combined = target, sources = parts };
        foreach (var part in parts)
        {
            if (batch != null) batches.Add(part, batch);
            hidden.Add(part);
            part.enabled = false;
        }
    }

    // While any member is fading, draw this cell from its original renderers.
    // Reuse the combined mesh as soon as the last member recovers.
    internal void SetFading(MeshRenderer source, bool fading)
    {
        if (!batches.TryGetValue(source, out var batch)) return;
        bool wasSplit = batch.fading > 0;
        batch.fading += fading ? 1 : -1;
        if (wasSplit == (batch.fading > 0)) return;
        if (batch.combined) batch.combined.enabled = !fading;
        foreach (var part in batch.sources)
            if (part) part.enabled = fading;
    }

    public void Dispose()
    {
        foreach (var (item, mesh) in created)
        {
            if (item) item.SetActive(false);
            Release(item);
            Release(mesh);
        }
        created.Clear();
        foreach (var part in hidden) if (part) part.enabled = true;
        hidden.Clear();
        batches.Clear();
    }

    static void Release(Object asset)
    {
        if (!asset) return;
        if (Application.isPlaying) Object.Destroy(asset);
        else Object.DestroyImmediate(asset);
    }
}
