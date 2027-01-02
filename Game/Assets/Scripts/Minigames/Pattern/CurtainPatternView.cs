using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Desk = CraftDeskGraphic;

[DisallowMultipleComponent]
public sealed class CurtainPatternView : MonoBehaviour
{
    readonly Button[] choices = new Button[CurtainPatternDesign.Choices.Count];
    readonly Text[] status = new Text[CurtainPatternDesign.Choices.Count];
    readonly Text[] tutorialHints = new Text[2];
    readonly Dictionary<CurtainPatternKind, CurtainPatternDraft> practiceDrafts = new();
    readonly StringBuilder crossingRecipe = new(160);
    WorkshopOrder order;
    CurtainPatternDraft draft;
    Action returnToWorkshop;
    GameObject catalog;
    GameObject bench;
    Text catalogNote;
    CurtainPatternGraphic board;
    CurtainPatternGraphic sample;
    Text mode;
    Text title;
    Text caption;
    Text recipe;
    Text instructions;
    Text score;
    Text remark;
    Text actionLabel;
    Text controls;
    Button review, backToCatalog;
    GameObject gradeStamp;
    int selectionFrame;
    bool inspecting;
    bool shuttleUnder;
    CurtainFinishPlan plan;
    float consentAfter;

    public CurtainPatternGraphic Board => board;

    public void Open(WorkshopOrder activeOrder, Action exit)
    {
        order = activeOrder;
        returnToWorkshop = exit;
        if (catalog == null)
            Build();
        gameObject.SetActive(true);
        ShowCatalog();
    }

    public void Close()
    {
        order = null;
        draft?.Release();
        draft = null;
        returnToWorkshop = null;
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (draft != null) board.TickContact();
        Keyboard keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            Exit();
            return;
        }
        // Movement belongs exclusively to the shuttle. Choices and sign-off
        // use the pointer even if a direction or space is still held at the end.
        if (keyboard == null || Time.frameCount == selectionFrame || draft == null || inspecting || draft.CanConfirm) return;
        int direction = (keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed ? 1 : 0);
        bool under = keyboard.spaceKey.isPressed;
        if (PupilTurn)
        {
            GuidePupil(direction, under);
            return;
        }
        int row = draft.CompletedRows;
        int crossings = draft.CheckedCrossings(row);
        bool moved = draft.MoveShuttle(direction, Time.unscaledDeltaTime, under);

