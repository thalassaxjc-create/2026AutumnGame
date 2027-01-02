using System;
using System.Collections.Generic;

public sealed partial class WorkshopOrder
{
    // Saved value 3 is an inventory item in existing games.
    enum CurtainState { Woven, Lacquered, Drying, Dried, OnRack }

    sealed class Curtain
    {
        public string Id { get; }
        public QualityGrade Weaving { get; }
        public QualityGrade Lacquer { get; set; }
        public bool UsedDefective { get; }
        public bool UsedSpotted { get; }
        public CurtainState State { get; set; }
        public int DryAt { get; set; }
        public CurtainPatternKind Pattern { get; set; }
        public QualityGrade? PatternGrade { get; set; }
        public CurtainEdgeStyle Edge { get; set; }
        public Dictionary<CurtainPatternKind, CurtainPatternDraft> PatternDrafts { get; } = new();
        public Dictionary<CurtainEdgeStyle, VermilionTrimDraft> TrimDrafts { get; } = new();
        public SheetStyle Style => new(Pattern, Edge);
        public bool IsPlain => State == CurtainState.Dried && Pattern == CurtainPatternKind.None && Edge == CurtainEdgeStyle.None;
        public QualityGrade Grade => CombineGrades(Weaving, Lacquer, PatternGrade);

        public Curtain(QualityGrade weaving, bool defective, bool spotted, string id = null)
        {
            Id = id ?? Guid.NewGuid().ToString("N");
            Weaving = weaving;
            UsedDefective = defective;
            UsedSpotted = spotted;
        }
    }

    readonly List<Curtain> curtainStock = new();
    public bool BagUnread { get; private set; }
    internal void MarkBagChanged() => ObserveMaterialCounts(true);
    internal void ReadBag()
    {
        if (!BagUnread) return;
        GamePersistence.SaveSafety.StateChanging();
        learning.Notices.Stock.Clear();
        learning.Notices.Materials.Clear();
        BagUnread = false;
    }

    internal enum Surface { Woven, Wet, Dry }
    internal readonly struct BagCurtain
    {
        public readonly string Name, Id;
        public readonly QualityGrade Grade, Weaving, Lacquer;
        public readonly QualityGrade? Pattern;
        public readonly bool UsedDefective, UsedSpotted;
        public readonly Surface Finish;
        public readonly SheetStyle Style;
        internal BagCurtain(string name, string id, QualityGrade grade, Surface finish, SheetStyle style,
            QualityGrade weaving, QualityGrade lacquer, QualityGrade? pattern, bool defective, bool spotted)
        {
            Name = name; Id = id; Grade = grade; Finish = finish; Style = style;
            Weaving = weaving; Lacquer = lacquer; Pattern = pattern;
            UsedDefective = defective; UsedSpotted = spotted;
        }
    }

    // The rack owns a curtain until collection. Each other piece keeps its own grade and finish.
    internal IEnumerable<BagCurtain> BagCurtains()
    {
        for (int i = curtainStock.Count - 1; i >= 0; --i)
        {
            var c = curtainStock[i];
            if (c.State is CurtainState.Drying or CurtainState.OnRack) continue;
            bool woven = c.State == CurtainState.Woven, wet = c.State == CurtainState.Lacquered;
            string name = woven ? "编好的帘" : wet ? "漆帘" : c.IsPlain ? "阴干素帘" : c.Style.Name;
            yield return new BagCurtain(name, c.Id, woven ? c.Weaving : c.Grade,
                woven ? Surface.Woven : wet ? Surface.Wet : Surface.Dry, c.Style,
                c.Weaving, c.Lacquer, c.PatternGrade, c.UsedDefective, c.UsedSpotted);
        }
    }

