using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A single read-only presentation of the active daily order. Submit remains owned by WorkshopOrder.</summary>
public sealed class ComputerOrderView : MonoBehaviour
{
    [SerializeField] ComputerUI screen;
    [SerializeField] TMP_Text overview;
    [SerializeField] TMP_Text target;
    [SerializeField] TMP_Text[] stepLabels;
    [SerializeField] ComputerUIShape[] completedMarkers;
    [SerializeField] ComputerUIShape progressFill;
    [SerializeField] TMP_Text progressLabel;
    [SerializeField] TMP_Text orderTitle;
    [SerializeField] TMP_Text requirements;
    [SerializeField] TMP_Text details;
    [SerializeField] GameObject sampleArea;
    [SerializeField] CurtainPatternGraphic patternSample;
    [SerializeField] TMP_Text noSample;
    [SerializeField] Button submit;
    [SerializeField] GameObject settlement;
    [SerializeField] TMP_Text settlementTitle;
    [SerializeField] TMP_Text settlementText;

    WorkshopOrder displayedOrder;
    int displayedRevision = -1;
    int displayedStockRevision = -1;
    int displayedCurtainRevision = -1;
    int renderedDay = -1;
    readonly StringBuilder text = new();

    static readonly string[] BaseSteps = { "劈竹与剐青", "剑门与抽丝", "编帘", "刷漆", "阴干" };

