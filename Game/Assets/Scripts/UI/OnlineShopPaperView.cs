using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Order = WorkshopOrder;
using Sheet = WorkshopOrder.SheetStyle;

/// <summary>The computer shows where to go, what to take and what it is worth.
/// Only the village sellers and order desk own transactions.</summary>
public sealed class OnlineShopPaperView : MonoBehaviour
{
    static readonly string[] Names = { "材料", "工具", "成品" };
    readonly HandbookInk[] tabs = new HandbookInk[3];
    readonly TMP_Text[] labels = new TMP_Text[3];
    readonly Row[] rows = new Row[5];
    RectTransform paper;
    TMP_Text note, hint;
    Button previous, next;
    Order shown;
    int revision, stock, rowCount;
    public int Category { get; private set; }

    static TMP_Text Line(Transform parent, string key, Rect box, float size, TextAlignmentOptions align)
    {
        var text = PaperUI.Text(parent, key, "", box, size);
        text.alignment = align;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * .58f;
        text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Truncate;
        return text;
    }

    public void Build()
    {
        if (paper != null) return;
        paper = PaperUI.Art(transform, "商店底图素材", new Rect(.11f,.02f,.375f,.96f)).rectTransform;
        var right = PaperUI.Region(transform, "商店同源背包", new Rect(.51f,.02f,.47f,.96f));
        right.gameObject.AddComponent<InventoryPaperView>().Build();
        Line(paper, "商店标题", new Rect(.09f,.892f,.82f,.077f), 65, TextAlignmentOptions.Center).text = "村里铺子";
        var nav = new Navigation { mode = Navigation.Mode.None };
        previous = PaperUI.Arrow(paper, "上一分类", new Rect(.055f,.804f,.10f,.074f), 90, () => Select(Category-1));
        next = PaperUI.Arrow(paper, "下一分类", new Rect(.845f,.804f,.10f,.074f), -90, () => Select(Category+1));
        previous.navigation = next.navigation = nav;
        for (int i = 0; i < Names.Length; ++i)
        {
            int target = i;
            var tab = tabs[i] = HandbookInk.Add(paper, Names[i]+"分类", new Rect(.18f+i*.222f,.803f,.195f,.073f),
                HandbookInk.Motif.Bookmark);
            tab.raycastTarget = true;
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = tab;
            button.navigation = nav;
            button.onClick.AddListener(() => Select(target));
            var label = labels[i] = Line(tab.transform, "分类标题", new Rect(0,.04f,1,.90f), 49, TextAlignmentOptions.Center);
            label.text = Names[i];
        }
        for (int i = 0; i < rows.Length; ++i) rows[i] = new Row(paper, i);
        HandbookInk.Add(paper,"页脚分隔",new Rect(.08f,.166f,.84f,.003f),HandbookInk.Motif.Rule);
        note = Line(paper, "去处", new Rect(.07f,.095f,.86f,.051f), 43, TextAlignmentOptions.Center);
        note.color = HandbookInk.Moss;
        hint = Line(paper, "掌柜的话", new Rect(.066f,.04f,.868f,.049f), 39, TextAlignmentOptions.Center);
        Select(0);
    }

    void OnEnable()
    {
        if (paper != null) Select(Category);
    }

    void LateUpdate()
    {
        if (paper == null) return;
        var order = Order.Current;
        if (shown != order || revision != (order?.Revision ?? -1) || stock != WorkshopInventory.Revision)
            Select(Category);
        if (!Application.isFocused || GamePersistence.SaveMenuUI.ConsumesInput || FeatureTutorialOverlay.ConsumesInput ||
            GamePersistence.GameSessionBootstrap.IsSwitching) return;
        var keys = Keyboard.current;
        if (keys?.leftArrowKey.wasPressedThisFrame == true && Category > 0) Select(Category-1);
        if (keys?.rightArrowKey.wasPressedThisFrame == true && Category < Names.Length-1) Select(Category+1);
    }

