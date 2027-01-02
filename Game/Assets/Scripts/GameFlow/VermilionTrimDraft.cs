using UnityEngine;

public enum CurtainEdgeStyle { None, VermilionJade, PaleBamboo, LacquerRusset, DarkBrown }

internal readonly struct CurtainEdgePalette
{
    internal readonly string Name;
    internal readonly string Description;
    internal readonly Color32 Face;
    internal readonly Color32 Frame;
    internal readonly Color32 Edge;
    internal readonly Color32 Highlight;

    static readonly CurtainEdgePalette[] Palettes =
    {
        new("素帘", "", new(230, 222, 195, 255), new(93, 65, 49, 255), default, default),
        new("朱边青", "浅青帘面 · 朱红绸边", new(167, 192, 157, 255), new(95, 67, 49, 255),
            new(158, 57, 42, 255), new(228, 138, 104, 255)),
        new("浅竹黄", "浅竹黄帘面 · 原木框", new(233, 209, 145, 255), new(163, 113, 66, 255),
            new(184, 136, 80, 255), new(242, 197, 132, 255)),
        new("棕红", "棕红帘面 · 深木框", new(161, 94, 68, 255), new(61, 37, 30, 255),
            new(85, 51, 39, 255), new(171, 109, 77, 255)),
        new("深褐", "浅竹黄帘面 · 靛蓝包边", new(230, 208, 145, 255), new(65, 44, 37, 255),
            new(44, 64, 116, 255), new(120, 151, 202, 255))
    };

    internal static readonly CurtainEdgeStyle[] Choices =
    {
        CurtainEdgeStyle.VermilionJade, CurtainEdgeStyle.PaleBamboo,
        CurtainEdgeStyle.LacquerRusset, CurtainEdgeStyle.DarkBrown
    };

    CurtainEdgePalette(string name, string description, Color32 face, Color32 frame, Color32 edge, Color32 highlight)
    {
        Name = name;
        Description = description;
        Face = face;
        Frame = frame;
        Edge = edge;
        Highlight = highlight;
    }

    internal static bool IsFinish(CurtainEdgeStyle style) => style > CurtainEdgeStyle.None && (int)style < Palettes.Length;
    internal static CurtainEdgePalette Get(CurtainEdgeStyle style) => Palettes[(int)style];
}

/// <summary>The roller lays each straight edge and then follows the rounded fold into the next side.</summary>
public sealed partial class VermilionTrimDraft
{
    public const int SideCount = 4;
    public const int SectionsPerSide = 8;
    public const int SectionsPerCorner = 6;
    public const int StepsPerSide = SectionsPerSide + SectionsPerCorner;
    public const int TotalSteps = SideCount * StepsPerSide;
    const float CornerRadius = .115f;
    const float StraightTolerance = .055f;
    const float CornerTolerance = .024f;
    const float GripReach = .055f;
    const float SlipReach = .116f;
    const float RestBeforeFold = .26f;

    static readonly Vector2[] Corners =
    {
        new(.055f, .945f), new(.945f, .945f), new(.945f, .055f), new(.055f, .055f)
    };

    Vector2 previous;
    Vector2 restPoint;
    float stillSeconds;
    float roll;

    public VermilionTrimDraft(CurtainEdgeStyle style = CurtainEdgeStyle.VermilionJade)
    {
        if (!CurtainEdgePalette.IsFinish(style))
            throw new System.ArgumentOutOfRangeException(nameof(style));
        Style = style;
    }

    public CurtainEdgeStyle Style { get; }
    public int LaidSteps { get; private set; }
    public int SealedCorners => LaidSteps / StepsPerSide;
    public int ActiveSide => Mathf.Min(SealedCorners, SideCount - 1);
    public bool Complete => LaidSteps == TotalSteps;
    public bool Turning => !Complete && LaidSteps % StepsPerSide >= SectionsPerSide;
    public bool Held { get; private set; }
    public Vector2 Front => GuidePoint(LaidSteps);
    public Vector2 Pointer => previous;
    internal bool Pressing => Turning && Held && stillSeconds >= RestBeforeFold;
    internal bool OffTrack => Held && !Pressing &&
        (previous - Roller).sqrMagnitude > GripReach * GripReach;
    // Fractional travel is only visual. Saves still contain exactly the last safe stitch.
    internal Vector2 Roller => Complete ? Front : Vector2.Lerp(Front, GuidePoint(LaidSteps + 1), roll);

    public static Vector2 EdgePosition(int side, float along)
    {
        Vector2 start = Corners[side], end = Corners[(side + 1) % SideCount];
        Vector2 inset = (end - start).normalized * CornerRadius;
        return Vector2.LerpUnclamped(start + inset, end - inset, along);
    }

