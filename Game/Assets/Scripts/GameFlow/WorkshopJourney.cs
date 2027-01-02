using Job = WorkshopOrder.StreetJob;
using Step = BambooCraftProgress.Step;

/// <summary>One instruction shared by the receipt, the backpack introduction, and the scene guide.</summary>
internal static class WorkshopJourney
{
    internal enum Stop { None, Elder, Uncle, Zhou, Ailin, Computer, Grove, Bench, Loom, Brush, Rack, Wait, Pattern, Edge, Clock, Reserve }
    internal enum Errand { None, Notice, Review, Scuffle, Register, Collector, Paper, Tip, Tools }
    internal readonly struct Cue
    {
        internal readonly Stop Place;
        internal readonly string Line;
        internal Cue(Stop place, string line) { Place = place; Line = line; }
        internal bool AtWorkshop => Place is Stop.Computer or Stop.Bench or Stop.Loom or Stop.Brush or Stop.Rack or Stop.Pattern or Stop.Edge;
    }

    // Follow the exterior spawn, not the nearest interior threshold.
    internal static string ExitFor(Stop step, Errand visit, bool readyToTeach)
    {
        if (visit != Errand.None) return SceneTransitionState.SpawnWorkshopSouth;
        return step switch
        {
            Stop.Grove => SceneTransitionState.SpawnWorkshopNorth,
            Stop.Ailin when readyToTeach => null,
            Stop.Zhou or Stop.Uncle or Stop.Ailin or Stop.Elder or Stop.Reserve => SceneTransitionState.SpawnWorkshopSouth,
            _ => null
        };
    }

    internal static string DoorName(string spawn) => spawn switch
    {
        SceneTransitionState.SpawnWorkshopNorth => "竹林侧门",
        SceneTransitionState.SpawnWorkshopSouth => "南街正门",
        _ => "门"
    };

    // Save previews must read only the recorded step, not the running lesson.
    internal static string PaperAction(int step, bool brief) => step switch
    {
        0 => brief ? "提醒艾琳放平" : "和艾琳交谈，提醒她放平帘面再捞纸",
        1 => brief ? "帮艾琳揭纸" : "找艾琳，从下沿揭起第一张纸",
        2 => brief ? "给纸盖村印" : "找艾琳，在纸的右下角盖村印",
        _ => brief ? "选纸的去处" : "和艾琳决定这张纸留在哪里"
    };

    internal static string SheetTitle(WorkshopOrder o) => o.Days switch
    {
        2 or 3 => o.OrderName + "各一张",
        4 or 5 => o.OrderName,
        _ => "普通宣纸帘 · 两张"
    };

    internal static string BenchStep(Step step) => step switch
    {
        Step.Splitting => "接着劈竹",
        Step.RoughReady or Step.Scraping or Step.StripFinished => "刮掉竹青",
        Step.BatchFinished or Step.GatePassing or Step.GateResult => "把竹条平推过剑门，压匀厚薄",
        Step.DrawingReady or Step.Drawing => "把竹条抽成丝",
        _ => "先劈开竹子"
    };

