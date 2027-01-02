using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>A marked grove with an active patrol and a real-time chop QTE.</summary>
[DisallowMultipleComponent]
public sealed class VillageSpottedGrove : MonoBehaviour
{
    public const float SightRange = 5.5f;
    public const float SightHalfAngle = 38f;
    public const float QteSeconds = 5f;
    public const int QtePresses = 8;

    [SerializeField] Transform entrance;
    [SerializeField] Transform bamboo;
    [SerializeField] Transform patrolDog;
    [SerializeField] Transform[] patrolRoute;
    [SerializeField] GameObject harvestableStalks;
    [SerializeField] GameObject sightMarker;

    static VillageSpottedGrove active;
    PlayerController player;
    SettlementExitController timingLock;
    VillageActivityView timingView;
    Text sneakHint;
    RectTransform alertLevel;
    float alert;
    internal float Suspicion => alert;
    internal bool ChopAvailable { get; private set; }
    int waypoint;
    int presses;
    float deadline;
    bool timing;
    bool readingRules;
    bool nearEntrance;
    string entrancePrompt;
    internal bool ShowingEntranceHint => nearEntrance && InteractionPromptUI.CurrentMessage == entrancePrompt;
    GameObject qteMeters;
    Image timeFill;
    Image pressFill;
    AudioSource sounds, chopSource;
    AudioClip chopClip;
    bool ownsChopClip;
    AudioClip coverClip;
    AudioClip alarmClip;
    int displayedTenths = -1;
    int displayedPresses = -1;
    SpottedGroveGate gate;
    bool guarding;
    bool guardArmed;
    float nextBark;
    public bool IsGuarding => guarding;

    void Awake() => gate = GetComponentInChildren<SpottedGroveGate>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => active = null;

    public static bool IsSneaking => active != null;
    public bool IsTiming => timing;

    public void Configure(Transform start, Transform clump, Transform dog, Transform[] route, GameObject stalks, GameObject sight)
    {
        entrance = start;
        bamboo = clump;
        patrolDog = dog;
        patrolRoute = route;
        harvestableStalks = stalks;
        sightMarker = sight;
    }

    void Update()
    {
        var order = WorkshopOrder.Current;
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player != null && gate != null && gate.TickVisit(player.transform.position))
            StopSneaking();
        if (harvestableStalks != null && order != null && harvestableStalks.activeSelf == order.SpottedGroveHarvested)
            harvestableStalks.SetActive(!order.SpottedGroveHarvested);

