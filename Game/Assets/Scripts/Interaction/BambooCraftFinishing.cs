using System;
using UnityEngine;

/// <summary>后两环节的材料、刀孔与张力状态。仅工位打开时推进，不持有 Unity 原生资源。</summary>
public sealed partial class BambooCraftProgress
{
    public const int FinishingGroups = ScrapingRounds;
    public const int RodsPerPiece = 25;
    public const int RodsPerGroup = PiecesPerRound * RodsPerPiece;
    public const int ThreadsPerBatch = FinishingGroups * RodsPerGroup;
    public const float DrawingSeconds = 3.6f, RecoveryTension = .24f;
    readonly int[] goodRodOutputs = new int[FinishingGroups];
    float preFinishingAccuracy = 1;
    float dangerTimer, unsafePullTime;
    int dangerPhase, drawingErrorsTotal;
    int drawingDefectiveInput;
    // Freeze the size of a pull when rods leave the stock. Equipping the comb
    // between two half-batches must not double the yield of the second one.
    public bool HasDrawingComb { get; internal set; }
    bool pairedDraw;
    public int DrawingPassCount => pairedDraw ||
        (HasDrawingComb && DrawingGroupsCompleted == 0 && Stage == Step.DrawingReady) ? 1 : FinishingGroups;
    int DrawingYield => pairedDraw ? ThreadsPerBatch : RodsPerGroup;
    int spottedGoodThreads;
    int spottedDefectiveThreads;

    public bool IsFinishingStage => Stage == Step.GatePassing || Stage == Step.GateResult
        || Stage == Step.DrawingReady || Stage == Step.Drawing || Stage == Step.CraftFinished;
    public bool IsGateStage => Stage == Step.GatePassing || Stage == Step.GateResult;
    public int ProcessedPieceCount => FineCount + DefectiveCount;
    public int InheritedDefectivePieces { get; private set; }
    public int GatePassCount { get; private set; } = FinishingGroups;
    public int GatesCompleted { get; private set; }
    public int PerfectGates { get; private set; }
    public float GateHeight { get; private set; } = 0.5f;
    public float PieceX { get; private set; }
    public float PieceY { get; private set; } = 0.5f;
    public float PieceTilt { get; private set; }
    public bool GateDamaged { get; private set; }
    public int RodCount { get; private set; }
    public int DefectiveRodCount { get; private set; }
    public int ThreadCount { get; private set; }
    public int DefectiveThreadCount { get; private set; }
    public int TotalThreads => ThreadCount + DefectiveThreadCount;
    internal int SpottedSound => spottedGoodThreads;
    internal int SpottedFlawed => spottedDefectiveThreads;
    internal int BatchGoodRods
    {
        get
        {
            int count = 0;
            foreach (int good in goodRodOutputs) count += good;
            return count;
        }
    }
    public int SpottedThreads => spottedGoodThreads + spottedDefectiveThreads;
    public int DrawingGroupsCompleted { get; private set; }
    public float DrawProgress { get; private set; }
    public float Tension { get; private set; }
    public float DangerMin { get; private set; } = 0.6f;
    public float DangerMax => DangerMin + 0.16f;
    public bool DangerWarning => dangerPhase == 1;
    public bool DangerActive => dangerPhase == 2;
    public const float MaximumSafeTension = .94f;
    public const float QuickPullMin = .18f, QuickPullMax = .50f;
    const float PullTensionPerSecond = .3f;
    // The difference is zero on a single uninterrupted pull. Taking up slack after
    // yielding the wrist enables a quicker pull. Both inputs survive old saves.
    public bool HasYielded => DrawProgress * DrawingSeconds * PullTensionPerSecond - Tension >= .12f;
    public bool QuickPull => Stage == Step.Drawing && !DrawNeedsRelease && HasYielded &&
        Tension >= QuickPullMin && Tension <= QuickPullMax;
    const float FraySeconds = .35f;
    public float FrayProgress => Mathf.Clamp01(unsafePullTime / FraySeconds);
    public bool DrawNeedsRelease { get; private set; }
    public int DrawErrors { get; private set; }
    public int FinishingFeedbackSerial { get; private set; }
    public float DrawingAccuracy => Mathf.Clamp01(1 - drawingErrorsTotal * 0.07f);
    public float FinishingAccuracy => IsGateStage
        ? preFinishingAccuracy * 0.5f + GateAccuracy * 0.5f
        : preFinishingAccuracy * 0.5f + GateAccuracy * 0.25f + DrawingAccuracy * 0.25f;

#if UNITY_EDITOR
    internal static BambooCraftProgress CreatePractice(Step step, bool upgradedKnife, bool drawingComb = false)
    {
        var craft = new BambooCraftProgress(consumeBamboo: () => true) { UpgradedKnife = upgradedKnife, HasDrawingComb = drawingComb };
        switch (step)
        {
            case Step.Splitting:
                craft.Place();
                break;
            case Step.Scraping:
                craft.RoughCount = PiecesPerBatch;
                craft.Stage = Step.RoughReady;
                craft.StartNextStrip();
                break;
            case Step.GatePassing:
                craft.FineCount = craft.FinishedInBatch = PiecesPerBatch;
                craft.Stage = Step.BatchFinished;
                craft.BeginGates();
                break;
            case Step.Drawing:
                for (int i = 0; i < FinishingGroups; i++)
                    craft.goodRodOutputs[i] = RodsPerGroup;
                craft.GatePassCount = upgradedKnife ? WideGates : StandardGates;
                craft.GatesCompleted = craft.PerfectGates = craft.GatePassCount;
                craft.RodCount = ThreadsPerBatch;
                craft.Stage = Step.DrawingReady;
                craft.BeginDrawingGroup();
                break;
        }
        return craft;
    }
#endif