    Stage? running;
    internal Stage? ActiveBench => running;
    public CurtainPatternDraft PatternDraft { get; private set; }
    public VermilionTrimDraft TrimDraft { get; private set; }
    public int WovenCurtains => CountCurtains(CurtainState.Woven);
    public int LacqueredCurtains => CountCurtains(CurtainState.Lacquered);
    public int DryingCurtains => CountCurtains(CurtainState.Drying);
    public int PlainCurtains => CountCurtains(CurtainState.Dried, plainOnly: true);
    public int RackReadyCount => CountCurtains(CurtainState.OnRack);
    public bool CanCollectDried => !DayEnded && !running.HasValue && RackReadyCount > 0;
    public int DriedCurtains => CountCurtains(CurtainState.Dried);
    public int FinishedCurtains => DriedCurtains - PlainCurtains;
    public int AvailableOrderCurtains => CountOrderCurtains();
    public int CurtainRevision { get; private set; }
    public bool IsDrying => FirstCurtain(CurtainState.Drying) != null;
    public bool CanUsePatternStation => !DayEnded && !running.HasValue &&
        MinutesUntilClose >= MinutesNeededForPatternConfirmation && PatternCurtain() != null;
    public bool CanUseTrimStation => !DayEnded && !running.HasValue &&
        MinutesUntilClose >= MinutesNeededForTrimConfirmation && TrimCurtain() != null;
    public bool CanStartDrying => !DayEnded && !running.HasValue && FirstCurtain(CurtainState.Lacquered) != null;
    internal int MinutesNeededForPatternConfirmation => PatternMinutes + 1;
    internal int MinutesNeededForTrimConfirmation => TrimMinutes + 1;
    internal int WorkAfterDrying => IsPatternOrder ? PatternMinutes : RequiresVermilionTrim ? TrimMinutes :
        ZhouOrder && !TrialResolved ? 20 : 0;
    int CalendarMinute => (Days - 1) * FirstDayEndMinute + minuteOfDay;
    public int RemainingDryingMinutes
    {
        get
        {
            int soonest = int.MaxValue;
            foreach (Curtain curtain in curtainStock)
                if (curtain.State == CurtainState.Drying && (!ZhouOrder || curtain.Id == festival.TrialId))
                    soonest = Math.Min(soonest, curtain.DryAt - CalendarMinute);
            return soonest == int.MaxValue ? 0 : Math.Max(0, soonest);
        }
    }

    Curtain FirstCurtain(CurtainState state)
    {
        foreach (Curtain curtain in curtainStock)
            if (curtain.State == state && (!ZhouOrder || state == CurtainState.Dried || curtain.Id == festival.TrialId))
                return curtain;
        return null;
    }

    int CountCurtains(CurtainState state, bool plainOnly = false)
    {
        int count = 0;
        foreach (Curtain curtain in curtainStock)
            if (curtain.State == state && (!plainOnly || curtain.IsPlain))
                count++;
        return count;
    }

    Curtain FirstPlainCurtain()
    {
        foreach (Curtain curtain in curtainStock)
            if (curtain.IsPlain && curtain != ailinCurtain &&
                (Days != 4 || (curtain != threadRepairCurtain && curtain != warpRepairCurtain)))
                return curtain;
        return null;
    }

    Curtain PatternCurtain()
    {
        if (IsTeachingDay)
            return CanTeachLesson && CurrentLesson == LessonBeat.Pattern && ailinCurtain?.IsPlain == true
                ? ailinCurtain : null;
        return ZhouOrder ? null : HasThreadRepairBlank ? threadRepairCurtain : FirstPlainCurtain();
    }

    Curtain TrimCurtain() => ZhouOrder ? null : HasWarpRepairBlank ? warpRepairCurtain : FirstPlainCurtain();

    bool IsOrderCurtain(Curtain curtain)
    {
        if (IsTeachingDay || curtain.State != CurtainState.Dried)
            return false;
        if (Days != 4)
            return true;
        return (curtain == threadRepairCurtain && curtain.Style.Matches(RequestedSheet(0))) ||
            (curtain == warpRepairCurtain && curtain.Style.Matches(RequestedSheet(1)));
    }

    int CountOrderCurtains()
    {
        int count = 0;
        for (int index = 0; index < RequiredSheets; index++)
            if (IsSheetReady(index))
                count++;
        return count;
    }

