using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;

/// <summary>Only freshly deposited lacquer and the brush move. The dry curtain stays cached between hits.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class LacquerBrushGraphic : MaskableGraphic
{
    struct Touch
    {
        public LacquerImprint mark;
        public float time;
        public bool gilded;
    }

    const float Settle = .58f;
    const float Span = 580f;
    readonly Touch[] touches = new Touch[16];
    readonly LacquerImprint[] hands = new LacquerImprint[2];
    static readonly Color Gold = new Color32(252, 201, 106, 255);
    static readonly Color Pearl = new Color32(255, 248, 213, 255);
    int next;
    float y, bend, pairing, polish, finish, brilliance;
    Vector2 pair;
    bool fullCombo;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        ResetBrush();
    }

    internal void ResetBrush()
    {
        System.Array.Clear(touches, 0, touches.Length);
        System.Array.Clear(hands, 0, hands.Length);
        next = 0;
        bend = 0f;
        pairing = polish = -10f;
        finish = -1f;
        SetVerticesDirty();
    }

    internal void Sweep(float height, float velocity)
    {
        y = height;
        bend = Mathf.MoveTowards(bend, velocity, Time.unscaledDeltaTime * 9f);
        SetVerticesDirty();
    }

    internal void Brush(int hand, LacquerImprint mark) => hands[hand] = mark;

    internal void Deposit(int hand, LacquerImprint mark, bool held, int perfectRun)
    {
        if (held) hands[hand] = default;
        touches[next] = new Touch { mark = mark, time = Time.unscaledTime, gilded = perfectRun >= 30 };
        next = (next + 1) % touches.Length;
        if (perfectRun == 10 || perfectRun == 30) polish = Time.unscaledTime;
        SetVerticesDirty();
    }

    internal void Join(float a, float b)
    {
        pair = new Vector2(Mathf.Min(a, b), Mathf.Max(a, b));
        pairing = Time.unscaledTime;
    }

    internal void Reveal(float elapsed, bool full, float quality)
    {
        finish = elapsed;
        fullCombo = full;
        brilliance = quality;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float now = Time.unscaledTime;
        foreach (var touch in touches)
        {
            float age = now - touch.time;
            if (touch.mark.Ink.a > 0f && age < Settle)
                DrawTouch(mesh, touch, age);
        }
        foreach (var hand in hands)
            if (hand.Path != null) hand.Paint(mesh, .84f);

        if (finish < 0f) DrawBrush(mesh, now);
        else if (finish < .8f) DrawReflection(mesh, finish / .8f);
        // A short challenge can end on the exact frame of the last chord.
        if (now - pairing < .15f) DrawPair(mesh, (now - pairing) / .15f);
        if (now - polish < .65f) DrawFrameLight(mesh, (now - polish) / .65f);
    }

    static void DrawAccent(VertexHelper mesh, Vector2 tip, float t, bool perfect)
    {
        float travel = HandbookInk.ReduceMotion ? .3f : t * (2f - t);
        float alpha = 1f - t * t;
        var edge = new Color(.24f, .10f, .05f, .88f * alpha);
        if (perfect)
        {
            var light = new Color(1f, .88f, .40f, alpha);
            float radius = 34f + travel * 38f;
            Ring(mesh, tip, radius, 6f - 3f * t, edge);
            Ring(mesh, tip, radius, 4f - 3f * t, light);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 from = tip + ray * (radius + 5);
                Line(mesh, from, from + ray * ((i % 2 == 0 ? 21 : 12) * (1 - travel)), 3f, light);
            }
        }
        else
        {
            // A dry, interrupted stroke drops down instead of spreading out.
            tip.y -= 18f * travel;
            var rust = new Color(1f, .34f, .18f, alpha);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 diagonal = new Vector2(21, 19 * i);
                Line(mesh, tip - diagonal, tip + diagonal, 10, edge);
                Line(mesh, tip - diagonal, tip + diagonal, 5, rust);
            }
        }
    }

    static void DrawTouch(VertexHelper mesh, Touch touch, float age)
    {
        var mark = touch.mark;
        Vector2 tip = mark.Tip;
        float wet = 1f - Mathf.SmoothStep(0f, 1f, (age - .1f) / (Settle - .1f));
        if (wet > .001f) mark.Paint(mesh, wet, touch.gilded);
        if (age < .32f && (mark.Points == 0 || mark.Points == 100))
            DrawAccent(mesh, tip, age / .32f, mark.Points == 100);
        if (mark.Points == 0 || age > .2f) return;

        Color ink = mark.Ink;
        Color light = touch.gilded ? Gold : Pearl;
        float strength = 1f - age / .2f;
        light.a = strength * (mark.Points == 100 ? .78f : .42f);
        Halo(mesh, tip, new Vector2(69f, 47f) * (1.2f - strength * .5f), light);
        if (mark.Path != null)
        {
            // Lift in the direction of the last painted segment. The guide stays on the beat.
            Vector2 direction = (tip - mark.Path[^2]).normalized;
            float lift = Mathf.SmoothStep(0f, 1f, age / .14f);
            if (lift < 1f)
            {
                ink.a = 1f - lift;
                DrawTuft(mesh, tip + direction * (lift * 19f), direction, ink, 1f - lift);
            }
            return;
        }

        // Contact, squeeze, then capillary bleed along individual bamboo fibers.
        float squeeze = Mathf.SmoothStep(0f, 1f, age / .04f);
        float spread = Mathf.SmoothStep(0f, 1f, (age - .04f) / .055f);
        float bleed = Mathf.SmoothStep(0f, 1f, (age - .085f) / .095f);
        ink.a = (.98f - .62f * spread) * (1f - bleed);
        if (ink.a <= 0f) return;
        var size = new Vector2(35f + 5f * squeeze + 6f * spread, 35f - 13f * squeeze - 7f * spread);
        Disc(mesh, tip, size, Color.Lerp(ink, new Color(.12f, .055f, .03f, ink.a), .39f), ink);
        Disc(mesh, tip + new Vector2(-6f, size.y * .56f), new Vector2(16f, 1.9f), ink, light);
        if (age < .04f) return;
        for (int i = 0; i < 3; i++)
        {
            float angle = i * 2.27f + tip.x * .2f;
            var offset = new Vector2(Mathf.Cos(angle) * 1.23f, Mathf.Sin(angle) * .79f);
            Vector2 drop = tip + offset * (21f + 27f * spread + 4f * bleed);
            Disc(mesh, drop, Vector2.one * ((2.8f + .59f * i) * (1f - bleed)), ink, light);
        }
        for (int i = -3; i <= 3; i++)
        {
            float wick = 14f + 10f * bleed - (i * i * .85f);
            Vector2 center = tip + Vector2.right * (8f * i);
            Line(mesh, center - Vector2.up * wick, center + Vector2.up * (wick + i), 2.1f, ink);
        }
    }

    // A short fan of wet hairs, folded back into a brass ferrule.
    internal static void DrawTuft(VertexHelper mesh, Vector2 tip, Vector2 direction, Color ink, float pressure)
    {
        Vector2 across = new Vector2(-direction.y, direction.x);
        Vector2 basePoint = tip - direction * (22f - 5f * pressure);
        Color dark = new Color(.22f, .095f, .04f, ink.a);
        Color straw = new Color(.87f, .58f, .27f, ink.a);
        for (int i = -7; i <= 7; i++)
        {
            Vector2 root = basePoint + across * (i * 1.36f);
            Vector2 knee = tip + across * (i * (1.65f + .55f * pressure)) - direction * (6f - pressure * 4f);
            Vector2 end = tip + across * (i * (1.7f + .87f * pressure)) +
                direction * (10f + 4f * pressure - i * i * .13f + Mathf.Sin(3.8f * i));
            Line(mesh, root, knee, 2.3f, Color.Lerp(dark, straw, .52f + .24f * Mathf.Sin(i * 5f)));
            Line(mesh, knee, end, 2.5f, Color.Lerp(ink, dark, i % 3 == 0 ? .48f : .17f));
        }
        Line(mesh, basePoint - across * 11f, basePoint + across * 11f, 6f, dark);
        Line(mesh, basePoint - across * 10f, basePoint + across * 10f, 3f, straw);
    }

    void DrawBrush(VertexHelper mesh, float now)
    {
        const int hairs = 224;
        float first = hands[0].Path == null ? -1000f : hands[0].Tip.x;
        float second = hands[1].Path == null ? -1000f : hands[1].Tip.x;
        for (int i = 0; i < hairs; i++)
        {
            float x = Mathf.Lerp(-Span, Span, (i + .5f) / hairs);
            float pressure = Mathf.Max(Weight(x - first), Weight(x - second));
            foreach (var touch in touches)
            {
                float time = now - touch.time;
                if (touch.mark.Points == 0 || time >= .16f) continue;
                pressure = Mathf.Max(pressure, Weight(x - touch.mark.Tip.x) * (1f - time / .16f));
            }

            float grain = Mathf.Sin(i * 1.96f + Mathf.Sin(i * 7f));
            float lag = -bend * (9f + grain * 2f + 6f * pressure);
            float skew = grain + pressure * Mathf.Sin(i * .2f) * 2.5f;
            Vector2 root = new Vector2(x, y);
            Vector2 end = root + new Vector2(skew, lag);
            Line(mesh, root, end, 5.3f, new Color(.36f, .17f, .055f, .28f + .14f * grain + .15f * pressure));
            Line(mesh, root, end + new Vector2(.45f, -bend * 1.2f), 1.15f, new Color(1f, .88f, .65f, .56f));
        }

        for (int side = -1; side <= 1; side += 2)
        {
            float x = (Span + 9f) * side;
            CutPanel(mesh, new Rect(x - 14f, y - 10f, 28f, 20f), 3f,
                new Color32(62, 32, 23, 255), new Color32(135, 81, 43, 255));
            CutPanel(mesh, new Rect(x - 12f, y - 7f, 24f, 14f), 2f,
                new Color32(142, 89, 42, 255), new Color32(222, 164, 91, 255));
            Box(mesh, new Rect(x - 9f, y + 3f, 18f, 1.4f), Pearl);
        }

        static float Weight(float distance)
        {
            float t = Mathf.Clamp01(1f - Mathf.Abs(distance) / 64f);
            return t * t;
        }
    }

    void DrawPair(VertexHelper mesh, float t)
    {
        float center = (pair.x + pair.y) * .5f;
        float move = Mathf.SmoothStep(0f, 1f, t / .78f);
        Color glimmer = Gold;
        glimmer.a = Mathf.Clamp01((1f - t) * 3.2f);
        for (int i = 0; i < 2; i++)
        {
            float x = Mathf.Lerp(pair[i], center, move);
            var at = new Vector2(x, y);
            Halo(mesh, at, new Vector2(68f, 22f), glimmer);
            Diamond(mesh, at, 24f, 13f, glimmer, glimmer);
        }
    }

    void DrawFrameLight(VertexHelper mesh, float t)
    {
        var tint = Gold;
        tint.a = Mathf.Sin(t * Mathf.PI) * .91f;
        float x = Mathf.Lerp(-595f, 595f, t);
        for (int side = -1; side <= 1; side += 2)
            Halo(mesh, new Vector2(x, side * 336f), new Vector2(135f, 12f), tint);
    }

    void DrawReflection(VertexHelper mesh, float t)
    {
        float x = Mathf.Lerp(-1020f, 1020f, Mathf.SmoothStep(0f, 1f, t));
        float strength = .06f + brilliance * .23f;
        if (fullCombo)
        {
            strength += .10f;
            DrawFrameLight(mesh, t);
        }

        // Clip the slanted bands to the inner edges of the mat. The broad highlight and fine
        // window reflection fade independently so uncoated fibers remain visible underneath.
        Stripe(x, 196f, strength * .53f);
        Stripe(x + 17f, 76f, strength * .54f);
        Stripe(x + 38f, 17f, strength * .52f);
        if (fullCombo) Stripe(x - 104f, 8f, .26f);

        void Stripe(float center, float width, float alpha)
        {
            Rect mat = rectTransform.rect;
            for (int i = 0; i <= 32; i++)
            {
                float height = Mathf.Lerp(mat.yMin, mat.yMax, i / 32f);
                float mid = center - height * .48f;
                int k = mesh.currentVertCount;
                for (int band = -1; band <= 1; band++)
                {
                    float px = Mathf.Clamp(mid + band * width, mat.xMin, mat.xMax);
                    float tint = Mathf.Clamp01(1f - Mathf.Abs(px - mid) / width) * alpha;
                    mesh.AddVert(new Vector2(px, height), new Color(1f, .93f, .71f, tint), Vector2.zero);
                }
                if (i == 0) continue;
                for (int j = k; j < k + 2; j++)
                {
                    mesh.AddTriangle(j - 3, j, j + 1);
                    mesh.AddTriangle(j - 3, j + 1, j - 2);
                }
            }
        }
    }
}