    public void Select(int value)
    {
        Category = Mathf.Clamp(value, 0, Names.Length-1);
        if (paper == null) return;
        previous.gameObject.SetActive(Category > 0);
        next.gameObject.SetActive(Category < Names.Length-1);
        for (int i = 0; i < tabs.Length; ++i)
        {
            tabs[i].Fill(i, Category == i);
            labels[i].color = Category == i ? HandbookInk.Light : PaperUI.Ink;
        }
        shown = Order.Current;
        revision = shown?.Revision ?? -1;
        stock = WorkshopInventory.Revision;
        rowCount = 0;
        if (Category == 0) Materials(shown);
        else if (Category == 1) Tools(shown);
        else Products(shown);
        for (int i = 0; i < rows.Length; ++i) rows[i].Layout(i, rowCount);
    }

    void Materials(Order order)
    {
        bool reserve = order?.CanTakeReserve == true;
        rows[rowCount++].Material(reserve ? "备用青竹" : "完整青竹", "完整青竹素材",
            reserve ? $"取用 {Order.GreenBambooSalePrice} 元" : $"每根收 {Order.GreenBambooSalePrice} 元",
            reserve ? "铁匠铺 · 钱不够也能先记账" : "竹林采，铁匠铺收 · 留一根制帘");
        rows[rowCount++].Material("斑竹", "斑竹素材", $"每根 {Order.SpottedBambooPurchasePrice} 元",
            $"杂货摊 · 卖回去每根 {Order.SpottedBambooSalePrice} 元");
        rows[rowCount++].Material("竹丝", "竹丝", $"一捆 {Order.ThreadBundlePrice} 元",
            $"黑衣小贩收 · {Order.ThreadBundle} 根一捆");
        rows[rowCount++].Material("残次竹丝", "残次竹丝", $"一把 {Order.ScrapBundlePrice} 元",
            $"黑衣小贩收 · {Order.ScrapBundle} 根一把");
        rows[rowCount++].Material("增白剂", "增白剂", $"每瓶 {Order.BrightenerPrice} 元", "黑衣小贩 · 会伤纸");
        note.text = order?.BlackMarketOpen == true ? "黑衣小贩已在村口牌楼旁" :
            $"黑衣小贩 · {Order.NightMarketOpeningHour:00}:00 后到村口牌楼";
        hint.text = reserve ? "竹林采空了，先去铁匠铺取一根备用竹。" : "到摊前买卖。卖丝前，给下一张帘留一捆。";
    }

    void Tools(Order order)
    {
        rows[rowCount++].Tool("嵌铜篾刀", 1, Order.KnifeUpgradePrice, order?.HasUpgradedKnife == true,
            "一次剐四片，过剑门时刀口更宽");
        rows[rowCount++].Tool("双排丝梳", 3, Order.DrawingCombPrice, order?.HasDrawingComb == true,
            "两排一起抽，一轮出一百根丝");
        rows[rowCount++].Tool("自动木梭", 2, Order.ShuttleUpgradePrice, order?.HasAutomaticShuttle == true,
            "用这把梭，帘面能编到 S+");
        note.text = "集市铁匠铺 · 买好就装到工位上";
        hint.text = order == null ? "工具随人走，换天也能用。" :
            $"手头 {order.Funds} 元　·　成品 S+ 加价 {order.SPlusPremiumPercent}%";
    }

