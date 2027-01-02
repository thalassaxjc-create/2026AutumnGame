using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>挂在 BambooAreaMat 上：区域内 E 进入、鼠标劈竹剐青、空格点按过门和按住抽丝、Esc 返回。</summary>
[DisallowMultipleComponent]
public class BambooWorkbench : MonoBehaviour
{
    [SerializeField] Transform workTable;
    [SerializeField] GameObject[] storedCanes = System.Array.Empty<GameObject>();
    PlayerController player;
    Camera cameraView;
    CameraFollow follow;
    BambooWorkbenchView view;
    BambooCraftProgress practiceProgress;
    bool playerEnabled, followEnabled, wasInArea, held;
    bool wasOrthographic, gripping;
    Vector2 gripOrigin;
    float gripEdge;
    float oldFov, oldOrthographicSize;
    Vector3 cameraPosition, lastPoint;
    Quaternion cameraRotation;
    CursorLockMode oldCursorLock;
    bool oldCursorVisible;
    float lastSampleTime;
    readonly BambooCraftFlow flow = new BambooCraftFlow();
    public bool IsTransitioning => flow.IsTransitioning;
    enum LessonPhase { None, Demo, Pupil }
    LessonPhase lessonPhase;
    float pupilX;
    int pupilRow;
    bool pupilPastJoint, pupilCautioned;
    bool guideBatch, guideGate, guideDraw, drawRelease;
    const string ScrapeNotice = "bamboo.firstScrape";
    bool showScrapeNotice, releasingNotice;
    const string DrawGuideKey = "bamboo.drawGuide";
    const string BatchGuideKey = "bamboo.splitAndScrapeGuide";
    const string GateGuideKey = "bamboo.firstGate";
    static readonly float[] PupilRows = { .12f, .4f, .68f, .92f };
    public bool IsOpen { get; private set; }
    public bool IsLessonDemo => lessonPhase == LessonPhase.Demo;
    public bool IsLessonPupil => lessonPhase == LessonPhase.Pupil;
    public BambooCraftProgress Progress => practiceProgress ?? BambooCraftSession.Current;
    public BambooWorkbenchView View => view;

    public void Configure(Transform table, GameObject[] canes)
    {
        workTable = table; storedCanes = canes;
    }

    void OnEnable()
    {
        GreenBambooBag.Changed += UpdateStoredCanes;
        UpdateStoredCanes();
    }

    void OnDisable()
    {
        Close(false);
        GreenBambooBag.Changed -= UpdateStoredCanes;
        if (wasInArea) InteractionPromptUI.Hide();
        wasInArea = false;
    }

    void OnDestroy()
    {
        if (view != null) Destroy(view.gameObject);
    }

    void UpdateStoredCanes()
    {
        for (int i = 0; i < storedCanes.Length; i++)
            if (storedCanes[i] != null) storedCanes[i].SetActive(i < GreenBambooBag.Count);
    }

