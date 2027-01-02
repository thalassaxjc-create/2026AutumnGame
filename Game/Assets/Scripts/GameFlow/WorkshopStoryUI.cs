using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal static class WorkshopStoryUI
{
    internal static readonly Color32 Ink = SharedGameUI.Ink;
    internal static readonly Color32 Paper = SharedGameUI.Paper;
    internal static readonly Color32 Green = SharedGameUI.Green;
    internal static readonly Color32 Wood = new(103, 76, 55, 255);

    internal static void ConfigureOverlay(GameObject root, int sortingOrder) =>
        SharedGameUI.ConfigureOverlay(root, sortingOrder);

    internal static void EnsureEventSystem(Transform owner)
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null)
            return;
        var local = new GameObject("工坊交互事件", typeof(EventSystem), typeof(InputSystemUIInputModule));
        local.transform.SetParent(owner, false);
    }

    internal static RectTransform Region(Transform parent, string name, Rect anchors) =>
        SharedGameUI.Region(parent, name, anchors);

    internal static Image Panel(Transform parent, string name, Rect anchors, Color color, bool block = false) =>
        SharedGameUI.Panel(parent, name, anchors, color, block);

    internal static Text Label(Transform parent, string name, string content, Rect anchors, int size,
        Color color, TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = false)
    {
        var label = Region(parent, name, anchors).gameObject.AddComponent<Text>();
        label.alignment = alignment;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.text = content;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = Mathf.Max(12, size / 2);
        label.resizeTextMaxSize = size;
        InteractionPromptUI.EnsureChineseFont(label);
        return label;
    }

    internal static Button Button(Transform parent, string name, string caption, Rect anchors, Color color,
        int fontSize, UnityAction action)
    {
        var image = Panel(parent, name, anchors, color, true);
        image.canvasRenderer.cullTransparentMesh = false;
        Label(image.transform, "文字", caption, new Rect(.04f, .03f, .92f, .94f), fontSize, Paper, bold: true);
        var button = image.gameObject.AddComponent<PointerButton>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, .97f, .83f);
        colors.pressedColor = new Color(.78f, .76f, .71f);
        colors.disabledColor = new Color(.56f, .56f, .56f, .6f);
        button.colors = colors;
        button.onClick.AddListener(action);
        return button;
    }

    internal static bool AdvanceDay(WorkshopOrder order) => order != null && order.CanAdvanceDay &&
        SceneTransitionManager.TryRequest(SceneTransitionState.WorldSceneName, SceneTransitionState.SpawnHomeExteriorEast) &&
        order.TryStartNextDay();

    internal static string SheetDetails(WorkshopOrder.SheetDelivery delivery, int number, int basePrice = 0)
    {
        string pattern = delivery.PatternGrade is { } grade ? $"    纹样 {grade}" : "";
        string price = basePrice > 0 ? $"\n基价 {basePrice} 元" : "";
        if (delivery.UsedSpottedBamboo) price += "    斑竹订单 ×2";
        if (delivery.QualityMultiplier != 1m) price += $"    品相 {delivery.QualityMultiplier - 1m:+0%;-0%;0%}";
        if (delivery.MaterialMultiplier != 1m) price += $"    残丝 {delivery.MaterialMultiplier - 1m:+0%;-0%;0%}";
        return $"第 {number} 张 · {delivery.Style.Name}    综合 {WorkshopOrder.GradeText(delivery.Grade)}    +{delivery.Reward} 元\n" +
            $"编帘 {WorkshopOrder.GradeText(delivery.Weaving)}    刷漆 {delivery.Lacquer}{pattern}{price}";
    }

    internal static string OtherBusiness(WorkshopOrder order, WorkshopOrder.DaySettlement record)
    {
        if (order.IsTeachingDay) return "";
        int wage = order.TookBlank ? WorkshopOrder.BlankPrice : 0;
        int other = record.PlayerIncome - record.BatchBonus + wage;
        for (int i = 0; i < order.Deliveries.Count; i++) other -= order.Deliveries[i].Reward;
        string line = wage == 0 ? "" : $"小皮工钱  -{wage} 元";
        if (other != 0)
            line += (wage > 0 ? "　　" : "") + $"其余收支  {other:+0;-0} 元";
        return line;
    }

    internal static string SettlementText(WorkshopOrder order, WorkshopOrder.DaySettlement record)
    {
        var text = new StringBuilder();
        if (record.ReachedMidnight)
            text.Append("24:00 截止  ·  ");
        if (order.IsTeachingDay)
            text.AppendLine(order.TaughtLesson.HasValue ? order.LessonResult : "艾琳启程了，这次没能一起完成教学。");
        else
            text.AppendLine($"已交付 {record.DeliveredCount}/{record.RequiredSheets} 张");
        if (order.ZhouOrder && record.Delivered)
        {
            text.AppendLine("纸坊签收 · 一新两旧");
            text.AppendLine($"新帘试捞 +{order.Deliveries[0].Reward} 元　补断线 +{order.Deliveries[1].Reward} 元　压翘边 +{order.Deliveries[2].Reward} 元");
        }
        else
            for (int i = 0; i < order.Deliveries.Count; i++)
                text.AppendLine(SheetDetails(order.Deliveries[i], i + 1));
        if (record.BatchBonus > 0)
            text.AppendLine($"整批验收奖励 +{record.BatchBonus} 元");
        string otherIncome = OtherBusiness(order, record);
        if (otherIncome.Length > 0) text.AppendLine(otherIncome);
        if (record.XiaoPiPenalized) text.AppendLine(SabotageText);
        text.AppendLine();
        text.AppendLine("<color=#37604C>" + CumulativeFundsText(record) + "</color>");
        if (record.Day == WorkshopOrder.LastStoryDay)
        {
            text.Append($"五日名次    你 第{record.RankOf(record.PlayerTotal)}    " +
                $"小皮 第{record.RankOf(record.XiaoPiTotal)}    {WorkshopHudV2.DogName} 第{record.RankOf(record.XiaoBaiTotal)}");
            text.Append("\n\n").Append(order.LearningSummary());
        }
        else
        {
            text.Append($"今日净收    小皮 {record.XiaoPiIncome:+0;-0;0}    {WorkshopHudV2.DogName} {record.XiaoBaiIncome:+0;-0;0}");
            string learned = order.LearningToday();
            if (learned.Length > 0) text.Append("\n\n今日手艺　").Append(learned);
            if (order.SignedIndex >= 0) text.Append("\n落款　").Append(order.Signature);
        }
        return text.ToString();
    }

    internal static string DailyIncomeText(WorkshopOrder.DaySettlement record, string title) =>
        $"{title}    主角 {record.PlayerIncome:+0;-0;0}    小皮 {record.XiaoPiIncome:+0;-0;0}    {WorkshopHudV2.DogName} {record.XiaoBaiIncome:+0;-0;0}";

    internal static string CumulativeFundsText(WorkshopOrder.DaySettlement record) =>
        $"累计资金    你 ¥{record.PlayerTotal}    小皮 ¥{record.XiaoPiTotal}    {WorkshopHudV2.DogName} ¥{record.XiaoBaiTotal}";

    internal static string SabotageText =>
        $"舅舅验出小皮的帘子发白，扣款 {WorkshopOrder.SabotagePenalty} 元。";
}
