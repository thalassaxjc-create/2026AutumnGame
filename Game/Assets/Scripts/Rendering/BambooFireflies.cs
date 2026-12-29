using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One stationary batch for the grove. The shader moves each point around its own home.</summary>
internal sealed class BambooFireflies : IDisposable
{
    // BambooForest local coordinates. Leave dark gaps between the clearings and along the lane.
    static readonly (float x, float z, float radius, int count)[] Patches =
    {
        (-61, 37, 2.6f, 6), (-70, 33, 3.4f, 8), (-78, 38, 3.1f, 9),
        (-85, 30, 2.6f, 6), (-91, 41, 3.7f, 9), (-81, 48, 3.2f, 7),
        (-67, 50, 2.4f, 5), (-73, 58, 3.1f, 7), (-89, 60, 4.1f, 8),
        (-102, 31, 3.5f, 8), (-102, 49, 3.8f, 9), (-111, 41, 2.9f, 5),
        (-99, 59, 2.6f, 5)
    };

    readonly Mesh mesh;
    readonly Material material;
    readonly MeshRenderer renderer;

    public BambooFireflies(Transform forest)
    {
        var shader = Resources.Load<Shader>("Rendering/BambooFireflies");
        if (!shader) return;
        material = CoreUtils.CreateEngineMaterial(shader);
        material.SetFloat("_FlightStart", Time.time);
        mesh = BuildMesh();
        var batch = new GameObject("竹林 · 萤火虫") { hideFlags = HideFlags.HideAndDontSave };
        batch.transform.SetPositionAndRotation(forest.position, forest.rotation);
        batch.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = batch.AddComponent<MeshRenderer>();
        renderer.enabled = false;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    static Mesh BuildMesh()
    {
        int count = 0;
        foreach (var patch in Patches) count += patch.count;
        var homes = new Vector3[count * 4];
        var corners = new Vector2[count * 4];
        var seeds = new Vector2[count * 4];
        var indices = new int[count * 6];
        var random = new System.Random(8264);
        float Sample() => (float)random.NextDouble();
        int v = 0, i = 0;
        foreach (var patch in Patches)
        for (int j = 0; j < patch.count; j++)
        {
            float angle = Sample() * Mathf.PI * 2;
            float r = Mathf.Sqrt(Sample()) * patch.radius;
            var home = new Vector3(patch.x + r * Mathf.Cos(angle), .85f + 1.65f * Sample(),
                patch.z + r * Mathf.Sin(angle));
            var seed = new Vector2(Sample() * 100, Sample());
            for (int k = 0; k < 4; ++k)
            {
                homes[v + k] = home;
                corners[v + k] = new Vector2((k & 1) == 0 ? -1 : 1, k < 2 ? -1 : 1);
                seeds[v + k] = seed;
            }
            indices[i++] = v;     indices[i++] = v + 2; indices[i++] = v + 1;
            indices[i++] = v + 1; indices[i++] = v + 2; indices[i++] = v + 3;
            v += 4;
        }

        var result = new Mesh { name = "Bamboo fireflies", hideFlags = HideFlags.HideAndDontSave,
            vertices = homes, uv = corners, uv2 = seeds, triangles = indices };
        // Include the maximum flight displacement and the soft outer glow in the culling bounds.
        var bounds = result.bounds;
        bounds.Expand(4f);
        result.bounds = bounds;
        result.UploadMeshData(true);
        return result;
    }

    public void SetVisible(bool visible)
    {
        if (renderer && renderer.enabled != visible) renderer.enabled = visible;
    }

    public void Dispose()
    {
        SetVisible(false);
        if (renderer) CoreUtils.Destroy(renderer.gameObject);
        CoreUtils.Destroy(mesh);
        CoreUtils.Destroy(material);
    }
}
