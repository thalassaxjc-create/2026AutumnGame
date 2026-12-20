using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

/// <summary>剑门、钢片、钳子与张力条共用 UI 网格，不生成贴图或独立材质。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class BambooFinishingGraphic : MaskableGraphic
{
    public BambooCraftProgress Progress { get; set; }
    static readonly Color Steel = new Color(0.68f, 0.74f, 0.72f);
    static readonly Color SteelDark = new Color(0.23f, 0.3f, 0.29f);
    static readonly Color Bamboo = new Color(0.96f, 0.83f, 0.48f);
    static readonly Color Red = new Color(0.83f, 0.22f, 0.14f);
    static readonly Color Green = new Color(0.37f, 0.55f, 0.38f);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Progress == null) return;
        if (Progress.IsGateStage) DrawGate(vh, rectTransform.rect);
        else DrawPulling(vh, rectTransform.rect);
    }

    static readonly Color Ink = new Color32(38, 49, 43, 255);
    static readonly Color Gold = new Color32(243, 188, 76, 255);
    static readonly Color Paper = new Color32(255, 244, 199, 255);
    static readonly Color Bronze = new Color32(137, 90, 43, 255);

    internal bool Guided;

    void DrawGate(VertexHelper vh, Rect r)
    {
        // Ink hills and flecks move at different rates behind the blade rack.
        Gradient(vh, r, new Color32(116, 150, 117, 255), new Color32(251, 235, 192, 255));
        Ring(vh, Point(r, .77f, .72f), 36, 0, new Color(1, .94f, .71f, .68f));
        for (int layer = 0; layer < 3; layer++)
        {
            float offset = Progress.GateTravel * (.45f + layer * .4f);
            float last = Horizon(0, offset, layer);
            Color ridge = layer == 0 ? new Color(.26f,.42f,.38f,.18f)
                : layer == 1 ? new Color(.19f,.38f,.33f,.26f) : new Color(.15f,.33f,.29f,.44f);
            for (int j = 1; j <= 64; j++)
            {
                float x = j / 64f, y = Horizon(x, offset, layer);
                Vector2 p = Point(r, x - 1f / 64, 0), q = Point(r, x, 0);
                Vector2 a = p + Vector2.up * (last * r.height), b = q + Vector2.up * (y * r.height);
                Triangle(vh, p, a, b, ridge);
                Triangle(vh, b, q, p, ridge);
                last = y;
            }
        }
        for (int i = 0; i < 42; i++)
        {
            float t = Mathf.Repeat(i * .618f - Progress.GateTravel * (.13f + (i % 4) * .07f), 1);
            var from = Point(r, t, .04f + ((i * 31) % 41) * .022f);
            Line(vh, from, from + new Vector2(4 + i % 7 * 3, .7f), 1.3f, new Color(1,.95f,.75f,.4f));
        }

        for (int i = 0; i < Progress.GatePassCount; i++)
        {
            float x = Progress.OpeningX(i);
            if (x < -.035f || x > 1.035f) continue;
            float y = Progress.OpeningHeight(i);
            float h = Progress.OpeningRadius(i);
            bool target = i == Progress.GatesCompleted;
            bool last = i == Progress.GatesCompleted - 1 && Progress.HitAge < .36f;
            Color edge = last ? (Progress.GateDamaged ? Red : Gold) : target ? Paper : Steel;
            Vector2 center = Point(r, x, y);
            if (target)
            {
                Quad(vh, Area(r, x-.023f, y-h, .046f, 2*h), new Color(1, .94f, .63f, .27f));
                for (float d = 20; d < (x - BambooCraftProgress.TipX) * r.width - 12; d += 19)
                {
                    Vector2 tick = center - Vector2.right * d;
                    Line(vh, tick, tick - Vector2.right * 8, 2, new Color(.12f,.25f,.2f,.54f));
                }
                if (Guided && i == 0) Diamond(vh, center, 15, new Color32(255, 225, 122, 255));
                Diamond(vh, center, 8, Ink);
                Diamond(vh, center, 5.5f, Paper);
                Diamond(vh, center, 3, Gold);
            }
            Blade(vh, Point(r, x, y-h), r.yMin, -1, edge, target);
            Blade(vh, Point(r, x, y+h), r.yMax, 1, edge, target);
        }

        Vector2 tip = Point(r, BambooCraftProgress.TipX, Progress.PieceY);
        DrawSliver(vh, tip, r);
        if (Guided && Progress.GatesCompleted == 0)
        {
            var gold = new Color32(255, 225, 122, 255);
            LacquerPaintMesh.Ring(vh, tip, 17, 3, gold);
            var goal = Point(r, Progress.OpeningX(0), Progress.GateHeight);
            LacquerPaintMesh.Ring(vh, goal, 21, 3, gold);
            if (Progress.NeedsGuideLift)
            {
                Vector2 top = tip + Vector2.up * 52;
                Line(vh, tip + Vector2.up * 21, top, 4, gold);
                Line(vh, top, top + new Vector2(-10,-10), 4, gold);
                Line(vh, top, top + new Vector2(10,-10), 4, gold);
            }
        }
        if (Progress.HitAge < .4f) Burst(vh, r);
        Quad(vh, new Rect(r.xMin, r.yMin, r.width, 3), Ink);
        Quad(vh, new Rect(r.xMin, r.yMax - 3, r.width, 3), Ink);
    }

    static float Horizon(float x, float offset, int layer)
    {
        float t = x * 17 + offset + layer * 3;
        return .50f - .175f * layer + (.125f - layer * .041f) *
            (Mathf.Sin(t) + .43f * Mathf.Sin(2.7f * t) + .18f * Mathf.Sin(5.3f * t));
    }

    static void Blade(VertexHelper vh, Vector2 lip, float rail, int sign, Color edge, bool active)
    {
        float x = lip.x, y = lip.y;
        float h = Mathf.Abs(rail - y);
        Color metal = active ? new Color32(109, 149, 132, 255) : new Color32(103, 125, 110, 255);
        Rect Strip(float x0, float w, float start, float length) =>
            new Rect(x + x0, y + sign * start - (sign < 0 ? length : 0), w, length);
        Quad(vh, Strip(-18, 36, 0, h), Ink);
        Quad(vh, Strip(-15, 30, 3, h-3), SteelDark);
        Quad(vh, Strip(-12, 18, 3, h-3), metal);
        Quad(vh, Strip(-12, 2, 3, h-3), new Color(.9f, .96f, .8f, .48f));
        Quad(vh, Strip(10, 2, 4, h-4), new Color(.71f, .79f,.66f,.32f));
        if (h > 44)
        {
            Quad(vh, Strip(-20, 40, 21, 13), Ink);
            Quad(vh, Strip(-19, 38, 23, 9), Bronze);
            Quad(vh, Strip(-19, 38, 24, 2), Bamboo);
            Diamond(vh, lip + Vector2.up * (sign * 28), 3, Gold);
        }
        if (h > 84)
        {
            Vector2 rivet = new Vector2(x, rail - 18 * sign);
            Ring(vh, rivet, 6, 0, Ink);
            Ring(vh, rivet, 4, 0, Bamboo);
        }
        Quad(vh, Strip(-22, 44, 0, 12), Ink);
        Quad(vh, Strip(-20, 40, 2, 8), Steel);
        Triangle(vh, lip + new Vector2(-20, sign*10), lip + new Vector2(20, sign*10),
            lip + new Vector2(20, sign*2), SteelDark);
        Quad(vh, Strip(-20, 40, 1, 3.2f), edge);
    }

    void DrawSliver(VertexHelper vh, Vector2 tip, Rect r)
    {
        float slope = Mathf.Sin(Progress.PieceTilt * Mathf.Deg2Rad);
        Vector2 Along(float t)
        {
            float y = tip.y - slope * 118 * t * (1.17f - .4f * t) - 4 * t * (1-t);
            return new Vector2(tip.x - 119 * t, Mathf.Clamp(y, r.yMin+11, r.yMax-11));
        }
        Color skin = Progress.IsSpottedBatch ? new Color32(112, 79, 125, 255) : new Color32(81, 121, 69, 255);
        Vector2 tail = Along(1);
        for (int i = 0; i < 3; i++)
        {
            float sweep = Mathf.Sin(Progress.FlightTime * 19 + i * 3.9f);
            Vector2 start = tail + Vector2.up * (i-1) * 5;
            Line(vh, start, start + new Vector2(-32 - 9*i + 6*sweep, 3*sweep), 2-i*.4f, Paper);
        }
        for (int i = 0; i < 12; i++)
            Line(vh, Along(i / 12f) + Vector2.right, Along((i+1)/12f) - Vector2.right,
                Mathf.Min(15, 6 + i*3) + 4, Ink);
        for (int i = 0; i < 12; i++)
        {
            Vector2 a = Along(i / 12f), b = Along((i+1)/12f);
            float thick = Mathf.Min(15, 6 + i*3);
            Line(vh, a, b, thick, skin);
            Line(vh, a + Vector2.up * 1.5f, b + Vector2.up * 1.5f, thick - 4, Gold);
            Line(vh, a + Vector2.up * 2, b + Vector2.up * 2, 2, Paper);
            if (i == 4 || i == 10)
                Line(vh, a - Vector2.up*7, a + Vector2.up*7, 4, Bronze);
        }
        // The gold point alone collides. The trailing split ends can flex past a blade.
        float radius = r.height * BambooCraftProgress.TipRadius;
        Ring(vh, tip, radius+7, 0, new Color(1,.86f,.42f,.32f));
        Ring(vh, tip, radius+2, 0, Ink);
        Ring(vh, tip, radius, 0, Gold);
        Ring(vh, tip, radius*.6f, 0, Paper);
        if (Progress.VerticalSpeed > .5f)
        {
            float f = Mathf.InverseLerp(.5f, .90f, Progress.VerticalSpeed);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 spark = Along(.26f) + new Vector2(12*i, -11-12*(1-f));
                Line(vh, spark, spark + new Vector2(6*i, -12) * f, 2, Paper);
            }
        }
    }
    void Burst(VertexHelper vh, Rect r)
    {
        float t = Progress.HitAge / .4f;
        Vector2 hit = Point(r, BambooCraftProgress.TipX, Progress.ImpactY);
        bool perfect = Progress.LastHit == BambooCraftProgress.GateHit.Center;
        Color flash = Progress.GateDamaged ? Red : Paper;
        flash.a = 1-t;
        float radius = 7 + (perfect ? 52 : 31) * t;
        Ring(vh, hit, radius, radius - 3 * (1-t), flash);
        int count = perfect ? 21 : 10;
        for (int i = 0; i < count; i++)
        {
            float a = 2 * Mathf.PI * i / count + .4f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 pos = hit + dir * ((62 + (i*17)%54) * t) - new Vector2(43*t, 78*t*t);
            Color c = i%3 == 0 ? flash : i%3 == 1 ? Gold : Bronze;
            c.a = 1 - t*t;
            Line(vh, pos, pos + dir * ((1-t)*10+2), (i%3)+1.5f, c);
        }
    }

    static void Diamond(VertexHelper vh, Vector2 p, float size, Color c)
    {
        Vector2 a = Vector2.right * size, b = Vector2.up * size;
        Triangle(vh, p-a, p+b, p+a, c);
        Triangle(vh, p-a, p+a, p-b, c);
    }

    static void Gradient(VertexHelper vh, Rect r, Color lower, Color upper)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector2(r.xMin, r.yMin), lower, Vector2.zero);
        vh.AddVert(new Vector2(r.xMin, r.yMax), upper, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMax), upper, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMin), lower, Vector2.zero);
        vh.AddTriangle(i, i+1, i+2);
        vh.AddTriangle(i, i+2, i+3);
    }

    internal bool Pulling { get; set; }

    void DrawPulling(VertexHelper mesh, Rect r)
    {
        bool complete = Progress.Stage == BambooCraftProgress.Step.CraftFinished;
        bool active = Progress.Stage == BambooCraftProgress.Step.Drawing;
        bool paired = Progress.DrawingPassCount == 1;
        float pull = Progress.DrawProgress;
        float strain = active ? Progress.FrayProgress : 0;
        float shake = Mathf.Sin(87 * Time.unscaledTime) * strain * 2.6f;
        Vector2 plate = Point(r, .254f, .64f);
        Vector2 grip = Point(r, Mathf.Lerp(.452f, .823f, pull), .64f) + Vector2.up * shake;
        Rect basePlate = new Rect(plate.x - 62, -52, 124, 28);
        Quad(mesh, basePlate, Ink);
        Gradient(mesh, new Rect(basePlate.x + 3, -49, 118, 22), Walnut, Oak);
        Line(mesh, new Vector2(plate.x - 55,-42), new Vector2(plate.x + 55,-42), 3, Gold);
        // Draw the rough canes behind the cutter and the pulled fibres in front of it.
        int lanes = paired ? 2 : 1;
        for (int j = 0; j < lanes; j++)
        {
            float dy = paired ? (j == 0 ? -21 : 21) : 0;
            Vector2 die = plate + Vector2.up * dy;
            Feed(mesh, die, r.xMin + 9, paired ? 15f : 25f, pull);
        }
        Comb(mesh, plate, paired);
        for (int j = 0; j < lanes; j++)
        {
            float dy = paired ? (j == 0 ? -21 : 21) : 0;
            Vector2 eye = plate + new Vector2(16, dy);
            Strand(mesh, eye, grip + Vector2.up * (dy * .32f), paired, active);
        }
        Pliers(mesh, grip, paired, Pulling && active, strain);
        if (complete) Bundle(mesh, r);
        else TensionScale(mesh, r, active);
    }

    void Feed(VertexHelper mesh, Vector2 at, float start, float width, float pull)
    {
        Color skin = Progress.IsSpottedBatch ? new Color32(103, 69, 117, 255) : new Color32(59, 101, 55, 255);
        Vector2 left = new Vector2(start, at.y);
        Line(mesh, left, at, width * 2 + 4, Ink);
        Line(mesh, left, at, width * 2, skin);
        for (int j = -2; j <= 2; j++)
        {
            Vector2 h = Vector2.up * (j * width * .35f);
            Line(mesh, left + h, at + h, width * .30f, j % 2 == 0 ? Bamboo : Honey);
            Line(mesh, left + h + Vector2.up * 1.6f, at + h + Vector2.up * 1.6f, 1.4f, Paper);
        }
        for (int i = 0; i < 3; i++)
        {
            var joint = Vector2.Lerp(left + Vector2.right * 4, at, Mathf.Repeat(i / 3f + pull * 1.74f, 1));
            Line(mesh, joint - Vector2.up*width, joint + Vector2.up*width, 7, skin);
            Line(mesh, joint - Vector2.up*width, joint + Vector2.up*width, 2, Bamboo);
        }
    }

    static void Comb(VertexHelper mesh, Vector2 at, bool paired)
    {
        Rect upright = new Rect(at.x - 38, at.y - 70, 76, 138);
        Quad(mesh, upright, Ink);
        Gradient(mesh, new Rect(upright.x+3, upright.y+3, 70, 132), Walnut, Oak);
        for (int j = -1; j <= 1; j += 2)
        {
            var p = at + Vector2.right * 30 * j;
            Line(mesh, p - Vector2.up * 63, p + Vector2.up * 62, 2.3f, Bronze);
            var cap = at + Vector2.up * 56 * j;
            Line(mesh, cap - Vector2.right*42, cap + Vector2.right*42, 16, Ink);
            Line(mesh, cap - Vector2.right*40, cap + Vector2.right*40, 12, BronzeWood);
            Line(mesh, cap - Vector2.right*36, cap + Vector2.right*36, 2, Honey);
            Pin(mesh, cap + Vector2.right*26, 5);
            Pin(mesh, cap - Vector2.right*26, 5);
        }
        for (int i = 0; i < (paired ? 2 : 1); i++)
        {
            var p = at + Vector2.up * (paired ? i * 42 - 21 : 0);
            float h = paired ? 20 : 33;
            Oval(mesh, p, 27, h + 2, Ink);
            Oval(mesh, p, 24, h, paired ? Honey : Steel);
            Oval(mesh, p, 21, h - 3, SteelDark);
            Oval(mesh, p, 15, h - 6, Ink);
            for (int j = -2; j <= 2; j++)
            {
                Vector2 d = p + new Vector2(0, j * (h - 7) / 2.5f);
                Line(mesh, d - Vector2.right * 11, d + Vector2.right * 18, 2.4f, Steel);
            }
        }
    }

    void Strand(VertexHelper mesh, Vector2 eye, Vector2 grip, bool paired, bool active)
    {
        float pull = Progress.DrawProgress;
        bool stressed = active && (Progress.DrawNeedsRelease || Progress.FrayProgress > .01f);
        float slack = Pulling && active ? 3 : 21 * (1f - .78f * Progress.Tension);
        int halfCount = paired ? 1 : 2;
        for (int j = -halfCount; j <= halfCount; j++)
        {
            Vector2 PointAt(float t)
            {
                float bow = 4 * t * (1-t);
                float flex = j * (7 + bow * (5 + 4 * (1 - pull)) - 5 * t);
                float wave = Mathf.Sin(t * 11 + j - pull * 40) * (stressed ? 2 : .68f);
                return Vector2.Lerp(eye, grip, t) + Vector2.up * (flex + bow * (wave - slack));
            }
            var prev = PointAt(0);
            for (int i = 1; i <= 26; i++)
            {
                Vector2 p = PointAt(i / 26f);
                float thick = Mathf.Lerp(4.6f, 2.4f, pull);
                Line(mesh, prev, p, thick + 2, stressed ? Walnut : Ink);
                Line(mesh, prev, p, thick, stressed ? new Color32(255, 140, 85, 255) : j % 2 == 0 ? Paper : Gold);
                prev = p;
            }
            if (!active || !Pulling) continue;
            float f = Mathf.Repeat(pull * 5 + .19f * j, 1);
            Diamond(mesh, PointAt(f), 4.3f, Paper);
            Line(mesh, PointAt(Mathf.Max(0, f - .05f)), PointAt(f), 1.8f, Color.white);
        }
    }

    static void Pliers(VertexHelper mesh, Vector2 p, bool paired, bool shut, float fray)
    {
        Vector2 pivot = p + Vector2.right * 48;
        for (int j = -1; j <= 1; j += 2)
        {
            Vector2 jaw = p + new Vector2(-5, j * ((paired ? 12 : 8) + (shut ? 0 : 4)));
            Vector2 elbow = p + new Vector2(21, j * 21);
            Vector2 handle = pivot + new Vector2(27, -j * (shut ? 11 : 17));
            Vector2 end = handle + new Vector2(69, -j * (shut ? 12 : 26));
            Vector2 light = Vector2.up * 3;
            for (int k = 0; k < 2; k++)
            {
                Color color = k == 0 ? Ink : Steel;
                float size = k == 0 ? 18 : 13;
                Line(mesh, jaw, elbow, size, color);
                Line(mesh, elbow - Vector2.right * 4, pivot, size, color);
                Line(mesh, pivot, handle, size, color);
                Oval(mesh, elbow, size*.5f, size*.5f, color, 12);
            }
            Line(mesh, elbow + light, pivot + light, 3, SteelDark);
            Line(mesh, jaw, jaw + Vector2.right * 14, 6, shut ? Honey : SteelDark);
            Line(mesh, handle, end, 21, Ink);
            Line(mesh, handle, end, 16, Walnut);
            Line(mesh, handle + light, end + light, 8, Oak);
            for (int k = 0; k < 7; k++)
            {
                var at = Vector2.Lerp(handle, end, .05f + k * .15f);
                var w = Vector2.Perpendicular(end - handle).normalized * 8.7f;
                Line(mesh, at - w, at + w, k % 6 == 0 ? 5 : 2, k % 6 == 0 ? Honey : Walnut);
            }
        }
        Pin(mesh, pivot, 15);
        if (fray > 0)
        {
            float r = 16 + 12 * fray;
            Ring(mesh, pivot, r + 3, r, Red);
        }
    }
    void TensionScale(VertexHelper mesh, Rect r, bool active)
    {
        Rect bar = Area(r, .078f, .12f, .844f, .078f);
        bool locked = active && Progress.DrawNeedsRelease;
        bool danger = active && Progress.DangerActive;
        bool warning = active && Progress.DangerWarning;
        float force = Progress.Tension;
        float max = BambooCraftProgress.MaximumSafeTension;
        float back = BambooCraftProgress.RecoveryTension;
        float pulse = .5f + .5f * Mathf.Cos(Time.unscaledTime * 15);
        Color hot = active && (locked || Progress.FrayProgress > .01f) ? Red : Gold;
        Rect Range(float from, float to) => new Rect(bar.x + bar.width * from, bar.y, bar.width * (to-from), bar.height);

        Quad(mesh, new Rect(bar.x-15, bar.y-15, bar.width+30, bar.height+30), Ink);
        Quad(mesh, new Rect(bar.x-12, bar.y-12, bar.width+24, bar.height+24), Guided && active && Progress.DrawingGroupsCompleted == 0 ? Gold : Bronze);
        Quad(mesh, new Rect(bar.x-10, bar.y-10, bar.width+20, bar.height+20), Walnut);
        Gradient(mesh, bar, new Color32(201, 167, 111, 255), Paper);
        if (force > 0)
            Gradient(mesh, Range(0, force), SteelDark, new Color32(133, 184, 131, 255));
        if (locked)
        {
            Gradient(mesh, Range(0, back), Green, new Color32(159, 220, 156, 255));
            Vector2 safe = At(bar, back, 1);
            Line(mesh, safe, safe - Vector2.up * bar.height, 4, Paper);
            Diamond(mesh, safe + Vector2.up * 7, 7, Paper);
        }
        if (danger || warning)
        {
            Rect zone = Range(Progress.DangerMin, Progress.DangerMax);
            Color lit = warning ? Color.Lerp(Honey, new Color(1, .51f, .1f), pulse) : Red;
            Gradient(mesh, zone, warning ? Bronze : new Color(.59f, .11f, .08f), lit);
            for (int i = 1; i <= 9; i++)
                Line(mesh, At(zone, i * .1f, 0), At(zone, i * .1f - .07f, 1), 3, new Color(1, .91f, .64f, .67f));
            for (int j = 0; j <= 1; j++)
            {
                Vector2 p = At(zone, j, 1);
                Triangle(mesh, p, p + new Vector2(-6, 11), p + new Vector2(6, 11), lit);
            }
        }
        Gradient(mesh, Range(max, 1), new Color(.56f, .12f, .08f), Red);
        for (int i = 0; i <= 50; i++)
        {
            Vector2 p = At(bar, i * .02f, 0);
            Line(mesh, p, p - Vector2.up * (i % 5 == 0 ? 8 : 4), i % 5 == 0 ? 2 : 1, Honey);
        }
        Vector2 marker = At(bar, force, .5f);
        Line(mesh, marker - Vector2.up * 17, marker + Vector2.up * 17, 8, Ink);
        Line(mesh, marker - Vector2.up * 16, marker + Vector2.up * 16, 3, Paper);
        Diamond(mesh, marker + Vector2.up * 20, 12, Ink);
        Diamond(mesh, marker + Vector2.up * 20, 8, hot);
        Diamond(mesh, marker + Vector2.up * 20, 3, Flax);
    }

    static void Bundle(VertexHelper mesh, Rect r)
    {
        for (int i = -4; i <= 4; i++)
        {
            var p = Point(r, .5f, .152f) + Vector2.up * i * 3.6f;
            Line(mesh, p - Vector2.right * (245 + Noise(i) * 26), p + Vector2.right * (239 + Noise(i + 7) * 30),
                3.1f, i % 3 == 0 ? Gold : Paper);
        }
        for (int i = -1; i <= 1; i++)
        {
            Vector2 p = Point(r, .5f, .152f) + Vector2.right * i * 186;
            Line(mesh, p - Vector2.up * 19, p + Vector2.up * 19, 16, Ink);
            Line(mesh, p - Vector2.up * 18, p + Vector2.up * 18, 11, Red);
            Diamond(mesh, p, 5, Honey);
        }
    }

    static Rect Area(Rect r, float x, float y, float w, float h) => new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height);
    static Vector2 Point(Rect r, float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
    static void Quad(VertexHelper vh, Rect r, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector2(r.xMin, r.yMin), color, Vector2.zero);
        vh.AddVert(new Vector2(r.xMin, r.yMax), color, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMax), color, Vector2.zero);
        vh.AddVert(new Vector2(r.xMax, r.yMin), color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i + 2, i + 3, i);
    }
    static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, color, Vector2.zero); vh.AddVert(b, color, Vector2.zero); vh.AddVert(c, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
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
    static void Ring(VertexHelper vh, Vector2 center, float outer, float inner, Color color)
    {
        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.PI * 2 / 32;
            float b = (i + 1) * Mathf.PI * 2 / 32;
            Vector2 da = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 db = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
            int v = vh.currentVertCount;
            vh.AddVert(center + da * inner, color, Vector2.zero); vh.AddVert(center + da * outer, color, Vector2.zero);
            vh.AddVert(center + db * outer, color, Vector2.zero); vh.AddVert(center + db * inner, color, Vector2.zero);
            vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v + 2, v + 3, v);
        }
    }
}
