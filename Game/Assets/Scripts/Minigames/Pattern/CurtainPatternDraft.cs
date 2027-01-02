using System;
using UnityEngine;

public enum CurtainPatternKind { None, Turtle, SingleThread, DoubleThread, Ribbed, TiedFlower }

/// <summary>Records the shuttle position and the fixed scoring points on each pass.</summary>
public sealed partial class CurtainPatternDraft
{
    public enum CrossingResult { Pending, Correct, Wrong }

    public const int RowCount = 3;
    public const int CrossingsPerRow = 4;
    public const int SamplesPerRow = 8;
    internal const float PrecisionHalfWidth = .115f;
    const float GripReach = .052f;
    const float GripHeight = .24f;
    const float EndOfPass = .998f;

    sealed class Pass
    {
        public Vector2 Shuttle;
        public readonly CrossingResult[] Crossings = new CrossingResult[CrossingsPerRow];
        public int CheckedCrossings;
        public int CheckedSamples;
        public int AlignedSamples;

        public void Reset(Vector2 start)
        {
            Shuttle = start;
            Array.Clear(Crossings, 0, Crossings.Length);
            CheckedCrossings = CheckedSamples = AlignedSamples = 0;
        }
    }

    readonly CurtainPatternDesign design;
    readonly Pass[] passes = { new(), new(), new() };
    Vector2 gripOffset;

    public CurtainPatternKind Kind { get; }
    public int CompletedRows { get; private set; }
    public bool CanConfirm => CompletedRows == RowCount;
    public bool CanRedo => CompletedRows > 0 || passes[0].Shuttle.x > 0f;
    public bool IsGripped { get; private set; }
    public Vector2 Shuttle => passes[Mathf.Min(CompletedRows, RowCount - 1)].Shuttle;

    public int ThreadingScore
    {
        get
        {
            int correct = 0;
            foreach (Pass pass in passes)
                foreach (CrossingResult crossing in pass.Crossings)
                    if (crossing == CrossingResult.Correct)
                        correct++;
            return correct * 5;
        }
    }

    public int AlignmentScore => 40 * (passes[0].AlignedSamples + passes[1].AlignedSamples + passes[2].AlignedSamples)
        / (RowCount * SamplesPerRow);
    public int Score => ThreadingScore + AlignmentScore;
    public WorkshopOrder.QualityGrade Grade => Score switch
    {
        >= 96 => WorkshopOrder.QualityGrade.S,
        >= 90 => WorkshopOrder.QualityGrade.A,
        >= 75 => WorkshopOrder.QualityGrade.B,
        >= 60 => WorkshopOrder.QualityGrade.C,
        _ => WorkshopOrder.QualityGrade.D
    };

