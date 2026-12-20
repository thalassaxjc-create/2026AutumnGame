using UnityEngine;
using UnityEngine.UI;

public sealed partial class LacquerMinigameController
{
    static readonly Vector2 ReferenceSize = new Vector2(1920f, 1080f);
    static readonly Color Ink = new Color32(61, 43, 31, 255);
    static readonly Color MutedInk = new Color32(100, 75, 55, 255);
    static readonly Color Brass = new Color32(157, 119, 78, 255);
    static readonly Color PaperRule = new Color32(155, 122, 86, 156);
    static readonly Color Ivory = new Color32(251, 240, 216, 255);
    static readonly Color PaperAtTop = new Color32(249, 237, 212, 255);
    static readonly Color PaperAtBottom = new Color32(226, 207, 175, 255);
    static readonly Color Stamp = new Color32(130, 62, 42, 255);

    RectTransform progressFill;
    Text dayLabel;
    Text progressText;
    Text scoreText;
    Text comboText;
    Text accuracyText;
    Text feedbackText;
    CanvasGroup feedbackGroup;
    Text countdownText, guideText;
    Text resultGrade;
    Text resultAccuracy;
    Text resultCombo;
    Text resultJudgements;
    Text resultCost;
    GameObject introPanel;
    GameObject countdownPanel;
    GameObject resultPanel;
    CanvasGroup resultOpacity, sealOpacity;
    RectTransform gradeSeal;
    float revealTime;
    bool stamped;

