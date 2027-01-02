using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>轻量剧情对话：支持多句、两项选择与生产阶段闲聊。</summary>
[DisallowMultipleComponent]
public sealed class TemporaryDialogueEntryPoint : MonoBehaviour, IDialogueEntryPoint
{
    [SerializeField, TextArea(2, 5)]
    string placeholderMessage = "Temporary dialogue entry point.\nThe order/dialogue system can be connected here.";

    GameObject dialogueRoot;
    Text messageLabel;
    DialoguePanelV2 presentation;
    CursorLockMode oldCursorLock;
    bool oldCursorVisible;
    Action closedCallback;
    Func<WorkshopOrder,string[]> storyAtMeeting;
    Func<WorkshopOrder,string> casualAtMeeting;
    string[] storyMessages = Array.Empty<string>();
    string[] storyChoices = Array.Empty<string>();
    string[] casualMessages = Array.Empty<string>();
    string[] informationalMessages = Array.Empty<string>();
    string[] activeMessages = Array.Empty<string>();
    bool activeCompletesStory;
    bool isOpen;
    bool awaitingChoice;
    int messageIndex;
    int selectedChoice;
    WorkshopOrder.Phase? storyPhase;
    bool canDebriefLesson;
    bool activeDebrief;
    WorkshopOrder.Phase? reminderPhase;
    string[] reminderMessages = Array.Empty<string>();

    public bool IsOpen => isOpen;
    public bool IsAwaitingChoice => awaitingChoice;
    public int MessageIndex => messageIndex;
    public int SelectedChoice => selectedChoice;

    public void ConfigureStory(WorkshopOrder.Phase phase, string message) =>
        ConfigureStory(phase, new[] { message });

    public void ConfigureStory(WorkshopOrder.Phase phase, string[] messages, string[] choices = null)
    {
        storyAtMeeting = null;
        casualAtMeeting = null;
        storyPhase = phase;
        storyMessages = messages ?? Array.Empty<string>();
        storyChoices = choices ?? Array.Empty<string>();
    }

    internal void ConfigureLiveLines(Func<WorkshopOrder,string[]> story, Func<WorkshopOrder,string> casual)
    {
        storyAtMeeting = story;
        casualAtMeeting = casual;
    }

    public void ConfigureCasual(params string[] messages) => casualMessages = messages ?? Array.Empty<string>();

    /// <summary>Reusable non-quest dialogue that never advances WorkshopOrder state.</summary>
    public void ConfigureInformation(params string[] messages) =>
        informationalMessages = messages ?? Array.Empty<string>();

    internal void EnableLessonDebrief() => canDebriefLesson = true;

    public void ConfigureReminder(WorkshopOrder.Phase phase, params string[] messages)
    {
        reminderPhase = phase;
        reminderMessages = messages ?? Array.Empty<string>();
    }

    public bool HasReminderFor(WorkshopOrder.Phase phase) =>
        reminderPhase == phase && reminderMessages.Length > 0;

    public bool TryBeginDialogue(NpcDialogueInteraction source, Action onDialogueClosed)
    {
        if (isOpen)
            return false;
        EnsureView();
        oldCursorLock = Cursor.lockState;
        oldCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        presentation.ResetSpeaker(source.GetComponent<NpcCharacter>()?.DisplayName ?? source.gameObject.name);
        var order = WorkshopOrder.Current;
        bool reminder = order != null && HasReminderFor(order.CurrentPhase);
        bool informational = !reminder && informationalMessages.Length > 0;
        activeDebrief = !reminder && !informational && canDebriefLesson && order?.TaughtLesson.HasValue == true &&
            order.CurrentPhase == WorkshopOrder.Phase.OrderComplete;
        // NPCs may already be in the scene when the first choice or a delivery happens.
        if (order != null && !reminder && !informational && !activeDebrief)
        {
            if (storyAtMeeting != null && order.CurrentPhase == storyPhase)
                storyMessages = storyAtMeeting(order);
            else if (casualAtMeeting != null && order.CanExplore)
                casualMessages = new[] { casualAtMeeting(order) };
        }
        bool casual = !reminder && !informational && !activeDebrief && casualMessages.Length > 0 &&
            order?.CanExplore == true && order.CurrentPhase != storyPhase;
        activeMessages = reminder ? reminderMessages
            : informational ? informationalMessages
            : activeDebrief ? new[] { order.PaperLesson ? "舅舅：艾琳说，那张纸是她自己捞的。来，把这五天的账算一算。" : "舅舅：艾琳说，那张帘是她自己做的。来，把这五天的账算一算。" }
            : casual ? casualMessages
            : storyMessages.Length > 0 ? storyMessages : new[] { placeholderMessage };
        activeCompletesStory = !reminder && !informational && !casual && !activeDebrief;
        messageIndex = 0;
        selectedChoice = 0;
        awaitingChoice = false;
        closedCallback = onDialogueClosed;
        dialogueRoot.SetActive(true);
        isOpen = true;
        RenderCurrent();
        if (activeCompletesStory && storyPhase.HasValue && order?.CurrentPhase == storyPhase.Value)
            SceneBgmController.NotifyVillageStoryBeat("story." + storyPhase.Value, order);
        return true;
    }