    public CurtainPatternDraft(CurtainPatternKind kind)
    {
        design = CurtainPatternDesign.Get(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));
        Kind = kind;
        for (int row = 0; row < passes.Length; row++)
            passes[row].Shuttle = GuidePosition(row, 0f);
    }

    public static float CrossingProgress(int crossing) => (crossing + 1f) / (CrossingsPerRow + 1);
    static float SampleProgress(int sample) => (sample + 1f) / (SamplesPerRow + 1);
    public Vector2 GuidePosition(int row, float progress) => new(progress, design.GuideHeight(row, progress));
    public bool GoesUnder(int row, int crossing) => design.GoesUnder(row, crossing);
    public CrossingResult ResultAt(int row, int crossing) => passes[row].Crossings[crossing];
    public int CheckedCrossings(int row) => passes[row].CheckedCrossings;
    public float WorkedFraction(int row) => passes[row].Shuttle.x;

    public int Forward => CanConfirm ? 0 : CurtainPatternDesign.IsReverse(CompletedRows) ? -1 : 1;
    internal bool MissedLast => !CanConfirm && CheckedCrossings(CompletedRows) > 0 &&
        ResultAt(CompletedRows, CheckedCrossings(CompletedRows) - 1) == CrossingResult.Wrong;
    internal string RowHint => Kind switch
    {
        CurtainPatternKind.SingleThread => "单丝路，一上一下，隔一根就换层。",
        CurtainPatternKind.DoubleThread => "双丝路，先跨两根，再从下面连穿两根。",
        CurtainPatternKind.Ribbed => CompletedRows == 1
            ? "回梭从下起，连穿两根再往上跨。" : "两上一组，两下一组。",
        _ => GoesUnder(Mathf.Min(CompletedRows, RowCount - 1), 0)
            ? "两头从下穿，中间两针从上跨。" : "两头从上跨，中间两针从下穿。"
    };

    internal bool PupilUnder(bool steadied, bool under)
    {
        if (CanConfirm || CompletedRows == 0) return under;
        int next = Mathf.Min(CheckedCrossings(CompletedRows), CrossingsPerRow - 1);
        bool copied = GoesUnder(0, next);
        return steadied && copied != GoesUnder(CompletedRows, next) ? under : copied;
    }

    // A smooth pass builds momentum. Resist the shuttle just before the wrong
    // layer would catch and briefly after a miss, so the player can back up.
    // No new saved state: direction, knot results and progress determine speed.
    internal float ForwardSpeed(bool under)
    {
        if (CanConfirm) return 0f;
        int row = CompletedRows;
        Pass pass = passes[row];
        int next = pass.CheckedCrossings;
        float x = pass.Shuttle.x;
        int run = 0;
        while (run < next && pass.Crossings[next - 1 - run] == CrossingResult.Correct) ++run;
        float pace = .26f + .045f * row + .0375f * run;
        if (next == CrossingsPerRow) pace += .10f;
        if (MissedLast)
            pace *= Mathf.Lerp(.42f, 1f, Mathf.InverseLerp(.025f, .09f, x - CrossingProgress(next - 1)));
        if (next < CrossingsPerRow && under != GoesUnder(row, next))
        {
            float approach = Mathf.InverseLerp(.012f, row == 0 ? .12f : .08f, CrossingProgress(next) - x);
            pace *= Mathf.Lerp(.42f, 1f, approach);
        }
        return pace;
    }

    /// <param name="pointer">Position relative to the active row, with X in the direction of travel.</param>
    public bool TryGrip(Vector2 pointer)
    {
        if (CanConfirm || IsGripped)
            return false;
        Vector2 offset = Shuttle - pointer;
        if (Mathf.Abs(offset.x) > GripReach || Mathf.Abs(offset.y) > GripHeight)
            return false;
        gripOffset = offset;
        IsGripped = true;
        return true;
    }

    public bool Drag(Vector2 pointer, bool under)
    {
        if (!IsGripped)
            return false;
        int row = CompletedRows;
        Pass pass = passes[row];
        Vector2 from = pass.Shuttle;
        Vector2 to = pointer + gripOffset;
        if (to.y < 0f || to.y > 1f)
        {
            Release();
            return false;
        }
        if (to.x < from.x || to == from)
            return false;

        // Stop at the clamp and score each fixed position crossed by this segment.
        if (to.x > 1f)
            to = Vector2.LerpUnclamped(from, to, (1f - from.x) / (to.x - from.x));
        if (to.x >= EndOfPass)
            to.x = 1f;
        while (pass.CheckedCrossings < CrossingsPerRow && CrossingProgress(pass.CheckedCrossings) <= to.x)
        {
            int crossing = pass.CheckedCrossings++;
            pass.Crossings[crossing] = under == GoesUnder(row, crossing) ? CrossingResult.Correct : CrossingResult.Wrong;
        }
        while (pass.CheckedSamples < SamplesPerRow && SampleProgress(pass.CheckedSamples) <= to.x)
        {
            float progress = SampleProgress(pass.CheckedSamples++);
            float height = Mathf.LerpUnclamped(from.y, to.y, (progress - from.x) / (to.x - from.x));
            if (Mathf.Abs(height - design.GuideHeight(row, progress)) <= PrecisionHalfWidth)
                pass.AlignedSamples++;
        }
        pass.Shuttle = to;
        if (to.x == 1f)
        {
            CompletedRows++;
            Release();
        }
        return true;
    }

    // Direction is in screen space, while a saved pass always runs from 0 to 1.
    // Backing up unpicks only the crossings actually traversed in this row.
    public bool MoveShuttle(int direction, float seconds, bool under)
    {
        if (CanConfirm || direction == 0 || seconds <= 0f)
        {
            Release();
            return false;
        }
        int row = CompletedRows;
        var pass = passes[row];
        int forward = Forward;
        float step = Mathf.Min(.04f, seconds * (direction == forward ? ForwardSpeed(under) : .36f));
        if (direction != forward)
        {
            Release();
            if (pass.Shuttle.x <= 0f) return false;
            float x = Mathf.Max(0, pass.Shuttle.x - step);
            while (pass.CheckedCrossings > 0 && CrossingProgress(pass.CheckedCrossings - 1) > x)
                pass.Crossings[--pass.CheckedCrossings] = CrossingResult.Pending;
            while (pass.CheckedSamples > 0 && SampleProgress(pass.CheckedSamples - 1) > x)
                pass.CheckedSamples--;
            pass.AlignedSamples = Mathf.Min(pass.AlignedSamples, pass.CheckedSamples);
            pass.Shuttle = GuidePosition(row, x);
            return true;
        }
        if (!IsGripped) TryGrip(Shuttle);
        return Drag(GuidePosition(row, Mathf.Min(1f, pass.Shuttle.x + step)), under);
    }

    public void Release() => IsGripped = false;

    /// <summary>Keep hold of Ailin's shuttle while it moves. Wider than a normal grip.</summary>
    public bool TrySteady(Vector2 pointer)
    {
        if (CanConfirm || CompletedRows == 0)
            return false;
        Vector2 offset = Shuttle - pointer;
        if (Mathf.Abs(offset.x) > .16f || Mathf.Abs(offset.y) > .32f)
        {
            Release();
            return false;
        }
        if (!IsGripped)
        {
            gripOffset = Vector2.zero;
            IsGripped = true;
        }
        return true;
    }

    /// <summary>Move her shuttle forward along the row. Off the guide she drifts and misses the line.</summary>
    public void GlideLesson(float targetX, bool under, bool onGuide)
    {
        if (CanConfirm || CompletedRows == 0)
            return;
        int row = CompletedRows;
        targetX = Mathf.Clamp(Mathf.Max(targetX, Shuttle.x), 0f, 1f);
        if (targetX <= Shuttle.x + .0001f)
            return;
        if (!IsGripped && !TryGrip(Shuttle))
            return;
        gripOffset = Vector2.zero;
        Vector2 dest = GuidePosition(row, targetX);
        if (!onGuide)
            dest.y = Mathf.Clamp(dest.y + .22f, .02f, .98f);
        Drag(dest, under);
    }

    /// <summary>Ailin advances one crossing along the guide using the instruction she was just given.</summary>
    public bool TeachCrossing(bool under)
    {
        if (CanConfirm || IsGripped || CompletedRows == 0)
            return false;
        int row = CompletedRows;
        int crossing = passes[row].CheckedCrossings;
        if (crossing >= CrossingsPerRow)
            return false;
        float target = crossing == CrossingsPerRow - 1 ? 1f : CrossingProgress(crossing) + .012f;
        if (!TryGrip(Shuttle))
            return false;
        float start = Shuttle.x;
        const int steps = 16;
        for (int step = 1; step <= steps; step++)
        {
            float progress = Mathf.Lerp(start, target, step / (float)steps);
            if (Drag(GuidePosition(row, progress), under))
                continue;
            Release();
            return CompletedRows != row || passes[row].CheckedCrossings > crossing;
        }
        Release();
        return true;
    }

    public bool RedoRow()
    {
        if (!CanRedo)
            return false;
        Release();
        if (CanConfirm || Shuttle.x == 0f)
            CompletedRows--;
        passes[CompletedRows].Reset(GuidePosition(CompletedRows, 0f));
        return true;
    }
}
