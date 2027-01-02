using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Distance-based entry point for an existing NPC. Dialogue content and order creation are delegated
/// to the assigned IDialogueEntryPoint implementation. No collider, Rigidbody, or NPC placement is changed.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NpcCharacter))]
public sealed class NpcDialogueInteraction : MonoBehaviour
{
    [SerializeField] MonoBehaviour dialogueEntryPoint;
    [SerializeField] string promptText = "按 E 交谈";
    [SerializeField, Min(0.25f)] float interactionRadius = 3f;

    PlayerController scenePlayer;
    PlayerController nearbyPlayer;
    PlayerController lockedPlayer;
    bool lockedPlayerWasEnabled;
    bool dialogueOpen;
    NpcCharacter speaker;
    string topicKey, topicName;
    int topicNumber = int.MinValue;
    bool conversationStarted;
    CameraFollow dialogueCamera;
    WorkshopOrder.Phase? storyPhase;
    bool allowDuringProduction;
    Transform markerPivot;
    Text markerLabel;
    NpcCharacter bucketCharacter;
    Text ambientLabel;
    Transform ambientPivot;
    float nextAmbientCheck;
    float ambientUntil;
    int lastAmbientLine = -1;
    static readonly string[][] MarketLines =
    {
        new[] { "刀口磨亮了，劈竹才省力。", "木梭收好了，别让线头打结。", "手艺活不急，工具得趁手。" },
        new[] { "茶刚沏好，歇歇脚吧。", "今天的茶香，顺着街都飘过去了。", "走累了就来坐坐。" },
        new[] { "那片斑竹，我可看着呢。", "竹子长得好，也要好好养。", "路上慢些，别踩了竹笋。" },
        new[] { "斑竹在这儿，慢慢挑。", "要买要卖，都来摊上看看。", "好竹料得看纹路。" },
        new[] { "罗纹帘的纹路，得细细看。", "好帘子难得，我再等等。", "这一趟但愿能寻到称心的帘子。" },
        new[] { "夜里有东西要出手，来找我。", "残次的竹丝，也不是没人收。", "做买卖嘛，价钱可以商量。" },
        null,
        new[] { "府上的纸，验的时候可得仔细。", "天色晚些再来问差事吧。", "纸张怕潮，搬运时留神。" }
    };
    float markerHeight = 2.15f;
    bool StoryAvailable
    {
        get
        {
            if (dialogueEntryPoint is IDialogueAvailability availability && !availability.IsDialogueAvailable)
                return false;
            if (!storyPhase.HasValue)
                return true;
            WorkshopOrder order = WorkshopOrder.Current;
            return order != null && (order.CurrentPhase == storyPhase ||
                (dialogueEntryPoint is TemporaryDialogueEntryPoint dialogue && dialogue.HasReminderFor(order.CurrentPhase)) ||
                (allowDuringProduction && order.CurrentPhase is WorkshopOrder.Phase.Production
                    or WorkshopOrder.Phase.ReadyToSubmit or WorkshopOrder.Phase.OrderComplete));
        }
    }

