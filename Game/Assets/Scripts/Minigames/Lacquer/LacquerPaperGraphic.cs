using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>Layered paper and fibers behind the lacquer worktable.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerPaperGraphic : MaskableGraphic
{
    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect page = GetPixelAdjustedRect();
        if (page.width <= 0f || page.height <= 0f)
            return;

        Gradient(mesh, page, new Color32(198, 176, 145, 255), new Color32(240, 227, 205, 255));
        Halo(mesh, PagePoint(page, .31f, .84f), new Vector2(page.width * .76f, page.height * .54f),
            new Color(1f, .95f, .80f, .66f));

        Fold(mesh, page, new Vector2(-.12f, .13f), new Vector2(.27f, .46f), new Vector2(.67f, -.20f),
            new Vector2(1.08f, .23f), .17f, .22f, .34f);
        Fold(mesh, page, new Vector2(-.09f, -.04f), new Vector2(.32f, .19f), new Vector2(.84f, .15f),
            new Vector2(1.13f, -.12f), .11f, .17f, .72f);
        Fold(mesh, page, new Vector2(.42f, 1.18f), new Vector2(.73f, .76f), new Vector2(.76f, 1.00f),
            new Vector2(1.13f, .84f), .19f, .11f, .54f);

        uint seed = 5;
        float scale = Mathf.Min(page.width / 1920f, page.height / 1080f);
        for (int i = 0; i < 1480; i++)
        {
            float x = Next(ref seed);
            float y = Next(ref seed);
            Vector2 start = PagePoint(page, x, y);
            float length = (1.4f + Next(ref seed) * 5f) * scale;
            float density = .036f + .046f * Next(ref seed);
            Line(mesh, start, start + new Vector2(length, length * .34f), scale * .8f,
                new Color(.38f, .24f, .13f, density));
        }
    }

    static void Fold(VertexHelper mesh, Rect page, Vector2 start, Vector2 first, Vector2 second, Vector2 end,
        float nearWidth, float farWidth, float light)
    {
        const int sections = 56;
        Color brown = new Color32(167, 138, 107, 255);
        Color ivory = new Color32(250, 238, 213, 255);

        for (int i = 0; i < sections; i++)
        {
            float t0 = i / (float)sections;
            float t1 = (i + 1f) / sections;
            Vector2 a = PaperCurve(page, start, first, second, end, t0);
            Vector2 b = PaperCurve(page, start, first, second, end, t1);
            float height0 = page.height * Mathf.Lerp(nearWidth, farWidth, t0);
            float height1 = page.height * Mathf.Lerp(nearWidth, farWidth, t1);
            Color aFace = Color.Lerp(brown, ivory, Mathf.Clamp01(light + .34f * Mathf.Sin(t0 * 7.2f + .4f)));
            Color bFace = Color.Lerp(brown, ivory, Mathf.Clamp01(light + .34f * Mathf.Sin(t1 * 7.2f + .4f)));

            Strip(mesh, a + Vector2.down * 28f, a, b, b + Vector2.down * 28f,
                new Color(.29f, .16f, .09f, 0f), new Color(.29f, .16f, .09f, .21f),
                new Color(.29f, .16f, .09f, .21f), new Color(.29f, .16f, .09f, 0f));
            Strip(mesh, a, a + Vector2.up * height0, b + Vector2.up * height1, b,
                aFace, Color.Lerp(aFace, ivory, .65f), Color.Lerp(bFace, ivory, .65f), bFace);
        }
    }

    static Vector2 PaperCurve(Rect page, Vector2 start, Vector2 first, Vector2 second, Vector2 end, float t)
    {
        float u = 1f - t;
        Vector2 point = u * u * u * start + 3f * u * u * t * first + 3f * u * t * t * second + t * t * t * end;
        return PagePoint(page, point.x, point.y);
    }

    static void Strip(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color ca, Color cb, Color cc, Color cd)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a, ca, Vector2.zero);
        mesh.AddVert(b, cb, Vector2.zero);
        mesh.AddVert(c, cc, Vector2.zero);
        mesh.AddVert(d, cd, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }

    static Vector2 PagePoint(Rect page, float x, float y) =>
        new Vector2(page.xMin + x * page.width, page.yMin + y * page.height);

    static float Next(ref uint seed)
    {
        seed = unchecked(1664525u * seed + 1013904223u);
        return (seed >> 8) / 16777216f;
    }
}
