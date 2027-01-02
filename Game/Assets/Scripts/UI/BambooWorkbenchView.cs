using UnityEngine;
using UnityEngine.UI;

/// <summary>缓存的工作台界面和音效。小片竹青使用固定池，关闭/卸载时释放原生音频。</summary>
public class BambooWorkbenchView : MonoBehaviour
{
    const string ScrapeAudioPath = "Audio/Audio/SFX/Bamboo/BambooScrape";
    const string ScrapeDamageAudioPath = "Audio/Audio/SFX/Bamboo/BambooScrapeDamage";
    static readonly Color Ink = new Color(0.16f, 0.19f, 0.17f);
    static readonly Color Cinnabar = new Color(.62f,.19f,.10f);
    static readonly Color Cream = new Color(0.97f, 0.95f, 0.86f);
    BambooCraftProgress progress;
    BambooSurfaceGraphic surface;
    BambooFinishingGraphic finishingSurface;
    RectTransform root, blade, coverageFill, basketRoot;
    RectTransform workRoot, resultRoot;
    Image done, again;
    Text resultYield, resultNext, leaveHint;
    float resultStarted = -1f;
    static readonly Color BambooGreen = new Color32(49, 87, 70, 255);

    internal bool HitResult(Vector2 position, bool repeat) =>
        RectTransformUtility.RectangleContainsScreenPoint((repeat ? again : done).rectTransform, position);

