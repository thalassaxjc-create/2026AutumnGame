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
    public sealed class FlightSnapshot
    {
        public float[] Heights;
        public float Time, Velocity, ImpactY;
        public bool Flying;
        public GateHit Hit;
        public int CenterHits, Grazes, Streak, DamagedRods;
    }

    [Serializable]
    public sealed class Snapshot
    {
        public Step Stage;
        public bool UpgradedKnife, HasDrawingComb, PairedDraw;
        public int Splits;
        public int TiedEnd;
        public int RoughCount;
        public int FineCount;
        public int DefectiveCount;
        public int FinishedInBatch;
        public int? BatchRejects;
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
        public FlightSnapshot Flight;
        // Retained for the original save format, which requires both keys.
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
        TiedEnd = TiedEnd,
        RoughCount = RoughCount,
        FineCount = FineCount,
        DefectiveCount = DefectiveCount,
        FinishedInBatch = FinishedInBatch,
            BatchRejects = BatchRejects,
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
        Flight = GatePassCount < WideGates ? null : EncodeFeed(),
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
        bool oldGates = data.GatePassCount == 1 || data.GatePassCount == FinishingGroups;
        SnapshotGuard.Require(oldGates || data.GatePassCount == WideGates || data.GatePassCount == StandardGates, "gate pass count");
        SnapshotGuard.Require(oldGates == (data.Flight == null), "gate course");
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
        SnapshotGuard.Range(data.TiedEnd, -1, 1, "TiedEnd");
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
        craft.TiedEnd = data.TiedEnd;
        craft.RoughCount = data.RoughCount;
        craft.FineCount = data.FineCount;
        craft.DefectiveCount = data.DefectiveCount;
        craft.FinishedInBatch = data.FinishedInBatch;
        bool drawing = data.Stage == Step.Drawing || data.Stage == Step.DrawingReady || data.Stage == Step.CraftFinished;
        int limit = drawing ? ThreadsPerBatch : PiecesPerBatch;
        craft.BatchRejects = data.BatchRejects ?? (drawing ? Mathf.Min(data.DefectiveThreadCount, data.DrawingGroupsCompleted * RodsPerGroup)
            : Mathf.Min(data.FinishedInBatch, data.DefectiveCount));
        SnapshotGuard.Range(craft.BatchRejects, 0, limit, "batch rejects");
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
        craft.RestoreFlight(data.Flight);
        craft.CancelStroke();
        craft.Revision++;
        return craft;
    }

    // Old saves use elapsed flight time. Keep conversion at the serialization
    // boundary so the amount already cut is never awarded twice.
    const float LegacyTipX = .29f;
    static float CrossingTime(float n) => 2f * n / (.57f + Mathf.Sqrt(.57f * .57f + .06f * n));
    FlightSnapshot EncodeFeed()
    {
        var heights = new float[StandardGates];
        Array.Fill(heights, GateHeight);
        float position = GatesCompleted == GatePassCount ? GatePassCount :
            Mathf.Clamp(FeedProgress * GatePassCount, GatesCompleted, GatesCompleted + .99999f);
        return new FlightSnapshot
        {
            Heights = heights, Time = CrossingTime(position) + (Stage == Step.GateResult ? HitAge : 0),
            Hit = LastHit, ImpactY = ImpactY, CenterHits = CenterHits,
            Grazes = Grazes, Streak = GateStreak, DamagedRods = LastDamagedRods
        };
    }

    void RestoreFlight(FlightSnapshot flight)
    {
        if (flight == null)
        {
            if (!IsGateStage) return;
            // An old standard packet paid out 50 rods, exactly three of six new
            // crossings. Keep its existing inventory, skip those crossings once.
            SnapshotGuard.Require(GatesCompleted < GatePassCount, "unfinished legacy packet");
            GatePassCount = GatePassCount == 1 ? WideGates : StandardGates;
            GatesCompleted *= 3;
            PerfectGates *= 3;
            FeedProgress = (float)GatesCompleted / GatePassCount;
            GateHeight = Mathf.Clamp(GateHeight, .25f, .75f);
            PieceY = .5f;
            PieceX = LegacyTipX;
            PieceTilt = 0;
            GateDamaged = false;
            Stage = Step.GatePassing;
            Message = FeedHint;
            return;
        }
        SnapshotGuard.Length(flight.Heights, StandardGates, "gate heights");
        SnapshotGuard.EnumValue(flight.Hit);
        SnapshotGuard.Range(flight.CenterHits, 0, PerfectGates, "center hits");
        SnapshotGuard.Range(flight.Grazes, 0, GatesCompleted - PerfectGates, "grazes");
        SnapshotGuard.Range(flight.Streak, 0, PerfectGates, "gate streak");
        SnapshotGuard.Range(flight.DamagedRods, 0, ThreadsPerBatch / WideGates, "gate damage");
        SnapshotGuard.Require(flight.Time >= 0 && flight.Time <= 11 && Mathf.Abs(flight.Velocity) <= 3 &&
            flight.ImpactY >= 0 && flight.ImpactY <= 1, "bamboo flight");
        for (int i = 0; i < flight.Heights.Length; i++)
        {
            SnapshotGuard.Finite(flight.Heights[i], "opening");
            if (IsGateStage && i < GatePassCount)
                SnapshotGuard.Require(flight.Heights[i] >= .25f && flight.Heights[i] <= .75f, "opening height");
        }
        if (IsGateStage)
        {
            bool final = Stage == Step.GateResult;
            SnapshotGuard.Require(final == (GatesCompleted == GatePassCount) &&
                flight.Time >= CrossingTime(GatesCompleted) &&
                (final || flight.Time < CrossingTime(GatesCompleted + 1)), "gate position");
            SnapshotGuard.Require(PieceY >= .045f && PieceY <= .955f && PieceX == LegacyTipX &&
                GateHeight == flight.Heights[Mathf.Min(GatesCompleted, GatePassCount - 1)], "gate target");
            SnapshotGuard.Require(RodCount + DefectiveRodCount == GatesCompleted * ThreadsPerBatch / GatePassCount &&
                goodRodOutputs[0] + goodRodOutputs[1] == RodCount, "gate rods");
        }
        if (IsGateStage)
        {
            float section = flight.Time * (.57f + .015f * flight.Time);
            FeedProgress = Stage == Step.GateResult ? 1 :
                Mathf.Clamp(section, GatesCompleted, GatesCompleted + .99999f) / GatePassCount;
            PieceY = .5f;
            PieceTilt = 0;
            if (Stage == Step.GatePassing) Message = FeedHint;
        }
        HitAge = Stage == Step.GateResult ? Mathf.Max(0,flight.Time-CrossingTime(GatesCompleted)) : 1;
        LastHit = flight.Hit;
        ImpactY = flight.ImpactY;
        CenterHits = flight.CenterHits;
        Grazes = flight.Grazes;
        GateStreak = flight.Streak;
        LastDamagedRods = flight.DamagedRods;
    }
}
