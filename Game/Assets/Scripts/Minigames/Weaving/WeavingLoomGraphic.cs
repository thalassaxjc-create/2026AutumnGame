using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;

/// <summary>
/// 用 UI 网格绘制编帘工作台和帘面。
/// 绘制木架、帘面、吊线与木梭，并随编织进度和按键产生微小运动。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WeavingLoomGraphic : MaskableGraphic
{
    float progress;
    float swingRemaining;
    int swingDirection;
    float knotPulse;
    bool automaticShuttles;

    internal void ShowAutomaticShuttles(bool upgraded)
    {
        automaticShuttles = upgraded;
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

    public void PlayShuttle(int direction)
    {
        swingDirection = direction >= 0 ? 1 : -1;
        swingRemaining = 0.32f;
        SetVerticesDirty();
    }

    public void PlayKnot()
    {
        knotPulse = 0.42f;
        swingRemaining = 0.36f;
        SetVerticesDirty();
    }

    public void ResetVisual()
    {
        progress = 0f;
        swingRemaining = 0f;
        knotPulse = 0f;
        SetVerticesDirty();
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    void Update()
    {
        bool dirty = false;
        if (swingRemaining > 0f)
        {
            swingRemaining = Mathf.Max(0f, swingRemaining - Time.unscaledDeltaTime);
            dirty = true;
        }

        if (knotPulse > 0f)
        {
            knotPulse = Mathf.Max(0f, knotPulse - Time.unscaledDeltaTime);
            dirty = true;
        }

        if (dirty)
            SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float left = rect.xMin + 60f;
        float right = rect.xMax - 57f;
        float bottom = rect.yMin + 158f;
        float top = rect.yMax - 86f;
        float width = right - left;
        float height = top - bottom;

        Color gold = new Color32(194, 147, 80, 255);
        Color brass = new Color32(119, 83, 44, 255);
        Color rope = new Color32(187, 161, 122, 178);
        Color shadow = new Color32(5, 5, 5, 144);
        Halo(mesh, new Vector2(0f, rect.yMin + 51f), new Vector2(width * .57f, 95f), new Color(0f, 0f, 0f, .68f));
        Halo(mesh, new Vector2(left + 260f, top + 20f), new Vector2(570f, 367f), new Color(.61f, .37f, .16f, .13f));

        Rect recess = new Rect(left - 17f, bottom - 27f, width + 34f, height + 53f);
        CutPanel(mesh, new Rect(recess.x + 13f, recess.y - 20f, recess.width + 9f, recess.height + 11f), 20f,
            new Color32(7, 7, 6, 151), shadow);
        CutPanel(mesh, recess, 16f, new Color32(32, 22, 16, 255), new Color32(64, 43, 29, 255));

        Rect sheet = new Rect(left + 44f, bottom + 22f, width - 88f, height - 40f);
        DrawCurtain(mesh, sheet);

        Rect leftPost = new Rect(left - 40f, bottom - 111f, 52f, height + 169f);
        Rect rightPost = new Rect(right - 12f, bottom - 111f, 52f, height + 169f);
        DrawTimber(mesh, leftPost, false, 8);
        DrawTimber(mesh, rightPost, false, 8);

        Rect upper = new Rect(left - 49f, top - 13f, width + 98f, 48f);
        Rect lower = new Rect(left - 44f, bottom - 23f, width + 88f, 43f);
        DrawTimber(mesh, upper, true, 11);
        DrawTimber(mesh, lower, true, 9);

        float leftPeg = left - 15f;
        float rightPeg = right + 15f;
        DrawJoint(mesh, new Vector2(leftPeg, top + 10f), brass, gold);
        DrawJoint(mesh, new Vector2(rightPeg, top + 10f), brass, gold);
        DrawJoint(mesh, new Vector2(leftPeg, bottom - 1f), brass, gold);
        DrawJoint(mesh, new Vector2(rightPeg, bottom - 1f), brass, gold);

        // The warp wraps around the upper beam. The lower row carries the shuttles.
        for (int i = 0; i < 34; i++)
        {
            float x = Mathf.Lerp(sheet.xMin + 3f, sheet.xMax - 3f, (i + .5f) / 34f);
            Line(mesh, new Vector2(x - 1f, sheet.yMax), new Vector2(x + 4f, top + 18f), 1.3f, rope);
            Line(mesh, new Vector2(x + 1f, top + 18f), new Vector2(x + 7f, top + 18f), 1.4f, rope);
        }

        float sway = swingRemaining > 0f ? Mathf.Sin((1f - swingRemaining / .36f) * Mathf.PI) : 0f;
        for (int i = 0; i < 18; i++)
        {
            float x = Mathf.Lerp(sheet.xMin + 4f, sheet.xMax - 4f, (i + .5f) / 18f);
            float dx = sway * swingDirection * (i % 2 == 0 ? 1f : -1f) * 10f;
            float y = bottom - 99f - (i % 3) * 5f;
            Line(mesh, new Vector2(x, sheet.yMin), new Vector2(x + dx, y + 22f), 1.35f, rope);
            DrawShuttle(mesh, new Vector2(x + dx, y), gold, rope);
        }

        if (knotPulse > 0f)
        {
            float alpha = knotPulse / .42f;
            Halo(mesh, sheet.center, new Vector2(54f, 47f), new Color(1f, .78f, .37f, alpha * .20f));
            float size = Mathf.Lerp(7f, 16f, alpha);
            Color white = new Color(1f, .98f, .91f, alpha);
            Diamond(mesh, sheet.center, size, size * .9f, white, white);
        }
    }

    void DrawCurtain(VertexHelper mesh, Rect sheet)
    {
        Gradient(mesh, Inset(sheet, -3f), new Color32(137, 99, 53, 255), new Color32(182, 141, 79, 255));
        Gradient(mesh, sheet, new Color32(27, 22, 17, 255), new Color32(52, 40, 27, 255));

        float finishedX = sheet.xMin + sheet.width * progress;
        if (finishedX > sheet.xMin)
        {
            Rect woven = Rect.MinMaxRect(sheet.xMin, sheet.yMin, finishedX, sheet.yMax);
            Gradient(mesh, woven, new Color32(145, 115, 68, 255), new Color32(211, 182, 118, 255));
        }

        int placed = Mathf.RoundToInt(progress * 100f);
        for (int i = 0; i < 100; i++)
        {
            float x = Mathf.Lerp(sheet.xMin + 1f, sheet.xMax - 1f, (i + .5f) / 100f);
            Color fiber = i < placed
                ? Color.Lerp(new Color32(156, 122, 73, 255), new Color32(242, 215, 152, 255), (i % 7) / 6f)
                : new Color32(197, 163, 106, 37);
            Line(mesh, new Vector2(x, sheet.yMin), new Vector2(x, sheet.yMax), i < placed ? 2.7f : .8f, fiber);
        }

        for (int i = 0; i < 11; i++)
        {
            float y = Mathf.Lerp(sheet.yMin + 13f, sheet.yMax - 13f, i / 10f);
            Line(mesh, new Vector2(sheet.xMin, y - 1.5f), new Vector2(sheet.xMax, y - 1.5f), 2.4f,
                new Color32(16, 13, 9, 96));
            Line(mesh, new Vector2(sheet.xMin, y), new Vector2(sheet.xMax, y), 1.3f,
                new Color32(219, 197, 155, 175));
        }

        if (progress < 1f)
        {
            Line(mesh, new Vector2(finishedX, sheet.yMin), new Vector2(finishedX, sheet.yMax), 7f,
                new Color32(247, 209, 140, 48));
            Line(mesh, new Vector2(finishedX, sheet.yMin), new Vector2(finishedX, sheet.yMax), 2f,
                new Color32(255, 229, 171, 225));
        }
    }

    static void DrawTimber(VertexHelper mesh, Rect beam, bool horizontal, int grainCount)
    {
        CutPanel(mesh, beam, 7f, new Color32(40, 27, 22, 255), new Color32(175, 127, 73, 255));
        Rect face = Inset(beam, 3f);
        CutPanel(mesh, face, 5f, new Color32(57, 38, 28, 255), new Color32(122, 84, 48, 255));
        Gradient(mesh, new Rect(face.xMin + 3f, face.yMin + 2f, face.width - 6f, 5f),
            new Color32(41, 27, 19, 225), new Color32(55, 36, 24, 90));

        for (int i = 0; i < grainCount; i++)
        {
            float spacing = (i + 1f) / (grainCount + 1f);
            float length = (i * 13 % 11) * .035f;
            float start = .015f + (i * 7 % 8) * .025f;
            float end = .965f - length;
            float bend = i % 2 == 0 ? 1.15f : -1.4f;
            Color grain = i % 3 == 0 ? new Color32(226, 170, 106, 53) : new Color32(37, 23, 16, 81);
            Vector2 a;
            Vector2 middle;
            Vector2 b;
            if (horizontal)
            {
                float y = Mathf.Lerp(face.yMin + 5f, face.yMax - 4f, spacing);
                a = new Vector2(face.xMin + face.width * start, y);
                b = new Vector2(face.xMin + face.width * end, y + bend);
                middle = new Vector2(Mathf.Lerp(a.x, b.x, .63f), y - bend);
            }
            else
            {
                float x = Mathf.Lerp(face.xMin + 3f, face.xMax - 3f, spacing);
                a = new Vector2(x, face.yMin + face.height * start);
                b = new Vector2(x + bend, face.yMin + face.height * end);
                middle = new Vector2(x - bend, Mathf.Lerp(a.y, b.y, .63f));
            }
            Line(mesh, a, middle, .9f, grain);
            Line(mesh, middle, b, .9f, grain);
        }
    }

    static void DrawJoint(VertexHelper mesh, Vector2 position, Color brass, Color gold)
    {
        Diamond(mesh, position, 13f, 13f, new Color32(39, 28, 21, 255), brass);
        Diamond(mesh, position, 8f, 8f, brass, gold);
        Line(mesh, position + new Vector2(-3f, -1f), position + new Vector2(3f, 1f), 1.4f,
            new Color32(83, 53, 28, 255));
    }

    void DrawShuttle(VertexHelper mesh, Vector2 position, Color gold, Color rope)
    {
        Color shadow = new Color32(0, 0, 0, 87);
        Diamond(mesh, position + new Vector2(3f, -4f), 16f, 29f, shadow, shadow);
        Color low = automaticShuttles ? new Color32(41, 64, 55, 255) : new Color32(71, 44, 30, 255);
        Color high = automaticShuttles ? new Color32(137, 176, 141, 255) : new Color32(169, 113, 66, 255);
        Diamond(mesh, position, 15f, 27f, low, high);
        Diamond(mesh, position, 9f, 21f, low, Color.Lerp(low, high, .62f));
        Line(mesh, position + new Vector2(-2f, -16f), position + new Vector2(-2f, 17f), 1.3f, high);
        for (int i = 0; i < 3; i++)
        {
            float y = position.y + 3f + i * 2.7f;
            Line(mesh, new Vector2(position.x - 9f, y), new Vector2(position.x + 9f, y + 1f), 1.25f,
                automaticShuttles ? gold : rope);
        }
    }
}
