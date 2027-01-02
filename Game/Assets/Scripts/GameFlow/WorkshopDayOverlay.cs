using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>World clock, end-of-day action, and daily earnings.</summary>
public sealed partial class WorkshopDayOverlay : MonoBehaviour
{
    static readonly WorkshopOrder.ClockSpeed[] Speeds =
    {
        WorkshopOrder.ClockSpeed.Paused, WorkshopOrder.ClockSpeed.Normal,
        WorkshopOrder.ClockSpeed.Double, WorkshopOrder.ClockSpeed.Quadruple
    };
    static readonly string[] SpeedLabels = { "暂停", "正常", "2×", "4×" };

    readonly Button[] speedButtons = new Button[Speeds.Length];
    WorkshopOrder order;
    GameObject clockBar;
    GameObject clockDismiss;
    bool clockExpanded;
    bool tutorialPreview, beforeTutorialExpanded;
    bool[] beforeTutorialButtons;
    Selectable.Transition[] beforeTutorialTransitions;
    internal Transform TutorialNextDayTarget => endDay.transform;
    internal void BeginTutorialPreview()
    {
        if (tutorialPreview) return;
        beforeTutorialExpanded = ClockExpanded;
        beforeTutorialButtons = new bool[speedButtons.Length + 1];
        beforeTutorialTransitions = new Selectable.Transition[speedButtons.Length + 1];
        for (int i = 0; i < speedButtons.Length; i++)
        {
            beforeTutorialButtons[i] = speedButtons[i].interactable;
            beforeTutorialTransitions[i] = speedButtons[i].transition;
            speedButtons[i].transition = Selectable.Transition.None;
            speedButtons[i].interactable = false;
        }
        beforeTutorialButtons[speedButtons.Length] = endDay.interactable;
        beforeTutorialTransitions[speedButtons.Length] = endDay.transition;
        endDay.transition = Selectable.Transition.None;
        tutorialPreview = true; clockExpanded = true; Refresh(true);
    }
    internal void EndTutorialPreview()
    {
        if (!tutorialPreview) return;
        tutorialPreview = false; clockExpanded = beforeTutorialExpanded;
        Refresh(!GameFlowModalState.IsModalOpen && !SceneTransitionState.IsLoading);
        for (int i = 0; i < speedButtons.Length; i++)
        {
            speedButtons[i].transition = beforeTutorialTransitions[i];
            speedButtons[i].interactable = beforeTutorialButtons[i];
        }
        endDay.transition = beforeTutorialTransitions[speedButtons.Length];
        endDay.interactable = beforeTutorialButtons[speedButtons.Length];
    }
    public bool ClockExpanded {
        get=>clockExpanded;
        set { clockExpanded=value;if(order!=null&&endDay!=null)Refresh(!GameFlowModalState.IsModalOpen&&!SceneTransitionState.IsLoading); }
    }
    Button endDay;
    Text endDayLabel;
    WorkshopOrder.ClockSpeed renderedSpeed = (WorkshopOrder.ClockSpeed)(-1);
    GameObject morning;
    PlayerController morningPlayer;
    bool morningPlayerWasEnabled;
    GameObject report;
    Text reportTitle;
    Text reportRows;
    Text reportAction;
    Button alternateAction;
    int endingStep;
    bool shareNotes;
    SettlementExitController timeoutExit;

