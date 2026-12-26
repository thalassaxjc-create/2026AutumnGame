using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class BambooFinishingTests
{
    bool restoreSettings, oldBackground;
    int oldFrameRate;
    InputSettings.BackgroundBehavior oldInputBackground;
    InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;

    static BambooCraftProgress Ready()
    {
        var model = new BambooCraftProgress(() => 0.5f, () => true);
        PrepareFine(model);
        return model;
    }

    [UnityTest]
    public IEnumerator PendingGateAndDrawingGuidesStayVisibleAcrossRebind()
    {
        yield return new EnterPlayMode();
        var model = Ready();
        Assert.IsTrue(model.Advance());
        var view = BambooWorkbenchView.Create(model);
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var type = typeof(BambooWorkbenchView);
        void SetGuide(string method, params object[] args) => type.GetMethod(method, flags).Invoke(view, args);
        var action = (UnityEngine.UI.Text)type.GetField("action", flags).GetValue(view);
        SetGuide("SetGateGuide", true);
        SetGuide("SetDrawGuide", true, false);
        view.SetFlowPresentation(0, 1, false);
        view.Refresh();
        Assert.That(action.isActiveAndEnabled, Is.True);
        Assert.That(action.text, Does.Contain("空格"));
        Assert.That(action.fontStyle, Is.EqualTo(FontStyle.Bold));
        PassGates(model);
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.DrawingReady));
        view.Refresh();
        Assert.That(action.text, Does.Contain("开始抽丝"));
        Assert.IsTrue(model.BeginDrawingGroup());
        view.Refresh();
        Assert.That(action.text, Does.Contain("长按空格"));
        yield return null;
        Assert.That(action.isActiveAndEnabled, Is.True);
        Assert.That(action.text, Does.Contain("长按空格"));
        SetGuide("SetDrawGuide", true, true);
        view.Refresh();
        Assert.That(action.text, Is.EqualTo("松开空格"));
        // Rebinding after Esc must restore the pending lesson's initial cue.
        view.gameObject.SetActive(false);
        type.GetMethod("Bind", flags).Invoke(view, new object[] { model });
        view.gameObject.SetActive(true);
        SetGuide("SetDrawGuide", true, false);
        view.Refresh();
        Assert.That(action.isActiveAndEnabled, Is.True);
        Assert.That(action.text, Does.Contain("长按空格"));
        SetGuide("SetDrawGuide", false, false);
        view.Refresh();
        Assert.That(action.text, Is.Empty);
        Object.Destroy(view.gameObject);
        yield return null;
        yield return new ExitPlayMode();
    }

    [Test]
    public void FirstGateCueLeadsToCleanCrossing()
    {
        var model = Ready();
        Assert.IsTrue(model.Advance());
        var cue = typeof(BambooCraftProgress).GetProperty("NeedsGuideLift",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        int lifts = 0;
        for (int i = 0; i < 200 && model.GatesCompleted == 0; i++)
        {
            bool tap = !model.InFlight || (bool)cue.GetValue(model);
            if (tap) lifts++;
            model.TickFinishing(.016f, tap, false);
        }
        Assert.Greater(lifts, 1);
        Assert.AreEqual(1, model.GatesCompleted);
        Assert.IsFalse(model.GateDamaged);
        Assert.IsFalse((bool)cue.GetValue(model));
    }

    [Test]
    public void FourProcessedPiecesAreRequiredAndReservedOnlyOnce()
    {
        var empty = new BambooCraftProgress(() => 0.5f, () => false);
        Assert.That(empty.BeginGates(), Is.False);
        Assert.That(empty.BeginDrawingGroup(), Is.False);
        var model = Ready();
        Assert.That(model.FineCount, Is.EqualTo(4));
        Assert.That(model.Advance(), Is.True);
        Assert.That(model.FineCount, Is.Zero);
        Assert.That(model.BeginGates(), Is.False);
        Assert.That(model.Advance(), Is.False);
        Assert.That(model.BeginDrawingGroup(), Is.False);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(4)]
    public void ScrapedDefectsContinueWithoutExtraBambooAndRetainQuality(int defectivePieces)
    {
        int bambooStock = 1;
        int pieceRoll = 0;
        var model = new BambooCraftProgress(() => pieceRoll < BambooCraftProgress.PiecesPerBatch
            ? (pieceRoll++ < defectivePieces ? 0f : .99f) : .5f, () => bambooStock > 0 && bambooStock-- > 0);
        PrepareFine(model, defectivePieces);
        Assert.That(bambooStock, Is.Zero);
        Assert.That(model.Advance(), Is.True, "Space must enter the gates after all four pieces are scraped.");
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.GatePassing));
        Assert.That(model.InheritedDefectivePieces, Is.EqualTo(defectivePieces));
        Assert.That(model.ProcessedPieceCount, Is.Zero);
        Assert.That(model.Advance(), Is.False);
        PassGates(model);
        Assert.That(model.PerfectGates, Is.EqualTo(BambooCraftProgress.StandardGates));
        Assert.That(model.FinishingFeedbackSerial, Is.Zero, "Existing scars must not trigger a fresh blade collision.");
        Assert.That(model.RodCount, Is.EqualTo((4 - defectivePieces) * 25));
        Assert.That(model.DefectiveRodCount, Is.EqualTo(defectivePieces * 25));
        FinishDrawing(model);
        Assert.That(model.ThreadCount, Is.EqualTo((4 - defectivePieces) * 25));
        Assert.That(model.DefectiveThreadCount, Is.EqualTo(defectivePieces * 25));
        Assert.That(model.RodCount + model.DefectiveRodCount + model.ProcessedPieceCount, Is.Zero);
        Assert.That(bambooStock, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(3)]
    public void UpgradedKnifeUsesOneScrapeAndFiveWiderGatesThenConservesBothDrawingGroups(int defectivePieces)
    {
        int pieceRoll = 0;
        var model = new BambooCraftProgress(() => pieceRoll < BambooCraftProgress.PiecesPerBatch
            ? (pieceRoll++ < defectivePieces ? 0f : .99f) : .5f, () => true);
        typeof(BambooCraftProgress).GetProperty(nameof(BambooCraftProgress.UpgradedKnife)).SetValue(model, true);
        PrepareFine(model, defectivePieces);
        Assert.That(model.ScrapingRoundsCompleted, Is.EqualTo(1));
        Assert.That(model.ScrapingPiecesThisRound, Is.EqualTo(4));
        Assert.That(model.BeginGates(), Is.True);
        Assert.That(model.GatePassCount, Is.EqualTo(5));
        Assert.That(model.OpeningRadius(0), Is.GreaterThan(.205f));
        PassGates(model);
        Assert.That(model.GatesCompleted, Is.EqualTo(5));
        Assert.That(model.RodCount + model.DefectiveRodCount, Is.EqualTo(100));
        FinishDrawing(model);
        Assert.That(model.DrawingGroupsCompleted, Is.EqualTo(2));
        Assert.That(model.TotalThreads, Is.EqualTo(100));
        Assert.That(model.DefectiveThreadCount, Is.EqualTo(defectivePieces * 25));
    }

    [Test]
    public void TapStartsFlightOnceAndSliverFallsWithoutAnotherPress()
    {
        var model = Ready(); model.BeginGates();
        for (int i = 0; i < 15; i++) model.TickFinishing(.1f, false, false);
        Assert.That(model.FlightTime, Is.Zero);
        model.TickFinishing(.2f, true, true);
        Assert.That(model.PieceY, Is.EqualTo(.621f).Within(.001f));
        model.TickFinishing(.25f, false, true);
        Assert.That(model.VerticalSpeed, Is.LessThan(0));
        float falling = model.PieceY;
        model.TickFinishing(.1f, false, true);
        Assert.That(model.PieceY, Is.LessThan(falling));
        model.TickFinishing(.1f, true, true);
        Assert.That(model.PieceY, Is.GreaterThan(falling));
    }

    [Test]
    public void ContinuousCourseTightensAndAcceleratesWithoutIntermediateStops()
    {
        var model = Ready(); model.BeginGates();
        Assert.That(model.GatePassCount, Is.EqualTo(6));
        float last = model.GateHeight, previous = 0, interval = 2f;
        int done = 0;
        for (int i = 0; i < 1500 && model.IsGateStage; i++)
        {
            model.TickFinishing(1f/120, TapForOpening(model), false);
            if (model.GatesCompleted == done) continue;
            Assert.That(model.FlightTime - previous, Is.LessThan(interval));
            interval = model.FlightTime - previous;
            previous = model.FlightTime;
            done++;
            if (done == model.GatePassCount) continue;
            Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.GatePassing));
            Assert.That(Mathf.Abs(model.GateHeight-last), Is.GreaterThan(.12f));
            Assert.That(model.OpeningRadius(done), Is.LessThan(model.OpeningRadius(done-1)));
            last = model.GateHeight;
        }
        Assert.That(model.FlightTime, Is.InRange(8f, 10f));
        Assert.That(model.PerfectGates, Is.EqualTo(6));
        Assert.That(model.RodCount, Is.EqualTo(100));
        Assert.That(model.DefectiveRodCount, Is.Zero);
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.DrawingReady));
    }

    [Test]
    public void GrazingAfterReloadCostsOnlyThreeRods()
    {
        var model = Ready(); model.BeginGates();
        model.TickFinishing(.1f, true, false);
        for (int i = 0; i < 240 && model.OpeningX(0) > BambooCraftProgress.TipX + .004f; i++)
            model.TickFinishing(.01f, false, false);
        var data = model.CaptureSnapshot();
        data.PieceY = model.GateHeight + model.OpeningRadius(0);
        data.Flight.Velocity = 0;
        model = BambooCraftProgress.RestoreSnapshot(data);
        model.TickFinishing(.05f, false, false);
        Assert.That(model.LastHit, Is.EqualTo(BambooCraftProgress.GateHit.Graze));
        Assert.That(model.DefectiveRodCount, Is.EqualTo(3));
        Assert.That(model.GatesCompleted, Is.EqualTo(1));
        var resumed = BambooCraftProgress.RestoreSnapshot(model.CaptureSnapshot());
        Assert.That(resumed.VerticalSpeed, Is.EqualTo(model.VerticalSpeed));
        Assert.That(resumed.OpeningX(1), Is.EqualTo(model.OpeningX(1)));
        PassGates(resumed);
        FinishDrawing(resumed);
        Assert.That(resumed.ThreadCount, Is.EqualTo(97));
        Assert.That(resumed.DefectiveThreadCount, Is.EqualTo(3));
    }

    [Test]
    public void OldHalfBatchResumesAfterThirdOpeningWithoutDuplicatingStock()
    {
        var model = Ready(); model.BeginGates();
        var old = model.CaptureSnapshot();
        old.Flight = null;
        old.GatePassCount = 2;
        old.GatesCompleted = old.PerfectGates = 1;
        old.Stage = BambooCraftProgress.Step.GateResult;
        old.RodCount = old.GoodRodOutputs[0] = 50;
        var restored = BambooCraftProgress.RestoreSnapshot(old);
        Assert.That(restored.GatesCompleted, Is.EqualTo(3));
        Assert.That(restored.GatePassCount, Is.EqualTo(6));
        Assert.That(restored.RodCount, Is.EqualTo(50));
        PassGates(restored);
        FinishDrawing(restored);
        Assert.That(restored.ThreadCount, Is.EqualTo(100));
        Assert.That(restored.RodCount + restored.DefectiveRodCount, Is.Zero);
    }

    [Test]
    public void MissingOneBladeDamagesOnlyItsShareAndCannotAwardTwice()
    {
        var model = Ready(); model.BeginGates();
        PassGates(model, true);
        Assert.That(model.GatesCompleted, Is.EqualTo(6));
        Assert.That(model.PerfectGates, Is.EqualTo(5));
        Assert.That(model.FinishingFeedbackSerial, Is.EqualTo(1));
        Assert.That(model.RodCount, Is.EqualTo(84));
        Assert.That(model.DefectiveRodCount, Is.EqualTo(16));
        FinishDrawing(model);
        Assert.That(model.ThreadCount, Is.EqualTo(84));
        Assert.That(model.DefectiveThreadCount, Is.EqualTo(16));
        Assert.That(model.RodCount + model.DefectiveRodCount, Is.Zero);
        Assert.That(model.BeginDrawingGroup(), Is.False);
        model.TickFinishing(0.25f, false, true);
        Assert.That(model.TotalThreads, Is.EqualTo(100));
    }

    [Test]
    public void TwoSeparateDrawingChallengesConserve100Rods()
    {
        var model = Ready(); model.BeginGates(); PassGates(model);
        for (int group = 1; group <= BambooCraftProgress.FinishingGroups; group++)
        {
            Assert.That(model.BeginDrawingGroup(), Is.True);
            Assert.That(model.BeginDrawingGroup(), Is.False);
            Assert.That(model.RodCount, Is.EqualTo(100 - group * 50));
            PullSafely(model);
            Assert.That(model.DrawingGroupsCompleted, Is.EqualTo(group));
            Assert.That(model.ThreadCount, Is.EqualTo(group * 50));
            Assert.That(model.DrawProgress, Is.EqualTo(1));
            Assert.That(model.DrawErrors, Is.Zero);
        }
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.CraftFinished));
        Assert.That(model.DefectiveThreadCount, Is.Zero);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void CombFinishesOnePullAndPreservesDamagedRodsOnReload(bool damaged)
    {
        var model = Ready();
        model.BeginGates();
        PassGates(model, damaged);
        var data = model.CaptureSnapshot();
        data.HasDrawingComb = true;
        model = BambooCraftProgress.RestoreSnapshot(data);
        Assert.That(model.BeginDrawingGroup(), Is.True);
        Assert.That(model.RodCount + model.DefectiveRodCount, Is.Zero);
        for (int i = 0; i < 20; i++) model.TickFinishing(.05f, false, true);
        Assert.That(model.DrawProgress, Is.EqualTo(1f / BambooCraftProgress.DrawingSeconds).Within(.001f));
        model = BambooCraftProgress.RestoreSnapshot(model.CaptureSnapshot());
        PullSafely(model);
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.CraftFinished));
        Assert.That(model.DrawingPassCount, Is.EqualTo(1));
        Assert.That(model.ThreadCount + model.DefectiveThreadCount, Is.EqualTo(100));
        Assert.That(model.DefectiveThreadCount, Is.EqualTo(damaged ? 16 : 0));
        Assert.That(model.CaptureSnapshot().BatchRejects, Is.EqualTo(model.DefectiveThreadCount));
        Assert.That(model.BeginDrawingGroup(), Is.False);
        Assert.That(model.ConsumeThreads(100, out bool usedDefective), Is.True);
        Assert.That(usedDefective, Is.EqualTo(damaged));
        var next = BambooCraftProgress.RestoreSnapshot(model.CaptureSnapshot());
        Assert.That(next.Stage, Is.EqualTo(BambooCraftProgress.Step.PlaceBamboo));
        Assert.That(next.CaptureSnapshot().BatchRejects, Is.Zero);
    }

    [Test]
    public void ContinuousPullLocksUntilReleaseAndTensionRecovery()
    {
        var model = Ready(); model.BeginGates(); PassGates(model); model.BeginDrawingGroup();
        for (int i = 0; i < 500; i++) model.TickFinishing(0.05f, false, true);
        Assert.That(model.DrawNeedsRelease, Is.True);
        Assert.That(model.DrawProgress, Is.LessThan(1));
        Assert.That(model.DrawErrors, Is.EqualTo(1));
        Assert.That(model.ThreadCount, Is.Zero);
        float progress = model.DrawProgress;
        for (int i = 0; i < 60; i++) model.TickFinishing(0.05f, false, false);
        Assert.That(model.Tension, Is.LessThan(0.24f));
        Assert.That(model.DrawNeedsRelease, Is.False);
        Assert.That(model.DrawProgress, Is.EqualTo(progress));
        PullSafely(model);
        Assert.That(model.ThreadCount, Is.EqualTo(45));
        Assert.That(model.DefectiveThreadCount, Is.EqualTo(5));
    }

    [Test]
    public void RandomDangerHasWarningAndDoesNotPunishReleasedKey()
    {
        var model = Ready(); model.BeginGates(); PassGates(model); model.BeginDrawingGroup();
        bool warning = false, danger = false;
        for (int i = 0; i < 180; i++)
        {
            model.TickFinishing(0.05f, false, false);
            warning |= model.DangerWarning;
            if (model.DangerActive) { Assert.That(warning, Is.True); danger = true; }
        }
        Assert.That(warning && danger, Is.True);
        Assert.That(model.DangerMin, Is.InRange(0.58f, 0.74f));
        Assert.That(model.DrawErrors, Is.Zero);
        Assert.That(model.DrawProgress, Is.Zero);
        Assert.That(model.Tension, Is.Zero);
    }

    [UnityTest]
    public IEnumerator SpaceTapsAndHoldsCompleteSixGatesAndTwoGroupsWithStableResources()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
        yield return new EnterPlayMode();
        oldBackground = Application.runInBackground;
        oldFrameRate = Application.targetFrameRate;
        oldInputBackground = InputSystem.settings.backgroundBehavior;
        oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        restoreSettings = true;
        Application.runInBackground = true;
        Application.targetFrameRate = 60;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        yield return Frames(3); // Let the first Play Mode input update finish before attaching test devices.
        var keyboard = InputSystem.AddDevice<Keyboard>("FinishingTestKeyboard");
        var mouse = InputSystem.AddDevice<Mouse>("FinishingTestMouse");
        var station = Object.FindFirstObjectByType<BambooWorkbench>();
        MoveToStation();
        yield return Frames(3);
        // This case deliberately misses all gates, as a returning player.
        TutorialProgress.MarkCompleted("bamboo.firstGate");
        yield return Press(keyboard, Key.E);
        Assert.That(station.IsOpen, Is.True);
        GreenBambooBag.AddOne();
        PrepareMixedBatchInPlay(station.Progress); // Reproduce the user's 2 good + 2 defective pieces, with no raw bamboo left.
        Assert.That(station.Progress.FineCount, Is.EqualTo(2));
        Assert.That(station.Progress.DefectiveCount, Is.EqualTo(2));
        Assert.That(GreenBambooBag.Count, Is.Zero);
        yield return WaitForWork(station, BambooCraftProgress.Step.GatePassing);
        Assert.That(station.Progress.Stage, Is.EqualTo(BambooCraftProgress.Step.GatePassing));
        Assert.That(station.Progress.FineCount, Is.Zero);
        Assert.That(station.Progress.DefectiveCount, Is.Zero);
        Assert.That(station.Progress.InheritedDefectivePieces, Is.EqualTo(2));
        int fonts = Resources.FindObjectsOfTypeAll<Font>().Length;
        int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
        int clips = Resources.FindObjectsOfTypeAll<AudioClip>().Length;
        double deadline = EditorApplication.timeSinceStartup + 100;
        // One long keypress is a single lift. Consecutive misses must not consume
        // a second batch or flow directly into a draw while Space is held.
        yield return PullSpace(keyboard, true);
        Assert.That(station.Progress.InFlight, Is.True);
        while (station.Progress.IsGateStage)
        {
            Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline),
                $"open={station.IsOpen}, stage={station.Progress.Stage}, time={station.Progress.FlightTime}, scale={Time.timeScale}");
            yield return null;
        }
        Assert.That(station.Progress.GatesCompleted, Is.EqualTo(6));
        Assert.That(station.Progress.RodCount, Is.Zero);
        Assert.That(station.Progress.DefectiveRodCount, Is.EqualTo(100));
        Assert.That(station.Progress.FinishingFeedbackSerial, Is.EqualTo(6));
        yield return WaitForWork(station, BambooCraftProgress.Step.Drawing);
        yield return Frames(3);
        Assert.That(station.Progress.DrawProgress, Is.Zero);
        yield return PullSpace(keyboard, false);
        yield return RightButtonFrame(mouse, true);
        yield return Frames(2);
        Assert.That(station.Progress.DrawProgress, Is.Zero);
        yield return RightButtonFrame(mouse, false);
        bool pulling = true, testedPause = false, sawWarning = false, sawDanger = false;
        deadline = EditorApplication.timeSinceStartup + 180;
        while (station.Progress.Stage != BambooCraftProgress.Step.CraftFinished)
        {
            Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline));
            var model = station.Progress;
            if (model.Stage == BambooCraftProgress.Step.DrawingReady)
            {
                yield return PullSpace(keyboard, false);
                yield return WaitForWork(station, BambooCraftProgress.Step.Drawing);
                pulling = true;
            }
            if (model.Tension >= 0.44f) pulling = false;
            if (model.Tension <= 0.08f) pulling = true;
            yield return PullSpace(keyboard, pulling);
            sawWarning |= model.DangerWarning;
            if (model.DangerActive && !sawDanger)
            {
                sawDanger = true;
                ScreenCapture.CaptureScreenshot("Logs/BambooHarvest/finishing-drawing.png");
            }
            if (!testedPause && model.DrawProgress >= 0.15f)
            {
                testedPause = true;
                yield return PullSpace(keyboard, false);
                yield return Press(keyboard, Key.Escape);
                float pausedProgress = model.DrawProgress, pausedTension = model.Tension;
                yield return Frames(15);
                Assert.That(model.DrawProgress, Is.EqualTo(pausedProgress));
                Assert.That(model.Tension, Is.EqualTo(pausedTension));
                yield return SceneManager.LoadSceneAsync(SceneTransitionState.HomeSceneName);
                yield return Frames(3);
                Assert.That(Object.FindObjectsByType<BambooWorkbenchView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.Zero);
                yield return SceneManager.LoadSceneAsync(SceneTransitionState.WorkshopSceneName);
                MoveToStation();
                yield return Frames(3);
                station = Object.FindFirstObjectByType<BambooWorkbench>();
                yield return Press(keyboard, Key.E);
                Assert.That(station.Progress, Is.SameAs(model));
                Assert.That(model.DrawProgress, Is.EqualTo(pausedProgress));
                // Repeated opens must reuse the UI and all audio clips.
                fonts = Resources.FindObjectsOfTypeAll<Font>().Length;
                materials = Resources.FindObjectsOfTypeAll<Material>().Length;
                clips = Resources.FindObjectsOfTypeAll<AudioClip>().Length;
                for (int i = 0; i < 6; i++) { yield return Press(keyboard, Key.Escape); yield return Press(keyboard, Key.E); }
                Assert.That(Resources.FindObjectsOfTypeAll<Font>().Length, Is.EqualTo(fonts));
                Assert.That(Resources.FindObjectsOfTypeAll<Material>().Length, Is.EqualTo(materials));
                Assert.That(Resources.FindObjectsOfTypeAll<AudioClip>().Length, Is.EqualTo(clips));
            }
        }
        yield return PullSpace(keyboard, false);
        Assert.That(sawWarning && sawDanger && testedPause, Is.True);
        Assert.That(station.Progress.DrawingGroupsCompleted, Is.EqualTo(2));
        Assert.That(station.Progress.ThreadCount, Is.Zero);
        Assert.That(station.Progress.DefectiveThreadCount, Is.EqualTo(100));
        Assert.That(station.Progress.RodCount + station.Progress.DefectiveRodCount, Is.Zero);
        ScreenCapture.CaptureScreenshot("Logs/BambooHarvest/finishing-complete.png");
        yield return Frames(4);
        Assert.IsNull(Object.FindFirstObjectByType<BambooFinishingGraphic>());
        Assert.IsNotNull(GameObject.Find("BatchResult"));
        yield return ClickResult(mouse, "再处理一根");
        Assert.That(station.Progress.Stage, Is.EqualTo(BambooCraftProgress.Step.CraftFinished));
        var result = BambooCraftSession.CaptureSnapshot();
        GreenBambooBag.AddOne();
        yield return Press(keyboard, Key.Space);
        Assert.That(station.Progress.Stage, Is.EqualTo(BambooCraftProgress.Step.CraftFinished));
        yield return ClickResult(mouse, "再处理一根");
        Assert.That(station.Progress.Stage, Is.EqualTo(BambooCraftProgress.Step.PlaceBamboo));
        Assert.IsNull(GameObject.Find("BatchResult"));
        Assert.That(GreenBambooBag.Count, Is.EqualTo(1));
        Assert.That(station.Progress.TotalThreads, Is.EqualTo(100));
        yield return Press(keyboard, Key.Escape);
        BambooCraftSession.RestoreSnapshot(result);
        yield return Press(keyboard, Key.E);
        yield return Frames(2);
        yield return ClickResult(mouse, "完成");
        Assert.IsFalse(station.IsOpen);
        Assert.That(station.Progress.TotalThreads, Is.EqualTo(100));
        Assert.That(Object.FindFirstObjectByType<PlayerController>().enabled, Is.True);
        yield return new ExitPlayMode();
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        for (int i = InputSystem.devices.Count - 1; i >= 0; i--)
            if (InputSystem.devices[i].name.StartsWith("FinishingTest")) InputSystem.RemoveDevice(InputSystem.devices[i]);
        if (restoreSettings)
        {
            Application.runInBackground = oldBackground; Application.targetFrameRate = oldFrameRate;
            InputSystem.settings.backgroundBehavior = oldInputBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            restoreSettings = false;
        }
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    static IEnumerator WaitForWork(BambooWorkbench station, BambooCraftProgress.Step step)
    {
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (station.Progress.Stage != step || station.IsTransitioning)
        {
            Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline), "Automatic work transition timed out.");
            yield return null;
        }
    }

    static void PrepareFine(BambooCraftProgress model, int defectivePieces = 0)
    {
        Assert.That(model.Place(), Is.True);
        model.BeginStroke(new Vector2(0, 0.5f)); model.Drag(new Vector2(1, 0.5f), 1); model.EndStroke();
        for (int round = 0; round < model.ScrapingRoundCount; round++)
        {
            Assert.That(model.StartNextStrip(), Is.True);
            if (round * BambooCraftProgress.PiecesPerRound < defectivePieces)
            {
                model.BeginStroke(new Vector2(0, 0.5f));
                model.Drag(new Vector2(1, 0.5f), 0.01f); model.EndStroke();
            }
            for (int row = 1; row < 12; row += 3)
            {
                model.BeginStroke(new Vector2(0, row / 11f));
                model.Drag(new Vector2(1, row / 11f), 2); model.EndStroke();
            }
        }
        Assert.That(model.FineCount, Is.EqualTo(4 - defectivePieces));
        Assert.That(model.DefectiveCount, Is.EqualTo(defectivePieces));
    }
    static void PrepareMixedBatchInPlay(BambooCraftProgress model)
    {
        var oldRandom = UnityEngine.Random.state;
        try
        {
            for (int seed = 0; seed < 1000; seed++)
            {
                UnityEngine.Random.InitState(seed);
                float first = UnityEngine.Random.value, second = UnityEngine.Random.value;
                if (first >= 0.54f || second >= 0.54f) continue;
                UnityEngine.Random.InitState(seed);
                PrepareFine(model, 2);
                return;
            }
            Assert.Fail("Could not prepare a deterministic mixed-quality batch.");
        }
        finally { UnityEngine.Random.state = oldRandom; }
    }
    // Average of the rising and falling arc lies close to the center of the opening.
    internal static bool TapForOpening(BambooCraftProgress model) =>
        model.Stage == BambooCraftProgress.Step.GatePassing &&
        (!model.InFlight || (model.PieceY < model.GateHeight - .063f && model.VerticalSpeed < .12f));

    internal static void PassGates(BambooCraftProgress model, bool damageFirst = false, bool missAll = false)
    {
        for (int i = 0; i < 1600 && model.IsGateStage; i++)
        {
            bool miss = missAll || (damageFirst && model.GatesCompleted == 0);
            bool tap = miss ? model.FlightTime == 0 : TapForOpening(model);
            model.TickFinishing(1f / 120f, tap, false);
        }
        Assert.That(model.Stage, Is.EqualTo(BambooCraftProgress.Step.DrawingReady));
    }
    static void PullSafely(BambooCraftProgress model)
    {
        bool pulling = true;
        for (int i = 0; i < 1200 && model.Stage == BambooCraftProgress.Step.Drawing; i++)
        {
            if (model.Tension >= 0.44f) pulling = false;
            if (model.Tension <= 0.08f) pulling = true;
            model.TickFinishing(0.05f, false, pulling);
        }
        Assert.That(model.Stage, Is.Not.EqualTo(BambooCraftProgress.Step.Drawing));
    }
    static void FinishDrawing(BambooCraftProgress model)
    {
        for (int group = 0; group < BambooCraftProgress.FinishingGroups; group++) { Assert.That(model.BeginDrawingGroup(), Is.True); PullSafely(model); }
    }
    static void MoveToStation()
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>(); cc.enabled = false;
        player.transform.position = new Vector3(0.4f, 0.1f, 4.6f); cc.enabled = true; Physics.SyncTransforms();
        Camera.main.GetComponent<CameraFollow>().SnapToTarget();
    }
    static IEnumerator Press(Keyboard keyboard, Key key)
    {
        yield return InputFrame(() => InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)));
        yield return InputFrame(() => InputSystem.QueueStateEvent(keyboard, new KeyboardState()));
    }
    // Keep input closures outside the UnityTest iterator: EnterPlayMode reloads
    // the domain and does not restore compiler-generated display-class objects.
    static IEnumerator ClickResult(Mouse mouse, string title)
    {
        Vector2 point = GameObject.Find("BatchResult").transform.Find(title).position;
        yield return InputFrame(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left, true)));
        yield return InputFrame(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = point }));
    }

    static IEnumerator RightButtonFrame(Mouse mouse, bool held) => InputFrame(() =>
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right, held)));
    static IEnumerator PullSpace(Keyboard keyboard, bool held) => InputFrame(() =>
        InputSystem.QueueStateEvent(keyboard, held ? new KeyboardState(Key.Space) : new KeyboardState()));
    static IEnumerator Frames(int count)
    {
        int until = Time.frameCount + count;
        double deadline = EditorApplication.timeSinceStartup + 15;
        while (Time.frameCount < until) { Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline)); yield return null; }
    }
    static IEnumerator InputFrame(Action queue)
    {
        int frame = -1;
        Action before = () => { if (frame < 0 && InputState.currentUpdateType == InputUpdateType.Dynamic) { queue(); frame = Time.frameCount; } };
        InputSystem.onBeforeUpdate += before;
        double deadline = EditorApplication.timeSinceStartup + 15;
        try { while (frame < 0 || Time.frameCount <= frame) { Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline)); yield return null; } }
        finally { InputSystem.onBeforeUpdate -= before; }
    }
}
