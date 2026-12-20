using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

/// <summary>台后山色、竹影和木架只在换工序或尺寸改变时重绘。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BambooBenchGraphic : MaskableGraphic
{
    bool drawing, gates;

    internal void SetFinishing(bool finishing, bool gateStage)
    {
        bool drawStage = finishing && !gateStage;
        if (drawing == drawStage && gates == gateStage) return;
        drawing = drawStage;
        gates = gateStage;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        Wash(mesh, r, new Color32(112, 151, 125, 255), new Color32(255, 235, 185, 255));
        Vector2 sun = At(r, .74f, .875f);
        Oval(mesh, sun, 31, 31, new Color(1, .95f, .78f, .29f));
        Oval(mesh, sun, 25, 25, new Color(1, .97f, .8f, .88f));
        for (int layer = 0; layer < 3; layer++)
        {
            Vector2 prev = default;
            Color ridge = new Color(.14f, .34f, .30f, .15f + .11f * layer);
            for (int i = 0; i <= 72; i++)
            {
                float t = i / 72f, a = t * 13f + layer * 2.4f;
                float h = .67f - layer * .16f + .122f * Mathf.Sin(a) + .06f * Mathf.Cos(a * 2.2f)
                    + .025f * Mathf.Sin(5 * a) + .023f * Noise(i + layer * 41);
                var p = At(r, t, h);
                if (i > 0)
                    Facet(mesh, new Vector2(prev.x, r.yMin), prev, p, new Vector2(p.x, r.yMin), ridge);
                prev = p;
            }
        }
        for (int i = 0; i < 42; i++)
        {
            Vector2 p = At(r, .01f + .935f * Noise(12 + i), .30f + .68f * Noise(i * 7));
            Stroke(mesh, p, p + new Vector2(5 + i % 8 * 4, .65f), 1, new Color(1, .94f, .74f, .44f));
        }
        Sprig(mesh, At(r, .004f, .98f), 1);
        Sprig(mesh, At(r, .996f, .95f), -1);
        if (gates)
        {
            GateRack(mesh, r);
            return;
        }
        float deck = drawing ? .41f : .21f;
        Rect top = new Rect(r.x, r.y, r.width, r.height * deck);
        Wash(mesh, top, new Color32(67, 49, 36, 255), new Color32(166, 118, 70, 255));
        for (int i = 0; i < 152; i++)
        {
            Vector2 a = At(top, Noise(i * 7 + 2) * .94f, Noise(i * 11) * .96f);
            Stroke(mesh, a, a + new Vector2(6 + Noise(i + 4) * 52, .6f), i % 3 == 0 ? 1.5f : .75f,
                i % 3 == 0 ? new Color(.2f, .13f, .07f, .27f) : new Color(1, .84f, .58f, .21f));
        }
        Stroke(mesh, new Vector2(top.x, top.yMax), new Vector2(top.xMax, top.yMax), 3, Honey);
        if (!drawing)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * r.width * .366f;
                Rect stand = new Rect(x - 32, -118, 64, 232);
                Wash(mesh, stand, Walnut, Oak);
                Box(mesh, new Rect(stand.x + 5, stand.y, 3, stand.height), new Color(1, .85f, .5f, .3f));
                for (int j = -1; j <= 1; j += 2)
                {
                    Box(mesh, new Rect(x - 36, j * 103 - 9, 72, 18), Umber);
                    Box(mesh, new Rect(x - 34, j * 103 - 7, 68, 14), BronzeWood);
                    Pin(mesh, new Vector2(x, j * 103), 6);
                }
            }
        }
        Box(mesh, new Rect(r.x, r.yMax - 3, r.width, 3), Umber);
        Box(mesh, new Rect(r.x, r.y, r.width, 4), Umber);
    }

    // 刀架和窗景固定在工作台上，运动的只有柱座和手里的篾片。
    internal const float RailHeight = 24f;

    static void GateBench(VertexHelper m, Rect r)
    {
        // 木窗和案面固定不动。下方的篾料留在刀架背后。
        Color shade = new Color32(100, 71, 45, 255);
        Color timber = new Color32(161, 116, 73, 255);
        float sill = r.yMin + 83;
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? r.xMin : r.xMax - 22;
            Wash(m, new Rect(x, sill, 22, r.yMax - sill), shade, timber);
            Box(m, new Rect(x + 4, sill, 2, r.yMax - sill), BronzeWood);
            Box(m, new Rect(x + 16, sill, 6, r.yMax - sill), Cast);
        }
        Box(m, new Rect(r.xMin, sill, r.width, 11), shade);
        Box(m, new Rect(r.xMin, sill + 7, r.width, 3), new Color32(209, 162, 100, 255));
        Rect board = new Rect(r.xMin, r.yMin + RailHeight, r.width, sill - r.yMin - RailHeight);
        Wash(m, board, new Color32(148, 100, 60, 255), new Color32(226, 182, 120, 255));
        for (int j = 0; j < 126; j++)
        {
            var a = At(board, Noise(j+16) * .95f, Noise(j*23));
            Stroke(m, a, a + new Vector2(9+Noise(j)*41,.3f), 1,
                j % 2 == 0 ? new Color(.28f,.16f,.07f,.24f) : new Color(1,.85f,.53f,.33f));
        }
        for (int j = 1; j < 3; j++)
        {
            Vector2 a = At(board, 0, j * .33f);
            Stroke(m, a, a + Vector2.right * board.width, 1.5f, Cast);
        }
        // 靠窗码好的篾片，压暗边缘使其和正在加工的篾尖区分开。
        Vector2 left = At(board, .655f, .40f);
        Vector2 right = At(board, .866f, .64f);
        Stroke(m, left + Vector2.down * 4, right + Vector2.down * 4, 20, Cast);
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = left + new Vector2(Noise(i)*38 - 18, i*4);
            Vector2 b = right + new Vector2(Noise(i+8)*44 - 22, i*3);
            Stroke(m, a, b, 5, shade);
            Stroke(m, a + Vector2.up, b + Vector2.up, 2.5f, new Color32(223, 179, 99, 255));
        }
        for (int i = 0; i < 2; i++)
        {
            Vector2 p = Vector2.Lerp(left, right, .16f + i * .67f);
            Stroke(m, p + new Vector2(3,-4), p + new Vector2(-4,19), 8, shade);
            Stroke(m, p + new Vector2(5,-4), p + new Vector2(-2,19), 1.3f, BronzeWood);
        }
    }

    static void GateRack(VertexHelper mesh, Rect r)
    {
        GateBench(mesh, r);
        // 浅色窗纱压低远山对比，让篾尖的深色轮廓始终可读。
        Wash(mesh, r, new Color(1, .87f, .59f, .36f), new Color(1, .96f, .79f, .13f));
        for (int side = 0; side < 2; side++)
        {
            bool top = side == 1;
            float y = top ? r.yMax - RailHeight : r.yMin;
            var beam = new Rect(r.xMin, y, r.width, RailHeight);
            Box(mesh, new Rect(r.xMin, y - 3, r.width, RailHeight + 3), Cast);
            Wash(mesh, beam, Walnut, new Color32(176, 115, 62, 255));
            for (int i = 0; i < 80; i++)
            {
                int seed = i + side * 113;
                Vector2 a = At(beam, Noise(seed) * .96f, .06f + .88f * Noise(seed + 14));
                Stroke(mesh, a, a + new Vector2(7 + 31 * Noise(seed + 8), .45f), 1,
                    i % 3 == 0 ? Cast : new Color(1, .85f, .52f, .25f));
            }
            float groove = top ? y + 5 : beam.yMax - 10;
            Box(mesh, new Rect(r.xMin, groove, r.width, 5), Umber);
            Box(mesh, new Rect(r.xMin, groove - 1.5f, r.width, 1.5f), BronzeWood);
            Box(mesh, new Rect(r.xMin, y, r.width, 2), Umber);
            Box(mesh, new Rect(r.xMin, beam.yMax - 2, r.width, 2), top ? Umber : Honey);
        }
    }

    static void Sprig(VertexHelper mesh, Vector2 start, int dir)
    {
        Color c = new Color(.14f, .28f, .23f, .74f);
        Vector2 along = new Vector2(dir * 120, -18);
        Stroke(mesh, start, start + along, 2.3f, c);
        for (int i = 0; i < 9; i++)
        {
            Vector2 a = start + along * (.035f + i * .116f);
            Vector2 b = a + new Vector2(dir * (15 + 32 * Noise(i)), i % 3 == 1 ? 15 : -18 - 40 * Noise(i + 3));
            Vector2 mid = Vector2.Lerp(a, b, .42f);
            Facet(mesh, a, mid + new Vector2(3, 5), b, mid - new Vector2(5, 3), c);
        }
    }
}