    internal static Cue Resolve(WorkshopOrder o)
    {
        // During the few frames between closing a station and returning to the floor,
        // CanPlay is false at every bench. Avoid ever sending a working artisan back for a stalk.
        if (o.ActiveBench == WorkshopOrder.Stage.Weaving) return new Cue(Stop.Loom, "正在编帘，收帘后到漆台");
        if (o.ActiveBench == WorkshopOrder.Stage.Lacquer) return new Cue(Stop.Brush, "正在刷漆，刷好送到晾晒架");
        switch (o.CurrentPhase)
        {
            case WorkshopOrder.Phase.Village: return new Cue(Stop.Elder,"走近村口大爷，按 E 问路");
            case WorkshopOrder.Phase.Home: return new Cue(Stop.Uncle, o.Days == 1 ? "去舅舅家院里，听听怎么比" : "去院里找舅舅，问今天的活");
            case WorkshopOrder.Phase.NewOrder: return new Cue(Stop.Computer,"到工坊电脑，点「订单」接活");
            case WorkshopOrder.Phase.ReadyToSubmit:
                if (o.ReturnToZhou) return new Cue(Stop.Zhou, "带三张帘回院，找老周验收");
                return new Cue(Stop.Computer, $"{o.NextSheetStyle.Name}做好了，去工坊电脑交单");
            case WorkshopOrder.Phase.OrderComplete:
                if (o.CanWaitForSteward) return new Cue(Stop.Clock,"已交齐 · 点时钟可等府上开门验纸");
                if (o.IsTeachingDay) return new Cue(Stop.Uncle, "回院找舅舅，结算五天的账");
                return new Cue(Stop.Clock, o.ZhouOrder ? "老周已签收，点时钟收工" : "今天交齐了，点左上角时钟收工");
            case WorkshopOrder.Phase.Complete: return new Cue(Stop.None, "今日已收工");
            case WorkshopOrder.Phase.Production: break;
            default: return new Cue(Stop.None,"");
        }
        if (o.IsTeachingDay)
        {
            if (!o.CanTeachLesson) return new Cue(Stop.Clock, "艾琳已启程，点时钟收工");
            if (!o.LessonPrepared) return new Cue(Stop.Ailin, "到院子东窗边，给艾琳挑一张样帘");
            if (o.LessonAdviceGiven)
                return new Cue(Stop.Ailin, o.PaperLesson ? PaperAction(o.PaperStep, false) : "把扎花帘交给艾琳");
            if (o.CurrentLesson == WorkshopOrder.LessonBeat.Advice)
                return new Cue(Stop.Ailin, "找艾琳，一起看看扎花帘的花心");
            if (o.CurrentLesson == WorkshopOrder.LessonBeat.Pattern && o.PatternDraft is { } draft)
                return new Cue(Stop.Pattern, draft.CanConfirm ? "回纹样台，对照艾琳的扎花帘" :
                    draft.CompletedRows == 0 ? "回纹样台，先织一道给艾琳看" : "回纹样台，帮艾琳扶梭");
            return o.CurrentLesson switch
            {
                WorkshopOrder.LessonBeat.Scrape => new Cue(Stop.Bench, "带艾琳回工坊，教她剐青"),
                WorkshopOrder.LessonBeat.Weave => new Cue(Stop.Loom, "去工坊编帘台给艾琳做示范"),
                _ => new Cue(Stop.Pattern, "去工坊纹样台，带艾琳扎花")
            };
        }
        if (o.ZhouOrder && !o.ReturnToZhou && (o.PendingTrial || o.NeedsThreadRepair || o.NeedsWarpRepair) &&
            o.MinutesUntilClose <= (o.NeedsWarpRepair ? 10 : 20))
            return new Cue(Stop.Clock,"老周来不及验这批了，点时钟收工");
        if (o.PendingTrial) return new Cue(Stop.Zhou, "把新帘拿到院里，让老周试捞");
        if (o.NeedsThreadRepair) return new Cue(Stop.Zhou, "回院找老周，补旧帘的断线");
        if (o.NeedsWarpRepair) return new Cue(Stop.Zhou, "回院找老周，压平第二张的翘边");
        if (o.CanCollectDried) return new Cue(Stop.Rack, "帘干了，去工坊晾晒架按 E 收帘");
        if (o.PlainCurtains > 0 && o.IsPatternOrder && o.MinutesUntilClose < o.MinutesNeededForPatternConfirmation)
            return new Cue(Stop.Clock,"今晚来不及织纹，素帘可留到明天用");
        if (o.PlainCurtains > 0 && o.RequiresVermilionTrim && o.MinutesUntilClose < o.MinutesNeededForTrimConfirmation)
            return new Cue(Stop.Clock,"今晚来不及包边，素帘可收入背包");
        if (o.GetStatus(WorkshopOrder.Stage.Pattern) == WorkshopOrder.StageStatus.Available)
            return new Cue(Stop.Pattern, $"去纹样台，照「{CurtainPatternDesign.Get(o.NextSheetStyle.Pattern).Name}」织");
        if (o.GetStatus(WorkshopOrder.Stage.VermilionTrim) == WorkshopOrder.StageStatus.Available)
            return new Cue(Stop.Edge, $"去漆台旁包边，选「{o.NextSheetStyle.Name}」");
        if (o.CanStartDrying) return new Cue(Stop.Rack,"把漆帘放到工坊晾晒架");
        if (o.IsDrying)
        {
            int ready = o.Hour * 60 + o.Minute + o.RemainingDryingMinutes;
            bool stillNeed = o.Days <= 3 && o.DeliveredCount + o.DryingCurtains < o.RequiredSheets;
            if (stillNeed && o.CanPlay(WorkshopOrder.Stage.Lacquer))
                return new Cue(Stop.Brush, "前一张在晾，给下一张刷漆");
            if (stillNeed && o.CanPlay(WorkshopOrder.Stage.Weaving))
                return new Cue(Stop.Loom, "前一张在晾，竹丝够编下一张");
            if (stillNeed && o.HasBamboo)
                return new Cue(Stop.Bench,"前一张在晾，去篾竹台备下一张");
            if (ready < 1440 && o.RemainingDryingMinutes + o.WorkAfterDrying >= o.MinutesUntilClose)
                return new Cue(Stop.Wait,"今晚来不及交单，素帘能留到明天");
            return new Cue(Stop.Wait, ready >= 1440 ? "这张帘要过夜，明天可收" :
                $"{ready / 60:00}:{ready % 60:00} 帘干 · 点时钟等候");
        }
        if (o.CanPlay(WorkshopOrder.Stage.Lacquer)) return new Cue(Stop.Brush, "到工坊漆台，给编好的帘刷漆");
        if (o.CanPlay(WorkshopOrder.Stage.Weaving)) return new Cue(Stop.Loom, "竹丝够了，去工坊编帘台");
        if (o.CanTakeReserve) return new Cue(Stop.Reserve,"竹林采完了，去北街铁匠铺取备用竹");
        if (o.NeedsBamboo) return new Cue(Stop.Grove, "去竹林取一根青竹，做一张帘");
        return new Cue(Stop.Bench, "到工坊篾竹台，" + BenchStep(WorkshopInventory.TrackedCraft?.Stage ?? Step.PlaceBamboo));
    }

