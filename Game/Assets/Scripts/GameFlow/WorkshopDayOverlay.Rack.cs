using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static WorkshopStoryUI;

public sealed partial class WorkshopOrder
{
    // The shortcut only advances the normal clock. Collection always stays at the rack.
    internal bool CanWaitForRack => !DayEnded && !running.HasValue && CanExplore &&
        IsDrying && !CanCollectDried && RemainingDryingMinutes > 0 && RemainingDryingMinutes < MinutesUntilClose;

    internal bool CanWaitForSteward => CurrentPhase == Phase.OrderComplete && Days < LastStoryDay &&
        HasOfficialTip && !OfficialJobCompleted && Hour < OfficialOpeningHour && !IsDrying && !CanCollectDried &&
        !DayEnded && !running.HasValue;

    internal bool WaitForSteward()
    {
        if (!CanWaitForSteward) return false;
        GamePersistence.SaveSafety.StateChanging();
        AdvanceTime((OfficialOpeningHour - Hour) * 60 - Minute);
        return CanInspectOfficialPaper;
    }

    internal bool WaitForRack()
    {
        if (!CanWaitForRack) return false;
        GamePersistence.SaveSafety.StateChanging();
        AdvanceTime(RemainingDryingMinutes);
        return true;
    }

    internal string UnfinishedNotice()
    {
        if (IsTeachingDay) return "艾琳还没学完。现在收工，她就要启程了。";
        if (ZhouOrder) return "老周还没验收。现在收工，这一单就没有工钱了。";
        string warning = $"还有 {RequiredSheets - DeliveredCount} 张没交。收工后，今天的订单就过期了。";
        if (AvailableOrderCurtains > 0) return warning + "\n背包里已有成品，去电脑交单就能收款。";
        if (IsDrying || CanCollectDried) return warning + "\n架上的帘会保留，明天的订单会换样。";
        return warning;
    }
}

public sealed partial class WorkshopDayOverlay
{
    Button waitForRack;
    Text waitLabel;
    GameObject confirmation;
    int lastReady = -1;
    int confirmationFrame;
    PlayerController confirmPlayer;
    bool resumePlayer;

    void BuildRackClock()
    {
        waitForRack = Button(transform, "等待阴干", "", new Rect(0,1,0,0), Green, 23, WaitAtClock);
        var rect = (RectTransform)waitForRack.transform;
        rect.pivot = new Vector2(0,1);
        rect.sizeDelta = new Vector2(198,52);
        waitLabel = waitForRack.GetComponentInChildren<Text>();
        waitForRack.gameObject.SetActive(false);
    }

    void RefreshRackClock(bool interactive)
    {
        if (!waitForRack) return;
        waitForRack.interactable = !tutorialPreview;
        bool steward = interactive && order.CanWaitForSteward;
        bool show = interactive && (order.CanWaitForRack || steward) && !VillageSpottedGrove.IsSneaking;
        if (show != waitForRack.gameObject.activeSelf)
        {
            waitForRack.gameObject.SetActive(show);
            OnRectTransformDimensionsChange();
        }
        if (!show) return;
        int ready = steward ? -2 : order.Hour * 60 + order.Minute + order.RemainingDryingMinutes;
        if (lastReady == ready) return;
        lastReady = ready;
        waitLabel.text = steward ? $"等府上开门  {WorkshopOrder.OfficialOpeningHour:00}:00" : $"等到帘干  {ready / 60:00}:{ready % 60:00}";
    }

    void WaitAtClock()
    {
        if (!clockExpanded || tutorialPreview || GameFlowModalState.IsInteractionBlocked ||
            SceneTransitionState.IsLoading || VillageSpottedGrove.IsSneaking) return;
        if (order.WaitForRack() || order.WaitForSteward()) ClockExpanded = false;
    }

    void ConfirmUnfinished()
    {
        if (confirmation) return;
        ClockExpanded = false;
        GameFlowModalState.Acquire(this);
        confirmPlayer = FindFirstObjectByType<PlayerController>();
        resumePlayer = confirmPlayer && confirmPlayer.enabled;
        if (resumePlayer) confirmPlayer.enabled = false;
        var shade = Panel(transform, "提前收工确认", new Rect(0,0,1,1), new Color(0.055f,.063f,.054f,.52f), true);
        confirmation = shade.gameObject;
        confirmationFrame = Time.frameCount;
        var sheet = Region(shade.transform, "账页", new Rect(.25f,.325f,.50f,.35f));
        DialogueInk.Back(sheet, "暮色");
        Label(sheet, "题签", order.IsTeachingDay ? "今天就送别艾琳？" : "还没交齐，就收工吗？",
            new Rect(.065f,.705f,.87f,.18f), 41, DialogueInk.Gold, bold:true);
        Label(sheet, "后果", order.UnfinishedNotice(), new Rect(.055f,.40f,.89f,.27f), 27, DialogueInk.Ivory);
        var back = Button(sheet, "继续今天", "继续今天", new Rect(.115f,.125f,.35f,.179f), Green, 27, CancelConfirmation);
        var leave = Button(sheet, "确认提前收工", order.IsTeachingDay ? "结束五天" : "今天收工",
            new Rect(.54f,.125f,.34f,.179f), Wood, 26, ConfirmEnd);
        DialogueInk.Style(back, true);
        DialogueInk.Style(leave);
    }

    void Update()
    {
        AnimateLedger();
        ReadTimeKeys();
    }

    void ConfirmEnd()
    {
        if (!confirmation || Time.frameCount == confirmationFrame) return;
        CancelConfirmation();
        FinishDay();
    }

    void CancelConfirmation()
    {
        if (!confirmation) return;
        confirmation.SetActive(false);
        Destroy(confirmation);
        confirmation = null;
        if (confirmPlayer && resumePlayer && !SceneTransitionState.IsLoading) confirmPlayer.enabled = true;
        confirmPlayer = null;
        GameFlowModalState.Release(this);
    }
}
