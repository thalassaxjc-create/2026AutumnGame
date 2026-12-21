using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>主线的场景接线、时间推进、任务指引与统一背包 HUD。</summary>
public sealed class WorkshopOrderGuide : MonoBehaviour
{
    const float NightTraderHighlightSeconds = 6f;
    const int QuestTextSize = 30;
    static readonly Color32 MainQuestColor = new(238, 133, 54, 255);
    static readonly Color32 SideQuestColor = new(255, 255, 255, 255);
    static readonly Color32 NightTraderArrivalColor = new(119, 79, 38, 246);
    static readonly Color32 NightTraderHintColor = new(47, 35, 27, 226);

    Transform elder;
    Transform uncle;
    WorkshopComputer computer;
    Transform firstPaper;
    BambooWorkbench bamboo;
    WeavingStationTrigger weaving;
    LacquerStationTrigger lacquer;
    DryingStationTrigger drying;
    PatternStationTrigger pattern;
    VermilionTrimStation trim;
    WorkshopDayOverlay dayOverlay;
    ChopableBamboo forestTarget;
    Camera sceneCamera;
    Text task;
    WorkshopHudV2 hudView;
    Text news;
    float newsUntil;
    Text teaHint;
    Text collectorHint;
    Image nightTraderHint;
    Text marker;
    float nightTraderHighlightUntil;

#if UNITY_EDITOR
    public const string DayThreeRecordingKey = "AutumnGame.Recording.DayThree";
    internal static bool DayThreeRecordingRequested => UnityEditor.SessionState.GetBool(DayThreeRecordingKey, false);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SetRecordingSpawn()
    {
        if (SegmentPractice.Requested) SegmentPractice.Initialize();
        else if (DayThreeRecordingRequested)
            SceneTransitionState.PendingSpawnId = SceneTransitionState.SpawnHomeExteriorEast;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        WorkshopOrder.Current = null;
    }

    // 室内独立预览保持可用；第一次进入村庄时才开启完整游戏。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    internal static void StartStory()
    {
        if (WorkshopPracticeMode.Enabled)
            return;
#if UNITY_EDITOR
        if (!SegmentPractice.Active && UnityEditor.SessionState.GetBool("BambooHarvest.StartPreview", false))
            return;
#endif
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || GamePersistence.GameSessionBootstrap.IsSwitching)
            return;

        if (WorkshopOrder.Current == null)
        {
#if UNITY_EDITOR
            if (SegmentPractice.Active) return;
#endif
            if (scene.name != SceneTransitionState.WorldSceneName)
                return;
            var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
            if (settings == null)
            {
                Debug.LogError("找不到 WorkshopOrderSettings 订单配置。");
                return;
            }
#if UNITY_EDITOR
            if (DayThreeRecordingRequested)
            {
                WorkshopInventory.StartFirstDay();
                UnityEditor.SessionState.EraseBool(DayThreeRecordingKey);
                WorkshopOrder.Current = WorkshopOrder.StartDayThreeRecording(settings);
                GamePersistence.GameSessionBootstrap.AdoptLegacyRecording();
            }
            else
#endif
            {
                WorkshopOrder.Current = GamePersistence.GameSessionBootstrap.InitializeLegacyNewGame(settings);
            }
        }

