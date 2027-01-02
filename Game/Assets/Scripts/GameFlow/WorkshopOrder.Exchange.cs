public sealed partial class WorkshopOrder
{
    // On days 1–3 this is the only fee the rival can be paid. It is already
    // included in the saved ledger and is cleared at the start of each day.
    internal const int BlankPrice = 35;
    const string SharedBlankEntry = "小皮的备用帘";
    internal int SharedBlanks
    {
        get
        {
            int count = 0;
            foreach (var entry in Journal.Events)
                if (entry.Title == SharedBlankEntry) count++;
            return count;
        }
    }

    internal string RivalReply()
    {
        int times = SharedBlanks;
        int difference = Funds - XiaoPiFunds;
        if (times > 0)
        {
            if (difference < 0 && -difference == times * BlankPrice)
                return "小皮：等等……我比你多挣的，刚好是你给的工钱？";
            return times == 1 ? "小皮：那张我编的帘坯，落款能不能也带上我？" :
                $"小皮：我替你编了 {times} 张帘坯。下回你编，我刷漆。";
        }
        for (int i=0;i<Settlements.Count;i++)
            if (Settlements[i].XiaoPiPenalized)
                return "小皮：那天过水桶里一股怪味儿。下次咱俩共用一桶，成吗？";
        if (XiaoBaiFunds > Funds && XiaoBaiFunds > XiaoPiFunds)
            return "小皮：我算了两遍。咱俩真得让七坨先挑工位？";
        if (difference == 0) return "小皮：连零头都一样。靠窗那张桌子，一人一半吧。";
        if (difference > 0 && difference <= 30)
            return $"小皮：就差 {difference} 元。早知道我也去接点零活了。";
        if (difference < 0 && difference >= -30)
            return $"小皮：我才多挣了 {-difference} 元。你再接一件零活就悬了。";
        return difference > 0 ? "小皮：往后我坐你旁边。你走梭的时候，手抬高点，给我看看。" :
            "小皮：我挑好工位了，靠窗那张。旁边的凳子没搬走，给你留着。";
    }

    internal bool TookBlank => Days <= 3 && partnerIncome == BlankPrice;
    internal bool CanOfferBlank => Days <= 3 && CurrentPhase == Phase.Production &&
        !running.HasValue && !DayEnded && DeliveredCount == 1 && festival.WovenToday == 1 &&
        festival.CoatedToday == 1 && partnerIncome == 0 && !XiaoPiSabotaged &&
        CompletedSteps == 0 && WorkshopInventory.TrackedCraft?.IsProcessingBamboo != true;

    internal bool CanExchangeBlank => CanOfferBlank && Funds >= BlankPrice && WorkshopInventory.GreenBamboo > 0;

    internal bool TryExchangeBlank()
    {
        if (!CanExchangeBlank || !GreenBambooBag.TryTakeOne()) return false;
        ChangeFunds(-BlankPrice);
        XiaoPiFunds += BlankPrice;
        partnerIncome += BlankPrice;
        var piece = new Curtain(QualityGrade.B, false, false);
        curtainStock.Add(piece);
        MarkNewCurtain(piece);
        Journal.AddEvent(SharedBlankEntry, "“竹子明天还用得上。别忘了，工钱可算在我这边。”\n换来一张 B 级帘坯，余下的活儿自己接着做。", announce: false);
        StockChanged();
        return true;
    }
}
