using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

public sealed class FeatureTutorialTests
{
    [Test]
    public void IndependentCompletionAndPendingSurviveSnapshotsAndReset()
    {
        TutorialProgress.ResetForNewGame();
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Backpack);
        TutorialProgress.MarkCompleted(FeatureTutorialOverlay.Handbook);
        var snapshot = TutorialProgress.CaptureSnapshot();
        TutorialProgress.ResetForNewGame(); TutorialProgress.RestoreSnapshot(snapshot);
        Assert.IsTrue(TutorialProgress.IsCompleted(FeatureTutorialOverlay.Backpack + ".pending"));
        Assert.IsFalse(TutorialProgress.IsCompleted(FeatureTutorialOverlay.Backpack));
        Assert.IsTrue(TutorialProgress.IsCompleted(FeatureTutorialOverlay.Handbook));
        Assert.IsFalse(TutorialProgress.IsCompleted(FeatureTutorialOverlay.TimeControl));
        TutorialProgress.ResetForNewGame(); Assert.IsEmpty(TutorialProgress.CaptureSnapshot().CompletedSteps);
        Assert.IsNotNull(new GameStateSnapshot().Tutorial);
        TutorialProgress.RestoreSnapshot(null); Assert.IsEmpty(TutorialProgress.CaptureSnapshot().CompletedSteps);
    }
    [UnityTest]
    public IEnumerator OverlayPreservesHudBlocksClockAndRestoresControls()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        yield return new EnterPlayMode();
        yield return null; yield return null;
        var order = WorkshopOrder.Current;
        Object.FindFirstObjectByType<OpeningSequence>().CompleteImmediately();
        order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer(); GameFlowModalState.NotifyInteractReleased();
        TutorialProgress.ResetForNewGame();
        var guide = Object.FindFirstObjectByType<FeatureTutorialOverlay>(); Assert.IsNotNull(guide);
        var clock = Object.FindFirstObjectByType<WorkshopDayOverlay>();
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Backpack);
        yield return null; yield return null;
        Assert.IsTrue(FeatureTutorialOverlay.IsShowing); Assert.AreEqual(0, Time.timeScale);
        Assert.IsTrue(Object.FindFirstObjectByType<WorkshopFooterView>().gameObject.activeInHierarchy);
        Assert.IsFalse(GamePersistence.SaveSafety.CanAccumulate(true));
        var caption = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Single(x => x.name == "引导文字");
        Assert.AreSame(GameUIFontSettings.Current.boldTMP, caption.font);
        Assert.That(caption.text, Does.Contain("按“B”"));
        guide.Close(); yield return null; yield return null;
        Assert.IsTrue(TutorialProgress.IsCompleted(FeatureTutorialOverlay.Backpack)); Assert.AreEqual(1, Time.timeScale);
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Backpack); yield return null; Assert.IsFalse(FeatureTutorialOverlay.IsShowing);
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.Handbook); yield return null; yield return null;
        Assert.IsTrue(FeatureTutorialOverlay.IsShowing); guide.Close(); yield return null; yield return null;
        int day = order.Days, minute = order.Hour * 60 + order.Minute;
        var speed = order.Speed; bool expanded = clock.ClockExpanded;
        FeatureTutorialOverlay.Request(FeatureTutorialOverlay.TimeControl); yield return null; yield return null;
        Assert.That(caption == null, Is.True);
        yield return new WaitForSecondsRealtime(5.2f);
        Assert.IsTrue(clock.ClockExpanded);
        var next = clock.GetComponentsInChildren<Button>(true).Single(x => x.name == "进入下一天"); Assert.IsFalse(next.interactable);
        Assert.AreEqual(Selectable.Transition.None, next.transition, "Disabled preview must retain its original artwork colors");
        next.onClick.Invoke();
        foreach (var button in clock.GetComponentsInChildren<Button>(true).Where(x => x.name.StartsWith("时间 · ")))
        { Assert.IsFalse(button.interactable); button.onClick.Invoke(); }
        Assert.AreEqual(day, order.Days); Assert.AreEqual(speed, order.Speed); Assert.AreEqual(minute, order.Hour * 60 + order.Minute);
        yield return new WaitForSecondsRealtime(5.2f);
        var stageTwo = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Single(x => x.name == "引导文字");
        Assert.That(stageTwo.text, Does.Contain("<color=#FFD678>进入下一天</color>")); Assert.That(stageTwo.text, Does.Contain("不能回到今天"));
        Assert.AreEqual(1501, next.GetComponent<Canvas>().sortingOrder);
        Assert.AreEqual(1, next.GetComponent<CanvasGroup>().alpha, .01f);
        Assert.AreEqual(minute, order.Hour * 60 + order.Minute);
        var oldBackground = InputSystem.settings.backgroundBehavior;
        var oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent();
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return new WaitForSecondsRealtime(.15f);
        Assert.IsTrue(FeatureTutorialOverlay.IsShowing, "退出引导要用鼠标点击");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return WorkshopOrderSceneTests.PointerTap("退出引导");
        Assert.IsFalse(FeatureTutorialOverlay.IsShowing);
        Assert.AreEqual(expanded, clock.ClockExpanded, "Clock expansion was not restored");
        Assert.IsTrue(TutorialProgress.IsCompleted(FeatureTutorialOverlay.TimeControl));
        InputSystem.RemoveDevice(keyboard); InputSystem.settings.backgroundBehavior = oldBackground; InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
        yield return new ExitPlayMode();
    }
    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
        TutorialProgress.ResetForNewGame(); GameFlowModalState.NotifyInteractReleased();
    }
}