        AttachSessionScene(scene);
    }

    internal static void AttachSessionScene(Scene scene, bool openingAlreadyShown = false)
    {
        if (scene.path != SceneTransitionState.WorldScenePath && scene.path != SceneTransitionState.WorkshopScenePath &&
            scene.path != SceneTransitionState.HomeScenePath) return;
        foreach (var existing in FindObjectsByType<WorkshopOrderGuide>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (existing.gameObject.scene == scene) return;
        var root = new GameObject("主线订单引导", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(root, scene);
        var guide = root.AddComponent<WorkshopOrderGuide>();
        guide.Configure(scene, openingAlreadyShown);
#if UNITY_EDITOR
        SegmentPractice.OnGuideReady(guide);
#endif
    }

    void Configure(Scene scene, bool openingAlreadyShown)
    {
        sceneCamera = Camera.main;
        gameObject.AddComponent<VillageAtmosphere>();
        ConfigureCanvas();
        WorkshopStoryUI.EnsureEventSystem(transform);
        BuildHud();
        WorkshopOrder order = WorkshopOrder.Current;
        dayOverlay = gameObject.AddComponent<WorkshopDayOverlay>();
        dayOverlay.Build(order);
        var journal = gameObject.AddComponent<WorkshopJournalView>();
        journal.Build(order.Journal);
        hudView = gameObject.AddComponent<WorkshopHudV2>();
        hudView.Build(dayOverlay, journal.OpenBook);

        if (scene.name == SceneTransitionState.WorldSceneName)
        {
            NorthStreetDialogue.Populate(order);
            elder = ConfigureDialogue("村口大爷", WorkshopOrder.Phase.Village,
                new[] { "村口大爷：哟，大学生回来啦？你舅舅最近可是接到了政府的支持款，非遗传承人有指望咯！",
                    "村口大爷：过桥下长阶，沿石路往南。到<color=#FFD589>南街往西拐</color>，进院就能见到你舅舅。" },
                new[] { "我就是回来休息一下", "我回来看看舅舅需要帮忙不" });

            uncle = ConfigureDialogue("舅舅", WorkshopOrder.Phase.Home, UncleLines(order.Days),
                null, true,
                UncleCasualLine(order.Days));

            if (uncle != null)
            {
                if (order.IsTeachingDay)
                    uncle.GetComponent<TemporaryDialogueEntryPoint>().EnableLessonDebrief();
                CreateCompanions(uncle, order.Days);
                if (order.Days >= 4)
                    CreateCustomer(uncle, order.Days);
                var guide = uncle.GetComponentInParent<VillageWayfinding>();
                if (guide) guide.Bind((RectTransform)transform, sceneCamera, uncle);
                // Only the people sharing this courtyard compete for the same E press.
                NpcDialogueInteraction.ShareConversationArea(
                    uncle.GetComponent<NpcDialogueInteraction>(),
                    GameObject.Find("小皮")?.GetComponent<NpcDialogueInteraction>(),
                    GameObject.Find("小白")?.GetComponent<NpcDialogueInteraction>(),
                    order.Days >= 4 ? GameObject.Find(order.IsTeachingDay ? "艾琳" : "老周")
                        ?.GetComponent<NpcDialogueInteraction>() : null);
            }
            ConfigureForestTarget();

            if (order.CurrentPhase == WorkshopOrder.Phase.Opening)
            {
                if (openingAlreadyShown) order.CompleteOpening();
                else gameObject.AddComponent<OpeningSequence>().Begin(order);
            }
            else if (!GamePersistence.GameSessionBootstrap.IsRestoring)
                dayOverlay.ShowMorning();
        }
        else if (scene.name == SceneTransitionState.WorkshopSceneName)
        {
            computer = FindFirstObjectByType<WorkshopComputer>();
            bamboo = FindFirstObjectByType<BambooWorkbench>();
            weaving = FindFirstObjectByType<WeavingStationTrigger>();
            lacquer = FindFirstObjectByType<LacquerStationTrigger>();
            pattern = FindFirstObjectByType<PatternStationTrigger>();
            trim = FindFirstObjectByType<VermilionTrimStation>();
            BringAilinAlong(order);
            GameObject dryingPoint = GameObject.Find("DryingInteractionPoint");
            if (dryingPoint != null)
            {
                drying = dryingPoint.GetComponent<DryingStationTrigger>();
                if (drying == null)
                    drying = dryingPoint.AddComponent<DryingStationTrigger>();
            }
            else
                Debug.LogWarning("WorkshopScene 未找到 DryingInteractionPoint，无法开始阴干。", this);
        }
        else if (scene.name == SceneTransitionState.HomeSceneName)
            BringAilinAlong(order);
    }

    static void BringAilinAlong(WorkshopOrder order)
    {
        if (order.IsTeachingDay && order.LessonPrepared && !order.TaughtLesson.HasValue)
            AilinCompanion.JoinPlayer();
    }

    static string[] UncleLines(int day) => day switch
    {
        2 => new[]
        {
            "舅舅：纸坊要<color=#FFD589>龟纹帘、单丝路帘各一张</color>。样稿在工坊电脑的订单里。",
            "舅舅：左右键走梭。样稿写「下」就<color=#FFD589>按住空格</color>，写「上」就松开。",
            "舅舅：有阴干素帘就去纹样台选样。先做哪张都行，交帘前看清订单。",
        },
        3 => new[]
        {
            "舅舅：体验馆要<color=#FFD589>朱边青、深褐各一张</color>。朱边青包红边，深褐用浅竹黄帘面配靛蓝边。",
            "舅舅：从晾晒架收帘后拿到大漆台旁的上漆边台选样。推滚轮沿边走一圈，过角沿着弧线收边。",
            "小皮：我去把晾干的帘子拿来！"
        },
        4 => new[]
        {
            "舅舅：今天<color=#FFD589>一新两旧</color>。看完订单先做新帘，刷漆阴干后拿回院子。",
            "舅舅：老周要试捞。薄角跟着帘转就<color=#FFD589>拉平松边</color>，留在原处就<color=#FFD589>调夹架</color>。",
            "舅舅：试好再领两张旧帘，只修断线、翘边。分开算还是三张一起按样验，听你的。"
        },
        5 => new[]
        {
            "舅舅：艾琳大老远来，想亲手捞张纸。你去院里<color=#FFD589>挑张样帘</color>给她看吧。"
        },
        _ =>
                new[]
                {
                    "舅舅：咳咳……你回来得正好。我这身子骨，怕是做不了几年了。补助金、宅子和这门手艺，总得有人接。",
                    "舅舅：往后<color=#FFD589>五天</color>，你们三个每天接一样的单。交帘、赶集都算，<color=#FFD589>谁攒得最多</color>，谁就接我的班。",
                    "主角：三个……？",
                    "七坨：汪！",
                    "【主线任务开启：继承权争夺战】\n去工坊电脑接单，做<color=#FFD589>两张小号素帘</color>。\n收工时点左上角的时钟。"
                }
    };

    static string UncleCasualLine(int day) => day switch
    {
        1 => "舅舅：别急，阴干最忌心浮气躁。",
        4 => "舅舅：老周在院里等着你呢。",
        5 => "舅舅：艾琳从外乡来，想学咱们怎么捞纸。",
        _ => "舅舅：做完先对一对样稿，再去电脑上交单。"
    };

    void ConfigureCanvas()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 85;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
    }

    void BuildHud()
    {
        task = CreateLabel("任务提示", QuestTextSize, new Vector2(780, 58));
        task.alignment = TextAnchor.MiddleLeft;
        task.color = MainQuestColor;
        AnchorTopLeft(task.rectTransform, new Vector2(46, -145));

        news = CreateLabel("北街快报", 28, new Vector2(900,50));
        news.color = new Color32(255,229,165,255);
        news.rectTransform.anchorMin = news.rectTransform.anchorMax = new Vector2(.5f,.925f);
        news.enabled = false;
        teaHint = CreateLabel("茶摊支线提示", QuestTextSize, new Vector2(720, 44));
        teaHint.alignment = TextAnchor.MiddleLeft;
        teaHint.color = SideQuestColor;
        teaHint.text = "茶摊支线 · 过桥进北街，在黄布茶棚找王老板写告示";
        AnchorTopLeft(teaHint.rectTransform, new Vector2(46, -204));
        teaHint.enabled = false;

        collectorHint = CreateLabel("富商情报提示", QuestTextSize, new Vector2(760, 44));
        collectorHint.alignment = TextAnchor.MiddleLeft;
        collectorHint.color = SideQuestColor;
        AnchorTopLeft(collectorHint.rectTransform, new Vector2(46, -258));
        collectorHint.enabled = false;

        nightTraderHint = WorkshopStoryUI.Panel(transform, "夜间小贩提示", new Rect(1, 1, 0, 0), NightTraderHintColor);
        nightTraderHint.rectTransform.sizeDelta = new Vector2(650, 53);
        AnchorTopLeft(nightTraderHint.rectTransform, new Vector2(46, -312));
        WorkshopStoryUI.Label(nightTraderHint.transform, "提示文字", $"{WorkshopOrder.NightMarketOpeningHour:00}:00 · 黑衣小贩已到村口牌楼旁，按 E 交易",
            new Rect(.03f, .07f, .94f, .86f), QuestTextSize, SideQuestColor, TextAnchor.MiddleLeft, bold: true);
        nightTraderHint.gameObject.SetActive(false);

        marker = CreateLabel("当前目标", 54, new Vector2(64, 76));
        marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = Vector2.zero;
        marker.text = "!";
        WorkshopMarkerGraphic.Attach(marker, transform, false);
    }

    void Update()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        if (order == null)
            return;

        bool unobstructed = !GameFlowModalState.IsModalOpen && !SceneTransitionState.IsLoading;
        order.Tick(Time.unscaledDeltaTime, unobstructed);
    }

    void MountFirstPaper()
    {
        firstPaper = new GameObject("艾琳 · 第一张纸").transform;
        firstPaper.SetParent(computer.transform.root, true);
        firstPaper.position = new Vector3(-.5f, 2.1f, 9.33f);
        CreatePrimitivePart(firstPaper, PrimitiveType.Cube, "手抄宣纸", Vector3.zero,
            new Vector3(1.45f, 1.74f, .022f), WorkshopStoryUI.Paper);
        for (int i = -1; i <= 1; i += 2)
            CreatePrimitivePart(firstPaper, PrimitiveType.Cylinder, "卷轴", Vector3.up * (.87f * i),
                new Vector3(.085f, .86f, .085f), WorkshopStoryUI.Wood, new Vector3(0,0,90));
        CreatePrimitivePart(firstPaper, PrimitiveType.Cube, "村印", new Vector3(.45f,-.57f,-.02f),
            new Vector3(.29f,.29f,.022f), new Color32(177,55,32,255));
        for (int i = 0; i < 4; i++)
            CreatePrimitivePart(firstPaper, PrimitiveType.Cube, "印文",
                new Vector3(.39f + .12f * (i%2), -.51f - .12f * (i/2), -.035f),
                new Vector3(.078f, .085f, .012f), WorkshopStoryUI.Paper);
    }

    void LateUpdate()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        if (order == null)
            return;

        if (computer && !firstPaper && order.PaperLesson &&
            order.FirstPaperDestination == WorkshopOrder.PaperDestination.Workshop)
            MountFirstPaper();
        RefreshHud(order);
        bool unobstructed = !GameFlowModalState.IsModalOpen && !SceneTransitionState.IsLoading;
        dayOverlay.Refresh(unobstructed);
        unobstructed = (!GameFlowModalState.IsModalOpen || FeatureTutorialOverlay.IsShowing) && !SceneTransitionState.IsLoading;
        task.enabled = unobstructed;
        RefreshVillageHints(order, unobstructed);
        bool canRead = unobstructed && !FeatureTutorialOverlay.IsShowing;
        if (!canRead && Time.unscaledTime < newsUntil) newsUntil += Time.unscaledDeltaTime;
        if (canRead && Time.unscaledTime >= newsUntil && order.ReadStreetNews(out string bulletin))
        {
            news.text = bulletin;
            newsUntil = Time.unscaledTime + 5.5f;
        }
        news.enabled = canRead && Time.unscaledTime < newsUntil;

        Transform target = FindTarget(order);
        // Only the presentation adapter follows this target; the original availability/interaction logic stays below.
        var markerGraphic = marker.GetComponent<WorkshopMarkerGraphic>();
        if (markerGraphic != null) markerGraphic.SetTarget(target);
        marker.enabled = false;
        if (!unobstructed || target == null || sceneCamera == null)
            return;

        float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * .38f;
        Vector3 point = sceneCamera.WorldToScreenPoint(target.position + Vector3.up * (2.5f + bounce));
        if (point.z <= 0)
            return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, point, null, out Vector2 local);
        marker.rectTransform.anchoredPosition = local + ((RectTransform)transform).rect.size * .5f;
        marker.color = order.CurrentPhase == WorkshopOrder.Phase.NewOrder
            ? new Color32(227, 36, 36, 255) : new Color32(247, 85, 35, 255);
        marker.enabled = true;
    }

    void RefreshVillageHints(WorkshopOrder order, bool worldVisible)
    {
        teaHint.enabled = worldVisible && order.CanVisitTeaStall && order.TeaNoticeAccepted && !order.TeaNoticeCompleted;
        collectorHint.enabled = worldVisible && order.CanVisitTeaStall && (order.CollectorComingTomorrow || order.CollectorVisiting);
        string collectorText = order.CollectorComingTomorrow ? "情报已解锁 · 明天集市东头富商收至少 A 级的罗纹帘"
            : order.CollectorBoughtToday ? (order.CollectorSaleAmount > 0
                ? $"罗纹帘已卖给富商 · 到账 {order.CollectorSaleAmount} 元" : "罗纹帘已卖给富商 · 货款已结清")
            : "集市东头富商收至少 A 级的罗纹帘";
        if (collectorHint.text != collectorText) collectorHint.text = collectorText;
        bool showNightTrader = worldVisible && order.BlackMarketOpen;
        if (nightTraderHint.gameObject.activeSelf != showNightTrader)
            nightTraderHint.gameObject.SetActive(showNightTrader);
        float top = 204;
        if (teaHint.enabled) top += 54;
        if (collectorHint.enabled)
        {
            collectorHint.rectTransform.anchoredPosition = new Vector2(46, -top);
            top += 54;
        }
        if (showNightTrader)
        {
            nightTraderHint.rectTransform.anchoredPosition = new Vector2(46, -top);
            top += 63;
        }
        if (!showNightTrader)
            return;

        if (order.TakeNightTraderArrivalNotice())
            nightTraderHighlightUntil = Time.unscaledTime + NightTraderHighlightSeconds;
        nightTraderHint.color = Time.unscaledTime < nightTraderHighlightUntil ? NightTraderArrivalColor : NightTraderHintColor;
    }

    void RefreshHud(WorkshopOrder order)
    {
        string next = TaskText(order);
        string shown = !order.ZhouOrder && !order.IsTeachingDay && (order.CurrentPhase == WorkshopOrder.Phase.Production ||
            order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
            ? $"第 {order.CurrentSheetNumber}/{order.RequiredSheets} 张 · {next}"
            : next;
        if (task.text != shown)
            task.text = shown;
    }

    Transform FindTarget(WorkshopOrder order)
    {
        // NPC 自身带有头顶光标，避免再叠一层屏幕光标。
        if (order.CurrentPhase == WorkshopOrder.Phase.Village || order.CurrentPhase == WorkshopOrder.Phase.Home)
            return null;
        if (order.IsTeachingDay)
        {
            if (!order.LessonPrepared || order.LessonAdviceGiven || order.TaughtLesson.HasValue || AilinLessonTalk.IsOpen)
                return null;
            return order.CurrentLesson switch
            {
                WorkshopOrder.LessonBeat.Scrape => bamboo != null ? bamboo.transform : null,
                WorkshopOrder.LessonBeat.Weave => weaving != null ? weaving.transform : null,
                WorkshopOrder.LessonBeat.Pattern => pattern != null ? pattern.transform : null,
                _ => null
            };
        }
        if (order.ReturnToZhou || order.NeedsThreadRepair || order.NeedsWarpRepair)
            return null;
        if (order.CurrentPhase == WorkshopOrder.Phase.NewOrder || order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
            return computer != null ? computer.transform : null;
        if (order.CurrentPhase != WorkshopOrder.Phase.Production || order.DayEnded)
            return null;
        if (order.CanCollectDried)
            return drying != null ? drying.transform : null;
        if (order.NeedsBamboo)
        {
            if (forestTarget != null && !forestTarget.IsInteractable)
                ConfigureForestTarget();
            return forestTarget != null ? forestTarget.transform : null;
        }
        if (order.GetStatus(WorkshopOrder.Stage.Pattern) == WorkshopOrder.StageStatus.Available)
            return pattern != null ? pattern.transform : null;
        if (order.GetStatus(WorkshopOrder.Stage.VermilionTrim) == WorkshopOrder.StageStatus.Available)
            return trim != null ? trim.transform : null;
        if (order.GetStatus(WorkshopOrder.Stage.BambooFinishing) != WorkshopOrder.StageStatus.Complete)
            return bamboo != null ? bamboo.transform : null;
        if (order.GetStatus(WorkshopOrder.Stage.Weaving) != WorkshopOrder.StageStatus.Complete)
            return weaving != null ? weaving.transform : null;
        if (order.GetStatus(WorkshopOrder.Stage.Lacquer) != WorkshopOrder.StageStatus.Complete)
            return lacquer != null ? lacquer.transform : null;
        return drying != null ? drying.transform : null;
    }

    string TeachingTask(WorkshopOrder order)
    {
        if (!order.CanTeachLesson)
            return "艾琳已经启程，可以收工结算";
        if (order.PaperLesson && order.LessonAdviceGiven)
            return order.PaperStep switch
            {
                0 => "和艾琳交谈，提醒放平帘面、试捞",
                1 => "找艾琳，揭下第一张纸",
                2 => "找艾琳盖上村印",
                _ => "与艾琳决定纸的去处"
            };
        if (order.LessonAdviceGiven)
            return "把扎花帘交给艾琳";
        if (!order.LessonPrepared)
            return "去找艾琳";
        if (AilinLessonTalk.IsOpen)
            return "看完对艾琳的点评";
        switch (order.CurrentLesson)
        {
            case WorkshopOrder.LessonBeat.Scrape:
                if (bamboo != null && bamboo.IsLessonPupil)
                    return "看艾琳刮青";
                if (bamboo != null && bamboo.IsLessonDemo)
                    return "先刮一道给艾琳看";
                return "到篾竹台教艾琳刮青";
            case WorkshopOrder.LessonBeat.Weave:
                if (weaving != null && weaving.IsLessonPupil)
                    return "看艾琳编素帘";
                if (weaving != null && weaving.IsLessonDemo)
                    return "先编一道给艾琳看";
                return "到编帘台教艾琳编一道素帘";
            case WorkshopOrder.LessonBeat.Pattern:
                CurtainPatternDraft draft = order.PatternDraft;
                bool atStation = pattern != null && pattern.IsOpen;
                if (draft == null)
                    return atStation ? "给艾琳选扎花" : "到纹样台教艾琳扎花";
                if (draft.CanConfirm)
                    return atStation ? "对样，确认艾琳的扎花帘" : "回纹样台对样";
                if (draft.CompletedRows == 0)
                    return atStation ? "先织一道给艾琳看" : "回纹样台，先织一道给艾琳看";
                return atStation ? "按方向键扶梭，空格换层" : "回纹样台，帮艾琳扶梭";
            default:
                return "看完对艾琳的点评";
        }
    }

    string TaskText(WorkshopOrder order)
    {
        if (order.ReturnToZhou && order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
            return "找院里的老周，选择三张帘的验收方式";
        if (order.PendingTrial)
            return "第一张已阴干，拿到院子让老周捞一张试纸";
        if (order.IsTeachingDay && order.CurrentPhase == WorkshopOrder.Phase.Production)
            return TeachingTask(order);
        if (order.IsTeachingDay && order.CurrentPhase == WorkshopOrder.Phase.OrderComplete)
            return "去找舅舅结算";
        return order.CurrentPhase switch
        {
            WorkshopOrder.Phase.Opening => "序章",
            WorkshopOrder.Phase.Village => "去和村口大爷说话",
            WorkshopOrder.Phase.Home => "去院子找舅舅",
            WorkshopOrder.Phase.NewOrder => $"去工坊电脑查看{order.DayName}订单",
            WorkshopOrder.Phase.ReadyToSubmit => order.CollectorCurtainGrade is WorkshopOrder.QualityGrade.S or WorkshopOrder.QualityGrade.A
                ? "可去电脑交单，或带罗纹帘找集市东头的富商"
                : order.Days >= 4 ? "成品可以交付，回工坊电脑提交"
                : $"{order.NextSheetStyle.Name} 可交付，回工坊电脑",
            WorkshopOrder.Phase.OrderComplete when order.ZhouOrder => "老周已签收，可逛集市或收工",
            WorkshopOrder.Phase.OrderComplete => "今日订单已交齐，可继续做帘或去集市",
            WorkshopOrder.Phase.Complete => order.CanAdvanceDay ? "今日已结算" : "五天比试已结束",
            _ => ProductionTarget(order)
        };
    }

    static string ProductionTarget(WorkshopOrder order)
    {
        if (order.NeedsThreadRepair)
            return "去院子找老周，把断掉的龟纹线补上";
        if (order.HasThreadRepairBlank)
            return "到纹样台，把这张旧帘改成扎花";
        if (order.NeedsWarpRepair)
            return "去院子找老周，压平翘边";
        if (order.HasWarpRepairBlank)
            return "到上漆边台，给这张帘收朱边青";
        if (order.CanCollectDried)
            return $"晾晒架上有 {order.RackReadyCount} 张阴干帘，按 E 收进背包";
        if (order.NeedsBamboo)
            return order.HarvestedStalks.Count >= BambooHarvest.HarvestCount
                ? "今天的青竹已采完，明早竹林会长出新竹"
                : "去竹林采青竹，或到集市买斑竹";
        if (order.GetStatus(WorkshopOrder.Stage.Pattern) == WorkshopOrder.StageStatus.Available)
            return $"到纹样台选「{CurtainPatternDesign.Get(order.NextSheetStyle.Pattern).Name}」";
        if (order.GetStatus(WorkshopOrder.Stage.VermilionTrim) == WorkshopOrder.StageStatus.Available)
            return $"到大漆台旁的上漆边台选「{order.NextSheetStyle.Name}」";
        if (order.GetStatus(WorkshopOrder.Stage.Preparation) != WorkshopOrder.StageStatus.Complete)
            return "带青竹回篾竹区完成劈竹与剐青";
        if (order.GetStatus(WorkshopOrder.Stage.BambooFinishing) != WorkshopOrder.StageStatus.Complete)
            return "在篾竹区完成过剑门与抽丝";
        if (order.GetStatus(WorkshopOrder.Stage.Weaving) != WorkshopOrder.StageStatus.Complete)
            return "到编帘台编帘";
        if (order.GetStatus(WorkshopOrder.Stage.Lacquer) != WorkshopOrder.StageStatus.Complete)
            return "到漆台给帘面刷大漆";
        return order.IsDrying && !order.CanStartDrying ? $"等待阴干（最快 {order.RemainingDryingMinutes / 60:00}:{order.RemainingDryingMinutes % 60:00}）· {order.StreetHint}"
            : "把漆帘放到晾晒架阴干";
    }

    void ConfigureForestTarget()
    {
        forestTarget = null;
        BambooHarvest forest = FindFirstObjectByType<BambooHarvest>();
        if (forest == null)
            return;
        float nearest = float.PositiveInfinity;
        foreach (ChopableBamboo stalk in forest.GetComponentsInChildren<ChopableBamboo>())
        {
            if (!stalk.CanChop && !stalk.CanPickup)
                continue;
            float distance = (stalk.transform.position - BambooHarvest.PathAnchor).sqrMagnitude;
            if (distance >= nearest)
                continue;
            nearest = distance;
            forestTarget = stalk;
        }
    }

    static Transform ConfigureDialogue(string npcName, WorkshopOrder.Phase phase, string[] lines,
        string[] choices = null, bool allowDuringProduction = false, params string[] casualLines)
    {
        foreach (NpcCharacter npc in FindObjectsByType<NpcCharacter>(FindObjectsSortMode.None))
        {
            if (npc.name != npcName && npc.DisplayName != npcName)
                continue;
            NpcDialogueInteraction interaction = npc.GetComponent<NpcDialogueInteraction>();
            if (interaction == null)
                interaction = npc.gameObject.AddComponent<NpcDialogueInteraction>();
            TemporaryDialogueEntryPoint dialogue = npc.GetComponent<TemporaryDialogueEntryPoint>();
            if (dialogue == null)
                dialogue = npc.gameObject.AddComponent<TemporaryDialogueEntryPoint>();
            dialogue.ConfigureStory(phase, lines, choices);
            if (phase == WorkshopOrder.Phase.Home)
                dialogue.ConfigureReminder(WorkshopOrder.Phase.Village,
                    "舅舅：回来啦？先去<color=#FFD589>村口找大爷</color>打声招呼，再回来聊订单。");
            if (casualLines != null && casualLines.Length > 0)
                dialogue.ConfigureCasual(casualLines);
            interaction.Configure(dialogue, "按 E 交谈", interaction.InteractionRadius);
            interaction.ConfigureStoryPhase(phase, allowDuringProduction);
            return npc.transform;
        }
        Debug.LogWarning($"未找到剧情 NPC：{npcName}");
        return null;
    }

    static void CreateCustomer(Transform uncleTransform, int day)
    {
        // The guest waits beside the east window, clear of the hall trigger
        // and the family group. Leave an approach from both the left and south.
        Vector3 window = uncleTransform.position + new Vector3(5.32f, 0f, 2.62f);
        if (day != 4)
        {
            WorkshopOrder order = WorkshopOrder.Current;
            if (order != null && order.LessonPrepared && !order.TaughtLesson.HasValue)
                AilinCompanion.JoinPlayer();
            else
                AilinCompanion.Ensure(window);
            return;
        }
        string customerName = "老周";
        var customer = new GameObject(customerName);
        customer.transform.position = window;
        CreatePrimitivePart(customer.transform, PrimitiveType.Capsule, "Body", Vector3.zero,
            new Vector3(.64f, .9f, .64f), day == 4 ? new Color32(92, 113, 78, 255) : new Color32(148, 86, 94, 255));
        CreatePrimitivePart(customer.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, .94f, 0f),
            Vector3.one * .55f, new Color32(230, 190, 152, 255));
        var collider = customer.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * .15f;
        collider.height = 2.1f;
        collider.radius = .34f;
        customer.AddComponent<NpcCharacter>().Configure(customerName);
        var dialogue = customer.AddComponent<WorkshopCustomerDialogue>();
        customer.AddComponent<NpcDialogueInteraction>().Configure(dialogue, "按 E 交谈", 2f);
    }

    static void CreateCompanions(Transform uncleTransform, int day)
    {
        if (GameObject.Find("小皮") == null)
        {
            GameObject child = new GameObject("小皮");
            child.transform.position = uncleTransform.position + new Vector3(3.40f, 0f, -.48f);
            CreatePrimitivePart(child.transform, PrimitiveType.Capsule, "Body", new Vector3(0f, -.1f, 0f),
                new Vector3(.62f, .72f, .62f), new Color32(70, 126, 172, 255));
            CreatePrimitivePart(child.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, .82f, 0f),
                Vector3.one * .55f, new Color32(226, 184, 148, 255));
            string line = day == 2 ? "小皮：我在找右边两个起针孔。"
                : day == 3 ? "小皮：红绸到帘角得折平，再压牢。"
                : "小皮：哼，才做了一张吗？";
            ConfigureRuntimeNpc(child, "小皮", line, 2.05f);
        }

        if (GameObject.Find("小白") == null)
        {
            GameObject dog = new GameObject("小白");
            dog.transform.position = uncleTransform.position + new Vector3(-2.17f, -.55f, -2.04f);
            dog.transform.rotation = Quaternion.Euler(0, 105, 0);
            CreatePrimitivePart(dog.transform, PrimitiveType.Capsule, "Body", Vector3.zero,
                new Vector3(.48f, .46f, .72f), new Color32(238, 232, 211, 255), new Vector3(90f, 0f, 0f));
            CreatePrimitivePart(dog.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, .2f, .65f),
                Vector3.one * .48f, new Color32(246, 241, 222, 255));
            CreatePrimitivePart(dog.transform, PrimitiveType.Cube, "BambooThread", new Vector3(0f, .12f, 1.02f),
                new Vector3(.08f, .08f, .95f), new Color32(222, 190, 111, 255), new Vector3(0f, 90f, 0f));
            NpcDialogueInteraction interaction = ConfigureRuntimeNpc(dog, WorkshopHudV2.DogName, "七坨叼着竹丝，冲你摇了摇尾巴。", 1.45f);
            Transform nameplate = dog.transform.Find("Nameplate");
            if (nameplate != null)
                nameplate.localPosition = Vector3.up * 1.05f;
            interaction.ConfigureMarkerHeight(1.45f);
        }
    }

    static NpcDialogueInteraction ConfigureRuntimeNpc(GameObject root, string npcName, string line, float markerHeight)
    {
        NpcCharacter npc = root.AddComponent<NpcCharacter>();
        npc.Configure(npcName);
        TemporaryDialogueEntryPoint dialogue = root.AddComponent<TemporaryDialogueEntryPoint>();
        dialogue.ConfigureCasual(line);
        NpcDialogueInteraction interaction = root.AddComponent<NpcDialogueInteraction>();
        interaction.Configure(dialogue, "按 E 交谈", 3f);
        interaction.ConfigureStoryPhase(WorkshopOrder.Phase.Production, true);
        interaction.ConfigureMarkerHeight(markerHeight);
        return interaction;
    }

    internal static void CreatePrimitivePart(Transform parent, PrimitiveType type, string partName, Vector3 localPosition,
        Vector3 localScale, Color color, Vector3 localEuler = default)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localEulerAngles = localEuler;
        part.transform.localScale = localScale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer == null)
            return;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        renderer.SetPropertyBlock(block);
    }

    Text CreateLabel(string labelName, int size, Vector2 dimensions)
    {
        var label = new GameObject(labelName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(transform, false);
        label.rectTransform.sizeDelta = dimensions;
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = size;
        if (dimensions.x >= 600)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = 20;
        }
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        label.raycastTarget = false;
        InteractionPromptUI.EnsureChineseFont(label);
        var shadow = label.gameObject.AddComponent<Outline>();
        shadow.effectColor = new Color(.16f, .10f, .07f, .95f);
        shadow.effectDistance = new Vector2(2, -2);
        return label;
    }

    static void AnchorTopLeft(RectTransform rect,Vector2 position) {
        rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=position;
    }

    static void AnchorTopRight(RectTransform rect, Vector2 position)
    {
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = position;
    }
}
