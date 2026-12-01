using System;
using UnityEngine;

public sealed partial class CurtainPatternDraft
{
    [Serializable]
    public sealed class PassSnapshot
    {
        public Vector2 Shuttle;
        public CrossingResult[] Crossings;
        public int CheckedCrossings, CheckedSamples, AlignedSamples;
    }

    [Serializable]
    public sealed class Snapshot
    {
        public CurtainPatternKind Kind;
        public int CompletedRows;
        public PassSnapshot[] Passes;
    }

    public Snapshot CaptureSnapshot()
    {
        var data = new Snapshot { Kind = Kind, CompletedRows = CompletedRows, Passes = new PassSnapshot[RowCount] };
        for (int i = 0; i < RowCount; i++)
        {
            Pass p = passes[i];
            data.Passes[i] = new PassSnapshot { Shuttle = p.Shuttle, Crossings = (CrossingResult[])p.Crossings.Clone(),
                CheckedCrossings = p.CheckedCrossings, CheckedSamples = p.CheckedSamples, AlignedSamples = p.AlignedSamples };
        }
        return data;
    }

    public static CurtainPatternDraft RestoreSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null, "pattern");
        SnapshotGuard.Range(data.CompletedRows, 0, RowCount, "pattern rows");
        SnapshotGuard.Length(data.Passes, RowCount, "pattern passes");
        var draft = new CurtainPatternDraft(data.Kind);
        for (int i = 0; i < RowCount; i++)
        {
            PassSnapshot p = data.Passes[i];
            SnapshotGuard.Require(p != null, "pattern pass");
            SnapshotGuard.Length(p.Crossings, CrossingsPerRow, "crossings");
            SnapshotGuard.Range(p.CheckedCrossings, 0, CrossingsPerRow, "checked crossings");
            SnapshotGuard.Range(p.CheckedSamples, 0, SamplesPerRow, "checked samples");
            SnapshotGuard.Range(p.AlignedSamples, 0, p.CheckedSamples, "aligned samples");
            SnapshotGuard.Require(p.Shuttle.x >= 0 && p.Shuttle.x <= 1 && p.Shuttle.y >= 0 && p.Shuttle.y <= 1, "shuttle");
            for (int c = 0; c < CrossingsPerRow; c++)
            {
                SnapshotGuard.EnumValue(p.Crossings[c]);
                SnapshotGuard.Require(c < p.CheckedCrossings ? p.Crossings[c] != CrossingResult.Pending : p.Crossings[c] == CrossingResult.Pending, "crossing progress");
            }
            SnapshotGuard.Require(i >= data.CompletedRows || (p.Shuttle.x == 1 && p.CheckedCrossings == CrossingsPerRow && p.CheckedSamples == SamplesPerRow), "completed row");
            Pass target = draft.passes[i];
            target.Shuttle = p.Shuttle;
            Array.Copy(p.Crossings, target.Crossings, CrossingsPerRow);
            target.CheckedCrossings = p.CheckedCrossings;
            target.CheckedSamples = p.CheckedSamples;
            target.AlignedSamples = p.AlignedSamples;
        }
        draft.CompletedRows = data.CompletedRows;
        // Mouse ownership and grip offset belong to the view, never to a saved session.
        draft.IsGripped = false;
        return draft;
    }
}

public sealed partial class VermilionTrimDraft
{
    [Serializable]
    public sealed class Snapshot { public CurtainEdgeStyle Style; public int LaidSteps; }

    public Snapshot CaptureSnapshot() => new() { Style = Style, LaidSteps = LaidSteps };

    public static VermilionTrimDraft RestoreSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null, "trim");
        SnapshotGuard.Range(data.LaidSteps, 0, TotalSteps, "trim steps");
        var draft = new VermilionTrimDraft(data.Style) { LaidSteps = data.LaidSteps };
        draft.previous = draft.Front;
        return draft;
    }
}

public sealed partial class PaperInspectionRound
{
    [Serializable]
    public sealed class SampleSnapshot { public Condition Defect; public Vector2 Position; public float Slant; }

    [Serializable]
    public sealed class Snapshot
    {
        public SampleSnapshot[] Sheets;
        public int Inspected, Correct;
        public Condition LastCondition;
        public bool LastCorrect;
    }

    // Restoration deliberately bypasses the constructor that randomizes the papers.
    PaperInspectionRound(bool restoring) { }

    public Snapshot CaptureSnapshot()
    {
        var data = new Snapshot { Sheets = new SampleSnapshot[SheetCount], Inspected = Inspected, Correct = Correct,
            LastCondition = LastCondition, LastCorrect = LastCorrect };
        for (int i = 0; i < sheets.Length; i++)
            data.Sheets[i] = new SampleSnapshot { Defect = sheets[i].Defect, Position = sheets[i].Position, Slant = sheets[i].Slant };
        return data;
    }

    public static PaperInspectionRound RestoreSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null, "inspection");
        SnapshotGuard.Length(data.Sheets, SheetCount, "inspection sheets");
        SnapshotGuard.Range(data.Inspected, 0, SheetCount, "inspected");
        SnapshotGuard.Range(data.Correct, 0, data.Inspected, "correct");
        SnapshotGuard.EnumValue(data.LastCondition);
        var round = new PaperInspectionRound(true) { Inspected = data.Inspected, Correct = data.Correct,
            LastCondition = data.LastCondition, LastCorrect = data.LastCorrect };
        for (int i = 0; i < SheetCount; i++)
        {
            SampleSnapshot s = data.Sheets[i];
            SnapshotGuard.Require(s != null, "paper");
            SnapshotGuard.EnumValue(s.Defect);
            SnapshotGuard.Require(s.Position.x >= 0 && s.Position.x <= 1 && s.Position.y >= 0 && s.Position.y <= 1, "paper position");
            SnapshotGuard.Finite(s.Slant, "paper slant");
            round.sheets[i] = new Sample(s.Defect, s.Position, s.Slant);
        }
        return round;
    }
}
