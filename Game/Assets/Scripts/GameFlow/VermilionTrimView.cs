using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Desk = CraftDeskGraphic;

[DisallowMultipleComponent]
public sealed class VermilionTrimView : MonoBehaviour
{
    static readonly string[] Sides = { "上边", "右边", "下边", "左边" };
    static readonly string[] Directions = { "右", "下", "左", "上" };
    readonly Dictionary<CurtainEdgeStyle, VermilionTrimDraft> practiceDrafts = new();
    readonly Button[] choices = new Button[CurtainEdgePalette.Choices.Length];
    readonly Text[] choiceStatus = new Text[CurtainEdgePalette.Choices.Length];
    WorkshopOrder order;
    VermilionTrimDraft draft;
    Action exit;
    GameObject catalog, work;
    CurtainPatternGraphic board, sample;
    Text catalogNote, title, description, progress, instructions, feedback, confirmLabel;
    Button confirm;
    int selectedOnFrame;
    CurtainFinishPlan plan;
    bool checking;
    float consentAfter;

    public CurtainPatternGraphic Board => board;

    public void Open(WorkshopOrder activeOrder, Action returnToWorkshop)
    {
        order = activeOrder;
        exit = returnToWorkshop;
        if (catalog == null)
            Build();
        ShowCatalog();
    }

    void ShowCatalog()
    {
        selectedOnFrame = Time.frameCount;
        draft?.Release();
        draft = null;
        work.SetActive(false);
        catalog.SetActive(true);
        bool repairing = order?.HasWarpRepairBlank == true;
        catalogNote.text = order == null ? "开发试玩"
            : repairing ? "老周的退修帘 · 收朱边青" : $"阴干素帘 ×{order.PlainCurtains}　确认成品才用料";
        for (int i = 0; i < choices.Length; i++)
        {
            var style = CurtainEdgePalette.Choices[i];
            var samplePlan = new CurtainFinishPlan(order, edge: style);
            choices[i].image.color = samplePlan.Wanted ? Desk.Wanted : Desk.Rice;
            choiceStatus[i].text = samplePlan.Allowed ? samplePlan.Label : "本次不用";
            choiceStatus[i].color = samplePlan.Wanted ? Desk.Jade : WorkshopStoryUI.Wood;
            choices[i].interactable = samplePlan.Allowed;
        }
    }

    internal void Select(CurtainEdgeStyle style)
    {
        plan = new CurtainFinishPlan(order, edge: style);
        if (!plan.Allowed) return;
        if (order != null)
            draft = order.OpenTrimDraft(style);
        else if (!practiceDrafts.TryGetValue(style, out draft))
            practiceDrafts.Add(style, draft = new VermilionTrimDraft(style));
        if (draft == null)
            return;

        selectedOnFrame = Time.frameCount;
        checking = false;
        catalog.SetActive(false);
        work.SetActive(true);
        CurtainEdgePalette palette = CurtainEdgePalette.Get(style);
        title.text = plan.NeedsConsent ? palette.Name + " · 另做" : palette.Name;
        description.text = palette.Description;
        feedback.text = plan.NeedsConsent ? plan.Warning : draft.Complete ? "四个角都压平了。"
            : draft.LaidSteps > 0 ? "从金点接着走。" : "按方向键走边，按住空格压角。";
        board.Show(CurtainPatternKind.None, showGuide: false, edgeWork: draft);
        sample.Show(CurtainPatternKind.None, showGuide: false, finish: style);
        Refresh();
    }

