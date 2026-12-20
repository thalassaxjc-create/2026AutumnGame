using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;

/// <summary>纯色漆点与漆条，按住时随扫线收短未完成的部分。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerNoteGraphic : MaskableGraphic
{
    Color lacquerColor;
    Vector2[] path;
    float approach;
    float strokeProgress;
    bool strokeActive, inWindow;

    bool highlighted;
    internal void Highlight(bool value)
    {
        if (highlighted == value) return;
        highlighted = value;
        SetVerticesDirty();
    }

    internal void Configure(Color paint, Vector2[] track)
    {
        highlighted = false;
        lacquerColor = paint;
        strokeActive = inWindow = false;
        approach = strokeProgress = 0f;
        path = track;
        SetVerticesDirty();
    }

    public void SetApproach(float value, bool hittable)
    {
        value = Mathf.Clamp01(value);
        if (inWindow == hittable && Mathf.Abs(approach - value) < 0.002f)
            return;

        inWindow = hittable;
        approach = value;
        SetVerticesDirty();
    }

    public void SetStrokeProgress(float value)
    {
        value = Mathf.Clamp01(value);
        if (strokeActive && Mathf.Abs(strokeProgress - value) < 0.002f)
            return;

        strokeActive = true;
        strokeProgress = value;
        SetVerticesDirty();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (path == null)
        {
            Vector2 center = rectTransform.rect.center;
            DrawApproach(vh, center, Mathf.Lerp(73f, 43f, approach));
            DrawPigment(vh, center, 37f);
        }
        else DrawStroke(vh);
        if (highlighted)
        {
            Vector2 point = path == null ? rectTransform.rect.center :
                path[Mathf.RoundToInt(strokeProgress * (path.Length - 1))];
            Ring(vh, point, 63f + 5f * Mathf.Sin(Time.unscaledTime * 8f), 7f, new Color32(255, 215, 66, 255));
        }
    }

    void DrawStroke(VertexHelper mesh)
    {
        float step = strokeProgress * (path.Length - 1);
        int current = Mathf.Min((int)step, path.Length - 2);
        Vector2 head = Vector2.Lerp(path[current], path[current + 1], step - current);
        Color edge = Color.Lerp(lacquerColor, new Color32(40, 26, 23, 255), .67f);
        Color cream = new Color32(255, 244, 209, 255);
        // Trim at the interpolated head even when the brush reverses mid-stroke.
        for (int layer = 0; layer < 2; layer++)
        {
            float width = layer == 0 ? 42f : 35f;
            Color fill = layer == 0 ? edge : lacquerColor;
            Vector2 a = head;
            for (int i = current + 1; i < path.Length; i++)
            {
                var b = path[i];
                Line(mesh, a, b, width, fill);
                Disc(mesh, b, Vector2.one * (width * .5f), fill, fill);
                a = b;
            }
        }
        Ring(mesh, path[^1], 22f, 2.3f, cream);
        DrawPigment(mesh, head, strokeActive ? 27f : 35f);
        if (strokeActive) Ring(mesh, head, 32f, 3.5f, cream);
        else DrawApproach(mesh, head, Mathf.Lerp(66f, 42f, approach));
    }

    void DrawApproach(VertexHelper mesh, Vector2 center, float radius)
    {
        // The outer ring distinguishes the real beat from a nearby return pass.
        if (inWindow)
        {
            Ring(mesh, center, radius, 6f, new Color32(57, 33, 24, 232));
            Ring(mesh, center, radius, 3.5f, new Color32(255, 250, 220, 255));
            return;
        }
        Ring(mesh, center, radius, 4.2f, new Color(.24f, .13f, .095f, Mathf.Lerp(.33f, .91f, approach)));
        Ring(mesh, center, radius + 1.6f, 1.4f, new Color(1f, .95f, .80f, Mathf.Lerp(.26f, .92f, approach)));
    }

    void DrawPigment(VertexHelper mesh, Vector2 center, float radius)
    {
        Color ink = Color.Lerp(lacquerColor, new Color32(43, 26, 22, 255), .68f);
        Disc(mesh, center, Vector2.one * (radius + 2.5f), ink, ink);
        Disc(mesh, center, Vector2.one * radius, lacquerColor, lacquerColor);
    }
}

internal static class LacquerPaintMesh
{
    internal static void Disc(VertexHelper mesh, Vector2 center, Vector2 radii, Color bottom, Color top)
    {
        const int sections = 36;
        int index = mesh.currentVertCount;
        mesh.AddVert(center, Color.Lerp(bottom, top, .5f), Vector2.zero);
        for (int i = 0; i <= sections; i++)
        {
            float angle = i * (Mathf.PI * 2f / sections);
            float y = Mathf.Sin(angle);
            Vector2 radial = new Vector2(Mathf.Cos(angle) * radii.x, y * radii.y);
            mesh.AddVert(center + radial, Color.Lerp(bottom, top, .5f + .5f * y), Vector2.zero);
            if (i > 0)
                mesh.AddTriangle(index, index + i + 1, index + i);
        }
    }

    internal static void Ring(VertexHelper mesh, Vector2 center, float radius, float thickness, Color color)
    {
        const int sections = 40;
        int index = mesh.currentVertCount;
        for (int i = 0; i <= sections; i++)
        {
            float angle = i * (Mathf.PI * 2f / sections);
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(center + radial * (radius + thickness * .5f), color, Vector2.zero);
            mesh.AddVert(center + radial * (radius - thickness * .5f), color, Vector2.zero);
            if (i == 0)
                continue;
            int point = index + i * 2;
            mesh.AddTriangle(point - 2, point - 1, point);
            mesh.AddTriangle(point - 1, point + 1, point);
        }
    }
}