        Keyboard keyboard = Keyboard.current;
        if (timingLock != null && timingLock.IsSettlementActive)
        {
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (timing)
                    Resolve(order, caught: true);
                else
                    CloseTimingView();
            }
            else if (timing)
                TickChop(order, keyboard);
            return;
        }

        if (order == null || !order.CanVisitSpottedGrove || SceneTransitionState.IsLoading)
        {
            StopSneaking();
            HideEntrancePrompt();
            return;
        }
        if (GameFlowModalState.IsInteractionBlocked)
            return;

        if (order.SpottedGroveHarvested && player != null && FlatDistance(player.transform.position, entrance.position) > 8f)
            guardArmed = true;
        if (guardArmed && order.SpottedGroveHarvested && gate != null && gate.IsOpen == false && player != null &&
            FlatDistance(player.transform.position, entrance.position) < 7f)
        {
            guarding = true;
            GuardEntrance();
        }
        else if (!guarding) WalkPatrol();
        if (player == null)
            player = FindFirstObjectByType<PlayerController>();
        if (player == null || entrance == null || bamboo == null)
            return;
        Vector3 position = player.transform.position;
        if (active != this)
        {
            CheckEntrance(order, position);
            return;
        }

        ChopAvailable = false;
        if (keyboard?.escapeKey.wasPressedThisFrame == true || FlatDistance(position, entrance.position) > 19f)
        {
            StopSneaking();
            if (gate != null && !gate.IsInside(position)) gate.Close();
            return;
        }
        bool spotted = patrolDog != null && SeesPlayer(patrolDog.position, patrolDog.forward, position);
        alert = AdvanceAlert(alert, spotted, spotted ? FlatDistance(patrolDog.position, position) : SightRange, Time.deltaTime);
        alertLevel.anchorMax = new Vector2(.04f + .92f * alert, .092f);
        if (alert >= 1)
        {
            Resolve(order, caught: true);
            return;
        }
        bool nearBamboo = FlatDistance(position, bamboo.position) <= 2.15f;
        string message = spotted ? "黄狗正看这边，快躲开！" : alert >= .35f ? "先等等，让黄狗放松警惕" : nearBamboo ? "按空格砍斑竹   ·   Esc 放弃" :
            "避开黄狗，靠近<color=#FFD589>紫色斑竹</color>    ·    Esc 放弃";
        if (sneakHint.text != message)
            sneakHint.text = message;
        ChopAvailable = nearBamboo && !spotted && alert < .35f;
        if (ChopAvailable && keyboard?.spaceKey.wasPressedThisFrame == true)
            BeginChop();
    }

    void CheckEntrance(WorkshopOrder order, Vector3 position)
    {
        bool inRange = FlatDistance(position, entrance.position) <= 2.35f;
        if (!inRange)
        {
            HideEntrancePrompt();
            return;
        }
        if (gate != null && gate.IsOpen)
        {
            HideEntrancePrompt();
            return;
        }
        entrancePrompt = order.GroveAttemptEnded ? "黄狗变警觉了，无法偷取" :
            "按E撬开锁，进入斑竹地";
        nearEntrance = true;
        InteractionPromptUI.ShowAt(entrancePrompt, entrance);
        if (!order.CanStealSpottedBamboo || !SceneTransitionManager.TryConsumeInteractPress())
            return;
        BeginSneaking();
    }

    void GuardEntrance()
    {
        if (patrolDog == null) return;
        Vector3 target = entrance.position - transform.right * 1.4f;
        target.y = patrolDog.position.y;
        patrolDog.position = Vector3.MoveTowards(patrolDog.position, target, Time.deltaTime * 6f);
        Vector3 toward = player.transform.position - patrolDog.position;
        toward.y = 0;
        if (toward.sqrMagnitude > .01f) patrolDog.rotation = Quaternion.LookRotation(toward);
        if (Time.time >= nextBark && FlatDistance(player.transform.position, entrance.position) < 7f)
        {
            EnsureTimingView();
            sounds.PlayOneShot(alarmClip, 2.2f);
            ChopPop.Spawn(patrolDog.position + Vector3.up * 1.8f, "汪！", 1.35f);
            nextBark = Time.time + .85f;
        }
    }

#if UNITY_EDITOR
    internal void PreviewResult(PlayerController visitor, bool caught)
    {
        PreviewVisit(visitor, false);
        Resolve(WorkshopOrder.Current, caught);
    }

    internal void PreviewVisit(PlayerController visitor, bool chop)
    {
        player = visitor;
        SegmentPractice.MoveNear(visitor, entrance.position + transform.right * .8f);
        BeginSneaking();
        if (active != this) throw new System.InvalidOperationException("无法开始斑竹地潜行。");
        if (!chop) return;
        SegmentPractice.MoveNear(visitor, bamboo.position - transform.right);
        BeginChop();
    }