    void Products(Order order)
    {
        if (order == null || order.CurrentPhase is Order.Phase.Opening or Order.Phase.Village or Order.Phase.Home)
        {
            rows[rowCount++].DisplaySheet(default, "普通宣纸帘", "工坊", "编帘、刷漆、阴干后收帘");
            note.text = "到院子里找舅舅";
            hint.text = "听完今天的活，再回来看收帘价。";
            return;
        }
        if (order.ZhouOrder)
        {
            bool ready = order.CurrentPhase == Order.Phase.ReadyToSubmit;
            bool received = order.DeliveredCount == 3;
            rows[rowCount++].DisplaySheet(default, "一新两旧 · 按样合验",
                received ? $"实收 {order.PaperBatchTotal} 元" :
                ready ? $"可收 {order.PaperBatchTotal} 元" : $"底价 {Order.PaperBatchPrice} 元",
                $"三张都达 B 或以上，多得 {Order.SampleBatchBonus} 元");
            note.text = received ? "纸坊退修 · 老周已签收" : "纸坊退修 · 院里找老周验收";
            hint.text = received ? "已收好回执。" : ready ? "带上三张帘，在院里当面结账。" :
                "先试捞新帘，再修两张旧帘。斑竹不另加价。";
        }
        else if (order.IsTeachingDay)
        {
            var sample = new Sheet(CurtainPatternKind.TiedFlower);
            if (order.PaperLesson && !order.ExtraPattern)
            {
                int index = order.SelectedSample;
                if (!order.LessonPrepared && !order.TaughtLesson.HasValue)
                    for (int i = 0; i < 5; ++i)
                        if (order.HasSample(i)) { index = i; break; }
                sample = Order.SampleAt(index);
            }
            string fee = order.TaughtLesson.HasValue ? $"已收 {(order.LessonSucceeded ? 240 : 200)} 元" :
                order.AilinCurtainWoven ? $"可收 {(order.AilinWeaveGrade <= Order.QualityGrade.B ? 240 : 200)} 元" :
                "200 至 240 元";
            rows[rowCount++].DisplaySheet(sample, sample.Name, fee, "示范达 B 或以上拿足酬金");
            note.text = "艾琳 · 亲手做一回";
            hint.text = order.TaughtLesson.HasValue ? "已教完，回院找舅舅结账。" : "这次是教人，酬金和订单分开算。";
        }
        else
        {
            var first = order.RequestedSheet(0);
            AddCommission(order, first);
            var second = order.RequestedSheet(1);
            if (!first.Matches(second)) AddCommission(order, second);
            note.text = order.CurrentPhase == Order.Phase.NewOrder ? "订单页 · 点「接下这单」" :
                $"工坊电脑交单　·　已交 {order.DeliveredCount} / {order.RequiredSheets} 张";
            hint.text = $"订单按品相算价，整张斑竹翻倍，含残丝按 {order.DefectiveRatePercent}% 算。";
        }
        AddCollector(order);
    }

    void AddCommission(Order order, Sheet style)
    {
        string price = $"基准价 {order.BasePrice} 元";
        string detail = style.Edge != CurtainEdgeStyle.None ? "阴干后到漆台旁包边" :
            style.Pattern != CurtainPatternKind.None ? "阴干后到纹样台织纹" : "阴干收帘后交单";
        if (!order.NeedsStyle(style))
        {
            int total = 0;
            foreach (var delivery in order.Deliveries)
                if (delivery.Style.Matches(style)) total += delivery.Reward;
            price = $"已收 {total} 元";
            detail = "这一款已交齐";
        }
        else if (order.TryQuoteSheet(style, out var grade, out int pay))
        {
            price = $"可收 {pay} 元";
            detail = $"品相 {Order.GradeText(grade)} · 已按实际用料计价";
        }
        rows[rowCount++].DisplaySheet(style, style.Name, price, detail);
    }

    void AddCollector(Order order)
    {
        bool sold = order.CollectorSaleAmount > 0;
        if (!sold && order.Days == Order.LastStoryDay && !order.CollectorVisiting) return;
        var price = sold ? $"已收 {order.CollectorSaleAmount} 元" : order.CanSellToCollector
            ? $"可收 {order.CollectorOffer} 元" : $"基准价 {Order.CollectorBasePrice} 元";
        var detail = sold ? "东头富商已收下" :
            order.CollectorVisiting ? "今天到集市东头 · 富商收 A 及以上" :
            order.CollectorComingTomorrow ? "明天到集市东头 · 富商收 A 及以上" :
            order.HasCollectorTip ? "富商已离开集市" : "茶摊告示写好，富商隔天收 A 及以上";
        rows[rowCount++].DisplaySheet(new Sheet(CurtainPatternKind.Ribbed), "罗纹帘", price, detail);
    }

