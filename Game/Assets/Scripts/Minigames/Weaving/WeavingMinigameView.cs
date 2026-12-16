using UnityEngine;
using UnityEngine.UI;

/// <summary>Presentation for the loom, rhythm track and weaving report.</summary>
internal sealed class WeavingMinigameView
{
    static readonly Vector2 ReferenceSize = new Vector2(1920f, 1080f);
    static readonly Color Ivory = new Color32(247, 234, 211, 255);
    static readonly Color Linen = new Color32(221, 210, 190, 255);
    static readonly Color Muted = new Color32(181, 165, 139, 255);
    static readonly Color Gold = new Color32(231, 190, 117, 255);
    static readonly Color Jade = new Color32(185, 217, 192, 255);
    static readonly Color Ink = new Color32(30, 24, 18, 255);
    static readonly Color Trim = new Color32(143, 112, 72, 170);
    static readonly Color PanelTop = new Color32(35, 29, 23, 255);
    static readonly Color PanelBottom = new Color32(19, 17, 15, 255);

    readonly RectTransform noteLayer;
    readonly RectTransform progressFill;
    readonly GameObject introPanel;
    readonly GameObject countdownPanel;
    readonly GameObject resultPanel;
    readonly Text dayLabel;
    readonly Text progressValue;
    readonly Text scoreValue;
    readonly Text comboValue;
    readonly Text accuracyValue;
    readonly Text knotHint;
    readonly Text shuttleHint;
    readonly Text introTitle;
    readonly Text introBody;
    readonly Text countdown;
    readonly Text feedback;
    readonly Text resultGrade;
    readonly Text resultAccuracy;
    readonly Text resultCombo;
    readonly Text resultJudgements;
    readonly Text resultCost;

    internal WeavingLoomGraphic Loom { get; }
    internal WeavingArcGraphic Arc { get; }

