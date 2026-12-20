using UnityEngine;
using UnityEngine.UI;

/// <summary>缓存的工作台界面和音效。小片竹青使用固定池，关闭/卸载时释放原生音频。</summary>
public class BambooWorkbenchView : MonoBehaviour
{
    static readonly Color Ink = new Color(0.16f, 0.19f, 0.17f);
    static readonly Color Cinnabar = new Color(.62f,.19f,.10f);
    static readonly Color Cream = new Color(0.97f, 0.95f, 0.86f);
    BambooCraftProgress progress;
    BambooSurfaceGraphic surface;
    BambooFinishingGraphic finishingSurface;
    RectTransform root, blade, coverageFill, basketRoot;
    RectTransform workRoot;
    CanvasGroup workGroup;
    bool awaitingRelease;
    BambooBenchGraphic bench;
    BambooToolGraphic knife;
    bool brassKnife;
    bool nearDanger;
    float nextKnock;
    int steadyCuts;
    bool readyToRelease;
    Text workHint, finishingNote, gateCallout;
    Outline actionOutline;
    Text instruction, stage, stats, quality, detail, prompt, action, speedLabel, inventory;
    readonly Text[] processLabels = new Text[4];
    readonly RectTransform[] processMarks = new RectTransform[4];
    AudioSource scrapeSource, cutSource;
    AudioClip scrapeClip, cutClip, metalClip, liftClip, chimeClip;
    readonly BambooToolGraphic[] peel = new BambooToolGraphic[16];
    readonly Vector2[] peelStart = new Vector2[16];
    readonly float[] peelAge = new float[16];
    int nextPeel, lastRevision = -1, lastRaw = -1;
    int? lastSpotted;
    float lastPeelTime;
    int lastFeedbackSerial, seenGates, seenDraws, seenDamage;
    bool knifeFast;
    float scarUntil;
    bool lastFlying;

    float nextFinishingTextTime;
    BambooCraftProgress.Step lastFinishingStep;
    public RectTransform SurfaceRect => surface.rectTransform;
    public RectTransform KnifeRect => blade;