    sealed class Row
    {
        readonly RectTransform root, area;
        readonly TMP_Text name, price, detail;
        readonly RawImage item;
        readonly WorkshopToolGraphic tool;
        readonly CurtainPatternGraphic sheet;

        internal Row(Transform parent, int index)
        {
            root = PaperUI.Region(parent, "铺子图鉴 "+index, new Rect(0,0,1,1));
            HandbookInk.Add(root, "横线", new Rect(0,.99f,1,.014f), HandbookInk.Motif.Rule);
            area = PaperUI.Region(root, "图样", new Rect(.015f,.13f,.19f,.74f));
            item = PaperUI.Region(area,"材料图",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();
            tool = PaperUI.Region(area,"工具图",new Rect(0,0,1,1)).gameObject.AddComponent<WorkshopToolGraphic>();
            sheet = PaperUI.Region(area,"帘样图",new Rect(0,.13f,1,.74f)).gameObject.AddComponent<CurtainPatternGraphic>();
            item.raycastTarget = tool.raycastTarget = sheet.raycastTarget = false;
            sheet.AlbumView = true;
            name = Line(root,"物名",default,47,TextAlignmentOptions.MidlineLeft);
            price = Line(root,"价钱",default,44,TextAlignmentOptions.MidlineRight);
            detail = Line(root,"交易说明",default,36,TextAlignmentOptions.MidlineLeft);
            detail.color = HandbookInk.Quiet;
        }

        internal void Layout(int number, int count)
        {
            root.gameObject.SetActive(number < count);
            if (number >= count) return;
            float height = .613f / count;
            Place(root, new Rect(.076f,.779f-(number+1)*height,.848f,height));
            bool single = count == 1;
            Place(area, single ? new Rect(.23f,.50f,.54f,.46f) : new Rect(.015f,.13f,.19f,.74f));
            Place(name.rectTransform, single ? new Rect(.025f,.35f,.95f,.14f) : new Rect(.25f,.48f,.37f,.38f));
            Place(price.rectTransform, single ? new Rect(.025f,.21f,.95f,.13f) : new Rect(.625f,.48f,.36f,.38f));
            Place(detail.rectTransform, single ? new Rect(.025f,.06f,.95f,.11f) : new Rect(.25f,.09f,.735f,.33f));
            name.alignment = detail.alignment = single ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
            price.alignment = single ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineRight;
        }

        static void Place(RectTransform child, Rect box)
        {
            child.anchorMin = box.min;
            child.anchorMax = box.max;
            child.offsetMin = child.offsetMax = Vector2.zero;
        }

        void Caption(string title, string value, string where, bool equipped = false)
        {
            name.text = title;
            price.text = value;
            price.color = equipped ? HandbookInk.Moss : HandbookInk.Red;
            detail.text = where;
        }

        internal void Material(string title, string texture, string value, string where)
        {
            tool.gameObject.SetActive(false);
            sheet.gameObject.SetActive(false);
            item.gameObject.SetActive(true);
            if (item.texture == null || item.texture.name != texture) PaperUI.SetArt(item, texture);
            Caption(title, value, where);
        }

        internal void Tool(string title, int id, int amount, bool owned, string description)
        {
            item.gameObject.SetActive(false);
            sheet.gameObject.SetActive(false);
            tool.gameObject.SetActive(true);
            tool.Show(id == 2, id == 3);
            Caption(title, owned ? "已装备" : $"{amount} 元", description, owned);
        }

        internal void DisplaySheet(Sheet style, string title, string value, string description)
        {
            item.gameObject.SetActive(false);
            tool.gameObject.SetActive(false);
            sheet.gameObject.SetActive(true);
            sheet.Show(style.Pattern, isSample:true, showGuide:false, finish:style.Edge);
            Caption(title, value, description);
        }
    }
}