    void BuildUi()
    {
        Canvas canvas = canvasRoot.GetComponent<Canvas>();
        if (canvas == null)
            canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;

        CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        if (canvasRoot.GetComponent<GraphicRaycaster>() == null)
            canvasRoot.AddComponent<GraphicRaycaster>();

        RectTransform canvasRect = canvasRoot.GetComponent<RectTransform>();
        Transform previousBackdrop = canvasRect.Find("LacquerBackdrop");
        if (previousBackdrop != null)
            previousBackdrop.gameObject.SetActive(false);
        Transform previousLayout = canvasRect.Find("LacquerRuntimeUI");
        if (previousLayout != null)
        {
            previousLayout.gameObject.SetActive(false);
            Destroy(previousLayout.gameObject);
        }

        RectTransform root = CreateRect(canvasRect, "LacquerRuntimeUI", Vector2.zero, Vector2.zero);
        Stretch(root);
        RectTransform paper = CreateRect(root, "LayeredPaper", Vector2.zero, Vector2.zero);
        Stretch(paper);
        paper.gameObject.AddComponent<LacquerPaperGraphic>();
        RectTransform layout = CreateRect(root, "Composition", Vector2.zero, ReferenceSize);

        Label(layout, "Craft", "抄纸竹帘", 23, MutedInk, -676f, 478f, 315f, 38f, TextAnchor.MiddleLeft);
        Label(layout, "Title", "刷大漆", 84, Ink, -620f, 418f, 427f, 103f, TextAnchor.MiddleLeft, true);
        dayLabel = Label(layout, "Day", "", 26, MutedInk, -103f, 396f, 364f, 46f, TextAnchor.MiddleRight, true);

        RectTransform header = CreateRect(layout, "ScoreCard", new Vector2(506f, 427f), new Vector2(636f, 96f));
        scoreText = Metric(header, "Score", "分数", -210f, 0f);
        comboText = Metric(header, "Combo", "连击", 0f, 0f);
        accuracyText = Metric(header, "Accuracy", "准确率", 210f, 0f);
        Flat(header, "ScoreDivider", -105f, 1f, 1f, 67f, PaperRule);
        Flat(header, "AccuracyDivider", 105f, 1f, 1f, 67f, PaperRule);
        Rule(layout, "HeaderRule", -6f, 363f, 1654f);

        playArea = CreateRect(layout, "LacquerPlayArea", new Vector2(0f, -12f), new Vector2(1240f, 650f));
        curtainGraphic = playArea.gameObject.AddComponent<LacquerCurtainGraphic>();
        var fresh = CreateRect(playArea, "WetLacquer", Vector2.zero, Vector2.zero);
        Stretch(fresh);
        brush = fresh.gameObject.AddComponent<LacquerBrushGraphic>();
        scanGlow = Flat(playArea, "ScanGlow", 0f, BottomBound, 1160f, 26f, new Color32(143, 93, 52, 48)).rectTransform;
        scanLine = CreateRect(playArea, "ScanLine", new Vector2(0f, BottomBound), new Vector2(1160f, 8f));
        Flat(scanLine, "InkEdge", 0f, 0f, 1160f, 7f, new Color32(103, 62, 36, 228));
        Flat(scanLine, "Core", 0f, 0f, 1160f, 2.5f, new Color32(255, 247, 219, 255));
        DiamondInlay(scanLine, -580f, 0f, 8f, Ink);
        DiamondInlay(scanLine, 580f, 0f, 8f, Ink);
        noteLayer = CreateRect(playArea, "LacquerMarks", Vector2.zero, Vector2.zero);
        Stretch(noteLayer);
        guideText = Label(playArea, "LiveGuide", "", 56, Ivory, 0, 0, 520, 96, TextAnchor.MiddleCenter, true);
        var outline = guideText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(40, 20, 8, 255);
        outline.effectDistance = new Vector2(3, -3);
        guideText.enabled = false;

        // The paint pots stay with the title. Leave the full width of the bench to the rhythm.
        var pots = CreateRect(layout, "PaletteTools", new Vector2(-415, 426), new Vector2(293, 94));
        pots.localScale = Vector3.one * .72f;
        pots.gameObject.AddComponent<LacquerToolsGraphic>().SetPaintColors(RedLacquer, GreenLacquer);
        feedbackText = Label(playArea, "Feedback", "", 52, Ivory, 0, 0, 290, 112, TextAnchor.MiddleCenter, true);
        var feedbackOutline = feedbackText.gameObject.AddComponent<Outline>();
        feedbackOutline.effectColor = new Color32(43, 22, 12, 250);
        feedbackOutline.effectDistance = new Vector2(3, -3);
        feedbackGroup = feedbackText.gameObject.AddComponent<CanvasGroup>();
        feedbackGroup.alpha = 0;
        feedbackGroup.blocksRaycasts = false;

        Label(layout, "Coverage", "刷漆进度", 24, MutedInk, -505f, -410f, 278f, 40f, TextAnchor.MiddleLeft);
        progressText = Label(layout, "Progress", "", 39, Ink, 450f, -408f, 388f, 53f, TextAnchor.MiddleRight, true);
        RectTransform rail = Flat(layout, "ProgressBar", 0f, -452f, 1288f, 6f, new Color32(182, 149, 111, 255)).rectTransform;
        progressFill = Flat(rail, "Fill", 0f, 0f, 0f, 6f, Stamp).rectTransform;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.pivot = new Vector2(0f, .5f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
        for (int i = 1; i < 10; i++)
            Flat(rail, "Measure", (i / 10f - .5f) * 1288f, -9f, 1f, 5f, PaperRule);
        RectTransform intro = PaperCard(layout, "IntroPanel", 0f, -294f, 820f, 207f);
        introPanel = intro.gameObject;
        Label(intro, "Red", $"红漆  {RedKey}", 22, new Color32(157, 46, 34, 255), -206, 54, 198, 52, TextAnchor.MiddleCenter, true);
        Label(intro, "Green", $"绿漆  {GreenKey}", 22, new Color32(31, 100, 65, 255), 0, 54, 198, 52, TextAnchor.MiddleCenter, true);
        Label(intro, "Pair", "双色齐按", 22, Ink, 206, 54, 198, 52, TextAnchor.MiddleCenter);
        Label(intro, "Gesture", "白线扫到时，圆点轻按，长条按至末端", 20, Ink,
            0f, 3f, 766f, 44f, TextAnchor.MiddleCenter);
        RectTransform begin = Surface(intro, "Start", 0f, -51f, 390f, 72f,
            new Color32(65, 44, 31, 255), new Color32(106, 71, 45, 255), Brass, 8f);
        Label(begin, "Label", "按空格开始", 52, Ivory, 0f, 0f, 360f, 68f, TextAnchor.MiddleCenter, true);
        Label(intro, "Exit", "Esc  返回工位", 20, MutedInk, 645f, -157f, 320f, 41f, TextAnchor.MiddleRight);

        BuildCalibration(layout, intro);

        RectTransform count = PaperCard(playArea, "Countdown", 0f, 12f, 302f, 173f);
        countdownPanel = count.gameObject;
        countdownText = Label(count, "Value", "", 91, Ink, 0f, 0f, 282f, 144f, TextAnchor.MiddleCenter, true);
        countdownPanel.SetActive(false);

        RectTransform result = PaperCard(playArea, "ResultPanel", 0f, 9f, 748f, 565f);
        resultPanel = result.gameObject;
        resultOpacity = resultPanel.AddComponent<CanvasGroup>();
        Label(result, "Title", "刷漆完成", 53, Ink, 0f, 204f, 657f, 76f, TextAnchor.MiddleCenter, true);
        Rule(result, "ResultRule", 0f, 151f, 630f);
        RectTransform seal = Surface(result, "GradeSeal", -226f, 23f, 151f, 175f,
            new Color32(222, 195, 166, 255), new Color32(242, 221, 194, 255), Stamp, 10f);
        gradeSeal = seal;
        sealOpacity = seal.gameObject.AddComponent<CanvasGroup>();
        Label(seal, "GradeLabel", "评级", 22, Stamp, 0f, 53f, 135f, 33f, TextAnchor.MiddleCenter);
        resultGrade = Label(seal, "Grade", "", 100, Stamp, 0f, -17f, 135f, 118f, TextAnchor.MiddleCenter, true);
        resultAccuracy = Metric(result, "ResultAccuracy", "准确率", -25f, 29f);
        resultCombo = Metric(result, "ResultCombo", "最高连击", 202f, 29f);
        Flat(result, "ResultDivider", 89f, 29f, 1f, 61f, PaperRule);
        resultJudgements = Label(result, "Judgements", "", 24, Ink, 0f, -107f, 658f, 46f, TextAnchor.MiddleCenter);
        resultCost = Label(result, "Cost", "", 22, MutedInk, 0f, -149f, 650f, 39f, TextAnchor.MiddleCenter);
        Rule(result, "ActionRule", 0f, -181f, 630f);
        KeyCap(result, "Enter", "Enter", -220f, -224f, 98f);
        Label(result, "Confirm", "返回工位", 25, Ink, -94f, -224f, 135f, 41f, TextAnchor.MiddleLeft, true);
        KeyCap(result, "Retry", "R", 80f, -224f, 48f);
        Label(result, "RetryLabel", "再刷一次", 25, Ink, 184f, -224f, 132f, 41f, TextAnchor.MiddleLeft, true);
        resultPanel.SetActive(false);
    }

    void PrepareIntro(int day)
    {
        dayLabel.text = $"第 {Mathf.Max(1, day)} 天" + (shortRound ? "   ·   短挑战" : "");
    }

    void ShowResultDetails(LacquerResult result)
    {
        // Allow the final judgement to fade while the finished curtain catches the light.
        resultGrade.text = result.grade.ToString();
        resultAccuracy.text = (result.accuracy * 100f).ToString("0.0") + "%";
        resultCombo.text = result.maxCombo.ToString();
        resultJudgements.text =
            $"细润 {result.perfectCount}   匀顺 {result.greatCount}   擦边 {result.goodCount}   漏漆 {result.missCount}";
        resultCost.text = $"用时 {result.gameMinutes} 游戏分钟";
        resultPanel.SetActive(true);
    }

    void ResetPresentation()
    {
        foley?.Stop();
        calibrating = measuring = false;
        if (calibrationCard != null) calibrationCard.SetActive(false);
        if (brush != null) brush.ResetBrush();
        if (playArea != null) playArea.localRotation = Quaternion.identity;
        if (scanLine != null) scanLine.gameObject.SetActive(true);
        if (scanGlow != null) scanGlow.gameObject.SetActive(true);
    }

    void BeginFinish()
    {
        scanLine.gameObject.SetActive(false);
        scanGlow.gameObject.SetActive(false);
        revealTime = 0f;
        resultOpacity.alpha = sealOpacity.alpha = 0f;
        stamped = false;
        brush.Reveal(0f, missCount == 0, pendingResult.accuracy);
    }

    // Keep the result controls live throughout the short material and seal animation.
    void UpdateFinish()
    {
        if (revealTime >= 1.25f) return;
        revealTime += Time.unscaledDeltaTime;
        float tilt = Mathf.Sin(Mathf.PI * Mathf.Clamp01(revealTime / .8f));
        playArea.localRotation = revealTime < .8f
            ? Quaternion.Euler(-6f * tilt, 4.5f * tilt, -.65f * tilt) : Quaternion.identity;
        brush.Reveal(revealTime, missCount == 0, pendingResult.accuracy);
        resultOpacity.alpha = Mathf.SmoothStep(0f, 1f, (revealTime - .7f) / .16f);
        float fall = Mathf.Clamp01((revealTime - .87f) / .17f);
        sealOpacity.alpha = Mathf.Clamp01(fall * 2.2f);
        float rebound = Mathf.Clamp01((revealTime - 1.04f) / .15f);
        float scale = Mathf.Lerp(1.46f, 1f, fall * fall) - .075f * Mathf.Sin(rebound * Mathf.PI * 2f) * (1f - rebound);
        gradeSeal.localScale = Vector3.one * scale;
        gradeSeal.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, -2f, fall));
        if (!stamped && fall >= 1f)
        {
            stamped = true;
            foley.Stamp();
        }
    }

    static Text Metric(RectTransform parent, string name, string title, float x, float y)
    {
        Label(parent, name + "Label", title, 22, MutedInk, x, y + 24f, 184f, 32f, TextAnchor.MiddleCenter);
        return Label(parent, name, "", 43, Ink, x, y - 16f, 193f, 55f, TextAnchor.MiddleCenter, true);
    }

    static void KeyCap(RectTransform parent, string name, string key, float x, float y, float width)
    {
        RectTransform cap = Surface(parent, name, x, y, width, 43f, PaperAtBottom, Ivory, Brass, 6f);
        Label(cap, "Key", key, 24, Ink, 0f, 0f, width, 40f, TextAnchor.MiddleCenter, true);
    }

    static void Rule(RectTransform parent, string name, float x, float y, float width)
    {
        Flat(parent, name, x, y, width, 1f, PaperRule);
        Flat(parent, name + "Ink", x - width * .41f, y, width * .18f, 1.8f, Brass);
    }

    static void DiamondInlay(RectTransform parent, float x, float y, float size, Color color)
    {
        RectTransform edge = Flat(parent, "Inlay", x, y, size, size, color).rectTransform;
        edge.localEulerAngles = new Vector3(0f, 0f, 45f);
    }

    static RectTransform PaperCard(RectTransform parent, string name, float x, float y, float width, float height)
    {
        RectTransform card = CreateRect(parent, name, new Vector2(x, y), new Vector2(width, height));
        Surface(card, "Shadow", 5f, -8f, width + 3f, height + 1f,
            new Color32(75, 51, 31, 47), new Color32(75, 51, 31, 80), new Color32(75, 51, 31, 31), 12f);
        Surface(card, "Leaf", 0f, 0f, width, height, PaperAtBottom, PaperAtTop, Brass, 10f);
        return card;
    }

    static RectTransform Surface(RectTransform parent, string name, float x, float y, float width, float height,
        Color low, Color high, Color rim, float cut)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(x, y), new Vector2(width, height));
        rect.gameObject.AddComponent<WeavingSurfaceGraphic>().Configure(low, high, rim, cut);
        return rect;
    }

    static Image Flat(RectTransform parent, string name, float x, float y, float width, float height, Color color)
    {
        Image image = CreateRect(parent, name, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    static Text Label(RectTransform parent, string name, string value, int size, Color color,
        float x, float y, float width, float height, TextAnchor anchor, bool bold = false)
    {
        Text text = CreateRect(parent, name, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Text>();
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        InteractionPromptUI.EnsureChineseFont(text);
        text.fontStyle = FontStyle.Normal;
        text.fontSize = size;
        text.alignment = anchor;
        text.color = color;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }

    static RectTransform CreateRect(Transform parent, string name, Vector2 position, Vector2 size)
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
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
