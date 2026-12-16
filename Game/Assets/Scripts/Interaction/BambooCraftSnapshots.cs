using System;
using UnityEngine;

public static partial class BambooCraftSession
{
    public static BambooCraftProgress.Snapshot CaptureSnapshot() => Current.CaptureSnapshot();
    public static void RestoreSnapshot(BambooCraftProgress.Snapshot data)
    {
        var restored = BambooCraftProgress.RestoreSnapshot(data);
        bool rebind = ReferenceEquals(WorkshopInventory.TrackedCraft, Current);
        Current = restored;
        if (rebind) WorkshopInventory.InstallRestored(restored, true);
    }
    internal static void InstallRestored(BambooCraftProgress craft) => Current = craft ?? throw new ArgumentNullException(nameof(craft));
}

public sealed partial class BambooCraftProgress
{
    [Serializable]
    public sealed class Snapshot
    {
        public Step Stage;
        public bool UpgradedKnife, HasDrawingComb, PairedDraw;
        public int Splits;
        public int RoughCount;
        public int FineCount;
        public int DefectiveCount;
        public int FinishedInBatch;
        public int ScrapingRoundsCompleted;
        public int Damage;
        public bool DrawNeedsRelease;
        public bool LastDefective;
        public string Message;
        public int InheritedDefectivePieces;
        public int GatePassCount;
        public int GatesCompleted;
        public int PerfectGates;
        public float GateHeight;
        public float PieceX;
        public float PieceY;
        public float PieceTilt;
        public bool GateDamaged;
        public int RodCount;
        public int DefectiveRodCount;
        public int ThreadCount;
        public int DefectiveThreadCount;
        public int DrawingGroupsCompleted;
        public float DrawProgress;
        public float Tension;
        public float DangerMin;
        public int DrawErrors;
        public float splitScoreSum;
        public float scrapeLength;
        public float unsafeLength;
        public float gateDelay;
        public float resultDelay;
        public float preFinishingAccuracy;
        public float dangerTimer;
        public float unsafePullTime;
        public int splitAttempts;
        public int removedCount;
        public int scrapingPieceCount;
        public int dangerPhase;
        public int drawingErrorsTotal;
        public int drawingDefectiveInput;
        public int spottedGoodThreads;
        public int spottedDefectiveThreads;
        public bool preparationCharged;
        public bool finishingCharged;
        public bool batchIsSpotted;
        public bool[] Removed;
        public int[] GoodRodOutputs;
        public Vector2[] Scars;
    }

    public Snapshot CaptureSnapshot() => new()
    {
        Stage = Stage,
        UpgradedKnife = UpgradedKnife,
            HasDrawingComb = HasDrawingComb,
            PairedDraw = pairedDraw,
        Splits = Splits,
        RoughCount = RoughCount,
        FineCount = FineCount,
        DefectiveCount = DefectiveCount,
        FinishedInBatch = FinishedInBatch,
        ScrapingRoundsCompleted = ScrapingRoundsCompleted,
        Damage = Damage,
        DrawNeedsRelease = DrawNeedsRelease,
        LastDefective = LastDefective,
        Message = Message,
        InheritedDefectivePieces = InheritedDefectivePieces,
        GatePassCount = GatePassCount,
        GatesCompleted = GatesCompleted,
        PerfectGates = PerfectGates,
        GateHeight = GateHeight,
        PieceX = PieceX,
        PieceY = PieceY,
        PieceTilt = PieceTilt,
        GateDamaged = GateDamaged,
        RodCount = RodCount,
        DefectiveRodCount = DefectiveRodCount,
        ThreadCount = ThreadCount,
        DefectiveThreadCount = DefectiveThreadCount,
        DrawingGroupsCompleted = DrawingGroupsCompleted,
        DrawProgress = DrawProgress,
        Tension = Tension,
        DangerMin = DangerMin,
        DrawErrors = DrawErrors,
        splitScoreSum = splitScoreSum,
        scrapeLength = scrapeLength,
        unsafeLength = unsafeLength,
        gateDelay = gateDelay,
        resultDelay = resultDelay,
        preFinishingAccuracy = preFinishingAccuracy,
        dangerTimer = dangerTimer,
        unsafePullTime = unsafePullTime,
        splitAttempts = splitAttempts,
        removedCount = removedCount,
        scrapingPieceCount = scrapingPieceCount,
        dangerPhase = dangerPhase,
        drawingErrorsTotal = drawingErrorsTotal,
        drawingDefectiveInput = drawingDefectiveInput,
        spottedGoodThreads = spottedGoodThreads,
        spottedDefectiveThreads = spottedDefectiveThreads,
        preparationCharged = preparationCharged,
        finishingCharged = finishingCharged,
        batchIsSpotted = batchIsSpotted,
        Removed = (bool[])removed.Clone(), GoodRodOutputs = (int[])goodRodOutputs.Clone(), Scars = scars.ToArray()
    };