    void Update()
    {
        var keys = Keyboard.current;
        if (keys?.escapeKey.wasPressedThisFrame == true)
        {
            Exit();
            return;
        }
        if (draft == null || Time.frameCount == selectedOnFrame) return;
        board.TickContact();
        if (draft.Complete) return;

        if (keys == null) return;
        bool turning = draft.Turning;
        int side = draft.ActiveSide;
        bool along = side switch
        {
            0 => keys.rightArrowKey.isPressed || keys.dKey.isPressed,
            1 => keys.downArrowKey.isPressed || keys.sKey.isPressed,
            2 => keys.leftArrowKey.isPressed || keys.aKey.isPressed,
            _ => keys.upArrowKey.isPressed || keys.wKey.isPressed
        };
        bool pressing = keys.spaceKey.isPressed;
        if (turning ? !pressing : !along) return;
        draft.RollWithKeys(side, pressing, Time.unscaledDeltaTime);
        board.SetVerticesDirty();
        if (turning == draft.Turning) return;
        board.Touch(draft.Front, finish: turning);
        feedback.text = draft.Complete ? plan.NeedsConsent ? plan.Warning : "四角已压平。"
            : draft.Turning ? "按住空格，压平转角。" : "接着走" + Sides[draft.ActiveSide] + "。";
        Refresh();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && draft != null)
        {
            draft.Release();
            board.SetVerticesDirty();
        }
    }

    void OnDisable() => draft?.Release();

    void Exit() => exit?.Invoke();

    void Confirm()
    {
        if (draft?.Complete != true)
            return;
        if (plan.NeedsConsent && !checking)
        {
            checking = true;
            consentAfter = Time.unscaledTime + .36f;
            feedback.text = plan.Warning;
            confirmLabel.text = "另做一张";
            confirm.image.color = WorkshopStoryUI.Wood;
            instructions.text = "点「另做一张」才会用料\n也可返回选样";
            return;
        }
        if (checking && Time.unscaledTime < consentAfter) return;
        if (order == null)
        {
            practiceDrafts.Remove(draft.Style);
            Exit();
        }
        else if (order.TryConfirmVermilionTrim())
            Exit();
        else feedback.text = order.MinutesUntilClose < order.MinutesNeededForTrimConfirmation
            ? "今天来不及收边了。进度会留下。" : "没能收边。先回工坊看看订单和素帘。";
    }

    void Refresh()
    {
        progress.text = draft.Complete ? "四角收齐" : $"收角  {draft.SealedCorners} / {VermilionTrimDraft.SideCount}";
        instructions.text = draft.Complete ? "四角已齐，确认成品。"
            : draft.Turning ? "按住空格\n压平转角"
            : $"按住{Directions[draft.ActiveSide]}方向键\n沿{Sides[draft.ActiveSide]}上漆";
        confirmLabel.text = plan.NeedsConsent ? "核对样式" : "确认成品";
        confirm.image.color = Desk.Jade;
        confirm.gameObject.SetActive(draft.Complete);
    }

    void Build()
    {
        WorkshopStoryUI.ConfigureOverlay(gameObject, 240);
        Transform plate = Desk.Table(transform,"上漆边台画面");
        Transform page = WorkshopStoryUI.Region(plate,"上漆边选样页",new Rect(0,0,1,1));
        catalog = page.gameObject;
        var ink = Desk.Ink;
        WorkshopStoryUI.Label(page,"选样标题","选一种帘边",new Rect(.045f,.838f,.47f,.106f),
            58,ink,TextAnchor.MiddleLeft,true);
        catalogNote = WorkshopStoryUI.Label(page,"可用素帘","",new Rect(.523f,.851f,.432f,.079f),
            29,ink,TextAnchor.MiddleRight);
        for (int i=0;i<choices.Length;i++)
        {
            CurtainEdgeStyle style = CurtainEdgePalette.Choices[i];
            CurtainEdgePalette palette = CurtainEdgePalette.Get(style);
            Button button = Desk.Action(page,"选边_"+palette.Name,"",
                new Rect(.045f+.232f*i,.215f,.214f,.54f),() => Select(style),sample:true);
            choices[i] = button;
            var swatch = Desk.Cloth(button.transform,"配色样片",new Rect(.084f,.32f,.832f,.503f));
            swatch.Show(CurtainPatternKind.None,showGuide:false,finish:style);
            WorkshopStoryUI.Label(button.transform,"名称",palette.Name,new Rect(.07f,.129f,.86f,.112f),
                35,ink,bold:true);
            WorkshopStoryUI.Label(button.transform,"配色",palette.Description,new Rect(.04f,.038f,.92f,.091f),
                22,ink);
            choiceStatus[i] = WorkshopStoryUI.Label(button.transform,"订单","",
                new Rect(.069f,.854f,.862f,.102f),25,Desk.Jade,bold:true);
        }
        WorkshopStoryUI.Label(page,"选样提示","选样后，方向键走边，空格压角。",new Rect(.045f,.039f,.66f,.073f),
            27,ink,TextAnchor.MiddleLeft);
        Desk.Action(page,"回工坊","回工坊",new Rect(.794f,.039f,.161f,.073f),Exit);

        page = WorkshopStoryUI.Region(plate,"上漆边操作页",new Rect(0,0,1,1));
        work = page.gameObject;
        title = WorkshopStoryUI.Label(page,"当前样式","",new Rect(.045f,.838f,.47f,.106f),
            58,ink,TextAnchor.MiddleLeft,true);
        description = WorkshopStoryUI.Label(page,"配色说明","",new Rect(.53f,.85f,.425f,.079f),
            29,ink,TextAnchor.MiddleRight);
        board = Desk.Cloth(page,"帘边工作板",new Rect(.045f,.236f,.631f,.535f));
        var guide = Desk.Note(page,"收边样稿",new Rect(.695f,.236f,.26f,.535f));
        WorkshopStoryUI.Label(guide,"样稿标题","样帘",new Rect(.07f,.807f,.86f,.103f),
            29,ink,bold:true);
        sample = Desk.Cloth(guide,"收边样帘",new Rect(.132f,.469f,.736f,.311f));
        progress = WorkshopStoryUI.Label(guide,"包边进度","",new Rect(.06f,.297f,.88f,.123f),38,Desk.Jade,bold:true);
        instructions = WorkshopStoryUI.Label(guide,"包边操作","",new Rect(.055f,.085f,.89f,.201f),
            27,ink);
        feedback = WorkshopStoryUI.Label(page,"操作反馈","",new Rect(.045f,.152f,.91f,.061f),
            27,ink,TextAnchor.MiddleLeft);
        Desk.Action(page,"返回选样","返回选样",new Rect(.045f,.039f,.161f,.073f),ShowCatalog);
        confirm = Desk.Action(page,"确认包边","确认成品",new Rect(.404f,.035f,.192f,.081f),Confirm,true);
        confirmLabel = confirm.GetComponentInChildren<Text>();
        Desk.Action(page,"回工坊","回工坊",new Rect(.794f,.039f,.161f,.073f),Exit);
    }
}
