using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Shared screen for market conversations and short village activities.</summary>
internal sealed class VillageActivityView
{
    const int OptionCount = 8;
    static readonly Rect DialogueBounds = new(.095f, .04f, .81f, .302f);
    static readonly Rect LongBody = new(.055f,.245f,.89f,.485f);
    static readonly Rect ShortBody = new(.055f,.54f,.89f,.215f);
    int optionCount;
    readonly string speaker;
    readonly Text title;
    readonly Text body;
    readonly RectTransform bodyViewport;
    readonly ScrollRect bodyScroll;
    readonly Button[] options = new Button[OptionCount];
    readonly Text[] optionLabels = new Text[OptionCount];
    readonly RectTransform card;
    RectTransform receipt;
    Text receiptTitle, receiptNote, receiptGain, receiptLabel;
    HandbookInk receiptArt;
    Button receiptExit;
    GameObject proof;
    RectTransform firstProof, secondProof;
    TransmittedPaper firstSheet, secondSheet;
    CurtainPatternGraphic lessonFabric;
    Text firstProofCaption, secondProofCaption;
    Text toolDescription;
    readonly WorkshopToolGraphic[] toolPreviews = new WorkshopToolGraphic[OptionCount];
    readonly Button primary;
    readonly Text primaryLabel;
    readonly Button secondary;
    readonly Text secondaryLabel;
    readonly Button undo;
    readonly Text draft;
    readonly Button headerAction;
    readonly Text headerActionLabel;
    readonly VillageChoiceFocus focus;
    CurtainPatternGraphic[] collectorSamples;

    internal GameObject Root { get; }

    internal VillageActivityView(Transform parent, UnityAction close) : this(parent, close, false) { }