    public bool IsSheetReady(int index)
    {
        SheetStyle style = RequestedSheet(index);
        if (ZhouOrder) return DeliveredCount == 0 && index < TrialProgress;
        int needed = RequiredThrough(index, style) - DeliveredFor(style);
        if (needed <= 0)
            return false;
        foreach (Curtain curtain in curtainStock)
            if (IsOrderCurtain(curtain) && curtain.Style.Matches(style) && --needed == 0)
                return true;
        return false;
    }

    Curtain FindDeliverable()
    {
        foreach (Curtain curtain in curtainStock)
            if (IsOrderCurtain(curtain) && NeedsStyle(curtain.Style))
                return curtain;
        return null;
    }

    void UpdateOrderPhase()
    {
        if (!IsTeachingDay && (CurrentPhase is Phase.Production or Phase.ReadyToSubmit))
            CurrentPhase = (ZhouOrder ? BatchReady : FindDeliverable() != null) ? Phase.ReadyToSubmit : Phase.Production;
    }

    void StockChanged(int workMinutes = 0)
    {
        GamePersistence.SaveSafety.StateChanging();
        CurtainRevision++;
        UpdateOrderPhase();
        Revision++;
        AdvanceTime(workMinutes);
    }

    public bool CanPlay(Stage stage)
    {
        if (DayEnded || running.HasValue || IsTeachingDay || AwaitingReturnedCurtain)
            return false;
        if (ZhouOrder && (CurrentPhase != Phase.Production || (stage == Stage.Weaving && festival.TrialId != null)))
            return false;
        return stage switch
        {
            Stage.Weaving => WorkshopInventory.TotalThreads >= BambooCraftProgress.ThreadsPerBatch,
            Stage.Lacquer => FirstCurtain(CurtainState.Woven) != null,
            _ => false
        };
    }

    public bool Begin(Stage stage)
    {
        if (!CanPlay(stage))
            return false;
        running = stage;
        Revision++;
        return true;
    }

    public void Leave(Stage stage)
    {
        if (running != stage)
            return;
        running = null;
        Revision++;
    }

    public void ObserveBamboo(BambooCraftProgress craft)
    {
        if (craft == null) return;
        int inventoryRevision = WorkshopInventory.Revision;
        WorkshopInventory.CaptureCraft(craft);
        // Completed material mutations remain durable even when the clock just closed the day.
        if (DayEnded) return;
        LearnBamboo(craft);
        if (Days == 1 && craft.Stage == BambooCraftProgress.Step.CraftFinished && !festival.SmithTipSeen)
            festival.SmithTipPending = true;
        if (WorkshopInventory.Revision != inventoryRevision)
            Revision++;
        AdvanceTime(craft.TakeCompletedWorkMinutes(settings.preparationMinutes, settings.bambooFinishingMinutes));
    }

    public void ConfirmWeaving(WeavingMinigameController.WeavingResult result)
    {
        if (running != Stage.Weaving ||
            !WorkshopInventory.ConsumeThreads(BambooCraftProgress.ThreadsPerBatch, out bool defective, out bool spotted))
            return;
        QualityGrade grade = (QualityGrade)result.grade;
        if (grade == QualityGrade.SPlus && !HasAutomaticShuttle)
            grade = QualityGrade.S;
        var woven = new Curtain(grade, defective, spotted);
        curtainStock.Add(woven);
        if (ZhouOrder) festival.TrialId = woven.Id;
        festival.WovenToday++;
        Learn(Craft.Weave, PracticeGain(grade));
        if (result.missCount == 0 && result.accuracy > 0) GrantTitle(Honor.NoMiss);
        running = null;
        MarkNewCurtain(woven);
        NoticeBenchPiece(woven);
        StockChanged(result.gameMinutes);
    }

    public void ConfirmLacquer(LacquerMinigameController.LacquerResult result)
    {
        Curtain curtain = FirstCurtain(CurtainState.Woven);
        if (running != Stage.Lacquer || curtain == null)
            return;
        curtain.Lacquer = (QualityGrade)result.grade;
        festival.CoatedToday++;
        Learn(Craft.Coat, PracticeGain(curtain.Lacquer));
        if (curtain.Lacquer <= QualityGrade.S) GrantTitle(Honor.LacquerMaster);
        curtain.State = CurtainState.Lacquered;
        running = null;
        MarkNewCurtain(curtain);
        NoticeBenchPiece(curtain);
        StockChanged(result.gameMinutes);
    }