    public void Build(WorkshopOrder story)
    {
        order = story;
        clockExpanded=false;
        var dismiss=WorkshopStoryUI.Panel(transform,"时间面板外部关闭",new Rect(0,0,1,1),Color.clear,true);
        dismiss.canvasRenderer.cullTransparentMesh=false;
        dismiss.gameObject.AddComponent<Button>().onClick.AddListener(()=>ClockExpanded=false);
        clockDismiss=dismiss.gameObject;clockDismiss.SetActive(false);
        var bar = WorkshopStoryUI.Panel(transform, "时间倍率", new Rect(0, 1, 0, 0),
            new Color32(45, 35, 27, 232), true);
        bar.rectTransform.pivot = new Vector2(0, 1);
        bar.rectTransform.anchoredPosition = new Vector2(235, -88);
        bar.rectTransform.sizeDelta = new Vector2(405, 52);
        clockBar = bar.gameObject;
        clockBar.SetActive(false);
        WorkshopStoryUI.Label(bar.transform, "标题", "时间", new Rect(.015f, .09f, .16f, .82f),
            24, WorkshopStoryUI.Paper, bold: true);
        for (int i = 0; i < Speeds.Length; i++)
        {
            var speed = Speeds[i];
            speedButtons[i] = WorkshopStoryUI.Button(bar.transform, "时间 · " + SpeedLabels[i], SpeedLabels[i],
                new Rect(.18f + .202f * i, .10f, .19f, .80f), WorkshopStoryUI.Wood,
                24, () => SelectSpeed(speed));
        }
        DrawSpeed();
        endDay = WorkshopStoryUI.Button(transform, "进入下一天", "进入下一天", new Rect(0, 1, 0, 0),
            WorkshopStoryUI.Green, 24, EndDay);
        var endDayRect = (RectTransform)endDay.transform;
        endDayRect.pivot = new Vector2(0, 1);
        endDayRect.anchoredPosition = new Vector2(660, -88);
        endDayRect.sizeDelta = new Vector2(176, 52);
        endDayLabel = endDay.GetComponentInChildren<Text>();
        endDay.gameObject.SetActive(false);
        BuildRackClock();
        BindClockKeys();
        OnRectTransformDimensionsChange();
    }

    void OnRectTransformDimensionsChange()
    {
        if(clockBar==null||endDay==null)return;
        float top=((RectTransform)transform).rect.height*.0635f-26f;
        ((RectTransform)clockBar.transform).anchoredPosition=new Vector2(235,-top);
        bool waiting = waitForRack != null && waitForRack.gameObject.activeSelf;
        float room=((RectTransform)transform).rect.width;
        float next=waiting ? 876 : 660;
        if (waiting) ((RectTransform)waitForRack.transform).anchoredPosition = new Vector2(657,-top);
        ((RectTransform)endDay.transform).anchoredPosition = room < next + 190
            ? new Vector2(235,-top-64) : new Vector2(next,-top);
    }

    public void Refresh(bool worldVisible)
    {
        if (FeatureTutorialOverlay.IsShowing) worldVisible = true;
        bool showClock = ClockExpanded && worldVisible && order.CurrentPhase != WorkshopOrder.Phase.Complete;
        clockDismiss.SetActive(showClock);
        if (clockBar.activeSelf != showClock)
            clockBar.SetActive(showClock);
        if (showClock)
            DrawSpeed();
        RefreshRackClock(showClock);
        bool showEndDay = ClockExpanded && worldVisible && (tutorialPreview || order.CanCloseDay && !order.TaughtLesson.HasValue);
        if (endDay.gameObject.activeSelf != showEndDay)
            endDay.gameObject.SetActive(showEndDay);
        if (showEndDay)
        {
            endDayLabel.text = order.Days < WorkshopOrder.LastStoryDay ? "进入下一天" : "收工结账";
            endDay.interactable = !tutorialPreview && !VillageSpottedGrove.IsSneaking;
        }
        if (worldVisible && !FeatureTutorialOverlay.IsShowing && order.CurrentSettlement is { } record)
            ShowReport(record);
    }

    void EndDay()
    {
        if (GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading || tutorialPreview ||
            VillageSpottedGrove.IsSneaking || !order.CanCloseDay)
            return;
        if (order.DeliveredCount < order.RequiredSheets)
        {
            ConfirmUnfinished();
            return;
        }
        FinishDay();
    }

    void FinishDay()
    {
        if (GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading ||
            VillageSpottedGrove.IsSneaking || !order.CloseDay())
            return;
        if (order.CanAdvanceDay && WorkshopStoryUI.AdvanceDay(order))
            return;
        ShowReport(order.CurrentSettlement.Value);
    }

