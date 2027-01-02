using System;
using System.Collections.Generic;

public sealed partial class WorkshopOrder
{
    internal bool HasUnconfirmedRhythm => running.HasValue;
    internal WorkshopOrderSettings SnapshotSettings => settings;
    // Records for unloaded scenes; current-day records only. No Unity object references.
    internal readonly Dictionary<string, ChopableBamboo.Snapshot> HarvestStates = new(StringComparer.Ordinal);

    [Serializable]
    public sealed class DeliverySnapshot
    {
        public string CurtainId;
        public CurtainPatternKind Pattern;
        public CurtainEdgeStyle Edge;
        public QualityGrade Weaving, Lacquer, Grade;
        public QualityGrade? PatternGrade;
        public decimal QualityMultiplier, MaterialMultiplier;
        public bool UsedSpottedBamboo;
        public int Reward;
    }

    [Serializable]
    public sealed class DaySettlementSnapshot
    {
        public int Day;
        public int DeliveredCount;
        public int RequiredSheets;
        public bool ReachedMidnight;
        public int BatchBonus;
        public bool XiaoPiPenalized;
        public int PlayerIncome;
        public int XiaoPiIncome;
        public int XiaoBaiIncome;
        public int PlayerTotal;
        public int XiaoPiTotal;
        public int XiaoBaiTotal;
    }

    [Serializable]
    public sealed class CurtainSnapshot
    {
        public string Id;
        public QualityGrade Weaving, Lacquer;
        public bool UsedDefective, UsedSpotted;
        public int State, DryAt;
        public CurtainPatternKind Pattern;
        public QualityGrade? PatternGrade;
        public CurtainEdgeStyle Edge;
        public List<CurtainPatternDraft.Snapshot> PatternDrafts = new();
        public List<VermilionTrimDraft.Snapshot> TrimDrafts = new();
    }

    [Serializable]
    public sealed class Snapshot
    {
        public Phase CurrentPhase;
        public bool DayEnded;
        public int Funds;
        public int XiaoPiFunds;
        public int XiaoBaiFunds;
        public int Days;
        public int WorkshopOriginalMusicDay;
        public bool SampleBatch;
        public int BatchBonus;
        public ClockSpeed Speed;
        public int TodayIncome;
        public bool FinalSettlementAcknowledged;
        public int SpottedBamboo;
        public int Brightener;
        public bool TeaOwnerGreeted;
        public bool OfficialStewardGreeted;
        public bool TeaNoticeAccepted;
        public bool TeaNoticeCompleted;
        public bool HasUpgradedKnife;
        public bool HasAutomaticShuttle;
        public bool HasDrawingComb;
        public int CollectorSaleAmount;
        public bool HasOfficialTip;
        public bool OfficialJobCompleted;
        public FestivalState Festival;
        public LearningRecord Learning;
        public bool BagUnread;
        public bool TrialTurned;
        public bool TrialResolved;
        public bool ThreadRepaired;
        public bool WarpRepaired;
        public bool LessonPrepared;
        public LessonBeat CurrentLesson;
        public bool LessonAdviceGiven;
        public string PatternFault;
        public bool AilinCurtainWoven;
        public QualityGrade? AilinWeaveGrade;
        public CurtainPatternKind? TaughtLesson;
        public bool LessonSucceeded;
        public PaperDestination? FirstPaperDestination;
        public int minuteOfDay;
        public int elapsedGameMinutes;
        public int collectorVisitDay;
        public int collectorSaleDay;
        public int nightTraderNoticeDay;
        public int lastTheftDay;
        public bool theftAttemptResolved;
        public int lastSabotageDay;
        public int partnerIncome;
        public float realSecondAccumulator;
        public bool orderRead;
        public bool morningPending;
        public bool spottedGroveHarvested;
        public List<DeliverySnapshot> Deliveries;
        public List<DaySettlementSnapshot> Settlements;
        public List<CurtainSnapshot> Curtains = new();
        public string[] StockIds;
        public string ThreadRepairId, WarpRepairId, AilinId;
        public string PatternOwnerId, TrimOwnerId;
        public CurtainPatternKind? ActivePattern;
        public CurtainEdgeStyle? ActiveTrim;
        public PaperInspectionRound.Snapshot Inspection;
        public WorkshopJournal.Snapshot Journal;
        public string[] HarvestedStalks;
        public List<ChopableBamboo.Snapshot> HarvestStates = new();
    }