    internal static bool Available(WorkshopOrder o, Errand job)
    {
        if (!o.CanExplore || o.CurrentPhase == WorkshopOrder.Phase.Home) return false;
        return job switch
        {
            Errand.Notice => !o.TeaNoticeCompleted && o.MinutesUntilClose > WorkshopOrder.TeaNoticeMinutes,
            Errand.Review => o.JobOpen(Job.Review),
            Errand.Scuffle => o.JobOpen(Job.Scuffle),
            Errand.Register => o.JobOpen(Job.Scholarship),
            Errand.Collector => o.CanSellToCollector || o.CanReadSwatches,
            Errand.Paper => o.CanInspectOfficialPaper && o.MinutesUntilClose > WorkshopOrder.OfficialJobMinutes,
            Errand.Tip => o.CanBuyOfficialTip && o.TeaNoticeCompleted,
            Errand.Tools => !o.HasDrawingComb && o.Funds >= WorkshopOrder.DrawingCombPrice,
            _ => false
        };
    }

    // No lottery, no recurring task popups. Offer a destination at a natural break in the work.
    internal static Errand DogTrail(WorkshopOrder order)
    {
        // Lead with the delivery slip. A visitor who starts late should still see
        // the sentence they wrote on the poster before confronting its owner.
        if (Available(order, Errand.Review)) return Errand.Review;
        if (Available(order, Errand.Scuffle)) return Errand.Scuffle;
        if (Available(order, Errand.Register)) return Errand.Register;
        return Available(order, Errand.Notice) ? Errand.Notice : Errand.None;
    }

    internal static Errand Suggest(WorkshopOrder o, Stop stop)
    {
        if (stop != Stop.Wait && stop != Stop.Clock &&
            !(o.IsDrying && stop is Stop.Bench or Stop.Loom or Stop.Brush)) return Errand.None;
        if (Available(o, Errand.Paper)) return Errand.Paper;
        if (o.CanSellToCollector && Available(o, Errand.Collector)) return Errand.Collector;
        if (o.TeaNoticeAccepted && Available(o, Errand.Notice)) return Errand.Notice;
        if (Available(o, Errand.Register)) return Errand.Register;
        if (Available(o, Errand.Scuffle)) return Errand.Scuffle;
        if (Available(o, Errand.Review)) return Errand.Review;
        if (Available(o, Errand.Notice)) return Errand.Notice;
        if (Available(o, Errand.Collector)) return Errand.Collector;
        if (Available(o, Errand.Tip)) return Errand.Tip;
        if (Available(o, Errand.Tools)) return Errand.Tools;
        return Errand.None;
    }