    void SelectSpeed(WorkshopOrder.ClockSpeed speed)
    {
        if (GameFlowModalState.IsModalOpen || SceneTransitionState.IsLoading ||
            order.CurrentPhase == WorkshopOrder.Phase.Complete)
            return;
        order.SetClockSpeed(speed);
        DrawSpeed();
    }

    void DrawSpeed()
    {
        if (renderedSpeed == order.Speed)
            return;
        renderedSpeed = order.Speed;
        for (int i = 0; i < Speeds.Length; i++)
        {
            bool active = Speeds[i] == renderedSpeed;
            speedButtons[i].image.color = active ? WorkshopStoryUI.Green : WorkshopStoryUI.Wood;
            speedButtons[i].GetComponentInChildren<Text>().text = active ? "· " + SpeedLabels[i] : SpeedLabels[i];
        }
    }

    public void ShowMorning()
    {
        if (!order.TakeMorningNotice())
            return;
        var cover = WorkshopStoryUI.Panel(transform, "换日字幕", new Rect(0, 0, 1, 1), WorkshopStoryUI.Ink, true);
        morning = cover.gameObject;
        var ink = cover.transform;
        var gold = new Color32(238,200,136,255);
        var muted = new Color32(214,209,184,255);
        var rule = new Color32(212,178,118,123);
        string subject = order.Days switch
        {
            2 => "纸上藏花", 3 => "一青一褐", 4 => "薄在何处", _ => "第一张纸"
        };
        WorkshopStoryUI.Label(ink, "清晨", "河湾村    ·    早六时    ·    舅舅家",
            new Rect(.12f,.80f,.76f,.05f),24,muted);
        WorkshopStoryUI.Label(ink, "新一天", order.DayName + "   " + subject,
            new Rect(.09f,.635f,.82f,.138f), 70, WorkshopStoryUI.Paper, bold:true);
        WorkshopStoryUI.Panel(ink,"上栏",new Rect(.29f,.604f,.42f,.0017f),rule);
        if (order.PreviousSettlement is { } record)
        {
            int gap = record.PlayerTotal - Mathf.Max(record.XiaoPiTotal,record.XiaoBaiTotal);
            string rival = record.XiaoPiTotal >= record.XiaoBaiTotal ? "小皮" : WorkshopHudV2.DogName;
            string race = gap == 0 ? "并列第一" : gap > 0 ? $"领先 {gap} 元" : $"离{rival}还差 {-gap} 元";
            WorkshopStoryUI.Label(ink,"昨日账目",$"昨日净收入  {record.PlayerIncome:+0;-0;0} 元     ·     {race}",
                new Rect(.12f,.491f,.76f,.074f),35,gold,bold:true);
            WorkshopStoryUI.Label(ink,"资金累计",WorkshopStoryUI.CumulativeFundsText(record),
                new Rect(.11f,.422f,.78f,.06f),26,muted);
            if (record.XiaoPiPenalized)
                WorkshopStoryUI.Label(ink,"扣款原因",WorkshopStoryUI.SabotageText,
                    new Rect(.08f,.354f,.84f,.058f),23,muted);
        }
        WorkshopStoryUI.Panel(ink,"下栏",new Rect(.29f,.325f,.42f,.0017f),rule);
        WorkshopStoryUI.Label(ink,"今日街闻","街闻    " + order.StreetHint,
            new Rect(.07f,.207f,.86f,.084f),29,WorkshopStoryUI.Paper);
        WorkshopStoryUI.Label(ink,"慢读","点击继续",
            new Rect(.10f,.056f,.80f,.055f),21,muted);
        GameFlowModalState.Acquire(this);
        morningPlayer = FindFirstObjectByType<PlayerController>();
        if (morningPlayer != null)
        {
            morningPlayerWasEnabled = morningPlayer.enabled;
            morningPlayer.enabled = false;
        }
        StartCoroutine(MorningCaption());
    }

