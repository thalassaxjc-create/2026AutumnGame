using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;

/// <summary>
/// 程序化绘制漆点与长漆条。长漆条始终从局部坐标左端拖向右端，
/// 实际方向由 RectTransform 的旋转决定。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerNoteGraphic : MaskableGraphic
{
    public const float StrokePadding = 105f;

    public enum NoteShape
    {
        Tap,
        Stroke
    }

    NoteShape shape;
    Color lacquerColor = Color.red;
    float approach;
    float strokeProgress;
    bool strokeActive;
    bool following;

    float bend;
    bool corner, gap;
    internal void SetPath(float amount, bool turn, bool patch)
    {
        bend = amount;
        corner = turn;
        gap = patch;
        SetVerticesDirty();
    }

    internal static Vector2 Point(Vector2 a, Vector2 b, float t, float height, bool turn)
    {
        float arc = turn ? 1 - Mathf.Abs(t * 2 - 1) : 4 * t * (1 - t);
        return Vector2.Lerp(a, b, t) + Vector2.Perpendicular((b-a).normalized) * (height * arc);
    }

    public void Configure(NoteShape noteShape, Color color)
    {
        shape = noteShape;
        lacquerColor = color;
        strokeProgress = 0f;
        strokeActive = false;
        following = true;
        SetVerticesDirty();
    }

    public void SetApproach(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Abs(approach - value) < 0.002f)
            return;

        approach = value;
        SetVerticesDirty();
    }

    public void SetStrokeProgress(float value, bool onTrack)
    {
        value = Mathf.Clamp01(value);
        if (strokeActive && Mathf.Abs(strokeProgress - value) < 0.002f && following == onTrack)
            return;

        strokeActive = true;
        strokeProgress = value;
        following = onTrack;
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
        Rect r = GetPixelAdjustedRect();

        if (shape == NoteShape.Tap)
            DrawTap(vh, r);
        else
            DrawStroke(vh, r);
    }

    void DrawTap(VertexHelper mesh, Rect rect)
    {
        Vector2 center = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * .25f;
        float ring = Mathf.Lerp(radius * 1.95f, radius * 1.13f, approach);
        if (gap)
        {
            Color wet = Color.Lerp(lacquerColor, new Color(.25f,.13f,.08f), .35f);
            Line(mesh, center + Vector2.left*74f, center + Vector2.left*43f, 35f, wet);
            Line(mesh, center + Vector2.right*74f, center + Vector2.right*43f, 35f, wet);
        }
        DrawApproach(mesh, center, ring);
        DrawPigment(mesh, center, radius);

        float core = Mathf.Lerp(3.8f, 7f, approach);
        Disc(mesh, center, Vector2.one * core,
            new Color32(230, 191, 137, 245), new Color32(255, 247, 219, 255));
    }

    void DrawStroke(VertexHelper mesh, Rect rect)
    {
        float radius = Mathf.Min(35f, rect.height * .27f);
        Vector2 padding = Vector2.right * ((rect.width - StrokePadding) * .5f);
        Vector2 start = rect.center - padding;
        Vector2 end = rect.center + padding;
        Vector2 filledEnd = Point(start, end, strokeProgress, bend, corner);
        Color ink = Color.Lerp(lacquerColor, new Color32(40, 26, 23, 255), .64f);
        Color pigment = Color.Lerp(lacquerColor, ink, .24f);
        Color cream = new Color32(247, 229, 195, 255);

        Vector2 shadow = new Vector2(3f, -5f);
        int sections = bend == 0 ? 1 : 12;
        Color fill = following ? lacquerColor : Color.Lerp(ink, lacquerColor, .40f);
        for (int i = 0; i < sections; i++)
        {
            var a = Point(start, end, i/(float)sections, bend, corner);
            var b = Point(start, end, (i+1f)/sections, bend, corner);
            Line(mesh, a + shadow, b + shadow, radius * 1.62f, new Color32(53,34,22,76));
            Line(mesh, a, b, radius * 1.57f, ink);
            Line(mesh, a, b, radius * 1.18f, Color.Lerp(ink, pigment, .46f));
            if (i > 0) Disc(mesh, a, Vector2.one * radius * .59f, pigment, ink);
            Line(mesh, a + Vector2.up * 12f, b + Vector2.up * 12f, 2f, Color.Lerp(pigment, cream, .42f));
            if (i < strokeProgress * sections)
                Line(mesh, a, i+1 <= strokeProgress*sections ? b : filledEnd, radius*1.12f, fill);
        }
        if (strokeProgress > .001f) Disc(mesh, filledEnd, Vector2.one * (radius * .54f), fill, fill);

        Disc(mesh, end, Vector2.one * (radius * .74f), ink, Color.Lerp(ink, pigment, .46f));
        Ring(mesh, end, radius * .54f, 2.3f, cream);
        DrawPigment(mesh, start, radius * .95f);
        if (!strokeActive)
        {
            DrawApproach(mesh, start, Mathf.Lerp(radius * 1.75f, radius * 1.12f, approach));
            Ring(mesh, start, radius * .59f, 2.4f, cream);
        }

        for (int i = 1; i <= 3; i++)
        {
            float t = i / 4f;
            Vector2 center = Point(start, end, t, bend, corner);
            Vector2 tangent = (Point(start, end, t + .01f, bend, corner)
                - Point(start, end, t - .01f, bend, corner)).normalized;
            Vector2 side = Vector2.Perpendicular(tangent) * 9f;
            Vector2 tip = center + tangent * 6f;
            Vector2 back = center - tangent * 5f;
            Color arrow = new Color(1f, .93f, .83f, .78f);
            Line(mesh, back + side, tip, 2.7f, arrow);
            Line(mesh, tip, back - side, 2.7f, arrow);
        }

        if (strokeActive)
        {
            Halo(mesh, filledEnd, Vector2.one * 26f, new Color(1f, .87f, .52f, .55f));
            Disc(mesh, filledEnd, Vector2.one * 12f, new Color32(90, 53, 26, 255), new Color32(164, 103, 43, 255));
            Disc(mesh, filledEnd, Vector2.one * 8.5f, new Color32(249, 219, 150, 255), new Color32(255, 251, 225, 255));
        }
    }

    void DrawApproach(VertexHelper mesh, Vector2 center, float radius)
    {
        Ring(mesh, center, radius, 4.2f, new Color(.24f, .13f, .095f, Mathf.Lerp(.33f, .91f, approach)));
        Ring(mesh, center, radius + 1.6f, 1.4f, new Color(1f, .95f, .80f, Mathf.Lerp(.26f, .92f, approach)));
    }

    void DrawPigment(VertexHelper mesh, Vector2 center, float radius)
    {
        Color ink = Color.Lerp(lacquerColor, new Color32(43, 26, 22, 255), .68f);
        Color light = Color.Lerp(lacquerColor, new Color32(239, 208, 164, 255), .16f);
        Disc(mesh, center + new Vector2(3f, -4f), Vector2.one * (radius + 4f),
            new Color32(68, 37, 26, 76), new Color32(68, 37, 26, 42));
        Disc(mesh, center, Vector2.one * (radius + 3f), ink, new Color32(154, 104, 66, 255));
        Disc(mesh, center, Vector2.one * radius, Color.Lerp(ink, lacquerColor, .56f), light);
        Halo(mesh, center + new Vector2(-radius * .29f, radius * .36f),
            new Vector2(radius * .58f, radius * .33f), new Color(1f, .92f, .77f, .41f));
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