    public bool Advance()
    {
        switch (Stage)
        {
            case Step.PlaceBamboo: return Place();
            case Step.RoughReady:
            case Step.StripFinished: return StartNextStrip();
            case Step.BatchFinished: return BeginGates();
            case Step.CraftFinished: return ProcessedPieceCount >= PiecesPerBatch ? BeginGates() : Place();
            case Step.DrawingReady: return BeginDrawingGroup();
            default: return false;
        }
    }

    public bool BeginGates()
    {
        if (Stage != Step.BatchFinished && Stage != Step.CraftFinished) return false;
        if (ProcessedPieceCount < PiecesPerBatch)
        {
            Say($"需要先完成 {PiecesPerBatch} 片剐青；合格片和残次片都可以继续加工");
            return false;
        }
        preFinishingAccuracy = Accuracy;
        int goodInputs = Mathf.Min(FineCount, PiecesPerBatch);
        InheritedDefectivePieces = PiecesPerBatch - goodInputs;
        FineCount -= goodInputs;
        DefectiveCount -= InheritedDefectivePieces;
        BatchRejects = 0;
        DrawingGroupsCompleted = drawingErrorsTotal = 0;
        pairedDraw = false;
        DrawProgress = Tension = 0;
        DrawErrors = 0;
        DrawNeedsRelease = false;
        Array.Clear(goodRodOutputs, 0, goodRodOutputs.Length);
        BeginFeed();
        return true;
    }

    public bool BeginDrawingGroup()
    {
        if (Stage != Step.DrawingReady || DrawingGroupsCompleted >= FinishingGroups) return false;
        bool pair = HasDrawingComb && DrawingGroupsCompleted == 0;
        int good = goodRodOutputs[DrawingGroupsCompleted];
        if (pair) good += goodRodOutputs[1];
        int defective = (pair ? ThreadsPerBatch : RodsPerGroup) - good;
        if (RodCount < good || DefectiveRodCount < defective) return false;
        pairedDraw = pair;
        RodCount -= good;
        DefectiveRodCount -= defective;
        drawingDefectiveInput = defective;
        DrawProgress = Tension = unsafePullTime = 0;
        DrawErrors = 0;
        DrawNeedsRelease = false;
        dangerPhase = 0;
        dangerTimer = .95f;
        Stage = Step.Drawing;
        Say(drawingDefectiveInput > 0
            ? $"本组有 {drawingDefectiveInput} 根残次竹条；按住空格抽丝，松开降张力"
            : "按住空格抽丝，松开回落张力；分段抽拉，避开红色危险区");
        return true;
    }