    IEnumerator MorningCaption()
    {
        while (SceneTransitionState.IsLoading)
            yield return null;
        yield return null;
        while (morning && Mouse.current?.leftButton.wasReleasedThisFrame != true)
            yield return null;
        WorkshopHudV2.ConsumeDismissal();
        CloseMorning();
    }

    void CloseMorning()
    {
        if (morning == null)
            return;
        Destroy(morning);
        morning = null;
        if (morningPlayer != null)
            morningPlayer.enabled = morningPlayerWasEnabled;
        GameFlowModalState.Release(this);
    }

    void ShowReport(WorkshopOrder.DaySettlement record)
    {
        if (report == null)
            BuildReport(record);
        if (timeoutExit.IsSettlementActive)
            return;
        reportTitle.text = order.DayName + " · 收工";
        reportRows.text = WorkshopStoryUI.SettlementText(order, record);
        reportAction.text = order.CanAdvanceDay ? "收工，进入下一天" : "听舅舅说";
        if (!timeoutExit.BeginSettlement(report)) return;
        if (order.FinalSettlementAcknowledged && endingStep == 0)
        {
            // Older saves allowed free movement after the ending. Reopen the actual last letter.
            var last = order.Journal.Events.FindLast(e => e.Title != null && e.Title.StartsWith("结局"));
            endingStep = 3;
            reportTitle.text = last?.Title ?? "五日学艺录";
            OpenLastLeaf(last != null && last.Title.Contains("下一张帘"));
            reportRows.text = last?.Notes ?? order.LearningSummary();
            reportRows.gameObject.AddComponent<LastLetterTypeset>().Fit();
            reportAction.text = "返回主菜单";
        }
    }

    void BuildReport(WorkshopOrder.DaySettlement record)
    {
        timeoutExit = gameObject.AddComponent<SettlementExitController>();
        var overlay = WorkshopStoryUI.Panel(transform, "每日结算", new Rect(0, 0, 1, 1),
            new Color32(31, 25, 20, 209), true);
        report = overlay.gameObject;
        PrepareLedger(record);
        report.SetActive(false);
    }

    internal void LeaveReport()
    {
        if (order.CanAdvanceDay)
        {
            if (!WorkshopStoryUI.AdvanceDay(order))
            {
                reportTitle.text = "转场暂未就绪，请重试";
                return;
            }
        }
        else if (endingStep == 0)
        {
            endingStep = 1;
            reportTitle.text = "写给下一双手";
            var record = order.CurrentSettlement.Value;
            string result = record.RankOf(record.PlayerTotal) switch
            {
                1 when record.PlayerTotal > record.XiaoPiTotal && record.PlayerTotal > record.XiaoBaiTotal =>
                    "舅舅：你挣得最多。工坊钥匙在这儿，你想接单时就来拿。",
                1 => "舅舅：头名打了个平手。钥匙先挂回门口，谁要开工都用得着。",
                _ => "舅舅：榜首按约定先选工位。你这几天学到的，下回还用得上。"
            };
            reportRows.text = result + "\n" + order.RivalReply() + "\n\n你这几天留下的记录，愿意给来访的人看吗？";
            BeginPage(true);
            reportAction.text = "把记录留给工坊";
            alternateAction.GetComponentInChildren<Text>().text = "把记录带在身边";
            alternateAction.gameObject.SetActive(true);
            return;
        }
        else if (endingStep < 3)
        {
            ChooseEnding(true);
            return;
        }
        else
        {
            // Keep the modal and player lock through the scene change.
            if (!mainAction.interactable) return;
            order.AcknowledgeFinalSettlement();
            mainAction.interactable = false;
            WorkshopHudV2.EndSession();
            return;
        }
        timeoutExit.CloseAndResume();
    }

