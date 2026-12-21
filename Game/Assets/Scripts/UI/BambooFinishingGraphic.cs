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

    void DrawGate(VertexHelper mesh, Rect r)
    {
        float rail = BambooBenchGraphic.RailHeight;
        var window = new Rect(r.x, r.y + rail, r.width, r.height - 2 * rail);
        for (int i = 0; i < Progress.GatePassCount; i++)
        {
            float x = Progress.OpeningX(i);
            if (x < -.09f || x > 1.01f) continue;
            Vector2 middle = At(window, x, Progress.OpeningHeight(i));
            float gap = window.height * Progress.OpeningRadius(i);
            Vector2 lower = middle - Vector2.up * gap;
            Vector2 upper = middle + Vector2.up * gap;
            if (i < Progress.GatesCompleted)
            {
                // 刃口通过篾尖后退回柱座，让整根篾片能平直抬落。
                float rest = Mathf.Clamp01((BambooCraftProgress.TipX - x) / .155f);
                float release = rest * (2f - rest);
                lower.y = Mathf.Lerp(lower.y, window.yMin + 10, release);
                upper.y = Mathf.Lerp(upper.y, window.yMax - 10, release);
            }
            Post(mesh, lower, window.yMin, -1, i);
            Post(mesh, upper, window.yMax, 1, i);
        }

        FeedSliver(mesh, window);
        if (Progress.GatesCompleted > 0 && Progress.HitAge < .54f)
            Shaving(mesh, window);
        Vector2 tip = At(window, BambooCraftProgress.TipX, Progress.PieceY);
        if (Guided && Progress.GatesCompleted == 0)
        {
            var gold = new Color32(255, 225, 122, 255);
            LacquerPaintMesh.Ring(mesh, tip, 17, 3, gold);
            var goal = At(window, Progress.OpeningX(0), Progress.GateHeight);
            LacquerPaintMesh.Ring(mesh, goal, 21, 3, gold);
            if (Progress.NeedsGuideLift)
            {
                Vector2 top = tip + Vector2.up * 52;
                Line(mesh, tip + Vector2.up * 21, top, 4, gold);
                Line(mesh, top, top + new Vector2(-10,-10), 4, gold);
                Line(mesh, top, top + new Vector2(10,-10), 4, gold);
            }
        }
    }

    // 两柱共用局部坐标。原点是迎向篾尖的刃口，向后斜收，最窄处与判定位置重合。
    void Post(VertexHelper m, Vector2 lip, float rail, int side, int index)
    {
        float h = Mathf.Abs(rail - lip.y);
        Vector2 P(float x, float y) => lip + new Vector2(x, side * y);
        Rect Block(float x, float y, float width, float height) =>
            new Rect(lip.x + x, lip.y + side * y - (side < 0 ? height : 0), width, height);

        Color edge = new Color32(45, 43, 36, 255);
        Color face = new Color32(175, 114, 64, 255);
        // 旧榉木柱的正面、背光侧、竖纹及榫座
        float baseY = Mathf.Max(11, h - 8);
        Box(m, Block(12, 9, 55, baseY + 1), Cast);
        Box(m, Block(9, 7, 53, baseY), edge);
        Box(m, Block(12, 8, 46, baseY), Walnut);
        Facet(m, P(12, 9), P(48, 9), P(48, baseY + 5), P(12, baseY + 5), face, Oak);
        Box(m, Block(12, 9, 3, baseY - 6), BronzeWood);
        Box(m, Block(47, 10, 2, baseY - 7), Cast);
        for (int j = 0; j < 22 && h > 41; j++)
        {
            int seed = 83 * index + side * 27 + j;
            float x = 14 + Noise(seed) * 42;
            float y = 18 + Noise(seed + 23) * (baseY - 23);
            Stroke(m, P(x, y), P(x + .8f, Mathf.Min(baseY, y + 9 + Noise(seed * 3) * 53)),
                j % 4 == 0 ? 1.6f : .8f, j % 3 == 0 ? new Color(1,.82f,.46f,.28f) : Cast);
        }
        Box(m, Block(2, baseY - 1, 68, 18), edge);
        Wash(m, Block(4, baseY + 1, 64, 14), Walnut, face);
        Box(m, Block(4, baseY + 1, 53, 2), BronzeWood);
        Box(m, Block(57, baseY + 1, 11, 14), Walnut);
        Pin(m, P(14, baseY + 8), 5);
        Pin(m, P(47, baseY + 8), 5);

        // 刀跟缠藤，宽刃刀加黄铜护箍。
        if (baseY > 35)
        {
            Box(m, Block(6, 20, 59, 14), Walnut);
            for (int j = 0; j < 3; j++)
            {
                float y = 22 + 4 * j;
                Stroke(m, P(6, y), P(64, y + 2), 3.4f, Progress.WideBlade ? BronzeWood : face);
                Stroke(m, P(7, y + 1), P(49, y + 2.5f), 1.25f, Progress.WideBlade ? Honey : Bamboo);
            }
            Stroke(m, P(37, 35), P(42, 20), 4, Walnut);
            Stroke(m, P(36, 34), P(41, 20), 2.5f, Bamboo);
        }
        float k = Mathf.Min(1, h / 23);
        Facet(m, P(0, 0), P(6, 22*k), P(64, 22*k), P(64, 8*k), Ink);
        Facet(m, P(3, 2*k), P(8, 19*k), P(61, 19*k), P(61, 9*k), SteelDark, Steel);
        Facet(m, P(0, 0), P(6, 8*k), P(57, 12*k), P(63, 8*k), Paper, Steel);
        Stroke(m, P(0, 0), P(62, 8*k), 1.8f, edge);
        Stroke(m, P(2, 1.6f*k), P(28, 5*k), 1.5f, Color.white);
        if (k > .85f) Pin(m, P(45, 15*k), 3.6f);
    }

    void FeedSliver(VertexHelper m, Rect w)
    {
        Vector2 tip = At(w, BambooCraftProgress.TipX, Progress.PieceY);
        float radius = w.height * BambooCraftProgress.TipRadius;
        // 整片随手腕抬落。用同一条直轴定住长度和篾尖，不再逐段追随上一道刀口。
        float length = tip.x - (w.xMin + 73f);
        float tilt = Mathf.Clamp(Progress.PieceTilt, -7f, 8f);
        float rise = (tip.y - w.center.y) * .24f + tilt * .65f;
        Vector2 grip = tip - new Vector2(Mathf.Sqrt(length * length - rise * rise), rise);
        int last = Progress.GatesCompleted - 1;
        SupportingFingers(m, grip);
        bool spotted = Progress.IsSpottedBatch;
        Color rind = spotted ? new Color32(99, 70, 97, 255) : new Color32(88, 107, 55, 255);
        Color flesh = new Color32(213, 161, 80, 255);
        const int slices = 44;
        Vector2 a = grip;
        float ha = radius * 2;
        for (int j = 1; j <= slices; j++)
        {
            float f = j / (float)slices;
            Vector2 b = Vector2.Lerp(grip, tip, f);
            float hb = radius * (2 - Mathf.SmoothStep(0, 1, (f - .72f) / .28f));
            Vector2 u = Vector2.up * ha, v = Vector2.up * hb;
            Vector2 drop = new Vector2(1, -4);
            Facet(m, a-u+drop, a+drop, b+drop, b-v+drop, Cast);
            Facet(m, a-u, a+u, b+v, b-v, rind);
            Facet(m, a-.54f*u, a+.84f*u, b+.84f*v, b-.54f*v, flesh, Flax);
            Stroke(m, a-u, b-v, 2, Ink);
            Stroke(m, a+u, b+v, 1.8f, Walnut);
            Stroke(m, a+.54f*u, b+.54f*v, 1.35f, Flax);
            if (j % 9 > 1) Stroke(m, a-.14f*u, b-.14f*v, 1, BronzeWood);
            if (j % 11 < 7) Stroke(m, a+.12f*u, b+.12f*v, .9f, Flax);
            if (j == 16 || j == 34)
            {
                Stroke(m, a-u, b+v, 5, rind);
                Stroke(m, a-u, b+v, 1.7f, Bamboo);
            }
            if (spotted && Noise(j) < .49f)
                Oval(m, a - .27f*u, 1 + 3*Noise(3*j), 1 + Noise(j+8)*3, rind, 8);
            a = b;
            ha = hb;
        }
        // 平削的端面就是判定点。
        Stroke(m, tip - Vector2.up * radius, tip + Vector2.up * radius, 2.3f, Walnut);
        Stroke(m, Vector2.Lerp(tip, grip, 17f / length) + Vector2.up * 3, tip + new Vector2(-1, 2), 2, Flax);
        if (last >= 0 && Progress.GateDamaged)
        {
            float side = Progress.ImpactY > Progress.OpeningHeight(last) ? 1 : -1;
            Vector2 torn = Vector2.Lerp(tip, grip, 31f / length) + Vector2.up * (side * radius);
            Stroke(m, torn, torn + new Vector2(21, side * 7), 2.3f, Walnut);
            Stroke(m, torn, torn + new Vector2(23, side * 9), 1.6f, Bamboo);
            Stroke(m, torn, torn + new Vector2(12, side * 8), 1.4f, BronzeWood);
        }
        GuideHand(m, grip);
    }

    void Shaving(VertexHelper m, Rect w)
    {
        int i = Progress.GatesCompleted - 1;
        float side = Progress.ImpactY > Progress.OpeningHeight(i) ? 1 : -1;
        Vector2 root = At(w, Progress.OpeningX(i), Progress.OpeningHeight(i) + side * Progress.OpeningRadius(i));
        float age = Progress.HitAge / .54f;
        float length = Mathf.Clamp01(age * 3);
        float fall = Mathf.Max(0, age - .36f);
        root += new Vector2(-14 * fall, -140 * fall * fall);
        Color cut = Progress.GateDamaged ? BronzeWood : Bamboo;
        cut.a = Mathf.Clamp01((1-age)*4);
        Vector2 a = root;
        for (int j = 1; j <= 18; j++)
        {
            float t = length * j/18, angle = 6.8f*t;
            Vector2 b = root + new Vector2(-22*t - 7*Mathf.Sin(angle), side * (12*t + 6*(1-Mathf.Cos(angle))));
            Stroke(m, a, b, 3.6f - t*2, cut);
            a = b;
        }
    }

    static readonly Color SkinShade = new Color32(168, 96, 58, 255);
    static readonly Color Skin = new Color32(224, 157, 100, 255);
    static readonly Color SkinLight = new Color32(255, 208, 151, 255);

    // 食指和其余三指在篾片后方承托，拇指从上面压住。
    static void SupportingFingers(VertexHelper m, Vector2 hand)
    {
        Vector2 P(float x, float y) => hand + new Vector2(x, y) * 1.18f;
        Oval(m, P(-24, -4), 59, 35, SkinShade);
        Oval(m, P(-24, -2), 59, 34, Skin);
        for (int j = 0; j < 3; j++)
        {
            Vector2 knuckle = P(-16 + j * 14, -24 + j * 2);
            Vector2 pad = knuckle + new Vector2(12, 14);
            Stroke(m, knuckle, pad, 23, SkinShade);
            Oval(m, knuckle, 11.6f, 11.6f, SkinShade);
            Oval(m, knuckle + Vector2.up * 2, 10.5f, 10.4f, Skin);
            Stroke(m, knuckle + Vector2.up * 2, pad, 20, Skin);
            Stroke(m, knuckle + new Vector2(1, -6), knuckle + new Vector2(6, -3), 1.7f, SkinLight);
        }
        Facet(m, P(8, -23), P(7, 5), P(45, 1), P(46, -17), SkinShade, Skin);
        Oval(m, P(44, -7), 12, 11, SkinShade);
        Oval(m, P(44, -6), 11, 10, Skin);
        Stroke(m, P(20, -13), P(45, -12), 7, Skin);
        Stroke(m, P(30, -16), P(32, -11), 1.3f, SkinShade);
    }

    static void GuideHand(VertexHelper m, Vector2 hand)
    {
        Vector2 P(float x, float y) => hand + new Vector2(x, y) * 1.18f;
        // 拇指的指腹、指甲和关节
        Oval(m, P(19, 2), 32, 12, Cast);
        Oval(m, P(-13, 9), 37, 27, SkinShade);
        Oval(m, P(-13, 11), 37, 25, Skin);
        Facet(m, P(-15,-8), P(-11,33), P(34,20), P(32,-6), Skin, SkinLight);
        Oval(m, P(32,7), 17, 15, Skin);
        Facet(m, P(2,4), P(2,29), P(34,20), P(34,4), Skin, SkinLight);
        Stroke(m, P(5,15), P(10,24), 1.3f, SkinShade);
        Stroke(m, P(9,17), P(12,22), 1.1f, SkinShade);
        Oval(m, P(31,12), 11, 7, SkinShade);
        Oval(m, P(32,13), 11, 6, new Color32(255,214,174,255));
        Stroke(m, P(29,16), P(38,14), 1.7f, Flax);
        // 挽起的青灰布袖，口沿留两道压线。
        Facet(m, P(-67,-34), P(-67,37), P(-18,27), P(-34,-27), SteelDark, Green);
        Facet(m, P(-45,-32), P(-29,32), P(-14,29), P(-30,-35), Ink, SteelDark);
        Stroke(m, P(-34,-32), P(-18,29), 1.7f, Steel);
        Stroke(m, P(-39,-32), P(-23,30), 1, Steel);
        Stroke(m, P(-65,-14), P(-37,-4), 4, SteelDark);
        Stroke(m, P(-66,22), P(-33,10), 2, SteelDark);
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
        // A brass notch marks the tension limit without painting a permanent danger zone.
        Vector2 limit = At(bar, max, 1);
        Diamond(mesh, limit + Vector2.up * 5, 6, Gold);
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
