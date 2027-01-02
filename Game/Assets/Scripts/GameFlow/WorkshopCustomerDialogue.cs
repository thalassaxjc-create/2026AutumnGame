using System;
using UnityEngine;

internal sealed partial class WorkshopCustomerDialogue : MonoBehaviour, IDialogueEntryPoint, IDialogueAvailability
{
    VillageActivityView view;
    RepairDiagram repair;
    Action closed;
    CursorLockMode previousLock;
    bool previousVisibility;

    public bool IsDialogueAvailable => WorkshopOrder.Current is { } order &&
        (order.IsTeachingDay ? order.CanTeachLesson : order.CanExplore && order.CurrentPhase != WorkshopOrder.Phase.Home);

    public bool TryBeginDialogue(NpcDialogueInteraction source, Action onDialogueClosed)
    {
        if (!IsDialogueAvailable || closed != null)
            return false;
        view ??= new VillageActivityView(transform, Close);
        closed = onDialogueClosed;
        previousLock = Cursor.lockState;
        previousVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        WorkshopOrder order = WorkshopOrder.Current;
        if (order.IsTeachingDay)
            ShowLessonChoices();
        else
            ShowPaperwork(order);
        view.Root.SetActive(true);
        string musicCue = order.IsTeachingDay && order.CanTeachLesson
            ? "customer.lesson." + order.CurrentLesson + "." + order.PaperStep
            : order.NeedsThreadRepair ? "customer.repair.thread"
            : order.NeedsWarpRepair ? "customer.repair.warp"
            : order.PendingTrial ? "customer.zhou.trial"
            : order.ZhouOrder && order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit
                ? "customer.zhou.accept" : null;
        if (musicCue != null) SceneBgmController.NotifyVillageStoryBeat(musicCue, order);
        return true;
    }

    void ShowPaperwork(WorkshopOrder order, string feedback = "")
    {
        if (order.ZhouOrder && !order.AwaitingReturnedCurtain)
        {
            Zhou(order, feedback);
            return;
        }
        if (order.NeedsThreadRepair)
        {
            ShowStitchRepair(order, feedback);
            return;
        }

        if (order.NeedsWarpRepair)
        {
            ShowClampRepair(order, feedback);
            return;
        }

        if (order.Days == 4)
        {
            view.SetContent("老周", order.DeliveredCount == 0
                ? "老周：断线补好了。拿去纹样台，把这张改成扎花，再交到电脑上。"
                : "老周：翘边拉平了。拿去上漆边台，收一圈朱边青，再交到电脑上。");
            return;
        }

        view.SetContent("纸坊交接", "老周：今天没有要修的帘。");
    }

    void ShowStitchRepair(WorkshopOrder order, string feedback = "")
    {
        view.SetContent("返修 · 补断线", "沿断口补回原来的龟纹。" + feedback);
        StartMending(order, true);
    }

    void StartMending(WorkshopOrder order, bool thread)
    {
        if (order.MinutesUntilClose <= 10)
        {
            view.SetBody("天快黑了，今天来不及修这张帘了。");
            return;
        }
        if (!repair)
            repair = RepairDiagram.Create(view.Root.transform);
        repair.Show(order, thread, view.SetBody, () =>
        {
            if (order != WorkshopOrder.Current || closed == null) return;
            if (thread) FinishThread(order);
            else FinishWarp(order);
        });
    }

    void FinishThread(WorkshopOrder order)
    {
        if (!order.TryFinishThreadRepair())
        {
            ShowStitchRepair(order, "\n今天剩下的时间不够补线了。");
            return;
        }
        if (order.ZhouOrder) { ShowClampRepair(order); return; }
        view.SetContent("断线补上了", "老周：线顺着原来的龟纹接回去了。拿到纹样台，把这张改成扎花，再交到电脑上。");
    }