    internal static string Invitation(WorkshopOrder o, Errand job) => job switch
    {
        Errand.Notice => "王老板缺张告示 · 茶水费 30 元",
        Errand.Review => "徐姐要替七坨写好评 · 稿费 15 元",
        Errand.Scuffle => o.JobDone(Job.Review) ? "有人拿你写的好评在北街揽客" : "北街有人冒用七坨的名字",
        Errand.Register => "村口贴了返乡补贴名单 · 20 元",
        Errand.Collector when !o.CanSellToCollector => $"富商请你辨罗纹 · 空手也能去 · {WorkshopOrder.SwatchReward} 元",
        Errand.Collector => $"东头富商愿出 {o.CollectorOffer} 元收罗纹帘",
        Errand.Paper => "府上缺人验纸 · 每张 30 元",
        Errand.Tip => "王老板听说府上在招人 · 消息费 50 元",
        Errand.Tools => "铁匠的双排丝梳能少抽一轮 · 25 元",
        _ => ""
    };
}

public sealed partial class WorkshopOrder
{
    // UI focus travels between scenes with this run. It never accepts or settles an errand.
    internal WorkshopJourney.Errand PinnedOuting { get; private set; }
    int pinnedDay;

    // Discovery belongs to the current play session, not a particular HUD.
    // Entering a door must not replay every journal hint.
    int knownJobs, visitedAreas, announcedJobs;
    internal float FirstStepsRemaining = 12f;
    int DiscoverableJobs()
    {
        if (!OrderSlip.CanList(this)) return 0;
        int mask = 0;
        for (int i = 1; i < (int)WorkshopJourney.Errand.Tools; ++i)
            if (WorkshopJourney.Available(this,(WorkshopJourney.Errand)i)) mask |= 1 << i;
        return mask;
    }

    internal bool NewSideJobsGone() => (DiscoverableJobs() & announcedJobs) == 0;

    internal void ReadJourneyHints(WorkshopJourney.Stop stop)
    {
        announcedJobs = 0;
        knownJobs |= DiscoverableJobs();
        visitedAreas |= Area(stop);
    }

    static int Area(WorkshopJourney.Stop stop) => stop switch
    {
        WorkshopJourney.Stop.Uncle or WorkshopJourney.Stop.Zhou or WorkshopJourney.Stop.Ailin => 1,
        WorkshopJourney.Stop.Computer or WorkshopJourney.Stop.Bench or WorkshopJourney.Stop.Loom or
            WorkshopJourney.Stop.Brush or WorkshopJourney.Stop.Rack or WorkshopJourney.Stop.Edge or WorkshopJourney.Stop.Pattern => 2,
        WorkshopJourney.Stop.Grove => 4,
        WorkshopJourney.Stop.Reserve => 8,
        _ => 0
    };

    internal bool TryJourneyHint(WorkshopJourney.Stop stop, out bool side)
    {
        side = false;
        int area = Area(stop);
        if ((visitedAreas & area) == 0 && area != 0)
        {
            visitedAreas |= area;
            return true;
        }
        int open = DiscoverableJobs();
        announcedJobs = open & ~knownJobs;
        if (announcedJobs == 0) return false;
        knownJobs |= open;
        side = true;
        return true;
    }

    internal bool HasPawPrint => JobDone(StreetJob.Review) && JobDone(StreetJob.Scuffle) && JobDone(StreetJob.Scholarship);
    internal void PinOuting(WorkshopJourney.Errand job)
    {
        PinnedOuting = WorkshopJourney.Available(this, job) ? job : WorkshopJourney.Errand.None;
        pinnedDay = Days;
    }
    internal WorkshopJourney.Errand CurrentOuting()
    {
        if (pinnedDay != Days || !WorkshopJourney.Available(this, PinnedOuting)) PinnedOuting = WorkshopJourney.Errand.None;
        return PinnedOuting;
    }
}
