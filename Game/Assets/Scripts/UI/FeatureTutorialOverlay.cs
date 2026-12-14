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
        if (view != null && Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
    }
    void Show(string id)
    {
        active = id;
        previousScale = Time.timeScale; Time.timeScale = 0;
        pause = GamePersistence.SaveSafety.Pause("界面功能引导中。"); GameFlowModalState.Acquire(this);
        player = FindFirstObjectByType<PlayerController>(); playerEnabled = player != null && player.enabled;
        if (player != null) player.enabled = false;
        cursorVisible = Cursor.visible; cursorLock = Cursor.lockState; Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        view = new GameObject("首次功能引导", typeof(RectTransform)); view.transform.SetParent(transform, false);
        WorkshopStoryUI.ConfigureOverlay(view, 1500); view.GetComponent<Canvas>().overrideSorting = true;
        var root = (RectTransform)view.transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        WorkshopStoryUI.Panel(root, "深色遮罩", new Rect(0, 0, 1, 1), new Color(0, 0, 0, .72f), true);
        var content = WorkshopStoryUI.Region(root, "中央内容", new Rect(.18f, .25f, .64f, .5f));
        var top = content.gameObject.AddComponent<Canvas>(); top.overrideSorting = true; top.sortingOrder = 1502;
        content.gameObject.AddComponent<GraphicRaycaster>();
        caption = WorkshopStoryUI.Region(content, "引导文字", new Rect(0, .2f, 1, .8f)).gameObject.AddComponent<TextMeshProUGUI>();
        caption.font = GameUIFontSettings.Current.boldTMP; caption.fontStyle = FontStyles.Bold;
        caption.fontSize = 34; caption.enableAutoSizing = true; caption.fontSizeMin = 22; caption.fontSizeMax = 34;
        caption.alignment = TextAlignmentOptions.Center; caption.color = WorkshopStoryUI.Paper;
        caption.textWrappingMode = TextWrappingModes.Normal; caption.raycastTarget = false;
        WorkshopStoryUI.Button(content, "退出引导", "按 Esc 退出", new Rect(.32f, .02f, .36f, .12f), Color.clear, 26, Close);
        playback = StartCoroutine(Sequence(id));
    }
    IEnumerator Sequence(string id)
    {
        if (id == Backpack)
        {
            caption.text = Lines("你收获到了制作宣纸帘的第一种材料！", "如果想要随时查看材料或工具，按“B”或点击“背包”图标。", "继续收集材料吧！");
            yield return Flash(bag);
        }
        else if (id == Handbook)
        {
            caption.text = Lines("你拥有一本“手册”，可以记录你遇到的人和事，包括你积累到的一切有关宣纸帘的工艺与事项。", "按“N”或点击“手册”图标可以随时查看。", "这也许会影响你未来的命运喔！");
            yield return Flash(book);
        }
        else
        {
            caption.text = Lines("如果觉得等待太漫长，你可以去周边进行探索。", "或者，自己想办法让时间过得快一点。");
            yield return Flash(clockIcon);
            clock.BeginTutorialPreview();
            // Give the first message a readable interval before replacing it.
            yield return new WaitForSecondsRealtime(2);
            caption.text = Lines("如果你觉得今天已经获得了<size=100%><b><color=#FF633D>足够资金</color></b></size>，可以提前进入下一天。", "这一操作<color=#FF3535>不可逆</color>，请深思！");
            yield return Flash(money);
            yield return Flash(clock.TutorialNextDayTarget);
        }
    }
    static string Lines(params string[] lines) => "<line-height=150%>" + string.Join("\n\n", lines) + "</line-height>";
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
