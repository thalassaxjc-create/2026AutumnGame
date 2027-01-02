using System.Collections.Generic;
using Step = BambooCraftProgress.Step;

public sealed partial class WorkshopOrder
{
    // The live journey reads WorkshopInventory. Menu cards must use the saved projection,
    // even while a different playthrough is running underneath the load dialog.
    internal static string ResumePoint(GameStateSnapshot state)
    {
        var o = state.Order;
        bool zhou = o.Days == 4 && o.Festival?.ZhouOrder == true;
        switch (o.CurrentPhase)
        {
            case Phase.Opening: return "初到村里";
            case Phase.Village: return "问村口大爷";
            case Phase.Home: return "院里找舅舅";
            case Phase.NewOrder: return "工坊电脑接单";
            case Phase.ReadyToSubmit: return zhou ? "请老周验收" : "工坊电脑交单";
            case Phase.OrderComplete: return o.Days == 5 ? "找舅舅结账" : "时钟收工";
            case Phase.Complete: return "已收工";
        }
        if (o.Days == 5)
        {
            if (o.TaughtLesson.HasValue) return "找舅舅结账";
            if (!o.LessonPrepared) return o.Festival?.AilinOrder != true && o.minuteOfDay >= LessonClosingHour * 60
                ? "时钟收工" : "给艾琳挑样帘";
            if (o.LessonAdviceGiven) return o.Festival?.AilinOrder == true
                ? WorkshopJourney.PaperAction(o.Festival.PaperStep, true) : "交还扎花帘";
            return o.CurrentLesson switch
            {
                LessonBeat.Scrape => "教艾琳剐青",
                LessonBeat.Weave => "教艾琳编帘",
                LessonBeat.Pattern => "教艾琳扎花",
                _ => "提醒艾琳放平"
            };
        }
        if (o.Days == 4 && (!zhou || o.TrialResolved))
        {
            if (!o.ThreadRepaired && o.Deliveries.Count == 0) return "找老周补断线";
            if (!o.WarpRepaired && (zhou || o.Deliveries.Count > 0)) return "找老周压翘边";
            return zhou ? "请老周验收" : o.WarpRepaired ? "包边" : "织纹";
        }

        bool plain = false, wet = false, drying = false, woven = false;
        if (o.StockIds.Length > 0)
        {
            var ids = new HashSet<string>(o.StockIds);
            foreach (var piece in o.Curtains)
            {
                if (!ids.Contains(piece.Id) || zhou && piece.Id != o.Festival.TrialId) continue;
                switch ((CurtainState)piece.State)
                {
                    case CurtainState.OnRack: return "晾晒架收帘";
                    case CurtainState.Dried:
                        plain |= piece.Pattern == CurtainPatternKind.None && piece.Edge == CurtainEdgeStyle.None;
                        break;
                    case CurtainState.Lacquered: wet = true; break;
                    case CurtainState.Drying: drying = true; break;
                    case CurtainState.Woven: woven = true; break;
                }
            }
        }
        if (plain && zhou) return "找老周试捞";
        if (plain && o.Days == 2) return "纹样台织纹";
        if (plain && o.Days == 3) return "漆台旁包边";
        if (wet) return "上架阴干";
        if (drying) return "等帘阴干";
        if (woven) return "刷大漆";
        var inventory = state.Inventory;
        var craft = inventory.TracksSessionCraft ? state.Craft : inventory.OtherTrackedCraft;
        if (craft != null && craft.ThreadCount + craft.DefectiveThreadCount >= BambooCraftProgress.ThreadsPerBatch)
            return "编帘";
        return craft?.Stage switch
        {
            Step.BatchFinished or Step.GatePassing or Step.GateResult => "过剑门",
            Step.DrawingReady or Step.Drawing => "抽丝",
            Step.RoughReady or Step.Scraping or Step.StripFinished => "剐青",
            Step.Splitting => "劈竹",
            _ when state.GreenBamboo > 0 || o.SpottedBamboo > 0 => "篾竹台劈竹",
            _ when o.HarvestedStalks?.Length >= BambooHarvest.HarvestCount =>
                "铁匠铺取备用竹",
            _ => "竹林采青竹"
        };
    }
}
