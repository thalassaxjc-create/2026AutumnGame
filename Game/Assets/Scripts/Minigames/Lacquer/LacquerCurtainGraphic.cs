using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>
/// 刷漆工作台的木框、竹帘和随刷漆推进的漆面。
/// 漆面会随小游戏进度从左向右显出光泽。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerCurtainGraphic : MaskableGraphic
{
    struct Print
    {
        public Vector2 start, end;
        public Color color;
        public float bend;
        public bool corner;
        public int points;
    }
    readonly System.Collections.Generic.List<Print> prints = new(48);

    internal void LeaveMark(Vector2 start, Vector2 end, float bend, bool turn, Color ink, int points)
    {
        prints.Add(new Print { start = start, end = end, bend = bend, corner = turn, color = ink, points = points });
        SetVerticesDirty();
    }

    internal bool OnWetPaint(Vector2 position)
    {
        foreach (var p in prints)
        {
            if (p.points == 0) continue;
            Vector2 d = p.end - p.start;
            float t = Mathf.Clamp01(Vector2.Dot(position-p.start,d) / Mathf.Max(.01f,d.sqrMagnitude));
            if ((LacquerNoteGraphic.Point(p.start,p.end,t,p.bend,p.corner)-position).sqrMagnitude < 39f*39f) return true;
        }
        return false;
    }

    void DrawPrints(VertexHelper mesh)
    {
        foreach (var p in prints)
        {
            var baseColor = p.points == 0 ? new Color(.99f,.91f,.68f,.60f) : p.color;
            if (p.points > 0) baseColor.a = p.points * .0037f;
            float width = p.points < 70 ? 18 : 30;
            int sections = p.start == p.end ? 1 : 12;
            Vector2 a = p.start;
            for (int i = 1; i <= sections; i++)
            {
                var b = LacquerNoteGraphic.Point(p.start,p.end,i/(float)sections,p.bend,p.corner);
                if (sections == 1) { a.x -= 24; b.x += 24; }
                Line(mesh,a,b,width,baseColor);
                if (p.points >= 85)
                    Line(mesh,a+Vector2.up*7,b+Vector2.up*7,2.5f,new Color(1,.91f,.7f,.52f));
                a = b;
            }
        }
    }

    float progress;
    float brushFlash;
    Color brushColor = Color.white;

    public void SetProgress(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(progress, value))
            return;

        progress = value;
        SetVerticesDirty();
    }

    public void PlayBrush(Color color)
    {
        brushColor = color;
        brushFlash = 0.38f;
        SetVerticesDirty();
    }

    public void ResetVisual()
    {
        prints.Clear();
        progress = 0f;
        brushFlash = 0f;
        SetVerticesDirty();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    void Update()
    {
        if (brushFlash <= 0f)
            return;

        brushFlash = Mathf.Max(0f, brushFlash - Time.unscaledDeltaTime);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect curtain = GetPixelAdjustedRect();
        if (curtain.width < 8f || curtain.height < 8f)
            return;

        Rect frame = Inset(curtain, -23f);
        Rect thickness = new Rect(frame.x + 5f, frame.y - 15f, frame.width, frame.height + 9f);
        CutPanel(mesh, new Rect(thickness.x + 9f, thickness.y - 7f, thickness.width, thickness.height + 8f), 15f,
            new Color32(73, 48, 30, 37), new Color32(73, 48, 30, 81));
        CutPanel(mesh, thickness, 12f, new Color32(53, 35, 28, 255), new Color32(109, 77, 54, 255));
        CutPanel(mesh, frame, 12f, new Color32(73, 50, 37, 255), new Color32(152, 110, 73, 255));
        CutPanel(mesh, Inset(frame, 3f), 9f, new Color32(67, 46, 35, 255), new Color32(109, 75, 52, 255));
        DrawRail(mesh, frame, curtain);
        CutPanel(mesh, Inset(curtain, -3f), 4f, new Color32(104, 71, 44, 255), new Color32(184, 142, 93, 255));

        Gradient(mesh, curtain, new Color32(197, 171, 131, 255), new Color32(232, 214, 179, 255));
        float coated = curtain.width * progress;
        if (coated > .5f)
        {
            Rect edge = new Rect(curtain.xMin, curtain.yMin, coated, curtain.height);
            Gradient(mesh, edge, new Color32(177, 139, 105, 255), new Color32(214, 180, 148, 255));
            for (int i = 0; i < 8; i++)
            {
                float y = Mathf.Lerp(edge.yMin + 16f, edge.yMax - 16f, (i + .5f) / 8f);
                Line(mesh, new Vector2(edge.xMin, y), new Vector2(edge.xMax, y + 3f),
                    i % 3 == 0 ? 6f : 2.2f, new Color(1f, .91f, .74f, i % 3 == 0 ? .16f : .105f));
            }
        }

        DrawBamboo(mesh, curtain);
        DrawPrints(mesh);

        if (coated > .5f && progress < 1f)
        {
            float x = curtain.xMin + coated;
            Line(mesh, new Vector2(x - 2f, curtain.yMin), new Vector2(x - 2f, curtain.yMax), 4f,
                new Color(.99f, .90f, .74f, .36f));
        }

        if (brushFlash > 0f)
        {
            float strength = brushFlash / .38f;
            Vector2 at = new Vector2(Mathf.Clamp(curtain.xMin + coated, curtain.xMin + 32f, curtain.xMax - 32f), curtain.center.y);
            Color pigment = brushColor;
            pigment.a = strength * .26f;
            Halo(mesh, at, new Vector2(55f + 48f * (1f - strength), 79f), pigment);
        }
    }

    static void DrawRail(VertexHelper mesh, Rect frame, Rect curtain)
    {
        Color gold = new Color32(175, 130, 83, 255);
        Color dark = new Color32(71, 47, 32, 255);
        Color grain = new Color32(196, 147, 99, 92);

        for (int i = 0; i < 5; i++)
        {
            float start = frame.xMin + 33f + i * 29f;
            float end = frame.xMax - 35f - (i % 3) * 104f;
            float height = i * 3.6f;
            Line(mesh, new Vector2(start, frame.yMin + 5f + height), new Vector2(end, frame.yMin + 5f + height), 1f, grain);
            Line(mesh, new Vector2(start + 11f, frame.yMax - 5f - height), new Vector2(end, frame.yMax - 5f - height), 1f, grain);
        }
        for (int i = 0; i < 4; i++)
        {
            float inset = 6f + i * 3.9f;
            float first = frame.yMin + 38f + i * 24f;
            float last = frame.yMax - 38f - (i % 3) * 71f;
            Line(mesh, new Vector2(frame.xMin + inset, first), new Vector2(frame.xMin + inset + .5f, last), 1f, grain);
            Line(mesh, new Vector2(frame.xMax - inset, first), new Vector2(frame.xMax - inset + .5f, last), 1f, grain);
        }
        for (int corner = 0; corner < 4; corner++)
        {
            float x = corner % 2 == 0 ? curtain.xMin - 11f : curtain.xMax + 11f;
            float y = corner < 2 ? curtain.yMin - 11f : curtain.yMax + 11f;
            Diamond(mesh, new Vector2(x, y), 6.5f, 6.5f, dark, gold);
        }
    }

    static void DrawBamboo(VertexHelper mesh, Rect curtain)
    {
        Color shadow = new Color32(112, 78, 47, 53);
        Color high = new Color32(255, 244, 219, 72);
        for (int i = 0; i < 104; i++)
        {
            float x = Mathf.Lerp(curtain.xMin + 1f, curtain.xMax - 1f, (i + .5f) / 104f);
            Line(mesh, new Vector2(x, curtain.yMin), new Vector2(x, curtain.yMax), i % 4 == 0 ? 1.3f : .75f, shadow);
            if (i % 2 == 0)
                Line(mesh, new Vector2(x + 1.7f, curtain.yMin), new Vector2(x + 1.7f, curtain.yMax), .95f, high);
        }
        for (int i = 0; i < 12; i++)
        {
            float y = Mathf.Lerp(curtain.yMin, curtain.yMax, (i + .5f) / 12f);
            Line(mesh, new Vector2(curtain.xMin, y - 1.3f), new Vector2(curtain.xMax, y - 1.3f), 1.3f, shadow);
            Line(mesh, new Vector2(curtain.xMin, y), new Vector2(curtain.xMax, y), 1.1f, high);
        }
    }
}