internal static class BambooBenchArt
{
    internal static readonly Color Umber = new Color32(43, 42, 33, 255);
    internal static readonly Color Walnut = new Color32(78, 46, 32, 255);
    internal static readonly Color Oak = new Color32(160, 95, 49, 255);
    internal static readonly Color BronzeWood = new Color32(181, 123, 57, 255);
    internal static readonly Color Honey = new Color32(247, 195, 101, 255);
    internal static readonly Color Flax = new Color32(255, 244, 199, 255);
    internal static readonly Color Cast = new Color32(36, 24, 12, 85);

    internal static Vector2 At(Rect r, float x, float y) => new(r.x + r.width * x, r.y + r.height * y);
    internal static float Noise(int seed)
    {
        uint n = unchecked((uint)(seed * 747796405 + 2891336453u));
        n = unchecked(((n >> (int)((n >> 28) + 4)) ^ n) * 277803737u);
        return (((n >> 22) ^ n) & 65535) / 65535f;
    }

    internal static void Facet(VertexHelper m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color low, Color high)
    {
        int v = m.currentVertCount;
        m.AddVert(a, low, Vector2.zero);
        m.AddVert(b, high, Vector2.zero);
        m.AddVert(c, high, Vector2.zero);
        m.AddVert(d, low, Vector2.zero);
        m.AddTriangle(v, v + 1, v + 2);
        m.AddTriangle(v + 2, v + 3, v);
    }

