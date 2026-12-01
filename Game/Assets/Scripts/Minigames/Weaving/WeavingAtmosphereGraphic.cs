using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>Static ink-paper grain and warm side lighting behind the weaving interface.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WeavingAtmosphereGraphic : MaskableGraphic
{
    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        Gradient(mesh, rect, new Color32(12, 12, 11, 255), new Color32(23, 19, 15, 255));

        float unit = Mathf.Min(rect.width / 1920f, rect.height / 1080f);
        Vector2 light = rect.center + new Vector2(-540f, 238f) * unit;
        Halo(mesh, light, new Vector2(1040f, 740f) * unit, new Color(0.50f, .30f, .15f, .22f));
        Halo(mesh, light + new Vector2(-205f, 145f) * unit, new Vector2(700f, 480f) * unit,
            new Color(.64f, .40f, .21f, .17f));
        Halo(mesh, rect.center + new Vector2(538f, -190f) * unit, new Vector2(615f, 540f) * unit,
            new Color(.17f, .27f, .21f, .15f));

        Vector2 arcCenter = rect.center + new Vector2(-354f, 88f) * unit;
        Color brass = new Color(.85f, .66f, .36f, .155f);
        Arc(mesh, arcCenter, new Vector2(500f, 495f) * unit, 0f, Mathf.PI * 2f, .85f * unit, brass);
        Arc(mesh, arcCenter, new Vector2(455f, 450f) * unit, -.63f, 3.76f, .85f * unit,
            new Color(brass.r, brass.g, brass.b, .095f));
        Arc(mesh, arcCenter, new Vector2(536f, 532f) * unit, 1.35f, 2.94f, 1f * unit, brass);

        uint grain = 7919;
        for (int i = 0; i < 1250; i++)
        {
            float u = Next(ref grain);
            float v = Next(ref grain);
            Vector2 position = new Vector2(rect.xMin + rect.width * u, rect.yMin + rect.height * v);
            float length = (1f + Next(ref grain) * 5f) * unit;
            float lightness = 1f - Mathf.Clamp01(Vector2.Distance(position, light) / (950f * unit));
            float opacity = (.025f + lightness * .11f) * (.3f + Next(ref grain) * .7f);
            Line(mesh, position, position + new Vector2(length, length * .15f), unit,
                new Color(.91f, .73f, .47f, opacity));
        }
    }

    static float Next(ref uint value)
    {
        value = unchecked(value * 1664525u + 1013904223u);
        return (value >> 8) / 16777216f;
    }
}
