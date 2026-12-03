using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared beveled surfaces for the weaving track, keycaps and falling notes.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WeavingSurfaceGraphic : MaskableGraphic
{
    Color bottom;
    Color top;
    Color edge;
    float corner;
    bool bamboo;

    internal void Configure(Color lower, Color upper, Color rim, float cut, bool isBamboo = false)
    {
        bottom = lower;
        top = upper;
        edge = rim;
        corner = cut;
        bamboo = isBamboo;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 3f || rect.height <= 3f)
            return;

        WeavingUiMesh.CutPanel(mesh, rect, corner, edge * new Color(.64f, .64f, .64f, 1f), edge);
        Rect face = WeavingUiMesh.Inset(rect, 1.4f);
        WeavingUiMesh.CutPanel(mesh, face, corner - 1f, bottom, top);

        if (!bamboo)
            return;

        for (int i = 1; i <= 5; i++)
        {
            float y = Mathf.Lerp(face.yMin + 3f, face.yMax - 3f, i / 6f);
            float inset = 9f + (i % 3) * 6f;
            WeavingUiMesh.Line(mesh, new Vector2(face.xMin + inset, y),
                new Vector2(face.xMax - inset, y + 1f), .8f,
                i % 2 == 0 ? new Color(1f, .96f, .79f, .19f) : new Color(.22f, .15f, .10f, .12f));
        }
    }
}

internal static class WeavingUiMesh
{
    internal static Rect Inset(Rect rect, float amount) =>
        Rect.MinMaxRect(rect.xMin + amount, rect.yMin + amount, rect.xMax - amount, rect.yMax - amount);

    internal static void Box(VertexHelper mesh, Rect rect, Color color) => Gradient(mesh, rect, color, color);

    internal static void Gradient(VertexHelper mesh, Rect rect, Color bottom, Color top)
    {
        int start = mesh.currentVertCount;
        Vertex(mesh, new Vector2(rect.xMin, rect.yMin), bottom);
        Vertex(mesh, new Vector2(rect.xMin, rect.yMax), top);
        Vertex(mesh, new Vector2(rect.xMax, rect.yMax), top);
        Vertex(mesh, new Vector2(rect.xMax, rect.yMin), bottom);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }

    internal static void CutPanel(VertexHelper mesh, Rect rect, float corner, Color bottom, Color top)
    {
        float cut = Mathf.Clamp(corner, 0f, Mathf.Min(rect.width, rect.height) * .5f);
        if (cut <= 0f)
        {
            Gradient(mesh, rect, bottom, top);
            return;
        }

        Color lowerCut = Color.Lerp(bottom, top, cut / rect.height);
        Color upperCut = Color.Lerp(bottom, top, 1f - cut / rect.height);
        int start = mesh.currentVertCount;
        Vertex(mesh, new Vector2(rect.xMin + cut, rect.yMin), bottom);
        Vertex(mesh, new Vector2(rect.xMin, rect.yMin + cut), lowerCut);
        Vertex(mesh, new Vector2(rect.xMin, rect.yMax - cut), upperCut);
        Vertex(mesh, new Vector2(rect.xMin + cut, rect.yMax), top);
        Vertex(mesh, new Vector2(rect.xMax - cut, rect.yMax), top);
        Vertex(mesh, new Vector2(rect.xMax, rect.yMax - cut), upperCut);
        Vertex(mesh, new Vector2(rect.xMax, rect.yMin + cut), lowerCut);
        Vertex(mesh, new Vector2(rect.xMax - cut, rect.yMin), bottom);
        for (int i = 1; i < 7; i++)
            mesh.AddTriangle(start, start + i, start + i + 1);
    }

    internal static void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 direction = to - from;
        if (direction.sqrMagnitude < .0001f)
            return;

        Vector2 normal = new Vector2(-direction.y, direction.x).normalized * (width * .5f);
        int start = mesh.currentVertCount;
        Vertex(mesh, from - normal, color);
        Vertex(mesh, from + normal, color);
        Vertex(mesh, to + normal, color);
        Vertex(mesh, to - normal, color);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }

    internal static void Diamond(VertexHelper mesh, Vector2 center, float halfWidth, float halfHeight, Color low, Color high)
    {
        int start = mesh.currentVertCount;
        Color middle = Color.Lerp(low, high, .5f);
        Vertex(mesh, center + Vector2.left * halfWidth, middle);
        Vertex(mesh, center + Vector2.up * halfHeight, high);
        Vertex(mesh, center + Vector2.right * halfWidth, middle);
        Vertex(mesh, center + Vector2.down * halfHeight, low);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }

    internal static void Halo(VertexHelper mesh, Vector2 center, Vector2 radii, Color glow)
    {
        const int segments = 48;
        Color transparent = new Color(glow.r, glow.g, glow.b, 0f);
        int start = mesh.currentVertCount;
        Vertex(mesh, center, glow);
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * (Mathf.PI * 2f / segments);
            Vertex(mesh, center + new Vector2(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y), transparent);
            if (i != 0)
                mesh.AddTriangle(start, start + i + 1, start + i);
        }
    }

    internal static void Arc(VertexHelper mesh, Vector2 center, Vector2 radii, float start, float end, float width, Color color)
    {
        int segments = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(end - start) * 12f));
        Vector2 last = center + new Vector2(Mathf.Cos(start) * radii.x, Mathf.Sin(start) * radii.y);
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Lerp(start, end, i / (float)segments);
            Vector2 next = center + new Vector2(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y);
            Line(mesh, last, next, width, color);
            last = next;
        }
    }

    static void Vertex(VertexHelper mesh, Vector2 position, Color color)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        mesh.AddVert(vertex);
    }
}
