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
    Text progressText;
    Text scoreText;
    Text comboText;
    enum Impact { Ordinary, Perfect, Miss }
    const float FeedbackDuration = .52f;

    // Simultaneous strokes need two independent verdicts. Reuse the same pair of labels for the round.
    sealed class StrokeFeedback
    {
        public Text label;
        public CanvasGroup group;
        public Impact impact;
        public Vector2 anchor;
        public float remaining;
    }
    readonly StrokeFeedback[] feedback = new StrokeFeedback[2];
    Text countdownText, guideText;
    Text resultGrade, resultRates;
    bool receiptArmed;
    Text resultCombo, leaveLabel, gesture;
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

        Label(layout, "Craft", "宣纸帘", 23, MutedInk, -676f, 478f, 315f, 38f, TextAnchor.MiddleLeft);
        Label(layout, "Title", "刷大漆", 84, Ink, -620f, 418f, 427f, 103f, TextAnchor.MiddleLeft, true);
        leaveLabel = Label(layout, "Leave", "", 21, MutedInk, 726, -451, 210, 44, TextAnchor.MiddleRight);
        leaveLabel.enabled = false;
        RectTransform header = CreateRect(layout, "ScoreCard", new Vector2(613f, 427f), new Vector2(420f, 96f));
        scoreText = Metric(header, "Score", "落漆", -105f, 0f);
        comboText = Metric(header, "Combo", "连笔", 105f, 0f);
        Flat(header, "ScoreDivider", 0f, 1f, 1f, 67f, PaperRule);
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
        for (int i = 0; i < feedback.Length; ++i)
        {
            Text label = Label(playArea, i == 0 ? "Feedback" : "FeedbackJ", "", 50, Ivory, 0, 0,
                374, 98, TextAnchor.MiddleCenter, true);
            var border = label.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(43, 22, 12, 250);
            border.effectDistance = new Vector2(3, -3);
            var group = label.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = false;
            feedback[i] = new StrokeFeedback { label = label, group = group };
        }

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
        Label(intro, "Red", $"左侧红漆  {RedKey}", 22, new Color32(157, 46, 34, 255), -206, 54, 198, 52, TextAnchor.MiddleCenter, true);
        Label(intro, "Green", $"右侧绿漆  {GreenKey}", 22, new Color32(31, 100, 65, 255), 0, 54, 198, 52, TextAnchor.MiddleCenter, true);
        Label(intro, "Pair", "双色齐按", 22, Ink, 206, 54, 198, 52, TextAnchor.MiddleCenter);
        gesture = Label(intro, "Gesture", "", 22, Ink,
            0f, 3f, 766f, 44f, TextAnchor.MiddleCenter);
        RectTransform begin = Surface(intro, "Start", 0f, -51f, 390f, 72f,
            new Color32(65, 44, 31, 255), new Color32(106, 71, 45, 255), Brass, 8f);
        Label(begin, "Label", "按空格开始", 52, Ivory, 0f, 0f, 360f, 68f, TextAnchor.MiddleCenter, true);
        Label(intro, "Exit", "Esc  返回工位", 20, MutedInk, 645f, -157f, 320f, 41f, TextAnchor.MiddleRight);

        BuildTrial(intro);
        BuildCalibration(layout, intro);

        RectTransform count = PaperCard(playArea, "Countdown", 0f, 12f, 302f, 173f);
        countdownPanel = count.gameObject;
        countdownText = Label(count, "Value", "", 91, Ink, 0f, 0f, 282f, 144f, TextAnchor.MiddleCenter, true);
        countdownPanel.SetActive(false);

        RectTransform result = CraftDeskGraphic.Note(playArea, "ResultPanel", new Rect(.202f,.047f,.596f,.906f));
        resultPanel = result.gameObject;
        resultOpacity = resultPanel.AddComponent<CanvasGroup>();
        Label(result, "Title", "收  笔", 36, Ink, 0f, 215f, 447f, 62f, TextAnchor.MiddleCenter, true);
        Rule(result, "ResultRule", 0f, 175f, 460f);
        RectTransform seal = Surface(result, "GradeSeal", 0f, 58f, 181f, 193f,
            new Color32(222, 195, 166, 255), new Color32(242, 221, 194, 255), Stamp, 10f);
        gradeSeal = seal;
        sealOpacity = seal.gameObject.AddComponent<CanvasGroup>();
        Label(seal, "GradeLabel", "品相", 22, Stamp, 0f, 60f, 135f, 33f, TextAnchor.MiddleCenter);
        resultGrade = Label(seal, "Grade", "", 115, Stamp, 0f, -17f, 171f, 143f, TextAnchor.MiddleCenter, true);
        resultCombo = Label(result, "ResultCombo", "", 23, MutedInk, 0f, -67f, 610f, 39f, TextAnchor.MiddleCenter);
        Rule(result, "ActionRule", 0f, -97f, 572f);
        resultRates = WorkshopStoryUI.Label(result,"帘价", "", new Rect(.033f,.195f,.934f,.129f), 23, Ink);
        resultRates.lineSpacing = 1.22f;
        var tag = Surface(result, "回签", 0f, -218f, 392f, 58f,
            new Color32(36,67,57,255), new Color32(53,89,74,255), Brass, 8f);
        Label(tag, "Confirm", "点击返回工位", 25, Ivory, 0f, 0f, 367f, 47f, TextAnchor.MiddleCenter, true);
        resultPanel.SetActive(false);
        pause = new CraftPause(layout, false);
    }

    void ShowFeedback(MarkSpec spec, Vector2 point, string message, Color color, Impact impact = Impact.Ordinary)
    {
        var state = feedback[(int)spec.color];
        float side = spec.color == PaintColor.Red ? -1 : 1;
        float x = Mathf.Clamp(Mathf.Abs(point.x), 174, 448);
        float y = point.y > 112 ? point.y - 110 : point.y + 90;
        foreach (var next in activeMarks)
        {
            if (next.spec.color != spec.color || next.holding) continue;
            if (Mathf.Abs(next.spec.start.y - y) < 118 && Mathf.Abs(next.spec.start.x - x * side) < 214)
                x = Mathf.Abs(next.spec.start.x) < 315 ? 448 : 174;
            break;
        }
        state.anchor = new Vector2(x * side, y);
        state.impact = impact;
        state.label.text = message;
        state.label.color = color;
        state.group.alpha = 1f;
        state.remaining = FeedbackDuration;
        state.label.rectTransform.anchoredPosition = state.anchor;
        state.label.rectTransform.localScale = HandbookInk.ReduceMotion ? Vector3.one :
            Vector3.one * (impact == Impact.Perfect ? 1.36f : impact == Impact.Miss ? 1.1f : .94f);
    }

    void ClearFeedback()
    {
        foreach (var state in feedback)
        {
            state.remaining = 0f;
            state.group.alpha = 0f;
            state.label.text = "";
        }
    }

    void UpdateFeedbackFade()
    {
        foreach (var state in feedback)
        {
            if (state.remaining <= 0f) continue;
            state.remaining = Mathf.Max(0f, state.remaining - Time.unscaledDeltaTime);
            if (!HandbookInk.ReduceMotion)
            {
                float t = 1f - state.remaining / FeedbackDuration;
                bool miss = state.impact == Impact.Miss;
                bool perfect = state.impact == Impact.Perfect;
                float settle = Mathf.Clamp01((FeedbackDuration - state.remaining) / .115f);
                float kick = 1f - settle;
                float shake = miss ? 10f * kick * Mathf.Sin(4f * Mathf.PI * settle) : 0;
                float rise = miss ? -21f * t * t : (perfect ? 29f : 22f) * (1f - (1f - t) * (1f - t));
                state.label.rectTransform.anchoredPosition = state.anchor + new Vector2(shake, rise);
                float scale = perfect ? 1.08f + .28f * kick * Mathf.Cos(settle * 5f) : 1f + (miss ? .1f : -.06f) * kick;
                state.label.rectTransform.localScale = Vector3.one * scale;
            }
            state.group.alpha = Mathf.SmoothStep(0, 1, state.remaining / .17f);
            if (state.remaining <= 0f) state.label.text = "";
        }
    }

    void ShowResultDetails(LacquerResult result)
    {
        // Allow the final judgement to fade while the finished curtain catches the light.
        resultRates.text = ResultConfirmed != null && WorkshopOrder.Current != null
            ? WorkshopOrder.Current.PricingHint() : "本次练习不计工钱";
        resultGrade.text = result.grade.ToString();
        resultCombo.text = $"最长连笔   {result.maxCombo}" + (mended > 0 ? $"　·　补匀 {mended} 笔" : "");
        leaveLabel.enabled = false;
        resultPanel.SetActive(true);
    }

    void ResetPresentation()
    {
        foley?.Stop();
        if (leaveLabel != null) leaveLabel.enabled = false;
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
        revealTime = HandbookInk.ReduceMotion ? 1.25f : revealTime + Time.unscaledDeltaTime;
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
