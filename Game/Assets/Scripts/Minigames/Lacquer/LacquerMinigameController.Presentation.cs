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
    Text countdownText;
    Text introInstructions;
    Text scanDirectionText;
    Text tapGuide;
    Text strokeGuide;
    Text resultGrade;
    Text resultAccuracy;
    Text resultCombo;
    Text resultJudgements;
    Text resultCost;
    GameObject introPanel;
    GameObject countdownPanel;
    GameObject resultPanel;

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

        playArea = CreateRect(layout, "LacquerPlayArea", new Vector2(-194f, -15f), new Vector2(1240f, 650f));
        curtainGraphic = playArea.gameObject.AddComponent<LacquerCurtainGraphic>();
        scanGlow = Flat(playArea, "ScanGlow", 0f, BottomBound, 1160f, 26f, new Color32(143, 93, 52, 48)).rectTransform;
        scanLine = CreateRect(playArea, "ScanLine", new Vector2(0f, BottomBound), new Vector2(1160f, 8f));
        Flat(scanLine, "InkEdge", 0f, 0f, 1160f, 7f, new Color32(103, 62, 36, 228));
        Flat(scanLine, "Core", 0f, 0f, 1160f, 2.5f, new Color32(255, 247, 219, 255));
        DiamondInlay(scanLine, -580f, 0f, 8f, Ink);
        DiamondInlay(scanLine, 580f, 0f, 8f, Ink);
        noteLayer = CreateRect(playArea, "LacquerMarks", Vector2.zero, Vector2.zero);
        Stretch(noteLayer);

        RectTransform guide = PaperCard(layout, "GuidePanel", 649f, -20f, 351f, 706f);
        Label(guide, "GuideTitle", "漆色与手法", 35, Ink, 0f, 293f, 296f, 56f, TextAnchor.MiddleCenter, true);
        Rule(guide, "PaletteRule", 0f, 250f, 287f);
        RectTransform pots = CreateRect(guide, "PaletteTools", new Vector2(0f, 181f), new Vector2(293f, 94f));
        pots.gameObject.AddComponent<LacquerToolsGraphic>().SetPaintColors(RedLacquer, GreenLacquer);
        Color deepRed = new Color32(130, 46, 36, 255);
        Color deepGreen = new Color32(45, 90, 62, 255);
        Label(guide, "RedLabel", "朱漆", 28, deepRed, -83f, 112f, 120f, 37f, TextAnchor.MiddleCenter, true);
        Label(guide, "GreenLabel", "青漆", 28, deepGreen, 83f, 112f, 120f, 37f, TextAnchor.MiddleCenter, true);
        Label(guide, "LeftButton", "鼠标左键", 22, MutedInk, -83f, 77f, 148f, 28f, TextAnchor.MiddleCenter);
        Label(guide, "RightButton", "鼠标右键", 22, MutedInk, 83f, 77f, 148f, 28f, TextAnchor.MiddleCenter);
        Rule(guide, "InstructionRule", 0f, 44f, 287f);
        Label(guide, "Tap", "漆点", 28, Ink, 0f, 3f, 282f, 38f, TextAnchor.MiddleLeft, true);
        tapGuide = Label(guide, "TapGuide", "游标扫到时点按", 22, MutedInk, 0f, -32f, 282f, 33f, TextAnchor.MiddleLeft);
        Label(guide, "Stroke", "漆条", 28, Ink, 0f, -88f, 282f, 38f, TextAnchor.MiddleLeft, true);
        strokeGuide = Label(guide, "StrokeGuide", "从亮圈按住，跟着亮点拖\n到终点后按住等尾拍", 22, MutedInk,
            0f, -142f, 282f, 66f, TextAnchor.MiddleLeft);
        Rule(guide, "DirectionRule", 0f, -195f, 287f);
        scanDirectionText = Label(guide, "Direction", "", 25, Ink, 0f, -232f, 282f, 46f, TextAnchor.MiddleCenter, true);
        RectTransform feedbackPlate = Surface(guide, "FeedbackPlate", 0f, -292f, 291f, 57f,
            new Color32(63, 43, 32, 255), new Color32(91, 66, 46, 255), Brass, 10f);
        feedbackGroup = feedbackPlate.gameObject.AddComponent<CanvasGroup>();
        feedbackGroup.alpha = 0f;
        feedbackGroup.blocksRaycasts = false;
        feedbackText = Label(feedbackPlate, "Feedback", "", 24, Ivory, 0f, 0f, 267f, 41f, TextAnchor.MiddleCenter, true);

        Label(layout, "Coverage", "刷漆进度", 24, MutedInk, -695f, -411f, 278f, 40f, TextAnchor.MiddleLeft);
        progressText = Label(layout, "Progress", "", 39, Ink, 257f, -408f, 388f, 53f, TextAnchor.MiddleRight, true);
        RectTransform rail = Flat(layout, "ProgressBar", -194f, -449f, 1288f, 6f, new Color32(182, 149, 111, 255)).rectTransform;
        progressFill = Flat(rail, "Fill", 0f, 0f, 0f, 6f, Stamp).rectTransform;
        progressFill.anchorMin = Vector2.zero;
        progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.pivot = new Vector2(0f, .5f);
        progressFill.offsetMin = Vector2.zero;
        progressFill.offsetMax = Vector2.zero;
        for (int i = 1; i < 10; i++)
            Flat(rail, "Measure", (i / 10f - .5f) * 1288f, -9f, 1f, 5f, PaperRule);
        Label(layout, "Exit", "Esc  返回工位", 22, Ink, 659f, -451f, 326f, 43f, TextAnchor.MiddleRight, true);

        RectTransform intro = PaperCard(playArea, "IntroPanel", 0f, 13f, 682f, 405f);
        introPanel = intro.gameObject;
        Label(intro, "Title", "准备上漆", 53, Ink, 0f, 127f, 610f, 75f, TextAnchor.MiddleCenter, true);
        Rule(intro, "InstructionRule", 0f, 74f, 544f);
        introInstructions = Label(intro, "Body", "", 25, MutedInk, 0f, 7f, 583f, 120f, TextAnchor.MiddleCenter);
        RectTransform begin = Surface(intro, "Start", 0f, -116f, 282f, 61f,
            new Color32(65, 44, 31, 255), new Color32(106, 71, 45, 255), Brass, 10f);
        Label(begin, "Label", "开始刷漆", 29, Ivory, 0f, 0f, 242f, 52f, TextAnchor.MiddleCenter, true);
        Label(intro, "StartKeys", "空格或单击", 21, MutedInk, 0f, -168f, 300f, 35f, TextAnchor.MiddleCenter);

        RectTransform count = PaperCard(playArea, "Countdown", 0f, 12f, 302f, 173f);
        countdownPanel = count.gameObject;
        countdownText = Label(count, "Value", "", 91, Ink, 0f, 0f, 282f, 144f, TextAnchor.MiddleCenter, true);
        countdownPanel.SetActive(false);

        RectTransform result = PaperCard(playArea, "ResultPanel", 0f, 9f, 748f, 565f);
        resultPanel = result.gameObject;
        Label(result, "Title", "刷漆完成", 53, Ink, 0f, 204f, 657f, 76f, TextAnchor.MiddleCenter, true);
        Rule(result, "ResultRule", 0f, 151f, 630f);
        RectTransform seal = Surface(result, "GradeSeal", -226f, 23f, 151f, 175f,
            new Color32(222, 195, 166, 255), new Color32(242, 221, 194, 255), Stamp, 10f);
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
        dayLabel.text = $"第 {Mathf.Max(1, day)} 天";
        tapGuide.text = "游标扫到时点按";
        strokeGuide.text = "从亮圈按住，跟着亮点拖\n到终点后按住等尾拍";
        string feature = day switch
        {
            1 when shortRound => "快速换色，点按和长刷交替。",
            1 => "先点朱漆，再换色，第三段加长刷。",
            2 when !shortRound => "先练补白，第三段起重刷湿漆扣 15 分。",
            2 => "瞄准两段湿漆中间，重刷扣 15 分。",
            3 => "沿弧线折返，补白时别碰湿漆。",
            _ => "循弧走刷，末段留意折角。"
        };
        introInstructions.text = (shortRound ? "短挑战 · " : "") + "游标扫到时，红左绿右。\n漆条按住起刷圈，跟亮点拖到尾拍。\n" + feature;
    }

    void DescribeBrushStage(int stage)
    {
        string part = shortRound ? (stage == 3 ? "短挑战" : "冲刺") : $"{stage + 1} / 5";
        string tap = trackIndex switch
        {
            0 when stage == 0 => "只点朱漆",
            1 when stage == 1 => "瞄准空白",
            1 when stage >= 2 => "避开湿漆",
            2 when stage == 4 || shortRound => "换色补白",
            _ when stage == 4 => "快速换色",
            _ => "红左绿右"
        };
        tapGuide.text = part + " · " + tap;
        strokeGuide.text = trackIndex == 2 && stage >= 1
            ? stage < 3 ? "沿弧线跟住亮点\n到终点等尾拍" : "看清起刷圈和折角\n换向后跟住亮点"
            : trackIndex == 0 && stage < 2 ? "先练点按与换色\n第三段开始拖刷" :
                "从亮圈按住，跟着亮点拖\n到终点后按住等尾拍";
    }

    void ShowResultDetails(LacquerResult result)
    {
        ClearFeedback();
        resultGrade.text = result.grade.ToString();
        resultAccuracy.text = (result.accuracy * 100f).ToString("0.0") + "%";
        resultCombo.text = result.maxCombo.ToString();
        resultJudgements.text =
            $"细润 {result.perfectCount}   匀顺 {result.greatCount}   擦边 {result.goodCount}   漏漆 {result.missCount}";
        resultCost.text = $"用时 {result.gameMinutes} 游戏分钟";
        resultPanel.SetActive(true);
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