        bool layerChanged = shuttleUnder != under;
        shuttleUnder = under;
        if (draft.CompletedRows != row)
        {
            board.Touch(CurtainPatternDesign.ClothPosition(row, draft.GuidePosition(row, 1f)), finish: true);
            ApplyChange(draft.CanConfirm ? "三道齐了，点下方「对样」。"
                : order != null && order.IsTeachingDay ? "艾琳照着第一道走。按住方向键扶梭，遇到反针就帮她换层。"
                : draft.Forward == -1 ? "回梭，从右往左读第二道。" : "最后一道，从左往右收线。");
        }
        else if (draft.CheckedCrossings(row) < crossings)
            ApplyChange(draft.Forward == 1 ? "已挑开这针，按 → 往回穿。" : "已挑开这针，按 ← 往回穿。");
        else if (draft.CheckedCrossings(row) > crossings)
        {
            int last = draft.CheckedCrossings(row) - 1;
            TouchCrossing(row, last);
            bool paired = last + 1 < CurtainPatternDraft.CrossingsPerRow && draft.GoesUnder(row, last + 1) == under;
            ApplyChange(draft.MissedLast
                ? draft.Forward == 1 ? "穿反了。按 ← 退过朱结，再换层穿回。" : "穿反了。按 → 退过朱结，再换层穿回。"
                : paired ? under ? "接着从下穿，空格别松。" : "两针都走上面，空格松着。"
                : last == 0 && row == 0 ? "对了。下一针换层，来不及就松开方向键。" : "");
        }
        else
        {
            if (direction == -draft.Forward && draft.Shuttle.x <= 0f)
                remark.text = draft.Forward == 1 ? "这一道从左起，按 → 走梭。" : "回梭从右起，按 ← 走梭。";
            if (layerChanged)
                ShowLayer();
            if (moved || layerChanged)
                board.RefreshShuttle(shuttleUnder);
        }
    }

    void TouchCrossing(int row, int crossing)
    {
        Vector2 point = draft.GuidePosition(row, CurtainPatternDraft.CrossingProgress(crossing));
        board.RefreshShuttle(shuttleUnder);
        board.Touch(CurtainPatternDesign.ClothPosition(row, point), draft.MissedLast);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
            draft?.Release();
    }

    void ShowCatalog()
    {
        selectionFrame = Time.frameCount;
        inspecting = false;
        draft?.Release();
        draft = null;
        bool teaching = order != null && order.IsTeachingDay;
        bool repairing = order?.HasThreadRepairBlank == true;
        catalogNote.text = order == null ? "开发试玩"
            : teaching ? "艾琳的帘 · 教她扎花"
            : repairing ? "老周的退修帘 · 改成扎花"
            : $"阴干素帘 ×{order.PlainCurtains}　确认成品才用料";
        for (int i = 0; i < choices.Length; i++)
        {
            CurtainPatternKind kind = CurtainPatternDesign.Choices[i];
            var samplePlan = new CurtainFinishPlan(order, kind);
            status[i].text = samplePlan.Allowed ? samplePlan.Label : "本次不用";
            status[i].color = samplePlan.Wanted ? Desk.Jade : WorkshopStoryUI.Wood;
            choices[i].image.color = samplePlan.Wanted ? Desk.Wanted : Desk.Rice;
            choices[i].interactable = samplePlan.Allowed;
        }
        bench.SetActive(false);
        catalog.SetActive(true);
    }

    internal void Select(CurtainPatternKind kind)
    {
        var samplePlan = new CurtainFinishPlan(order, kind);
        if (!samplePlan.Allowed) return;
        if (order != null)
        {
            if (!order.TrySelectPattern(kind))
            {
                if (order.IsTeachingDay)
                    catalogNote.text = "艾琳：我要扎花。别的今天不学。";
                return;
            }
            draft = order.PatternDraft;
        }
        else if (!practiceDrafts.TryGetValue(kind, out draft))
        {
            draft = new CurtainPatternDraft(kind);
            practiceDrafts.Add(kind, draft);
        }

        plan = samplePlan;
        selectionFrame = Time.frameCount;
        shuttleUnder = Keyboard.current?.spaceKey.isPressed == true;
        inspecting = false;
        catalog.SetActive(false);
        bench.SetActive(true);
        mode.text = order == null ? "练习" : order.IsTeachingDay ? "示范第一道，扶她走完后两道"
            : order.HasThreadRepairBlank ? "老周的旧帘"
            : plan.NeedsConsent ? "另做 · 用一张阴干素帘，不能抵单" : "按订单织 · 一张阴干素帘";
        mode.color = plan.NeedsConsent ? Desk.Cinnabar : Desk.Ink;
        sample.Show(kind, isSample: true, showGuide: false);
        for (int i = 0; i < tutorialHints.Length; i++)
        {
            bool under = draft.GoesUnder(0, i);
            var anchor = CurtainPatternDesign.ClothPosition(0, new Vector2(CurtainPatternDraft.CrossingProgress(i), under ? .88f : .12f));
            var hint = tutorialHints[i];
            var ribbon = (RectTransform)hint.transform.parent;
            ribbon.anchorMin = ribbon.anchorMax = anchor;
            hint.text = under ? "按住空格" : "松开空格";
        }
        ApplyChange(plan.NeedsConsent ? plan.Warning
            : draft.CanConfirm ? "三道齐了，点下方「对样」。"
            : draft.CompletedRows > 0 || draft.Shuttle.x > 0f ? "从木梭处接着走。"
            : "看箭头。向上就松开空格，向下就按住。松开方向键能停梭。");
    }

    void Exit() => returnToWorkshop?.Invoke();

    bool PupilTurn => order != null && order.IsTeachingDay && draft != null &&
        draft.CompletedRows > 0 && !draft.CanConfirm && !inspecting;

    void GuidePupil(int direction, bool under)
    {
        int row = draft.CompletedRows;
        int crossings = draft.CheckedCrossings(row);
        bool steadied = direction == draft.Forward;
        // Let the player see which way to turn before Ailin takes the shuttle.
        if (!steadied && draft.Shuttle.x <= .0001f) return;
        if (steadied) draft.TrySteady(draft.Shuttle);
        else draft.Release();
        // On the last pass her remembered sequence fits again. Leave the
        // layer to her and let the player focus on guiding the shuttle.
        shuttleUnder = draft.PupilUnder(steadied, under);
        float target = Mathf.MoveTowards(draft.WorkedFraction(row), 1f, Mathf.Min(.04f, .22f * Time.unscaledDeltaTime));
        draft.GlideLesson(target, shuttleUnder, steadied);
        if (draft.CompletedRows != row)
        {
            board.Touch(CurtainPatternDesign.ClothPosition(row, draft.GuidePosition(row, 1f)), finish: true);
            ApplyChange(draft.CanConfirm ? "三道都教完了，可以对样。" : "艾琳记住第一道了。这一趟扶她走稳就好。");
        }
        else if (draft.CheckedCrossings(row) != crossings)
        {
            int last = draft.CheckedCrossings(row) - 1;
            TouchCrossing(row, last);
            ApplyChange(draft.MissedLast ? "这一梭穿反了。下一梭扶住她。"
                : !steadied ? "木梭偏了。沿箭头方向扶住她。"
                : row == 1 ? "艾琳：回梭要反着穿，我记住了。" : "艾琳：这次让我自己换线。");
        }
        else
        {
            ShowLayer();
            board.RefreshShuttle(shuttleUnder);
        }
    }

    void ReviewOrConfirm()
    {
        if (draft?.CanConfirm != true)
            return;
        if (!inspecting)
        {
            draft.Release();
            inspecting = true;
            consentAfter = Time.unscaledTime + .36f;
            ApplyChange(plan.NeedsConsent ? plan.Warning : draft.ThreadingScore < 60
                ? "朱结标出了穿反的地方。" : "纹路对上了。");
            return;
        }
        if (plan.NeedsConsent && Time.unscaledTime < consentAfter) return;
        if (order == null)
        {
            practiceDrafts.Remove(draft.Kind);
            ShowCatalog();
            return;
        }
        if (order.TryConfirmPattern())
        {
            bool teaching = order.IsTeachingDay;
            string line = order.PatternCritique;
            Exit();
            if (teaching)
                AilinLessonTalk.Show(line, () =>
                {
                    WorkshopOrder current = WorkshopOrder.Current;
                    current?.TryGivePatternAdvice(current.PatternFault);
                });
        }
        else remark.text = order.MinutesUntilClose < order.MinutesNeededForPatternConfirmation
            ? "今天来不及收线了。进度会留下。" : "没能收线。先回工坊看看订单和素帘。";
    }

    void ApplyChange(string message)
    {
        remark.text = message.Length > 0 || draft.CanConfirm ? message : draft.RowHint;
        bool teaching = order != null && order.IsTeachingDay;
        string name = CurtainPatternDesign.Get(draft.Kind).Name;
        title.text = inspecting ? "对样 · " + name : teaching ? "教艾琳 · " + name : name;
        string direction = CurtainPatternDesign.IsReverse(draft.CompletedRows) ? "按 ← 向左穿" : "按 → 向右穿";
        caption.text = teaching && !inspecting && !draft.CanConfirm
            ? draft.CompletedRows == 0 ? "按 → 示范第一道" : $"艾琳在织第 {draft.CompletedRows + 1} 道    ·    {direction}"
            : $"帘面    {draft.CompletedRows} / {CurtainPatternDraft.RowCount} 道已收线" +
            (draft.CanConfirm ? "" : $"    ·    {direction}");
        controls.text = draft.CanConfirm ? "" :
            PupilTurn ? "← → 扶梭    空格换层" : "← → 走梭    空格换层";
        backToCatalog.gameObject.SetActive(!draft.CanConfirm || plan.NeedsConsent);
        board.Show(draft.Kind, draft, showGuide: !inspecting);
        if (!inspecting)
            board.RefreshShuttle(shuttleUnder);
        for (int i = 0; i < tutorialHints.Length; i++)
            tutorialHints[i].transform.parent.gameObject.SetActive(!inspecting && draft.CompletedRows == 0 && draft.CheckedCrossings(0) == i);

        instructions.gameObject.SetActive(!inspecting);
        recipe.gameObject.SetActive(!inspecting);
        gradeStamp.SetActive(inspecting);
        score.gameObject.SetActive(inspecting);
        if (inspecting)
            score.text = $"纹样 {draft.Grade} 级\n穿对 {draft.ThreadingScore / 5} / {CurtainPatternDraft.RowCount * CurtainPatternDraft.CrossingsPerRow} 针";
        else
        {
            ShowLayer();
            ShowRecipe();
        }
        actionLabel.text = inspecting ? (order == null ? "完成试玩" : plan.NeedsConsent ? "另做一张" : "确认成品") : "对样";
        review.image.color = inspecting && plan.NeedsConsent ? WorkshopStoryUI.Wood : Desk.Jade;
        review.gameObject.SetActive(draft.CanConfirm);
    }

    void ShowLayer()
    {
        if (draft.CanConfirm)
            instructions.text = "对照样稿查看成品。";
        else if (PupilTurn)
        {
            int row = draft.CompletedRows;
            int crossing = Mathf.Min(draft.CheckedCrossings(row), CurtainPatternDraft.CrossingsPerRow - 1);
            bool copied = draft.GoesUnder(0, crossing);
            bool needed = draft.GoesUnder(row, crossing);
            instructions.text = copied == needed
                ? (draft.Forward > 0 ? "她来换层 · 按住 → 扶梭" : "她来换层 · 按住 ← 扶梭")
                : copied
                    ? "扶梭时松开空格，从上跨"
                    : "扶梭时按住空格，从下穿";
        }
        else
        {
            int row = draft.CompletedRows, crossing = draft.CheckedCrossings(row);
            if (crossing == CurtainPatternDraft.CrossingsPerRow)
            {
                instructions.text = draft.Forward == 1 ? "按 → 到帘边收线" : "按 ← 到帘边收线";
                return;
            }
            bool wanted = draft.GoesUnder(row, crossing);
            instructions.text = wanted
                ? shuttleUnder ? "从下穿 · 空格别松" : "从下穿 · 按住空格"
                : shuttleUnder ? "从上跨 · 松开空格" : "从上跨 · 空格松着";
        }
    }

    void ShowRecipe()
    {
        crossingRecipe.Clear();
        for (int row = 0; row < CurtainPatternDraft.RowCount; row++)
        {
            if (row > 0)
                crossingRecipe.AppendLine();
            bool reverse = CurtainPatternDesign.IsReverse(row);
            crossingRecipe.Append("第 ").Append(row + 1).Append(reverse ? " 道 ←" : " 道 →");
            for (int column = 0; column < CurtainPatternDraft.CrossingsPerRow; column++)
            {
                int crossing = reverse ? CurtainPatternDraft.CrossingsPerRow - 1 - column : column;
                bool next = row == draft.CompletedRows && crossing == draft.CheckedCrossings(row);
                crossingRecipe.Append('　');
                bool sewn = crossing < draft.CheckedCrossings(row);
                if (next) crossingRecipe.Append("<color=#14634e>");
                else if (sewn) crossingRecipe.Append(draft.ResultAt(row, crossing) == CurtainPatternDraft.CrossingResult.Correct
                    ? "<color=#8d795b>" : "<color=#9e392a>");
                crossingRecipe.Append(draft.GoesUnder(row, crossing) ? '下' : '上');
                if (next || sewn) crossingRecipe.Append("</color>");
            }
        }
        recipe.text = crossingRecipe.ToString();
    }

    void Build()
    {
        WorkshopStoryUI.ConfigureOverlay(gameObject,240);
        Transform plate = Desk.Table(transform,"纹样台画面");
        BuildCatalog(plate);
        BuildBench(plate);
    }

    void BuildCatalog(Transform plate)
    {
        Transform page = WorkshopStoryUI.Region(plate,"纹样选样页",new Rect(0,0,1,1));
        catalog = page.gameObject;
        var ink = Desk.Ink;
        WorkshopStoryUI.Label(page,"选样标题","选一种帘纹",new Rect(.045f,.838f,.47f,.106f),
            58,ink,TextAnchor.MiddleLeft,true);
        catalogNote = WorkshopStoryUI.Label(page,"订单所需","",new Rect(.523f,.851f,.432f,.079f),
            29,ink,TextAnchor.MiddleRight);

        for (int i=0;i<CurtainPatternDesign.Choices.Count;i++)
        {
            CurtainPatternKind kind = CurtainPatternDesign.Choices[i];
            string name = CurtainPatternDesign.Get(kind).Name;
            var swatch = Desk.Action(page,"选样_"+name,"",new Rect(.045f+i*.184f,.215f,.174f,.54f),
                () => Select(kind),sample:true);
            choices[i] = swatch;
            status[i] = WorkshopStoryUI.Label(swatch.transform,"订单","",
                new Rect(.067f,.854f,.866f,.102f),25,Desk.Jade,bold:true);
            var graphic = Desk.Cloth(swatch.transform,"帘纹样片",new Rect(.073f,.32f,.854f,.503f));
            graphic.Show(kind,isSample:true,showGuide:false);
            WorkshopStoryUI.Label(swatch.transform,"名称",name,new Rect(.07f,.052f,.86f,.159f),
                35,ink,bold:true);
        }
        WorkshopStoryUI.Label(page,"选样提示","点一张样帘，照着它走梭。",new Rect(.045f,.039f,.66f,.073f),
            27,ink,TextAnchor.MiddleLeft);
        Desk.Action(page,"回工坊","回工坊",new Rect(.794f,.039f,.161f,.073f),Exit);
    }

    void BuildBench(Transform plate)
    {
        Transform page = WorkshopStoryUI.Region(plate,"纹样加工页",new Rect(0,0,1,1));
        bench = page.gameObject;
        var ink = Desk.Ink;
        title = WorkshopStoryUI.Label(page,"当前纹样","",new Rect(.045f,.839f,.423f,.11f),
            56,ink,TextAnchor.MiddleLeft,true);
        mode = WorkshopStoryUI.Label(page,"加工类型","",new Rect(.475f,.852f,.48f,.074f),
            28,ink,TextAnchor.MiddleRight);
        caption = WorkshopStoryUI.Label(page,"帘面进度","",new Rect(.045f,.748f,.57f,.064f),
            28,ink,TextAnchor.MiddleLeft,true);
        controls = WorkshopStoryUI.Label(page,"操作提示","",new Rect(.62f,.748f,.335f,.064f),
            27,ink,TextAnchor.MiddleRight);
        board = Desk.Cloth(page,"走梭帘面",new Rect(.045f,.224f,.631f,.515f));
        for (int i=0;i<tutorialHints.Length;i++)
        {
            var ribbon = WorkshopStoryUI.Panel(board.transform,"提线签",new Rect(.5f,.5f,0,0),Desk.Jade);
            ribbon.rectTransform.sizeDelta = new Vector2(116,34);
            tutorialHints[i] = WorkshopStoryUI.Label(ribbon.transform,"提线提示","",new Rect(.02f,.02f,.96f,.96f),
                23,Desk.Rice,bold:true);
        }
        var guide = Desk.Note(page,"纹样纸",new Rect(.693f,.224f,.262f,.515f));
        WorkshopStoryUI.Label(guide,"样稿标题","走线样稿",new Rect(.07f,.822f,.86f,.10f),
            29,ink,bold:true);
        sample = Desk.Cloth(guide,"样稿",new Rect(.133f,.531f,.734f,.269f));
        recipe = WorkshopStoryUI.Label(guide,"穿线顺序","",new Rect(.054f,.211f,.892f,.28f),25,ink,bold:true);
        recipe.lineSpacing = 1.3f;
        instructions = WorkshopStoryUI.Label(guide,"织法","",new Rect(.04f,.074f,.92f,.116f),
            26,Desk.Jade,bold:true);
        score = WorkshopStoryUI.Label(guide,"计分","",new Rect(.048f,.166f,.704f,.30f),
            33,ink,bold:true);
        score.lineSpacing = 1.5f;
        gradeStamp = WorkshopStoryUI.Region(guide,"对样印",new Rect(.697f,.209f,.185f,.185f)).gameObject;
        Desk.Seal(gradeStamp.transform,"验纹",new Rect(0,0,1,1));
        remark = WorkshopStoryUI.Label(page,"针路反馈","",new Rect(.045f,.152f,.91f,.061f),
            27,ink,TextAnchor.MiddleLeft);

        backToCatalog = Desk.Action(page,"返回选样","返回选样",new Rect(.045f,.039f,.161f,.073f),ShowCatalog);
        review = Desk.Action(page,"预览纹样","对样",new Rect(.404f,.035f,.192f,.081f),ReviewOrConfirm,true);
        actionLabel = review.GetComponentInChildren<Text>();
        Desk.Action(page,"回工坊","回工坊",new Rect(.794f,.039f,.161f,.073f),Exit);
    }
}