    internal void Bind(BambooCraftProgress model)
    {
        if (progress == model)
            return;
        progress = surface.Progress = finishingSurface.Progress = model;
        ResetFeedback();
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
        Paper(root, "BambooWorkmat", new Vector2(-145, -79), new Vector2(1110, 558), BambooPaperGraphic.Material.Workmat);
        Paper(root, "CraftLedger", new Vector2(560, -79), new Vector2(292, 558), BambooPaperGraphic.Material.Note);
        Label(root, "加工手记", new Vector2(438, 170), new Vector2(240, 40), 27, Ink);
        Panel(root, "LedgerRule", new Vector2(559, 147), new Vector2(242, 2), Ink);
        var viewport = new GameObject("WorkAreaClip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(root, false);
        viewport.anchoredPosition = new Vector2(-145, -79);
        viewport.sizeDelta = new Vector2(1104, 550);
        workRoot = new GameObject("MovingWorkContent", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        workRoot.SetParent(viewport, false);
        workRoot.anchoredPosition = new Vector2(145, 79);
        workRoot.sizeDelta = root.sizeDelta;
        workGroup = workRoot.GetComponent<CanvasGroup>();
        stage = Label(workRoot, "", new Vector2(-650, 170), new Vector2(985, 60), 38, Ink);
        var backdropGo = new GameObject("MountainWindow", typeof(RectTransform));
        backdropGo.transform.SetParent(workRoot, false);
        bench = backdropGo.AddComponent<BambooBenchGraphic>();
        bench.raycastTarget = false;
        bench.rectTransform.anchoredPosition = new Vector2(-145, -96);
        bench.rectTransform.sizeDelta = new Vector2(1048, 342);
        var surfaceGo = new GameObject("BambooSurface", typeof(RectTransform));
        surfaceGo.transform.SetParent(workRoot, false);
        surface = surfaceGo.AddComponent<BambooSurfaceGraphic>();
        surface.raycastTarget = false;
        surface.Progress = model;
        surface.rectTransform.anchoredPosition = new Vector2(-145, -96);
        surface.rectTransform.sizeDelta = new Vector2(996, 216);
        workHint = Label(workRoot, "", new Vector2(-650, -332), new Vector2(985, 45), 25, Ink);
        gateCallout = Label(workRoot, "", new Vector2(-38, 170), new Vector2(366, 52), 33, Ink);
        gateCallout.alignment = TextAnchor.MiddleRight;
        gateCallout.enabled = false;
        var field = new GameObject("BladeWindow", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        field.SetParent(workRoot, false);
        field.anchoredPosition = new Vector2(-145, -96);
        field.sizeDelta = new Vector2(1048, 342);
        var finishingGo = new GameObject("BambooFinishingSurface", typeof(RectTransform));
        finishingGo.transform.SetParent(field, false);
        finishingSurface = finishingGo.AddComponent<BambooFinishingGraphic>();
        finishingSurface.Progress = model;
        finishingSurface.raycastTarget = false;
        finishingSurface.rectTransform.sizeDelta = field.sizeDelta;

        quality = Label(root, "", new Vector2(435, 130), new Vector2(260, 52), 31, Ink);
        stats = Label(root, "", new Vector2(435, 86), new Vector2(260, 40), 25, Ink);
        Panel(root, "ProgressTrack", new Vector2(557, 65), new Vector2(246, 9), new Color(0.75f, 0.76f, 0.64f));
        coverageFill = Panel(root, "ProgressFill", new Vector2(434, 65), new Vector2(246, 9), new Color(0.28f, 0.45f, 0.25f)).rectTransform;
        coverageFill.pivot = new Vector2(0, 0.5f);
        detail = Label(root, "", new Vector2(435, 8), new Vector2(260, 80), 24, Ink);
        speedLabel = Label(root, "", new Vector2(435, -65), new Vector2(250, 56), 24, Ink);
        // A scraper rests next to the strip; during a drag its blade follows the cursor.
        knife = ToolGraphic(workRoot, "Scraper", new Vector2(210, 140));
        blade = knife.rectTransform;
        ParkKnife();
        basketRoot = new GameObject("BasketGroup", typeof(RectTransform)).GetComponent<RectTransform>();
        basketRoot.SetParent(root, false);
        Paper(basketRoot, "WovenBasket", new Vector2(556, -153), new Vector2(175, 82), BambooPaperGraphic.Material.Basket);
        Label(basketRoot, "竹青篓", new Vector2(514, -212), new Vector2(135, 32), 21, Ink);
        finishingNote = Label(root, "", new Vector2(435, -167), new Vector2(250, 114), 25, Ink);
        prompt = Label(workRoot, "", new Vector2(-645, -291), new Vector2(1000, 40), 22, Ink);
        prompt.alignment = TextAnchor.MiddleCenter;
        action = Label(workRoot, "", new Vector2(-645, 111), new Vector2(1000, 68), 28, Ink);
        action.alignment = TextAnchor.MiddleCenter;
        actionOutline = action.gameObject.AddComponent<Outline>();
        actionOutline.effectColor = new Color32(49, 30, 16, 235);
        actionOutline.effectDistance = new Vector2(2, -2);
        actionOutline.enabled = false;
        inventory = Label(root, "", new Vector2(-650, -418), new Vector2(1300, 36), 22, new Color(.37f,.41f,.35f));

        for (int i = 0; i < peel.Length; i++)
        {
            peel[i] = ToolGraphic(root, "BambooPeeling", new Vector2(40, 24));
            peel[i].gameObject.SetActive(false);
            peelAge[i] = 1;
        }
        scrapeSource = gameObject.AddComponent<AudioSource>();
        cutSource = gameObject.AddComponent<AudioSource>();
        scrapeSource.playOnAwake = cutSource.playOnAwake = false;
        scrapeSource.loop = true;
        scrapeClip = MakeSound("BambooScrape", 0.4f);
        cutClip = MakeStrike("BambooSplit", 495f, .16f, .49f);
        chimeClip = MakeStrike("BambooCenter", 880f, .25f, .28f);
        liftClip = MakeStrike("BambooLift", 335f, .08f, .08f);
        metalClip = MakeMetalSound();
        scrapeSource.clip = scrapeClip;
        ResetFeedback();
        Refresh();
    }

    void OnEnable()
    {
        if (progress != null) ResetFeedback();
    }

    void ResetFeedback()
    {
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        seenGates = progress.GatesCompleted;
        seenDraws = progress.DrawingGroupsCompleted;
        seenDamage = progress.Damage;
        gateCallout.text = "";
        gateCallout.enabled = false;
        knifeFast = false;
        scarUntil = nextKnock = 0;
        nearDanger = readyToRelease = false;
        steadyCuts = 0;
        ParkKnife();
        lastRevision = -1;
        nextFinishingTextTime = 0;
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
        scrapeSource.pitch = .85f + Mathf.Min(speed, 3) * .125f;
        bool onBamboo = ScreenToSurface(screen, out Vector2 point);
        bool scraping = held && progress.Stage == BambooCraftProgress.Step.Scraping
            && onBamboo && speed > .002f;
        if (scraping)
        {
            scrapeSource.volume = Mathf.Clamp(speed * 0.35f, 0.07f, 0.34f);
            if (!scrapeSource.isPlaying) scrapeSource.Play();
        }
        else scrapeSource.Stop();
        if (held && RectTransformUtility.ScreenPointToLocalPointInRectangle(workRoot, screen, null, out Vector2 local))
        {
            blade.anchoredPosition = local;
            blade.localRotation = Quaternion.identity;
        }
        else ParkKnife();

        bool nick = progress.Damage > seenDamage;
        bool clean = surface.Touch(point, held, nick, removedCells > 0);
        if (!held || nick) steadyCuts = 0;
        else if (clean && progress.Stage == BambooCraftProgress.Step.Scraping) steadyCuts++;
        if (progress.CanFinishSplit && !readyToRelease)
            cutSource.PlayOneShot(chimeClip, .37f);
        else if (clean && Time.unscaledTime >= nextKnock)
        {
            bool smoothRun = steadyCuts > 0 && steadyCuts % 3 == 0;
            cutSource.PlayOneShot(smoothRun ? chimeClip : liftClip, smoothRun ? .32f : .48f);
            nextKnock = Time.unscaledTime + .075f;
        }
        readyToRelease = progress.CanFinishSplit;
        if (nick)
        {
            scarUntil = Time.unscaledTime + .43f;
            cutSource.PlayOneShot(metalClip, .23f);
        }
        seenDamage = progress.Damage;
        knifeFast = scraping && speed > BambooCraftProgress.SafeNodeSpeed;
        bool split = progress.Stage == BambooCraftProgress.Step.Splitting;
        bool unsafeCut = split ? progress.SplittingStroke && !progress.SplitOnTrack
            : knifeFast || Time.unscaledTime < scarUntil;
        knife.SetKnife(split, brassKnife, held && unsafeCut);
        if (progress.Stage == BambooCraftProgress.Step.Scraping) ShowKnifeSpeed();
        if (held && removedCells > 0 && Time.unscaledTime - lastPeelTime > 0.035f)
        {
            int i = nextPeel++ % peel.Length;
            peelAge[i] = 0;
            peelStart[i] = surface.rectTransform.anchoredPosition +
                BambooBenchArt.At(surface.rectTransform.rect, Mathf.Clamp01(point.x), Mathf.Clamp01(point.y));
            peel[i].SetCurl(progress.IsSpottedBatch);
            peel[i].rectTransform.anchoredPosition = peelStart[i];
            peel[i].gameObject.SetActive(true);
            lastPeelTime = Time.unscaledTime;
        }
    }

    void ShowKnifeSpeed()
    {
        bool damaged = Time.unscaledTime < scarUntil;
        speedLabel.text = damaged ? "撞节 · 留下深痕" : knifeFast ? "经过竹节请减速" :
            steadyCuts > 0 ? $"平稳过节 ×{steadyCuts}" : "刀速平稳";
        speedLabel.color = damaged || knifeFast ? Cinnabar : Ink;
    }

    public void PlaySplit()
    {
        surface.PlaySplit();
        cutSource.PlayOneShot(cutClip, .60f);
    }

    void ParkKnife()
    {
        blade.anchoredPosition = new Vector2(221, -179);
        blade.localRotation = Quaternion.Euler(0, 0, -33);
    }

    public void FinishingInput(bool pulling, bool tap = false)
    {
        if (tap) cutSource.PlayOneShot(liftClip, .24f);
        bool active = pulling && progress.Stage == BambooCraftProgress.Step.Drawing && !progress.DrawNeedsRelease;
        finishingSurface.Pulling = active;
        bool alarm = progress.Stage == BambooCraftProgress.Step.Drawing && progress.DangerWarning;
        if (alarm && !nearDanger) cutSource.PlayOneShot(liftClip, .46f);
        nearDanger = alarm;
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
        brassKnife = upgraded;
        knife.SetKnife(progress.Stage == BambooCraftProgress.Step.Splitting, upgraded, false);
        lastRevision = -1;
        Refresh();
    }

    public void SetFlowPresentation(float offset, float alpha, bool waitForRelease)
    {
        workRoot.anchoredPosition = new Vector2(145 + offset, 79);
        workGroup.alpha = alpha;
        if (awaitingRelease == waitForRelease) return;
        awaitingRelease = waitForRelease;
        nextFinishingTextTime = 0;
        lastRevision = -1;
        Refresh();
    }

    bool firstBatch, guideGate, guideDraw, drawRelease;

    internal void SetDrawGuide(bool enabled, bool release)
    {
        guideDraw = enabled;
        drawRelease = release;
        lastRevision = -1;
        nextFinishingTextTime = 0;
    }

    internal void SetGateGuide(bool value)
    {
        guideGate = value;
        lastRevision = -1;
        nextFinishingTextTime = 0;
    }

    internal void SetFirstBatchGuide(bool enabledGuide)
    {
        firstBatch = enabledGuide;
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
        if (progress.IsFinishingStage)
        {
            finishingSurface.SetVerticesDirty();
            if (!(guideGate && step == BambooCraftProgress.Step.GatePassing) && lastFinishingStep == step && lastFlying == progress.InFlight && Time.unscaledTime < nextFinishingTextTime)
                return;
            lastFlying = progress.InFlight;
        }
        int active = progress.IsGateStage ? 2 : progress.IsFinishingStage ? 3
            : step == BambooCraftProgress.Step.PlaceBamboo || step == BambooCraftProgress.Step.Splitting || step == BambooCraftProgress.Step.RoughReady ? 0 : 1;
        for (int i = 0; i < processLabels.Length; i++) {
            processLabels[i].color = i == active ? Ink : new Color(.45f,.48f,.41f);
            processLabels[i].fontSize = i == active ? 32 : 27;
            processMarks[i].gameObject.SetActive(i == active);
        }
        bool waiting = step == BambooCraftProgress.Step.PlaceBamboo;
        bool finishing = progress.IsFinishingStage;
        bench.gameObject.SetActive(!waiting && !progress.IsGateStage);
        bench.SetDrawing(finishing && !progress.IsGateStage);
        surface.gameObject.SetActive(!waiting && !finishing);
        finishingSurface.gameObject.SetActive(finishing);
        finishingNote.gameObject.SetActive(finishing);
        basketRoot.gameObject.SetActive(!finishing && !waiting);
        blade.gameObject.SetActive(!waiting && !finishing && !BambooCraftFlow.CanContinue(step));
        string material = progress.IsSpottedBatch ? "斑竹" : "青竹";
        if (blade.gameObject.activeSelf)
            knife.SetKnife(step == BambooCraftProgress.Step.Splitting, brassKnife, knifeFast ||
                Time.unscaledTime < scarUntil || (progress.SplittingStroke && !progress.SplitOnTrack));
        instruction.text = waiting ? "选取竹材" : material + "加工";
        instruction.color = progress.IsSpottedBatch && !waiting ? new Color(.40f,.29f,.45f) : Ink;
        float accuracy = progress.SplittingStroke ? progress.StrokeAccuracy : progress.Accuracy;
        quality.text = waiting ? "准确率 —" : "准确率 " + Mathf.RoundToInt(accuracy * 100) + "%";
        speedLabel.color = Ink;
        if (finishing)
        {
            lastFinishingStep = step;
            nextFinishingTextTime = Time.unscaledTime + .065f;
            RefreshFinishing();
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
            workHint.text = waiting ? "每批消耗 1 根竹材" : splitting ? (result ? "获得 4 块粗竹片" : "")
                : result ? $"合格 {progress.FineCount} 片    残次 {progress.DefectiveCount} 片"
                : $"第 {round} / {rounds} 轮";
            stats.text = waiting ? "目标 4 块粗片" : splitting ? $"粗片 {progress.Splits * 4} / 4" : $"刮净 {Mathf.FloorToInt(progress.Coverage * 100)}%";
            coverageFill.sizeDelta = new Vector2(246 * (waiting ? 0 : splitting ? progress.SplitTravel : progress.Coverage), 9);
            detail.text = waiting || splitting ? "" : $"深痕 {progress.Damage} 处\n残次风险 {Mathf.RoundToInt(progress.DefectChance * 100)}%";
            if (progress.SplittingStroke)
                detail.text = progress.SplitOnTrack ? $"走刀 {Mathf.FloorToInt(progress.SplitTravel * 100)}%" : "偏离竹纹";
            if (step == BambooCraftProgress.Step.Scraping) ShowKnifeSpeed();
            else if (progress.SplittingStroke)
            {
                speedLabel.text = progress.SplitOnTrack ? "" : "偏离竹纹";
                speedLabel.color = progress.SplitOnTrack ? Ink : Cinnabar;
            }
            else speedLabel.text = result ? "本轮已完成" : "";
            string spottedStock = spotted.HasValue ? $"    斑竹 {spotted.Value}" : "";
            inventory.text = $"库存    青竹 {raw}{spottedStock}    粗片 {progress.RoughCount}    精片 {progress.FineCount}    残次片 {progress.DefectiveCount}";
            prompt.text = waiting ? (progress.Message == "没有完整青竹，请先到竹林采集" ? "青竹不足，请先采竹" : progress.Message == "背包没有斑竹" ? "斑竹不足，可到集市购买" : "")
                : "";
            action.text = waiting ? (spotted.HasValue ? "按空格放青竹    按 V 放斑竹" : "按空格放青竹") : "";
        }
        if (BambooCraftFlow.CanContinue(step))
        {
            prompt.text = step == BambooCraftProgress.Step.RoughReady ? "粗竹片已备好" : step == BambooCraftProgress.Step.BatchFinished ? "竹片已刮净" : step == BambooCraftProgress.Step.DrawingReady ? "竹条已备好" : "本轮已完成";
            action.text = "";
        }
        if (step == BambooCraftProgress.Step.CraftFinished) firstBatch = false;
        surface.GuideSplit = firstBatch && !awaitingRelease;
        bool coaching = guideGate && step == BambooCraftProgress.Step.GatePassing && progress.GatesCompleted == 0;
        bool drawingGuide = guideDraw && step == BambooCraftProgress.Step.Drawing;
        finishingSurface.Guided = coaching || drawingGuide;
        action.rectTransform.anchoredPosition = new Vector2(-645, waiting ? -79 : 111);
        action.color = Ink;
        actionOutline.enabled = false;
        action.fontStyle = FontStyle.Normal;
        action.fontSize = 28;
        if ((coaching || drawingGuide || (firstBatch && !progress.IsFinishingStage)) && !awaitingRelease)
        {
            string cue = step switch
            {
                BambooCraftProgress.Step.Splitting => !progress.SplittingStroke ? "在亮点按住左键" :
                    !progress.SplitOnTrack ? "松开重试" : progress.CanFinishSplit ? "松开左键" :
                    progress.SplitStart < .5f ? "向右拖动 →" : "← 向左拖动",
                BambooCraftProgress.Step.Scraping when progress.ScrapingRoundsCompleted == 0 && progress.Coverage < .25f
                    => "按住左键  来回刮",
                BambooCraftProgress.Step.GatePassing when progress.GatesCompleted == 0 => !progress.InFlight ? "轻点空格起步" :
                    progress.NeedsGuideLift ? "再点一次空格 ↑" : progress.VerticalSpeed > 0 ? "松开空格" : "等竹尖下落 ↓",
                BambooCraftProgress.Step.Drawing when drawingGuide => drawRelease ? "松开空格" : "长按空格抽丝",
                _ => ""
            };
            if (cue.Length > 0)
            {
                action.text = cue;
                action.color = new Color32(255, 225, 122, 255);
                actionOutline.enabled = true;
                action.fontStyle = FontStyle.Bold;
                action.fontSize = 42;
            }
        }
        if (waiting)
        {
            action.color = new Color32(255, 225, 122, 255);
            actionOutline.enabled = true;
            action.fontStyle = FontStyle.Bold;
            action.fontSize = 42;
        }
        if (awaitingRelease && (coaching || drawingGuide))
            action.text = step == BambooCraftProgress.Step.Drawing ? "先松开空格，再按住抽丝"
                : progress.IsGateStage ? "先松开按键，再点空格" : "松开按键  继续操作";
    }

    void RefreshFinishing()
    {
        var step = progress.Stage;
        inventory.text = $"库存    竹条 {progress.RodCount}    残条 {progress.DefectiveRodCount}    竹丝 {progress.ThreadCount}    残丝 {progress.DefectiveThreadCount}";
        if (progress.IsGateStage)
        {
            int done = progress.GatesCompleted, count = progress.GatePassCount;
            bool result = step == BambooCraftProgress.Step.GateResult;
            stage.text = result ? "剑门已过" : progress.WideBlade ? "过剑门  ·  宽刃" : "过剑门";
            workHint.text = result ? $"合格 {progress.RodCount} 根    残次 {progress.DefectiveRodCount} 根"
                : "";
            stats.text = $"进度  {done} / {count}";
            coverageFill.sizeDelta = new Vector2(246 * Mathf.Clamp01(progress.GateTravel / count), 9);
            detail.text = $"正中  {progress.CenterHits} 道\n擦边  {progress.Grazes}    撞刃  {done - progress.PerfectGates - progress.Grazes}";
            speedLabel.text = $"连续穿过  {progress.GateStreak} 道";
            finishingNote.text = $"已出条 {progress.RodCount + progress.DefectiveRodCount}\n带入残次 {progress.InheritedDefectivePieces} 片";
            prompt.text = result ? "收好竹条，准备抽丝" : "";
            action.text = "";
            return;
        }
        bool complete = step == BambooCraftProgress.Step.CraftFinished;
        bool ready = step == BambooCraftProgress.Step.DrawingReady;
        int rounds = progress.DrawingPassCount;
        bool warning = !complete && !ready && (progress.DrawNeedsRelease || progress.DangerActive || progress.DangerWarning);
        stage.text = complete ? "本批加工完成" : ready ? (progress.DrawingGroupsCompleted == 0 ? "竹条已备好" : "本轮竹丝已入库")
            : rounds == 1 ? "双排丝梳 · 并排抽丝" : "分段抽出竹丝";
        workHint.text = complete ? $"本批产出 {BambooCraftProgress.ThreadsPerBatch} 根竹丝"
            : ready ? $"合格竹条 {progress.RodCount} 根    残次竹条 {progress.DefectiveRodCount} 根"
            : $"第 {Mathf.Min(progress.DrawingGroupsCompleted + 1, rounds)} / {rounds} 轮";
        stats.text = complete ? "进度 100%" : $"抽丝 {Mathf.FloorToInt(progress.DrawProgress * 100)}%";
        coverageFill.sizeDelta = new Vector2(246 * (complete ? 1 : progress.DrawProgress), 9);
        detail.text = complete ? $"合格 {progress.ThreadCount} 根\n残次 {progress.DefectiveThreadCount} 根"
            : $"张力 {Mathf.RoundToInt(progress.Tension * 100)}%\n受损 {progress.DrawErrors} 次";
        speedLabel.text = complete ? "已入库" : ready ? "准备抽丝" : progress.DrawNeedsRelease ? "松手降张力"
            : progress.DangerWarning ? "红区即将出现" : progress.DangerActive ? "避开红区" : "张力安全";
        speedLabel.color = warning ? Cinnabar : Ink;
        finishingNote.text = complete ? "可返回工坊编帘" : $"合格丝 {progress.ThreadCount}\n残次丝 {progress.DefectiveThreadCount}";
        prompt.text = complete ? "竹丝已入库，进度已保存" : progress.DrawNeedsRelease ? "松开空格，等张力退回绿色刻度"
            : progress.DangerWarning ? "留意即将出现的红区" : progress.DangerActive ? "松手回落，避开红区" : "";
        action.text = complete ? "ESC  返回工坊\n空格  加工青竹" : "";
        if (complete && lastSpotted is > 0) action.text = "ESC  返回工坊\n空格 青竹    V 斑竹";
    }

    void ImpactFeedback()
    {
        bool newContact = progress.FinishingFeedbackSerial != lastFeedbackSerial;
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        if (progress.IsGateStage && progress.GatesCompleted > seenGates)
        {
            bool center = progress.LastHit == BambooCraftProgress.GateHit.Center;
            gateCallout.color = progress.GateDamaged ? Cinnabar : Ink;
            string loss = progress.LastDamagedRods > 0 ? $"   残次 +{progress.LastDamagedRods}" : "";
            gateCallout.text = progress.LastHit switch
            {
                BambooCraftProgress.GateHit.Center => "正中",
                BambooCraftProgress.GateHit.Clean => "穿过",
                BambooCraftProgress.GateHit.Graze => "擦边" + loss,
                _ => "撞刃" + loss
            };
            if (!progress.GateDamaged)
                cutSource.PlayOneShot(center ? chimeClip : cutClip, center ? .6f : .43f);
            nextFinishingTextTime = 0;
        }
        seenGates = progress.GatesCompleted;
        if (newContact)
        {
            cutSource.PlayOneShot(metalClip, .33f);
            nextFinishingTextTime = 0;
        }
        if (progress.DrawingGroupsCompleted > seenDraws)
            cutSource.PlayOneShot(chimeClip, .42f);
        seenDraws = progress.DrawingGroupsCompleted;
        bool show = progress.IsGateStage && progress.HitAge < .74f && gateCallout.text.Length != 0;
        if (gateCallout.enabled != show) gateCallout.enabled = show;
        if (!show) return;
        float age = progress.HitAge;
        gateCallout.canvasRenderer.SetAlpha(Mathf.Clamp01((.74f-age)/.22f));
        gateCallout.rectTransform.anchoredPosition = new Vector2(-38, 166 + 12 * Mathf.Clamp01(age/.28f));
    }

    void Update()
    {
        ImpactFeedback();
        Refresh();
        for (int i = 0; i < peel.Length; i++)
        {
            if (peelAge[i] >= 1 || peel[i] == null) continue;
            peelAge[i] += Time.unscaledDeltaTime * 1.93f;
            float t = Mathf.Clamp01(peelAge[i]);
            var end = new Vector2(521 + (i * 17) % 73, -158);
            // Keep the curling shavings below the ledger as they settle into the basket.
            Vector2 arc = new Vector2(279, -159 - i % 4 * 7);
            Vector2 middle = Vector2.Lerp(peelStart[i], arc, t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * (37 + i * 3);
            peel[i].rectTransform.anchoredPosition = Vector2.Lerp(middle, Vector2.Lerp(arc, end, t), t);
            peel[i].rectTransform.localRotation = Quaternion.Euler(0, 0, t * 280 + i * 17);
            peel[i].rectTransform.localScale = Vector3.one * (1 - t * t * .8f);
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
        if (chimeClip != null) Destroy(chimeClip);
        if (liftClip != null) Destroy(liftClip);
    }

    // A short fibre crack and two decaying bamboo resonances. Built once per station.
    static AudioClip MakeStrike(string name, float hz, float duration, float noiseLevel)
    {
        const int rate = 22050;
        var data = new float[Mathf.RoundToInt(rate * duration)];
        var random = new System.Random(107);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            float phase = 2f * Mathf.PI * hz * t;
            float tone = .46f * Mathf.Sin(phase) + .18f * Mathf.Sin(2.41f * phase);
            float crack = noiseLevel * (2f * (float)random.NextDouble() - 1f) * Mathf.Exp(-110 * t);
            data[i] = (crack + tone * Mathf.Exp(-6 * t / duration)) * Mathf.Min(1, t * 1200);
        }
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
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

    static AudioClip MakeSound(string name, float duration)
    {
        const int rate = 22050;
        float[] data = new float[Mathf.RoundToInt(rate * duration)];
        var rng = new System.Random(73);
        float filtered = 0;
        for (int i = 0; i < data.Length; i++)
        {
            filtered = Mathf.Lerp(filtered, (float)rng.NextDouble() * 2 - 1, 0.65f);
            data[i] = filtered * .7f;
        }
        AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static BambooToolGraphic ToolGraphic(Transform parent, string name, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var graphic = go.AddComponent<BambooToolGraphic>();
        graphic.raycastTarget = false;
        graphic.rectTransform.sizeDelta = size;
        return graphic;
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
