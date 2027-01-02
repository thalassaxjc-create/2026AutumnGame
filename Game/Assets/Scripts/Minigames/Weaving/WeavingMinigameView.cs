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
    readonly Text chain, count, feedback, mode, upgrade, exit;
    readonly Text grade, mending, rates, confirm, tryKeys, helpOption;
    readonly RectTransform bar;
    readonly GameObject intro, summary;
    float feedbackTime, reveal;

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
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            InteractionPromptUI.EnsureChineseFont(t);
            t.fontStyle = FontStyle.Normal;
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
        Label("工序", "宣纸帘", left, 452, 22, Gold);
        Label("标题", "编 帘", left, 374, 78, Silk, 350, true);
        Rule(left, 307, 206);
        mode = Label("本轮", "", left, 249, 25, Gold, 246);
        Label("连击", "连  梭", right, 452, 23, Gold);
        chain = Label("连击数", "", right, 377, 60, Silk, 330, true);
        Rule(right, 307, 206);
        feedback = Label("落梭", "", right, 241, 43, Gold, 321, true);
        var judgementOutline = feedback.gameObject.AddComponent<Outline>();
        judgementOutline.effectColor = new Color32(35, 19, 11, 250);
        judgementOutline.effectDistance = new Vector2(3, -3);
        Label("进度", "已 编 道 数", left, -255, 22, Muted);
        count = Label("道数", "", left, -312, 39, Silk);
        Rule(left, -365, 206);
        bar = Rect(panel, "已编", left-103, -365, 206, 4);
        bar.pivot = new Vector2(0, .5f);
        bar.gameObject.AddComponent<Image>().color = Gold;
        exit = Label("退出", "Esc   退出", -814, -466, 22, Muted, 220);
        hint = Label("浮字", "", 0, 0, 32, Silk, 660, true);
        var outline = hint.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(22, 12, 5, 235);
        outline.effectDistance = new Vector2(2, -2);
        hint.enabled = false;
        panel = Rect(stage, "起梭说明", 0, -379, 708, 182);
        intro = panel.gameObject;
        intro.AddComponent<WeavingSurfaceGraphic>().Configure(
            new Color32(24, 15, 11, 241), new Color32(51, 33, 19, 247), Gold, 18f);
        Label("时机", "木梭入环时按下，遇红条按到收尽", 0, 62, 23, Gold, 646);
        Label("按键", "左梭  F      右梭  J      线结  F + J", 0, 27, 24, Silk, 660, true);
        tryKeys = Label("试一下", "F / J  试手", -241, -32, 22, Silk, 180);
        helpOption = Label("示范开关", "", 247, -32, 22, Gold, 180);
        Label("起梭", "按空格开始", 0, -32, 53, Gold, 390, true);
        upgrade = Label("木梭", "", 0, -85, 21, Muted, 630);
        panel = Rect(stage, "收帘", 0, 12, 746, 512);
        summary = panel.gameObject;
        summary.AddComponent<WeavingSurfaceGraphic>().Configure(
            new Color32(24,18,15,252), new Color32(50,37,26,254), Gold, 23f);
        Label("完成", "收  帘", 0, 191, 34, Gold);
        Rule(-165, 191, 148);
        Rule(165, 191, 148);
        CraftDeskGraphic.Seal(panel,"编",new Rect(.80f,.708f,.087f,.128f));
        grade = Label("评级", "", 0, 87, 122, Silk, 410, true);
        mending = Label("补线", "", 0, -7, 23, Gold, 610);
        Rule(0, -42, 595);
        rates = WorkshopStoryUI.Label(panel,"帘价", "", new Rect(.042f,.20f,.916f,.195f), 23, Silk);
        rates.lineSpacing = 1.22f;
        var tab = Rect(panel,"收起签",0,-188,470,65);
        tab.gameObject.AddComponent<WeavingSurfaceGraphic>().Configure(
            new Color32(39,68,54,255), new Color32(55,95,76,255), Gold, 11f);
        confirm = Label("结果操作", "", 0, -188, 25, Silk, 450, true);
        summary.SetActive(false);
    }

    internal void Reset()
    {
        summary.SetActive(false);
        feedback.enabled = false;
        exit.enabled = true;
        exit.text = "Esc   退出";
        loom.SetVerticesDirty();
    }

    internal void Prepare(int day, bool lesson, bool automatic, bool shortRound)
    {
        mode.text = lesson ? "给艾琳示范" : day switch
        {
            2 => shortRound ? "交手收线" : "换手接线",
            3 => shortRound ? "回梭收结" : "折返梭",
            4 => "收边",
            _ => shortRound ? "双梭收线" : ""
        };
        upgrade.text = lesson ? "先示范三组，再帮艾琳接梭" : day switch
        {
            2 => "换手接稳，拉直上一线",
            3 => "回梭接稳，拉平偏线",
            _ => "金结入环，按住 F + J 补线"
        };
        if (automatic && !lesson) mode.text = "自动木梭";
        var card = (RectTransform)intro.transform;
        card.sizeDelta = new Vector2(708, 228);
        card.anchoredPosition = new Vector2(0, -356);
        intro.SetActive(true);
    }

    internal void OfferHelp(bool active, bool teaching)
    {
        tryKeys.enabled = helpOption.enabled = !teaching;
        helpOption.text = HandTrial.Tip(active);
        helpOption.color = active ? Gold : Silk;
    }

    internal void RefreshTrial() => loom.SetVerticesDirty();

    internal void HideIntro() => intro.SetActive(false);

    internal void SetPaused(bool paused) => exit.enabled = !paused;

    internal void Play(bool pupil, bool ordered)
    {
        HideIntro();
        exit.text = ordered ? "Esc   暂停" : "Esc   退出";
        if (pupil) mode.text = "轮到艾琳了";
    }

    internal void End()
    {
        HideIntro();
        feedback.enabled = false;
    }

    internal void ShowResult(WeavingMinigameController.WeavingResult result, bool order, int repairs)
    {
        grade.text = WorkshopOrder.GradeText((WorkshopOrder.QualityGrade)result.grade);
        mending.text = $"连梭 {result.maxCombo} 次" + (repairs > 0 ? $"    补回 {repairs} 道脱线" : "");
        rates.text = order && WorkshopOrder.Current != null ? WorkshopOrder.Current.PricingHint() : "本次练习不计工钱";
        confirm.text = order ? "帘坯已入包　·　点击继续" : "点击返回";
        exit.enabled = false;
        reveal = 0f;
        grade.canvasRenderer.SetAlpha(0f);
        grade.rectTransform.localScale = Vector3.one * 1.28f;
        summary.SetActive(true);
    }

    internal void UpdateReceipt()
    {
        if (reveal >= 1f) return;
        reveal = HandbookInk.ReduceMotion ? 1f : Mathf.Min(1f, reveal + Time.unscaledDeltaTime / .32f);
        float drop = Mathf.Min(1f, reveal * 2.1f);
        float rebound = Mathf.Clamp01((reveal - .48f) / .52f);
        grade.rectTransform.localScale = Vector3.one *
            (Mathf.Lerp(1.28f, 1f, drop * drop) - .075f * Mathf.Sin(Mathf.PI * rebound));
        grade.canvasRenderer.SetAlpha(Mathf.Clamp01(reveal * 3f));
    }

    internal void ClearFeedback() => feedback.enabled = false;

    internal void Accent(string message, float clock)
    {
        feedbackTime = clock;
        feedback.text = message;
        feedback.color = Gold;
        feedback.canvasRenderer.SetAlpha(1f);
        feedback.enabled = true;
    }

    internal void Feedback(Row row, bool pulled, float clock, string reason)
    {
        feedbackTime = clock;
        int value = row.points;
        feedback.text = value < 0 ? reason ?? (pulled ? "松早了" : "脱线") :
            row.laced ? (row.returning ? "回梭理线" : row.kind == WeavingTablePreview.KeySide.Both ? "压平帘边" : "交手理线") :
            pulled ? "收线" : row.finale ? "金结收帘" : row.returning ? "回梭" :
            row.sustain ? "换梭" : value == 100 ? "严丝合缝" : value == 85 ? "稳当" : "稍偏";
        feedback.color = value == 100 ? Gold : value > 0 ? Jade : Miss;
        feedback.canvasRenderer.SetAlpha(1f);
        feedback.rectTransform.localScale = Vector3.one * 1.17f;
        feedback.enabled = true;
    }

    internal void UpdateScore(int score, int combo, int woven, int total)
    {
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
