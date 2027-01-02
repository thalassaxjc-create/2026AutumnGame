using UnityEngine;
using UnityEngine.InputSystem;
using Stop = WorkshopJourney.Stop;
using Errand = WorkshopJourney.Errand;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>主线的场景接线、时间推进、任务指引与统一背包 HUD。</summary>
public sealed class WorkshopOrderGuide : MonoBehaviour
{
    const float NightTraderHighlightSeconds = 6f;
    const int QuestTextSize = 30;
    static readonly Color32 MainQuestColor = new(255, 205, 128, 255);
    static readonly Color32 SideQuestColor = new(255, 255, 255, 255);
    static readonly Color32 NightTraderArrivalColor = new(119, 79, 38, 246);
    static readonly Color32 NightTraderHintColor = new(47, 35, 27, 226);

    Transform elder;
    Transform uncle;
    WorkshopComputer computer;
    Transform firstPaper;
    Transform forestExit, streetExit;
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
    OrderSlip slip;
    WorkshopHudV2 hudView;
    Text news;
    float newsUntil;
    Text teaHint;
    Text collectorHint;
    Image nightTraderHint;
    Text marker;
    WorkshopEdgeSign outOfView;
    float nightTraderHighlightUntil;
    Text outing;
    QuestRibbon primaryInk, teaInk, collectorInk, outingInk;
    BambooHarvest grove;
    WorkshopJourney.Cue cue;
    Errand suggestion, tracked;
    int orderRevision = -1, stockRevision = -1, curtainRevision = -1;
    float changedAt;
    string objectiveText;
    string shortcut;
    float shortcutLeft;
    bool noticeForSide, checkDiscovery = true;
    Stop priorPlace;
    internal WorkshopJourney.Cue GuideCue => cue;
    internal Errand Tracking => tracked;
    internal Transform ForestAim => grove && grove.ActionTarget ? grove.ActionTarget :
        forestTarget ? forestTarget.InteractionAnchor : null;

#if UNITY_EDITOR
    public const string DayThreeRecordingKey = "AutumnGame.Recording.DayThree";
    internal static bool DayThreeRecordingRequested => UnityEditor.SessionState.GetBool(DayThreeRecordingKey, false);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SetRecordingSpawn() => WorkshopStoryBootstrap.SetRecordingSpawn();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => WorkshopStoryBootstrap.ResetSession();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    internal static void StartStory() => WorkshopStoryBootstrap.StartStory();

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
        hudView.Build(dayOverlay, journal.OpenBook, slip.RequestMap);

