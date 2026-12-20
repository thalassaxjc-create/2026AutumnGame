using UnityEngine;
using UnityEngine.UI;
using Row = WeavingTablePreview.Row;

/// <summary>One reusable canvas for the overhead loom, its live indicators and the order receipt.</summary>
internal sealed class WeavingMinigameView
{
    static readonly Color Gold = new Color32(242, 199, 126, 255);
    static readonly Color Silk = new Color32(255, 244, 214, 255);
    static readonly Color Muted = new Color32(195, 176, 147, 255);
    static readonly Color Jade = new Color32(162, 221, 194, 255);
    static readonly Color Miss = new Color32(255, 154, 123, 255);
    readonly WeavingTablePreview table;
    readonly WeavingTableGraphic loom;
    readonly Text points, chain, count, feedback, dayLabel, mode, upgrade, actions;
    readonly Text grade, accuracy, resultStats, judgements, cost, confirm;
    readonly RectTransform bar;
    readonly GameObject intro, summary;
    float feedbackTime;

    internal WeavingMinigameView(WeavingTablePreview table, out Text hint)
    {
        this.table = table;
        var transform = table.transform;
        var backdrop = transform.Find("LoomBackdrop");
        if (backdrop) backdrop.gameObject.SetActive(false);
        var canvas = table.GetComponent<Canvas>() ?? table.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 248;
        var scaler = table.GetComponent<CanvasScaler>() ?? table.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }
        var paper = Rect(transform, "墨底", 0, 0, 0, 0);
        paper.anchorMin = Vector2.zero;
        paper.anchorMax = Vector2.one;
        paper.gameObject.AddComponent<WeavingAtmosphereGraphic>();
        var stage = Rect(transform, "编帘桌", 0, 0, 1920, 1080);
        loom = stage.gameObject.AddComponent<WeavingTableGraphic>();
        loom.Table = table;
        var panel = Rect(stage, "织造记录", 0, 0, 1920, 1080);
        Text Label(string title, string value, float x, float y, int size, Color color, float width = 370, bool bold = false)
        {
            var t = Rect(panel, title, x, y, width, size * 1.65f).gameObject.AddComponent<Text>();
            InteractionPromptUI.EnsureChineseFont(t);
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.fontSize = size;
            t.text = value;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }
        void Rule(float x, float y, float width)
        {
            var image = Rect(panel, "金线", x, y, width, 1.5f).gameObject.AddComponent<Image>();
            image.color = new Color32(191, 149, 85, 150);
            image.raycastTarget = false;
        }
        const float left = WeavingTableGraphic.RollX, right = 775;
        Label("工序", "抄 纸 竹 帘", left, 452, 22, Gold);
        Label("标题", "编 帘", left, 374, 78, Silk, 350, true);
        Rule(left, 307, 206);
        dayLabel = Label("天数", "", left, 263, 29, Muted);
        mode = Label("本轮", "", left, 209, 25, Gold, 246);
        Label("得分", "得  分", right, 452, 23, Gold);
        points = Label("分数", "", right, 376, 65, Silk, 368, true);
        Rule(right, 307, 252);
        Label("连击", "连  击", right, 253, 23, Muted);
        chain = Label("连击数", "", right, 197, 50, Gold);
        feedback = Label("落梭", "", 0, 0, 60, Gold, 460, true);
        var judgementOutline = feedback.gameObject.AddComponent<Outline>();
        judgementOutline.effectColor = new Color32(35, 19, 11, 250);
        judgementOutline.effectDistance = new Vector2(3, -3);
        Label("进度", "已 编 道 数", left, -255, 22, Muted);
        count = Label("道数", "", left, -312, 39, Silk);
        Rule(left, -365, 206);
        bar = Rect(panel, "已编", left-103, -365, 206, 4);
        bar.pivot = new Vector2(0, .5f);
        bar.gameObject.AddComponent<Image>().color = Gold;
        Label("退出", "Esc   退出", -814, -466, 22, Muted, 220);
        actions = Label("重试", "R   重编", 814, -466, 22, Muted, 220);
        hint = Label("浮字", "", 0, 0, 32, Silk, 660, true);
        var outline = hint.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(22, 12, 5, 235);
        outline.effectDistance = new Vector2(2, -2);
        hint.enabled = false;
        panel = Rect(stage, "起梭说明", 0, -379, 708, 182);
        intro = panel.gameObject;
        intro.AddComponent<WeavingSurfaceGraphic>().Configure(
            new Color32(24, 15, 11, 241), new Color32(51, 33, 19, 247), Gold, 18f);
        Label("时机", "木梭入环时按键", 0, 62, 20, Gold, 620);
        Label("按键", "左梭  F      右梭  J      线结  F + J", 0, 30, 22, Silk, 660, true);
        Rule(-254, -32, 112);
        Rule(254, -32, 112);
        Label("起梭", "按空格开始", 0, -32, 53, Gold, 390, true);
        upgrade = Label("木梭", "", 0, -85, 21, Muted, 630);
        panel = Rect(stage, "收帘", 0, 12, 690, 574);
        summary = panel.gameObject;
        summary.AddComponent<WeavingSurfaceGraphic>().Configure(
            new Color32(24,18,15,252), new Color32(50,37,26,254), Gold, 23f);
        Label("完成", "收  帘", 0, 222, 34, Gold);
        grade = Label("评级", "", 0, 129, 96, Silk, 510, true);
        accuracy = Label("准确率", "", 0, 37, 35, Gold, 600, true);
        resultStats = Label("统计", "", 0, -22, 27, Silk, 620);
        judgements = Label("判定", "", 0, -73, 23, Muted, 656);
        Rule(0, -117, 532);
        cost = Label("用料", "", 0, -156, 24, Silk, 626);
        confirm = Label("结果操作", "", 0, -222, 24, Gold, 652, true);
        summary.SetActive(false);
    }

    internal void Reset()
    {
        summary.SetActive(false);
        feedback.enabled = false;
        actions.enabled = true;
        loom.SetVerticesDirty();
    }

    internal void Prepare(int day, bool sprint, bool lesson, bool automatic)
    {
        dayLabel.text = day >= 1 && day <= 5 ? "第 " + "一二三四五"[day - 1] + " 天" : $"第 {day} 天";
        mode.text = lesson ? "给艾琳示范" : sprint ? "短挑战" : "整曲编帘";
        upgrade.text = automatic ? $"自动木梭 · {WeavingMinigameController.SPlusAccuracy * 100f:0}% 零漏织可获 S+" : "";
        var card = (RectTransform)intro.transform;
        card.sizeDelta = new Vector2(708, automatic ? 228 : 182);
        card.anchoredPosition = new Vector2(0, automatic ? -356 : -379);
        intro.SetActive(true);
    }

    internal void HideIntro() => intro.SetActive(false);

    internal void Play(bool pupil)
    {
        HideIntro();
        actions.enabled = !pupil;
        if (pupil) mode.text = "艾琳自己编";
    }

    internal void End()
    {
        HideIntro();
        feedback.enabled = false;
    }

    internal void ShowResult(WeavingMinigameController.WeavingResult result, bool order)
    {
        grade.text = WorkshopOrder.GradeText((WorkshopOrder.QualityGrade)result.grade);
        accuracy.text = $"合拍率  {result.accuracy * 100f:0.#}%";
        resultStats.text = $"最高连击  {result.maxCombo}      得分  {result.score}";
        judgements.text = $"精准 {result.perfectCount}    稳 {result.greatCount}    擦边 {result.goodCount}    漏织 {result.missCount}";
        cost.text = order ? $"确认后消耗 {result.consumedThreads} 根竹丝  ·  用时 {result.gameMinutes} 分钟" : "试玩不消耗竹丝和时间";
        confirm.text = order ? "空格 / Enter   确认收帘       R   重编" : "空格 / Enter   返回       R   重编";
        actions.enabled = false;
        summary.SetActive(true);
    }

    internal void ClearFeedback() => feedback.enabled = false;

    internal void Feedback(Row row, bool pulled, float clock)
    {
        feedbackTime = clock;
        int value = row.points;
        feedback.text = value < 0 ? (pulled ? "松早了" : "脱线") :
            pulled ? "收线" : row.finale ? "金结收帘" : row.returning ? "回梭" :
            row.sustain ? "换梭" : value == 100 ? "严丝合缝" : "合拍";
        feedback.color = value == 100 ? Gold : value > 0 ? Jade : Miss;
        feedback.canvasRenderer.SetAlpha(1f);
        feedback.rectTransform.localScale = Vector3.one * 1.17f;
        feedback.enabled = true;
    }

    internal void UpdateScore(int score, int combo, int woven, int total)
    {
        points.text = score.ToString("D5");
        chain.text = combo.ToString();
        count.text = $"{woven}  /  {total}";
        bar.localScale = new Vector3(woven / (float)total, 1f, 1f);
    }

    internal void Refresh()
    {
        loom.SetVerticesDirty();
        float elapsed = table.Clock - feedbackTime;
        if (feedback.enabled)
        {
            feedback.enabled = elapsed < .48f;
            feedback.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.17f, 1f, Mathf.Clamp01(elapsed / .12f));
            feedback.canvasRenderer.SetAlpha(Mathf.Clamp01((.48f - elapsed) / .16f));
        }
    }
}