    public bool Contains(Vector3 worldPosition)
    {
        Vector3 p = transform.InverseTransformPoint(worldPosition);
        return Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.z) <= 0.5f && Mathf.Abs(worldPosition.y - transform.position.y) < 3f;
    }

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (SceneTransitionState.IsLoading)
        {
            Close(false);
            return;
        }
        if (Time.timeScale <= 0)
        {
            if (IsOpen)
            {
                CancelPointer();
                view.FinishingInput(false);
            }
            return;
        }
        Keyboard keyboard = Keyboard.current;
        if (!IsOpen)
        {
            var order = WorkshopOrder.Current;
            bool inArea = player != null && Contains(player.transform.position) &&
                !GameFlowModalState.IsInteractionBlocked;
            if (order?.CurrentLesson == WorkshopOrder.LessonBeat.Scrape)
            {
                if (inArea)
                    InteractionPromptUI.ShowAt("按 E 教艾琳刮青", transform);
                else if (wasInArea)
                    InteractionPromptUI.Hide();
                wasInArea = inArea;
                if (inArea && SceneTransitionManager.TryConsumeInteractPress())
                    OpenLesson();
                return;
            }
            bool canWork = order == null || order.CanWorkBamboo;
            // The last batch may have just consumed the player's only stalk.
            // Do not send them back to the forest over the newly available loom.
            if (!canWork && !order.DayEnded && order.IntroductionHint == null &&
                (!order.NeedsBamboo || order.IsTeachingDay || order.AwaitingReturnedCurtain))
                inArea = false;
            if (inArea) InteractionPromptUI.ShowAt(!canWork
                ? order.DayEnded ? "今日已收工" : order.IntroductionHint ?? (order.CanTakeReserve ? "去北街铁匠铺取备用竹" : "去竹林采青竹，或到杂货摊买斑竹")
                : Progress.IsProcessingBamboo ? "按 E 接着篾竹" : "按 E 进入篾竹工作台", transform);
            else if (wasInArea) InteractionPromptUI.Hide();
            wasInArea = inArea;
            if (inArea && canWork && (order == null ? keyboard?.eKey.wasPressedThisFrame == true
                : SceneTransitionManager.TryConsumeInteractPress())) Open();
            return;
        }
        if (Progress.Stage != BambooCraftProgress.Step.CraftFinished && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        if (lessonPhase == LessonPhase.Pupil)
        {
            DriveAilinScrape(keyboard?.spaceKey.wasPressedThisFrame == true);
            return;
        }
        if (lessonPhase == LessonPhase.Demo)
        {
            StrokeFromPointer();
            if (Progress.Stage != BambooCraftProgress.Step.Scraping)
                BeginAilinScrape();
            return;
        }
        var activeOrder = WorkshopOrder.Current;
        if (activeOrder?.DayEnded == true)
        {
            Close();
            return;
        }
        bool released = Mouse.current?.leftButton.isPressed != true && keyboard?.spaceKey.isPressed != true &&
                        keyboard?.rightArrowKey.isPressed != true;
        bool spaceDown = keyboard?.spaceKey.wasPressedThisFrame == true;
        flow.Tick(Progress, Time.deltaTime, released);
        view.SetFlowPresentation(flow.Offset, flow.Alpha, flow.AwaitingRelease);
        if (flow.BlocksInput)
        {
            CancelPointer();
            view.FinishingInput(false);
            activeOrder?.ObserveBamboo(Progress);
            return;
        }
        if (Progress.Stage == BambooCraftProgress.Step.CraftFinished)
        {
            activeOrder?.ObserveBamboo(Progress);
            view.Refresh();
            var mouse = Mouse.current;
            bool click = mouse?.leftButton.wasPressedThisFrame == true;
            if (click && view.HitResult(mouse.position.ReadValue(), false))
            {
                UIClickAudio.PlayClick();
                Close();
            }
            else if ((GreenBambooBag.Count > 0 || activeOrder?.SpottedBamboo > 0) &&
                click && view.HitResult(mouse.position.ReadValue(), true))
            {
                UIClickAudio.PlayClick();
                Progress.DismissResult();
                flow.Reset(true);
                view.Refresh();
            }
            return;
        }
        if (showScrapeNotice && Progress.Stage == BambooCraftProgress.Step.Scraping)
        {
            CancelPointer();
            view.ScrapeNotice(true);
            if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                UIClickAudio.PlayClick();
                TutorialProgress.MarkCompleted(ScrapeNotice);
                showScrapeNotice = false;
                releasingNotice = true;
                view.ScrapeNotice(false);
            }
            return;
        }
        if (releasingNotice)
        {
            if (Mouse.current?.leftButton.isPressed == true) return;
            releasingNotice = false;
        }
        if (Progress.Stage == BambooCraftProgress.Step.PlaceBamboo)
        {
            var mouse = Mouse.current;
            var supply = mouse != null ? view.PointAtStock(mouse.position.ReadValue()) : BambooSurfaceGraphic.Stock.None;
            bool click = supply != BambooSurfaceGraphic.Stock.None && mouse?.leftButton.wasPressedThisFrame == true;
            bool wantsSpotted = click ? supply == BambooSurfaceGraphic.Stock.Spotted : keyboard?.vKey.wasPressedThisFrame == true;
            if (click || wantsSpotted || spaceDown)
            {
                bool placed = wantsSpotted ? activeOrder != null && Progress.PlaceSpotted(activeOrder.TryTakeSpottedBamboo)
                    : Progress.Advance();
                if (placed)
                {
                    if (practiceProgress == null && !WorkshopPracticeMode.Enabled && activeOrder?.ShortWeave == true)
                        Progress.TieReference((activeOrder.Days & 1) != 0);
                    held = false;
                    if (mouse?.leftButton.isPressed == true) flow.Reset(true);
                }
                activeOrder?.ObserveBamboo(Progress);
                view.Refresh();
            }
            return;
        }
        if (Progress.IsFinishingStage)
        {
            held = false;
            bool pulling = Progress.Stage == BambooCraftProgress.Step.Drawing && keyboard?.spaceKey.isPressed == true;
            bool coaching = guideGate && Progress.Stage == BambooCraftProgress.Step.GatePassing &&
                Progress.GatesCompleted == 0;
            bool drawingActive = guideDraw && Progress.Stage == BambooCraftProgress.Step.Drawing;
            if (drawingActive && !pulling && (drawRelease || Progress.Tension >= .12f))
            {
                TutorialProgress.MarkCompleted(DrawGuideKey);
                guideDraw = drawRelease = false;
                view.SetDrawGuide(false, false);
            }
            bool waitingForDrawInput = drawingActive && guideDraw && (drawRelease || !pulling && Progress.DrawProgress == 0);
            if (Progress.Stage == BambooCraftProgress.Step.GatePassing)
                FeedFromPointer(keyboard, Mouse.current);
            else if (!waitingForDrawInput)
                Progress.TickFinishing(Time.deltaTime, false, pulling);
            if (drawingActive && guideDraw && !drawRelease && pulling &&
                (Progress.Tension >= .52f || Progress.DrawNeedsRelease))
            {
                drawRelease = true;
                view.SetDrawGuide(true, true);
            }
            if (coaching && Progress.GatesCompleted > 0)
            {
                TutorialProgress.MarkCompleted(GateGuideKey);
                guideGate = false;
                view.SetGateGuide(false);
            }
            WorkshopOrder.Current?.ObserveBamboo(Progress);
            view.FinishingInput(pulling);
            return;
        }
        StrokeFromPointer();
        if (guideBatch && Progress.Stage == BambooCraftProgress.Step.BatchFinished)
        {
            TutorialProgress.MarkCompleted(BatchGuideKey);
            guideBatch = false;
            view.SetFirstBatchGuide(false);
        }
        WorkshopOrder.Current?.ObserveBamboo(Progress);
    }

    void FeedFromPointer(Keyboard keyboard, Mouse mouse)
    {
        if (mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame))
        {
            Vector2 point = view.FeedPosition(mouse.position.ReadValue());
            if (mouse.leftButton.wasPressedThisFrame && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1)
            {
                gripOrigin = point;
                gripEdge = point.x;
                gripping = true;
            }
            if (gripping)
            {
                // Backtracking to regrip cannot cut the same section twice.
                float advance = Mathf.Max(0,point.x-gripEdge);
                gripEdge += advance;
                Progress.FeedStrip(advance / BambooCraftProgress.StrokeWidth, point.y-gripOrigin.y);
                if (mouse.leftButton.isPressed) return;
            }
        }
        gripping = false;
        if (Progress.Stage == BambooCraftProgress.Step.GatePassing)
            Progress.TickFinishing(Time.deltaTime, keyboard?.rightArrowKey.isPressed == true, false);
    }

    void StrokeFromPointer()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) { CancelPointer(); return; }
        Vector2 screen = mouse.position.ReadValue();
        view.ScreenToSurface(screen, out Vector2 point);
        if (mouse.leftButton.isPressed && !held)
        {
            held = true;
            Progress.BeginStroke(point);
            lastPoint = point;
            lastSampleTime = Time.unscaledTime;
        }
        int removed = 0;
        float speed = 0;
        if (held && mouse.leftButton.isPressed)
        {
            Vector2 delta = point - (Vector2)lastPoint;
            float distance = new Vector2(delta.x, delta.y * 0.18f).magnitude;
            if (distance > 0.0001f)
            {
                float dt = Mathf.Max(0.001f, Mathf.Min(Time.unscaledDeltaTime, Time.unscaledTime - lastSampleTime));
                speed = distance / dt;
                removed = Progress.Drag(point, dt);
                lastSampleTime = Time.unscaledTime;
                lastPoint = point;
            }
        }
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (held) Progress.Drag(point, Mathf.Max(0.001f, Time.unscaledDeltaTime));
            if (Progress.EndStroke()) view.PlaySplit();
            held = false;
        }
        view.Pointer(screen, held && mouse.leftButton.isPressed, speed, removed);
    }

    internal bool OpenLesson()
    {
        if (!Open(false, BambooCraftProgress.Step.Scraping, lesson: true))
            return false;
        Progress.BeginLessonScrape("先刮给艾琳看。按住左键，顺着竹青刮到净。");
        lessonPhase = LessonPhase.Demo;
        view.SetLesson(true, false, false, false);
        view.ShowKnife(false);
        view.Refresh();
        return true;
    }

    void BeginAilinScrape()
    {
        held = false;
        Progress.CancelStroke();
        Progress.BeginLessonScrape("换艾琳来刮。刀自己走。");
        lessonPhase = LessonPhase.Pupil;
        pupilX = 0f;
        pupilRow = 0;
        pupilPastJoint = pupilCautioned = false;
        Progress.BeginStroke(new Vector2(0f, PupilRows[0]));
        view.SetLesson(false, true, true, false);
        view.Refresh();
    }

    void DriveAilinScrape(bool callOut)
    {
        if (Progress.Stage != BambooCraftProgress.Step.Scraping)
        {
            FinishAilinScrape();
            return;
        }
        // The learner hesitates before the central knot. Let the teacher intervene
        // during the first pass, but never block the story waiting on a timed input.
        if (!pupilPastJoint && callOut && !pupilCautioned)
        {
            pupilCautioned = true;
            view.SetLesson(false, true, true, true);
            UIClickAudio.PlayClick();
        }
        float rate = pupilPastJoint ? .59f : pupilCautioned ? .37f : .15f;
        float next = Mathf.Min(1f, pupilX + Mathf.Min(.02f, rate * Time.deltaTime));
        float y = PupilRows[Mathf.Clamp(pupilRow, 0, PupilRows.Length - 1)];
        if (!pupilPastJoint && next >= .51f)
        {
            pupilPastJoint = true;
            view.SetLesson(false, true, false, pupilCautioned);
            if (!pupilCautioned)
            {
                Progress.Drag(new Vector2(.56f, y), .008f);
                next = .56f;
            }
        }
        int removed = Progress.Drag(new Vector2(next, y), Mathf.Max(.016f, Time.deltaTime));
        pupilX = next;
        view.Pointer(LessonScreen(next, y), true, rate, removed);
        if (Progress.Stage != BambooCraftProgress.Step.Scraping)
        {
            FinishAilinScrape();
            return;
        }
        if (pupilX < .98f)
            return;
        pupilX = 0f;
        pupilRow++;
        if (pupilRow >= PupilRows.Length)
            pupilRow = 0;
        Progress.EndStroke();
        Progress.BeginStroke(new Vector2(0f, PupilRows[pupilRow]));
    }

    void FinishAilinScrape()
    {
        string line = Progress.Damage > 0
            ? "艾琳，摸摸中间那道划痕。刚才刀尖一跳，竹肉就伤了。下回过竹节，手上得收一点。"
            : "艾琳，你刚才在竹节那儿收了一下，刀尖就没跳。摸摸，整片都是滑的。走，去编帘。";
        Close();
        AilinLessonTalk.Show(line, () =>
            WorkshopOrder.Current?.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape));
    }

    Vector2 LessonScreen(float x, float y)
    {
        RectTransform rect = view.SurfaceRect;
        Rect area = rect.rect;
        Vector3 world = rect.TransformPoint(new Vector3(
            Mathf.Lerp(area.xMin, area.xMax, x), Mathf.Lerp(area.yMin, area.yMax, y), 0f));
        return RectTransformUtility.WorldToScreenPoint(null, world);
    }

    public bool Open() => Open(false, BambooCraftProgress.Step.PlaceBamboo, false);

    public void OpenForPractice(BambooCraftProgress.Step step)
    {
        if (WorkshopPracticeMode.Enabled)
            Open(true, step, false);
    }

    internal bool Open(bool directPractice, BambooCraftProgress.Step step, bool lesson)
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerController>();
        if (IsOpen || player == null || (!directPractice && !Contains(player.transform.position)) ||
            SceneTransitionState.IsLoading || GameFlowModalState.IsInteractionBlocked)
            return false;
        cameraView = player.GameplayCamera != null ? player.GameplayCamera : Camera.main;
        if (cameraView == null) return false;
        var order = WorkshopOrder.Current;
        if (!lesson && order != null && !order.CanWorkBamboo)
            return false;
