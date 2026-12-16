using UnityEngine;
using UnityEngine.UI;

/// <summary>缓存的工作台界面和音效。小片竹青使用固定池，关闭/卸载时释放原生音频。</summary>
public class BambooWorkbenchView : MonoBehaviour
{
    static readonly Color Ink = new Color(0.16f, 0.19f, 0.17f);
    static readonly Color Cream = new Color(0.97f, 0.95f, 0.86f);
    BambooCraftProgress progress;
    BambooSurfaceGraphic surface;
    BambooFinishingGraphic finishingSurface;
    RectTransform root, blade, coverageFill, basketRoot;
    RectTransform workRoot;
    CanvasGroup workGroup;
    bool awaitingRelease;
    Image bladeFace;
    GameObject bladeHandle;
    WorkshopToolGraphic upgradedBlade;
    Text workHint, finishingNote;
    Text emptyAlternate;
    Text instruction, stage, stats, quality, detail, prompt, action, speedLabel, inventory;
    readonly Text[] processLabels = new Text[4];
    readonly RectTransform[] processMarks = new RectTransform[4];
    GameObject empty;
    AudioSource scrapeSource, cutSource;
    AudioClip scrapeClip, cutClip, metalClip;
    readonly RectTransform[] peel = new RectTransform[16];
    readonly Vector2[] peelStart = new Vector2[16];
    readonly float[] peelAge = new float[16];
    int nextPeel, lastRevision = -1, lastRaw = -1;
    int? lastSpotted;
    float lastPeelTime;
    int lastFeedbackSerial;
    float nextFinishingTextTime;
    BambooCraftProgress.Step lastFinishingStep;
    public RectTransform SurfaceRect => surface.rectTransform;
    public RectTransform KnifeRect => blade;

    internal void Bind(BambooCraftProgress model)
    {
        if (progress == model)
            return;
        progress = surface.Progress = finishingSurface.Progress = model;
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        lastRevision = -1;
        nextFinishingTextTime = 0f;
        for (int i = 0; i < peel.Length; i++)
        {
            peel[i].gameObject.SetActive(false);
            peelAge[i] = 1f;
        }
        Refresh();
    }

    public static BambooWorkbenchView Create(BambooCraftProgress model)
    {
        var go = new GameObject("BambooWorkbenchUI", typeof(RectTransform));
        var view = go.AddComponent<BambooWorkbenchView>();
        view.Build(model);
        return view;
    }

