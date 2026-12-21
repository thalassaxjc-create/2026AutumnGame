using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Presents the daily order in the computer's two-column layout.</summary>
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

    static readonly string[] BaseSteps = { "劈竹与剐青", "剑门与抽丝", "编帘", "刷漆", "阴干" };
    readonly CurtainPatternGraphic[] samples = new CurtainPatternGraphic[WorkshopOrder.SheetsPerDay];
    readonly TMP_Text[] sampleLabels = new TMP_Text[WorkshopOrder.SheetsPerDay];
    WorkshopOrder displayedOrder;
    int displayedRevision = -1;
    int displayedStockRevision = -1;
    int displayedCurtainRevision = -1;
    int renderedDay = -1;

    void EnsureSamples()
    {
        if (samples[0] != null)
            return;

        samples[0] = patternSample;
        samples[1] = Instantiate(patternSample, sampleArea.transform, false);
        samples[1].name = "第二张样稿";
        for (int i = 0; i < samples.Length; i++)
        {
            float left = .025f + i * .495f;
            Place(samples[i].rectTransform, new Rect(left, .25f, .455f, .70f));

            var caption = Instantiate(noSample, sampleArea.transform, false);
            caption.name = $"样稿 {i + 1} 进度";
            caption.fontSize = 43;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 30;
            caption.fontSizeMax = 43;
            caption.raycastTarget = false;
            Place(caption.rectTransform, new Rect(left, .025f, .455f, .21f));
            sampleLabels[i] = caption;
        }
    }

    internal void ClearReport() => settlement.SetActive(false);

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
                HideStepsFrom(0);
                sampleArea.SetActive(false);
                submit.gameObject.SetActive(false);
                ClearReport();
            }
            return;
        }
        if (displayedOrder == order && displayedRevision == order.Revision &&
            displayedStockRevision == WorkshopInventory.Revision && displayedCurtainRevision == order.CurtainRevision)
            return;

        bool changedDay = displayedOrder != order || renderedDay != order.Days;
        displayedOrder = order;
        displayedRevision = order.Revision;
        displayedStockRevision = WorkshopInventory.Revision;
        displayedCurtainRevision = order.CurtainRevision;
        renderedDay = order.Days;
        if (changedDay)
            ClearReport();

        screen.SetFunds(order.Funds);
        screen.SetTime(order.Hour, order.Minute);
        screen.SetDay(order.Days);
        overview.text = order.DayName + " · 订单进度";
        target.text = PhaseLabel(order);
        orderTitle.text = order.ZhouOrder || order.PaperLesson ? order.OrderName : $"{order.OrderName} × {order.RequiredSheets}";
        requirements.text = Requirements(order);
        details.text = Instructions(order);

        int count = DrawSteps(order);
        HideStepsFrom(count);

        float fraction = Mathf.Clamp01(order.Progress);
        progressFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1020f * fraction);
        progressFill.gameObject.SetActive(fraction > 0f);
        progressLabel.text = $"已交 {order.DeliveredCount}/{order.RequiredSheets} 张  ·  {Mathf.RoundToInt(fraction * 100f)}%";
        submit.gameObject.SetActive(order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit &&
            !order.DayEnded && !order.ZhouOrder && !order.PendingTrial && !order.IsTeachingDay);

        EnsureSamples();
        bool hasSample = !order.ZhouOrder && order.Days is >= 2 and <= 4;
        sampleArea.SetActive(!order.IsTeachingDay);
        noSample.gameObject.SetActive(!hasSample && !order.IsTeachingDay);
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i].gameObject.SetActive(hasSample);
            sampleLabels[i].gameObject.SetActive(hasSample);
            if (!hasSample)
                continue;

            WorkshopOrder.SheetStyle style = order.RequestedSheet(i);
            if (changedDay)
                samples[i].Show(style.Pattern, isSample: true, showGuide: false, finish: style.Edge);

            string status = order.IsSheetDelivered(i) ? "已交付" : order.IsSheetReady(i) ? "可交付" : "待制作";
            sampleLabels[i].text = $"{style.Name}\n{status}";
            sampleLabels[i].color = status == "待制作" ? WorkshopStoryUI.Ink : WorkshopStoryUI.Green;
        }
    }

    static string Requirements(WorkshopOrder order)
    {
        if (order.IsTeachingDay)
            return order.CustomerNotes;

        if (order.ZhouOrder) return "新素帘 ×1　旧帘 ×2\n分开 390 元　整批 350 元\n均达 B 级另奖 120 元";
        string items = order.Days == 1 ? "小尺寸 · 无纹样 · 原边"
            : $"{order.RequestedSheet(0).Name} ×1\n{order.RequestedSheet(1).Name} ×1";
        return $"{order.DayName}订单\n{items}\n基础报酬  {order.BasePrice} 元／张";
    }

    static string Instructions(WorkshopOrder order)
    {
        if (order.IsTeachingDay)
            return order.PaperLesson ? "教刮青和编帘，捞纸后当面交接。" : "带艾琳到篾竹台、编帘台和纹样台。完成后当面交接，由舅舅结算。";
        if (order.RackReadyCount > 0)
            return $"还有 {order.RackReadyCount} 张帘已阴干。到晾晒架旁按 E 收入背包，再加工或交付。";
        if (order.Days == 4)
            return order.ZhouOrder ? order.CustomerNotes : "找老周领退修帘。补断线后做扎花，压翘边后做朱边青。";
        if (order.IsPatternOrder)
            return "备好两张阴干素帘，到纹样台分别选龟纹与单丝路。";
        if (order.RequiresVermilionTrim)
            return "备好两张阴干素帘，到上漆边台分别选朱边青与深褐。";
        return "阴干后到晾晒架按 E 收帘，再回电脑逐张交付两张素帘。";
    }

    int DrawSteps(WorkshopOrder order)
    {
        if (order.IsTeachingDay)
        {
            SetStep(0, "刮青教学", LessonStatus(order, WorkshopOrder.LessonBeat.Scrape));
            SetStep(1, "编帘教学", LessonStatus(order, WorkshopOrder.LessonBeat.Weave));
            if (order.PaperLesson)
            {
                int row = 2;
                if (order.ExtraPattern)
                    SetStep(row++, "扎花教学", LessonStatus(order, WorkshopOrder.LessonBeat.Pattern));
                PaperTask(0, "放平试捞");
                PaperTask(1, "揭纸");
                PaperTask(2, "盖村印");
                PaperTask(3, "交接留念");
                return row;

                void PaperTask(int step, string caption)
                {
                    SetStep(row++, caption, order.TaughtLesson.HasValue || order.PaperStep > step
                        ? WorkshopOrder.StageStatus.Complete : order.LessonAdviceGiven && order.PaperStep == step
                        ? WorkshopOrder.StageStatus.Available : WorkshopOrder.StageStatus.Locked);
                }
            }
            SetStep(2, "扎花教学", LessonStatus(order, WorkshopOrder.LessonBeat.Pattern));
            SetStep(3, "当面交帘", order.TaughtLesson.HasValue ? WorkshopOrder.StageStatus.Complete :
                order.LessonAdviceGiven ? WorkshopOrder.StageStatus.Available : WorkshopOrder.StageStatus.Locked);
            return 4;
        }

        int count = 0;
        if (order.Days == 4)
        {
            for (int i = 0; i < order.RequiredSheets; i++)
            {
                var status = order.IsSheetDelivered(i) ? WorkshopOrder.StageStatus.Complete :
                    order.IsSheetReady(i) ? WorkshopOrder.StageStatus.Available : WorkshopOrder.StageStatus.InProgress;
                if (order.ZhouOrder)
                    status = i < order.TrialProgress ? WorkshopOrder.StageStatus.Complete :
                        i == order.TrialProgress && order.CurrentPhase == WorkshopOrder.Phase.Production
                            ? WorkshopOrder.StageStatus.InProgress : WorkshopOrder.StageStatus.Locked;
                SetStep(count++, order.ZhouOrder ? (i == 0 ? "新帘试捞" : i == 1 ? "补断线" : "压翘边") : i == 0 ? "补断线与扎花" : "压翘边与包边", status);
            }
        }
        else
        {
            for (; count < BaseSteps.Length; count++)
                SetStep(count, BaseSteps[count], order.GetStatus((WorkshopOrder.Stage)count));
            if (order.IsPatternOrder)
                SetStep(count++, "做纹样", order.GetStatus(WorkshopOrder.Stage.Pattern));
            else if (order.RequiresVermilionTrim)
                SetStep(count++, "上漆边", order.GetStatus(WorkshopOrder.Stage.VermilionTrim));
        }
        SetStep(count++, "交付", order.DeliveredCount == order.RequiredSheets
            ? WorkshopOrder.StageStatus.Complete : order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit
                ? WorkshopOrder.StageStatus.Available : WorkshopOrder.StageStatus.Locked);
        return count;
    }

    static WorkshopOrder.StageStatus LessonStatus(WorkshopOrder order, WorkshopOrder.LessonBeat beat)
    {
        if ((int)order.CurrentLesson > (int)beat)
            return WorkshopOrder.StageStatus.Complete;
        return order.CurrentLesson == beat ? WorkshopOrder.StageStatus.InProgress : WorkshopOrder.StageStatus.Locked;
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

    void HideStepsFrom(int index)
    {
        for (; index < stepLabels.Length; index++)
            stepLabels[index].transform.parent.gameObject.SetActive(false);
    }

    static string PhaseLabel(WorkshopOrder order) => order.CurrentPhase switch
    {
        WorkshopOrder.Phase.NewOrder => "查看后离开电脑，开始接单",
        WorkshopOrder.Phase.ReadyToSubmit when order.ZhouOrder => "回院里请老周验收三张帘",
        WorkshopOrder.Phase.ReadyToSubmit => "已有符合要求的成品，可交付",
        WorkshopOrder.Phase.OrderComplete => "今日订单已全部交付",
        WorkshopOrder.Phase.Complete => "今日已收工",
        WorkshopOrder.Phase.Production when order.PendingTrial => "送新帘回院里试捞",
        WorkshopOrder.Phase.Production when order.ZhouOrder => $"一新两旧 · 已验修 {order.TrialProgress}/3 张",
        WorkshopOrder.Phase.Production when order.PaperLesson => "跟艾琳当面完成教学",
        WorkshopOrder.Phase.Production => $"制作中 · 待交 {order.AvailableOrderCurtains} 张",
        _ => "等待接单"
    };

    public void Submit()
    {
        var order = WorkshopOrder.Current;
        if (order == null || settlement.activeSelf || !order.Submit())
            return;

        Refresh(order);
        bool allDelivered = order.DeliveredCount == order.RequiredSheets;
        settlementTitle.text = allDelivered ? "今日订单已全部交付" : $"第 {order.DeliveredCount} 张已交付";
        settlementText.text = WorkshopStoryUI.SheetDetails(order.LastDelivery.Value, order.DeliveredCount) +
            $"\n\n今日已交 {order.DeliveredCount}/{order.RequiredSheets} 张，当日净收入 {order.TodayIncome:+0;-0;0} 元" +
            (order.BatchBonus > 0 ? $"\n整批验收奖励 +{order.BatchBonus} 元" : "") +
            (allDelivered ? "\n还可以去集市交易，收工时点屏幕左上角。" : "");
        if (order.SignedIndex >= 0) settlementText.text += "\n制帘人　" + order.Signature;
        settlement.SetActive(true);
    }

    public void LeaveReport()
    {
        ClearReport();
        screen.RequestClose();
    }

    static void Place(RectTransform rect, Rect region)
    {
        rect.anchorMin = region.min;
        rect.anchorMax = region.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
