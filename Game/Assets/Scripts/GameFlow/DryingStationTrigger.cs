using UnityEngine;
using UnityEngine.UI;

/// <summary>晾晒架交互与世界空间倒计时。阴干期间玩家可自由离开工坊。</summary>
[DisallowMultipleComponent]
public sealed class DryingStationTrigger : MonoBehaviour
{
    const float InteractionDistance = 3f;
    const string Prompt = "按 E 将漆帘放上晾晒架阴干";

    PlayerController player;
    Transform countdownPivot;
    Text countdownLabel;
    int displayedRevision = -1;
    const string CollectPrompt = "按 E 收取阴干帘，放入背包";
    string shownPrompt;
    AudioSource pickupSource;

    void Awake()
    {
        EnsureCountdownView();
        WorldInteractionAudio.Preload();
        pickupSource = gameObject.AddComponent<AudioSource>();
        pickupSource.playOnAwake = false;
        pickupSource.spatialBlend = 0f;
        pickupSource.loop = false;
        pickupSource.volume = .65f;
        pickupSource.clip = WorldInteractionAudio.Pickup;
    }

    void Update()
    {
        WorkshopOrder order = WorkshopOrder.Current;
        if (order == null)
            return;

        UpdateCountdown(order);
        if (player == null)
            player = FindFirstObjectByType<PlayerController>();

        bool inRange = player != null && !GameFlowModalState.IsInteractionBlocked &&
            !SceneTransitionState.IsLoading && HorizontalDistanceSquared(player.transform.position, transform.position)
            <= InteractionDistance * InteractionDistance;
        bool collect = inRange && order.CanCollectDried;
        string prompt = collect ? CollectPrompt : inRange && order.CanStartDrying ? Prompt : null;
        if (prompt != null)
            InteractionPromptUI.ShowAt(prompt, transform);
        else if (shownPrompt != null && InteractionPromptUI.CurrentMessage == shownPrompt)
            InteractionPromptUI.Hide();
        shownPrompt = prompt;
        // Keep the rack status clear of the station interaction line.
        if (countdownPivot.gameObject.activeSelf)
            countdownPivot.localPosition = new Vector3(0, prompt == null ? 2.6f : 3.85f, 0);

        if (prompt == null || !SceneTransitionManager.TryConsumeInteractPress()) return;
        if (collect)
        {
            if (order.TryCollectDried() && pickupSource.clip != null)
                pickupSource.Play();
        }
        else order.BeginDrying();
        InteractionPromptUI.HideImmediate();
        shownPrompt = null;
        UpdateCountdown(order);
    }

    void LateUpdate()
    {
        if (countdownPivot == null || !countdownPivot.gameObject.activeSelf || Camera.main == null)
            return;
        // The screen overlay is translucent. Don't leave numbers behind its copy.
        countdownLabel.enabled = !GameFlowModalState.IsModalOpen;
        countdownPivot.rotation = Quaternion.LookRotation(
            countdownPivot.position - Camera.main.transform.position, Vector3.up);
    }

    void UpdateCountdown(WorkshopOrder order)
    {
        if (displayedRevision == order.Revision)
            return;
        displayedRevision = order.Revision;
        bool visible = order.IsDrying || order.RackReadyCount > 0;
        countdownPivot.gameObject.SetActive(visible);
        if (!visible)
            return;

        if (!order.IsDrying)
        {
            countdownLabel.text = $"阴干完成 ×{order.RackReadyCount} · 待取";
            countdownLabel.color = new Color32(174, 232, 154, 255);
            return;
        }

        int remaining = order.RemainingDryingMinutes;
        countdownLabel.text = order.RackReadyCount > 0
            ? $"待取 ×{order.RackReadyCount}  ·  阴干中 {remaining / 60:00}:{remaining % 60:00}"
            : $"阴干中 ×{order.DryingCurtains}    最快 {remaining / 60:00}:{remaining % 60:00}";
        countdownLabel.color = new Color32(255, 238, 190, 255);
    }

    void EnsureCountdownView()
    {
        if (countdownPivot != null)
            return;
        var root = new GameObject("DryingCountdown", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        countdownPivot = root.transform;

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 40;
        RectTransform canvasRect = root.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(430f, 90f);
        canvasRect.localScale = Vector3.one * .012f;

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(root.transform, false);
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        background.GetComponent<Image>().color = new Color(.12f, .08f, .04f, .88f);

        var label = new GameObject("Time", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(root.transform, false);
        countdownLabel = label.GetComponent<Text>();
        countdownLabel.rectTransform.anchorMin = Vector2.zero;
        countdownLabel.rectTransform.anchorMax = Vector2.one;
        countdownLabel.rectTransform.offsetMin = new Vector2(15f, 8f);
        countdownLabel.rectTransform.offsetMax = new Vector2(-15f, -8f);
        countdownLabel.alignment = TextAnchor.MiddleCenter;
        countdownLabel.fontSize = 36;
        countdownLabel.resizeTextForBestFit = true;
        countdownLabel.resizeTextMinSize = 18;
        countdownLabel.resizeTextMaxSize = 34;
        countdownLabel.fontStyle = FontStyle.Bold;
        countdownLabel.raycastTarget = false;
        InteractionPromptUI.EnsureChineseFont(countdownLabel);
        root.SetActive(false);
    }

    static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0f;
        return delta.sqrMagnitude;
    }

    void OnDisable()
    {
        if (shownPrompt != null && InteractionPromptUI.CurrentMessage == shownPrompt)
            InteractionPromptUI.Hide();
        shownPrompt = null;
    }
}
