using UnityEngine;
using UnityEngine.UI;

/// <summary>直接绘制竹面网格，刮青只更新顶点颜色，不创建纹理或材质。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class BambooSurfaceGraphic : MaskableGraphic
{
    public BambooCraftProgress Progress { get; set; }
    static readonly Color Flesh = new Color(0.91f, 0.83f, 0.59f);
    static readonly Color Green = new Color(0.27f, 0.43f, 0.33f);
    static readonly Color Ink = new Color(.16f,.21f,.17f);
    static readonly float[] SplitLines = { 0.5f, 0.25f, 0.75f };

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Progress == null) return;
        Rect rect = rectTransform.rect;
        bool split = Progress.Stage == BambooCraftProgress.Step.Splitting;
        bool fourPieces = Progress.Stage == BambooCraftProgress.Step.RoughReady;
        bool spotted = Progress.IsSpottedBatch;
        Color skin = spotted ? new Color(.43f,.31f,.49f) : Green;
        if (split || fourPieces)
        {
            Quad(vh, rect, skin);
            Quad(vh, NormalRect(rect,0,.74f,1,.23f),spotted ? new Color(.54f,.42f,.57f) : new Color(.38f,.52f,.39f));
            Quad(vh, NormalRect(rect,0,.03f,1,.16f),spotted ? new Color(.34f,.25f,.39f) : new Color(.23f,.36f,.28f));
            foreach (float node in BambooCraftProgress.Nodes)
            {
                Quad(vh, NormalRect(rect, node - 0.009f, 0, 0.018f, 1), spotted ? new Color(.70f,.59f,.65f) : new Color(.66f,.72f,.48f));
                Quad(vh, NormalRect(rect, node + 0.009f, 0, 0.004f, 1), Ink);
            }
            for (int i = 0; i < (fourPieces ? SplitLines.Length : 0); i++)
                Quad(vh, NormalRect(rect, 0, SplitLines[i] - 0.024f, 1, 0.048f), new Color(0.28f, 0.18f, 0.1f));
            if (split)
            {
                Quad(vh, NormalRect(rect, 0, Progress.GuideY - BambooCraftProgress.SplitGuideTolerance,
                    1, BambooCraftProgress.SplitGuideTolerance * 2), new Color(1f, 0.91f, 0.57f, 0.1f));
                for (int i = 0; i < 30; i++)
                    Quad(vh, NormalRect(rect, i / 30f, Progress.GuideY - 0.01f, 0.022f, 0.02f), new Color(1f, 0.91f, 0.57f));
                Quad(vh, NormalRect(rect, 0, Progress.GuideY - 0.05f, 0.018f, 0.1f), Color.white);
                Quad(vh, NormalRect(rect, 0.982f, Progress.GuideY - 0.05f, 0.018f, 0.1f), Color.white);
            }
        }
        else
        {
            for (int y = 0; y < BambooCraftProgress.Rows; y++)
            for (int x = 0; x < BambooCraftProgress.Columns; x++)
            {
                float variation = ((x * 13 + y * 7) % 9) * 0.005f;
                Color color = Progress.IsRemoved(x, y) ? Flesh : skin;
                color.r += variation; color.g += variation;
                Quad(vh, NormalRect(rect, x / (float)BambooCraftProgress.Columns, y / (float)BambooCraftProgress.Rows,
                    1f / BambooCraftProgress.Columns, 1f / BambooCraftProgress.Rows), color);
            }
            // Visible raised knots remain identifiable even after their green skin is removed.
            foreach (float node in BambooCraftProgress.Nodes)
            {
                Quad(vh, NormalRect(rect, node - 0.012f, 0, 0.024f, 1), new Color(0.75f, 0.61f, 0.3f, 0.65f));
                Quad(vh, NormalRect(rect, node - 0.014f, 0, 0.004f, 1), new Color(1f, 0.86f, 0.51f));
                Quad(vh, NormalRect(rect, node + 0.012f, 0, 0.005f, 1), new Color(0.25f, 0.2f, 0.09f));
            }
            foreach (Vector2 scar in Progress.Scars)
                Line(vh, Point(rect, scar - new Vector2(0.04f, 0.035f)), Point(rect, scar + new Vector2(0.055f, 0.035f)), 3f,
                    new Color(0.29f, 0.15f, 0.075f));
        }
        if (spotted)
            for (int i = 0; i < 32; i++) {
                float x = .03f + ((i*31)%97)/104f;
                float y = .08f + ((i*17)%53)/65f;
                int cx = Mathf.RoundToInt(x*(BambooCraftProgress.Columns-1));
                int cy = Mathf.RoundToInt(y*(BambooCraftProgress.Rows-1));
                if (!split && !fourPieces && Progress.IsRemoved(cx,cy)) continue;
                Line(vh,Point(rect,new Vector2(x,y)),Point(rect,new Vector2(x+.008f,y+.018f)),3,new Color(.25f,.19f,.28f,.55f));
            }
        for (int i = 0; i < 8; i++)
            Quad(vh, NormalRect(rect, 0.015f, (i + 0.5f) / 8f, 0.97f, 0.004f), new Color(1f, 0.91f, 0.57f, 0.14f));
        for(int i=0;i<56;i++) {
            float x = ((i*37)%101)/104f;
            float y = ((i*19)%59)/60f;
            Line(vh,Point(rect,new Vector2(x,y)),Point(rect,new Vector2(Mathf.Min(.99f,x+.03f+(i%4)*.02f),y+.002f)),.8f,new Color(.91f,.9f,.69f,.17f));
        }
        Line(vh,new Vector2(rect.xMin,rect.yMin+1),new Vector2(rect.xMax,rect.yMin),3,Ink);
        Line(vh,new Vector2(rect.xMin,rect.yMax-1),new Vector2(rect.xMax,rect.yMax),3,Ink);
        Line(vh,new Vector2(rect.xMin+1,rect.yMin),new Vector2(rect.xMin,rect.yMax),3,Ink);
        Line(vh,new Vector2(rect.xMax-1,rect.yMin),new Vector2(rect.xMax,rect.yMax),3,Ink);
    }

    static Rect NormalRect(Rect r, float x, float y, float w, float h) => new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height);
    static Vector2 Point(Rect r, Vector2 p) => new Vector2(r.x + p.x * r.width, r.y + p.y * r.height);

    static void Quad(VertexHelper vh, Rect r, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(r.xMin, r.yMin), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMin, r.yMax), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMax), color, Vector2.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMin), color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i + 2, i + 3, i);
    }

    static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 d = (b - a).normalized;
        Vector2 n = new Vector2(-d.y, d.x) * width * 0.5f;
        int i = vh.currentVertCount;
        vh.AddVert(a - n, color, Vector2.zero); vh.AddVert(a + n, color, Vector2.zero);
        vh.AddVert(b + n, color, Vector2.zero); vh.AddVert(b - n, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i + 2, i + 3, i);
    }
}