    internal static void Facet(VertexHelper m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color c1)
        => Facet(m, a, b, c, d, c1, c1);

    internal static void Wash(VertexHelper m, Rect r, Color low, Color high)
        => Facet(m, r.min, new Vector2(r.xMin, r.yMax), r.max, new Vector2(r.xMax, r.yMin), low, high);
    internal static void Box(VertexHelper m, Rect r, Color tint) => Wash(m, r, tint, tint);
    internal static void Stroke(VertexHelper m, Vector2 a, Vector2 b, float thickness, Color tint)
    {
        Vector2 n = Vector2.Perpendicular(b - a).normalized * (thickness * .5f);
        Facet(m, a - n, a + n, b + n, b - n, tint);
    }

    internal static void Oval(VertexHelper m, Vector2 center, float x, float y, Color tint, int steps = 20)
    {
        int v = m.currentVertCount;
        m.AddVert(center, tint, Vector2.zero);
        for (int i = 0; i <= steps; i++)
        {
            float a = i * (2 * Mathf.PI / steps);
            m.AddVert(center + new Vector2(x * Mathf.Cos(a), y * Mathf.Sin(a)), tint, Vector2.zero);
            if (i != 0) m.AddTriangle(v, v + i + 1, v + i);
        }
    }

    internal static void Pin(VertexHelper m, Vector2 p, float radius)
    {
        Oval(m, p, radius, radius, Umber, 12);
        Oval(m, p, radius * .76f, radius * .76f, Honey, 12);
        Stroke(m, p - Vector2.one * radius * .32f, p + Vector2.one * radius * .32f, 1.6f, Walnut);
    }
}
