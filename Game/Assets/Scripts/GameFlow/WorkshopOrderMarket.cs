public sealed partial class WorkshopOrder
{
    public const int GreenBambooSalePrice = 15;
    public const int SpottedBambooPurchasePrice = 100;
    public const int SpottedBambooSalePrice = 60;
    public const int TeaNoticeMinutes = 30;
    public const int TeaNoticeReward = 30;
    public const int SpottedBambooPenalty = 100;
    public const int ThreadBundle = 100;
    public const int ThreadBundlePrice = 40;
    public const int ScrapBundle = 25;
    public const int ScrapBundlePrice = 5;
    public const int BrightenerPrice = 20;
    public const int SabotagePenalty = 100;
    public const int CollectorBasePrice = 200;
    public const int KnifeUpgradePrice = 20;
    public const int ShuttleUpgradePrice = 30;
    public const int DrawingCombPrice = 25;
    public const int OfficialTipPrice = 50;
    public const int OfficialPaperPay = 30;
    public const int OfficialJobReward = OfficialPaperPay * PaperInspectionRound.SheetCount;
    public const int OfficialJobMinutes = 30;
    public const int NightMarketOpeningHour = 18;
    public const int OfficialOpeningHour = 18;
    public const int OfficialClosingHour = 24;

    int collectorVisitDay;
    int collectorSaleDay;
    int nightTraderNoticeDay;
    bool theftAttemptResolved;
    int lastSabotageDay;
    bool spottedGroveHarvested;

    public int SpottedBamboo { get; private set; }
    public int Brightener { get; private set; }
    public bool TeaOwnerGreeted { get; internal set; }
    public bool OfficialStewardGreeted { get; internal set; }
    public bool TeaNoticeAccepted { get; private set; }
    public bool TeaNoticeCompleted { get; private set; }
    public bool HasUpgradedKnife { get; private set; }
    public bool HasAutomaticShuttle { get; private set; }
    public bool HasDrawingComb { get; private set; }
    public int CollectorSaleAmount { get; private set; }
    public bool HasOfficialTip { get; private set; }
    internal bool OfficialTipUnlocked => Days >= 2;
    internal bool CanBuyOfficialTip => OfficialTipUnlocked && CanVisitTeaStall && !HasOfficialTip &&
        Funds >= OfficialTipPrice;
    public bool OfficialJobCompleted { get; private set; }
    public PaperInspectionRound OfficialInspection { get; private set; }
    public int OfficialJobPay => OfficialJobCompleted ? OfficialInspection.Correct * OfficialPaperPay : 0;
    public bool OfficialStewardAvailable => CanDoSideQuests && HasOfficialTip &&
        Hour >= OfficialOpeningHour && Hour < OfficialClosingHour;
    public bool CanInspectOfficialPaper => OfficialStewardAvailable && !OfficialJobCompleted && !running.HasValue &&
        Hour * 60 + Minute + OfficialJobMinutes <= OfficialClosingHour * 60;
    public bool CanDoSideQuests => !DayEnded && (CurrentPhase == Phase.Village || CanExplore);
    public bool CanVisitTeaStall => CanDoSideQuests;
    public bool CanVisitSpottedGrove => CanDoSideQuests;
    public bool HasCollectorTip => collectorVisitDay > 0;
    public bool CollectorComingTomorrow => HasCollectorTip && collectorVisitDay == Days + 1;
    public bool CollectorVisiting => CanDoSideQuests && Days == collectorVisitDay;
    public bool CollectorAvailable => CollectorVisiting && !CollectorBoughtToday;
    public bool CollectorBoughtToday => collectorSaleDay == Days;
    // Bits 0..7 are street jobs, 8..15 keep the outcomes without payment.
    // Keep the single visit outcome in the same save record, not in a scene.
    const int MatchedSwatches = 1 << 16;
    internal const int SwatchReward = 15;
    internal bool CanReadSwatches => CollectorAvailable && !running.HasValue && (festival.QuestBits & MatchedSwatches)==0;
    internal CurtainPatternKind Swatch(int seat) => ((seat + Days) % 3) switch
    {
        0 => CurtainPatternKind.Turtle,
        1 => CurtainPatternKind.Ribbed,
        _ => CurtainPatternKind.SingleThread
    };

    internal bool TryReadSwatches(int seat, out bool correct)
    {
        correct = false;
        if (!CanReadSwatches || seat is < 0 or > 2) return false;
        GamePersistence.SaveSafety.StateChanging();
        correct = Swatch(seat) == CurtainPatternKind.Ribbed;
        festival.QuestBits |= MatchedSwatches;
        if (correct) ChangeFunds(SwatchReward);
        else Revision++;
        Journal.AddEvent("富商的三张货签", (correct ? "我挑出了罗纹帘。富商把酬金压在货签底下。" :
            "我把" + CurtainPatternDesign.Get(Swatch(seat)).Name + "认成了罗纹。富商把两张样帘叠起来，让我再看一眼。") +
            "迎光看，罗纹的细线最密。富商另收 A 级及以上的罗纹帘，工坊的订单照旧。", announce: false, passive: true);
        return true;
    }

    public bool CanStealSpottedBamboo => CanVisitSpottedGrove && !spottedGroveHarvested && !theftAttemptResolved;
    internal bool GroveAttemptEnded => theftAttemptResolved || spottedGroveHarvested;
    public bool SpottedGroveHarvested => spottedGroveHarvested;
    public bool XiaoPiSabotaged => lastSabotageDay == Days;
    public bool BlackMarketOpen => CanDoSideQuests && Hour >= NightMarketOpeningHour;
    public bool CanSabotageXiaoPi => CanDoSideQuests && Brightener > 0 && !XiaoPiSabotaged && !TookBlank;
    public QualityGrade? CollectorCurtainGrade => BestRibbedCurtain()?.Grade;

    public bool AcceptTeaNotice()
    {
        if (!CanVisitTeaStall || TeaNoticeAccepted || TeaNoticeCompleted)
            return false;
        GamePersistence.SaveSafety.StateChanging();
        TeaNoticeAccepted = true;
        Revision++;
        SceneBgmController.NotifyVillageStoryBeat("side.tea.accept", this);
        return true;
    }

    internal bool TakeNightTraderArrivalNotice()
    {
        if (!BlackMarketOpen || nightTraderNoticeDay == Days)
            return false;
        nightTraderNoticeDay = Days;
        return true;
    }

    void ChangeFunds(int amount)
    {
        GamePersistence.SaveSafety.StateChanging();
        Funds += amount;
        TodayIncome += amount;
        if (Funds >= 500) GrantTitle(Honor.Entrepreneur);
        if (amount < 0 && Funds == 0) GrantTitle(Honor.Penniless);
        if (HasUpgradedKnife && HasAutomaticShuttle && HasDrawingComb) GrantTitle(Honor.Equipped);
        Revision++;
    }

    // No end-of-day trap if all six stalks were sold. A reserve stalk costs
    // the buyback price, even if it takes the ledger below zero. The predicate
    // goes false as soon as it reaches the bag.
    internal bool CanTakeReserve => NeedsBamboo && !running.HasValue && !DayEnded &&
        HarvestedStalks.Count >= BambooHarvest.HarvestCount && !PendingTrial && !TrialResolved;

    internal bool TakeReserve()
    {
        if (!CanTakeReserve) return false;
        ChangeFunds(-GreenBambooSalePrice);
        GreenBambooBag.AddOne();
        return true;
    }

    public bool TrySellGreenBamboo()
    {
        if (!CanExplore || !GreenBambooBag.TryTakeOne())
            return false;
        ChangeFunds(GreenBambooSalePrice);
        return true;
    }

    public bool TryBuyKnifeUpgrade()
    {
        if (!CanExplore || HasUpgradedKnife || Funds < KnifeUpgradePrice)
            return false;
        HasUpgradedKnife = true;
        MarkBagChanged();
        ChangeFunds(-KnifeUpgradePrice);
        return true;
    }

    public bool TryBuyShuttleUpgrade()
    {
        if (!CanExplore || HasAutomaticShuttle || Funds < ShuttleUpgradePrice)
            return false;
        HasAutomaticShuttle = true;
        MarkBagChanged();
        ChangeFunds(-ShuttleUpgradePrice);
        return true;
    }

    public bool TryBuyDrawingComb()
    {
        if (!CanExplore || HasDrawingComb || Funds < DrawingCombPrice) return false;
        HasDrawingComb = true;
        MarkBagChanged();
        ChangeFunds(-DrawingCombPrice);
        return true;
    }

    public bool TryBuyOfficialTip()
    {
        if (!CanBuyOfficialTip)
            return false;
        HasOfficialTip = true;
        ChangeFunds(-OfficialTipPrice);
        SceneBgmController.NotifyVillageStoryBeat("side.official.tip", this);
        return true;
    }

    public PaperInspectionRound OpenOfficialInspection()
    {
        if (!CanInspectOfficialPaper)
            return null;
        var inspection = OfficialInspection ??= new PaperInspectionRound();
        SceneBgmController.NotifyVillageStoryBeat("side.official.inspection", this);
        return inspection;
    }

    public bool TryClassifyOfficialPaper(PaperInspectionRound.Condition choice)
    {
        if (!CanInspectOfficialPaper || OfficialInspection?.TryClassify(choice) != true)
            return false;
        if (OfficialInspection.Complete)
        {
            OfficialJobCompleted = true;
            ChangeFunds(OfficialJobPay);
            AdvanceTime(OfficialJobMinutes);
        }
        return true;
    }

    public bool TryBuySpottedBamboo()
    {
        if (!CanExplore || Funds < SpottedBambooPurchasePrice)
            return false;
        SpottedBamboo++;
        MarkBagChanged();
        ChangeFunds(-SpottedBambooPurchasePrice);
        WorkshopInventory.NotifyChanged();
        return true;
    }

    public bool TrySellSpottedBamboo()
    {
        if (!CanExplore || !TryTakeSpottedBamboo())
            return false;
        ChangeFunds(SpottedBambooSalePrice);
        return true;
    }

    internal bool TryTakeSpottedBamboo()
    {
        if (DayEnded || SpottedBamboo <= 0)
            return false;
        SpottedBamboo--;
        Revision++;
        WorkshopInventory.NotifyChanged();
        return true;
    }

    static string TeaNoticeTitle(int day) => $"{DayLabel(day)} · 茶摊告示";

    public bool TryFinishTeaNotice()
    {
        if (!CanVisitTeaStall || TeaNoticeCompleted || MinutesUntilClose < TeaNoticeMinutes)
            return false;
        TeaNoticeAccepted = true;
        TeaNoticeCompleted = true;
        collectorVisitDay = Days < LastStoryDay ? Days + 1 : 0;
        ChangeFunds(TeaNoticeReward);
        AdvanceTime(TeaNoticeMinutes);
        Journal.AddEvent(TeaNoticeTitle(Days), "你帮茶摊写好告示，提醒乡亲们留心收古董的人。王老板付了茶水费。", announce: false, passive: true);
        return true;
    }

    int CollectorPrice(Curtain curtain) =>
        ValueCurtain(CollectorBasePrice, Coefficient(curtain.Grade), MaterialCoefficient(curtain));

    public int CollectorOffer => BestRibbedCurtain() is { } item && item.Grade <= QualityGrade.A
        ? CollectorPrice(item) : 0;

    public bool CanSellToCollector => CollectorAvailable && !running.HasValue && CollectorOffer > 0;

    public bool TrySellToCollector()
    {
        if (!CanSellToCollector)
            return false;
        Curtain curtain = BestRibbedCurtain();
        if (curtain == null || curtain.Grade > QualityGrade.A)
            return false;
        int reward = CollectorPrice(curtain);
        curtainStock.Remove(curtain);
        ForgetCurtainNotice(curtain.Id);
        collectorSaleDay = Days;
        CollectorSaleAmount = reward;
        ChangeFunds(reward);
        StockChanged();
        return true;
    }

    Curtain BestRibbedCurtain()
    {
        Curtain best = null;
        foreach (Curtain curtain in curtainStock)
            if (curtain.State == CurtainState.Dried && curtain.Pattern == CurtainPatternKind.Ribbed &&
                curtain.Edge == CurtainEdgeStyle.None && (best == null || curtain.Grade < best.Grade))
                best = curtain;
        return best;
    }

    public bool BeginSpottedBambooAttempt()
    {
        if (!CanStealSpottedBamboo) return false;
        theftAttemptResolved = false;
        SceneBgmController.NotifyVillageStoryBeat("side.grove.begin", this);
        return true;
    }

    public bool TryResolveSpottedBambooTheft(bool caught)
    {
        if (!CanStealSpottedBamboo || theftAttemptResolved)
            return false;
        theftAttemptResolved = true;
        GrantTitle(Honor.BambooSuspect);
        if (caught)
            ChangeFunds(-SpottedBambooPenalty);
        else
        {
            spottedGroveHarvested = true;
            SpottedBamboo += 2;
            MarkBagChanged();
            Revision++;
            WorkshopInventory.NotifyChanged();
        }
        return true;
    }

    public bool TrySellThreads(bool defective)
    {
        int count = defective ? ScrapBundle : ThreadBundle;
        if (!BlackMarketOpen || !WorkshopInventory.TradeThreads(count, defective))
            return false;
        ChangeFunds(defective ? ScrapBundlePrice : ThreadBundlePrice);
        return true;
    }

    public bool TryBuyBrightener()
    {
        if (!BlackMarketOpen || Funds < BrightenerPrice)
            return false;
        Brightener++;
        MarkBagChanged();
        ChangeFunds(-BrightenerPrice);
        WorkshopInventory.NotifyChanged();
        return true;
    }

    public bool TrySabotageXiaoPi()
    {
        if (!CanSabotageXiaoPi)
            return false;
        Brightener--;
        lastSabotageDay = Days;
        Revision++;
        WorkshopInventory.NotifyChanged();
        return true;
    }
}