        if (scene.name == SceneTransitionState.WorldSceneName)
        {
            NorthStreetDialogue.Populate(order);
            elder = ConfigureDialogue("村口大爷", WorkshopOrder.Phase.Village,
                new[] { "村口大爷：哟，大学生回来啦？你舅舅最近可是接到了政府的支持款，非遗传承人有指望咯！",
                    "村口大爷：过桥下长阶，沿石路往南。到<color=#FFD589>南街往西拐</color>，进院就能见到你舅舅。" },
                new[] { "我就是回来休息一下", "我回来看看舅舅需要帮忙不" });

            uncle = ConfigureDialogue("舅舅", WorkshopOrder.Phase.Home, null, allowDuringProduction: true);
            if (uncle != null)
            {
                uncle.GetComponent<TemporaryDialogueEntryPoint>().ConfigureLiveLines(UncleLines, UncleCasualLine);
                if (order.IsTeachingDay)
                    uncle.GetComponent<TemporaryDialogueEntryPoint>().EnableLessonDebrief();
                CreateCompanions(uncle, order.Days);
                if (order.Days >= 4)
                    CreateCustomer(uncle, order.Days);
                var guide = uncle.GetComponentInParent<VillageWayfinding>();
                if (guide) guide.Bind((RectTransform)transform, sceneCamera, uncle);
                // Only one nearby speaker shows the prompt in a crowded courtyard.
                NpcDialogueInteraction.ShareConversationArea(
                    uncle.GetComponent<NpcDialogueInteraction>(),
                    GameObject.Find("小皮")?.GetComponent<NpcDialogueInteraction>(),
                    GameObject.Find("七坨")?.GetComponent<NpcDialogueInteraction>(),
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
            foreach (var door in FindObjectsByType<DoorTransition>(FindObjectsSortMode.None))
            {
                if (door.TargetSpawnId == SceneTransitionState.SpawnWorkshopNorth) forestExit = door.transform;
                if (door.TargetSpawnId == SceneTransitionState.SpawnWorkshopSouth) streetExit = door.transform;
            }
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

    internal static string[] UncleLines(WorkshopOrder story) => story.Days switch
    {
        2 => new[]
        {
            story.TeaNoticeCompleted
                ? "舅舅：王老板夸你字写得好。徐姐在茶摊等你，说想请你再写几句。"
                : "舅舅：昨天的素帘，抄出来透着光。要让光底下看得见花纹，得多走一道线。",
            "舅舅：纸坊挑了两种纹，<color=#FFD589>龟纹、单丝路各一张</color>。样稿夹在电脑订单里。",
            "小皮：我先挑了龟纹。你猜咱俩谁的纹更像？帘干了，<color=#FFD589>纹样台</color>见！"
        },
        3 => new[]
        {
            story.JobDone(WorkshopOrder.StreetJob.Review)
                ? "小皮：你昨天写的那句好评，今天竟然挂上了北街的招牌。七坨急得直叫。"
                : "小皮：北街有人拿七坨的名头招揽生意！听见没？它都叫了一早上了。",
            "舅舅：体验馆要把两张帘挂在一起。一张<color=#FFD589>朱边青</color>，一张<color=#FFD589>深褐</color>。",
            "舅舅：深褐这名字容易叫人拿错。看样，浅竹黄配靛蓝边。帘干了就去<color=#FFD589>漆台旁包边</color>。"
        },
        4 when story.CurrentPhase == WorkshopOrder.Phase.Home || story.ZhouOrder => new[]
        {
            "舅舅：老周捞的纸，偏有一角薄得透光。他说是咱的帘有毛病。",
            "小皮：要真是帘的问题，<color=#FFD589>把帘转个方向</color>试一回，薄角也该跟着转吧？",
            "舅舅：你去电脑接单，先做张<color=#FFD589>新素帘</color>。晾干拿回院里，跟老周试一回，再修他带来的两张旧帘。"
        },
        4 => new[]
        {
            "舅舅：纸坊送回两张旧帘。咱们补得好，还能接着捞纸。",
            "舅舅：先去电脑看看单子，再来院里找老周。",
            "小皮：一张断了线，一张翘了边。摸摸看，手感大不一样。"
        },
        5 => new[]
        {
            story.PreviousSettlement is { Delivered: true }
                ? "舅舅：昨天修好的帘，有人看了舍不得走。外乡来的艾琳想自己捞张纸。去院里给她<color=#FFD589>挑张样帘</color>吧。"
                : "舅舅：艾琳从外乡来，想把手伸进水里，自己捞一张纸。去院里给她<color=#FFD589>挑张样帘</color>吧。"
        },
        _ => new[]
        {
            story.Arrival switch
            {
                WorkshopOrder.Homecoming.Rest => "舅舅：回来歇几天？行，床给你铺好了。可你这双手，我想跟你借五天。",
                WorkshopOrder.Homecoming.Help => "舅舅：想帮忙？你摸摸这双手，一年比一年抖了。跟小皮学两招，往后替我搭把手。",
                _ => "舅舅：这手一年比一年抖，工坊得找个接班的。你回来正好，跟小皮比一场。"
            },
            "舅舅：咱比一场。<color=#FFD589>五天</color>里，交帘、赶集都算。你们三个<color=#FFD589>谁攒得最多</color>，谁先挑工位。",
            "主角：我，小皮……还有谁？",
            "七坨：汪！",
            "舅舅：瞧，跑腿的先应了。去<color=#FFD589>工坊电脑</color>接单吧，今天要<color=#FFD589>两张小号素帘</color>。"
        }
    };

    internal static string UncleCasualLine(WorkshopOrder story)
    {
        if (story.CurrentPhase == WorkshopOrder.Phase.NewOrder)
            return "舅舅：工坊那台电脑，点开「订单」。纸坊要什么样，图比我说得清楚。";
        if (story.CurrentPhase == WorkshopOrder.Phase.OrderComplete)
            return "舅舅：活交了，歇歇手。想收工了就瞧一眼钟。";
        if (story.ReturnToZhou)
            return story.PendingTrial ? "舅舅：新帘拿上了？老周在东窗边，找他试捞。" :
                story.NeedsThreadRepair ? "舅舅：老周那儿还压着两张旧的，先补断线。" :
                story.NeedsWarpRepair ? "舅舅：再把老周那张翘边的压平，就能结账了。" :
                "舅舅：三张帘都齐了，找老周一起验收结账吧。";
        if (story.CanCollectDried) return "舅舅：帘该干了，回工坊收下来瞅瞅。";
        if (story.IsDrying) return "舅舅：还在晾？去逛逛，等不及就点时钟。";
        if (story.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
            return "舅舅：做好了就赶紧去电脑交单。帘搁包里，可换不来钱。";
        return story.Days switch
        {
            1 when story.CanOfferBlank => "舅舅：小皮多编了一张。带根青竹去工坊问问，先听他开价。",
            1 => "舅舅：头一张自己来。砍倒了竹子，可别忘了弯腰捡起来。",
            2 => "舅舅：龟纹、单丝路，先对样再交单。缺哪张，就对照任务里的样帘。",
            3 => "舅舅：深褐要配靛蓝边。看帘边，别叫名字骗了。",
            4 when story.ZhouOrder => "舅舅：这张新帘得先晾干。拿回来跟老周一试，就知道薄角出在哪儿了。",
            4 => "舅舅：老周在院里等着你呢。",
            _ when story.LessonPrepared => "舅舅：让她自己试试。咱当初也是泡了一手水，才学会的。",
            _ => "舅舅：艾琳在东窗边等你，给她挑张样帘吧。"
        };
    }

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

        outing = CreateLabel("顺路去处", 25, new Vector2(745, 46));
        outing.alignment = TextAnchor.MiddleLeft;
        outing.color = DialogueInk.Ivory;
        AnchorTopLeft(outing.rectTransform, new Vector2(46, -206));
        outing.enabled = false;
        primaryInk = QuestRibbon.Behind(task, true);
        slip = new OrderSlip(transform,primaryInk);
        teaInk = QuestRibbon.Behind(teaHint, false);
        collectorInk = QuestRibbon.Behind(collectorHint, false);
        outingInk = QuestRibbon.Behind(outing, false);

        if (SceneManager.GetActiveScene().name == SceneTransitionState.WorkshopSceneName)
            outOfView = new WorkshopEdgeSign((RectTransform)transform);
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
        bool canRead = unobstructed && !FeatureTutorialOverlay.IsShowing;
        slip.Tick(order, cue, task.text, canRead && !GameFlowModalState.IsInteractionBlocked &&
            !dayOverlay.ClockExpanded && !FeatureTutorialOverlay.ConsumesInput && !VillageSpottedGrove.IsSneaking &&
            !WorkshopHudV2.DismissedThisFrame && !GamePersistence.SaveMenuUI.ConsumesInput &&
            order.CurrentPhase is not (WorkshopOrder.Phase.Opening or WorkshopOrder.Phase.Complete));
        if (slip.Showing) canRead=false;
        if (slip.Showing) order.FirstStepsRemaining = 0;
        if (slip.Showing || dayOverlay.ClockExpanded) shortcutLeft = 0;
        RefreshShortcut(order,canRead && !dayOverlay.ClockExpanded && !VillageSpottedGrove.IsSneaking);
        task.enabled = canRead && !string.IsNullOrEmpty(task.text);
        RefreshVillageHints(order, canRead);
        primaryInk.Sync(task);
        teaInk.Sync(teaHint);
        collectorInk.Sync(collectorHint);
        outingInk.Sync(outing);
        if (!canRead && Time.unscaledTime < newsUntil) newsUntil += Time.unscaledDeltaTime;
        if (canRead && Time.unscaledTime >= newsUntil && order.ReadStreetNews(out string bulletin))
        {
            news.text = bulletin;
            newsUntil = Time.unscaledTime + 5.5f;
        }
        news.enabled = canRead && Time.unscaledTime < newsUntil;

        Transform target = canRead ? FindTarget(order) : null;
        // Only the presentation adapter follows this target; the original availability/interaction logic stays below.
        var markerGraphic = marker.GetComponent<WorkshopMarkerGraphic>();
        if (markerGraphic != null) markerGraphic.SetTarget(target);
        marker.enabled = false;
        if (!unobstructed || target == null || sceneCamera == null)
        {
            outOfView?.Hide();
            return;
        }
        marked = target;
        PlaceMark(order, target);
    }

    Transform marked;

    void OnRectTransformDimensionsChange()
    {
        // A change of aspect ratio changes the camera projection even when the
        // player and the marked object stand still (e.g. resizing a window).
        if (!marker || !marker.enabled || !marked || !sceneCamera || WorkshopOrder.Current == null) return;
        PlaceMark(WorkshopOrder.Current, marked);
    }

    void PlaceMark(WorkshopOrder order, Transform target)
    {
        Vector3 above = target.position + Vector3.up * 2.5f;
        if (outOfView != null && outOfView.Anchor(sceneCamera.WorldToViewportPoint(above),
                cue.Place, target == forestExit, target == streetExit))
            return;

        float bounce = HandbookInk.ReduceMotion ? 0 : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * .25f;
        Vector3 point = sceneCamera.WorldToViewportPoint(above + Vector3.up * bounce);
        if (point.z <= 0) return;
        marker.rectTransform.anchoredPosition = Vector2.Scale((Vector2)point, ((RectTransform)transform).rect.size);
        marker.color = order.CurrentPhase == WorkshopOrder.Phase.NewOrder
            ? new Color32(227, 36, 36, 255) : new Color32(247, 85, 35, 255);
        marker.enabled = true;
    }

    void RefreshVillageHints(WorkshopOrder order, bool worldVisible)
    {
        bool active = tracked != Errand.None;
        bool offered = suggestion != Errand.None;
        bool showTrip = worldVisible && (active || offered);
        outing.enabled = showTrip;
        teaHint.enabled = worldVisible && !showTrip && order.CanVisitTeaStall && order.TeaNoticeAccepted && !order.TeaNoticeCompleted;
        collectorHint.enabled = worldVisible && !showTrip && order.CanVisitTeaStall &&
            (order.CollectorComingTomorrow || order.CollectorAvailable);
        float top = 204;
        if (teaHint.enabled || showTrip) top += 54;
        if (collectorHint.enabled)
        {
            collectorHint.rectTransform.anchoredPosition = new Vector2(46, -top);
            top += 54;
        }
        if (worldVisible && order.TakeNightTraderArrivalNotice())
            nightTraderHighlightUntil = Time.unscaledTime + NightTraderHighlightSeconds;
        bool fresh = Time.unscaledTime < nightTraderHighlightUntil;
        bool showNightTrader = worldVisible && order.BlackMarketOpen && (!showTrip || fresh);
        if (nightTraderHint.gameObject.activeSelf != showNightTrader) nightTraderHint.gameObject.SetActive(showNightTrader);
        if (!showNightTrader) return;
        nightTraderHint.rectTransform.anchoredPosition = new Vector2(46, -top);
        nightTraderHint.color = fresh ? NightTraderArrivalColor : NightTraderHintColor;
    }

    void RefreshShortcut(WorkshopOrder order, bool visible)
    {
        if (!visible || string.IsNullOrEmpty(objectiveText)) return;
        bool starting = order.Days == 1 && order.FirstStepsRemaining > 0f;
        if (starting) order.FirstStepsRemaining = Mathf.Max(0f, order.FirstStepsRemaining-Time.unscaledDeltaTime);
        if (shortcutLeft > 0) shortcutLeft = Mathf.Max(0, shortcutLeft-Time.unscaledDeltaTime);
        if (!starting && shortcutLeft == 0 && checkDiscovery)
        {
            checkDiscovery = false;
            if (order.TryJourneyHint(cue.Place, out noticeForSide))
            {
                shortcutLeft = 5;
                // A first visit and a new errand may arrive together.
                checkDiscovery = !noticeForSide;
            }
        }
        string tail = starting ? "Shift 奔跑  ·  Tab 主线与支线" :
            shortcutLeft > 0 ? noticeForSide ? "Tab  新支线" : "M  地图" :
            order.CurrentPhase == WorkshopOrder.Phase.Village ? "WASD 移动  ·  E 交谈" :
            order.CanOfferBlank && order.Funds >= WorkshopOrder.BlankPrice ?
                computer && order.CanExchangeBlank ? "P 找小皮换帘" : "带青竹到工坊  ·  P 换帘" :
            cue.Place is Stop.Wait or Stop.Clock ? "T 时钟" : "";
        if (tail == shortcut) return;
        shortcut = tail;
        task.text = tail.Length == 0 ? objectiveText : objectiveText + "  <size=19><color=#FCF0D0>" + tail + "</color></size>";
    }

    void RefreshHud(WorkshopOrder order)
    {
        bool dirty = orderRevision != order.Revision || stockRevision != WorkshopInventory.Revision ||
            curtainRevision != order.CurtainRevision;
        if (dirty)
        {
            checkDiscovery = true;
            orderRevision = order.Revision;
            stockRevision = WorkshopInventory.Revision;
            curtainRevision = order.CurtainRevision;
            cue = WorkshopJourney.Resolve(order);
            bool placeChanged = cue.Place != priorPlace;
            if (placeChanged)
            {
                priorPlace = cue.Place;
                changedAt = Time.unscaledTime;
            }
            string next = TaskText(order);
            objectiveText = !order.ZhouOrder && !order.IsTeachingDay && (order.CurrentPhase == WorkshopOrder.Phase.Production ||
                order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit)
                ? $"{OrderSlip.WorkLabel(order,cue.Place)}  ·  {next}" : next;
            if (shortcutLeft > 0 && (!noticeForSide && placeChanged || noticeForSide && order.NewSideJobsGone()))
                shortcutLeft = 0;
            task.text = objectiveText;
            shortcut = null;
            collectorHint.text = order.CollectorComingTomorrow ? "明天 · 集市东头收 A 级及以上罗纹帘"
                : order.CanSellToCollector ? $"集市东头 · 罗纹帘可卖 {order.CollectorOffer} 元"
                : order.CanReadSwatches ? "集市东头 · 富商请你认罗纹，不用带帘" : "富商另收 A 级及以上罗纹帘";
        }
        var pin = order.CurrentOuting();
        var option = WorkshopJourney.Suggest(order, cue.Place);
        if (!GameFlowModalState.IsInteractionBlocked && !FeatureTutorialOverlay.ConsumesInput &&
            !WorkshopHudV2.DismissedThisFrame && !GamePersistence.SaveMenuUI.ConsumesInput &&
            !SceneTransitionState.IsLoading && !VillageSpottedGrove.IsSneaking &&
            !slip.Showing && Keyboard.current?.gKey.wasPressedThisFrame == true && pin == Errand.None && option != Errand.None)
        {
            order.PinOuting(option);
            pin = order.CurrentOuting();
        }
        if (pin != tracked || suggestion != option || dirty)
        {
            suggestion = option;
            tracked = pin;
            bool following = tracked != Errand.None;
            if (following || suggestion != Errand.None)
            {
                string lead = following ? (gameObject.scene.name == SceneTransitionState.WorldSceneName ? "顺路" : "先出门") : "可选";
                outing.text = $"<color=#FFD78D>{lead}</color> · " + WorkshopJourney.Invitation(order, following ? tracked : suggestion) +
                    (following ? "" : "    G  追踪");
            }
        }
        float age = Time.unscaledTime - changedAt;
        task.rectTransform.localScale = HandbookInk.ReduceMotion || age >= .34f ? Vector3.one :
            Vector3.one * (1 + .032f * Mathf.Sin(age * Mathf.PI / .34f));
    }

    Transform FindTarget(WorkshopOrder order)
    {
        if (order.DayEnded) return null;
        if (computer)
        {
            var door = WorkshopJourney.ExitFor(cue.Place, tracked, order.LessonPrepared);
            if (door == SceneTransitionState.SpawnWorkshopNorth) return forestExit;
            if (door == SceneTransitionState.SpawnWorkshopSouth) return streetExit;
        }
        if (tracked != Errand.None) return null;
        if (cue.Place == Stop.Grove && grove)
        {
            if (!grove.ActionTarget && (!forestTarget || !forestTarget.IsInteractable)) ConfigureForestTarget();
            return ForestAim;
        }
        return cue.Place switch
        {
            Stop.Computer when computer => computer.transform,
            Stop.Bench when bamboo => bamboo.transform,
            Stop.Loom when weaving => weaving.transform,
            Stop.Brush when lacquer => lacquer.transform,
            Stop.Rack when drying => drying.transform,
            Stop.Pattern when pattern => pattern.transform,
            Stop.Edge when trim => trim.transform,
            _ => null
        };
    }

    string TaskText(WorkshopOrder order)
    {
        if (gameObject.scene.name == SceneTransitionState.HomeSceneName && cue.Place != Stop.Wait && cue.Place != Stop.Clock)
            return "先回院子 · " + cue.Line;
        if (cue.Place == Stop.Grove && computer) return "从左上侧门出去，取一根青竹";
        if (cue.Place == Stop.Grove && grove) return "找黄圈，点空格砍竹，再按空格捡起";
        if (cue.Place == Stop.Bench && grove && order.Days == 1 && WorkshopInventory.TrackedCraft?.IsProcessingBamboo != true)
            return "竹子够做一张了，回工坊篾竹台";
        return cue.Line;
    }

    void ConfigureForestTarget()
    {
        forestTarget = null;
        if (!grove) grove = FindFirstObjectByType<BambooHarvest>();
        if (!grove) return;
        float nearest = float.PositiveInfinity;
        foreach (ChopableBamboo stalk in grove.GetComponentsInChildren<ChopableBamboo>())
        {
            if (!stalk.IsInteractable) continue;
            if (stalk.CanPickup) { forestTarget = stalk; break; }
            float distance = (stalk.transform.position - BambooHarvest.PathAnchor).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            forestTarget = stalk;
        }
    }

    static Transform ConfigureDialogue(string npcName, WorkshopOrder.Phase phase, string[] lines,
        string[] choices = null, bool allowDuringProduction = false)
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
        Vector3 window = uncleTransform.position + new Vector3(4.14f, 0f, 2.30f);
        if (day != 4)
        {
            WorkshopOrder order = WorkshopOrder.Current;
            if (order != null && order.LessonPrepared && !order.TaughtLesson.HasValue)
                AilinCompanion.JoinPlayer();
            else
                AilinCompanion.Ensure(window - Vector3.up * 1.12f);
            return;
        }
        string customerName = "老周";
        var customer = new GameObject(customerName);
        customer.transform.position = window;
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
            string line = day switch
            {
                2 => "小皮：进纹样台前，我总要再翻一遍样稿。省得收针才看出拿错了。",
                3 => "小皮：拐角别抢着走，贴牢了再推过去，边就不会翘。",
                4 => "小皮：我昨儿找了半天薄角，最后把纸举到窗前，一眼就看清了。",
                5 => "小皮：今天换你教人了。说慢点，我也想在旁边听听。",
                _ => "小皮：帘上架了就能腾出手做下一张。你可别告诉七坨呀。"
            };
            ConfigureRuntimeNpc(child, "小皮", line, 2.05f);
        }

        if (GameObject.Find("七坨") == null)
        {
            GameObject dog = new GameObject("七坨");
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