#endif

    void BeginSneaking()
    {
        if (WorkshopOrder.Current?.BeginSpottedBambooAttempt() != true)
        {
            CloseTimingView();
            return;
        }
        EnsureTimingView();
        timingLock.CloseAndResume();
        if (gate != null) gate.Open();
        active = this;
        alert = 0;
        ChopAvailable = false;
        HideEntrancePrompt();
        if (sneakHint == null)
            BuildSneakHint();
        sneakHint.transform.parent.gameObject.SetActive(true);
        if (sightMarker != null)
            sightMarker.SetActive(true);
    }

    void WalkPatrol()
    {
        if (patrolDog == null || patrolRoute == null || patrolRoute.Length == 0)
            return;
        Vector3 target = patrolRoute[waypoint].position;
        Vector3 delta = target - patrolDog.position;
        delta.y = 0f;
        if (delta.sqrMagnitude <= .02f)
        {
            waypoint = (waypoint + 1) % patrolRoute.Length;
            return;
        }
        patrolDog.rotation = Quaternion.RotateTowards(patrolDog.rotation,
            Quaternion.LookRotation(delta), Time.deltaTime * 315f);
        patrolDog.position = Vector3.MoveTowards(patrolDog.position,
            new Vector3(target.x, patrolDog.position.y, target.z), Time.deltaTime * 1.9f);
    }

    // A passing glance gives the player time to react. Close contact still
    // catches them. Briefly stepping out does not reset suspicion.
    internal static float AdvanceAlert(float value, bool spotted, float distance, float dt)
    {
        if (spotted && distance < .55f) return 1f;
        float duration = Mathf.Lerp(.34f, .86f, Mathf.InverseLerp(.8f, SightRange, distance));
        return Mathf.Clamp01(value + Mathf.Clamp(dt, 0, .1f) * (spotted ? 1f / duration : -1.55f));
    }

    public static bool SeesPlayer(Vector3 dogPosition, Vector3 facing, Vector3 playerPosition)
    {
        Vector3 offset = playerPosition - dogPosition;
        offset.y = 0f;
        if (offset.sqrMagnitude > SightRange * SightRange)
            return false;
        return offset.sqrMagnitude < .25f || Vector3.Angle(facing, offset) <= SightHalfAngle;
    }

    void BuildSneakHint()
    {
        var root = new GameObject("潜行提示层", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var bg = WorkshopStoryUI.Region(root.transform, "潜行", new Rect(.29f, .19f, .42f, .073f));
        DialogueInk.Back(bg, "潜行墨底", true);
        alertLevel = WorkshopStoryUI.Panel(bg, "黄狗警觉", new Rect(.04f,.044f,0,.048f),
            new Color32(248,129,73,255)).rectTransform;
        sneakHint = WorkshopStoryUI.Label(bg.transform, "潜行操作", "", new Rect(.03f, .08f, .94f, .84f),
            27, WorkshopStoryUI.Paper, bold: true);
    }

    void BeginChop()
    {
        EnsureTimingView();
        if (!timingLock.BeginSettlement(timingView.Root))
            return;
        readingRules = true;
        qteMeters.SetActive(false);
        sneakHint.transform.parent.gameObject.SetActive(false);
        timingView.SetContent("偷取斑竹 · 操作规则",
            "砍竹会惊动黄狗。开始后，在 5 秒内连按空格 8 次，用竹叶沙沙声掩住砍竹声。\n\n阅读期间暂停游戏内时间，倒计时尚未开始。确认后开始操作；Esc 放弃本次进入。");
        timingView.SetOption(0,"准备好了，开始砍竹",StartTimedChop);
    }

    void StartTimedChop()
    {
        if (!readingRules || timingLock == null || !timingLock.IsSettlementActive) return;
        readingRules = false;
        timing = true;
        presses = 0;
        displayedTenths = displayedPresses = -1;
        deadline = Time.unscaledTime + QteSeconds;
        sneakHint.transform.parent.gameObject.SetActive(false);
        timingView.SetContent("硬竹节发出了响声！", "");
        qteMeters.SetActive(true);
        chopSource.pitch = WorldInteractionAudio.NextChopPitch();
        chopSource.Play();
        DrawChopTime(QteSeconds);
    }

    void TickChop(WorkshopOrder order, Keyboard keyboard)
    {
        float remaining = deadline - Time.unscaledTime;
        if (remaining <= 0f)
        {
            Resolve(order, caught: true);
            return;
        }
        if (keyboard?.spaceKey.wasPressedThisFrame == true)
        {
            presses++;
            sounds.PlayOneShot(coverClip, .65f);
        }
        if (presses >= QtePresses)
            Resolve(order, caught: false);
        else
            DrawChopTime(remaining);
    }

    void DrawChopTime(float remaining)
    {
        int tenths = Mathf.CeilToInt(Mathf.Max(0, remaining) * 10);
        if (tenths == displayedTenths && presses == displayedPresses) return;
        displayedTenths = tenths;
        displayedPresses = presses;
        timingView.SetBody($"黄狗听见了响动！连按空格，用竹叶沙沙声掩住砍竹声。\n\n还剩 {tenths / 10f:0.0} 秒    空格 {presses}/{QtePresses}");
        timeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(remaining / QteSeconds), 1);
        timeFill.color = remaining < 1.5f ? new Color32(179, 62, 47, 255) : WorkshopStoryUI.Green;
        pressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)presses / QtePresses), 1);
    }

    void Resolve(WorkshopOrder order, bool caught)
    {
        bool resolved = order != null && order.TryResolveSpottedBambooTheft(caught);
        StopSneaking();
        if (!resolved)
        {
            CloseTimingView();
            return;
        }
        EnsureTimingView();
        qteMeters.SetActive(false);
        if (caught) sounds.PlayOneShot(alarmClip);
        else if (WorldInteractionAudio.Pickup != null)
            sounds.PlayOneShot(WorldInteractionAudio.Pickup);
        timingView.ShowReceipt(caught ? "被李婶逮住了" : "斑竹到手",
            caught ? "黄狗一叫，李婶就提着灯出来了。" : "带回了两根斑竹。整张帘都用斑竹，订单基价翻倍。",
            caught ? $"赔礼  −{WorkshopOrder.SpottedBambooPenalty} 元" : "斑竹  +2 根",
            WorkshopOrder.Honor.BambooSuspect, "回到村里", CloseTimingView);
        if (!timingLock.IsSettlementActive)
            timingLock.BeginSettlement(timingView.Root);
    }

    void EnsureTimingView()
    {
        if (timingView != null)
            return;
        timingLock = gameObject.AddComponent<SettlementExitController>();
        timingView = new VillageActivityView(transform, LeaveTimingView);
        qteMeters = WorkshopStoryUI.Panel(timingView.Root.transform, "掩声进度层", new Rect(.28f, .46f, .44f, .18f), Color.clear).gameObject;
        DialogueInk.Back(qteMeters.transform, "墨底");
        WorkshopStoryUI.Label(qteMeters.transform, "剩余时间标签", "剩余时间", new Rect(0, .76f, 1, .24f), 24, DialogueInk.Ivory);
        var timeTrack = WorkshopStoryUI.Panel(qteMeters.transform, "剩余时间条", new Rect(0, .55f, 1, .15f), WorkshopStoryUI.Wood);
        timeFill = WorkshopStoryUI.Panel(timeTrack.transform, "时间填充", new Rect(0, 0, 1, 1), WorkshopStoryUI.Green);
        WorkshopStoryUI.Label(qteMeters.transform, "掩声进度标签", "掩声进度", new Rect(0, .24f, 1, .24f), 24, DialogueInk.Ivory);
        var pressTrack = WorkshopStoryUI.Panel(qteMeters.transform, "掩声进度条", new Rect(0, 0, 1, .15f), WorkshopStoryUI.Wood);
        pressFill = WorkshopStoryUI.Panel(pressTrack.transform, "掩声填充", new Rect(0, 0, 0, 1), WorkshopStoryUI.Green);
        qteMeters.SetActive(false);
        sounds = gameObject.AddComponent<AudioSource>();
        sounds.playOnAwake = false;
        sounds.volume = .35f;
        chopClip = WorldInteractionAudio.Chop(1);
        ownsChopClip = chopClip == null;
        if (ownsChopClip) chopClip = CreateSound("斑竹硬节咔声", .18f, 180, .75f);
        chopSource = gameObject.AddComponent<AudioSource>();
        chopSource.playOnAwake = false;
        chopSource.loop = false;
        chopSource.spatialBlend = 0f;
        chopSource.volume = sounds.volume;
        chopSource.clip = chopClip;
        coverClip = CreateSound("竹叶掩声", .12f, 950, .95f);
        alarmClip = CreateBark();
    }

    void LeaveTimingView()
    {
        if (timing)
            Resolve(WorkshopOrder.Current, caught: true);
        else
            CloseTimingView();
    }

    void CloseTimingView()
    {
        readingRules = false;
        // Being caught returns the player outside; a successful visit keeps the gate
        // open until the player physically walks out.
        if (gate != null && gate.IsOpen && WorkshopOrder.Current?.SpottedGroveHarvested != true &&
            player != null && !IsSneaking)
        {
            var controller = player.GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            player.transform.position = entrance.position + transform.right * 1.2f + Vector3.up * .1f;
            if (controller != null) controller.enabled = wasEnabled;
            gate.Close();
        }
        StopSneaking();
        if (qteMeters != null) qteMeters.SetActive(false);
        if (timingLock != null)
            timingLock.CloseAndResume();
    }

    void StopSneaking()
    {
        if (active != this)
            return;
        active = null;
        timing = false;
        if (sneakHint != null)
            sneakHint.transform.parent.gameObject.SetActive(false);
        if (sightMarker != null)
            sightMarker.SetActive(false);
    }

    void HideEntrancePrompt()
    {
        if (nearEntrance && InteractionPromptUI.CurrentMessage == entrancePrompt)
            InteractionPromptUI.Hide();
        nearEntrance = false;
    }

    void OnDisable()
    {
        if (chopSource != null) chopSource.Stop();
        // Leaving a scene during the live QTE must not erase the risk or award materials.
        if (timing && active == this && Application.isPlaying && !GamePersistence.GameSessionBootstrap.IsSwitching)
            WorkshopOrder.Current?.TryResolveSpottedBambooTheft(caught: true);
        CloseTimingView();
        HideEntrancePrompt();
    }

    void OnDestroy()
    {
        if (ownsChopClip && chopClip != null) Destroy(chopClip);
        if (coverClip != null) Destroy(coverClip);
        if (alarmClip != null) Destroy(alarmClip);
    }

    static AudioClip CreateBark()
    {
        const int rate = 22050;
        var samples = new float[rate * 3 / 5];
        uint noise = 711u;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)rate;
            float t = time < .29f ? time : time - .31f;
            if (t < 0 || t > .24f) continue;
            float envelope = Mathf.Min(1f,t / .008f) * Mathf.Exp(-t * 17f);
            float phase = 2 * Mathf.PI * (190f * t - 130f * t * t);
            noise = noise * 1664525u + 1013904223u;
            float rasp = ((noise >> 8) / 16777215f * 2 - 1) * .16f;
            float voiced = Mathf.Sin(phase) * .5f + Mathf.Sin(phase * 2) * .25f + Mathf.Sin(phase * 3) * .12f;
            samples[i] = Mathf.Clamp((voiced + rasp) * envelope * 1.5f,-1,1);
        }
        var clip = AudioClip.Create("黄狗警报", samples.Length, 1, rate, false);
        clip.SetData(samples,0);
        return clip;
    }

    static AudioClip CreateSound(string name, float seconds, float frequency, float noiseMix)
    {
        const int rate = 22050;
        var samples = new float[Mathf.CeilToInt(rate * seconds)];
        uint noise = 173u;
        for (int i = 0; i < samples.Length; i++)
        {
            noise = noise * 1664525u + 1013904223u;
            float hiss = ((noise >> 8) / 16777215f) * 2f - 1f;
            float t = (float)i / rate;
            float envelope = Mathf.Sin(Mathf.PI * i / samples.Length) * Mathf.Exp(-t * 13);
            samples[i] = envelope * Mathf.Lerp(Mathf.Sin(2 * Mathf.PI * frequency * t), hiss, noiseMix);
        }
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
}
