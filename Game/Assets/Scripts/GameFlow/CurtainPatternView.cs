using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CurtainPatternView : MonoBehaviour
{
    static readonly Color32 Card = new(233, 218, 181, 255);
    static readonly Color32 OrderCard = new(210, 213, 169, 255);
    readonly Button[] choices = new Button[CurtainPatternDesign.Choices.Count];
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
    Text processingTime;
    Text remark;
    Text actionLabel;
    Text controls;
    Button undo;
    Button review;
    Button continueWork;
    readonly Outline[] focus = new Outline[CurtainPatternDesign.Choices.Count];
    int choice;
    int selectionFrame;
    bool inspecting;
    bool shuttleUnder;
    bool pupilRemarks;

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
        if (pupilRemarks) AilinDanmaku.Stop();
        pupilRemarks = false;
        order = null;
        draft?.Release();
        draft = null;
        returnToWorkshop = null;
        gameObject.SetActive(false);
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            Exit();
            return;
        }
        if (keyboard == null || Time.frameCount == selectionFrame) return;
        bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
        if (draft == null)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame) MoveFocus(-1);
            else if (keyboard.rightArrowKey.wasPressedThisFrame) MoveFocus(1);
            else if (enter && choices[choice].interactable) Select(CurtainPatternDesign.Choices[choice]);
            return;
        }
        if (keyboard.backspaceKey.wasPressedThisFrame)
        {
            if (inspecting) ReturnToStitching();
            else ShowCatalog();
            return;
        }
        if (enter && draft.CanConfirm)
        {
            ReviewOrConfirm();
            return;
        }
        if (inspecting) return;
        if (keyboard.rKey.wasPressedThisFrame)
        {
            Redo();
            return;
        }
        int direction = (keyboard.rightArrowKey.isPressed ? 1 : 0) - (keyboard.leftArrowKey.isPressed ? 1 : 0);
        bool under = keyboard.spaceKey.isPressed;
        if (PupilTurn)
        {
            if (!pupilRemarks)
            {
                pupilRemarks = true;
                AilinDanmaku.Play(transform,
                    "这一梭从下面穿吗", "线好密", "这怎么这么难", "我怕扎反了", "手要这样拿梭吗");
            }
            GuidePupil(direction, under);
            return;
        }
        if (pupilRemarks)
        {
            pupilRemarks = false;
            AilinDanmaku.Stop();
        }
        if (draft.CanConfirm)
            return;

        int row = draft.CompletedRows;
        int crossings = draft.CheckedCrossings(row);
        bool moved = draft.MoveShuttle(direction, Time.unscaledDeltaTime, under);

        bool layerChanged = shuttleUnder != under;
        shuttleUnder = under;
        if (draft.CompletedRows != row)
            ApplyChange(draft.CanConfirm ? "三道已收线，可以对样。"
                : order != null && order.IsTeachingDay ? "艾琳会照着第一道走。按住对应方向键扶梭，空格改上下。"
                : "换个方向，接着走下一道。");
        else if (draft.CheckedCrossings(row) < crossings)
            ApplyChange("已退回线结前，可以重新穿线。");
        else if (draft.CheckedCrossings(row) > crossings)
        {
            int last = draft.CheckedCrossings(row) - 1;
            ApplyChange(draft.ResultAt(row, last) == CurtainPatternDraft.CrossingResult.Wrong
                ? "朱色线结处穿反了。反向退回可重穿，按 R 可重织整道。" : "");
        }
        else
        {
            if (layerChanged)
                ShowLayer();
            if (moved || layerChanged)
                board.RefreshShuttle(shuttleUnder);
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
            draft?.Release();
    }

    void MoveFocus(int step)
    {
        focus[choice].enabled = false;
        for (int i = 0; i < choices.Length; i++)
        {
            choice = (choice + step + choices.Length) % choices.Length;
            if (choices[choice].interactable) break;
        }
        focus[choice].enabled = true;
    }

    void ShowCatalog()
    {
        selectionFrame = Time.frameCount;
        if (pupilRemarks) AilinDanmaku.Stop();
        pupilRemarks = false;
        inspecting = false;
        choice = choices.Length - 1;
        draft?.Release();
        draft = null;
        bool teaching = order != null && order.IsTeachingDay;
        bool repairing = order?.HasThreadRepairBlank == true;
        bool marksOrder = order != null && (order.IsPatternOrder || repairing || teaching);
        catalogNote.text = order == null ? "开发试玩"
            : teaching ? "艾琳要扎花。浅绿是她选的。"
            : repairing ? "老周的退修帘 · 改成扎花"
            : $"阴干素帘 ×{order.PlainCurtains}" + (marksOrder ? "　浅绿标出今日待交纹样" : "");
        for (int i = 0; i < choices.Length; i++)
        {
            CurtainPatternKind kind = CurtainPatternDesign.Choices[i];
            bool wanted = teaching ? kind == order.AilinPattern
                : order?.NeedsStyle(new WorkshopOrder.SheetStyle(kind)) == true;
            focus[i].enabled = false;
            if (marksOrder && wanted) choice = (i + choices.Length - 1) % choices.Length;
            choices[i].image.color = marksOrder && wanted ? OrderCard : Card;
            choices[i].interactable = !repairing || kind == order.RequestedSheet(0).Pattern;
        }
        bench.SetActive(false);
        catalog.SetActive(true);
        MoveFocus(1);
    }

    internal void Select(CurtainPatternKind kind)
    {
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

        selectionFrame = Time.frameCount;
        shuttleUnder = Keyboard.current?.spaceKey.isPressed == true;
        inspecting = false;
        catalog.SetActive(false);
        bench.SetActive(true);
        mode.text = order == null ? "开发试玩" : order.IsTeachingDay ? "教艾琳 · 扎花" : "使用一张阴干素帘";
        processingTime.text = order == null ? "" : $"加工 {order.PatternMinutes} 分钟";
        sample.Show(kind, isSample: true, showGuide: false);
        for (int i = 0; i < tutorialHints.Length; i++)
            tutorialHints[i].text = draft.GoesUnder(0, i) ? "按住空格" : "松开空格";
        ApplyChange("");
    }

    void Exit() => returnToWorkshop?.Invoke();

    bool PupilTurn => order != null && order.IsTeachingDay && draft != null &&
        draft.CompletedRows > 0 && !draft.CanConfirm && !inspecting;

    void Redo()
    {
        if (!inspecting && draft?.RedoRow() == true)
            ApplyChange(order != null && order.IsTeachingDay ? "这一道退回去了，再教她。" : "这一道已退回起点。");
    }

    void GuidePupil(int direction, bool under)
    {
        int row = draft.CompletedRows;
        int crossings = draft.CheckedCrossings(row);
        int next = Mathf.Min(crossings, CurtainPatternDraft.CrossingsPerRow - 1);
        bool steadied = direction == (CurtainPatternDesign.IsReverse(row) ? -1 : 1);
        if (steadied) draft.TrySteady(draft.Shuttle);
        else draft.Release();
        shuttleUnder = steadied ? under : draft.GoesUnder(0, next);
        float target = Mathf.MoveTowards(draft.WorkedFraction(row), 1f, Mathf.Min(.04f, .22f * Time.unscaledDeltaTime));
        draft.GlideLesson(target, shuttleUnder, steadied);
        if (draft.CompletedRows != row)
            ApplyChange(draft.CanConfirm ? "三道都教完了，可以对样。" : "这一道她走完了。下一道她还会照搬第一道。");
        else if (draft.CheckedCrossings(row) != crossings)
        {
            int last = draft.CheckedCrossings(row) - 1;
            ApplyChange(draft.ResultAt(row, last) == CurtainPatternDraft.CrossingResult.Wrong
                ? "这一梭穿反了。按 R 可以再教这一道。" : "艾琳：这梭对了。");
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
            ApplyChange(draft.ThreadingScore < 60 ? "朱色线结标出了错压的位置。" : "");
            return;
        }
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
        else
            remark.text = order.IsTeachingDay
                ? $"扎花需 {order.PatternMinutes} 分钟，还要留时间交帘。"
                : $"今天剩余时间不足 {order.PatternMinutes} 分钟。";
    }

    void ReturnToStitching()
    {
        inspecting = false;
        ApplyChange("");
    }

    void ApplyChange(string message)
    {
        remark.text = message;
        bool teaching = order != null && order.IsTeachingDay;
        string name = CurtainPatternDesign.Get(draft.Kind).Name;
        title.text = inspecting ? "对样 · " + name : teaching ? "教艾琳 · " + name : name;
        string direction = CurtainPatternDesign.IsReverse(draft.CompletedRows) ? "按 ← 向左穿" : "按 → 向右穿";
        caption.text = teaching && !inspecting && !draft.CanConfirm
            ? draft.CompletedRows == 0 ? "按 → 示范第一道" : $"艾琳在织第 {draft.CompletedRows + 1} 道    ·    {direction}"
            : $"帘面    {draft.CompletedRows} / {CurtainPatternDraft.RowCount} 道已收线" +
            (draft.CanConfirm ? "" : $"    ·    {direction}");
        if (controls != null)
            controls.text = inspecting ? "Enter 确认    退格 返回修补    Esc 退出"
                : draft.CanConfirm ? "Enter 对样    R 重织    退格 选样    Esc 退出"
                : PupilTurn
                ? "← → 扶梭    空格换层    R 再教    Esc 退出"
                : "← → 走梭    空格换层    R 重织    Esc 退出";
        board.Show(draft.Kind, draft, showGuide: !inspecting);
        if (!inspecting)
            board.RefreshShuttle(shuttleUnder);
        for (int i = 0; i < tutorialHints.Length; i++)
            tutorialHints[i].gameObject.SetActive(!inspecting && draft.CompletedRows == 0 && draft.CheckedCrossings(0) <= i);

        instructions.gameObject.SetActive(!inspecting);
        ShowLayer();
        ShowRecipe();
        score.gameObject.SetActive(inspecting);
        if (inspecting)
            score.text = $"穿线 {draft.ThreadingScore}/60    走线 {draft.AlignmentScore}/40\n纹样 {draft.Grade}  ·  {draft.Score}/100";
        undo.interactable = !inspecting && draft.CanRedo;
        Text undoLabel = undo.GetComponentInChildren<Text>();
        if (undoLabel != null)
            undoLabel.text = teaching ? "再教这一道" : "重织一道";
        continueWork.gameObject.SetActive(inspecting);
        actionLabel.text = inspecting ? (order == null ? "完成试玩" : "确认成品") : "对样";
        review.interactable = draft.CanConfirm;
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
                ? "沿行进方向按住方向键扶梭"
                : copied
                    ? "扶梭时松开空格，从上跨"
                    : "扶梭时按住空格，从下穿";
        }
        else if (order != null && order.IsTeachingDay)
            instructions.text = shuttleUnder ? "示范：空格按住，从下穿" : "示范：空格松开，从上跨";
        else
            instructions.text = shuttleUnder ? "空格按住    从下穿" : "空格松开    从上跨";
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
                if (next)
                    crossingRecipe.Append("<color=#356752>");
                crossingRecipe.Append(draft.GoesUnder(row, crossing) ? '下' : '上');
                if (next)
                    crossingRecipe.Append("</color>");
            }
        }
        recipe.text = crossingRecipe.ToString();
    }

    void Build()
    {
        WorkshopStoryUI.ConfigureOverlay(gameObject, 240);
        var back = WorkshopStoryUI.Panel(transform, "纹样台画面", new Rect(0, 0, 1, 1),
            new Color32(41, 34, 28, 255), true);
        var plate = WorkshopStoryUI.Panel(back.transform, "纸本", new Rect(.045f, .07f, .91f, .86f),
            WorkshopStoryUI.Paper).transform;
        BuildCatalog(plate);
        BuildBench(plate);
        // Arrows and Space belong to the shuttle, even after a pointer-selected button.
        foreach (Button b in plate.GetComponentsInChildren<Button>(true))
            b.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    void BuildCatalog(Transform plate)
    {
        Transform page = WorkshopStoryUI.Region(plate, "纹样选样页", new Rect(0, 0, 1, 1));
        catalog = page.gameObject;
        var ink = WorkshopStoryUI.Ink;
        WorkshopStoryUI.Label(page, "选样标题", "选一种帘纹", new Rect(.045f, .805f, .51f, .112f),
            62, ink, TextAnchor.MiddleLeft, true);
        catalogNote = WorkshopStoryUI.Label(page, "订单所需", "", new Rect(.535f, .817f, .421f, .089f),
            29, ink, TextAnchor.MiddleRight);

        for (int i = 0; i < CurtainPatternDesign.Choices.Count; i++)
        {
            CurtainPatternKind kind = CurtainPatternDesign.Choices[i];
            string name = CurtainPatternDesign.Get(kind).Name;
            var swatch = WorkshopStoryUI.Button(page, "选样_" + name, "", new Rect(.045f + i * .184f, .23f, .174f, .51f),
                Card, 26, () => Select(kind));
            choices[i] = swatch;
            focus[i] = swatch.gameObject.AddComponent<Outline>();
            focus[i].effectColor = WorkshopStoryUI.Green;
            focus[i].effectDistance = new Vector2(4, -4);
            var graphic = WorkshopStoryUI.Region(swatch.transform, "帘纹样片", new Rect(.07f, .23f, .86f, .69f))
                .gameObject.AddComponent<CurtainPatternGraphic>();
            graphic.Show(kind, isSample: true, showGuide: false);
            WorkshopStoryUI.Label(swatch.transform, "名称", name, new Rect(.07f, .047f, .86f, .135f),
                35, ink, bold: true);
        }
        WorkshopStoryUI.Label(page, "键盘选样", "← → 选样     Enter 开始     织制中按退格键返回选样",
            new Rect(.045f, .064f, .685f, .082f), 25, ink, TextAnchor.MiddleLeft);
        WorkshopStoryUI.Button(page, "回工坊", "回工坊  Esc", new Rect(.778f, .064f, .177f, .082f),
            WorkshopStoryUI.Wood, 28, Exit);
    }

    void BuildBench(Transform plate)
    {
        Transform page = WorkshopStoryUI.Region(plate, "纹样加工页", new Rect(0, 0, 1, 1));
        bench = page.gameObject;
        var ink = WorkshopStoryUI.Ink;
        mode = WorkshopStoryUI.Label(page, "加工类型", "", new Rect(.045f, .908f, .52f, .06f),
            26, ink, TextAnchor.MiddleLeft);
        title = WorkshopStoryUI.Label(page, "当前纹样", "", new Rect(.045f, .814f, .55f, .095f),
            56, ink, TextAnchor.MiddleLeft, true);
        controls = WorkshopStoryUI.Label(page, "操作提示", "← → 走梭    空格换层    R 重织    Esc 退出",
            new Rect(.53f, .85f, .427f, .075f), 27, ink, TextAnchor.MiddleRight);
        caption = WorkshopStoryUI.Label(page, "帘面进度", "", new Rect(.045f, .752f, .59f, .055f),
            30, ink, TextAnchor.MiddleLeft, true);
        board = WorkshopStoryUI.Region(page, "走梭帘面", new Rect(.045f, .205f, .60f, .54f))
            .gameObject.AddComponent<CurtainPatternGraphic>();
        for (int i = 0; i < tutorialHints.Length; i++)
        {
            Vector2 anchor = CurtainPatternDesign.ClothPosition(0, new Vector2(CurtainPatternDraft.CrossingProgress(i), .035f));
            tutorialHints[i] = WorkshopStoryUI.Label(board.transform, "提线提示", "", new Rect(anchor.x, anchor.y, 0, 0),
                25, ink, bold: true);
            tutorialHints[i].rectTransform.sizeDelta = new Vector2(118f, 28f);
        }
        WorkshopStoryUI.Label(page, "样稿标题", "走线样稿", new Rect(.695f, .752f, .26f, .055f),
            30, ink, TextAnchor.MiddleLeft, true);
        sample = WorkshopStoryUI.Region(page, "样稿", new Rect(.695f, .513f, .26f, .232f))
            .gameObject.AddComponent<CurtainPatternGraphic>();
        recipe = WorkshopStoryUI.Label(page, "穿线顺序", "", new Rect(.695f, .341f, .26f, .16f),
            26, ink, TextAnchor.MiddleLeft, true);
        recipe.lineSpacing = 1.34f;
        instructions = WorkshopStoryUI.Label(page, "织法", "", new Rect(.695f, .254f, .26f, .079f),
            27, WorkshopStoryUI.Green, TextAnchor.MiddleLeft, true);
        score = WorkshopStoryUI.Label(page, "计分", "", new Rect(.695f, .246f, .26f, .097f),
            27, ink, TextAnchor.MiddleLeft, true);
        processingTime = WorkshopStoryUI.Label(page, "加工工时", "", new Rect(.695f, .205f, .26f, .042f),
            24, ink, TextAnchor.MiddleLeft);
        remark = WorkshopStoryUI.Label(page, "针路反馈", "", new Rect(.045f, .137f, .91f, .058f),
            25, ink, TextAnchor.MiddleLeft);

        undo = WorkshopStoryUI.Button(page, "重织一道", "重织一道", new Rect(.045f, .044f, .128f, .078f),
            WorkshopStoryUI.Wood, 28, Redo);
        WorkshopStoryUI.Button(page, "返回选样", "返回选样", new Rect(.187f, .044f, .159f, .078f),
            WorkshopStoryUI.Wood, 28, ShowCatalog);
        continueWork = WorkshopStoryUI.Button(page, "返回修补", "返回修补", new Rect(.36f, .044f, .159f, .078f),
            WorkshopStoryUI.Wood, 28, ReturnToStitching);
        review = WorkshopStoryUI.Button(page, "预览纹样", "对样", new Rect(.583f, .044f, .175f, .078f),
            WorkshopStoryUI.Green, 31, ReviewOrConfirm);
        actionLabel = review.GetComponentInChildren<Text>();
        WorkshopStoryUI.Button(page, "回工坊", "回工坊", new Rect(.778f, .044f, .177f, .078f),
            WorkshopStoryUI.Wood, 28, Exit);
    }
}
