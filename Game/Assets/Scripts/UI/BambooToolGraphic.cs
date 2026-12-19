using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

/// <summary>以刃口为原点，手柄始终让出刀尖和刚露出的竹肉。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BambooToolGraphic : MaskableGraphic
{
    enum Tool { Splitter, Scraper, Curl }
    Tool tool;
    bool brass, warn, spotted;

    internal void SetKnife(bool split, bool upgraded, bool hot)
    {
        Tool mode = split ? Tool.Splitter : Tool.Scraper;
        if (tool == mode && brass == upgraded && warn == hot) return;
        tool = mode;
        brass = upgraded;
        warn = hot;
        SetVerticesDirty();
    }

    internal void SetCurl(bool isSpotted)
    {
        if (tool == Tool.Curl && spotted == isSpotted) return;
        tool = Tool.Curl;
        spotted = isSpotted;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (tool == Tool.Curl)
        {
            // A rolled shaving with a pale cut face and a darker outer skin.
            Color skin = spotted ? new Color32(99, 65, 108, 255) : new Color32(53, 100, 55, 255);
            Vector2 prev = new(-17, -3);
            for (int i = 0; i <= 14; i++)
            {
                float a = i * .46f;
                float r = 9 - i * .45f;
                Vector2 p = new(4 + r * Mathf.Sin(a), 3 - r * Mathf.Cos(a));
                Stroke(mesh, prev, p, 5, skin);
                Stroke(mesh, prev + Vector2.up, p + Vector2.up, 2, i < 5 ? Honey : Flax);
                prev = p;
            }
            return;
        }

        var edge = warn ? new Color32(246, 89, 48, 255) : new Color32(236, 247, 224, 255);
        Color steel = new Color32(148, 178, 169, 255);
        Color back = new Color32(54, 80, 78, 255);
        Vector2 heel;
        if (tool == Tool.Splitter)
        {
            heel = new Vector2(42, 26);
            Facet(mesh, new(1,-4), new(21,30), new(51,21), new(44,8), Cast);
            Facet(mesh, new(-3,-1), new(17,32), new(47,32), new(43,13), Umber);
            Facet(mesh, new(0,1), new(18,30), new(44,30), new(41,15), back, steel);
            Facet(mesh, new(0,1), new(17,17), new(38,17), new(41,15), edge);
            Stroke(mesh, new(8,9), new(19,30), 2, steel);
            Stroke(mesh, new(4,2), new(39,15), 1.8f, brass ? Honey : edge);
        }
        else
        {
            heel = new Vector2(15, 24);
            // Blade width matches five columns of the scraping mask.
            Facet(mesh, new(-28,-6), new(-24,15), new(26,15), new(32,-5), Cast);
            Facet(mesh, new(-30,-1), new(-25,21), new(26,21), new(30,-1), Umber);
            Facet(mesh, new(-28,1), new(-23,19), new(24,19), new(28,1), back, steel);
            Facet(mesh, new(-28,1), new(-26,6), new(26,6), new(28,1), edge, steel);
            Stroke(mesh, new(-23,17), new(21,17), 2, brass ? Honey : back);
            Stroke(mesh, new(-9,14), heel, 10, Umber);
            Stroke(mesh, new(-9,15), heel, 6, brass ? Honey : steel);
            Pin(mesh, new(-12,13), 4);
        }
        var tip = heel + new Vector2(51, 28);
        Vector2 n = Vector2.Perpendicular(tip - heel).normalized;
        Stroke(mesh, heel + new Vector2(3,-5), tip + new Vector2(3,-5), 20, Cast);
        Stroke(mesh, heel, tip, 20, Umber);
        Stroke(mesh, heel, tip, 16, Walnut);
        Stroke(mesh, heel + 3*n, tip + 3*n, 8, Oak);
        for (int j = 0; j < 9; j++)
        {
            var p = Vector2.Lerp(heel, tip, .05f + j * .11f);
            bool collar = j == 0 || j == 8;
            Stroke(mesh, p - 9*n, p + 9*n, collar ? 6 : 2, collar ? brass ? Honey : steel : Walnut);
        }
        if (brass) Pin(mesh, (heel + tip) * .5f, 6);
        Oval(mesh, Vector2.zero, 3f, 2f, edge, 10);
    }
}
