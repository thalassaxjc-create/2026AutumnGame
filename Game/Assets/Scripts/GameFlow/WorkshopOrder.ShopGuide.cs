public sealed partial class WorkshopOrder
{
    // Quotes never call Submit or select an item. Match the stock ordering and the
    // same day price, material multiplier and rounding as a real hand-in.
    internal bool TryQuoteSheet(SheetStyle style, out QualityGrade grade, out int pay)
    {
        grade = default;
        pay = 0;
        if (IsTeachingDay || ZhouOrder || CurrentPhase != Phase.ReadyToSubmit || !NeedsStyle(style))
            return false;
        foreach (var curtain in curtainStock)
        {
            if (!IsOrderCurtain(curtain) || !curtain.Style.Matches(style)) continue;
            grade = curtain.Grade;
            int price = BasePrice * (curtain.UsedSpotted ? 2 : 1);
            pay = ValueCurtain(price, Coefficient(grade), MaterialCoefficient(curtain));
            return true;
        }
        return false;
    }

    // The paper mill's three pieces must remain plain to the order matcher. In
    // the bag, show the repair rather than implying the player made all three.
    internal (string name, string note, CurtainPatternKind image) DescribeBagSheet(BagCurtain piece)
    {
        if (ZhouOrder && piece.Finish == Surface.Dry)
        {
            if (piece.Id == threadRepairCurtain?.Id)
                return ("补线旧帘", "顺着龟纹，接回断线", CurtainPatternKind.Turtle);
            if (piece.Id == warpRepairCurtain?.Id)
                return ("压边旧帘", "翘起的松边已压平", CurtainPatternKind.None);
            if (piece.Id == festival.TrialId)
                return ("试捞新帘", null, piece.Style.Pattern);
        }
        return (piece.Name, null, piece.Style.Pattern);
    }

    // A bag is shown newest first, whereas a workstation takes its oldest eligible
    // piece. Never put a price or a destination on a different sheet of the same style.
    internal string SheetDestination(BagCurtain piece)
    {
        if (!CanExplore || running.HasValue) return "";
        if (piece.Finish == Surface.Woven)
            return CanPlay(Stage.Lacquer) && FirstCurtain(CurtainState.Woven)?.Id == piece.Id
                ? "去漆台刷大漆" : "";
        if (piece.Finish == Surface.Wet)
            return CanStartDrying && FirstCurtain(CurtainState.Lacquered)?.Id == piece.Id
                ? "挂上阴干架" : "";
        if (piece.Style.Pattern == CurtainPatternKind.Ribbed)
        {
            if (CanSellToCollector && BestRibbedCurtain()?.Id == piece.Id)
                return $"东头富商出价 {CollectorOffer} 元";
            if (CollectorComingTomorrow && piece.Grade <= QualityGrade.A) return "明天带给集市东头的富商";
            if (CollectorAvailable && piece.Grade > QualityGrade.A) return "富商只收 A 级及以上";
        }
        if (IsTeachingDay)
            return piece.Id == ailinCurtain?.Id && CanUsePatternStation ? "到纹样台教艾琳扎花" : "";
        if (ZhouOrder)
        {
            if (piece.Id != festival.TrialId && piece.Id != threadRepairCurtain?.Id && piece.Id != warpRepairCurtain?.Id)
                return "";
            if (PendingTrial) return "院里找老周试捞";
            if (CurrentPhase == Phase.ReadyToSubmit) return "带三张帘给老周验收";
            if (NeedsThreadRepair || NeedsWarpRepair) return "院里找老周领旧帘";
            return "";
        }
        if (FindDeliverable()?.Id == piece.Id && TryQuoteSheet(piece.Style, out _, out int pay))
            return $"电脑交单 · 可收 {pay} 元";
        if (CurrentPhase is Phase.Home or Phase.NewOrder) return "";
        for (int i = 0; i < RequiredSheets; ++i)
        {
            if (IsSheetDelivered(i) || IsSheetReady(i)) continue;
            var goal = RequestedSheet(i);
            if (goal.Pattern != CurtainPatternKind.None && CanUsePatternStation && PatternCurtain()?.Id == piece.Id)
                return "纹样台 · " + goal.Name;
            if (goal.Edge != CurtainEdgeStyle.None && CanUseTrimStation && TrimCurtain()?.Id == piece.Id)
                return "上漆边台 · " + goal.Name;
        }
        return "";
    }
}
