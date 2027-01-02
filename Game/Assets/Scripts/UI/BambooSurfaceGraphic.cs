using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

/// <summary>竹材、纤维和刀口。工位输入仍以竹面本身的矩形为准。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BambooSurfaceGraphic : MaskableGraphic
{
    BambooCraftProgress progress;
    public BambooCraftProgress Progress
    {
        get => progress;
        set
        {
            if (progress == value) return;
            progress = value;
            ResetScarTiming(true);
            SetVerticesDirty();
        }
    }
    const float SplitDuration = .29f;
    const float SparkDuration = .31f;
    const float ScarRevealDelay = .20f;
    readonly List<float> scarRevealTimes = new List<float>(32);
    int visibleScars, scarRound;
    float splitAge = SplitDuration, sparkAge = SparkDuration;
    Vector2 cut, contact;
    // Record height per column instead of a frame-dependent, unbounded list of points.
    const int TraceColumns = 80;
    readonly float[] trace = new float[TraceColumns + 1];
    float startHeight;
    bool dragging, damaged;
    int approachingNode = -1;
    static readonly Color Scar = new Color32(124, 58, 28, 255);
    static readonly Color Core = new Color32(248, 214, 139, 255);
    static readonly Color Warning = new Color32(221, 65, 32, 255);

    internal bool GuideSplit;
    internal enum Stock { None, Green, Spotted }
    bool haveGreen, haveSpotted;
    Stock hover;

    // The sample on the mat is also its hit area. Key and pointer use the
    // same placement transaction; the sample itself never owns inventory.
    internal void Offer(bool green, bool spotted)
    {
        if (haveGreen == green && haveSpotted == spotted) return;
        haveGreen = green;
        haveSpotted = spotted;
        hover = Stock.None;
        SetVerticesDirty();
    }

    Rect StockArea(Rect r, bool spotted)
    {
        bool both = haveGreen && haveSpotted;
        float width = r.width * (both ? .4f : .72f);
        float center = r.center.x + (both ? r.width * (spotted ? .255f : -.255f) : 0);
        return new Rect(center - width * .5f, r.center.y - 47, width, 112);
    }

    internal Stock PointAtStock(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, null, out Vector2 local);
        Rect r = rectTransform.rect;
        Stock next = haveGreen && StockArea(r, false).Contains(local) ? Stock.Green :
            haveSpotted && StockArea(r, true).Contains(local) ? Stock.Spotted : Stock.None;
        if (next != hover)
        {
            hover = next;
            SetVerticesDirty();
        }
        return next;
    }

    public void PlaySplit()
    {
        splitAge = 0;
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        dragging = false;
        approachingNode = -1;
        splitAge = SplitDuration;
        sparkAge = SparkDuration;
    }

    void Update()
    {
        bool scarsChanged = UpdateScarTiming();
        if (!scarsChanged && sparkAge >= SparkDuration && splitAge >= SplitDuration) return;
        sparkAge += Time.unscaledDeltaTime;
        splitAge += Time.unscaledDeltaTime;
        SetVerticesDirty();
    }

    int CurrentScarRound => Progress.ScrapingRoundsCompleted +
        (Progress.Stage == BambooCraftProgress.Step.Scraping ? 1 : 0);

    void ResetScarTiming(bool showExisting)
    {
        scarRevealTimes.Clear();
        visibleScars = 0;
        scarRound = Progress == null ? 0 : CurrentScarRound;
        if (!showExisting || Progress == null) return;
        // Restored work already contains old scars; delay only newly created damage.
        for (int i = 0; i < Progress.Scars.Count; i++) scarRevealTimes.Add(0f);
        visibleScars = Progress.Scars.Count;
    }

    bool UpdateScarTiming()
    {
        if (Progress == null) return false;
        int previousVisible = visibleScars;
        if (scarRound != CurrentScarRound || Progress.Scars.Count < scarRevealTimes.Count)
            ResetScarTiming(false);
        for (int i = scarRevealTimes.Count; i < Progress.Scars.Count; i++)
            scarRevealTimes.Add(Time.unscaledTime + ScarRevealDelay);
        while (visibleScars < scarRevealTimes.Count && Time.unscaledTime >= scarRevealTimes[visibleScars])
            visibleScars++;
        return visibleScars != previousVisible;
    }

    // Register each crossing once, even if a fast drag spans the entire joint in one frame.
    internal bool Touch(Vector2 point, bool held, bool nick, bool removing)
    {
        UpdateScarTiming();
        bool crossed = false;
        int previous = approachingNode;
        if (!held || Progress.Stage != BambooCraftProgress.Step.Scraping)
            approachingNode = -1;
        else if (point != cut)
        {
            approachingNode = -1;
            if (BambooCraftProgress.Inside(point) && Mathf.Abs(point.x - cut.x) > .0001f)
            {
                for (int i = 0; i < BambooCraftProgress.Nodes.Length; ++i)
                {
                    float ahead = (BambooCraftProgress.Nodes[i] - point.x) * Mathf.Sign(point.x - cut.x);
                    if (ahead < -.014f || ahead > .19f) continue;
                    approachingNode = i;
                    break;
                }
            }
        }
        if (approachingNode != previous || (held != dragging && Progress.Stage == BambooCraftProgress.Step.Scraping))
            SetVerticesDirty();
        if (held && Progress.SplittingStroke)
        {
            if (!dragging)
            {
                startHeight = Mathf.Clamp01(point.y);
                cut = point;
            }
            int first = Column(cut.x), last = Column(point.x);
            for (int i = Mathf.Min(first, last); i <= Mathf.Max(first, last); i++)
            {
                float f = Mathf.InverseLerp(cut.x, point.x, (float)i / TraceColumns);
                trace[i] = Mathf.Clamp01(Mathf.Lerp(cut.y, point.y, f));
            }
        }
        if (held && dragging && (Progress.SplittingStroke || removing))
        {
            foreach (float x in BambooCraftProgress.Nodes)
            {
                if ((cut.x < x) == (point.x < x)) continue;
                float y = Mathf.Lerp(cut.y, point.y, Mathf.InverseLerp(cut.x, point.x, x));
                if (y < 0 || y > 1) continue;
                contact = new Vector2(x, y);
                crossed = true;
            }
        }
        cut = point;
        dragging = held;
        if (nick && Progress.Scars.Count > 0)
            contact = Progress.Scars[Progress.Scars.Count - 1];
        if (crossed || nick)
        {
            damaged = nick || (Progress.SplittingStroke && !Progress.SplitOnTrack);
            sparkAge = 0;
            SetVerticesDirty();
        }
        return crossed && !damaged;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (Progress == null) return;
        UpdateScarTiming();
        Rect r = rectTransform.rect;
        bool spotted = Progress.IsSpottedBatch;
        if (Progress.Stage == BambooCraftProgress.Step.PlaceBamboo)
        {
            if (haveGreen) Sample(mesh, StockArea(r, false), false, hover == Stock.Green);
            if (haveSpotted) Sample(mesh, StockArea(r, true), true, hover == Stock.Spotted);
        }
        else if (Progress.Stage == BambooCraftProgress.Step.RoughReady)
            FourSlats(mesh, r, spotted);
        else if (Progress.Stage == BambooCraftProgress.Step.Splitting)
        {
            Box(mesh, new Rect(r.x + 7, r.y - 10, r.width + 8, r.height), Cast);
            var cap = At(r, 1, .5f);
            Oval(mesh, cap, 18, r.height * .5f, Bark(.3f, spotted), 36);
            Culm(mesh, r, spotted);
            Mouth(mesh, r, spotted);
            SplitLine(mesh, r);
        }
        else Shave(mesh, r, spotted);
        if (sparkAge < SparkDuration && Progress.Stage != BambooCraftProgress.Step.PlaceBamboo)
            Flecks(mesh, At(r, contact.x, contact.y));
    }

    static void Sample(VertexHelper mesh, Rect r, bool spotted, bool highlight)
    {
        foreach (float f in BambooCraftProgress.Nodes)
        {
            if (f == BambooCraftProgress.Nodes[1]) continue;
            var foot = new Rect(r.x + r.width * f - 42, r.y - 24, 84, 38);
            Wash(mesh, foot, Umber, Walnut);
            Wash(mesh, new Rect(foot.x + 3, foot.y + 4, 78, 30), Oak, Honey);
        }
        Box(mesh, new Rect(r.x, r.y - 10, r.width, r.height), Cast);
        if (highlight) r.y += 8;
        Oval(mesh, At(r, 1, .5f), 14, r.height * .5f, Bark(.3f, spotted), 28);
        Culm(mesh, r, spotted);
        Mouth(mesh, r, spotted);
        if (highlight) Stroke(mesh, At(r, .01f, .995f), At(r, 1, .995f), 3, Flax);
    }

    static Color Bark(float y, bool spotted)
    {
        Color dark = spotted ? new Color32(57, 40, 72, 255) : new Color32(27, 64, 51, 255);
        Color mid = spotted ? new Color32(134, 86, 138, 255) : new Color32(73, 122, 69, 255);
        Color light = spotted ? new Color32(197, 147, 172, 255) : new Color32(168, 192, 101, 255);
        if (y < .54f) return Color.Lerp(dark, mid, y / .54f);
        if (y < .77f) return Color.Lerp(mid, light, (y - .54f) / .23f);
        return Color.Lerp(light, mid, (y - .77f) / .23f);
    }

    static void Culm(VertexHelper mesh, Rect r, bool spotted)
    {
        for (int i = 0; i < 12; i++)
            Wash(mesh, new Rect(r.x, r.y + r.height * i / 12, r.width, r.height / 12 + .1f),
                Bark(i / 12f, spotted), Bark((i + 1) / 12f, spotted));
        Stroke(mesh, r.min, At(r, 1, 0), 3, Umber);
        Stroke(mesh, At(r, 0, 1), r.max, 3, Umber);
        Fibres(mesh, r, 1f);
        if (spotted) Spots(mesh, r);
        foreach (float node in BambooCraftProgress.Nodes)
        {
            float x = r.x + node * r.width;
            float lip = Mathf.Min(5, r.height * .06f);
            for (int i = 0; i < 12; i++)
            {
                Vector2 a = Arc(i / 12f), b = Arc((i + 1) / 12f);
                Stroke(mesh, a + Vector2.right * 5, b + Vector2.right * 5, 18, Cast);
                Stroke(mesh, a, b, 16, Umber);
                Stroke(mesh, a, b, 13, Color.Lerp(Bark(i / 12f, spotted), Flax, .36f));
                Stroke(mesh, a - Vector2.right * 4, b - Vector2.right * 4, 2.2f, Flax);
            }
            Vector2 Arc(float t) => new(x - 6 * Mathf.Sin(t * Mathf.PI), r.y - lip + t * (r.height + lip * 2));
        }
    }

    static void Fibres(VertexHelper mesh, Rect r, float amount)
    {
        for (int i = 0; i < 230 * amount; i++)
        {
            var start = At(r, .01f + Noise(i * 3) * .97f, .02f + Noise(i * 3 + 1) * .96f);
            var end = new Vector2(Mathf.Min(r.xMax - 2, start.x + 5 + Noise(i * 3 + 2) * 146), start.y + .7f);
            Stroke(mesh, start, end, .65f + .45f * (i % 3), i % 3 == 2 ?
                new Color(.17f,.13f,.07f,.13f) : new Color(1,.96f,.74f,.17f));
        }
    }

    static void Spots(VertexHelper mesh, Rect r)
    {
        for (int i = 0; i < r.height * .33f; i++)
        {
            Vector2 p = At(r, .02f + Noise(i + 12) * .96f, .14f + Noise(i * 13) * .72f);
            float s = 2 + 4 * Noise(i);
            Oval(mesh, p, s * 1.58f, s * .86f, new Color(.25f, .13f, .24f, .51f), 10);
            Oval(mesh, p + new Vector2(s, -1), s, .58f * s, new Color(.32f, .19f, .31f, .56f), 8);
        }
    }

    static void Mouth(VertexHelper mesh, Rect r, bool spotted)
    {
        Vector2 p = At(r, 0, .5f);
        float h = r.height * .5f;
        Oval(mesh, p, 25, h + 2, Umber, 48);
        Oval(mesh, p, 23, h, Bark(.45f, spotted), 48);
        Oval(mesh, p, 21, h - 4, Flax, 48);
        Oval(mesh, p, 19, h - 7, Core, 48);
        Oval(mesh, p, 16, h - 18, Oak, 48);
        Oval(mesh, p + Vector2.down, 14, h - 20, Walnut, 48);
        Oval(mesh, p + new Vector2(-3, 4), 11, h - 26, Umber, 48);
        for (int i = 0; i < 28; i++)
        {
            float t = Mathf.PI * 2 * i / 28f;
            var q = new Vector2(Mathf.Cos(t) * 19, Mathf.Sin(t) * (h - 9));
            Stroke(mesh, p + q * .91f, p + q, 1.2f, BronzeWood);
        }
    }

    static int Column(float x) => Mathf.RoundToInt(Mathf.Clamp01(x) * TraceColumns);

    static void RedBinding(VertexHelper mesh, Rect r, int end)
    {
        // Two wraps, one loose end over the top and a small knot. Keep the
        // actual cut clear of the player's moving hand.
        Vector2 Wrap(float x,float y) => At(r, end>0 ? .95f-x : .05f+x,y);
        var shade = new Color32(103,45,32,255);
        var red = new Color32(205,61,39,255);
        var glint = new Color32(252,143,71,255);
        for (int i=0;i<2;i++)
        {
            float shift=i*.009f;
            Vector2 a=Wrap(shift,.005f),b=Wrap(.006f+shift,.99f);
            Stroke(mesh,a,b,11,shade);
            Stroke(mesh,a,b,8,red);
            Stroke(mesh,Vector2.Lerp(a,b,.63f),Vector2.Lerp(a,b,.86f),3,glint);
        }
        Vector2 knot=Wrap(.008f,.85f),turn=Wrap(.025f,.92f),tip=Wrap(.044f,.82f);
        Stroke(mesh,knot,turn,10,shade);
        Stroke(mesh,turn,tip,10,shade);
        Stroke(mesh,knot,turn,6,red);
        Stroke(mesh,turn,tip,6,red);
        Oval(mesh,knot,14,12,shade);
        Oval(mesh,knot,12,10,red);
        Stroke(mesh,knot+new Vector2(-7,-2),knot+new Vector2(4,7),3,glint);
    }

    void SplitLine(VertexHelper mesh, Rect r)
    {
        if (Progress.TiedEnd!=0) RedBinding(mesh,r,Progress.TiedEnd);
        float guide = Progress.GuideY;
        Color cue = Progress.CanFinishSplit ? new Color32(172, 246, 159, 255)
            : Progress.SplittingStroke && !Progress.SplitOnTrack ? Warning : Flax;
        Vector2 a = At(r, .024f, guide), b = At(r, 1, guide);
        Stroke(mesh, a, b, 10, new Color(1, .92f, .63f, .11f));
        Stroke(mesh, a, b, 2, Flax);
        for (int i = 0; i < 2; i++)
        {
            Vector2 p = i == 0 ? a : b;
            if (GuideSplit && (!Progress.SplittingStroke || (i == 1) == (Progress.SplitStart < .5f)))
            {
                Oval(mesh, p, 31, 31, new Color(1f, .82f, .19f, .55f));
                Oval(mesh, p, 22, 22, cue);
            }
            Oval(mesh, p, 11, 11, Umber);
            Oval(mesh, p, 9, 9, cue);
            Oval(mesh, p, 5, 5, Walnut);
        }
        if (!Progress.SplittingStroke) return;
        Vector2 from = At(r, Progress.SplitStart, startHeight);
        Vector2 tip = At(r, Progress.SplitTip, Mathf.Clamp01(cut.y));
        float length = Mathf.Abs(tip.x - from.x);
        int count = Mathf.Max(1, Mathf.CeilToInt(length / 13f));
        float sign = Mathf.Sign(tip.x - from.x);
        Vector2 prev = from;
        for (int i = 1; i <= count; i++)
        {
            Vector2 p = tip;
            if (i < count)
            {
                p.x = from.x + 13 * i * sign;
                p.y = r.y + trace[Column((p.x - r.x) / r.width)] * r.height + Noise(i + 14) * 4 - 2;
            }
            Stroke(mesh, prev, p, 11, Umber);
            Stroke(mesh, prev + Vector2.up * 4, p + Vector2.up * 4, 3, Core);
            Stroke(mesh, prev - Vector2.up * 4, p - Vector2.up * 4, 2, cue);
            if (i % 4 == 0)
            {
                Vector2 spur = prev + new Vector2(-sign * (18 + 21 * Noise(i)), i % 8 == 0 ? 10 : -10);
                Facet(mesh, prev, spur, spur, prev + Vector2.up * 4, Core);
            }
            prev = p;
        }
        for (int i = -2; i <= 2; i++)
        {
            var end = tip + new Vector2(-sign * (13 + Mathf.Repeat(length + i * 7, 22)), i * 10);
            Stroke(mesh, tip, end, 1.8f, cue);
        }
        if (Progress.CanFinishSplit)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                Vector2 p = end < 0 ? a : b;
                Oval(mesh, p, 16, 16, Umber);
                Oval(mesh, p, 13, 13, new Color32(91, 190, 107, 255));
                Stroke(mesh, p + new Vector2(-7, 0), p + new Vector2(-2, -5), 3, Flax);
                Stroke(mesh, p + new Vector2(-2, -5), p + new Vector2(7, 5), 3, Flax);
            }
        }
    }

    void FourSlats(VertexHelper mesh, Rect r, bool spotted)
    {
        float t = Mathf.Clamp01(splitAge / SplitDuration);
        float spring = Mathf.Sin(t * Mathf.PI);
        float lift = Mathf.SmoothStep(0, 1, t) + .22f * spring;
        for (int i = 0; i < 4; i++)
        {
            float h = r.height / 4f;
            var part = new Rect(r.x + ((i & 1) == 0 ? -1 : 1) * (5 + 11 * spring) * lift,
                r.y + h * i + (i - 1.5f) * 14 * lift, r.width, h - 5 * lift);
            Box(mesh, new Rect(part.x + 3, part.y - 8, part.width, part.height), Cast);
            Wash(mesh, new Rect(part.x, part.y - 6, part.width, 6), BronzeWood, Core);
            Culm(mesh, part, spotted);
            Facet(mesh, part.min - new Vector2(0, 6), At(part, 0, 1), At(part, 0, 1) + new Vector2(8, -2),
                part.min + new Vector2(9, -2), Honey, Flax);
        }
        if (t >= 1) return;
        for (int i = 0; i < 38; i++)
        {
            Vector2 a = At(r, Noise(i), .25f * (i % 3 + 1));
            a += new Vector2((Noise(i + 19) - .5f) * 90, (Noise(i * 3) - .5f) * 150) * t;
            Stroke(mesh, a, a + new Vector2(23, i % 5 - 2) * (1 - t), 2.5f, Flax);
        }
    }

    void Shave(VertexHelper mesh, Rect r, bool spotted)
    {
        Box(mesh, new Rect(r.x + 5, r.y - 13, r.width + 3, r.height + 7), Cast);
        Wash(mesh, new Rect(r.x, r.y - 9, r.width, r.height + 9), BronzeWood, Core);
        Wash(mesh, r, new Color32(215, 167, 91, 255), new Color32(255, 237, 179, 255));

        // Each cut spans the actual rounded input cells. Group untouched runs to avoid
        // a visible checkerboard. The feathered fibres stay inside unpeeled material.
        const int rows = BambooCraftProgress.Rows, cols = BambooCraftProgress.Columns;
        for (int y = 0; y < rows; y++)
        {
            float lo = Mathf.Max(0, (y - .5f) / (rows - 1));
            float hi = Mathf.Min(1, (y + .5f) / (rows - 1));
            for (int x = 0; x < cols;)
            {
                if (Progress.IsRemoved(x, y)) { x++; continue; }
                int start = x;
                while (x < cols && !Progress.IsRemoved(x, y)) x++;
                float left = Mathf.Max(0, (start - .5f) / (cols - 1));
                float right = Mathf.Min(1, (x - .5f) / (cols - 1));
                float inset = Mathf.Min((right - left) * r.width * .25f, 6);
                Vector2 a = At(r, left, lo), b = At(r, left, hi);
                Vector2 c = At(r, right, hi), d = At(r, right, lo);
                if (start > 0) b.x += inset;
                if (x < cols) d.x -= inset;
                Facet(mesh, a, b, c, d, Bark(lo, spotted), Bark(hi, spotted));
                if (start > 0) Stroke(mesh, a, b, 1.5f, Umber);
                if (x < cols) Stroke(mesh, c, d, 1.5f, Umber);
                for (int i = 1; i <= 3; i++)
                {
                    float t = i * .25f;
                    float w = inset * (i % 2 == 0 ? 1.45f : .78f);
                    var l = Vector2.Lerp(a, b, t);
                    var q = Vector2.Lerp(d, c, t);
                    Color fiber = Bark(Mathf.Lerp(lo, hi, t), spotted);
                    if (start > 0) Stroke(mesh, l, l - Vector2.right * w, 1.8f, fiber);
                    if (x < cols) Stroke(mesh, q, q + Vector2.right * w, 1.8f, fiber);
                }
            }
        }
        if (spotted)
            for (int i = 0; i < 72; i++)
            {
                int x = (i * 31) % (cols - 2) + 1, y = (i * 13 + i / 3) % (rows - 2) + 1;
                if (!Progress.IsRemoved(x, y))
                    Oval(mesh, At(r, x / (float)(cols - 1), y / (float)(rows - 1)),
                        5, 3, new Color(.22f, .09f, .21f, .56f), 10);
            }
        Fibres(mesh, r, 1.25f);
        if (GuideSplit && Progress.ScrapingRoundsCompleted == 0 && Progress.Coverage < .25f)
        {
            Color highlight = new Color32(255, 225, 122, 255);
            Stroke(mesh, At(r,0,0), At(r,1,0), 5, highlight);
            Stroke(mesh, At(r,0,1), At(r,1,1), 5, highlight);
        }
        // Show the full contact width at the ends of each joint. Leave the skin visible through it.
        for (int n = 0; n < BambooCraftProgress.Nodes.Length; n++)
        {
            float node = BambooCraftProgress.Nodes[n];
            float x = At(r, node, 0).x;
            float w = r.width * .014f;
            bool next = n == approachingNode;
            for (int j = -1; j <= 1; j += 2)
            {
                float y = r.center.y + r.height * j * .5f;
                float h = next ? 17 : 11;
                Box(mesh, new Rect(x-w-2, y + (j < 0 ? -h : 0), 2*w+4, h), Walnut);
                Stroke(mesh, new Vector2(x-w, y+h*.5f*j), new Vector2(x+w, y+h*.5f*j), h - 6, next ? Flax : Honey);
            }
            Box(mesh, new Rect(x-w, r.y, 2*w, r.height), new Color(.48f, .24f, .1f, .19f));
            Stroke(mesh, new Vector2(x-w, r.y), new Vector2(x-w, r.yMax), next ? 5 : 2.5f, new Color(1,.93f,.69f,next ? .95f : .59f));
            Stroke(mesh, new Vector2(x+w, r.y), new Vector2(x+w, r.yMax), 2, Cast);
        }
        if (dragging && Progress.Stage == BambooCraftProgress.Step.Scraping && BambooCraftProgress.Inside(cut))
        {
            // Short edge shadows show exactly which rows are under the knife.
            int row = Mathf.RoundToInt(cut.y * (rows - 1));
            float half = Progress.LayBladeFlat ? 2.5f : 1.5f;
            float lo = Mathf.Clamp01((row - half) / (rows - 1));
            float hi = Mathf.Clamp01((row + half) / (rows - 1));
            float x = Mathf.Round(cut.x * (cols - 1)) / (cols - 1);
            for (int side = -1; side <= 1; side += 2)
            {
                var a = At(r, Mathf.Clamp01(x + side * 2.5f / (cols - 1)), lo);
                var b = At(r, Mathf.Clamp01(x + side * 2.5f / (cols - 1)), hi);
                Stroke(mesh, a, b, 6, Cast);
                Stroke(mesh, a, b, 2, Progress.LayBladeFlat ? Core : Flax);
            }
        }
        for (int i = 0; i < visibleScars; i++)
        {
            Vector2 p = Progress.Scars[i];
            var a = At(r, p.x - .03f, Mathf.Max(0, p.y - .04f));
            var b = At(r, p.x + .04f, Mathf.Min(1, p.y + .036f));
            Stroke(mesh, a - Vector2.up * 2, b, 5, Core);
            Stroke(mesh, a, b, 3, Scar);
            Stroke(mesh, Vector2.Lerp(a, b, .38f), b - new Vector2(12, 8), 1.6f, Scar);
        }
        Stroke(mesh, r.min, At(r, 1, 0), 2, Umber);
        Stroke(mesh, At(r, 0, 1), r.max, 2, Umber);
        Stroke(mesh, r.min, At(r, 0, 1), 2, Umber);
        Stroke(mesh, At(r, 1, 0), r.max, 2, Umber);
    }

    void Flecks(VertexHelper mesh, Vector2 p)
    {
        float t = Mathf.Clamp01(sparkAge / SparkDuration);
        Color lit = damaged ? Warning : Flax;
        lit.a = 1 - t * t;
        for (int i = 0; i < 11; i++)
        {
            float a = i * Mathf.PI * 2 / 11;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 q = p + d * (9 + t * (22 + 37 * Noise(i))) - Vector2.up * 24 * (t * t);
            Stroke(mesh, q, q + d * (12 - t * 9), i % 3 + 1.2f, lit);
        }
    }
}
