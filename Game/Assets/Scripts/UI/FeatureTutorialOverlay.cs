using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Presentation and persisted pending/completed markers only; never performs a gameplay action.</summary>
[DefaultExecutionOrder(500)]
public sealed class FeatureTutorialOverlay : MonoBehaviour
{
    public const string Backpack = "feature.backpack", Handbook = "feature.handbook", TimeControl = "feature.time";
    static int closedFrame = -1;
    static readonly string[] Steps = { Backpack, Handbook, TimeControl };
    public static bool IsShowing => GameFlowModalState.HasOwner<FeatureTutorialOverlay>();
    public static bool ConsumesInput => IsShowing || closedFrame == Time.frameCount;
    public static void Request(string id)
    {
        if (!TutorialProgress.IsCompleted(id)) TutorialProgress.MarkCompleted(id + ".pending");
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => closedFrame = -1;
    WorkshopDayOverlay clock;
    Transform bag, book, money, clockIcon;
    GameObject view;
    TMP_Text caption;
    string active;
    Coroutine playback;
    IDisposable pause;
    PlayerController player;
    bool playerEnabled, cursorVisible;
    CursorLockMode cursorLock;
    float previousScale;
    int openedOn;
    Canvas raised;
    CanvasGroup pulse;
    bool ownCanvas, ownGroup, oldSorting;
    int oldOrder;
    float oldAlpha;
    public void Initialize(WorkshopHudV2 hud, WorkshopDayOverlay overlay, WorkshopFooterView footer)
    {
        clock = overlay; bag = footer.backpack.transform; book = footer.journal.transform; money = footer.funds.transform;
        clockIcon = hud.GetComponentsInChildren<Button>(true).First(x => x.name == "时间控制图标按钮").transform;
    }
    void LateUpdate()
    {
        if (view != null || clock == null || SceneTransitionState.IsLoading || GamePersistence.GameSessionBootstrap.IsSwitching ||
            GameFlowModalState.IsInteractionBlocked || WorkshopOrder.Current == null || WorkshopPracticeMode.Enabled ||
            WorkshopOrder.Current.CurrentPhase == WorkshopOrder.Phase.Opening) return;
        foreach (string id in Steps)
            if (!TutorialProgress.IsCompleted(id) && TutorialProgress.IsCompleted(id + ".pending")) { Show(id); break; }
    }
    void Update()
    {
        if (view == null || Time.frameCount == openedOn) return;
        if (Mouse.current?.leftButton.wasReleasedThisFrame == true) Close();
    }

    void Show(string id)
    {
        active = id;
        openedOn = Time.frameCount;
        previousScale = Time.timeScale; Time.timeScale = 0;
        pause = GamePersistence.SaveSafety.Pause("界面功能引导中。"); GameFlowModalState.Acquire(this);
        player = FindFirstObjectByType<PlayerController>(); playerEnabled = player != null && player.enabled;
        if (player != null) player.enabled = false;
        cursorVisible = Cursor.visible; cursorLock = Cursor.lockState; Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        view = new GameObject("首次功能引导", typeof(RectTransform)); view.transform.SetParent(transform, false);
        WorkshopStoryUI.ConfigureOverlay(view, 1500); view.GetComponent<Canvas>().overrideSorting = true;
        var root = (RectTransform)view.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        WorkshopStoryUI.Panel(root, "深色遮罩", new Rect(0, 0, 1, 1), new Color(.035f,.055f,.044f,.46f), true);
        var content = WorkshopStoryUI.Region(root, "中央内容", new Rect(.218f,.332f,.564f,.336f));
        var top = content.gameObject.AddComponent<Canvas>(); top.overrideSorting = true; top.sortingOrder = 1502;
        content.gameObject.AddComponent<GraphicRaycaster>();
        DialogueInk.Back(content, "竹叶笺");
        caption = WorkshopStoryUI.Region(content, "引导文字", new Rect(.045f, .294f, .91f, .594f)).gameObject.AddComponent<TextMeshProUGUI>();
        caption.font = GameUIFontSettings.Current.boldTMP; caption.fontStyle = FontStyles.Bold;
        caption.fontSize = 34; caption.enableAutoSizing = true; caption.fontSizeMin = 22; caption.fontSizeMax = 34;
        caption.alignment = TextAlignmentOptions.Center; caption.color = WorkshopStoryUI.Paper;
        caption.textWrappingMode = TextWrappingModes.Normal; caption.raycastTarget = false;
        WorkshopStoryUI.Button(content, "退出引导", "点击继续", new Rect(.28f, .102f, .44f, .158f), Color.clear, 24, Close);
        playback = StartCoroutine(Sequence(id));
    }
    IEnumerator Sequence(string id)
    {
        if (id == Backpack)
        {
            var order = WorkshopOrder.Current;
            string next = order == null ? "青竹已装进背包" : WorkshopJourney.Resolve(order).Line;
            caption.text = Lines("青竹已入袋，按“B”看背包", "<color=#FFD678>" + next + "</color>");
            yield return Flash(bag);
        }
        else if (id == Handbook)
        {
            caption.text = Lines("按 <color=#FFD678>N</color> 翻开手册，看看今天学会了什么", "新称号可以当落款，印在交出去的帘上。");
            yield return Flash(book);
        }
        else
        {
            var order = WorkshopOrder.Current;
            bool trip = order != null && WorkshopJourney.Suggest(order,WorkshopJourney.Stop.Wait) != WorkshopJourney.Errand.None;
            caption.text = Lines("点<color=#FFD678>左上角时钟</color>，选「等到帘干」",
                trip ? "也可以按 Tab 看支线。回来后，记得到晾晒架收帘。" : "帘干了到晾晒架按 E 收帘。");
            yield return Flash(clockIcon);
            clock.BeginTutorialPreview();
            // Give the first message a readable interval before replacing it.
            yield return new WaitForSecondsRealtime(2);
            caption.text = Lines("只想等帘干，就选「等到帘干」", "交齐再点<color=#FFD678>进入下一天</color>。收工后不能回到今天。");
            yield return Flash(money);
            yield return Flash(clock.TutorialNextDayTarget);
        }
    }
    static string Lines(params string[] lines) => "<line-height=148%>" + string.Join("\n", lines) + "</line-height>";
    IEnumerator Flash(Transform target)
    {
        RestoreHighlight();
        raised = target.GetComponent<Canvas>(); ownCanvas = raised == null;
        if (ownCanvas) raised = target.gameObject.AddComponent<Canvas>();
        oldSorting = raised.overrideSorting; oldOrder = raised.sortingOrder;
        raised.overrideSorting = true; raised.sortingOrder = 1501;
        pulse = target.GetComponent<CanvasGroup>(); ownGroup = pulse == null;
        if (ownGroup) pulse = target.gameObject.AddComponent<CanvasGroup>();
        oldAlpha = pulse.alpha;
        for (int i = 0; i < 3; i++)
            for (float t = 0; t < .85f; t += UnityEngine.Time.unscaledDeltaTime)
            {
                pulse.alpha = oldAlpha * (.78f + .22f * Mathf.Cos(t / .85f * Mathf.PI * 2)); yield return null;
            }
        pulse.alpha = oldAlpha;
        // Keep the last target at normal brightness above the dimmer until exit/next target.
    }
    void RestoreHighlight()
    {
        if (pulse != null) { pulse.alpha = oldAlpha; if (ownGroup) Destroy(pulse); }
        if (raised != null) { raised.overrideSorting = oldSorting; raised.sortingOrder = oldOrder; if (ownCanvas) Destroy(raised); }
        pulse = null; raised = null;
    }
    public void Close()
    {
        if (view == null) return;
        TutorialProgress.MarkCompleted(active); closedFrame = UnityEngine.Time.frameCount; Cleanup();
    }
    void Cleanup()
    {
        if (playback != null) StopCoroutine(playback); playback = null;
        RestoreHighlight();
        if (view == null) return;
        view.SetActive(false); Destroy(view); view = null;
        if (clock != null) clock.EndTutorialPreview();
        pause?.Dispose(); pause = null; GameFlowModalState.Release(this, false);
        if (!GamePersistence.GameSessionBootstrap.IsSwitching && !SceneTransitionState.IsLoading) UnityEngine.Time.timeScale = previousScale;
        if (player != null && !SceneTransitionState.IsLoading && !GamePersistence.GameSessionBootstrap.IsSwitching) player.enabled = playerEnabled;
        Cursor.visible = cursorVisible; Cursor.lockState = cursorLock;
    }
    void OnDisable() => Cleanup();
}
