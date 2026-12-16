using UnityEngine;
using UnityEngine.UI;

/// <summary>Two hinged paper figures for the market stage. Coordinates are in the same
/// 128 x 128 drawing space regardless of aspect ratio. No per-frame texture uploads.</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class NorthStreetActorGraphic : MaskableGraphic
{
    static readonly Color32 Ink = new(53, 39, 38, 255), Skin = new(255, 205, 154, 255),
        Shade = new(217, 139, 100, 255), Red = new(174, 58, 38, 255),
        Gold = new(255, 208, 92, 255), Mint = new(120, 223, 193, 255),
        Jade = new(40, 143, 133, 255), Blue = new(63, 83, 101, 255),
        Cream = new(255, 240, 209, 255);
    bool student, blink;
    float scale, reach, stride, bob;
    VertexHelper draw;

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
        raycastTarget = false;
    }

    internal void Pose(bool isPlayer, float arm, float pace, bool reaction)
    {
        student = isPlayer;
        blink = reaction;
        reach = Mathf.Clamp01(arm);
        stride = pace;
        bob = Mathf.Abs(pace) * 3 + (reaction ? -2 : 0);
        SetVerticesDirty();
    }

    Vector2 P(float x, float y) => new(x * scale, y * scale);

    void Oval(float x, float y, float rx, float ry, Color32 fill, float angle = 0, bool outline = false)
    {
        if (outline) Oval(x, y, rx + 1.35f, ry + 1.35f, Ink, angle);
        float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
        int first = draw.currentVertCount;
        draw.AddVert(P(x, y), fill, Vector2.zero);
        int sides = rx + ry > 22 ? 28 : 14;
        for (int i = 0; i <= sides; i++)
        {
            float t = i * (Mathf.PI * 2 / sides);
            float dx = rx * Mathf.Sin(t), dy = ry * Mathf.Cos(t);
            draw.AddVert(P(x + ca * dx - sa * dy, y + ca * dy + sa * dx), fill, Vector2.zero);
            if (i != 0) draw.AddTriangle(first, first + i, first + i + 1);
        }
    }

    void Line(float x, float y, float u, float v, float width, Color32 color) =>
        WeavingUiMesh.Line(draw, P(x, y), P(u, v), width * scale, color);

    void Stroke(float x, float y, float u, float v, float width, Color32 fill)
    {
        Line(x, y, u, v, width + 2.5f, Ink);
        Line(x, y, u, v, width, fill);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        draw = vh;
        Rect box = rectTransform.rect;
        scale = Mathf.Min(box.width, box.height) / 124;
        var shirt = student ? Blue : Red;
        Oval(0, -53, 32, 5, new Color32(70, 46, 20, 65));
        for (int side = -1; side <= 1; side += 2)
        {
            float lift = Mathf.Max(0, stride * side) * 6;
            float x = side * (14 + stride * 6);
            Stroke(8 * side, -26 + bob, x, -48 + lift, 10, student ? Skin : Blue);
            Stroke(8 * side, -24 + bob, x * .84f, -37 + lift, 13, Blue);
            Oval(x + 1.5f, -49 + lift, 9, 4, student ? Red : Ink, 0, true);
            Line(x - 3, -46 + lift, x + 4, -46 + lift, 2, Gold);
        }
        // Rear sleeve, waistcoat and front sleeve.
        Stroke(11, -12 + bob, 19, -20 + bob, 10, Cream);
        Oval(19, -20 + bob, 6, 6, Shade, 0, true);
        Oval(-1, -16 + bob, 16, 19, shirt, 0, true);
        Line(-14, -26 + bob, 14, -26 + bob, 4, Ink);
        Line(-7, -4 + bob, 4, -17 + bob, 3, Cream);
        Line(9, -4 + bob, 3, -17 + bob, 3, Cream);
        Oval(4, -17 + bob, 2.5f, 2.5f, Gold);
        if (student) Oval(11, -22 + bob, 4, 3, Gold);
        Head(21 + bob);
        float fx = 13 + reach * 47, fy = -10 + bob + reach * 9;
        Stroke(-10, -13 + bob, fx, fy, 10, student ? Cream : Red);
        Oval(-10, -13 + bob, 6, 6, student ? Cream : Red, 0, true);
        Stroke(fx - 7, fy, fx + 1, fy, 11, shirt);
        Oval(fx + 4, fy, 8, 7, Skin, 0, true);
        Oval(fx + 1, fy + 3, 4, 3, Skin, .3f);
        Line(fx + 1, fy - 3, fx + 6, fy - 2, 1.4f, Shade);
        draw = null;
    }

    void Head(float y)
    {
        if (student)
        {
            for (int d = -1; d <= 1; d += 2)
            {
                float x = d * 37;
                float tilt = d * (.35f + bob * .06f);
                Oval(x, y + 7, 14, 17, Jade, tilt, true);
                Oval(x + 3 * d, y + 3, 16, 8, Mint, tilt, true);
                Oval(x + 3 * d, y + 13, 15, 9, Mint, tilt + d * .58f, true);
                Oval(x, y + 10, 11, 9, Mint);
                Oval(d * 27, y + 9, 6, 6, Red, 0, true);
            }
        }
        else
        {
            Oval(-8, y + 24, 13, 10, Ink);
            Oval(-12, y + 28, 6, 2, new Color32(104, 78, 62, 255), .35f);
            Stroke(-24, y + 15, -43, y + 22, 6, Red);
            Stroke(-24, y + 13, -39, y + 4, 5, Red);
        }
        Oval(1, y + 5, 28, 24, student ? Jade : Ink, 0, true);
        Oval(-24, y - 5, 6, 7, Shade, 0, true);
        Oval(4, y - 3, 25, 21, Skin, 0, true);
        if (student)
        {
            Oval(-9, y + 16, 20, 10, Mint, .55f, true);
            Oval(17, y + 16, 15, 9, Mint, -.62f, true);
            Oval(-10, y + 21, 10, 2.4f, Cream, .44f);
            Oval(18, y + 19, 6, 2, Cream, -.6f);
        }
        else
        {
            Line(-28, y + 13, 29, y + 13, 13, Ink);
            Line(-28, y + 13, 29, y + 13, 10, Red);
            Oval(9, y + 13, 3, 3, Gold);
        }
        for (int d = -1; d <= 1; d += 2)
        {
            float x = 9 + d * 10;
            Oval(x + d * 3, y - 11, 4.5f, 2.7f, new Color32(231, 133, 107, 220));
            Line(x - 5, y + 4 - d * 2, x + 5, y + 4 + d * 2, 2.3f, Ink);
            if (blink)
            {
                Line(x + d * 4, y, x - d * 2, y - 4, 2, Ink);
                Line(x - d * 2, y - 4, x + d * 4, y - 7, 2, Ink);
            }
            else
            {
                Oval(x, y - 4, 3.3f, 5.3f, Ink);
                Oval(x + 1, y - 2, 1.1f, 1.5f, Cream);
            }
        }
        if (blink) Oval(9, y - 14, 4, 3, Ink);
        else Line(6, y - 14, 13, y - 14, 1.6f, Ink);
    }
}