    void ShowClampRepair(WorkshopOrder order, string feedback = "")
    {
        view.SetContent("返修 · 压平翘边", "把第二张旧帘铺平。" + feedback);
        StartMending(order, false);
    }

    void FinishWarp(WorkshopOrder order)
    {
        if (!order.TryFinishWarpRepair())
        {
            ShowClampRepair(order, "\n今天剩下的时间不够收边了。");
            return;
        }
        if (order.ZhouOrder) { Zhou(order, "翘边压平了。"); return; }
        view.SetContent("翘边压平了", "老周：松边拉平了。拿到上漆边台，收一圈朱边青，再交到电脑上。");
    }

    void ShowLessonChoices()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        if (order.PaperLesson && !order.LessonPrepared) { ChooseSample(order); return; }
        if (order.PaperLesson && order.LessonAdviceGiven) { Paper(order); return; }
        if (order.AilinCurtainWoven)
        {
            if (!order.LessonAdviceGiven)
            {
                view.SetContent("艾琳", order.PatternCritique);
                view.SetPrimary("继续", () =>
                {
                    if (order.TryGivePatternAdvice(order.PatternFault))
                        ShowDest(order);
                });
            }
            else
                ShowDest(order);
            return;
        }
        if (order.LessonPrepared)
        {
            view.SetContent("艾琳跟着你", "艾琳：我跟着你。");
            return;
        }
        view.SetContent("艾琳", "艾琳：我从海外来。我想学做宣纸帘。");
        view.SetPrimary("跟我来", () =>
        {
            if (order.PrepareAilinLesson())
                Close();
            else
                view.SetContent("来不及了", "艾琳：天快黑了，这张帘今天做不完。");
        });
    }

    void ShowCurtainDestinations(string note = null)
    {
        bool tight = WorkshopOrder.Current.AilinWeaveGrade is WorkshopOrder.QualityGrade grade &&
            grade <= WorkshopOrder.QualityGrade.B;
        view.SetContent(tight ? "花心扎紧了" : "花心松了一圈",
            (string.IsNullOrEmpty(note) ? "" : note + "\n") + (tight
                ? "艾琳举起自己织的扎花帘：这张是我做的。要把它留在哪儿？"
                : "有几梭和你教的不一样，花心松着。艾琳还是把帘抱在手里。要把它留在哪儿？"));
        view.SetOption(0, "给艾琳带走", () => FinishLesson(WorkshopOrder.PaperDestination.Visitor));
        view.SetOption(1, "挂在工坊", () => FinishLesson(WorkshopOrder.PaperDestination.Workshop));
        view.SetOption(2, "收进手册", () => FinishLesson(WorkshopOrder.PaperDestination.Journal));
    }

    void FinishLesson(WorkshopOrder.PaperDestination destination)
    {
        var order = WorkshopOrder.Current;
        int before = order.Funds;
        if (!order.TryFinishLesson(destination))
        {
            Close();
            return;
        }
        if (order.Funds > before) WorkshopReceipt.Show("授艺礼", order.Funds - before);
        if (order.PaperLesson)
        {
            view.SetContent("一纸留念", order.PaperDestinationText + "\n回院找舅舅结算五天的账吧。");
            PresentPaper(order, true);
            return;
        }
        view.SetContent("这张帘有了去处", order.PaperDestinationText + "\n和舅舅结算五天的账吧。");
        view.ShowLessonProof(true, "扎花帘");
    }

    void Update()
    {
        if (closed == null)
            return;
        UpdatePull();
    }

    void OnDisable() => Close();

    void Close()
    {
        if (closed == null)
            return;
        pulling = peeling = gripping = false;
        if (repair) repair.gameObject.SetActive(false);
        if (vat) vat.gameObject.SetActive(false);
        if (sampleImage) sampleImage.gameObject.SetActive(false);
        if (sheet) sheet.gameObject.SetActive(false);
        view.Root.SetActive(false);
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
        Action callback = closed;
        closed = null;
        callback();
    }
}