    /// <summary>Only confirmed rhythm results are durable. Capture never stops a running minigame.</summary>
    public Snapshot CaptureSnapshot()
    {
        if (running.HasValue) throw new InvalidOperationException("Finish or leave the active minigame before capturing state.");
        var data = new Snapshot
        {
            CurrentPhase = CurrentPhase,
            DayEnded = DayEnded,
            Funds = Funds,
            XiaoPiFunds = XiaoPiFunds,
            XiaoBaiFunds = XiaoBaiFunds,
            Days = Days,
            WorkshopOriginalMusicDay = workshopOriginalMusicDay,
            SampleBatch = SampleBatch,
            BatchBonus = BatchBonus,
            Speed = Speed,
            TodayIncome = TodayIncome,
            FinalSettlementAcknowledged = FinalSettlementAcknowledged,
            SpottedBamboo = SpottedBamboo,
            Brightener = Brightener,
            TeaOwnerGreeted = TeaOwnerGreeted,
            OfficialStewardGreeted = OfficialStewardGreeted,
            TeaNoticeAccepted = TeaNoticeAccepted,
            TeaNoticeCompleted = TeaNoticeCompleted,
            HasUpgradedKnife = HasUpgradedKnife,
            HasAutomaticShuttle = HasAutomaticShuttle,
            HasDrawingComb = HasDrawingComb,
            CollectorSaleAmount = CollectorSaleAmount,
            HasOfficialTip = HasOfficialTip,
            OfficialJobCompleted = OfficialJobCompleted,
            Festival = festival.Copy(),
            Learning = learning.Copy(),
            BagUnread = BagUnread,
            TrialTurned = TrialTurned,
            TrialResolved = TrialResolved,
            ThreadRepaired = ThreadRepaired,
            WarpRepaired = WarpRepaired,
            LessonPrepared = LessonPrepared,
            CurrentLesson = CurrentLesson,
            LessonAdviceGiven = LessonAdviceGiven,
            PatternFault = PatternFault,
            AilinCurtainWoven = AilinCurtainWoven,
            AilinWeaveGrade = AilinWeaveGrade,
            TaughtLesson = TaughtLesson,
            LessonSucceeded = LessonSucceeded,
            FirstPaperDestination = FirstPaperDestination,
            minuteOfDay = minuteOfDay,
            elapsedGameMinutes = elapsedGameMinutes,
            collectorVisitDay = collectorVisitDay,
            collectorSaleDay = collectorSaleDay,
            nightTraderNoticeDay = nightTraderNoticeDay,
            theftAttemptResolved = theftAttemptResolved,
            lastSabotageDay = lastSabotageDay,
            partnerIncome = partnerIncome,
            realSecondAccumulator = realSecondAccumulator,
            orderRead = orderRead,
            morningPending = morningPending,
            spottedGroveHarvested = spottedGroveHarvested,
            Deliveries = new List<DeliverySnapshot>(), Settlements = new List<DaySettlementSnapshot>(),
            Inspection = OfficialInspection?.CaptureSnapshot(), Journal = Journal.CaptureSnapshot(),
            HarvestedStalks = new List<string>(HarvestedStalks).ToArray(),
            ThreadRepairId = threadRepairCurtain?.Id, WarpRepairId = warpRepairCurtain?.Id, AilinId = ailinCurtain?.Id
        };
        foreach (SheetDelivery d in deliveries)
            data.Deliveries.Add(new DeliverySnapshot { CurtainId = d.CurtainId, Pattern = d.Style.Pattern, Edge = d.Style.Edge,
                Weaving = d.Weaving, Lacquer = d.Lacquer, Grade = d.Grade, PatternGrade = d.PatternGrade,
                QualityMultiplier = d.QualityMultiplier, MaterialMultiplier = d.MaterialMultiplier,
                UsedSpottedBamboo = d.UsedSpottedBamboo, Reward = d.Reward });
        foreach (DaySettlement d in settlements)
            data.Settlements.Add(new DaySettlementSnapshot {
                Day = d.Day,
                DeliveredCount = d.DeliveredCount,
                RequiredSheets = d.RequiredSheets,
                ReachedMidnight = d.ReachedMidnight,
                BatchBonus = d.BatchBonus,
                XiaoPiPenalized = d.XiaoPiPenalized,
                PlayerIncome = d.PlayerIncome,
                XiaoPiIncome = d.XiaoPiIncome,
                XiaoBaiIncome = d.XiaoBaiIncome,
                PlayerTotal = d.PlayerTotal,
                XiaoPiTotal = d.XiaoPiTotal,
                XiaoBaiTotal = d.XiaoBaiTotal,
            });
        Array.Sort(data.HarvestedStalks, StringComparer.Ordinal);
        var all = new Dictionary<string, Curtain>(StringComparer.Ordinal);
        var stock = new List<string>();
        foreach (Curtain c in curtainStock) { Add(c); stock.Add(c.Id); }
        Add(threadRepairCurtain); Add(warpRepairCurtain); Add(ailinCurtain);
        data.StockIds = stock.ToArray();
        foreach (Curtain c in all.Values)
        {
            var entry = new CurtainSnapshot { Id = c.Id, Weaving = c.Weaving, Lacquer = c.Lacquer,
                UsedDefective = c.UsedDefective, UsedSpotted = c.UsedSpotted, State = (int)c.State, DryAt = c.DryAt,
                Pattern = c.Pattern, PatternGrade = c.PatternGrade, Edge = c.Edge };
            foreach (CurtainPatternDraft draft in c.PatternDrafts.Values)
            {
                entry.PatternDrafts.Add(draft.CaptureSnapshot());
                if (ReferenceEquals(draft, PatternDraft)) { data.PatternOwnerId = c.Id; data.ActivePattern = draft.Kind; }
            }
            foreach (VermilionTrimDraft draft in c.TrimDrafts.Values)
            {
                entry.TrimDrafts.Add(draft.CaptureSnapshot());
                if (ReferenceEquals(draft, TrimDraft)) { data.TrimOwnerId = c.Id; data.ActiveTrim = draft.Style; }
            }
            data.Curtains.Add(entry);
        }
        SnapshotGuard.Require(PatternDraft == null || data.ActivePattern.HasValue, "orphan active pattern");
        SnapshotGuard.Require(TrimDraft == null || data.ActiveTrim.HasValue, "orphan active trim");
        // Capture resident objects without changing the live registry or firing business events.
        var world = new Dictionary<string, ChopableBamboo.Snapshot>(StringComparer.Ordinal);
        foreach (var pair in HarvestStates) world.Add(pair.Key, ChopableBamboo.CloneSnapshot(pair.Value));
        var resident = new HashSet<string>(StringComparer.Ordinal);
        foreach (ChopableBamboo bamboo in UnityEngine.Object.FindObjectsByType<ChopableBamboo>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
        {
            if (!bamboo.enabled || !bamboo.gameObject.scene.IsValid()) continue;
            var state = bamboo.CaptureSnapshot();
            SnapshotGuard.Require(resident.Add(state.Id), "duplicate bamboo id: " + state.Id);
            world[state.Id] = state;
        }
        foreach (var pair in world) data.HarvestStates.Add(pair.Value);
        data.HarvestStates.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return data;

        void Add(Curtain c)
        {
            if (c == null) return;
            if (all.TryGetValue(c.Id, out Curtain existing)) SnapshotGuard.Require(ReferenceEquals(c, existing), "duplicate curtain id");
            else all.Add(c.Id, c);
        }
    }

    /// <summary>Constructs a detached model. Does not install Current, touch materials, advance time or announce rewards.</summary>
    public static WorkshopOrder RestoreSnapshot(Snapshot data, WorkshopOrderSettings settings)
    {
        SnapshotGuard.Require(data != null && data.Deliveries != null && data.Settlements != null && data.Curtains != null &&
            data.StockIds != null && data.HarvestedStalks != null && data.HarvestStates != null, "order");
        SnapshotGuard.Range(data.Days, 1, LastStoryDay, "day");
        SnapshotGuard.Range(data.WorkshopOriginalMusicDay, 0, data.Days, "workshop music day");
        SnapshotGuard.Range(data.minuteOfDay, FirstDayStartMinute, FirstDayEndMinute, "minute");
        SnapshotGuard.Range(data.elapsedGameMinutes, 0, FirstDayEndMinute, "elapsed game minutes");
        SnapshotGuard.Finite(data.realSecondAccumulator, "clock fraction");
        SnapshotGuard.Require(data.realSecondAccumulator >= 0, "clock fraction");
        SnapshotGuard.EnumValue(data.CurrentPhase); SnapshotGuard.EnumValue(data.Speed);
        SnapshotGuard.EnumValue(data.CurrentLesson);
        if (data.AilinWeaveGrade.HasValue) SnapshotGuard.EnumValue(data.AilinWeaveGrade.Value);
        if (data.TaughtLesson.HasValue) SnapshotGuard.EnumValue(data.TaughtLesson.Value);
        if (data.FirstPaperDestination.HasValue) SnapshotGuard.EnumValue(data.FirstPaperDestination.Value);
        SnapshotGuard.Range(data.SpottedBamboo, 0, int.MaxValue, "spotted bamboo");
        SnapshotGuard.Range(data.Brightener, 0, int.MaxValue, "brightener");
        SnapshotGuard.Require(data.DayEnded == (data.CurrentPhase == Phase.Complete), "day ended phase");
        var order = new WorkshopOrder(settings);
        order.CurrentPhase = data.CurrentPhase;
        order.DayEnded = data.DayEnded;
        order.Funds = data.Funds;
        order.XiaoPiFunds = data.XiaoPiFunds;
        order.XiaoBaiFunds = data.XiaoBaiFunds;
        order.Days = data.Days;
        order.workshopOriginalMusicDay = data.WorkshopOriginalMusicDay;
        order.SampleBatch = data.SampleBatch;
        order.BatchBonus = data.BatchBonus;
        order.Speed = data.Speed;
        order.TodayIncome = data.TodayIncome;
        order.FinalSettlementAcknowledged = data.FinalSettlementAcknowledged;
        order.SpottedBamboo = data.SpottedBamboo;
        order.Brightener = data.Brightener;
        // Saves written before the acceptance flag existed remain compatible: a completed notice was necessarily accepted.
        order.TeaOwnerGreeted = data.TeaOwnerGreeted;
        order.OfficialStewardGreeted = data.OfficialStewardGreeted;
        order.TeaNoticeAccepted = data.TeaNoticeAccepted || data.TeaNoticeCompleted;
        order.TeaNoticeCompleted = data.TeaNoticeCompleted;
        order.HasUpgradedKnife = data.HasUpgradedKnife;
        order.HasAutomaticShuttle = data.HasAutomaticShuttle;
        order.HasDrawingComb = data.HasDrawingComb;
        SnapshotGuard.Range(data.CollectorSaleAmount, 0, int.MaxValue, "collector sale");
        order.CollectorSaleAmount = data.CollectorSaleAmount;
        order.HasOfficialTip = data.HasOfficialTip;
        order.OfficialJobCompleted = data.OfficialJobCompleted;
        order.festival = data.Festival?.Copy() ?? new FestivalState();
        SnapshotGuard.EnumValue(order.festival.Reply);
        SnapshotGuard.Range(order.festival.PaperStep, 0, 3, "paper phase");
        SnapshotGuard.Range(order.festival.SampleIndex, 0, 4, "sample index");
        SnapshotGuard.Range(order.festival.RegistrationRound, 0, 3, "registration");
        for (int n = 0; n < 3; n++) SnapshotGuard.Range(order.ReviewChoice(n), 0, 3, "review");
        order.TrialTurned = data.TrialTurned;
        order.TrialResolved = data.TrialResolved;
        order.ThreadRepaired = data.ThreadRepaired;
        order.WarpRepaired = data.WarpRepaired;
        order.LessonPrepared = data.LessonPrepared;
        order.CurrentLesson = data.CurrentLesson;
        order.LessonAdviceGiven = data.LessonAdviceGiven;
        order.PatternFault = data.PatternFault;
        order.AilinCurtainWoven = data.AilinCurtainWoven;
        order.AilinWeaveGrade = data.AilinWeaveGrade;
        order.TaughtLesson = data.TaughtLesson;
        order.LessonSucceeded = data.LessonSucceeded;
        order.FirstPaperDestination = data.FirstPaperDestination;
        order.minuteOfDay = data.minuteOfDay;
        order.elapsedGameMinutes = data.elapsedGameMinutes;
        order.collectorVisitDay = data.collectorVisitDay;
        order.collectorSaleDay = data.collectorSaleDay;
        order.nightTraderNoticeDay = data.nightTraderNoticeDay;
        order.theftAttemptResolved = data.theftAttemptResolved;
        order.lastSabotageDay = data.lastSabotageDay;
        order.partnerIncome = data.partnerIncome;
        order.realSecondAccumulator = data.realSecondAccumulator;
        order.orderRead = data.orderRead;
        order.morningPending = data.morningPending;
        order.spottedGroveHarvested = data.spottedGroveHarvested;
        order.OfficialInspection = data.Inspection == null ? null : PaperInspectionRound.RestoreSnapshot(data.Inspection);
        SnapshotGuard.Require(!data.OfficialJobCompleted || order.OfficialInspection?.Complete == true, "official job completion");
        order.Journal.RestoreSnapshot(data.Journal);
        // Earlier saves scheduled a visit only for notices posted on day one.
        if (order.TeaNoticeCompleted && order.collectorVisitDay == 0)
        {
            for (int day = 1; day <= data.Days && day < LastStoryDay; day++)
                if (order.Journal.Events.Exists(entry => entry.Title == TeaNoticeTitle(day)))
                {
                    order.collectorVisitDay = day + 1;
                    break;
                }
        }
        SnapshotGuard.Range(data.Deliveries.Count, 0, order.RequiredSheets, "delivery count");
        var deliveredIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (DeliverySnapshot d in data.Deliveries)
        {
            SnapshotGuard.Require(d != null && !string.IsNullOrWhiteSpace(d.CurtainId), "delivery id");
            SnapshotGuard.Require(deliveredIds.Add(d.CurtainId), "duplicate delivered curtain");
            SnapshotGuard.EnumValue(d.Pattern); SnapshotGuard.EnumValue(d.Edge);
            SnapshotGuard.EnumValue(d.Weaving); SnapshotGuard.EnumValue(d.Lacquer); SnapshotGuard.EnumValue(d.Grade);
            if (d.PatternGrade.HasValue) SnapshotGuard.EnumValue(d.PatternGrade.Value);
            SnapshotGuard.Require(d.Reward >= 0 && d.QualityMultiplier >= 0 && d.MaterialMultiplier >= 0, "delivery value");
        }
        foreach (DeliverySnapshot d in data.Deliveries)
            order.deliveries.Add(new SheetDelivery(new SheetStyle(d.Pattern, d.Edge), d.Weaving, d.Lacquer, d.PatternGrade,
                d.Grade, d.QualityMultiplier, d.MaterialMultiplier, d.UsedSpottedBamboo, d.Reward, d.CurtainId));
        var settlementDays = new HashSet<int>();
        foreach (DaySettlementSnapshot day in data.Settlements)
        {
            SnapshotGuard.Require(day != null, "settlement");
            SnapshotGuard.Range(day.Day, 1, data.Days, "settlement day");
            SnapshotGuard.Require(settlementDays.Add(day.Day), "duplicate settlement");
        }
        foreach (var day in data.Settlements) order.settlements.Add(new DaySettlement(day));
        var all = new Dictionary<string, Curtain>(StringComparer.Ordinal);
        foreach (CurtainSnapshot c in data.Curtains)
        {
            SnapshotGuard.Require(c != null && !string.IsNullOrWhiteSpace(c.Id) && !all.ContainsKey(c.Id), "curtain id");
            SnapshotGuard.Range(c.State, 0, (int)CurtainState.OnRack, "curtain state");
            SnapshotGuard.EnumValue(c.Weaving); SnapshotGuard.EnumValue(c.Lacquer);
            SnapshotGuard.EnumValue(c.Pattern); SnapshotGuard.EnumValue(c.Edge);
            if (c.PatternGrade.HasValue) SnapshotGuard.EnumValue(c.PatternGrade.Value);
            SnapshotGuard.Require(c.PatternDrafts != null && c.TrimDrafts != null, "curtain drafts");
            var curtain = new Curtain(c.Weaving, c.UsedDefective, c.UsedSpotted, c.Id) { Lacquer = c.Lacquer,
                State = (CurtainState)c.State, DryAt = c.DryAt, Pattern = c.Pattern, PatternGrade = c.PatternGrade, Edge = c.Edge };
            foreach (var p in c.PatternDrafts)
            {
                var draft = CurtainPatternDraft.RestoreSnapshot(p);
                SnapshotGuard.Require(!curtain.PatternDrafts.ContainsKey(draft.Kind), "duplicate pattern draft");
                curtain.PatternDrafts.Add(draft.Kind, draft);
            }
            foreach (var t in c.TrimDrafts)
            {
                var draft = VermilionTrimDraft.RestoreSnapshot(t);
                SnapshotGuard.Require(!curtain.TrimDrafts.ContainsKey(draft.Style), "duplicate trim draft");
                curtain.TrimDrafts.Add(draft.Style, draft);
            }
            all.Add(c.Id, curtain);
        }
        var stocked = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in data.StockIds)
        {
            SnapshotGuard.Require(id != null && stocked.Add(id), "duplicate stock id");
            SnapshotGuard.Require(!deliveredIds.Contains(id), "delivered curtain still in stock");
            order.curtainStock.Add(Resolve(id));
        }
        order.threadRepairCurtain = Resolve(data.ThreadRepairId);
        order.warpRepairCurtain = Resolve(data.WarpRepairId);
        order.ailinCurtain = Resolve(data.AilinId);
        SnapshotGuard.Require(data.ActivePattern.HasValue == (data.PatternOwnerId != null), "active pattern owner");
        SnapshotGuard.Require(data.ActiveTrim.HasValue == (data.TrimOwnerId != null), "active trim owner");
        if (data.ActivePattern.HasValue)
        {
            var owner = Resolve(data.PatternOwnerId);
            SnapshotGuard.Require(owner.PatternDrafts.TryGetValue(data.ActivePattern.Value, out var draft), "active pattern");
            order.PatternDraft = draft;
        }
        if (data.ActiveTrim.HasValue)
        {
            var owner = Resolve(data.TrimOwnerId);
            SnapshotGuard.Require(owner.TrimDrafts.TryGetValue(data.ActiveTrim.Value, out var draft), "active trim");
            order.TrimDraft = draft;
        }
        foreach (string id in data.HarvestedStalks)
            SnapshotGuard.Require(!string.IsNullOrWhiteSpace(id) && order.HarvestedStalks.Add(id), "harvested stalk");
        foreach (var bamboo in data.HarvestStates)
        {
            ChopableBamboo.ValidateSnapshot(bamboo);
            SnapshotGuard.Require(!order.HarvestStates.ContainsKey(bamboo.Id), "duplicate bamboo record");
            order.HarvestStates.Add(bamboo.Id, ChopableBamboo.CloneSnapshot(bamboo));
        }
        order.RestoreLearning(data.Learning);
        order.BagUnread = data.BagUnread;
        order.running = null;
        order.Revision++; order.CurtainRevision++;
        return order;

        Curtain Resolve(string id)
        {
            if (id == null) return null;
            SnapshotGuard.Require(all.ContainsKey(id), "missing curtain: " + id);
            return all[id];
        }
    }
}