    internal WeavingMinigameView(GameObject canvasObject, float hitY, float leftLaneX, float rightLaneX)
    {
        Canvas canvas = canvasObject.GetComponent<Canvas>() ?? canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>() ?? canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform canvasRect = (RectTransform)canvasObject.transform;
        Transform previousBackdrop = canvasRect.Find("LoomBackdrop");
        if (previousBackdrop != null)
            previousBackdrop.gameObject.SetActive(false);
        Transform previousLayout = canvasRect.Find("WeavingRuntimeUI");
        if (previousLayout != null)
        {
            previousLayout.gameObject.SetActive(false);
            Object.Destroy(previousLayout.gameObject);
        }

        RectTransform root = Rect(canvasRect, "WeavingRuntimeUI", Vector2.zero, Vector2.zero);
        Stretch(root);
        RectTransform background = Rect(root, "InkPaper", Vector2.zero, Vector2.zero);
        Stretch(background);
        background.gameObject.AddComponent<WeavingAtmosphereGraphic>();
        RectTransform layout = Rect(root, "Composition", Vector2.zero, ReferenceSize);

        Label(layout, "Craft", "抄纸竹帘", 23, Muted, -676f, 479f, 308f, 35f, TextAnchor.MiddleLeft);
        Label(layout, "Title", "编帘", 84, Ivory, -648f, 419f, 364f, 103f, TextAnchor.MiddleLeft, true);
        dayLabel = Label(layout, "Day", "", 24, Linen, -115f, 389f, 586f, 40f, TextAnchor.MiddleRight);
        Rule(layout, "CraftRule", -326f, 353f, 1008f);

        RectTransform loomRect = Rect(layout, "ProceduralLoom", new Vector2(-326f, 41f), new Vector2(1050f, 588f));
        Loom = loomRect.gameObject.AddComponent<WeavingLoomGraphic>();
        RectTransform arcRect = Rect(layout, "ThreadArc", new Vector2(-324f, 79f), new Vector2(510f, 267f));
        arcRect.localEulerAngles = new Vector3(0f, 0f, -90f);
        Arc = arcRect.gameObject.AddComponent<WeavingArcGraphic>();

        Label(layout, "ProgressLabel", "竹丝进度", 24, Muted, -695f, -294f, 272f, 37f, TextAnchor.MiddleLeft);
        progressValue = Label(layout, "Progress", "", 39, Ivory, -14f, -294f, 404f, 54f, TextAnchor.MiddleRight, true);
        RectTransform progressTrack = Flat(layout, "ProgressBar", -326f, -334f, 1008f, 5f, new Color32(71, 57, 40, 255)).rectTransform;
        progressFill = Flat(progressTrack, "Fill", 0f, 0f, 1f, 5f, Gold).rectTransform;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.pivot = new Vector2(0f, .5f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
        for (int i = 1; i < 10; i++)
            Flat(progressTrack, "Measure", (i / 10f - .5f) * 1008f, -10f, 1f, 5f, Trim);
        shuttleHint = Label(layout, "ShuttleUpgrade", "", 23, Muted, -326f, -375f, 1008f, 38f, TextAnchor.MiddleLeft);

        RectTransform hud = Panel(layout, "Hud", 500f, 447f, 554f, 101f, PanelBottom, PanelTop, Trim, 12f).rectTransform;
        scoreValue = HudMetric(hud, "Score", "分数", -184f);
        comboValue = HudMetric(hud, "Combo", "连击", 0f);
        accuracyValue = HudMetric(hud, "Accuracy", "准确率", 184f);
        Flat(hud, "ScoreDivider", -92f, 0f, 1f, 53f, Trim);
        Flat(hud, "AccuracyDivider", 92f, 0f, 1f, 53f, Trim);

        RectTransform playfield = Panel(layout, "RhythmArea", 500f, -43f, 554f, 828f,
            new Color32(16, 16, 14, 255), new Color32(33, 28, 22, 255), Trim, 16f).rectTransform;
        Flat(playfield, "LeftLane", leftLaneX, 17f, 214f, 648f, new Color32(188, 145, 75, 19));
        Flat(playfield, "RightLane", rightLaneX, 17f, 214f, 648f, new Color32(128, 179, 153, 17));
        Flat(playfield, "Divider", 0f, 17f, 1f, 650f, new Color32(177, 153, 108, 76));
        for (int i = 0; i < 7; i++)
        {
            float y = hitY + 70f + i * 75f;
            Flat(playfield, "LeftTick", -244f, y, 11f, 1f, Trim);
            Flat(playfield, "RightTick", 244f, y, 11f, 1f, Trim);
        }
        knotHint = Label(playfield, "KnotHint", "", 23, Linen, 0f, 372f, 495f, 40f, TextAnchor.MiddleCenter);
        Rule(playfield, "TrackRule", 0f, 346f, 489f);

        Flat(playfield, "HitLight", 0f, hitY, 477f, 24f, new Color32(248, 224, 174, 22));
        Flat(playfield, "HitInset", 0f, hitY, 477f, 10f, new Color32(244, 220, 166, 77));
        Flat(playfield, "HitLine", 0f, hitY, 477f, 3.5f, new Color32(255, 251, 239, 255));
        PlaceDiamond(playfield, -239f, hitY, 8f, Ivory);
        PlaceDiamond(playfield, 239f, hitY, 8f, Ivory);
        noteLayer = Rect(playfield, "NoteContainer", Vector2.zero, Vector2.zero);
        Stretch(noteLayer);

        KeyCap(playfield, "FMarker", "F", leftLaneX, -326f, 146f, 61f, Gold);
        KeyCap(playfield, "JMarker", "J", rightLaneX, -326f, 146f, 61f, Jade);
        feedback = Label(playfield, "Feedback", "", 24, Ivory, 0f, -384f, 495f, 35f, TextAnchor.MiddleCenter, true);

        Rule(layout, "FooterRule", -27f, -482f, 1609f);
        Label(layout, "Exit", "Esc  返回工位", 22, Muted, 598f, -512f, 358f, 32f, TextAnchor.MiddleRight);

        RectTransform intro = Panel(playfield, "IntroPanel", 0f, 66f, 448f, 284f, PanelBottom, PanelTop, Trim, 15f).rectTransform;
        introPanel = intro.gameObject;
        introTitle = Label(intro, "Title", "准备开织", 48, Ivory, 0f, 81f, 417f, 69f, TextAnchor.MiddleCenter, true);
        introBody = Label(intro, "Body", "", 25, Linen, 0f, 1f, 405f, 83f, TextAnchor.MiddleCenter);
        Rule(intro, "StartRule", 0f, -51f, 392f);
        KeyCap(intro, "Space", "Space", -78f, -94f, 111f, 43f, Gold);
        Label(intro, "Start", "开始编帘", 26, Ivory, 66f, -94f, 142f, 40f, TextAnchor.MiddleLeft, true);

        RectTransform count = Panel(playfield, "Countdown", 0f, 62f, 294f, 180f, PanelBottom, PanelTop, Trim, 26f).rectTransform;
        countdownPanel = count.gameObject;
        countdown = Label(count, "Value", "", 96, Ivory, 0f, 0f, 268f, 143f, TextAnchor.MiddleCenter, true);

        RectTransform result = Panel(playfield, "ResultPanel", 0f, 0f, 522f, 789f, PanelBottom, PanelTop, Trim, 15f).rectTransform;
        resultPanel = result.gameObject;
        Label(result, "Title", "编帘完成", 46, Ivory, 0f, 317f, 474f, 67f, TextAnchor.MiddleCenter, true);
        Label(result, "GradeLabel", "评级", 22, Muted, 0f, 240f, 340f, 37f, TextAnchor.MiddleCenter);
        resultGrade = Label(result, "Grade", "", 135, Gold, 0f, 144f, 385f, 179f, TextAnchor.MiddleCenter, true);
        PlaceDiamond(result, -112f, 142f, 7f, Gold);
        PlaceDiamond(result, 112f, 142f, 7f, Gold);
        Rule(result, "GradeRule", 0f, 44f, 427f);
        resultAccuracy = HudMetric(result, "ResultAccuracy", "准确率", -116f, -33f);
        resultCombo = HudMetric(result, "ResultCombo", "最高连击", 116f, -33f);
        Flat(result, "MetricDivider", 0f, -33f, 1f, 62f, Trim);
        resultJudgements = Label(result, "Judgements", "", 23, Linen, 0f, -131f, 476f, 48f, TextAnchor.MiddleCenter);
        resultCost = Label(result, "Cost", "", 22, Muted, 0f, -186f, 476f, 53f, TextAnchor.MiddleCenter);
        Rule(result, "ActionsRule", 0f, -239f, 427f);
        KeyCap(result, "Enter", "Enter", -162f, -296f, 93f, 46f, Gold);
        Label(result, "Confirm", "返回工位", 24, Ivory, -54f, -296f, 110f, 41f, TextAnchor.MiddleLeft, true);
        KeyCap(result, "Retry", "R", 78f, -296f, 51f, 46f, Muted);
        Label(result, "RetryLabel", "重织", 24, Linen, 158f, -296f, 89f, 41f, TextAnchor.MiddleLeft);
        countdownPanel.SetActive(false);
        resultPanel.SetActive(false);
    }

    internal void Prepare(int knotEvery, bool automaticShuttle, bool lesson, float upgradedAccuracy)
    {
        Loom.ShowAutomaticShuttles(automaticShuttle);
        knotHint.text = $"每 {knotEvery} 根 · 同按 F + J 打结";
        shuttleHint.text = automaticShuttle ? $"自动木梭已装备 · 准确率 {upgradedAccuracy:P0} 且零漏织可获 S+" : "";
        introTitle.text = lesson ? "给艾琳示范" : "准备开织";
        introBody.text = "竹丝落到白线时，按对应的键。";
        introPanel.SetActive(true);
        countdownPanel.SetActive(false);
        resultPanel.SetActive(false);
        feedback.text = "";
    }

    static readonly string[][] PhraseHints =
    {
        new[] { "看准白线，单按 F 或 J", "同手连按，每拍松开", "左右交替，宽结双按", "留意相邻的两个宽结", "单双键交替，收金结" },
        new[] { "左右换手，宽结双按", "按住一侧，另一手点按", "点完松开，再合手打结", "左右轮换按住的手", "长按换手，连续打结" },
        new[] { "快速换手，宽结双按", "回梭时换回前一只手", "按住、点按、松手回梭", "回梭后留意连续双键", "换手回梭，双键收尾" }
    };

    internal void DescribeRound(int day, bool challenge, bool staged)
    {
        introTitle.text = challenge ? "短挑战 · 收梭" : "准备开织";
        introBody.text = "落到白线时按 F / J，宽结双按。\n" + (day switch {
            2 => "按住一侧，另一手点完再松。",
            3 when staged => "长按换手，回梭时折返。",
            3 => "回梭要折返，最后双键收金结。",
            _ => "留意连续宽结，每拍都要松手。"
        });
        if (staged) DescribePhrase(day, challenge ? 3 : 0, challenge);
        else knotHint.text = "起梭 · 回梭交替，双键打结";
    }

    internal void DescribePhrase(int day, int stage, bool challenge)
    {
        string part = challenge ? (stage == 3 ? "短挑战" : "冲刺") : $"{stage + 1} / 5";
        knotHint.text = part + " · " + PhraseHints[day - 1][stage];
    }

    internal void SetDay(int day) => dayLabel.text = $"第 {Mathf.Max(1, day)} 天";

    internal void ShowCountdown()
    {
        introPanel.SetActive(false);
        resultPanel.SetActive(false);
        countdownPanel.SetActive(true);
        countdown.text = "3";
        feedback.text = "";
    }

    internal void SetCountdown(string value) => countdown.text = value;
    internal void HideCountdown() => countdownPanel.SetActive(false);

    internal void ShowFeedback(string message, Color color)
    {
        feedback.text = message;
        feedback.color = color;
    }

    internal void FadeFeedback(float alpha)
    {
        Color color = feedback.color;
        color.a = alpha;
        feedback.color = color;
        if (alpha <= 0f)
            feedback.text = "";
    }

    internal void UpdateHud(int judged, int required, int score, int combo)
    {
        progressValue.text = $"{judged} / {required}";
        scoreValue.text = score.ToString("000000");
        comboValue.text = combo.ToString();
        float accuracy = judged > 0 ? score / (judged * 100f) : 1f;
        accuracyValue.text = (accuracy * 100f).ToString("0") + "%";
        progressFill.anchorMax = new Vector2(judged / (float)Mathf.Max(1, required), 1f);
    }

    internal void ShowResult(WeavingMinigameController.WeavingResult result, string gradeLabel)
    {
        feedback.text = "";
        resultGrade.text = gradeLabel;
        resultAccuracy.text = (result.accuracy * 100f).ToString("0.0") + "%";
        resultCombo.text = result.maxCombo.ToString();
        resultJudgements.text =
            $"精准 {result.perfectCount}   稳 {result.greatCount}   擦边 {result.goodCount}   漏织 {result.missCount}";
        resultCost.text = $"消耗竹丝 {result.consumedThreads} 根 · 工时 {result.gameMinutes} 分钟";
        resultPanel.SetActive(true);
    }

    internal (RectTransform rect, WeavingSurfaceGraphic surface, CanvasGroup group) AddNote(
        int index, Vector2 position, bool isKnot, bool isLeft, string cue = null)
    {
        Vector2 size = isKnot ? new Vector2(426f, 49f) : new Vector2(182f, 42f);
        Color high = isKnot ? Ivory : isLeft ? new Color32(249, 219, 159, 255) : new Color32(200, 224, 198, 255);
        Color low = isKnot ? Gold : isLeft ? new Color32(202, 151, 75, 255) : new Color32(135, 175, 145, 255);
        WeavingSurfaceGraphic surface = Panel(noteLayer, "Thread_" + (index + 1), position.x, position.y,
            size.x, size.y, low, high, Ivory, isKnot ? 13f : 9f, true);
        RectTransform rect = surface.rectTransform;
        Label(rect, "Key", cue ?? (isKnot ? "F + J  打结" : isLeft ? "F" : "J"), isKnot ? 26 : 30,
            Ink, 0f, 0f, size.x - 20f, size.y, TextAnchor.MiddleCenter, true);
        if (isKnot)
        {
            PlaceDiamond(rect, -173f, 0f, 8f, Ink);
            PlaceDiamond(rect, 173f, 0f, 8f, Ink);
        }
        CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
        group.alpha = .70f;
        group.blocksRaycasts = false;
        return (rect, surface, group);
    }

    internal void ShowArmedKnot(WeavingSurfaceGraphic surface)
    {
        surface.Configure(new Color32(230, 198, 136, 255), new Color32(255, 252, 232, 255), Color.white, 13f, true);
        surface.rectTransform.localScale = Vector3.one * 1.05f;
    }

    static Text HudMetric(RectTransform parent, string name, string caption, float x, float y = 0f)
    {
        Label(parent, name + "Label", caption, 20, Muted, x, y + 21f, 180f, 31f, TextAnchor.MiddleCenter);
        return Label(parent, name, "", 39, Ivory, x, y - 17f, 180f, 51f, TextAnchor.MiddleCenter, true);
    }

    static void KeyCap(RectTransform parent, string name, string key, float x, float y, float width, float height, Color accent)
    {
        Color rim = Color.Lerp(Trim, accent, .48f);
        Color face = Color.Lerp(PanelTop, accent, .11f);
        RectTransform cap = Panel(parent, name, x, y, width, height, PanelBottom, face, rim, 9f).rectTransform;
        Flat(cap, "Inlay", 0f, height * .5f - 2.5f, width * .38f, 1.5f, rim);
        Label(cap, "Label", key, height >= 60f ? 40 : 25, accent, 0f, 0f, width - 9f, height,
            TextAnchor.MiddleCenter, true);
    }

    static void Rule(RectTransform parent, string name, float x, float y, float width)
    {
        Flat(parent, name, x, y, width, 1f, Trim);
        Flat(parent, name + "Highlight", x - width * .37f, y, width * .26f, 1.7f, Gold);
    }

    static void PlaceDiamond(RectTransform parent, float x, float y, float size, Color color)
    {
        Image diamond = Flat(parent, "Inlay", x, y, size, size, color);
        diamond.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
    }

    static WeavingSurfaceGraphic Panel(RectTransform parent, string name, float x, float y, float width, float height,
        Color bottom, Color top, Color edge, float corner, bool bamboo = false)
    {
        RectTransform rect = Rect(parent, name, new Vector2(x, y), new Vector2(width, height));
        WeavingSurfaceGraphic graphic = rect.gameObject.AddComponent<WeavingSurfaceGraphic>();
        graphic.Configure(bottom, top, edge, corner, bamboo);
        return graphic;
    }

    static Image Flat(RectTransform parent, string name, float x, float y, float width, float height, Color color)
    {
        Image image = Rect(parent, name, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    static Text Label(RectTransform parent, string name, string text, int size, Color color,
        float x, float y, float width, float height, TextAnchor alignment, bool bold = false)
    {
        Text label = Rect(parent, name, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Text>();
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        InteractionPromptUI.EnsureChineseFont(label);
        // The shared bold font is already a bold face.
        label.fontStyle = FontStyle.Normal;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }

    static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var child = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
