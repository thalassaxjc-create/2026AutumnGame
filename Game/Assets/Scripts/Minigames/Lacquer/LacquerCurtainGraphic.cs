using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>
/// 刷漆工作台的木框、竹帘和随刷漆推进的漆面。
/// 竹色逐渐加深，笔触保留在实际落漆的位置。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerCurtainGraphic : MaskableGraphic
{
    readonly System.Collections.Generic.List<LacquerImprint> prints = new(192);
    float progress;

    internal int LeaveMark(LacquerImprint mark)
    {
        prints.Add(mark);
        SetVerticesDirty();
        return prints.Count - 1;
    }

    internal void Cover(int index, LacquerImprint mark)
    {
        prints[index] = mark;
        SetVerticesDirty();
    }

    public void SetProgress(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(progress, value))
            return;

        progress = value;
        SetVerticesDirty();
    }

    public void ResetVisual()
    {
        prints.Clear();
        progress = 0f;
        SetVerticesDirty();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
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

        Color baseTone = Color.Lerp(new Color32(197, 171, 131, 255), new Color32(148, 89, 43, 255), progress);
        Color sun = Color.Lerp(new Color32(232, 214, 179, 255), new Color32(219, 165, 94, 255), progress);
        Gradient(mesh, curtain, baseTone, sun);

        // A thin wash over the whole mat. The reflection breaks at the bamboo seams.
        float strip = curtain.width / 104f;
        for (int i = 0; i < 104; i++)
        {
            float x = curtain.xMin + strip * (i + .015f);
            float grain = Mathf.Sin(i * 5.13f) * .5f + .5f;
            Gradient(mesh, new Rect(x, curtain.yMin, strip * .86f, curtain.height),
                new Color(.27f, .13f, .06f, .084f * grain), new Color(1f, .93f, .74f, .085f * (1f - grain)));
            float y = curtain.center.y + 46f + (x - curtain.center.x) * .21f;
            float tint = (.024f + .12f * progress) * (.6f + .4f * grain);
            Gradient(mesh, new Rect(x, y - 174f, strip * .97f, 174f), new Color(1f, .90f, .67f, 0f), new Color(1f, .90f, .67f, tint));
            Gradient(mesh, new Rect(x, y, strip * .97f, 86f), new Color(1f, .90f, .67f, tint), new Color(1f, .90f, .67f, 0f));
        }

        // Newest marks have priority on unusually long charts. Each dry path has at most 24 sections.
        for (int i = prints.Count - 1; i >= 0 && mesh.currentVertCount < 60000; i--)
            prints[i].Paint(mesh);
        DrawBamboo(mesh, curtain);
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
