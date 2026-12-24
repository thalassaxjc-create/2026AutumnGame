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
        transparent.renderQueue=3000;
        return transparent;
    }

    internal static void Release(Material material)
    {
        if (!material) return;
        if (Application.isPlaying) Object.Destroy(material);
        else Object.DestroyImmediate(material);
    }
}

/// <summary>The back lane runs below the ridge of the family home. Fade the hall as a unit,
/// including its separate chimney, while keeping the lane, courtyard floor and colliders intact.</summary>
internal sealed class CourtyardOcclusion : IDisposable
{
    readonly List<(Renderer part, Material[] original, Material[] faded)> parts = new();
    readonly Dictionary<Material,Material> paints = new();
    static readonly int Veil = Shader.PropertyToID("_Veil");
    static readonly int Tint = Shader.PropertyToID("_BaseColor");
    Renderer roof;
    float amount;
    public bool Obstructing { get; private set; }

    internal void Bind(Renderer part)
    {
        if (part.name == "V4_Roofs") roof = part;
        var original = part.sharedMaterials;
        var faded = new Material[original.Length];
        for (int i=0; i<original.Length; ++i)
        {
            var source = original[i];
            if (!source || !source.HasProperty("_SrcBlend")) { faded[i]=source; continue; }
            if (!paints.TryGetValue(source, out var paint))
            {
                paint = OcclusionPaint.Create(source);
                paints.Add(source, paint);
            }
            faded[i] = paint;
        }
        parts.Add((part, original, faded));
    }

    internal void Evaluate(Vector3 eye, Vector3 player, float seconds)
    {
        if (!roof) return;
        Bounds silhouette = roof.bounds;
        // The controller pivot is near the waist. Check the feet too, before the player disappears.
        Vector3 foot = player - Vector3.up * .84f;
        Vector3 towardEye = eye - foot;
        bool behind = foot.z > silhouette.max.z && eye.z < foot.z;
        silhouette.Expand(Obstructing ? 2.1f : 1.32f);
        Obstructing = behind && silhouette.IntersectRay(new Ray(foot, towardEye), out float distance)
            && distance < towardEye.magnitude;
        float next = Mathf.MoveTowards(amount, Obstructing ? 1 : 0, Mathf.Max(0, seconds)*5.6f);
        if (amount == next) return;
        if (amount == 0 || next == 0)
            foreach (var item in parts)
                if (item.part) item.part.sharedMaterials = next == 0 ? item.original : item.faded;
        amount = next;
        // A tiled roof, its underside and two walls often overlap on the same pixel.
        float alpha = Mathf.Lerp(1f,.103f,Mathf.SmoothStep(0f,1f,amount));
        foreach (var pair in paints)
        {
            if (pair.Key.HasProperty(Veil)) pair.Value.SetFloat(Veil,alpha);
            else if (pair.Key.HasProperty(Tint))
            {
                Color color = pair.Key.GetColor(Tint);
                color.a *= alpha;
                pair.Value.SetColor(Tint,color);
            }
        }
    }

    public void Dispose()
    {
        if (amount > 0)
            foreach (var item in parts)
                if (item.part) item.part.sharedMaterials = item.original;
        foreach (var paint in paints.Values) OcclusionPaint.Release(paint);
        paints.Clear();
        parts.Clear();
        roof = null;
    }
}
