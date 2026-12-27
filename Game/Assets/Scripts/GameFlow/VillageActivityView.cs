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
    GameObject proof;
    RectTransform pullGauges;
    RectTransform balanceTrack;
    RectTransform balanceMarker;
    RectTransform coverageFill;
    Text pullCue;
    RectTransform secondProof;
    Text[] firstCorners;
    Text[] secondCorners;
    Text firstProofCaption;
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
        Button("离开", "离开   Esc", new Rect(.78f,.055f,.165f,.131f), close);
        secondary = Button("清空词组", "清空", new Rect(.36f,.055f,.205f,.131f), NoAction);
        secondaryLabel = secondary.GetComponentInChildren<Text>();
        undo = Button("撤回词组", "撤回", new Rect(.33f,.055f,.143f,.131f), NoAction);
        undo.gameObject.SetActive(false);
        primary = Button("确认动作", "", new Rect(.055f,.055f,.25f,.131f), NoAction, true);
        primaryLabel = primary.GetComponentInChildren<Text>();
        Root.SetActive(false);
    }

    Button Button(string name, string caption, Rect rect, UnityAction action, bool accent = false)
    {
        var button = WorkshopStoryUI.Button(card, name, caption, rect, Color.clear, 25, action);
        DialogueInk.Style(button, accent);
        return button;
    }

    internal void SetContent(string heading, string description)
    {
        Layout(card, DialogueBounds);
        optionCount = 0;
        title.text = !string.IsNullOrEmpty(speaker) && !heading.Contains(speaker)
            ? speaker + "  ·  " + heading : heading;
        if (toolDescription != null) toolDescription.gameObject.SetActive(false);
        if (proof != null)
            proof.SetActive(false);
        if (pullGauges != null)
            pullGauges.gameObject.SetActive(false);
        SetBody(description);
        for (int i = 0; i < options.Length; i++)
        {
            options[i].gameObject.SetActive(false);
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

    internal void ShowTrialProof(bool turned, bool followsCurtain)
    {
        EnsureProof();
        firstProofCaption.text = "转帘前";
        secondProof.gameObject.SetActive(turned);
        PaintProof(firstCorners, 0);
        if (turned)
            PaintProof(secondCorners, followsCurtain ? 3 : 0);
    }

    internal void ShowLessonProof(bool successful, string caption = "艾琳的试纸")
    {
        EnsureProof();
        firstProofCaption.text = caption;
        secondProof.gameObject.SetActive(false);
        PaintProof(firstCorners, successful ? -1 : 0);
    }

    internal void ShowPull(float balance, float coverage, string cue)
    {
        Layout(card, new Rect(.095f,.04f,.81f,.423f));
        Layout(bodyViewport, ShortBody);
        if (pullGauges == null)
        {
            pullGauges = WorkshopStoryUI.Region(card, "试捞操作", new Rect(.08f, .19f, .84f, .331f));
            var wood = WorkshopStoryUI.Wood;
            var ink = WorkshopStoryUI.Paper;
            WorkshopStoryUI.Label(pullGauges, "平衡", "帘面平衡", new Rect(0f, .71f, .25f, .20f), 24, ink);
            balanceTrack = WorkshopStoryUI.Panel(pullGauges, "平衡槽", new Rect(.28f, .73f, .70f, .16f), wood).rectTransform;
            WorkshopStoryUI.Panel(balanceTrack, "平稳区", new Rect(.39f, 0f, .22f, 1f), WorkshopStoryUI.Green);
            balanceMarker = WorkshopStoryUI.Panel(balanceTrack, "帘面指针", new Rect(0f, .10f, .035f, .80f),
                WorkshopStoryUI.Paper).rectTransform;
            WorkshopStoryUI.Label(pullGauges, "纸浆", "纸浆覆盖", new Rect(0f, .44f, .25f, .20f), 24, ink);
            var coverageTrack = WorkshopStoryUI.Panel(pullGauges, "纸浆槽", new Rect(.28f, .46f, .70f, .16f), wood).transform;
            coverageFill = WorkshopStoryUI.Panel(coverageTrack, "进度", new Rect(0f, 0f, 0f, 1f),
                WorkshopStoryUI.Green).rectTransform;
            pullCue = WorkshopStoryUI.Label(pullGauges, "试捞状态", "", new Rect(0f, .01f, 1f, .31f),
                28, ink, bold: true);
        }
        pullGauges.gameObject.SetActive(true);
        float marker = (balance + 1f) * .4825f;
        balanceMarker.anchorMin = new Vector2(marker, .10f);
        balanceMarker.anchorMax = new Vector2(marker + .035f, .90f);
        coverageFill.anchorMax = new Vector2(coverage, 1f);
        pullCue.text = cue;
    }

    internal float? ReadPullPointer(Vector2 position)
    {
        if (balanceTrack == null || !RectTransformUtility.RectangleContainsScreenPoint(balanceTrack, position) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(balanceTrack, position, null, out var local))
            return null;
        Rect rect = balanceTrack.rect;
        return Mathf.Lerp(-1f, 1f, Mathf.InverseLerp(rect.xMin, rect.xMax, local.x));
    }

    void EnsureProof()
    {
        if (proof == null)
        {
            proof = WorkshopStoryUI.Region(Root.transform, "试纸对照", new Rect(.196f, .51f, .608f, .37f)).gameObject;
            BuildProofSheet(0f, "转帘前", out firstCorners, out firstProofCaption);
            secondProof = BuildProofSheet(.53f, "转帘后", out secondCorners, out _);
        }
        proof.SetActive(true);
    }

    RectTransform BuildProofSheet(float x, string caption, out Text[] corners, out Text header)
    {
        var panel = WorkshopStoryUI.Panel(proof.transform, caption,
            new Rect(x, 0f, .47f, 1f), WorkshopStoryUI.Wood).rectTransform;
        header = WorkshopStoryUI.Label(panel, "方向", caption, new Rect(.04f, .70f, .92f, .26f),
            23, WorkshopStoryUI.Paper);
        var paper = WorkshopStoryUI.Region(panel, "纸面", new Rect(.12f, .08f, .76f, .60f));
        corners = new Text[4];
        for (int i = 0; i < corners.Length; i++)
        {
            var cell = WorkshopStoryUI.Panel(paper, "纸角",
                new Rect((i % 2) * .51f, i < 2 ? .51f : 0f, .49f, .49f), WorkshopStoryUI.Paper);
            corners[i] = WorkshopStoryUI.Label(cell.transform, "厚薄", "", new Rect(0f, 0f, 1f, 1f),
                20, WorkshopStoryUI.Ink);
        }
        return panel;
    }

    static void PaintProof(Text[] corners, int thinCorner)
    {
        for (int i = 0; i < corners.Length; i++)
        {
            bool thin = i == thinCorner;
            corners[i].text = thin ? "偏薄" : "";
            corners[i].transform.parent.GetComponent<Image>().color =
                thin ? new Color32(255, 253, 236, 255) : WorkshopStoryUI.Paper;
        }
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