    internal VillageActivityView(Transform parent, UnityAction close, bool alignSideDialogueBackground)
    {
        Root = new GameObject("村里活动", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Root.transform.SetParent(parent, false);
        var canvas = Root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = Root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        WorkshopStoryUI.EnsureEventSystem(Root.transform);
        var dim = WorkshopStoryUI.Panel(Root.transform, "遮罩", new Rect(0, 0, 1, 1),
            new Color32(10, 17, 15, 60), true);
        card = WorkshopStoryUI.Region(dim.transform, "告示与交易", DialogueBounds);
        DialogueInk.Back(card, "支线深色背景");
        speaker = parent.GetComponent<NpcCharacter>()?.DisplayName;
        title = WorkshopStoryUI.Label(card, "标题", "", new Rect(.055f,.777f,.66f,.16f),
            35, DialogueInk.Gold, TextAnchor.MiddleLeft, true);
        headerAction = Button("茶摊消息", "", new Rect(.73f,.789f,.213f,.13f), NoAction);
        headerActionLabel = headerAction.GetComponentInChildren<Text>();

        var area = WorkshopStoryUI.Panel(card, "支线正文滚动区域", LongBody, Color.clear, true);
        area.canvasRenderer.cullTransparentMesh = false;
        bodyViewport = area.rectTransform;
        area.gameObject.AddComponent<RectMask2D>();
        body = WorkshopStoryUI.Label(bodyViewport, "说明", "", new Rect(0,1,1,0), 27, DialogueInk.Ivory, TextAnchor.UpperLeft);
        body.rectTransform.pivot = new Vector2(0,1);
        body.lineSpacing = 1.08f;
        body.resizeTextForBestFit = false;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        bodyScroll = area.gameObject.AddComponent<ScrollRect>();
        bodyScroll.viewport = bodyViewport;
        bodyScroll.content = body.rectTransform;
        bodyScroll.horizontal = false;
        bodyScroll.scrollSensitivity = 32;
        bodyScroll.movementType = ScrollRect.MovementType.Clamped;
        draft = WorkshopStoryUI.Label(card, "告示草稿", "", new Rect(.055f,.54f,.89f,.104f),
            30, DialogueInk.Gold, TextAnchor.MiddleCenter, true);
        draft.gameObject.SetActive(false);
        for (int i = 0; i < options.Length; i++)
        {
            options[i] = Button("选项", "", new Rect(), NoAction);
            optionLabels[i] = options[i].GetComponentInChildren<Text>();
        }
        Button("离开", "离开", new Rect(.78f,.055f,.165f,.131f), close);
        secondary = Button("清空词组", "清空", new Rect(.36f,.055f,.205f,.131f), NoAction);
        secondaryLabel = secondary.GetComponentInChildren<Text>();
        undo = Button("撤回词组", "撤回", new Rect(.33f,.055f,.143f,.131f), NoAction);
        undo.gameObject.SetActive(false);
        primary = Button("确认动作", "", new Rect(.055f,.055f,.25f,.131f), NoAction, true);
        primaryLabel = primary.GetComponentInChildren<Text>();
        var controls = new Button[options.Length + 4];
        options.CopyTo(controls, 0);
        controls[options.Length] = primary;
        controls[options.Length + 1] = secondary;
        controls[options.Length + 2] = undo;
        controls[options.Length + 3] = headerAction;
        focus = Root.AddComponent<VillageChoiceFocus>();
        focus.Bind(card, controls);
        Root.SetActive(false);
    }

    Button Button(string name, string caption, Rect rect, UnityAction action, bool accent = false)
    {
        var button = WorkshopStoryUI.Button(card, name, caption, rect, Color.clear, 25, action);
        DialogueInk.Style(button, accent);
        return button;
    }

    internal void ShowReceipt(string heading, string description, string reward, WorkshopOrder.Honor emblem,
        string caption, UnityAction done, bool below = false)
    {
        focus.ResetChoice();
        card.gameObject.SetActive(false);
        if (proof) proof.SetActive(false);
        var area = below ? new Rect(.16f,.055f,.68f,.405f) : new Rect(.18f,.27f,.64f,.46f);
        if (!receipt)
        {
            receipt = CraftDeskGraphic.Note(Root.transform, "乡里回执", area);
            receiptArt = HandbookInk.Add(receipt, "印绘", new Rect(.058f,.29f,.157f,.42f), HandbookInk.Motif.Honor);
            var square = receiptArt.gameObject.AddComponent<AspectRatioFitter>();
            square.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
            square.aspectRatio = 1;
            receiptTitle = WorkshopStoryUI.Label(receipt,"题签","",new Rect(.26f,.707f,.64f,.19f),
                42,WorkshopStoryUI.Ink,TextAnchor.MiddleLeft,true);
            WorkshopStoryUI.Panel(receipt,"细线",new Rect(.26f,.684f,.665f,.003f),new Color32(154,108,50,115));
            receiptNote = WorkshopStoryUI.Label(receipt,"记事","",new Rect(.26f,.32f,.69f,.337f),
                26,WorkshopStoryUI.Ink,TextAnchor.MiddleLeft);
            receiptGain = WorkshopStoryUI.Label(receipt,"收支","",new Rect(.26f,.113f,.35f,.162f),
                32,new Color32(153,62,34,255),TextAnchor.MiddleLeft,true);
            receiptExit = CraftDeskGraphic.Action(receipt,"收好","",new Rect(.627f,.10f,.30f,.18f),NoAction,true);
            receiptLabel = receiptExit.GetComponentInChildren<Text>(true);
        }
        Layout(receipt, area);
        receiptTitle.text = heading;
        receiptNote.text = description;
        receiptGain.text = reward;
        receiptArt.Fill((int)emblem);
        Bind(receiptExit, receiptLabel, caption, done, true);
        receipt.SetAsLastSibling();
        receipt.gameObject.SetActive(true);
    }

    internal void SetContent(string heading, string description)
    {
        if (receipt) receipt.gameObject.SetActive(false);
        card.gameObject.SetActive(true);
        focus.ResetChoice();
        Layout(card, DialogueBounds);
        optionCount = 0;
        title.text = !string.IsNullOrEmpty(speaker) && !heading.Contains(speaker)
            ? speaker + "  ·  " + heading : heading;
        if (toolDescription != null) toolDescription.gameObject.SetActive(false);
        if (proof != null)
            proof.SetActive(false);
        SetBody(description);
        for (int i = 0; i < options.Length; i++)
        {
            options[i].gameObject.SetActive(false);
            if (collectorSamples!=null && i<collectorSamples.Length && collectorSamples[i])
            {
                collectorSamples[i].gameObject.SetActive(false);
                Layout(optionLabels[i].rectTransform, new Rect(.04f, .03f, .92f, .94f));
            }
            if (toolPreviews[i] == null)
                continue;
            toolPreviews[i].gameObject.SetActive(false);
            Layout(optionLabels[i].rectTransform, new Rect(.04f, .03f, .92f, .94f));
        }
        headerAction.gameObject.SetActive(false);
        primary.gameObject.SetActive(false);
        secondary.gameObject.SetActive(false);
        undo.gameObject.SetActive(false);
        draft.gameObject.SetActive(false);
        Layout(bodyViewport, LongBody);
        Layout((RectTransform)secondary.transform, new Rect(.36f,.055f,.205f,.131f));
    }

    internal void ShowSwatches(WorkshopOrder order, System.Action<int> select, int picked=-1)
    {
        bool reveal = picked>=0;
        collectorSamples ??= new CurtainPatternGraphic[3];
        for (int i=0; i<3; i++)
        {
            int slot=i;
            var kind=order.Swatch(slot);
            bool answer = kind==CurtainPatternKind.Ribbed;
            string caption = !reveal ? new[]{"甲","乙","丙"}[i] :
                (answer?"货签  ·  ":picked==i?"你选的  ·  ":"") + CurtainPatternDesign.Get(kind).Name;
            SetOption(i,caption,()=>select(slot),!reveal);
            if (!collectorSamples[i])
            {
                var paper = WorkshopStoryUI.Region(options[i].transform,"透光样帘",new Rect(.05f,.25f,.90f,.68f));
                paper.gameObject.AddComponent<CanvasRenderer>();
                var cloth=collectorSamples[i]=paper.gameObject.AddComponent<CurtainPatternGraphic>();
                cloth.AlbumView=true;
                cloth.raycastTarget=false;
            }
            var graphic=collectorSamples[i];
            graphic.gameObject.SetActive(true);
            graphic.Show(kind,isSample:true,showGuide:false);
            optionLabels[i].color = reveal && answer ? DialogueInk.Gold : DialogueInk.Ivory;
            Layout(optionLabels[i].rectTransform,new Rect(.03f,.025f,.94f,.21f));
        }
        Layout(card,new Rect(.105f,.055f,.79f,.574f));
        Layout(bodyViewport,new Rect(.055f,.65f,.89f,.13f));
        for (int i=0;i<3;i++)
            Layout((RectTransform)options[i].transform,new Rect(.055f+i*.301f,.218f,.286f,.398f));
    }

    internal void ShowTrialProof(bool turned, bool followsCurtain)
    {
        EnsureProof();
        firstProofCaption.text = "第一张 · 左上角亮";
        Layout(firstProof, new Rect(turned ? 0 : .265f,0,.47f,1));
        secondProof.gameObject.SetActive(turned);
        firstSheet.gameObject.SetActive(true);
        if (lessonFabric) lessonFabric.gameObject.SetActive(false);
        firstSheet.Lay(0,!turned);
        if (turned) secondSheet.Lay(followsCurtain ? 3 : 0,true,rotated:true,caption:secondProofCaption);
    }

    internal void ShowLessonProof(bool successful, string caption = "艾琳的试纸")
    {
        EnsureProof();
        Layout(firstProof,new Rect(.265f,0,.47f,1));
        firstProofCaption.text = caption;
        secondProof.gameObject.SetActive(false);
        bool sample = caption=="扎花帘";
        firstSheet.gameObject.SetActive(!sample);
        if (sample)
        {
            if (!lessonFabric)
            {
                var area=WorkshopStoryUI.Region(firstProof,"扎花样帘",new Rect(.095f,.092f,.81f,.654f));
                lessonFabric=area.gameObject.AddComponent<CurtainPatternGraphic>();
                lessonFabric.raycastTarget=false;
                lessonFabric.AlbumView=true;
            }
            lessonFabric.gameObject.SetActive(true);
            lessonFabric.Show(CurtainPatternKind.TiedFlower,isSample:true,showGuide:false);
        }
        else
        {
            if (lessonFabric) lessonFabric.gameObject.SetActive(false);
            firstSheet.Lay(successful ? -1 : 0,true);
        }
    }

    void EnsureProof()
    {
        if (proof == null)
        {
            proof = WorkshopStoryUI.Region(Root.transform, "试纸对照", new Rect(.161f, .473f, .678f, .451f)).gameObject;
            firstProof=BuildProofSheet(0f, "转帘前", out firstSheet, out firstProofCaption);
            secondProof=BuildProofSheet(.53f, "第二张 · 帘转半圈", out secondSheet, out secondProofCaption);
        }
        proof.SetActive(true);
    }

    RectTransform BuildProofSheet(float x, string caption, out TransmittedPaper sheet, out Text header)
    {
        var panel = WorkshopStoryUI.Region(proof.transform, caption,new Rect(x, 0f, .47f, 1f));
        DialogueInk.Back(panel,"透光纸案");
        header = WorkshopStoryUI.Label(panel, "方向", caption, new Rect(.04f,.786f,.92f,.166f),
            28, DialogueInk.Gold, bold:true);
        var paper = WorkshopStoryUI.Region(panel, "纸面", new Rect(.095f,.092f,.81f,.654f));
        sheet=paper.gameObject.AddComponent<TransmittedPaper>();
        sheet.raycastTarget=false;
        return panel;
    }

    internal void SetBody(string description)
    {
        string prefix = speaker + "：";
        body.text = description != null && description.StartsWith(prefix, System.StringComparison.Ordinal)
            ? description.Substring(prefix.Length) : description;
        body.fontSize = body.text.Length > 96 ? 24 : 27;
        if (bodyScroll != null)
        {
            bodyScroll.StopMovement();
            body.rectTransform.anchoredPosition = Vector2.zero;
        }
    }

    internal void SetExpandedBody() => Layout(bodyViewport, LongBody);

    internal void SetOption(int index, string caption, UnityAction action, bool enabled = true)
    {
        Bind(options[index], optionLabels[index], caption, action, enabled);
        if (optionCount > index) return;
        optionCount = index + 1;
        // Keep spoken text above the control rows even for an eight-word notice.
        int columns = optionCount > 6 ? 4 : optionCount >= 5 ? 3 : 2;
        int rows = (optionCount + columns - 1) / columns;
        float height = rows == 1 ? .358f : .421f;
        Layout(card, new Rect(.095f,.04f,.81f,height));
        Layout(bodyViewport, rows == 1 ? new Rect(.055f,.421f,.89f,.322f) : ShortBody);
        for (int i = 0; i < optionCount; i++)
        {
            float pitch = .904f / columns;
            float y = .222f + (rows - 1 - i / columns) * .158f;
            Layout((RectTransform)options[i].transform, new Rect(.055f + (i % columns)*pitch, y, pitch-.014f, .135f));
        }
    }

    internal void SetPrimary(string caption, UnityAction action, bool enabled = true) =>
        Bind(primary, primaryLabel, caption, action, enabled);

    internal void SetHeaderAction(string caption, UnityAction action, bool enabled = true)
    {
        Bind(headerAction, headerActionLabel, caption, action, enabled);
    }

    internal void ShowTool(int index, bool shuttle, string description, bool comb = false)
    {
        if (toolDescription == null)
        {
            toolDescription = WorkshopStoryUI.Label(card, "工具说明", "", new Rect(.055f,.542f,.89f,.097f),
                23, new Color32(255, 219, 153, 255), TextAnchor.MiddleLeft);
            toolDescription.raycastTarget = false;
            toolDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        }
        toolDescription.gameObject.SetActive(true);
        toolDescription.text = ToolHoverHint.Prompt;
        Layout(bodyViewport, new Rect(.055f,.637f,.89f,.123f));
        Layout((RectTransform)options[0].transform, new Rect(.055f,.207f,.89f,.117f));
        Layout((RectTransform)options[index].transform, new Rect(.055f+(index-1)*.302f,.357f,.284f,.155f));
        if (toolPreviews[index] == null)
        {
            var swatch = WorkshopStoryUI.Region(options[index].transform, "工具样图", new Rect(.052f, .10f, .22f, .80f));
            toolPreviews[index] = swatch.gameObject.AddComponent<WorkshopToolGraphic>();
            toolPreviews[index].Show(shuttle, comb);
            options[index].gameObject.AddComponent<ToolHoverHint>().Bind(toolDescription, description);
            optionLabels[index].resizeTextForBestFit = true;
        }
        toolPreviews[index].gameObject.SetActive(true);
        Layout(optionLabels[index].rectTransform, new Rect(.286f, .03f, .69f, .94f));
    }

    internal void SetClear(UnityAction action, bool enabled, string caption = "清空") =>
        Bind(secondary, secondaryLabel, caption, action, enabled);

    internal void SetTeaDraft(string sentence, UnityAction withdraw, bool canWithdraw)
    {
        Layout(card, new Rect(.095f,.04f,.81f,.429f));
        Layout(bodyViewport, new Rect(.055f,.65f,.89f,.119f));
        Layout((RectTransform)secondary.transform, new Rect(.49f,.055f,.143f,.131f));
        draft.text = sentence;
        draft.gameObject.SetActive(true);
        if (withdraw != null) Bind(undo, null, "撤回", withdraw, canWithdraw);
        else undo.gameObject.SetActive(false);
    }

    static void Layout(RectTransform rect, Rect anchors)
    {
        rect.anchorMin = anchors.min;
        rect.anchorMax = anchors.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void Bind(Button button, Text label, string caption, UnityAction action, bool enabled)
    {
        if (label != null)
            label.text = caption;
        button.gameObject.name = caption;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
        UIClickAudio.Bind(button);
        button.interactable = enabled;
        button.gameObject.SetActive(true);
    }

    static void NoAction() { }
}