    public static Vector2 CornerPosition(int side, float along)
    {
        Vector2 end = Corners[(side + 1) % SideCount];
        Vector2 incoming = (end - Corners[side]).normalized;
        Vector2 outgoing = (Corners[(side + 2) % SideCount] - end).normalized;
        float angle = along * Mathf.PI * .5f;
        Vector2 center = end + (outgoing - incoming) * CornerRadius;
        return center + (incoming * Mathf.Sin(angle) - outgoing * Mathf.Cos(angle)) * CornerRadius;
    }

    public static Vector2 GuidePoint(int step)
    {
        int side = step / StepsPerSide % SideCount;
        int segment = step % StepsPerSide;
        return segment <= SectionsPerSide ? EdgePosition(side, segment / (float)SectionsPerSide)
            : CornerPosition(side, (segment - SectionsPerSide) / (float)SectionsPerCorner);
    }

    public bool TryGrip(Vector2 pointer)
    {
        if (Complete || Held || (pointer - Front).sqrMagnitude > GripReach * GripReach &&
            (pointer - Roller).sqrMagnitude > GripReach * GripReach)
            return false;
        previous = restPoint = pointer;
        roll = stillSeconds = 0f;
        Held = true;
        return true;
    }

    public bool Drag(Vector2 pointer)
    {
        if (!Held)
            return false;
        if (Pressing && (pointer - restPoint).sqrMagnitude <= .0004f) return false;
        Vector2 motion = pointer - previous;
        float distanceSquared = motion.sqrMagnitude;
        if (distanceSquared < .00000001f)
            return false;

        int before = LaidSteps;
        float previousHit = 0f;
        while (!Complete)
        {
            // A straight sweep may span a whole side. At a bend keep the
            // pointer within reach of the last stitch before checking hits.
            // Otherwise the wider first fold can credit a stitch on a slip.
            if (Turning && (pointer - Front).sqrMagnitude > SlipReach * SlipReach)
                break;

            Vector2 checkpoint = GuidePoint(LaidSteps + 1);
            Vector2 direction = checkpoint - Front;
            if (Vector2.Dot(pointer - checkpoint, direction) < -.00001f)
                break;

            float hit = Mathf.Clamp(Vector2.Dot(checkpoint - previous, motion) / distanceSquared, previousHit, 1f);
            // The first fold gives a little more room to discover the curve.
            float tolerance = Turning ? CornerTolerance + (SealedCorners == 0 ? .007f : 0f) : StraightTolerance;
            if ((previous + motion * hit - checkpoint).sqrMagnitude > tolerance * tolerance)
                break;
            LaidSteps++;
            previousHit = hit;
        }

        previous = pointer;
        if (Complete || (pointer - Front).sqrMagnitude > SlipReach * SlipReach)
            Release();
        else
        {
            if (LaidSteps != before || (pointer - restPoint).sqrMagnitude > .000036f)
            {
                restPoint = pointer;
                stillSeconds = 0f;
            }
            if (!Pressing)
            {
                Vector2 segment = GuidePoint(LaidSteps + 1) - Front;
                roll = Mathf.Clamp01(Vector2.Dot(pointer - Front, segment) / segment.sqrMagnitude);
            }
        }
        return before != LaidSteps;
    }

    // Trace a corner freehand for speed, or leave the roller still on the fold
    // and press it down. Finishing a pressed fold lifts the roller for a new grip.
    internal bool PressFold(float seconds)
    {
        if (!Held || !Turning || seconds <= 0f) return false;
        if (!Pressing && (previous - Front).sqrMagnitude > GripReach * GripReach) return false;
        float dt = Mathf.Min(.1f, seconds);
        if (!Pressing)
        {
            float wait = Mathf.Min(dt, RestBeforeFold - stillSeconds);
            stillSeconds += wait;
            dt -= wait;
            if (!Pressing || dt <= 0f) return false;
        }
        int before = LaidSteps;
        Feed(dt, SectionsPerCorner / .72f);
        if (!Turning) Release();
        return LaidSteps != before;
    }

    // Side indices follow the guide clockwise: right, down, left, up.
    // A fold has to be pressed; holding one direction cannot turn a corner.
    internal bool RollWithKeys(int side, bool press, float seconds)
    {
        if (Held || Complete || seconds <= 0f || (Turning ? !press : side != ActiveSide))
            return false;
        int before = LaidSteps;
        Feed(Mathf.Min(seconds, .1f), Turning ? SectionsPerCorner / .62f
            : SectionsPerSide / (ActiveSide % 2 == 0 ? 1.14f : .86f));
        return before != LaidSteps;
    }

    void Feed(float seconds, float rate)
    {
        roll += seconds * rate;
        if (roll < 1f) return;
        roll -= 1f;
        LaidSteps++;
        int section = LaidSteps % StepsPerSide;
        if (section == 0 || section == SectionsPerSide) roll = 0f;
    }

    public void Release()
    {
        Held = false;
        roll = stillSeconds = 0f;
    }
}
