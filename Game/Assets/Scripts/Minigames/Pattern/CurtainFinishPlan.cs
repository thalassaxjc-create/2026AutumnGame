/// <summary>
/// A station works on one dry blank. Different samples on that blank share the same
/// material until confirmation. Count finished sheets as well as deliveries when
/// deciding whether a sample is still needed.
/// </summary>
internal readonly struct CurtainFinishPlan
{
    enum Use { Practice, Order, Repair, Lesson, Stocked, Delivered, Extra, Locked }
    readonly Use use;
    readonly bool collector;
    readonly bool plainOrder;

    internal bool Wanted => use is Use.Order or Use.Repair or Use.Lesson;
    internal bool Allowed => use != Use.Locked;
    internal bool NeedsConsent => use is Use.Stocked or Use.Delivered or Use.Extra;
    internal string Label => use switch
    {
        Use.Order => "还缺一张",
        Use.Repair => "老周的旧帘",
        Use.Lesson => "艾琳选的",
        Use.Stocked => "已备好",
        Use.Delivered => "已交",
        Use.Extra when collector => "富商收购",
        Use.Extra => "另做",
        _ => ""
    };

    internal string Warning => use switch
    {
        Use.Stocked => "这款已经备好。再做一张会多用一张阴干素帘。",
        Use.Delivered => "这款已经交过。再做一张会多用一张阴干素帘。",
        Use.Extra when collector => "富商只收综合 A 级以上的罗纹帘。另做会用掉一张阴干素帘。",
        Use.Extra when plainOrder => "这单要素帘。加了花样就不能按素帘交单。",
        Use.Extra => "订单用不上这款。另做会用掉一张阴干素帘。",
        _ => ""
    };

    internal CurtainFinishPlan(WorkshopOrder order, CurtainPatternKind pattern = CurtainPatternKind.None,
        CurtainEdgeStyle edge = CurtainEdgeStyle.None)
    {
        collector = false;
        plainOrder = false;
        if (order == null)
        {
            use = Use.Practice;
            return;
        }
        bool patternTable = pattern != CurtainPatternKind.None;
        if (patternTable && order.IsTeachingDay)
        {
            use = pattern == order.AilinPattern ? Use.Lesson : Use.Locked;
            return;
        }
        if (patternTable ? order.HasThreadRepairBlank : order.HasWarpRepairBlank)
        {
            var repair = order.RequestedSheet(patternTable ? 0 : 1);
            use = repair.Pattern == pattern && repair.Edge == edge ? Use.Repair : Use.Locked;
            return;
        }
        use = Use.Extra;
        collector = pattern == CurtainPatternKind.Ribbed && order.CollectorAvailable;
        // A spare blank cannot substitute for either customer's own curtain.
        if (order.Days >= 4) return;
        var style = new WorkshopOrder.SheetStyle(pattern, edge);
        for (int i = 0; i < order.RequiredSheets; ++i)
        {
            if (!order.RequestedSheet(i).Matches(style))
            {
                if (order.Days == 1 && order.NeedsStyle(default)) plainOrder = true;
                continue;
            }
            if (order.IsSheetDelivered(i))
            {
                if (use != Use.Stocked) use = Use.Delivered;
                continue;
            }
            if (order.IsSheetReady(i))
            {
                use = Use.Stocked;
                continue;
            }
            use = Use.Order;
            break;
        }
    }
}