    void AdvanceDialogue()
    {
        if (!isOpen || awaitingChoice) return;
        if (messageIndex + 1 < activeMessages.Length)
        {
            messageIndex++;
            RenderCurrent();
            return;
        }
        if (activeCompletesStory && storyChoices.Length > 0)
        {
            awaitingChoice = true;
            RenderCurrent();
            return;
        }
        CloseDialogue();
    }

    void ConfirmChoice()
    {
        if (!awaitingChoice)
            return;
        if (storyPhase == WorkshopOrder.Phase.Village && activeCompletesStory)
            WorkshopOrder.Current?.AnswerAtBridge(selectedChoice);
        awaitingChoice = false;
        CloseDialogue();
    }

    void RenderCurrent()
    {
        if (messageLabel == null)
            return;
        presentation.Display(activeMessages.Length == 0 ? new[] { placeholderMessage } : activeMessages,
            messageIndex, awaitingChoice, activeCompletesStory ? storyChoices : Array.Empty<string>(),
            OnChoiceClicked);
    }

    void OnChoiceClicked(int index)
    {
        selectedChoice = index;
        ConfirmChoice();
    }

    public void CloseDialogue() => CloseDialogue(true);

    void CloseDialogue(bool confirmed)
    {
        if (!isOpen)
            return;
        isOpen = false;
        Cursor.lockState = oldCursorLock;
        Cursor.visible = oldCursorVisible;
        awaitingChoice = false;
        if (dialogueRoot != null)
            dialogueRoot.SetActive(false);
        Action callback = closedCallback;
        closedCallback = null;
        callback?.Invoke();
        if (confirmed && activeDebrief)
            WorkshopOrder.Current?.CloseDay();
        else if (confirmed && activeCompletesStory && storyPhase.HasValue)
            {
            if (storyPhase.Value == WorkshopOrder.Phase.Home)
                WorkshopOrder.Current?.AcceptCourtyardOrder(selectedChoice);
            else
                WorkshopOrder.Current?.CloseIntroduction(storyPhase.Value, selectedChoice);
        }
    }

    void EnsureView()
    {
        if (dialogueRoot != null)
            return;
        dialogueRoot = new GameObject("StoryDialogueCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        dialogueRoot.transform.SetParent(transform, false);
        Canvas canvas = dialogueRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 320;
        CanvasScaler scaler = dialogueRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;

        RectTransform canvasRect = dialogueRoot.GetComponent<RectTransform>();
        Image dimmer = CreateImage(canvasRect, "Dimmer", Vector2.zero, Vector2.one, new Color(.025f, .06f, .045f, .19f));
        dimmer.raycastTarget = true;
        dimmer.rectTransform.offsetMin = dimmer.rectTransform.offsetMax = Vector2.zero;
        Image panel = CreateImage(canvasRect, "DialoguePanel", new Vector2(.14f, .07f), new Vector2(.86f, .39f),
            new Color(.08f, .065f, .05f, .98f));
        panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;

        var labelObject = new GameObject("Message", typeof(RectTransform), typeof(Text));
        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.SetParent(panel.transform, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(48f, 30f);
        labelRect.offsetMax = new Vector2(-48f, -30f);
        messageLabel = labelObject.GetComponent<Text>();
        messageLabel.fontSize = 30;
        messageLabel.alignment = TextAnchor.MiddleCenter;
        messageLabel.color = new Color(.95f, .9f, .8f, 1f);
        messageLabel.raycastTarget = false;
        messageLabel.supportRichText = true;
        InteractionPromptUI.EnsureChineseFont(messageLabel);
        presentation = dialogueRoot.AddComponent<DialoguePanelV2>();
        WorkshopStoryUI.EnsureEventSystem(transform);
        presentation.Build(panel, messageLabel, AdvanceDialogue);
        dialogueRoot.SetActive(false);
    }

    static Image CreateImage(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    void OnDisable()
    {
        if (isOpen)
            CloseDialogue(false);
    }
}