    public bool BeginDrying()
    {
        if (!CanStartDrying)
            return false;
        Curtain curtain = FirstCurtain(CurtainState.Lacquered);
        curtain.State = CurtainState.Drying;
        ForgetCurtainNotice(curtain.Id);
        curtain.DryAt = CalendarMinute + settings.dryingMinutes;
        StockChanged();
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.TimeControl);
        return true;
    }

    void CompleteDryingIfReady()
    {
        foreach (Curtain curtain in curtainStock)
        {
            if (curtain.State != CurtainState.Drying || curtain.DryAt > CalendarMinute)
                continue;
            curtain.State = CurtainState.OnRack;
            CurtainRevision++;
        }
        UpdateOrderPhase();
    }

    public bool TryCollectDried()
    {
        if (!CanCollectDried) return false;
        foreach (var curtain in curtainStock)
        {
            if (curtain.State != CurtainState.OnRack) continue;
            curtain.State = CurtainState.Dried;
            curtain.DryAt = 0;
            KeepWork(curtain);
            MarkNewCurtain(curtain);
        }
        StockChanged();
        return true;
    }

    public bool TrySelectPattern(CurtainPatternKind selection)
    {
        Curtain curtain = PatternCurtain();
        if (DayEnded || running.HasValue || curtain == null || CurtainPatternDesign.Get(selection) == null)
            return false;
        if ((IsTeachingDay && selection != AilinPattern) ||
            (curtain == threadRepairCurtain && Days == 4 && selection != RequestedSheet(0).Pattern))
            return false;
        if (!curtain.PatternDrafts.TryGetValue(selection, out CurtainPatternDraft draft))
        {
            draft = new CurtainPatternDraft(selection);
            curtain.PatternDrafts.Add(selection, draft);
        }
        PatternDraft = draft;
        return true;
    }

    public bool TryConfirmPattern()
    {
        Curtain curtain = PatternCurtain();
        if (DayEnded || running.HasValue || curtain == null || PatternDraft?.CanConfirm != true ||
            !curtain.PatternDrafts.ContainsValue(PatternDraft) || MinutesUntilClose < MinutesNeededForPatternConfirmation)
            return false;
        curtain.Pattern = PatternDraft.Kind;
        curtain.PatternGrade = PatternDraft.Grade;
        KeepWork(curtain, Craft.Pattern);
        curtain.PatternDrafts.Clear();
        curtain.TrimDrafts.Clear();
        if (IsTeachingDay)
            RecordAilinWeave(curtain.PatternGrade, PatternDraft);
        PatternDraft = null;
        TrimDraft = null;
        MarkNewCurtain(curtain);
        StockChanged(PatternMinutes);
        return true;
    }

    public VermilionTrimDraft OpenTrimDraft(CurtainEdgeStyle style = CurtainEdgeStyle.VermilionJade)
    {
        Curtain curtain = TrimCurtain();
        if (DayEnded || running.HasValue || curtain == null || !CurtainEdgePalette.IsFinish(style) ||
            (curtain == warpRepairCurtain && Days == 4 && style != RequestedSheet(1).Edge))
            return null;
        if (!curtain.TrimDrafts.TryGetValue(style, out var selected))
        {
            selected = new VermilionTrimDraft(style);
            curtain.TrimDrafts.Add(style, selected);
        }
        return TrimDraft = selected;
    }

    public bool TryConfirmVermilionTrim()
    {
        Curtain curtain = TrimCurtain();
        if (DayEnded || running.HasValue || curtain == null || TrimDraft?.Complete != true ||
            !curtain.TrimDrafts.ContainsValue(TrimDraft) || MinutesUntilClose < MinutesNeededForTrimConfirmation)
            return false;
        curtain.Edge = TrimDraft.Style;
        KeepWork(curtain, Craft.Trim);
        curtain.TrimDrafts.Clear();
        curtain.PatternDrafts.Clear();
        PatternDraft = null;
        TrimDraft = null;
        MarkNewCurtain(curtain);
        StockChanged(TrimMinutes);
        return true;
    }
}