    public static bool AnyDialogueOpen { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDialogueState() => AnyDialogueOpen = false;
    public bool IsDialogueOpen => dialogueOpen;
    public bool PlayerIsInRange => nearbyPlayer != null;
    public string PromptText => promptText;
    public float InteractionRadius => interactionRadius;
    public MonoBehaviour DialogueEntryPointComponent => dialogueEntryPoint;
    bool IsBucket => dialogueEntryPoint is VillageMarketDialogue { MerchantRole: VillageMarketDialogue.Role.XiaoPiBucket };
    bool IsObject => IsBucket || dialogueEntryPoint is VillageSignpostDialogue;
    internal bool CanInteractFrom(PlayerController player) => isActiveAndEnabled && player != null &&
        !dialogueOpen && StoryAvailable && IsWithinInteractionRadius(player.transform.position);

    NpcDialogueInteraction[] neighbours;

    internal static void ShareConversationArea(params NpcDialogueInteraction[] members)
    {
        foreach (var member in members)
            if (member) member.neighbours = members;
    }

    // A shared prompt and the E key must resolve to the same speaker, regardless
    // of Update order. Registration order breaks exact ties. No scene-wide scans.
    bool HasFocus(PlayerController player)
    {
        if (neighbours == null) return true;
        NpcDialogueInteraction nearest = null;
        float best = float.PositiveInfinity;
        foreach (var speaker in neighbours)
        {
            if (!speaker || !speaker.CanInteractFrom(player)) continue;
            var delta = player.transform.position - speaker.transform.position;
            float d = delta.x * delta.x + delta.z * delta.z;
            if (d >= best) continue;
            best = d;
            nearest = speaker;
        }
        return nearest == this;
    }

    void Awake()
    {
        speaker = GetComponent<NpcCharacter>();
        EnsureMarker();
        nextAmbientCheck = Time.unscaledTime + UnityEngine.Random.Range(5f, 20f);
        if (dialogueEntryPoint is VillageMarketDialogue { MerchantRole: VillageMarketDialogue.Role.XiaoPiBucket })
        {
            bucketCharacter = GetComponent<NpcCharacter>();
            bucketCharacter.SetNameplateVisible(false);
        }
    }

    void Update()
    {
        RefreshNearbyPlayer();
        UpdateMarker();
        UpdateAmbientDialogue();

        if (dialogueOpen || nearbyPlayer == null || !StoryAvailable || GameFlowModalState.IsInteractionBlocked || SceneTransitionState.IsLoading)
            return;


        if (SceneTransitionManager.TryConsumeInteractPress())
            TryBeginInteraction();
    }

    void UpdateAmbientDialogue()
    {
        if (dialogueEntryPoint is not VillageMarketDialogue market || market.MerchantRole == VillageMarketDialogue.Role.XiaoPiBucket)
            return;
        var lines = MarketLines[(int)market.MerchantRole];
        bool nearby = scenePlayer != null && IsWithinAmbientRadius(scenePlayer.transform.position);
        bool visibleMerchant = market.MerchantRole is not (VillageMarketDialogue.Role.Collector or VillageMarketDialogue.Role.NightTrader) ||
            market.IsDialogueAvailable;
        bool available = visibleMerchant && nearby && !GameFlowModalState.IsModalOpen &&
            !SceneTransitionState.IsLoading && !dialogueOpen;
        if (!available)
        {
            if (ambientPivot != null) ambientPivot.gameObject.SetActive(false);
            ambientUntil = 0f;
            return;
        }
        float now = Time.unscaledTime;
        if (ambientUntil > now)
        {
            if (ambientPivot != null && Camera.main != null)
                ambientPivot.rotation = Quaternion.LookRotation(ambientPivot.position - Camera.main.transform.position, Vector3.up);
            return;
        }
        if (ambientPivot != null) ambientPivot.gameObject.SetActive(false);
        if (now < nextAmbientCheck) return;
        nextAmbientCheck = now + UnityEngine.Random.Range(30f, 55f);
        if (UnityEngine.Random.value >= .4f) return;
        EnsureAmbientLabel();
        int index = UnityEngine.Random.Range(0, lastAmbientLine < 0 ? lines.Length : lines.Length - 1);
        if (lastAmbientLine >= 0 && index >= lastAmbientLine) index++;
        lastAmbientLine = index;
        ambientLabel.text = lines[index];
        ambientPivot.gameObject.SetActive(true);
        ambientUntil = now + 4f;
    }

    bool IsWithinAmbientRadius(Vector3 playerPosition)
    {
        Vector3 delta = playerPosition - transform.position;
        delta.y = 0f;
        float radius = Mathf.Max(7f, interactionRadius * 2.5f);
        return delta.sqrMagnitude <= radius * radius;
    }

    void EnsureAmbientLabel()
    {
        if (ambientPivot != null) return;
        var root = new GameObject("AmbientDialogue", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        ambientPivot = root.transform;
        ambientPivot.localPosition = Vector3.up * (markerHeight + 1.1f);
        var rect = (RectTransform)ambientPivot;
        rect.sizeDelta = new Vector2(800f, 100f);
        rect.localScale = Vector3.one * .012f;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 26;
        var child = new GameObject("Text", typeof(RectTransform), typeof(Text));
        child.transform.SetParent(root.transform, false);
        ambientLabel = child.GetComponent<Text>();
        ambientLabel.rectTransform.anchorMin = Vector2.zero;
        ambientLabel.rectTransform.anchorMax = Vector2.one;
        ambientLabel.rectTransform.offsetMin = ambientLabel.rectTransform.offsetMax = Vector2.zero;
        ambientLabel.alignment = TextAnchor.MiddleCenter;
        ambientLabel.fontSize = 28;
        ambientLabel.color = Color.white;
        ambientLabel.raycastTarget = false;
        InteractionPromptUI.EnsureChineseFont(ambientLabel);
        var outline = child.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, .9f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    void RefreshNearbyPlayer()
    {
        if (scenePlayer == null)
            scenePlayer = UnityEngine.Object.FindFirstObjectByType<PlayerController>();

        bool wasInRange = nearbyPlayer != null;
        bool isInRange = scenePlayer != null && IsWithinInteractionRadius(scenePlayer.transform.position)
            && HasFocus(scenePlayer);
        nearbyPlayer = isInRange ? scenePlayer : null;

        if (wasInRange && !isInRange && !dialogueOpen && InteractionPromptUI.CurrentMessage == promptText)
            InteractionPromptUI.Hide();
    }

    bool IsWithinInteractionRadius(Vector3 playerPosition)
    {
        Vector3 delta = playerPosition - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= interactionRadius * interactionRadius;
    }

    public bool TryBeginInteraction()
    {
        RefreshNearbyPlayer();
        if (dialogueOpen || nearbyPlayer == null || !StoryAvailable || GameFlowModalState.IsInteractionBlocked || SceneTransitionState.IsLoading)
            return false;

        IDialogueEntryPoint entryPoint = dialogueEntryPoint as IDialogueEntryPoint;
        if (entryPoint == null)
        {
            Debug.LogError("NPC dialogue entry point must implement IDialogueEntryPoint.", this);
            return false;
        }

        dialogueOpen = true;
        AnyDialogueOpen = true;
        Camera viewCamera = Camera.main;
        dialogueCamera = viewCamera != null ? viewCamera.GetComponent<CameraFollow>() : null;
        if (dialogueCamera != null)
            dialogueCamera.SetDialogueFocus(transform);
        lockedPlayer = nearbyPlayer;
        lockedPlayerWasEnabled = lockedPlayer.enabled;
        if (lockedPlayerWasEnabled)
            lockedPlayer.enabled = false;

        GameFlowModalState.Acquire(this);
        InteractionPromptUI.HideImmediate();

        bool accepted = false;
        try
        {
            accepted = entryPoint.TryBeginDialogue(this, NotifyDialogueClosed);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
        }

        if (!accepted && dialogueOpen)
            NotifyDialogueClosed();
        if (accepted && entryPoint is not VillageSignpostDialogue)
        {
            conversationStarted = dialogueOpen;
            if (!dialogueOpen) MarkHeard();
            var npc = GetComponent<NpcCharacter>();
            if (dialogueOpen) npc.SetTalking(true);
            if (WorkshopOrder.Current is { } order)
                order.Journal.Meet(npc.DisplayName, order.DayName, gameObject.scene.name);
        }
        return accepted;
    }

    /// <summary>Dialogue implementations call this callback, directly or via the supplied Action.</summary>
    public void NotifyDialogueClosed()
    {
        if (!dialogueOpen)
            return;

        if (conversationStarted)
        {
            MarkHeard();
            conversationStarted = false;
        }
        ClearDialoguePresentation();
        if (lockedPlayer != null && lockedPlayerWasEnabled)
            lockedPlayer.enabled = true;

        lockedPlayer = null;
        lockedPlayerWasEnabled = false;
        GameFlowModalState.Release(this);
    }

    void ClearDialoguePresentation()
    {
        if (dialogueOpen && TryGetComponent<NpcCharacter>(out var npc)) npc.SetTalking(false);
        dialogueOpen = false;
        AnyDialogueOpen = false;
        if (dialogueCamera != null)
            dialogueCamera.SetDialogueFocus(null);
        dialogueCamera = null;
    }

    public void Configure(MonoBehaviour entryPoint, string prompt, float radius = 3f)
    {
        dialogueEntryPoint = entryPoint;
        promptText = string.IsNullOrWhiteSpace(prompt) ? "按 E 交谈" : prompt;
        interactionRadius = Mathf.Max(0.25f, radius);
        if (Application.isPlaying)
            EnsureMarker();
    }

    public void ConfigureStoryPhase(WorkshopOrder.Phase phase, bool availableDuringProduction = false)
    {
        storyPhase = phase;
        allowDuringProduction = availableDuringProduction;
    }

    public void ConfigureMarkerHeight(float height)
    {
        markerHeight = Mathf.Max(.5f, height);
        if (markerPivot != null)
            markerPivot.localPosition = Vector3.up * markerHeight;
    }

    // Only a new conversation or request should bring back the diamond.
    // Do not key it to general order revisions (time, shopping and inventory changes).
    string Topic(WorkshopOrder order)
    {
        if (speaker == null) speaker = GetComponent<NpcCharacter>();
        string name = speaker.DisplayName;
        int topic = 0;
        if (dialogueEntryPoint is VillageMarketDialogue market)
        {
            bool greeting = order.Days == 1 && order.CurrentPhase is WorkshopOrder.Phase.Village or WorkshopOrder.Phase.Home;
            topic = 100 + 10 * (int)market.MerchantRole + (market.MerchantRole switch
            {
                VillageMarketDialogue.Role.TeaOwner => greeting ? 0 : order.OfficialTipUnlocked ? 2 : 1,
                VillageMarketDialogue.Role.Blacksmith or VillageMarketDialogue.Role.GoodsMerchant => greeting ? 1 : 0,
                VillageMarketDialogue.Role.OfficialSteward => greeting ? 0 : 1,
                VillageMarketDialogue.Role.LiAunt => order.GroveAttemptEnded ? 1 : 0,
                VillageMarketDialogue.Role.XiaoPiBucket => order.CanSabotageXiaoPi ? 1 : 0,
                _ => 0
            });
        }
        else if (dialogueEntryPoint is WorkshopCustomerDialogue)
        {
            topic = order.IsTeachingDay ? 300 + (order.LessonAdviceGiven ? 4 : order.LessonPrepared ? 1 : 0) + order.PaperStep * 10
                : order.PendingTrial ? 201 : order.NeedsThreadRepair ? 202 : order.NeedsWarpRepair ? 203 :
                  order.CurrentPhase == WorkshopOrder.Phase.ReadyToSubmit ? 204 : 200;
        }
        else if (storyPhase == WorkshopOrder.Phase.Home)
        {
            topic = order.IsTeachingDay && order.TaughtLesson.HasValue ? 6 :
                order.CurrentPhase == WorkshopOrder.Phase.Village ? -1 : order.Days;
        }
        else if (name == "小皮") topic = order.Days is 2 or 3 ? order.Days : 1;
        if (topicKey == null || topicName != name || topicNumber != topic)
        {
            topicName = name;
            topicNumber = topic;
            topicKey = $"talk.{name}.{topic}";
        }
        return topicKey;
    }

    void MarkHeard()
    {
        if (WorkshopOrder.Current is not { } order) return;
        TutorialProgress.MarkCompleted(Topic(order));
        GamePersistence.SaveSafety.StateChanging();
    }

    bool HasUnheardTopic()
    {
        if (dialogueEntryPoint is VillageSignpostDialogue or NorthStreetDialogue) return true;
        if (WorkshopOrder.Current is not { } order) return true;
        if (dialogueEntryPoint is VillageMarketDialogue market &&
            market.OutstandingRequest(order) is bool pending) return pending;
        if (storyPhase == order.CurrentPhase) return true;
        if (dialogueEntryPoint is WorkshopCustomerDialogue &&
            (order.ReturnToZhou || order.NeedsThreadRepair || order.NeedsWarpRepair ||
             order.CanTeachLesson && !order.LessonPrepared)) return true;
        return !TutorialProgress.IsCompleted(Topic(order));
    }

    void UpdateMarker()
    {
        EnsureMarker();
        bool showPrompt = nearbyPlayer != null && StoryAvailable && !dialogueOpen &&
            !GameFlowModalState.IsInteractionBlocked && !SceneTransitionState.IsLoading;
        // 水桶和编帘台的范围重叠。沿用水桶自己的头顶提示，避免工作台重复显示。
        if (dialogueEntryPoint is VillageMarketDialogue { MerchantRole: VillageMarketDialogue.Role.XiaoPiBucket })
        {
            InteractionPromptUI.TrackLocalPrompt(markerLabel, showPrompt);
            if (bucketCharacter == null)
                bucketCharacter = GetComponent<NpcCharacter>();
            bucketCharacter.SetNameplateVisible(showPrompt);
        }

        // Show the bucket from the start without consuming the loom's first E press.
        bool previewBucket = IsBucket && WorkshopOrder.Current is { CanDoSideQuests: true, HasCompletedFirstWeave: false };
        bool visible = showPrompt || (previewBucket || StoryAvailable) && !dialogueOpen &&
            !GameFlowModalState.IsModalOpen && HasUnheardTopic() &&
            !SceneTransitionState.IsLoading &&
            !(WorkshopOrder.Current != null && dialogueEntryPoint is TemporaryDialogueEntryPoint dialogue &&
                dialogue.HasReminderFor(WorkshopOrder.Current.CurrentPhase));
        if (markerPivot.gameObject.activeSelf != visible)
            markerPivot.gameObject.SetActive(visible);
        if (!visible)
            return;

        bool explainBucket = previewBucket && nearbyPlayer != null;
        bool text = showPrompt || explainBucket;
        string caption = explainBucket ? "编好首张帘后可查看" : showPrompt ? promptText : IsObject ? "!" : "◆";
        if (markerLabel.text != caption) markerLabel.text = caption;
        markerLabel.fontSize = text ? 28 : IsObject ? 72 : 54;
        markerLabel.color = text && !IsObject ? Color.white : IsObject
            ? new Color32(255, 220, 79, 255)
            : new Color32(244, 244, 235, 255);
        ((RectTransform)markerPivot).sizeDelta = new Vector2(text ? 480 : 100, 100);
        markerPivot.localPosition = Vector3.up *
            (markerHeight + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.5f)) * .12f);
        Camera camera = Camera.main;
        if (camera != null)
            markerPivot.rotation = Quaternion.LookRotation(markerPivot.position - camera.transform.position, Vector3.up);
    }

    void EnsureMarker()
    {
        if (markerPivot != null)
            return;
        var root = new GameObject("DialogueMarker", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        markerPivot = root.transform;
        markerPivot.localPosition = Vector3.up * markerHeight;
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 25;
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(100f, 100f);
        rootRect.localScale = Vector3.one * .012f;

        var labelObject = new GameObject("Marker", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(root.transform, false);
        markerLabel = labelObject.GetComponent<Text>();
        markerLabel.rectTransform.anchorMin = Vector2.zero;
        markerLabel.rectTransform.anchorMax = Vector2.one;
        markerLabel.rectTransform.offsetMin = markerLabel.rectTransform.offsetMax = Vector2.zero;
        markerLabel.text = IsObject ? "!" : "◆";
        markerLabel.alignment = TextAnchor.MiddleCenter;
        markerLabel.fontSize = 72;
        markerLabel.fontStyle = FontStyle.Bold;
        markerLabel.color = new Color32(255, 220, 79, 255);
        markerLabel.raycastTarget = false;
        InteractionPromptUI.EnsureChineseFont(markerLabel);
        var outline = labelObject.AddComponent<Outline>();
        outline.effectColor = new Color(.12f, .07f, .02f, .96f);
        outline.effectDistance = new Vector2(2f, -2f);
        WorkshopMarkerGraphic.Attach(markerLabel, transform, true);
        root.SetActive(false);
    }

    void OnValidate()
    {
        interactionRadius = Mathf.Max(0.25f, interactionRadius);
    }

    void OnDisable()
    {
        InteractionPromptUI.Hide();
        if (markerPivot != null)
            markerPivot.gameObject.SetActive(false);
        if (ambientPivot != null)
            ambientPivot.gameObject.SetActive(false);
        ambientUntil = 0f;

        if (dialogueOpen)
        {
            ClearDialoguePresentation();
            if (lockedPlayer != null && lockedPlayerWasEnabled)
                lockedPlayer.enabled = true;
        }

        lockedPlayer = null;
        lockedPlayerWasEnabled = false;
        nearbyPlayer = null;
        GameFlowModalState.Release(this, false);
    }

    void OnDrawGizmosSelected()
    {
        Color previous = Gizmos.color;
        Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.75f);
        Gizmos.DrawWireSphere(transform.position, interactionRadius);
        Gizmos.color = previous;
    }
}
