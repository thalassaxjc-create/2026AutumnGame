using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;

/// <summary>湿漆点与漆条，按住时随扫线收短未完成的部分。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerNoteGraphic : MaskableGraphic
{
    Color lacquerColor;
    Vector2[] path;
    float approach;
    float strokeProgress;
    bool strokeActive, inWindow, onBeat, late, cleanStart, releaseReady;
    float birth, contact;
    internal float Painted => strokeProgress;
    Color Glint => lacquerColor.g > lacquerColor.r ? JadeReflection : Reflection;

    bool highlighted;
    internal void Highlight(bool value)
    {
        if (highlighted == value) return;
        highlighted = value;
        SetVerticesDirty();
    }

    internal void Configure(Color paint, Vector2[] track)
    {
        birth = Time.unscaledTime;
        highlighted = false;
        lacquerColor = paint;
        strokeActive = inWindow = onBeat = late = cleanStart = releaseReady = false;
        approach = strokeProgress = 0f;
        path = track;
        SetVerticesDirty();
    }

    public void SetApproach(float value, bool hittable, bool perfect = false, bool pastBeat = false)
    {
        value = Mathf.Clamp01(value);
        if (inWindow == hittable && onBeat == perfect && late == pastBeat && Mathf.Abs(approach - value) < 0.002f)
            return;

        inWindow = hittable;
        onBeat = perfect;
        late = pastBeat;
        approach = value;
        SetVerticesDirty();
    }

    internal void BeginStroke(bool perfect)
    {
        cleanStart = perfect;
        SetStrokeProgress(0f);
    }

    public void SetStrokeProgress(float value, bool canLift = false)
    {
        value = Mathf.Clamp01(value);
        if (strokeActive && releaseReady == canLift && Mathf.Abs(strokeProgress - value) < 0.002f)
            return;

        if (!strokeActive) contact = Time.unscaledTime;
        strokeActive = true;
        releaseReady = canLift;
        strokeProgress = value;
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
        if (path == null)
        {
            Vector2 center = rectTransform.rect.center;
            DrawApproach(vh, center, Mathf.Lerp(83f, 43f, approach * approach));
            DrawPigment(vh, center, 37f);
        }
        else DrawStroke(vh);
        if (highlighted && !onBeat)
        {
            Vector2 point = path == null ? rectTransform.rect.center :
                path[Mathf.RoundToInt(strokeProgress * (path.Length - 1))];
            Ring(vh, point, 72f, 2f, new Color32(255, 252, 222, 160));
        }
    }

    static readonly Color JadeReflection = new Color32(210, 255, 224, 255);
    static readonly Color Reflection = new Color32(255, 238, 199, 255);
    static readonly Color Cream = new Color32(255, 244, 209, 255);

    void DrawStroke(VertexHelper mesh)
    {
        float step = strokeProgress * (path.Length - 1);
        int current = Mathf.Min((int)step, path.Length - 2);
        Vector2 head = Vector2.Lerp(path[current], path[current + 1], step - current);
        DrawRibbon(mesh, current, step, head);
        DrawPigment(mesh, path[^1], 19f);
        Ring(mesh, path[^1], 22f, 2.3f, Cream);

        if (strokeActive)
        {
            float settle = releaseReady ? 1f : Mathf.SmoothStep(0f, .72f, (strokeProgress - .6f) / .4f);
            var glint = Color.Lerp(Cream, Color.white, settle);
            glint.a = .41f + .59f * settle;
            Halo(mesh, path[^1], Vector2.one * (28f + 38f*settle), new Color(1f,.78f,.3f,.6f*settle));
            if (releaseReady)
            {
                Ring(mesh, path[^1], 39f, 10f, new Color32(81, 38, 12, 255));
                Ring(mesh, path[^1], 39f, 7f, new Color32(255, 211, 64, 255));
                Ring(mesh, path[^1], 41f, 2f, Color.white);
            }
            else Ring(mesh, path[^1], 49f - 14f * settle, 2f + settle, glint);
            Halo(mesh, head, Vector2.one * 45f, new Color(1f, .84f, .51f, .72f));
        }
        DrawPigment(mesh, head, strokeActive ? 27f : 35f);
        if (strokeActive)
        {
            float pressure = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - contact) / .075f);
            Vector2 forward = (path[current + 1] - path[current]).normalized;
            LacquerBrushGraphic.DrawTuft(mesh, head, forward, lacquerColor, pressure);
            float hitAge = (Time.unscaledTime - contact) / .18f;
            Ring(mesh, head, 32f, 3.5f, cleanStart ? new Color32(255, 211, 81, 255) : Cream);
            if (hitAge < 1f)
            {
                var edge = cleanStart ? new Color(1, .84f, .31f) : Cream;
                edge.a = 1f - hitAge * hitAge;
                float impact = HandbookInk.ReduceMotion ? .35f : hitAge * (2 - hitAge);
                Ring(mesh, path[0], 38 + impact * (cleanStart ? 35 : 18), cleanStart ? 7 : 3, edge);
            }
        }
        else DrawApproach(mesh, head, Mathf.Lerp(82f, 42f, approach * approach));
    }

    void DrawRibbon(VertexHelper mesh, int current, float step, Vector2 head)
    {
        // Keep the moving highlight continuous as the painted end recedes.
        float phase = 2.5f * Time.unscaledTime + path[0].x * .013f;
        Vector2 tangent = (path[current + 1] - path[current]).normalized;
        Color edge = Color.Lerp(lacquerColor, new Color32(39, 21, 16, 255), .73f);
        int first = mesh.currentVertCount;
        AddSection(head, tangent, step);
        int stride = mesh.currentVertCount - first;
        for (int i = current + 1; i < path.Length - 1; i++)
        {
            Vector2 next = (path[i + 1] - path[i]).normalized;
            if (Vector2.Dot(tangent, next) < .85f)
            {
                // Sweep the outside of a scanner reversal instead of stretching the rim into a spike.
                float turn = Vector2.SignedAngle(tangent, next) * Mathf.Deg2Rad;
                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                for (int j = 0; j <= 6; j++)
                {
                    float angle = turn * (j / 6f);
                    AddSection(path[i], tangent * Mathf.Cos(angle) + normal * Mathf.Sin(angle), i);
                }
            }
            else AddSection(path[i], (tangent + next).normalized, i);
            tangent = next;
        }
        AddSection(path[^1], tangent, path.Length - 1);

        // Paint from the rim inwards. Where a fold overlaps itself the wet centers merge.
        // Each section stores its center, then the two sides ordered from center to edge.
        int bands = stride / 2;
        for (int band = bands; band > 0; band--)
        {
            for (int row = first; row + stride < mesh.currentVertCount; row += stride)
            {
                int left = row + band, right = left + bands;
                Join(left, left - 1);
                Join(band == 1 ? row : right - 1, right);
            }
        }

        void Join(int left, int right)
        {
            mesh.AddTriangle(left, right, right + stride);
            mesh.AddTriangle(left, right + stride, left + stride);
        }

        void AddSection(Vector2 point, Vector2 direction, float sample)
        {
            Vector2 normal = new Vector2(-direction.y, direction.x);
            normal *= 1f + .041f * Mathf.Sin(sample * .53f + path[0].x);
            float shine = .54f + .46f * Mathf.Cos(sample * .44f - phase);
            mesh.AddVert(point, lacquerColor, Vector2.zero);
            DrawBevel(mesh, point, -normal, shine, edge);
            DrawBevel(mesh, point, normal, shine, edge);
        }
    }

    void DrawBevel(VertexHelper mesh, Vector2 point, Vector2 side, float shine, Color edge)
    {
        float lit = Mathf.Clamp01(.5f + .5f * (side.y * .8f - side.x * .6f));
        Color body = Color.Lerp(edge, lacquerColor, .48f + .52f * lit);
        Color glow = Color.Lerp(body, Glint, lit * (.09f + .13f * shine));
        float ridge = 12f - 2.4f * shine;
        Vertex(5.2f, body);
        Vertex(ridge - .6f - 1.5f * shine, glow);
        Vertex(ridge, Color.Lerp(glow, Glint, (.14f + .64f * lit) * shine));
        Vertex(ridge + .6f + 1.6f * shine, glow);
        Vertex(15.6f, body);
        Vertex(17.9f, Color.Lerp(body, Reflection, .11f + .14f * lit));
        Vertex(19f, edge);
        Vertex(21f, edge);
        Vertex(21.5f, new Color(.21f, .1f, .065f, .38f - .32f * lit));
        Vertex(27f - 5f * lit, new Color(.21f, .1f, .065f, 0f));

        void Vertex(float distance, Color pigment) =>
            mesh.AddVert(point + side * distance, pigment, Vector2.zero);
    }

    void DrawApproach(VertexHelper mesh, Vector2 center, float radius)
    {
        // The outer ring distinguishes the real beat from a nearby return pass.
        // The four small strokes appear on the beat. The settled copper rim still accepts a late key.
        if (onBeat)
        {
            var gold = new Color32(255, 204, 56, 255);
            Ring(mesh, center, radius, 15f, new Color32(255, 195, 62, 95));
            Ring(mesh, center, radius, 10f, new Color32(71, 38, 17, 250));
            Ring(mesh, center, radius, 7f, gold);
            Ring(mesh, center, radius - 2f, 2f, Color.white);
            for (int i = 0; i < 4; i++)
            {
                Vector2 side = i == 0 ? Vector2.up : i == 1 ? Vector2.down : i == 2 ? Vector2.right : Vector2.left;
                Line(mesh, center + side * (radius + 6), center + side * (radius + 16), 5, new Color32(76, 42, 20, 252));
                Line(mesh, center + side * (radius + 5), center + side * (radius + 15), 3, gold);
            }
            return;
        }
        float strength = inWindow ? 1f : Mathf.Lerp(.38f, .88f, approach);
        Ring(mesh, center, radius, inWindow ? 7 : 5, new Color(.21f, .11f, .06f, strength));
        Ring(mesh, center, radius, inWindow ? 4 : 2, late ? new Color(1f, .59f, .25f) : new Color(1f, .98f, .91f, strength));
    }

    void DrawPigment(VertexHelper mesh, Vector2 center, float radius)
    {
        float arrival = Mathf.Clamp01((Time.unscaledTime - birth) / .145f);
        float rise = 1f - arrival;
        radius *= 1f - .43f * rise * rise + .09f * Mathf.Sin(arrival * Mathf.PI);
        float drift = .115f * Mathf.Sin(Time.unscaledTime * 1.94f + rectTransform.anchoredPosition.x * .01f);
        Color ink = Color.Lerp(lacquerColor, new Color32(40, 21, 17, 255), .74f);
        Color deep = Color.Lerp(ink, lacquerColor, .53f);
        Color light = Color.Lerp(lacquerColor, Glint, .19f);
        Color bounce = lacquerColor.g > lacquerColor.r
            ? new Color(.49f, 1f, .75f, .24f) : new Color(1f, .64f, .20f, .25f);
        Disc(mesh, center + new Vector2(2.5f, -3.5f), Vector2.one * (radius + 4f),
            new Color32(64, 31, 16, 86), new Color32(64, 31, 16, 24));
        Disc(mesh, center, Vector2.one * (radius + 2.5f), ink, Color.Lerp(ink, light, .32f));
        Disc(mesh, center, Vector2.one * radius, deep, light);
        Disc(mesh, center + Vector2.up * (.025f * radius), Vector2.one * (.92f * radius),
            lacquerColor, Color.Lerp(deep, lacquerColor, .4f));
        Halo(mesh, center + new Vector2(.16f, -.46f) * radius,
            new Vector2(.75f, .45f) * radius, bounce);
        Halo(mesh, center + new Vector2(-.27f - drift, .44f) * radius,
            new Vector2(.60f, .4f) * radius, new Color(1f, .91f, .73f, .48f));
        // A tapered window reflection on the upper left of the wet lacquer.
        int start = mesh.currentVertCount;
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f, angle = 1.62f + drift + t * 1.02f;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            float width = .073f * Mathf.Sin(t * Mathf.PI);
            Color tint = Glint;
            tint.a = .50f + width * 5f;
            mesh.AddVert(center + radial * (.71f + width), tint, Vector2.zero);
            mesh.AddVert(center + radial * (.71f - width), tint, Vector2.zero);
            if (i == 0) continue;
            int v = start + i * 2;
            mesh.AddTriangle(v - 2, v - 1, v);
            mesh.AddTriangle(v - 1, v + 1, v);
        }
        Disc(mesh, center + new Vector2(-.67f, .21f - drift * .65f) * radius, Vector2.one * (.055f * radius), light, Cream);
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