    public void TickFinishing(float deltaTime, bool feed, bool pulling)
    {
        if (!IsGateStage && Stage != Step.Drawing) return;
        if (deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
        if (Stage == Step.GatePassing)
        {
            if (HitAge < 1) HitAge += deltaTime;
            if (feed) FeedStrip(Mathf.Min(deltaTime,.25f) / (WideBlade ? 1.45f : 1.85f),0);
            else PauseFeed();
            return;
        }
        float remaining = Mathf.Min(deltaTime, .25f);
        while (remaining > .00001f)
        {
            float dt = Mathf.Min(remaining, 1f / 120f);
            remaining -= dt;
            if (Stage == Step.GateResult)
            {
                HitAge += dt;
                if (HitAge >= .42f) Stage = Step.DrawingReady;
            }
            else if (Stage == Step.Drawing) TickDrawing(dt, pulling);
            else break;
        }
        Revision++;
    }

    void TickDrawing(float dt, bool pulling)
    {
        dangerTimer -= dt;
        if (dangerTimer <= 0)
        {
            if (dangerPhase == 0)
            {
                DangerMin = Mathf.Lerp(0.58f, 0.74f, Mathf.Clamp01(random()));
                dangerPhase = 1; dangerTimer = 0.75f;
            }
            else if (dangerPhase == 1) { dangerPhase = 2; dangerTimer = 2.5f + Mathf.Clamp01(random()); }
            else { dangerPhase = 0; dangerTimer = 1.2f + Mathf.Clamp01(random()); }
        }
        if (!pulling)
        {
            Tension = Mathf.Max(0, Tension - dt * .72f);
            unsafePullTime = 0;
            if (DrawNeedsRelease && Tension <= RecoveryTension)
            {
                DrawNeedsRelease = false;
                Say("张力已回落，可以继续分段抽拉");
            }
            return;
        }
        if (DrawNeedsRelease) return;
        Tension = Mathf.Min(1, Tension + dt * PullTensionPerSecond);
        bool unsafePull = Tension >= MaximumSafeTension || (DangerActive && Tension >= DangerMin && Tension <= DangerMax);
        unsafePullTime = unsafePull ? unsafePullTime + dt : Mathf.Max(0, unsafePullTime - dt * 2);
        if (unsafePullTime >= FraySeconds)
        {
            DrawErrors++; drawingErrorsTotal++; FinishingFeedbackSerial++;
            DrawNeedsRelease = true;
            Say("张力过高，纤维受损！松开空格，等张力降到 24% 以下再继续");
            return;
        }
        DrawProgress = Mathf.Min(1, DrawProgress + dt * (QuickPull ? 1.6f : 1f) / DrawingSeconds);
        if (DrawProgress < 1) return;
        int defective = Mathf.Min(DrawingYield, drawingDefectiveInput + DrawErrors * 5);
        BatchRejects += defective;
        DefectiveThreadCount += defective;
        ThreadCount += DrawingYield - defective;
        if (batchIsSpotted)
        {
            spottedDefectiveThreads += defective;
            spottedGoodThreads += DrawingYield - defective;
        }
        DrawingGroupsCompleted += pairedDraw ? FinishingGroups : 1;
        Tension = 0;
        Stage = DrawingGroupsCompleted == FinishingGroups ? Step.CraftFinished : Step.DrawingReady;
        Say(Stage == Step.CraftFinished
            ? $"抽丝完成！本批 {ThreadsPerBatch} 根已入库，合格与残次分别计数"
            : $"本组 {RodsPerGroup} 根已入库");
    }

    public bool ConsumeThreads(int count, out bool usedDefective) =>
        ConsumeThreads(count, out usedDefective, out _);

    internal bool ConsumeThreads(int count, out bool usedDefective, out bool usedSpotted)
    {
        usedDefective = false;
        usedSpotted = false;
        if (!TrySelectThreads(count, out var batch))
            return false;
        usedDefective = batch.flawed;
        usedSpotted = batch.spotted == count;
        RemoveThreads(batch.plainGood, count - batch.spotted - batch.plainGood,
            batch.spottedGood, batch.spotted - batch.spottedGood);
        return true;
    }

    // Share the actual bill of materials between the loom prompt and the debit.
    internal bool TrySelectThreads(int count, out (int plainGood, int spottedGood, int spotted, bool flawed) batch)
    {
        batch = default;
        if (count <= 0 || TotalThreads < count)
            return false;
        // A full spotted batch is used first. Incomplete batches can be combined.
        int spotted = SpottedThreads >= count ? count : Mathf.Max(0, count - (TotalThreads - SpottedThreads));
        int plain = count - spotted;
        int spottedGood = Mathf.Min(spotted, spottedGoodThreads);
        int plainGood = Mathf.Min(plain, ThreadCount - spottedGoodThreads);
        batch = (plainGood, spottedGood, spotted, plainGood + spottedGood < count);
        return true;
    }

    internal bool TradeThreads(int count, bool defective)
    {
        int total = defective ? DefectiveThreadCount : ThreadCount;
        if (count <= 0 || total < count)
            return false;
        int spotted = Mathf.Max(0, count - (total - (defective ? spottedDefectiveThreads : spottedGoodThreads)));
        int plain = count - spotted;
        if (defective)
            RemoveThreads(0, plain, 0, spotted);
        else
            RemoveThreads(plain, 0, spotted, 0);
        return true;
    }

    internal void DismissResult()
    {
        if (Stage != Step.CraftFinished) return;
        BatchRejects = 0;
        Stage = Step.PlaceBamboo;
        Say("选下一根竹子继续加工");
    }

    void RemoveThreads(int plainGood, int plainDefective, int spottedGood, int spottedDefective)
    {
        ThreadCount -= plainGood + spottedGood;
        DefectiveThreadCount -= plainDefective + spottedDefective;
        spottedGoodThreads -= spottedGood;
        spottedDefectiveThreads -= spottedDefective;
        if (Stage == Step.CraftFinished && TotalThreads == 0)
            DismissResult();
        else
            Revision++;
    }
}

public sealed partial class WorkshopOrder
{
    internal int DefectiveRatePercent => Mathf.RoundToInt(settings.defectiveMaterialMultiplier * 100);
}

public static partial class WorkshopInventory
{
    // The prompt can be queried every frame. Cache only immutable text, never a craft or order.
    static int lastThreadMix, lastThreadRate;
    static string cachedWeavingHint;

    public static string WeavingCostHint()
    {
        const int count = BambooCraftProgress.ThreadsPerBatch;
        if (TrackedCraft == null || !TrackedCraft.TrySelectThreads(count, out var batch))
            return "竹丝不足100根，先去篾竹台";
        int mix = batch.spotted == count ? 2 : batch.spotted > 0 ? 1 : 0;
        int rate = batch.flawed ? WorkshopOrder.Current?.DefectiveRatePercent ?? 80 : -1;
        if (cachedWeavingHint != null && mix == lastThreadMix && rate == lastThreadRate)
            return cachedWeavingHint;

        lastThreadMix = mix;
        lastThreadRate = rate;
        string cost = mix == 2 ? $"消耗{count}斑竹丝 · 订单基准价翻倍"
            : mix == 1 ? $"消耗{count}竹丝 · 混用不翻倍" : $"消耗{count}竹丝";
        cachedWeavingHint = !batch.flawed ? cost : cost +
            (rate == 80 ? " · 含残丝，八折" : $" · 含残丝，按{rate}%结算");
        return cachedWeavingHint;
    }
}