    public void Refresh(WorkshopOrder order)
    {
        if (order == null)
        {
            if (displayedOrder != null || displayedRevision != -2)
            {
                displayedOrder = null;
                displayedRevision = -2;
                overview.text = "当前订单待载入";
                target.text = "请从开始菜单进入正式游戏";
                orderTitle.text = "暂无订单数据";
                requirements.text = details.text = "";
                progressLabel.text = "订单进度 —";
                progressFill.gameObject.SetActive(false);
                foreach (TMP_Text line in stepLabels) line.transform.parent.gameObject.SetActive(false);
                sampleArea.SetActive(false);
                submit.gameObject.SetActive(false);
                settlement.SetActive(false);
            }
            return;
        }
        if (displayedOrder == order && displayedRevision == order.Revision &&
            displayedStockRevision == WorkshopInventory.Revision && displayedCurtainRevision == order.CurtainRevision)
            return;

        bool changedOrder = displayedOrder != order || renderedDay != order.Days;
        displayedOrder = order;
        displayedRevision = order.Revision;
        displayedStockRevision = WorkshopInventory.Revision;
        displayedCurtainRevision = order.CurtainRevision;
        renderedDay = order.Days;
        if (changedOrder)
            settlement.SetActive(false);

        screen.SetFunds(order.Funds);
        screen.SetTime(order.Hour, order.Minute);
        screen.SetDay(order.Days);
        overview.text = $"编号待补充 · {order.OrderName}";
        target.text = PhaseLabel(order);
        orderTitle.text = $"{order.OrderName} × {WorkshopOrder.SheetsPerDay}";
        string pattern = order.IsPatternOrder ? "龟纹" : "无纹样";
        requirements.text = $"{order.DayName}订单\n规格  待补充\n纹样  {pattern}\n包边  {(order.RequiresVermilionTrim ? "朱边" : "无朱边")}\n" +
            $"基础报酬  {order.BasePrice} 元／张";
        text.Clear();
        text.AppendLine($"交付要求  阴干成品，共 {WorkshopOrder.SheetsPerDay} 张");
        if (order.IsPatternOrder)
            text.AppendLine("按龟纹样稿制作，完成对样并确认成品。");
        else if (order.RequiresVermilionTrim)
            text.AppendLine("阴干后完成四边红绸与四角包边，确认成品。");
        else
            text.AppendLine("交付无纹样、无朱边的阴干素帘。");
        text.AppendLine($"已交 {order.DeliveredCount}/{WorkshopOrder.SheetsPerDay} 张  ·  待交成品 {order.AvailableOrderCurtains} 张");
        text.Append("提交后按现有品相与材料规则结算。");
        details.text = text.ToString();

        int count = BaseSteps.Length;
        for (int index = 0; index < BaseSteps.Length; index++)
            SetStep(index, BaseSteps[index], order.GetStatus((WorkshopOrder.Stage)index));
        if (order.IsPatternOrder || order.RequiresVermilionTrim)
        {
            SetStep(count, order.IsPatternOrder ? "龟纹" : "上朱边",
                order.GetStatus(order.IsPatternOrder ? WorkshopOrder.Stage.Pattern : WorkshopOrder.Stage.VermilionTrim));
            count++;
        }
        SetStep(count, "交付", order.DeliveredCount == WorkshopOrder.SheetsPerDay
            ? WorkshopOrder.StageStatus.Complete : order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit
                ? WorkshopOrder.StageStatus.Available : WorkshopOrder.StageStatus.Locked);
        count++;
        for (int index = count; index < stepLabels.Length; index++)
            stepLabels[index].transform.parent.gameObject.SetActive(false);

        float fraction = Mathf.Clamp01(order.Progress);
        progressFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1020f * fraction);
        progressFill.gameObject.SetActive(fraction > 0);
        progressLabel.text = $"已交 {order.DeliveredCount}/{WorkshopOrder.SheetsPerDay} 张  ·  {Mathf.RoundToInt(fraction * 100f)}%";
        submit.gameObject.SetActive(order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit && !order.DayEnded);
        sampleArea.SetActive(true);
        bool hasSample = order.IsPatternOrder || order.RequiresVermilionTrim;
        patternSample.gameObject.SetActive(hasSample);
        noSample.gameObject.SetActive(!hasSample);
        if (hasSample && changedOrder)
            patternSample.Show(order.PatternKind, isSample: true, showGuide: false,
                withVermilionEdge: order.RequiresVermilionTrim, withJadeBamboo: order.RequiresVermilionTrim);
    }

    void SetStep(int index, string name, WorkshopOrder.StageStatus status)
    {
        stepLabels[index].transform.parent.gameObject.SetActive(true);
        string label = status switch
        {
            WorkshopOrder.StageStatus.Complete => "已完成",
            WorkshopOrder.StageStatus.InProgress => "进行中",
            WorkshopOrder.StageStatus.Available => "可进行",
            _ => "未开始"
        };
        stepLabels[index].text = $"{name}    {label}";
        completedMarkers[index].color = status == WorkshopOrder.StageStatus.Complete
            ? new Color32(113, 166, 148, 255) : Color.white;
    }

    static string PhaseLabel(WorkshopOrder order) => order.CurrentPhase switch
    {
        WorkshopOrder.Phase.NewOrder => "查看订单后离开电脑，开始接单",
        WorkshopOrder.Phase.ReadyToSubmit => "已有符合要求的成品，可提交订单",
        WorkshopOrder.Phase.OrderComplete => "今日订单已全部交付",
        WorkshopOrder.Phase.Complete => "今日已收工",
        WorkshopOrder.Phase.Production => $"制作中 · 已交 {order.DeliveredCount}/{WorkshopOrder.SheetsPerDay} 张",
        _ => "等待接单"
    };

    public void Submit()
    {
        var order = WorkshopOrder.Current;
        if (order == null || !order.Submit())
            return;
        Refresh(order);
        settlementTitle.text = order.DeliveredCount == WorkshopOrder.SheetsPerDay
            ? "今日订单已全部交付" : $"第 {order.DeliveredCount} 张已交付";
        settlementText.text = WorkshopStoryUI.SheetDetails(order.LastDelivery.Value, order.DeliveredCount) +
            $"\n\n今日已交 {order.DeliveredCount}/{WorkshopOrder.SheetsPerDay} 张，当日净收入 {order.TodayIncome:+0;-0;0} 元";
        settlement.SetActive(true);
    }

    public void LeaveReport()
    {
        settlement.SetActive(false);
        screen.RequestClose();
    }
}