    public static BambooCraftProgress RestoreSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null, "craft");
        SnapshotGuard.EnumValue(data.Stage);
        SnapshotGuard.Length(data.Removed, Columns * Rows, "removed grid");
        SnapshotGuard.Length(data.GoodRodOutputs, FinishingGroups, "rod outputs");
        SnapshotGuard.Require(data.Scars != null, "scars");
        int removedCells = 0;
        foreach (bool cell in data.Removed) if (cell) removedCells++;
        SnapshotGuard.Require(removedCells == data.removedCount, "removed count");
        SnapshotGuard.Require(data.GatePassCount == 1 || data.GatePassCount == FinishingGroups, "gate pass count");
        SnapshotGuard.Range(data.GatesCompleted, 0, data.GatePassCount, "gates completed");
        SnapshotGuard.Range(data.PerfectGates, 0, data.GatesCompleted, "perfect gates");
        SnapshotGuard.Range(data.DrawingGroupsCompleted, 0, FinishingGroups, "drawing groups");
        SnapshotGuard.Range(data.InheritedDefectivePieces, 0, PiecesPerBatch, "inherited defects");
        SnapshotGuard.Range(data.drawingDefectiveInput, 0, data.PairedDraw ? ThreadsPerBatch : RodsPerGroup, "drawing input");
        if (data.PairedDraw)
            SnapshotGuard.Require(data.HasDrawingComb && (data.DrawingGroupsCompleted == 0 ||
                data.DrawingGroupsCompleted == FinishingGroups), "double draw");
        SnapshotGuard.Range(data.dangerPhase, 0, 2, "danger phase");
        SnapshotGuard.Range(data.FinishedInBatch, 0, PiecesPerBatch, "batch pieces");
        SnapshotGuard.Require(data.DrawProgress >= 0 && data.DrawProgress <= 1 && data.Tension >= 0 && data.Tension <= 1, "drawing progress/tension");
        SnapshotGuard.Require(data.spottedGoodThreads <= data.ThreadCount && data.spottedDefectiveThreads <= data.DefectiveThreadCount, "spotted threads");
        SnapshotGuard.Range(data.Splits, 0, int.MaxValue, "Splits");
        SnapshotGuard.Range(data.RoughCount, 0, int.MaxValue, "RoughCount");
        SnapshotGuard.Range(data.FineCount, 0, int.MaxValue, "FineCount");
        SnapshotGuard.Range(data.DefectiveCount, 0, int.MaxValue, "DefectiveCount");
        SnapshotGuard.Range(data.FinishedInBatch, 0, int.MaxValue, "FinishedInBatch");
        SnapshotGuard.Range(data.ScrapingRoundsCompleted, 0, int.MaxValue, "ScrapingRoundsCompleted");
        SnapshotGuard.Range(data.Damage, 0, int.MaxValue, "Damage");
        SnapshotGuard.Range(data.InheritedDefectivePieces, 0, int.MaxValue, "InheritedDefectivePieces");
        SnapshotGuard.Range(data.GatePassCount, 0, int.MaxValue, "GatePassCount");
        SnapshotGuard.Range(data.GatesCompleted, 0, int.MaxValue, "GatesCompleted");
        SnapshotGuard.Range(data.PerfectGates, 0, int.MaxValue, "PerfectGates");
        SnapshotGuard.Finite(data.GateHeight, "GateHeight");
        SnapshotGuard.Finite(data.PieceX, "PieceX");
        SnapshotGuard.Finite(data.PieceY, "PieceY");
        SnapshotGuard.Finite(data.PieceTilt, "PieceTilt");
        SnapshotGuard.Range(data.RodCount, 0, int.MaxValue, "RodCount");
        SnapshotGuard.Range(data.DefectiveRodCount, 0, int.MaxValue, "DefectiveRodCount");
        SnapshotGuard.Range(data.ThreadCount, 0, int.MaxValue, "ThreadCount");
        SnapshotGuard.Range(data.DefectiveThreadCount, 0, int.MaxValue, "DefectiveThreadCount");
        SnapshotGuard.Range(data.DrawingGroupsCompleted, 0, int.MaxValue, "DrawingGroupsCompleted");
        SnapshotGuard.Finite(data.DrawProgress, "DrawProgress");
        SnapshotGuard.Finite(data.Tension, "Tension");
        SnapshotGuard.Finite(data.DangerMin, "DangerMin");
        SnapshotGuard.Range(data.DrawErrors, 0, int.MaxValue, "DrawErrors");
        SnapshotGuard.Finite(data.splitScoreSum, "splitScoreSum");
        SnapshotGuard.Finite(data.scrapeLength, "scrapeLength");
        SnapshotGuard.Finite(data.unsafeLength, "unsafeLength");
        SnapshotGuard.Finite(data.gateDelay, "gateDelay");
        SnapshotGuard.Finite(data.resultDelay, "resultDelay");
        SnapshotGuard.Finite(data.preFinishingAccuracy, "preFinishingAccuracy");
        SnapshotGuard.Finite(data.dangerTimer, "dangerTimer");
        SnapshotGuard.Finite(data.unsafePullTime, "unsafePullTime");
        SnapshotGuard.Range(data.splitAttempts, 0, int.MaxValue, "splitAttempts");
        SnapshotGuard.Range(data.removedCount, 0, int.MaxValue, "removedCount");
        SnapshotGuard.Range(data.scrapingPieceCount, 0, int.MaxValue, "scrapingPieceCount");
        SnapshotGuard.Range(data.dangerPhase, 0, int.MaxValue, "dangerPhase");
        SnapshotGuard.Range(data.drawingErrorsTotal, 0, int.MaxValue, "drawingErrorsTotal");
        SnapshotGuard.Range(data.drawingDefectiveInput, 0, int.MaxValue, "drawingDefectiveInput");
        SnapshotGuard.Range(data.spottedGoodThreads, 0, int.MaxValue, "spottedGoodThreads");
        SnapshotGuard.Range(data.spottedDefectiveThreads, 0, int.MaxValue, "spottedDefectiveThreads");
        foreach (int output in data.GoodRodOutputs) SnapshotGuard.Range(output, 0, ThreadsPerBatch, "rod output");
        foreach (Vector2 scar in data.Scars) { SnapshotGuard.Finite(scar.x, "scar x"); SnapshotGuard.Finite(scar.y, "scar y"); }
        var craft = new BambooCraftProgress();
        craft.Stage = data.Stage;
        craft.UpgradedKnife = data.UpgradedKnife;
        craft.HasDrawingComb = data.HasDrawingComb;
        craft.pairedDraw = data.PairedDraw;
        craft.Splits = data.Splits;
        craft.RoughCount = data.RoughCount;
        craft.FineCount = data.FineCount;
        craft.DefectiveCount = data.DefectiveCount;
        craft.FinishedInBatch = data.FinishedInBatch;
        craft.ScrapingRoundsCompleted = data.ScrapingRoundsCompleted;
        craft.Damage = data.Damage;
        craft.DrawNeedsRelease = data.DrawNeedsRelease;
        craft.LastDefective = data.LastDefective;
        craft.Message = data.Message;
        craft.InheritedDefectivePieces = data.InheritedDefectivePieces;
        craft.GatePassCount = data.GatePassCount;
        craft.GatesCompleted = data.GatesCompleted;
        craft.PerfectGates = data.PerfectGates;
        craft.GateHeight = data.GateHeight;
        craft.PieceX = data.PieceX;
        craft.PieceY = data.PieceY;
        craft.PieceTilt = data.PieceTilt;
        craft.GateDamaged = data.GateDamaged;
        craft.RodCount = data.RodCount;
        craft.DefectiveRodCount = data.DefectiveRodCount;
        craft.ThreadCount = data.ThreadCount;
        craft.DefectiveThreadCount = data.DefectiveThreadCount;
        craft.DrawingGroupsCompleted = data.DrawingGroupsCompleted;
        craft.DrawProgress = data.DrawProgress;
        craft.Tension = data.Tension;
        craft.DangerMin = data.DangerMin;
        craft.DrawErrors = data.DrawErrors;
        craft.splitScoreSum = data.splitScoreSum;
        craft.scrapeLength = data.scrapeLength;
        craft.unsafeLength = data.unsafeLength;
        craft.gateDelay = data.gateDelay;
        craft.resultDelay = data.resultDelay;
        craft.preFinishingAccuracy = data.preFinishingAccuracy;
        craft.dangerTimer = data.dangerTimer;
        craft.unsafePullTime = data.unsafePullTime;
        craft.splitAttempts = data.splitAttempts;
        craft.removedCount = data.removedCount;
        craft.scrapingPieceCount = data.scrapingPieceCount;
        craft.dangerPhase = data.dangerPhase;
        craft.drawingErrorsTotal = data.drawingErrorsTotal;
        craft.drawingDefectiveInput = data.drawingDefectiveInput;
        craft.spottedGoodThreads = data.spottedGoodThreads;
        craft.spottedDefectiveThreads = data.spottedDefectiveThreads;
        craft.preparationCharged = data.preparationCharged;
        craft.finishingCharged = data.finishingCharged;
        craft.batchIsSpotted = data.batchIsSpotted;
        Array.Copy(data.Removed, craft.removed, craft.removed.Length);
        Array.Copy(data.GoodRodOutputs, craft.goodRodOutputs, craft.goodRodOutputs.Length);
        craft.scars.AddRange(data.Scars);
        craft.CancelStroke();
        craft.Revision++;
        return craft;
    }
}