    void BuildResult()
    {
        resultRoot = Panel(root, "BatchResult", new Vector2(0, -79), new Vector2(1404, 550), Color.clear).rectTransform;
        var card = CraftDeskGraphic.Note(resultRoot, "竹作笺", new Rect(.067f,.025f,.866f,.95f));
        CraftDeskGraphic.Seal(card, "竹作", new Rect(.836f,.718f,.083f,.18f));
        var threads = WorkshopStoryUI.Region(card, "成束竹丝", new Rect(.074f,.328f,.134f,.407f));
        var drawing = threads.gameObject.AddComponent<RawImage>();
        drawing.texture = Resources.Load<Texture2D>("InventoryArt/竹丝");
        drawing.raycastTarget = false;
        drawing.enabled = drawing.texture;
        if (drawing.texture)
        {
            float aspect = (float)drawing.texture.width/drawing.texture.height;
            threads.anchorMin = threads.anchorMax = new Vector2(.133f,.57f);
            threads.sizeDelta = new Vector2(Mathf.Min(148f,185f*aspect),Mathf.Min(185f,148f/aspect));
            threads.localRotation = Quaternion.Euler(0,0,-15);
        }
        Label(resultRoot, "抽丝完成", new Vector2(-400, 143), new Vector2(800, 90), 60, Ink).alignment = TextAnchor.MiddleCenter;
        Panel(resultRoot, "Rule", new Vector2(0, 83), new Vector2(620, 3), Cinnabar);
        resultYield = Label(resultRoot, "", new Vector2(-500, 26), new Vector2(1000, 70), 38, Ink);
        resultNext = Label(resultRoot, "", new Vector2(-500, -172), new Vector2(1000, 48), 26, Ink);
        resultYield.rectTransform.pivot = new Vector2(.5f, .5f);
        resultYield.rectTransform.anchoredPosition = new Vector2(0, 26);
        resultYield.alignment = resultNext.alignment = TextAnchor.MiddleCenter;
        done = Choice("完成", -185, Cinnabar);
        again = Choice("再处理一根", 185, BambooGreen);

        Image Choice(string title, float x, Color color)
        {
            var button = Panel(resultRoot, title, new Vector2(x, -84), new Vector2(330, 84), color);
            Label(button.transform, title, new Vector2(-165, 0), button.rectTransform.sizeDelta, 31, Cream).alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }

    CanvasGroup workGroup;
    bool awaitingRelease;
    BambooBenchGraphic bench;
    BambooToolGraphic knife;
    bool brassKnife;
    bool nearDanger;
    bool lessonDemo, lessonPupil, approachingKnot, pupilHeard;
    bool quickPulling;
    int meterValue = -1, meterMode = -1;
    int lastPeelAtRevision = -1;
    string peelDirection = "";
    float nextKnock;
    bool readyToRelease;
    Text workHint, amount;
    RectTransform meter, notice;
    float amountStart;
    BambooCraftProgress.Step shownStep;
    Outline actionOutline;
    Text stage, stats, prompt, action, speedLabel;
    readonly Text[] processLabels = new Text[4];
    readonly RectTransform[] processMarks = new RectTransform[4];
    AudioSource scrapeSource, cutSource;
    bool scrapingAudioActive;
    AudioClip scrapeClip, scrapeDamageClip, drawingClip, cutClip, metalClip, liftClip, chimeClip;
    readonly BambooToolGraphic[] peel = new BambooToolGraphic[16];
    readonly Vector2[] peelStart = new Vector2[16];
    readonly float[] peelAge = new float[16];
    int nextPeel, lastRevision = -1, lastRaw = -1;
    int? lastSpotted;
    float lastPeelTime;
    int lastFeedbackSerial, seenGates, seenDraws, seenDamage;
    bool knifeFast;
    float scarUntil;
    bool lastFeeding;

    float nextFinishingTextTime;
    BambooCraftProgress.Step lastFinishingStep;
    public RectTransform SurfaceRect => surface.rectTransform;
    public RectTransform KnifeRect => blade;
    internal BambooSurfaceGraphic.Stock PointAtStock(Vector2 screen) => surface.PointAtStock(screen);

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
        leaveHint = Label(root, "Esc  返回工坊", new Vector2(486, 329), new Vector2(224, 48), 24, Ink);
        string[] names = { "01  劈竹", "02  剐青", "03  剑门", "04  抽丝" };
        for (int i = 0; i < 4; i++) {
            float x = -663 + i * 363;
            processLabels[i] = Label(root, names[i], new Vector2(x, 249 + (i % 2 == 0 ? 0 : 3)), new Vector2(218, 43), 29, Ink);
            processMarks[i] = Panel(root, "ActiveInkStroke", new Vector2(x, 222), new Vector2(146, 4), new Color(.28f,.44f,.35f)).rectTransform;
            processMarks[i].pivot = new Vector2(0,.5f);
        }
        Paper(root, "BambooWorkmat", new Vector2(0, -79), new Vector2(1410, 558), BambooPaperGraphic.Material.Workmat);
        var viewport = new GameObject("WorkAreaClip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(root, false);
        viewport.anchoredPosition = new Vector2(0, -79);
        viewport.sizeDelta = new Vector2(1404, 550);
        workRoot = new GameObject("MovingWorkContent", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        workRoot.SetParent(viewport, false);
        workRoot.anchoredPosition = new Vector2(0, 79);
        workRoot.sizeDelta = root.sizeDelta;
        workGroup = workRoot.GetComponent<CanvasGroup>();
        stage = Label(workRoot, "", new Vector2(-650, 170), new Vector2(985, 60), 38, Ink);
        var backdropGo = new GameObject("MountainWindow", typeof(RectTransform));
        backdropGo.transform.SetParent(workRoot, false);
        bench = backdropGo.AddComponent<BambooBenchGraphic>();
        bench.raycastTarget = false;
        bench.rectTransform.anchoredPosition = new Vector2(0, -96);
        bench.rectTransform.sizeDelta = new Vector2(1334, 342);
        var surfaceGo = new GameObject("BambooSurface", typeof(RectTransform));
        surfaceGo.transform.SetParent(workRoot, false);
        surface = surfaceGo.AddComponent<BambooSurfaceGraphic>();
        surface.raycastTarget = false;
        surface.Progress = model;
        surface.rectTransform.anchoredPosition = new Vector2(0, -96);
        surface.rectTransform.sizeDelta = new Vector2(1250, 216);
        workHint = Label(workRoot, "", new Vector2(-650, -308), new Vector2(985, 45), 25, Ink);
        var field = new GameObject("BladeWindow", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        field.SetParent(workRoot, false);
        field.anchoredPosition = new Vector2(0, -96);
        field.sizeDelta = new Vector2(1334, 342);
        var finishingGo = new GameObject("BambooFinishingSurface", typeof(RectTransform));
        finishingGo.transform.SetParent(field, false);
        finishingSurface = finishingGo.AddComponent<BambooFinishingGraphic>();
        finishingSurface.Progress = model;
        finishingSurface.raycastTarget = false;
        finishingSurface.rectTransform.sizeDelta = field.sizeDelta;

        meter = Panel(workRoot, "工序进度", new Vector2(510, 136), new Vector2(270, 66), Color.clear).rectTransform;
        stats = Label(meter, "", new Vector2(-128, 11), new Vector2(256, 40), 26, Ink);
        stats.alignment = TextAnchor.MiddleRight;
        Panel(meter, "ProgressTrack", new Vector2(0, -16), new Vector2(256, 9), new Color(.45f, .35f, .21f, .35f));
        coverageFill = Panel(meter, "ProgressFill", new Vector2(-128, -16), new Vector2(256, 9), new Color(.18f, .37f, .27f)).rectTransform;
        coverageFill.pivot = new Vector2(0, .5f);
        speedLabel = Label(workRoot, "", new Vector2(-273, -308), new Vector2(545, 50), 26, Cinnabar);
        speedLabel.alignment = TextAnchor.MiddleCenter;
        // A scraper rests next to the strip; during a drag its blade follows the cursor.
        knife = ToolGraphic(workRoot, "Scraper", new Vector2(210, 140));
        blade = knife.rectTransform;
        ParkKnife();
        basketRoot = new GameObject("BasketGroup", typeof(RectTransform)).GetComponent<RectTransform>();
        basketRoot.SetParent(root, false);
        Paper(basketRoot, "竹青篓", new Vector2(564, -303), new Vector2(160, 78), BambooPaperGraphic.Material.Basket);
        prompt = Label(workRoot, "", new Vector2(-410, -307), new Vector2(820, 50), 25, Ink);
        prompt.alignment = TextAnchor.MiddleCenter;
        action = Label(workRoot, "", new Vector2(-350, 122), new Vector2(700, 68), 28, Ink);
        action.alignment = TextAnchor.MiddleCenter;
        actionOutline = action.gameObject.AddComponent<Outline>();
        actionOutline.effectColor = new Color32(49, 30, 16, 235);
        actionOutline.effectDistance = new Vector2(2, -2);
        actionOutline.enabled = false;
        amount = Label(root, "", new Vector2(0, 325), new Vector2(800, 74), 38, new Color(.16f,.37f,.25f));
        amount.rectTransform.pivot = new Vector2(.5f, .5f);
        amount.alignment = TextAnchor.MiddleCenter;
        amount.fontStyle = FontStyle.Bold;
        amount.enabled = false;
        for (int i = 0; i < peel.Length; i++)
        {
            peel[i] = ToolGraphic(root, "BambooPeeling", new Vector2(40, 24));
            peel[i].gameObject.SetActive(false);
            peelAge[i] = 1;
        }
        notice = Panel(root, "初次剐青", new Vector2(0, -82), new Vector2(1200, 124), new Color32(30,48,42,246)).rectTransform;
        Panel(notice, "金线", new Vector2(0, 58), new Vector2(1180, 2), new Color32(207,167,104,210));
        var tip = Label(notice, "竹节处要慢些，剐得太快会留下划痕。残次竹片会降低成品售价。",
            new Vector2(-584, 10), new Vector2(1168, 58), 32, Cream);
        tip.alignment = TextAnchor.MiddleCenter;
        Label(notice, "点击继续", new Vector2(-72, -34), new Vector2(144, 32), 21, new Color32(244,203,131,255)).alignment = TextAnchor.MiddleCenter;
        notice.gameObject.SetActive(false);
        BuildResult();
        scrapeSource = gameObject.AddComponent<AudioSource>();
        cutSource = gameObject.AddComponent<AudioSource>();
        scrapeSource.playOnAwake = cutSource.playOnAwake = false;
        scrapeSource.spatialBlend = cutSource.spatialBlend = 0f;
        scrapeSource.loop = true;
        drawingClip = MakeSound("BambooScrape", 0.4f);
        scrapeClip = Resources.Load<AudioClip>(ScrapeAudioPath);
        if (scrapeClip == null) scrapeClip = drawingClip;
        scrapeDamageClip = Resources.Load<AudioClip>(ScrapeDamageAudioPath);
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
        StopScrapingAudio();
        shownStep = progress.Stage;
        amount.enabled = false;
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        seenGates = progress.GatesCompleted;
        seenDraws = progress.DrawingGroupsCompleted;
        seenDamage = progress.Damage;
        knifeFast = false;
        scarUntil = nextKnock = 0;
        nearDanger = readyToRelease = quickPulling = false;
        resultStarted = -1f;
        meterMode = meterValue = -1;
        lastPeelAtRevision = -1;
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
        if (progress.IsFinishingStage) { StopScrapingAudio(); return; }
        bool onBamboo = ScreenToSurface(screen, out Vector2 point);
        bool scraping = held && progress.Stage == BambooCraftProgress.Step.Scraping && onBamboo;
        if (scraping)
        {
            // Start once per contact. Brief pauses in mouse movement must not restart the loop.
            if (!scrapingAudioActive || scrapeSource.clip != scrapeClip)
            {
                scrapeSource.Stop();
                scrapeSource.clip = scrapeClip;
                scrapeSource.pitch = 1f;
                scrapeSource.volume = 0;
                scrapeSource.Play();
                scrapingAudioActive = true;
            }
            // Keep the clip in phase, but let a resting blade fall silent.
            float moving = Mathf.InverseLerp(.01f, .42f, speed);
            float volume = moving * (removedCells > 0 ? .28f : .09f);
            scrapeSource.volume = Mathf.MoveTowards(scrapeSource.volume, volume, Time.unscaledDeltaTime * 3.6f);
            scrapeSource.pitch = .89f + .24f * Mathf.Clamp01(speed / BambooCraftProgress.SafeNodeSpeed);
        }
        else StopScrapingAudio();
        if (held && RectTransformUtility.ScreenPointToLocalPointInRectangle(workRoot, screen, null, out Vector2 local))
        {
            blade.anchoredPosition = local;
            blade.localRotation = Quaternion.identity;
        }
        else ParkKnife();

        bool nick = progress.Damage > seenDamage;
        bool clean = surface.Touch(point, held, nick, removedCells > 0);
        if (progress.CanFinishSplit && !readyToRelease)
            cutSource.PlayOneShot(chimeClip, .37f);
        else if (clean && progress.Stage == BambooCraftProgress.Step.Splitting && Time.unscaledTime >= nextKnock)
        {
            cutSource.PlayOneShot(liftClip, .48f);
            nextKnock = Time.unscaledTime + .075f;
        }
        readyToRelease = progress.CanFinishSplit;
        if (nick)
        {
            scarUntil = Time.unscaledTime + .43f;
            bool recordedDamage = progress.Stage == BambooCraftProgress.Step.Scraping && scrapeDamageClip != null;
            cutSource.PlayOneShot(recordedDamage ? scrapeDamageClip : metalClip, recordedDamage ? .68f : .23f);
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

    void StopScrapingAudio()
    {
        bool wasActive = scrapingAudioActive;
        scrapingAudioActive = false;
        if (scrapeSource != null && (wasActive || scrapeSource.isPlaying)) scrapeSource.Stop();
    }

    void ShowKnifeSpeed()
    {
        bool damaged = Time.unscaledTime < scarUntil;
        speedLabel.color = Cinnabar;
        if (damaged || knifeFast)
        {
            speedLabel.text = damaged ? "竹节划伤，收一点力" : "过竹节时放慢";
            return;
        }
        speedLabel.color = Ink;
        if (lessonPupil) { speedLabel.text = ""; return; }
        if (progress.Coverage >= .90f && progress.Coverage < 1)
        {
            if (lastPeelAtRevision != progress.Revision)
            {
                peelDirection = FindLastPeel();
                lastPeelAtRevision = progress.Revision;
            }
            speedLabel.text = peelDirection;
        }
        else if (progress.LayBladeFlat && progress.Coverage < .28f)
            speedLabel.text = "竹片劈得匀，这回能刮得更宽";
        else if (progress.Coverage == 0 && !firstBatch && !lessonDemo)
            speedLabel.text = "按住左键刮青，过竹节时放慢";
        else speedLabel.text = "";
    }

    string FindLastPeel()
    {
        // Point to real uncut skin. Never fill the grid for the player.
        for (int row = 0; row < BambooCraftProgress.Rows; row++)
        for (int column = 0; column < BambooCraftProgress.Columns; column++)
        {
            if (progress.IsRemoved(column, row)) continue;
            if (row >= 8) return column < 26 ? "左上还有竹青" : column < 54 ? "上沿还有竹青" : "右上还有竹青";
            if (row <= 3) return column < 26 ? "左下还有竹青" : column < 54 ? "下沿还有竹青" : "右下还有竹青";
            return column < 26 ? "左边还有竹青" : column < 54 ? "中间还有竹青" : "右边还有竹青";
        }
        return "";
    }

    internal void ScrapeNotice(bool show)
    {
        if (notice.gameObject.activeSelf == show) return;
        notice.gameObject.SetActive(show);
        action.enabled = !show;
        blade.gameObject.SetActive(!show && progress.Stage == BambooCraftProgress.Step.Scraping);
    }

    void ShowYield(BambooCraftProgress.Step step)
    {
        if (shownStep == step) return;
        shownStep = step;
        int rejects = progress.BatchRejects;
        string text = step switch
        {
            BambooCraftProgress.Step.Splitting => progress.IsSpottedBatch ? "斑竹 −1" : "青竹 −1",
            BambooCraftProgress.Step.RoughReady => progress.CanStack ? "刀口齐 · 四片合刮" : $"+{BambooCraftProgress.PiecesPerBatch} 粗竹片",
            BambooCraftProgress.Step.BatchFinished => $"+{BambooCraftProgress.PiecesPerBatch - rejects} 精竹片" +
                (rejects > 0 ? $"    残次片 +{rejects}" : ""),
            BambooCraftProgress.Step.GateResult => progress.Message,
            _ => null
        };
        if (text == null) return;
        amount.text = text;
        amountStart = Time.unscaledTime;
        amount.enabled = true;
        AnimateYield();
    }

    void AnimateYield()
    {
        if (!amount.enabled) return;
        float age = Time.unscaledTime - amountStart;
        float pulse = Mathf.Clamp01(age / .24f);
        float alpha = Mathf.Clamp01((1.62f - age) / .29f);
        amount.rectTransform.localScale = Vector3.one * (.8f + pulse * .2f + .18f * Mathf.Sin(pulse * Mathf.PI));
        amount.rectTransform.anchoredPosition = new Vector2(0, 312 + 18 * pulse + 12 * (1 - alpha));
        amount.color = new Color(.14f, .34f, .23f, alpha);
        amount.enabled = alpha > 0;
    }

    public void PlaySplit()
    {
        surface.PlaySplit();
        cutSource.PlayOneShot(cutClip, .60f);
    }

    void ParkKnife()
    {
        blade.anchoredPosition = new Vector2(514, -173);
        blade.localRotation = Quaternion.Euler(0, 0, -33);
    }

    internal Vector2 FeedPosition(Vector2 screen)
    {
        var rect = finishingSurface.rectTransform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,null,out var local);
        var area = rect.rect;
        return new Vector2((local.x-area.xMin)/area.width, (local.y-area.yMin)/area.height);
    }

    public void FinishingInput(bool pulling)
    {
        scrapingAudioActive = false;
        bool active = pulling && progress.Stage == BambooCraftProgress.Step.Drawing && !progress.DrawNeedsRelease;
        finishingSurface.Pulling = active;
        bool alarm = progress.Stage == BambooCraftProgress.Step.Drawing && progress.DangerWarning;
        if (alarm && !nearDanger) cutSource.PlayOneShot(liftClip, .46f);
        nearDanger = alarm;
        bool gliding = active && progress.QuickPull;
        if (gliding && !quickPulling && Time.unscaledTime >= nextKnock)
        {
            cutSource.PlayOneShot(chimeClip, .25f);
            nextKnock = Time.unscaledTime + .28f;
        }
        quickPulling = gliding;
        if (active)
        {
            if (scrapeSource.clip != drawingClip)
            {
                scrapeSource.Stop();
                scrapeSource.clip = drawingClip;
            }
            scrapeSource.volume = gliding ? .105f : .078f;
            scrapeSource.pitch = (gliding ? .92f : .75f) + progress.Tension * .35f;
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
        workRoot.anchoredPosition = new Vector2(offset, 79);
        workGroup.alpha = alpha;
        if (awaitingRelease == waitForRelease) return;
        awaitingRelease = waitForRelease;
        nextFinishingTextTime = 0;
        lastRevision = -1;
        Refresh();
    }

    bool firstBatch, guideGate, guideDraw, drawRelease;

    internal void SetLesson(bool demo, bool pupil, bool nearingKnot, bool warned)
    {
        lessonDemo = demo;
        lessonPupil = pupil;
        approachingKnot = nearingKnot;
        pupilHeard = warned;
        lastRevision = -1;
    }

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
        bool complete = step == BambooCraftProgress.Step.CraftFinished;
        leaveHint.enabled = !complete;
        resultRoot.gameObject.SetActive(complete);
        workRoot.gameObject.SetActive(!complete);
        if (complete)
        {
            amount.enabled = false;
            if (resultStarted < 0) resultStarted = Time.unscaledTime;
            resultYield.text = $"竹丝 +{BambooCraftProgress.ThreadsPerBatch - progress.BatchRejects}    残丝 +{progress.BatchRejects}";
            bool available = raw > 0 || spotted is > 0;
            again.color = available ? BambooGreen : new Color32(115, 117, 106, 255);
            resultNext.text = progress.TotalThreads < BambooCraftProgress.ThreadsPerBatch ? "凑齐 100 根竹丝就能编帘"
                : progress.BatchRejects == 0 ? "这一束齐了，去编帘台按 E" : "残丝也能编帘，交单时会折价";
        }
        else resultStarted = -1f;
        ShowYield(step);
        if (progress.IsFinishingStage)
        {
            finishingSurface.SetVerticesDirty();
            bool activeGuide = (guideGate && step == BambooCraftProgress.Step.GatePassing) ||
                (guideDraw && step == BambooCraftProgress.Step.Drawing);
            if (!activeGuide && lastFinishingStep == step && lastFeeding == progress.Feeding && Time.unscaledTime < nextFinishingTextTime)
                return;
            lastFeeding = progress.Feeding;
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
        bench.gameObject.SetActive(!waiting);
        bench.SetFinishing(finishing, progress.IsGateStage);
        if (waiting) surface.Offer(raw > 0, spotted is > 0);
        surface.gameObject.SetActive(!finishing);
        finishingSurface.gameObject.SetActive(finishing && !complete);
        basketRoot.gameObject.SetActive(step == BambooCraftProgress.Step.Scraping || step == BambooCraftProgress.Step.StripFinished);
        bool scraping = step == BambooCraftProgress.Step.Scraping;
        bool measuring = scraping || progress.IsGateStage || step == BambooCraftProgress.Step.Drawing;
        meter.gameObject.SetActive(measuring);
        if (measuring)
        {
            float fraction = scraping ? progress.Coverage : progress.IsGateStage
                ? progress.FeedProgress : progress.DrawProgress;
            int value = Mathf.FloorToInt(fraction * 100);
            if (meterMode != active || meterValue != value)
            {
                stats.text = (scraping ? "刮净  " : progress.IsGateStage ? "压平  " : "抽丝  ") + value + "%";
                meterMode = active;
                meterValue = value;
            }
            coverageFill.sizeDelta = new Vector2(256 * Mathf.Clamp01(fraction), 9);
        }
        blade.gameObject.SetActive(!notice.gameObject.activeSelf && !waiting && !finishing && !BambooCraftFlow.CanContinue(step));
        if (blade.gameObject.activeSelf)
            knife.SetKnife(step == BambooCraftProgress.Step.Splitting, brassKnife, knifeFast ||
                Time.unscaledTime < scarUntil || (progress.SplittingStroke && !progress.SplitOnTrack));
        speedLabel.text = "";
        speedLabel.color = Cinnabar;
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
            stage.text = waiting ? "放置竹材" : splitting ? (result ? "劈竹完成" : progress.IsSpottedBatch ? "横向划开斑竹" : "横向划开青竹")
                : lessonPupil ? "艾琳试刀" : lessonDemo ? "示范剐青" : result ? "剐青完成" : "刮净竹青";
            workHint.text = scraping && rounds > 1 && !lessonPupil ? (round == 1 ? "第 1 / 2 轮" : "第 2 / 2 轮") : "";
            if (scraping)
            {
                if (progress.CanStack && !result) workHint.text = "四片合刮";
                ShowKnifeSpeed();
            }
            else if (step == BambooCraftProgress.Step.Splitting)
            {
                if (progress.LastSplitMiss != BambooCraftProgress.SplitMiss.None)
                    speedLabel.text = progress.SplitCorrection;
                else if (progress.SplittingStroke && !progress.SplitOnTrack) speedLabel.text = "刀口往中间收";
                else if (!progress.SplittingStroke)
                {
                    speedLabel.color = Ink;
                    speedLabel.text = progress.TiedEnd != 0 ? "从红绳这头劈直，四片能合刮" :
                    firstBatch ? "顺着亮线劈直，剐青更省力" : "从一头按住左键，沿竹纹劈开";
                }
            }
            prompt.text = waiting ? (progress.Message == "没有完整青竹，请先到竹林采集" ? "青竹不足，请先采竹" : progress.Message == "背包没有斑竹" ? "斑竹不足，可到集市购买" : "")
                : "";
            action.text = waiting ? (spotted is > 0 ? raw > 0 ? "按空格放青竹    按 V 放斑竹" : "按 V 放斑竹"
                : raw > 0 ? "按空格放青竹" : "还缺一根竹材") : "";
            if (waiting && prompt.text.Length == 0)
                prompt.text = spotted is > 0 ? "整张帘用斑竹，订单基准价翻倍"
                    : raw > 0 ? "一根竹，抽出一张帘的 100 根丝" : "按 Esc 返回，去竹林采青竹";
        }
        if (BambooCraftFlow.CanContinue(step))
        {
            prompt.text = "";
            action.text = "";
        }
        if (step == BambooCraftProgress.Step.CraftFinished) firstBatch = false;
        surface.GuideSplit = firstBatch && !awaitingRelease;
        bool coaching = guideGate && step == BambooCraftProgress.Step.GatePassing && progress.GatesCompleted == 0;
        bool drawingGuide = guideDraw &&
            (step == BambooCraftProgress.Step.DrawingReady || step == BambooCraftProgress.Step.Drawing);
        bool drawingActive = guideDraw && step == BambooCraftProgress.Step.Drawing;
        finishingSurface.Guided = coaching || drawingActive;
        action.rectTransform.anchoredPosition = new Vector2(-350, waiting ? -79 : 122);
        if (waiting && (raw > 0 || spotted is > 0)) action.rectTransform.anchoredPosition = new Vector2(-350, 103);
        action.enabled = !notice.gameObject.activeSelf;
        action.transform.SetAsLastSibling();
        action.color = Ink;
        actionOutline.enabled = false;
        action.fontStyle = FontStyle.Normal;
        action.fontSize = 28;
        if ((lessonDemo || lessonPupil || coaching || drawingGuide || (firstBatch && !progress.IsFinishingStage)) && !awaitingRelease)
        {
            string cue = step switch
            {
                BambooCraftProgress.Step.Scraping when lessonDemo => progress.Coverage < .25f ? "按住左键，刮给艾琳看" : "",
                BambooCraftProgress.Step.Scraping when lessonPupil => approachingKnot ?
                    (pupilHeard ? "「慢些，前面是竹节」" : "按空格，提醒艾琳慢些") :
                    (pupilHeard ? "艾琳：这样就不跳刀了！" : "艾琳：哎，刀尖跳了一下。"),
                BambooCraftProgress.Step.Splitting => !progress.SplittingStroke ? "在亮点按住左键" :
                    !progress.SplitOnTrack ? "松开左键" : progress.CanFinishSplit ? "松开左键" :
                    progress.SplitStart < .5f ? "向右拖动 →" : "← 向左拖动",
                BambooCraftProgress.Step.Scraping when progress.ScrapingRoundsCompleted == 0 && progress.Coverage < .25f
                    => "按住左键  来回刮",
                BambooCraftProgress.Step.GatePassing when progress.GatesCompleted == 0 && !progress.Feeding => "左键按住竹条向右推，一遍压平",
                BambooCraftProgress.Step.DrawingReady when drawingGuide => "按空格开始抽丝",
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
        if (awaitingRelease && !complete)
        {
            prompt.text = speedLabel.text = "";
            action.text = step == BambooCraftProgress.Step.Drawing ? "先松开按键，再按住空格抽丝"
                : progress.IsGateStage ? "先松手，再向右推" : "松开按键再继续";
        }
    }

    void RefreshFinishing()
    {
        var step = progress.Stage;
        action.text = prompt.text = workHint.text = "";
        if (progress.IsGateStage)
        {
            stage.text = "过剑门";
            if (step == BambooCraftProgress.Step.GateResult) return;
            if (progress.Slipping)
                speedLabel.text = progress.PieceY > .5f ? "手放低些" : "手抬高些";
            else if (!progress.Feeding)
                prompt.text = guideGate && progress.GatesCompleted == 0 ? "也可按住右方向键送篾" :
                    "左键向右平推，或按住右方向键";
            else if (progress.GateDamaged)
                prompt.text = "竹边起毛了，贴平再推";
            return;
        }
        stage.text = "抽丝";
        if (step != BambooCraftProgress.Step.Drawing) return;
        if (progress.DrawingPassCount > 1)
            workHint.text = progress.DrawingGroupsCompleted == 0 ? "第 1 / 2 轮" : "第 2 / 2 轮";
        if (guideDraw)
        {
            if (drawRelease) prompt.text = "松开空格，等指针回落再拉";
            return;
        }
        float limit = progress.DangerActive || progress.DangerWarning ? progress.DangerMin : BambooCraftProgress.MaximumSafeTension;
        prompt.text = progress.DrawNeedsRelease ? "松开空格，等张力回落" :
            progress.FrayProgress > .01f ? "丝要断了，快松手" :
            progress.Tension >= limit - .09f ? "松开空格，让丝回松" :
            quickPulling ? "收得顺" :
            progress.DrawProgress == 0 ? "按住空格抽丝，松手降张力" :
            progress.Tension < .48f && !finishingSurface.Pulling ? "按住空格抽丝，红纹前松手" :
            progress.DangerWarning || progress.DangerActive ? "到红纹前松手" : "";
    }

    void ImpactFeedback()
    {
        bool newContact = progress.FinishingFeedbackSerial != lastFeedbackSerial;
        lastFeedbackSerial = progress.FinishingFeedbackSerial;
        if (progress.IsGateStage && progress.GatesCompleted > seenGates)
        {
            if (progress.GateDamaged)
                cutSource.PlayOneShot(cutClip, .36f);
            else if (progress.Stage == BambooCraftProgress.Step.GateResult)
                cutSource.PlayOneShot(chimeClip, .29f);
            else if (seenGates == 0) cutSource.PlayOneShot(liftClip, .18f);
            nextFinishingTextTime = 0;
        }
        seenGates = progress.GatesCompleted;
        if (newContact && !progress.IsGateStage)
        {
            cutSource.PlayOneShot(metalClip, .33f);
            nextFinishingTextTime = 0;
        }
        if (progress.DrawingGroupsCompleted > seenDraws)
            cutSource.PlayOneShot(chimeClip, .42f);
        seenDraws = progress.DrawingGroupsCompleted;
    }

    void Update()
    {
        AnimateYield();
        ImpactFeedback();
        Refresh();
        if (resultStarted >= 0)
        {
            float t = HandbookInk.ReduceMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - resultStarted) / .29f);
            resultYield.rectTransform.localScale = Vector3.one * (.88f + .12f * t + .10f * Mathf.Sin(t * Mathf.PI));
            resultYield.rectTransform.anchoredPosition = new Vector2(0, 26 - 19 * (1 - t) * (1 - t));
        }
        for (int i = 0; i < peel.Length; i++)
        {
            if (peelAge[i] >= 1 || peel[i] == null) continue;
            peelAge[i] += Time.unscaledDeltaTime * 1.93f;
            float t = Mathf.Clamp01(peelAge[i]);
            var end = new Vector2(530 + (i * 17) % 69, -298);
            Vector2 arc = new Vector2(320, -241 - i % 4 * 7);
            Vector2 middle = Vector2.Lerp(peelStart[i], arc, t) + Vector2.up * Mathf.Sin(t * Mathf.PI) * (37 + i * 3);
            peel[i].rectTransform.anchoredPosition = Vector2.Lerp(middle, Vector2.Lerp(arc, end, t), t);
            peel[i].rectTransform.localRotation = Quaternion.Euler(0, 0, t * 280 + i * 17);
            peel[i].rectTransform.localScale = Vector3.one * (1 - t * t * .8f);
            if (t >= 1) peel[i].gameObject.SetActive(false);
        }
    }

    void OnDisable()
    {
        StopScrapingAudio();
        if (cutSource != null) cutSource.Stop();
        for (int i = 0; i < peel.Length; i++)
        {
            peelAge[i] = 1;
            if (peel[i] != null) peel[i].gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        // Imported clips are shared Unity assets; only generated clips belong to this view.
        if (drawingClip != null) Destroy(drawingClip);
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
