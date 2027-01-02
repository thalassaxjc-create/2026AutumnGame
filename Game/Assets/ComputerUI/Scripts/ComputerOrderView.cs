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
    Button accept;

    bool paperReady;
    static readonly Color32 Brown = new(59,39,27,255);
    static readonly Color32 Pine = new(24,66,56,255);
    static readonly Color32 Seal = new(131,43,23,255);

    // Coordinates follow the computer illustration's 3840 x 2160 design grid.
    void PreparePaper()
    {
        if (paperReady) return;
        paperReady = true;
        overview.color = progressLabel.color = Brown;
        target.color = Pine;
        orderTitle.color = Brown;
        details.color = Pine;
        requirements.color = Brown;
        requirements.lineSpacing = 21;
        details.lineSpacing = 16;
        target.lineSpacing = 14;
        var samplesRect = (RectTransform)sampleArea.transform;
        samplesRect.anchoredPosition = new Vector2(2317,-878);
        sampleArea.GetComponent<Image>().color = new Color32(211,181,124,66);
        details.rectTransform.anchoredPosition = new Vector2(2320,-656);
        details.rectTransform.sizeDelta = new Vector2(1070,210);
        details.enableAutoSizing = true;
        details.fontSizeMin = 34;
        details.fontSizeMax = 48;
        requirements.rectTransform.sizeDelta = new Vector2(1070,300);
        requirements.enableAutoSizing = true;
        requirements.fontSizeMin = 39;
        requirements.fontSizeMax = 52;
        noSample.rectTransform.sizeDelta = samplesRect.sizeDelta;
        progressFill.color = Pine;
        ((RectTransform)submit.transform).anchoredPosition = new Vector2(2590,-1592);
        DialogueInk.Style(submit,true);
        submit.GetComponentInChildren<TMP_Text>(true).color = DialogueInk.Ivory;
    }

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
                if (accept) accept.gameObject.SetActive(false);
                ClearReport();
            }
            return;
        }
        if (displayedOrder == order && displayedRevision == order.Revision &&
            displayedStockRevision == WorkshopInventory.Revision && displayedCurtainRevision == order.CurtainRevision)
            return;

        PreparePaper();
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
        orderTitle.text = WorkshopJourney.SheetTitle(order);
        requirements.text = Requirements(order);
        details.text = Instructions(order);

        int count = DrawSteps(order);
        HideStepsFrom(count);

        float fraction = Mathf.Clamp01(order.Progress);
        progressFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1020f * fraction);
        progressFill.gameObject.SetActive(fraction > 0f);
        progressLabel.text = $"已交 {order.DeliveredCount}/{order.RequiredSheets} 张  ·  {Mathf.RoundToInt(fraction * 100f)}%";
        bool accepting = order.CurrentPhase == WorkshopOrder.Phase.NewOrder;
        if (accepting && !accept)
        {
            accept = Instantiate(submit, submit.transform.parent, false);
            accept.name = "接下这单";
            accept.GetComponentInChildren<TMP_Text>(true).text = "接下这单";
            accept.onClick = new Button.ButtonClickedEvent();
            accept.onClick.AddListener(Accept);
        }
        if (accept) accept.gameObject.SetActive(accepting);
        submit.gameObject.SetActive(order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit &&
            !order.DayEnded && !order.ZhouOrder && !order.PendingTrial && !order.IsTeachingDay);

        EnsureSamples();
        bool hasSample = !order.ZhouOrder && order.Days is >= 1 and <= 4;
        if (order.ZhouOrder) noSample.text = "新帘试捞　·　旧帘修补\n院里交给老周";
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
            string label = order.Days == 1 ? (i == 0 ? "第一张素帘" : "第二张素帘") : style.Name;
            sampleLabels[i].text = $"{label}\n{status}";
            sampleLabels[i].color = status == "待制作" ? WorkshopStoryUI.Ink : WorkshopStoryUI.Green;
            samples[i].canvasRenderer.SetAlpha(order.IsSheetDelivered(i) ? .47f : 1f);
        }
    }

    static string Requirements(WorkshopOrder order)
    {
        if (order.IsTeachingDay)
            return order.CustomerNotes;

        if (order.ZhouOrder) return "新素帘 ×1　旧帘 ×2\n分开 390 元　整批 350 元\n均达 B 级另奖 120 元";
        string items = order.Days switch
        {
            1 => "纸坊要试捞新纸。先做一张素帘。\n刷漆阴干，收回背包就能交。",
            2 => "阴干后去纹样台。\n顺序随你，两种花纹各交一张。",
            3 => "阴干后去上漆边台。\n先选样，再沿着四边收口。",
            _ => "一张补线，一张压边。"
        };
        return $"{items}\n每张基准价 {order.BasePrice} 元 · 按品相结算";
    }

    static string Instructions(WorkshopOrder order)
    {
        if (order.IsTeachingDay)
            return order.PaperLesson ? "教刮青和编帘，捞纸后当面交接。" : "带艾琳到篾竹台、编帘台和纹样台。完成后当面交接，由舅舅结算。";
        if (order.CurrentPhase is WorkshopOrder.Phase.Production or WorkshopOrder.Phase.ReadyToSubmit or WorkshopOrder.Phase.OrderComplete)
            return WorkshopJourney.Resolve(order).Line + "。";
        if (order.RackReadyCount > 0)
            return "架上已有干帘，先收回来看看。";
        if (order.Days == 4)
            return order.ZhouOrder ? order.CustomerNotes : "找老周领退修帘。补断线后做扎花，压翘边后做朱边青。";
        if (order.AvailableOrderCurtains > 0) return "背包里已有合样的成品，接单后就能交。";
        if (order.CanUsePatternStation && order.IsPatternOrder) return "背包已有素帘，可以直接上纹样台。";
        if (order.CanUseTrimStation && order.RequiresVermilionTrim) return "背包已有素帘，可以直接去包边。";
        if (order.IsDrying || order.HasBamboo || order.WovenCurtains > 0 || order.CanStartDrying ||
            WorkshopInventory.TotalThreads >= BambooCraftProgress.ThreadsPerBatch)
            return "接下订单，手边的材料和半成品都能接着用。";
        return "先去竹林砍一根青竹。倒下后记得捡起来。";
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
        bool pending = status == WorkshopOrder.StageStatus.Locked;
        bool live = status is WorkshopOrder.StageStatus.InProgress or WorkshopOrder.StageStatus.Available;
        stepLabels[index].text = pending ? name : name + "    " + label;
        stepLabels[index].color = live ? Seal : pending ? Brown : Pine;
        completedMarkers[index].color = live ? Seal : pending ? new Color32(103,74,45,116) : Pine;
        completedMarkers[index].rectTransform.localScale = pending ? Vector3.one * .58f : Vector3.one;
    }

    void HideStepsFrom(int index)
    {
        for (; index < stepLabels.Length; index++)
            stepLabels[index].transform.parent.gameObject.SetActive(false);
    }

    static string PhaseLabel(WorkshopOrder order) => order.CurrentPhase switch
    {
        WorkshopOrder.Phase.NewOrder => "点「接下这单」或按 Esc 接单",
        WorkshopOrder.Phase.ReadyToSubmit when order.ZhouOrder => "回院里请老周验收三张帘",
        WorkshopOrder.Phase.ReadyToSubmit => "已有符合要求的成品，可交付",
        WorkshopOrder.Phase.OrderComplete => "今日订单已全部交付",
        WorkshopOrder.Phase.Complete => "今日已收工",
        WorkshopOrder.Phase.Production when order.PendingTrial => "送新帘回院里试捞",
        WorkshopOrder.Phase.Production when order.ZhouOrder => $"一新两旧 · 已验修 {order.TrialProgress}/3 张",
        WorkshopOrder.Phase.Production when order.PaperLesson => "跟艾琳当面完成教学",
        WorkshopOrder.Phase.Production => $"正在做第 {order.CurrentSheetNumber} 张 · {order.NextSheetStyle.Name}",
        _ => "等待接单"
    };

    void Accept()
    {
        var order = WorkshopOrder.Current;
        if (order == null || order != displayedOrder || order.CurrentPhase != WorkshopOrder.Phase.NewOrder) return;
        order.ReadOrder();
        screen.RequestClose();
    }

    public void Submit()
    {
        var order = WorkshopOrder.Current;
        if (order == null || settlement.activeSelf || !order.Submit())
            return;

        Refresh(order);
        bool allDelivered = order.DeliveredCount == order.RequiredSheets;
        settlementTitle.text = allDelivered ? "今日订单已全部交付" : $"第 {order.DeliveredCount} 张已交付";
        settlementText.text = WorkshopStoryUI.SheetDetails(order.LastDelivery.Value, order.DeliveredCount, order.BasePrice) +
            $"\n\n今日已交 {order.DeliveredCount}/{order.RequiredSheets} 张，当日净收入 {order.TodayIncome:+0;-0;0} 元" +
            (order.BatchBonus > 0 ? $"\n整批验收奖励 +{order.BatchBonus} 元" : "") +
            (allDelivered ? "\n这单交齐了。点时钟收工，或去街上逛逛。" : "\n接下来 · " + WorkshopJourney.Resolve(order).Line);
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