    void Build(BambooCraftProgress model)
    {
        progress = model;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var backdrop = Paper(transform, "FibrePaper", Vector2.zero, Vector2.zero, BambooPaperGraphic.Material.Paper);
        backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        root = Panel(transform, "WorkbenchFrame", Vector2.zero, new Vector2(1460, 790), Color.clear).rectTransform;
        Label(root, "篾竹", new Vector2(-670, 333), new Vector2(210, 92), 64, Ink);
        var seal = Paper(root, "CraftSeal", new Vector2(-414, 336), new Vector2(42, 58), BambooPaperGraphic.Material.Ribbon);
        Label(seal, "竹\n作", new Vector2(-13, 0), new Vector2(32, 54), 20, Cream);
        instruction = Label(root, "", new Vector2(-358, 329), new Vector2(450, 44), 27, Ink);
        Label(root, "ESC  返回工坊", new Vector2(448, 354), new Vector2(260, 38), 25, Ink);
        Label(root, "自动保存进度", new Vector2(448, 316), new Vector2(260, 32), 21, new Color(.38f,.42f,.35f));
        string[] names = { "01  劈竹", "02  剐青", "03  剑门", "04  抽丝" };
        for (int i = 0; i < 4; i++) {
            float x = -663 + i * 244;
            processLabels[i] = Label(root, names[i], new Vector2(x, 249 + (i % 2 == 0 ? 0 : 3)), new Vector2(218, 43), 29, Ink);
            processMarks[i] = Panel(root, "ActiveInkStroke", new Vector2(x, 222), new Vector2(146, 4), new Color(.28f,.44f,.35f)).rectTransform;
            processMarks[i].pivot = new Vector2(0,.5f);
        }
        Paper(root, "BambooWorkmat", new Vector2(-145, -14), new Vector2(1090, 428), BambooPaperGraphic.Material.Workmat);
        Paper(root, "CraftLedger", new Vector2(560, -4), new Vector2(292, 469), BambooPaperGraphic.Material.Note);
        Label(root, "加工手记", new Vector2(438, 195), new Vector2(240, 40), 27, Ink);
        Panel(root, "LedgerRule", new Vector2(559, 168), new Vector2(242, 2), Ink);
        var viewport = new GameObject("WorkAreaClip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(root, false);
        viewport.anchoredPosition = new Vector2(-145, -14);
        viewport.sizeDelta = new Vector2(1084, 420);
        workRoot = new GameObject("MovingWorkContent", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        workRoot.SetParent(viewport, false);
        workRoot.anchoredPosition = new Vector2(145, 14);
        workRoot.sizeDelta = root.sizeDelta;
        workGroup = workRoot.GetComponent<CanvasGroup>();
        stage = Label(workRoot, "", new Vector2(-650, 151), new Vector2(985, 60), 38, Ink);
        var surfaceGo = new GameObject("BambooSurface", typeof(RectTransform));
        surfaceGo.transform.SetParent(workRoot, false);
        surface = surfaceGo.AddComponent<BambooSurfaceGraphic>();
        surface.raycastTarget = false;
        surface.Progress = model;
        surface.rectTransform.anchoredPosition = new Vector2(-145, -18);
        surface.rectTransform.sizeDelta = new Vector2(924, 168);
        empty = new GameObject("EmptyWorkbench", typeof(RectTransform));
        empty.transform.SetParent(workRoot, false);
        Label(empty.transform, "空格  放上青竹", new Vector2(-345, 4), new Vector2(620, 60), 36, Ink);
        emptyAlternate = Label(empty.transform, "V  放上斑竹", new Vector2(-345, -54), new Vector2(620, 44), 27, Ink);
        workHint = Label(workRoot, "", new Vector2(-650, -181), new Vector2(985, 45), 25, Ink);
        var finishingGo = new GameObject("BambooFinishingSurface", typeof(RectTransform));
        finishingGo.transform.SetParent(workRoot, false);
        finishingSurface = finishingGo.AddComponent<BambooFinishingGraphic>();
        finishingSurface.Progress = model;
        finishingSurface.raycastTarget = false;
        finishingSurface.rectTransform.anchoredPosition = new Vector2(-145, -18);
        finishingSurface.rectTransform.sizeDelta = new Vector2(924, 260);

        quality = Label(root, "", new Vector2(435, 130), new Vector2(260, 52), 31, Ink);
        stats = Label(root, "", new Vector2(435, 86), new Vector2(260, 40), 25, Ink);
        Panel(root, "ProgressTrack", new Vector2(557, 65), new Vector2(246, 9), new Color(0.75f, 0.76f, 0.64f));
        coverageFill = Panel(root, "ProgressFill", new Vector2(434, 65), new Vector2(246, 9), new Color(0.28f, 0.45f, 0.25f)).rectTransform;
        coverageFill.pivot = new Vector2(0, 0.5f);
        detail = Label(root, "", new Vector2(435, 8), new Vector2(260, 80), 24, Ink);
        speedLabel = Label(root, "", new Vector2(435, -65), new Vector2(250, 56), 24, Ink);
        // A scraper rests next to the strip; during a drag its blade follows the cursor.
        bladeFace = Panel(workRoot, "Scraper", new Vector2(320, -151), new Vector2(58, 16), new Color(0.74f, 0.78f, 0.74f));
        blade = bladeFace.rectTransform;
        bladeHandle = Panel(blade, "Handle", new Vector2(0, -23), new Vector2(14, 40), new Color(0.24f, 0.15f, 0.08f)).gameObject;
        var upgrade = WorkshopStoryUI.Region(blade, "黄铜嵌边篾刀", new Rect(.5f, .5f, 0, 0));
        upgrade.sizeDelta = new Vector2(114, 46);
        upgradedBlade = upgrade.gameObject.AddComponent<WorkshopToolGraphic>();
        upgradedBlade.Show(false);
        upgrade.gameObject.SetActive(false);
        blade.localRotation = Quaternion.Euler(0, 0, -20);
        basketRoot = new GameObject("BasketGroup", typeof(RectTransform)).GetComponent<RectTransform>();
        basketRoot.SetParent(root, false);
        Paper(basketRoot, "WovenBasket", new Vector2(556, -153), new Vector2(175, 82), BambooPaperGraphic.Material.Basket);
        Label(basketRoot, "竹青篓", new Vector2(514, -212), new Vector2(135, 32), 21, Ink);
        finishingNote = Label(root, "", new Vector2(435, -167), new Vector2(250, 114), 25, Ink);
        Paper(root, "OperationRibbon", new Vector2(0, -322), new Vector2(1460, 126), BambooPaperGraphic.Material.Ribbon);
        prompt = Label(root, "", new Vector2(-650, -322), new Vector2(745, 84), 27, Cream);
        Panel(root, "ActionRule", new Vector2(100, -322), new Vector2(2, 65), new Color(.8f,.85f,.72f,.6f));
        action = Label(root, "", new Vector2(145, -322), new Vector2(550, 86), 32, Cream);
        inventory = Label(root, "", new Vector2(-650, -418), new Vector2(1300, 36), 22, new Color(.37f,.41f,.35f));

        for (int i = 0; i < peel.Length; i++)
        {
            peel[i] = Panel(workRoot, "BambooPeeling", Vector2.zero, new Vector2(14, 4), new Color(0.3f, 0.47f, 0.18f)).rectTransform;
            peel[i].gameObject.SetActive(false);
            peelAge[i] = 1;
        }
        scrapeSource = gameObject.AddComponent<AudioSource>();
        cutSource = gameObject.AddComponent<AudioSource>();
        scrapeSource.playOnAwake = cutSource.playOnAwake = false;
        scrapeSource.loop = true;
        scrapeClip = MakeSound("BambooScrape", 0.4f, false);
        cutClip = MakeSound("BambooSplit", 0.11f, true);
        metalClip = MakeMetalSound();
        scrapeSource.clip = scrapeClip;
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        Refresh();
    }

    public bool ScreenToSurface(Vector2 screen, out Vector2 point)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(surface.rectTransform, screen, null, out Vector2 local);
        Rect rect = surface.rectTransform.rect;
        point = new Vector2((local.x - rect.x) / rect.width, (local.y - rect.y) / rect.height);
        // Screen/canvas conversion can place an edge pixel a fraction outside the rectangle.
        if (point.x >= -0.002f && point.x <= 1.002f && point.y >= -0.006f && point.y <= 1.006f)
            point = new Vector2(Mathf.Clamp01(point.x), Mathf.Clamp01(point.y));
        return progress.Stage == BambooCraftProgress.Step.Splitting
            ? BambooCraftProgress.InsideSplitArea(point) : BambooCraftProgress.Inside(point);
    }

    public void Pointer(Vector2 screen, bool held, float speed, int removedCells)
    {
        if (progress.IsFinishingStage) { scrapeSource.Stop(); return; }
        scrapeSource.pitch = 1;
        bool scraping = held && progress.Stage == BambooCraftProgress.Step.Scraping
            && ScreenToSurface(screen, out _) && speed > 0.002f;
        if (scraping)
        {
            scrapeSource.volume = Mathf.Clamp(speed * 0.35f, 0.07f, 0.34f);
            if (!scrapeSource.isPlaying) scrapeSource.Play();
        }
        else scrapeSource.Stop();
        if (held && RectTransformUtility.ScreenPointToLocalPointInRectangle(workRoot, screen, null, out Vector2 local))
            blade.anchoredPosition = local;
        else blade.anchoredPosition = new Vector2(320, -151);
        string speedText = progress.Stage != BambooCraftProgress.Step.Scraping ? ""
            : !scraping || speed <= BambooCraftProgress.SafeNodeSpeed ? "刀速平稳" : "刀速过快";
        if (speedLabel.text != speedText) speedLabel.text = speedText;
        speedLabel.color = scraping && speed > BambooCraftProgress.SafeNodeSpeed ? new Color(.65f,.27f,.17f) : Ink;
        if (removedCells > 0 && Time.unscaledTime - lastPeelTime > 0.035f)
        {
            int i = nextPeel++ % peel.Length;
            peelAge[i] = 0;
            peelStart[i] = blade.anchoredPosition;
            peel[i].anchoredPosition = peelStart[i];
            peel[i].gameObject.SetActive(true);
            lastPeelTime = Time.unscaledTime;
        }
    }

    public void PlaySplit() => cutSource.PlayOneShot(cutClip, 0.6f);

    public void FinishingInput(bool pulling)
    {
        bool active = pulling && progress.Stage == BambooCraftProgress.Step.Drawing && !progress.DrawNeedsRelease;
        if (active)
        {
            scrapeSource.volume = 0.12f;
            scrapeSource.pitch = 0.75f + progress.Tension * 0.35f;
            if (!scrapeSource.isPlaying) scrapeSource.Play();
        }
        else scrapeSource.Stop();
    }

    internal void ShowKnife(bool upgraded)
    {
        bladeFace.color = upgraded ? Color.clear : new Color(.74f, .78f, .74f);
        bladeHandle.SetActive(!upgraded);
        upgradedBlade.gameObject.SetActive(upgraded);
        lastRevision = -1;
        Refresh();
    }

    public void SetFlowPresentation(float offset, float alpha, bool waitForRelease)
    {
        workRoot.anchoredPosition = new Vector2(145 + offset, 14);
        workGroup.alpha = alpha;
        if (awaitingRelease == waitForRelease) return;
        awaitingRelease = waitForRelease;
        lastRevision = -1;
        Refresh();
    }

    public void Refresh()
    {
        int raw = GreenBambooBag.Count;
        int? spotted = WorkshopOrder.Current?.SpottedBamboo;
        if (lastRevision == progress.Revision && lastRaw == raw && lastSpotted == spotted) return;
        lastRevision = progress.Revision; lastRaw = raw; lastSpotted = spotted;
        var step = progress.Stage;
        int active = progress.IsGateStage ? 2 : progress.IsFinishingStage ? 3
            : step == BambooCraftProgress.Step.PlaceBamboo || step == BambooCraftProgress.Step.Splitting || step == BambooCraftProgress.Step.RoughReady ? 0 : 1;
        for (int i = 0; i < processLabels.Length; i++) {
            processLabels[i].color = i == active ? Ink : new Color(.45f,.48f,.41f);
            processLabels[i].fontSize = i == active ? 32 : 27;
            processMarks[i].gameObject.SetActive(i == active);
        }
        bool waiting = step == BambooCraftProgress.Step.PlaceBamboo;
        bool finishing = progress.IsFinishingStage;
        surface.gameObject.SetActive(!waiting && !finishing);
        empty.SetActive(waiting);
        emptyAlternate.gameObject.SetActive(spotted.HasValue);
        finishingSurface.gameObject.SetActive(finishing);
        finishingNote.gameObject.SetActive(finishing);
        basketRoot.gameObject.SetActive(!finishing && !waiting);
        blade.gameObject.SetActive(!waiting && !finishing && !BambooCraftFlow.CanContinue(step));
        string material = progress.IsSpottedBatch ? "斑竹" : "青竹";
        for (int i = 0; i < peel.Length; i++)
            peel[i].GetComponent<Image>().color = progress.IsSpottedBatch ? new Color(.46f,.32f,.51f) : new Color(.3f,.47f,.18f);
        instruction.text = waiting ? "选取竹材" : material + "加工";
        instruction.color = progress.IsSpottedBatch && !waiting ? new Color(.40f,.29f,.45f) : Ink;
        quality.text = waiting ? "准确率 —" : "准确率 " + Mathf.RoundToInt(progress.Accuracy * 100) + "%";
        speedLabel.color = Ink;
        if (finishing)
        {
            finishingSurface.SetVerticesDirty();
            if (step == BambooCraftProgress.Step.CraftFinished || lastFinishingStep != step || Time.unscaledTime >= nextFinishingTextTime)
            {
                lastFinishingStep = step;
                nextFinishingTextTime = Time.unscaledTime + .08f;
                RefreshFinishing();
            }
        }
        else
        {
            surface.SetVerticesDirty();
            bool splitting = step == BambooCraftProgress.Step.Splitting || step == BambooCraftProgress.Step.RoughReady;
            bool result = BambooCraftFlow.CanContinue(step);
            int rounds = progress.ScrapingRoundCount;
            int round = Mathf.Min(progress.ScrapingRoundsCompleted + (step == BambooCraftProgress.Step.Scraping ? 1 : 0), rounds);
            stage.text = waiting ? "放置竹材" : splitting ? (result ? "劈竹完成" : "横向划开" + material)
                : result ? "本轮刮青完成" : "刮净竹青";
            workHint.text = waiting ? "每批消耗 1 根竹材" : splitting ? (result ? "获得 4 块粗竹片" : "沿亮线划过后松手")
                : result ? $"合格 {progress.FineCount} 片    残次 {progress.DefectiveCount} 片"
                : $"第 {round} / {rounds} 轮    竹节处放慢刀速";
            stats.text = waiting ? "目标 4 块粗片" : splitting ? $"粗片 {progress.Splits * 4} / 4" : $"刮净 {Mathf.FloorToInt(progress.Coverage * 100)}%";
            coverageFill.sizeDelta = new Vector2(246 * (waiting ? 0 : splitting ? progress.Splits : progress.Coverage), 9);
            detail.text = waiting || splitting ? "" : $"深痕 {progress.Damage} 处\n残次风险 {Mathf.RoundToInt(progress.DefectChance * 100)}%";
            speedLabel.text = waiting || splitting ? "" : result ? "本轮已完成" : "刀速平稳";
            string spottedStock = spotted.HasValue ? $"    斑竹 {spotted.Value}" : "";
            inventory.text = $"库存    青竹 {raw}{spottedStock}    粗片 {progress.RoughCount}    精片 {progress.FineCount}    残次片 {progress.DefectiveCount}";
            prompt.text = waiting ? (progress.Message == "没有完整青竹，请先到竹林采集" ? "青竹不足，请先采竹" : progress.Message == "背包没有斑竹" ? "斑竹不足，可到集市购买" : "选择本批要加工的竹材")
                : splitting ? "松开后获得 4 块粗竹片" : "刮净竹面即可完成";
            action.text = waiting ? (spotted.HasValue ? "空格  放青竹\nV  放斑竹" : "空格  放置青竹") : splitting ? "左键按住  横向拖动" : "左键按住  沿纹刮动";
            if (step == BambooCraftProgress.Step.Splitting && progress.Message.StartsWith("再试一次"))
                prompt.text = "从竹子一端重新横划";
        }
        if (BambooCraftFlow.CanContinue(step))
        {
            prompt.text = step == BambooCraftProgress.Step.RoughReady ? "粗竹片已备好" : step == BambooCraftProgress.Step.BatchFinished ? "竹片已刮净" : step == BambooCraftProgress.Step.DrawingReady ? "竹条已备好" : "本轮已完成";
            action.text = step == BambooCraftProgress.Step.RoughReady ? "接下来  刮青" : step == BambooCraftProgress.Step.BatchFinished || step == BambooCraftProgress.Step.GateResult ? "接下来  过剑门" : step == BambooCraftProgress.Step.DrawingReady ? "接下来  抽丝" : "接下来  刮下一轮";
        }
        if (awaitingRelease) action.text = "松开鼠标  继续操作";
    }

    void RefreshFinishing()
    {
        var step = progress.Stage;
        bool gate = progress.IsGateStage;
        bool complete = step == BambooCraftProgress.Step.CraftFinished;
        int passes = progress.GatePassCount;
        int number = Mathf.Min(progress.GatesCompleted + (step == BambooCraftProgress.Step.GatePassing ? 1 : 0), passes);
        stage.text = gate ? "对齐刀孔，穿过剑门" : complete ? "本批加工完成" : step == BambooCraftProgress.Step.DrawingReady ? (progress.DrawingGroupsCompleted == 0 ? "竹条已备好" : "本轮竹丝已入库") : progress.DrawingPassCount == 1 ? "双排丝梳 · 并排抽丝" : "分段抽出竹丝";
        workHint.text = gate ? $"第 {number} / {passes} 轮    对准后松开按键，让竹片回平"
            : complete ? $"本批产出 {BambooCraftProgress.ThreadsPerBatch} 根竹丝" : $"第 {Mathf.Min(progress.DrawingGroupsCompleted + 1, progress.DrawingPassCount)} / {progress.DrawingPassCount} 轮    张力升高时松手";
        stats.text = gate ? $"通过 {progress.GatesCompleted} / {passes}" : complete ? "进度 100%" : $"抽丝 {Mathf.FloorToInt(progress.DrawProgress * 100)}%";
        coverageFill.sizeDelta = new Vector2(246 * (gate ? progress.GatesCompleted / (float)passes : complete ? 1 : progress.DrawProgress), 9);
        detail.text = gate ? $"碰刃 {progress.GatesCompleted - progress.PerfectGates + (step == BambooCraftProgress.Step.GatePassing && progress.GateDamaged ? 1 : 0)} 次\n目标 {progress.RodsPerGate} 根 / 轮"
            : complete ? $"合格 {progress.ThreadCount} 根\n残次 {progress.DefectiveThreadCount} 根" : $"张力 {Mathf.RoundToInt(progress.Tension * 100)}%\n受损 {progress.DrawErrors} 次";
        speedLabel.text = complete ? "已入库" : gate ? (progress.GateDamaged ? "本轮已碰刃" : Mathf.Abs(progress.PieceTilt) <= BambooCraftProgress.SafeGateTilt ? "竹片已回平" : "松键回平")
            : progress.DrawNeedsRelease ? "松手降张力" : progress.DangerWarning ? "红区即将出现" : progress.DangerActive ? "避开红区" : "张力安全";
        bool warning = !complete && (gate ? progress.GateDamaged : progress.DrawNeedsRelease || progress.DangerActive || progress.DangerWarning);
        speedLabel.color = warning ? new Color(.65f,.27f,.17f) : Ink;
        finishingNote.text = complete ? "可返回工坊编帘" : gate ? $"已出条 {progress.RodCount + progress.DefectiveRodCount}\n带入残次 {progress.InheritedDefectivePieces} 片"
            : $"合格丝 {progress.ThreadCount}\n残次丝 {progress.DefectiveThreadCount}";
        inventory.text = $"库存    竹条 {progress.RodCount}    残条 {progress.DefectiveRodCount}    竹丝 {progress.ThreadCount}    残丝 {progress.DefectiveThreadCount}";
        prompt.text = complete ? "竹丝已入库，进度已保存" : gate ? "对准刀孔，避免碰刃"
            : progress.DrawNeedsRelease ? "等张力降到 24% 以下" : progress.DangerWarning ? "留意即将出现的红区" : progress.DangerActive ? "松手回落，避开红区" : "按住空格抽丝，松手降张力";
        action.text = complete ? "ESC  返回工坊\n空格  加工青竹" : gate ? "W 上移    S 下移\n松键  回平" : "按住空格  抽丝\n松开  降张力";
        if (awaitingRelease && !gate && !complete) action.text = "先松开空格，再按住抽丝";
        if (complete && lastSpotted is > 0) action.text = "ESC  返回工坊\n空格 青竹    V 斑竹";
    }

    void Update()
    {
        if (lastFeedbackSerial != progress.FinishingFeedbackSerial)
        {
            lastFeedbackSerial = progress.FinishingFeedbackSerial;
            cutSource.PlayOneShot(metalClip, 0.35f);
        }
        Refresh();
        for (int i = 0; i < peel.Length; i++)
        {
            if (peelAge[i] >= 1 || peel[i] == null) continue;
            peelAge[i] += Time.unscaledDeltaTime * 1.5f;
            float t = Mathf.Clamp01(peelAge[i]);
            peel[i].anchoredPosition = Vector2.Lerp(peelStart[i], new Vector2(490 + i * 8, -180), t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * 100;
            peel[i].localRotation = Quaternion.Euler(0, 0, t * 360 + i * 17);
            if (t >= 1) peel[i].gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        if (scrapeSource != null) scrapeSource.Stop();
        if (cutSource != null) cutSource.Stop();
        for (int i = 0; i < peel.Length; i++)
        {
            peelAge[i] = 1;
            if (peel[i] != null) peel[i].gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (scrapeClip != null) Destroy(scrapeClip);
        if (cutClip != null) Destroy(cutClip);
        if (metalClip != null) Destroy(metalClip);
    }

    static AudioClip MakeMetalSound()
    {
        const int rate = 22050;
        float[] samples = new float[rate / 4];
        var noise = new System.Random(19);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            samples[i] = (Mathf.Sin(t * 2600 * Mathf.PI * 2) * 0.35f + ((float)noise.NextDouble() * 2 - 1) * 0.4f)
                * Mathf.Sin(Mathf.PI * i / samples.Length);
        }
        AudioClip clip = AudioClip.Create("BambooBladeScrape", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static AudioClip MakeSound(string name, float duration, bool impact)
    {
        const int rate = 22050;
        float[] data = new float[Mathf.RoundToInt(rate * duration)];
        var rng = new System.Random(73);
        float filtered = 0;
        for (int i = 0; i < data.Length; i++)
        {
            filtered = Mathf.Lerp(filtered, (float)rng.NextDouble() * 2 - 1, 0.65f);
            float envelope = impact ? Mathf.Exp(-i / (float)rate * 45) : 0.7f;
            data[i] = filtered * envelope;
        }
        AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static Image Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.raycastTarget = false; image.color = color;
        image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = size;
        return image;
    }

    static RectTransform Paper(Transform parent, string name, Vector2 position, Vector2 size, BambooPaperGraphic.Material kind)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var graphic = go.AddComponent<BambooPaperGraphic>();
        graphic.Kind = kind;
        graphic.raycastTarget = false;
        graphic.rectTransform.anchoredPosition = position;
        graphic.rectTransform.sizeDelta = size;
        return graphic.rectTransform;
    }

    static Text Label(Transform parent, string message, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.raycastTarget = false; text.alignment = TextAnchor.MiddleLeft;
        text.fontSize = fontSize; text.color = color; text.text = message;
        text.rectTransform.pivot = new Vector2(0, 0.5f);
        text.rectTransform.anchoredPosition = position; text.rectTransform.sizeDelta = size;
        InteractionPromptUI.EnsureChineseFont(text);
        return text;
    }
}