    internal void ChooseEnding(bool firstOption)
    {
        if (endingStep == 1)
        {
            shareNotes = firstOption;
            endingStep = 2;
            BeginPage(true);
            reportTitle.text = "明天去哪儿";
            reportRows.text = shareNotes
                ? "你把愿意给人看的几页留在了工坊。舅舅找了个干净的木匣，把它们和旧样帘放在一起。"
                : "你把手册收进包里。舅舅说，哪天想添一页，回来找他就行。";
            if (order.TaughtLesson.HasValue)
                reportRows.text += order.Arrival switch
                {
                    WorkshopOrder.Homecoming.Rest => "\n\n“歇得怎么样？”舅舅看着你指甲缝里的漆，先笑了。",
                    WorkshopOrder.Homecoming.Help => "\n\n“说好回来搭把手，你倒带出个徒弟来。”舅舅笑了。",
                    _ => ""
                };
            reportAction.text = "留村，试着接下一单";
            alternateAction.GetComponentInChildren<Text>().text = "出村，看看还有什么想做";
            return;
        }

        if (endingStep != 2)
            return;
        endingStep = 3;
        string title = firstOption ? "结局 · 下一张帘" : "结局 · 路还长";
        string epilogue = firstOption
            ? "你把接单牌挂回门口。天刚亮，小皮就举着一根劈歪的竹片来敲门。\n“师傅，下一刀怎么下？”"
            : order.DeliveredCount > 0
                ? "你拖着行李箱出了村。舅舅塞进侧袋的那把篾刀，刀口还包着旧报纸。"
                : "你拖着来时的行李箱出了村。后来舅舅寄来一张试纸，背面问你今天走到了哪里。";
        if (order.PaperLesson && order.TaughtLesson.HasValue)
        {
            if (!firstOption) epilogue = "你拖着行李箱出了村。车开过河桥，工坊屋顶的最后一排瓦也看不见了。";
            if (order.FirstPaperDestination == WorkshopOrder.PaperDestination.Visitor)
                epilogue += "\n艾琳带走的那张纸，后来成了一封信。村印旁多了一行小字：“这次，两边一样平。”";
        }
        else if (order.TaughtLesson.HasValue && !order.LessonSucceeded)
            epilogue += "\n艾琳把花心松了的那张帘夹进信里，说下次想再扎紧一点。";
        if (order.TaughtLesson.HasValue && (!order.PaperLesson || order.FirstPaperDestination != WorkshopOrder.PaperDestination.Visitor))
            epilogue += "\n" + order.PaperDestinationText;
        epilogue += shareNotes ? "\n舅舅把你的手记放在了头一格，正好够小徒弟伸手拿。" : "\n手册里还夹着一根竹丝，两边都留了空白。";
        reportTitle.text = title;
        OpenLastLeaf(firstOption);
        if (order.JobDone(WorkshopOrder.StreetJob.Scholarship))
            epilogue += firstOption ? "\n七坨把那块优秀人才牌叼来，靠在接单牌旁。" : "\n车站送行的七坨，脖子上还挂着那块优秀人才牌。";
        else if (order.JobDone(WorkshopOrder.StreetJob.Scuffle))
            epilogue += "\n那张抢回来的回执，舅舅用竹夹夹在了柜台上。";
        else if (order.JobDone(WorkshopOrder.StreetJob.Review))
            epilogue += "\n徐姐说，她至今还留着那张给七坨的好评。";
        else if (order.TeaNoticeCompleted)
            epilogue += "\n王老板收摊前，照旧给写告示的人留一壶茶。";
        if (order.SignedIndex >= 0) epilogue += "\n落款　" + order.Signature;
        reportRows.text = epilogue;
        reportRows.gameObject.AddComponent<LastLetterTypeset>().Fit();
        reportAction.text = "返回主菜单";
        alternateAction.gameObject.SetActive(false);
        order.Journal.AddEvent("五日学艺录", order.LearningSummary(), announce: false);
        order.Journal.AddEvent(title, epilogue, announce: true);
    }

    void OnDisable()
    {
        CancelConfirmation();
        CloseMorning();
    }
}