#if UNITY_EDITOR
        if (WorkshopPracticeMode.Enabled && !lesson)
            practiceProgress = BambooCraftProgress.CreatePractice(step, order?.HasUpgradedKnife == true, order?.HasDrawingComb == true);
#endif
        if (lesson)
            practiceProgress = new BambooCraftProgress(() => 0f, () => false);
        Progress.UpgradedKnife = !lesson && order?.HasUpgradedKnife == true;
        Progress.HasDrawingComb = !lesson && order?.HasDrawingComb == true;
        GameFlowModalState.Acquire(this);
        if (view == null) view = BambooWorkbenchView.Create(Progress);
        else
        {
            view.Bind(Progress);
            view.gameObject.SetActive(true);
        }
        bool eligible = !directPractice && !lesson && !WorkshopPracticeMode.Enabled && order != null;
        view.SetLesson(false, false, false, false);
        releasingNotice = false;
        view.ScrapeNotice(false);
        showScrapeNotice = !directPractice && !lesson && !WorkshopPracticeMode.Enabled && order != null &&
            !TutorialProgress.IsCompleted(ScrapeNotice) && !TutorialProgress.IsCompleted(BatchGuideKey);
        guideBatch = eligible && !TutorialProgress.IsCompleted(BatchGuideKey);
        guideGate = eligible && !TutorialProgress.IsCompleted(GateGuideKey);
        guideDraw = eligible && !TutorialProgress.IsCompleted(DrawGuideKey);
        drawRelease = false;
        view.SetGateGuide(guideGate);
        view.SetDrawGuide(guideDraw, false);
        view.SetFirstBatchGuide(guideBatch);
        view.ShowKnife(Progress.UpgradedKnife);
        playerEnabled = player.enabled;
        player.enabled = false;
        follow = cameraView.GetComponent<CameraFollow>();
        followEnabled = follow != null && follow.enabled;
        if (follow != null) follow.enabled = false;
        cameraPosition = cameraView.transform.position;
        cameraRotation = cameraView.transform.rotation;
        oldFov = cameraView.fieldOfView;
        wasOrthographic = cameraView.orthographic;
        oldOrthographicSize = cameraView.orthographicSize;
        Vector3 focus = workTable != null ? workTable.position + Vector3.up * 0.9f : transform.position + Vector3.up;
        cameraView.transform.position = focus + new Vector3(0, 3.1f, -1.3f);
        cameraView.transform.LookAt(focus);
        cameraView.orthographic = false;
        cameraView.fieldOfView = 48;
        oldCursorLock = Cursor.lockState; oldCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        IsOpen = true;
        gripping = false;
        Progress.PauseFeed();
        flow.Reset(true);
        view.SetFlowPresentation(0, 1, false);
        InteractionPromptUI.Hide();
        return true;
    }

    public void Close() => Close(true);

    void Close(bool waitForInteractRelease)
    {
        if (!IsOpen) return;
        // Flush the real session before hiding/teardown; never project lesson or preview materials.
        if (practiceProgress == null && lessonPhase == LessonPhase.None &&
            !GamePersistence.GameSessionBootstrap.IsSwitching)
            WorkshopInventory.CaptureCraft(BambooCraftSession.Current);
        Progress.DismissResult();
        flow.Reset();
        if (view != null) view.SetFlowPresentation(0, 1, false);
        CancelPointer();
        if (view != null) view.gameObject.SetActive(false);
        if (player != null) player.enabled = playerEnabled;
        if (cameraView != null)
        {
            cameraView.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            cameraView.fieldOfView = oldFov;
            cameraView.orthographic = wasOrthographic;
            cameraView.orthographicSize = oldOrthographicSize;
        }
        if (follow != null) follow.enabled = followEnabled;
        Cursor.lockState = oldCursorLock; Cursor.visible = oldCursorVisible;
        IsOpen = false;
        lessonPhase = LessonPhase.None;
        practiceProgress = null;
        GameFlowModalState.Release(this, waitForInteractRelease);
    }

    void CancelPointer()
    {
        held = gripping = false;
        Progress.PauseFeed();
        Progress.CancelStroke();
        if (view != null && view.gameObject.activeSelf) view.Pointer(Vector2.zero, false, 0, 0);
    }

    void OnApplicationFocus(bool focused)
    {
        if (focused || !IsOpen) return;
        gripping = false;
        if (!flow.IsTransitioning) flow.Reset(true);
        CancelPointer();
        view.FinishingInput(false);
    }
}
