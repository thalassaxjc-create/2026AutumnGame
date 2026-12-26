using System;
using System.Collections;
using System.IO;
using GamePersistence;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class GameSessionBootstrapEditModeTests
{
    [Test]
    public void SessionCannotStartOutsidePlayMode()
    {
        var order = WorkshopOrder.Current; var craft = BambooCraftSession.Current;
        var operation = GameSessionBootstrap.StartNewGame();
        Assert.That(operation.IsDone, Is.True);
        Assert.That(operation.Result.Error, Is.EqualTo(SessionLaunchError.NotPlaying));
        Assert.That(WorkshopOrder.Current, Is.SameAs(order)); Assert.That(BambooCraftSession.Current, Is.SameAs(craft));
    }

    [Test]
    public void NullAndFailedFileResultsDoNotChangeBusinessState()
    {
        var order = WorkshopOrder.Current;
        Assert.That(GameSessionBootstrap.Load((SaveRecord)null).Result.Error, Is.EqualTo(SessionLaunchError.InvalidSave));
        Assert.That(GameSessionBootstrap.Load((SaveResult<SaveRecord>)null).Result.Error, Is.EqualTo(SessionLaunchError.InvalidSave));
        Assert.That(WorkshopOrder.Current, Is.SameAs(order));
    }
}

public sealed class GameSessionBootstrapSceneTests
{
    const string TempKey = "SessionTests.Temp";
    const string BackgroundKey = "SessionTests.Background";
    const string InputKey = "SessionTests.Input";

    static WorkshopOrderSettings Rules => Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
    static PlayerController Player => Object.FindFirstObjectByType<PlayerController>();

    static void SavePreference(string key, string backup)
    {
        SessionState.SetString(backup, SessionState.GetBool(key, false).ToString()); SessionState.SetBool(key, false);
    }

    static void Preferences()
    {
        SavePreference(WorkshopPracticeMode.PreferenceKey, "SessionTests.Practice");
        SavePreference("BambooHarvest.StartPreview", "SessionTests.Preview");
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
    }

    static IEnumerator Begin()
    {
        yield return null;
        var operation = GameSessionBootstrap.StartNewGame();
        yield return operation;
        Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
        var opening = Object.FindFirstObjectByType<OpeningSequence>();
        Assert.That(opening, Is.Not.Null); Assert.That(opening.IsPlaying, Is.True);
        opening.CompleteImmediately();
        WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Village);
        WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Home);
        WorkshopOrder.Current.ReadOrder(); WorkshopOrder.Current.CloseComputer();
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        yield return null;
        yield return null;
    }

    static SaveRecord Record(GameStateSnapshot snapshot, string runId = null)
    {
        return new SaveRecord { SaveId = Guid.NewGuid().ToString("N"), PlaythroughId = runId ?? SaveContext.NewPlaythroughId(),
            Kind = SaveKind.Manual, SavedAtUtc = DateTimeOffset.UtcNow, GameDay = snapshot.Order.Days,
            GameMinute = snapshot.Order.minuteOfDay, ActivePlaySeconds = 1200, AutoSaveElapsedSeconds = 200, Snapshot = snapshot };
    }

    static GameStateSnapshot Snapshot(int day, PlayerController.LocationSnapshot location)
    {
        var order = new WorkshopOrder(Rules);
        Production(order);
        while (order.Days < day)
        {
            Assert.That(order.CloseDay(), Is.True); Assert.That(order.TryStartNextDay(), Is.True); Production(order);
        }
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        return new GameStateSnapshot { Order = order.CaptureSnapshot(), Craft = new BambooCraftProgress().CaptureSnapshot(),
            Inventory = new WorkshopInventory.Snapshot(), GreenBamboo = day,
            Tutorial = new TutorialProgress.Snapshot { CompletedSteps = new[] { "movement" } }, Location = location };
    }

    static void Production(WorkshopOrder order)
    {
        order.CompleteOpening(); order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer();
    }

    [UnityTest]
    public IEnumerator RepeatedNewGamesClearOldProgressAndRetainSaveFiles()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        string directory = Path.Combine(Path.GetTempPath(), "GameSessionTests-" + Guid.NewGuid().ToString("N"));
        SessionState.SetString(TempKey, directory);
        var store = new SaveFileStore(Rules, directory);
        var saved = store.SaveManual(GameStateSnapshots.Capture(Player), GameSessionBootstrap.GetSaveContext());
        Assert.That(saved.Success, Is.True, saved.Message);
        string file = Path.Combine(directory, "manual", saved.Value.SaveId + ".sav");
        byte[] original = File.ReadAllBytes(file);
        string prior = GameSessionBootstrap.PlaythroughId;
        for (int i = 0; i < 3; i++)
        {
            GreenBambooBag.RestoreSnapshot(6); TutorialProgress.MarkCompleted("old-tutorial");
            if (WorkshopOrder.Current.CurrentPhase == WorkshopOrder.Phase.Opening)
            {
                Object.FindFirstObjectByType<OpeningSequence>().CompleteImmediately();
                WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Village);
                WorkshopOrder.Current.CloseIntroduction(WorkshopOrder.Phase.Home);
                WorkshopOrder.Current.ReadOrder(); WorkshopOrder.Current.CloseComputer();
            }
            if (i == 2)
            {
                Assert.That(WorkshopOrder.Current.CloseDay(), Is.True); Assert.That(WorkshopOrder.Current.TryStartNextDay(), Is.True);
                Production(WorkshopOrder.Current);
            }
            Assert.That(WorkshopOrder.Current.TryFinishTeaNotice(), Is.True);
            Assert.That(WorkshopOrder.Current.TryBuyKnifeUpgrade(), Is.True);
            BambooCraftSession.Current.Place(); WorkshopInventory.CaptureCraft(BambooCraftSession.Current);
            var operation = GameSessionBootstrap.StartNewGame();
            var busy = GameSessionBootstrap.StartNewGame(); Assert.That(busy.Result.Error, Is.EqualTo(SessionLaunchError.Busy));
            yield return operation;
            Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
            Assert.That(GameSessionBootstrap.PlaythroughId, Is.Not.EqualTo(prior)); prior = GameSessionBootstrap.PlaythroughId;
            Assert.That(WorkshopOrder.Current.Days, Is.EqualTo(1)); Assert.That(WorkshopOrder.Current.Funds, Is.EqualTo(Rules.initialFunds));
            Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Opening));
            Assert.That(WorkshopOrder.Current.HasUpgradedKnife, Is.False); Assert.That(WorkshopOrder.Current.TeaNoticeCompleted, Is.False);
            Assert.That(GreenBambooBag.Count, Is.Zero); Assert.That(WorkshopInventory.TotalThreads, Is.Zero);
            Assert.That(BambooCraftSession.Current.Stage, Is.EqualTo(BambooCraftProgress.Step.PlaceBamboo));
            Assert.That(TutorialProgress.IsCompleted("old-tutorial"), Is.False);
            Assert.That(WorkshopOrder.Current.CaptureSnapshot().Journal.Events, Is.Empty);
            Assert.That(WorkshopOrder.Current.CaptureSnapshot().HarvestedStalks, Is.Empty);
            Assert.That(File.ReadAllBytes(file), Is.EqualTo(original));
            Assert.That(Object.FindObjectsByType<GameSessionBootstrap>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<WorkshopOrderGuide>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }
        var fromDisk = store.ReadById(saved.Value.SaveId);
        var reload = GameSessionBootstrap.Load(fromDisk); yield return reload;
        Assert.That(reload.Result.Success, Is.True, reload.Result.Message);
        Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(saved.Value.PlaythroughId));
        Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Production));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator DifferentDaysRestoreWorldIdentityQueuesAndSpecialCurtainsWithoutMixing()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        var location = Player.CaptureLocationSnapshot(SceneTransitionState.SpawnHomeExterior);
        var first = Record(Snapshot(1, location)); first.Snapshot.Order.Funds = 432;
        first.Snapshot.Order.TeaNoticeCompleted = true;
        first.Snapshot.Order.Journal.Events.Add(new WorkshopJournal.EntrySnapshot { Id = "old-event", Title = "历史记录", Notes = "保留未读", Photo = null });
        first.Snapshot.Order.Journal.Unread = first.Snapshot.Order.Journal.Unphotographed = new[] { "old-event" };
        var second = Record(Snapshot(2, location)); second.Snapshot.Order.Funds = 876;
        for (int i = 0; i < 4; i++)
        {
            var source = i % 2 == 0 ? first : second;
            var operation = GameSessionBootstrap.Load(source); yield return operation;
            Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
            yield return null;
            Assert.That(WorkshopOrder.Current.Days, Is.EqualTo(source.GameDay)); Assert.That(WorkshopOrder.Current.Funds, Is.EqualTo(source.Snapshot.Order.Funds));
            Assert.That(GreenBambooBag.Count, Is.EqualTo(source.Snapshot.GreenBamboo));
            Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(source.PlaythroughId));
            Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.EqualTo(200));
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorldScenePath));
            Assert.That(Vector2.Distance(new Vector2(Player.transform.position.x, Player.transform.position.z),
                new Vector2(location.Position.x, location.Position.z)), Is.LessThan(.1f));
            Assert.That(Quaternion.Angle(Player.transform.rotation, location.Rotation), Is.LessThan(.1f));
            Assert.That(TutorialProgress.IsCompleted("movement"), Is.True);
            Assert.That(GameFlowModalState.IsModalOpen, Is.False);
            Assert.That(Player.enabled, Is.True);
            Assert.That(Object.FindObjectsByType<WorkshopOrderGuide>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            if (i % 2 == 0)
            {
                var book = WorkshopOrder.Current.CaptureSnapshot().Journal;
                Assert.That(book.Unread, Is.EqualTo(new[] { "old-event" })); Assert.That(book.Unphotographed, Is.EqualTo(new[] { "old-event" }));
                Assert.That(book.Events[0].Photo, Is.Null); Assert.That(WorkshopOrder.Current.TryFinishTeaNotice(), Is.False);
            }
        }
        foreach (int day in new[] { 4, 5 })
        {
            var data = Snapshot(day, location);
            var order = WorkshopOrder.RestoreSnapshot(data.Order, Rules);
            if (day == 4) order.TryFinishThreadRepair();
            else { order.PrepareAilinLesson(); order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape); order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave); }
            Assert.That(order.TrySelectPattern(CurtainPatternKind.TiedFlower), Is.True);
            data.Order = order.CaptureSnapshot();
            var source = Record(data); var operation = GameSessionBootstrap.Load(source); yield return operation;
            Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
            var restored = WorkshopOrder.Current.CaptureSnapshot();
            Assert.That(restored.PatternOwnerId, Is.EqualTo(day == 4 ? restored.ThreadRepairId : restored.AilinId));
            Assert.That(WorkshopOrder.Current.PatternDraft, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<OpeningSequence>(FindObjectsSortMode.None).Length, Is.Zero);
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HarvestAndWorkbenchStateRestoreAndCanContinueInWorkshopAndHome()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        var stalks = Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None);
        var partial = stalks[0]; partial.TryChop(partial.transform.position); string partialId = partial.PersistenceId;
        var drop = stalks[1]; for (int i = 0; i < drop.ChopsToFell; i++) drop.TryChop(drop.transform.position);
        drop.RestoreSnapshot(drop.CaptureSnapshot()); string dropId = drop.PersistenceId;
        var picked = stalks[2]; for (int i = 0; i < picked.ChopsToFell; i++) picked.TryChop(picked.transform.position);
        picked.RestoreSnapshot(picked.CaptureSnapshot()); Assert.That(picked.TryPickup(picked.InteractPoint), Is.True);
        string pickedId = picked.PersistenceId;
        var world = Record(GameStateSnapshots.Capture(Player));
        var restore = GameSessionBootstrap.Load(world); yield return restore; Assert.That(restore.Result.Success, Is.True, restore.Result.Message);
        foreach (var bamboo in Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None))
        {
            if (bamboo.PersistenceId == partialId) Assert.That(bamboo.Chops, Is.EqualTo(1));
            if (bamboo.PersistenceId == pickedId) Assert.That(bamboo.CanPickup, Is.False);
            if (bamboo.PersistenceId == dropId)
            {
                Assert.That(bamboo.CanPickup, Is.True); int count = GreenBambooBag.Count;
                Assert.That(bamboo.TryPickup(bamboo.InteractPoint), Is.True); Assert.That(GreenBambooBag.Count, Is.EqualTo(count + 1));
            }
        }
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        yield return null;
        var craft = BambooCraftSession.Current; Assert.That(craft.Place(), Is.True);
        craft.BeginStroke(new Vector2(0, .5f)); craft.Drag(new Vector2(1, .5f), 1); craft.EndStroke();
        Assert.That(craft.StartNextStrip(), Is.True); craft.BeginStroke(new Vector2(0, .2f)); craft.Drag(new Vector2(.4f, .2f), 1); craft.EndStroke();
        WorkshopInventory.CaptureCraft(craft);
        yield return CloseFeatureGuide();
        var workshop = Record(GameStateSnapshots.Capture(Player, SceneTransitionState.SpawnWorkshopEntrance));
        float coverage = craft.Coverage;
        restore = GameSessionBootstrap.Load(workshop); yield return restore;
        Assert.That(restore.Result.Success, Is.True, restore.Result.Message);
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.WorkshopScenePath));
        Assert.That(BambooCraftSession.Current.Coverage, Is.EqualTo(coverage));
        Assert.That(BambooCraftSession.Current.Stage, Is.EqualTo(BambooCraftProgress.Step.Scraping));
        Assert.That(GreenBambooBag.Count, Is.EqualTo(workshop.Snapshot.GreenBamboo));
        var station = Object.FindFirstObjectByType<BambooWorkbench>();
        Teleport(Player, station.transform.position + Vector3.right * .5f);
        Assert.That(station.Open(), Is.True, "Restored partial workbench should reopen through the original entry.");
        station.Close(); Assert.That(GameFlowModalState.IsModalOpen, Is.False);
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.HomeSceneName, SceneTransitionState.SpawnHomeEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        var home = Record(GameStateSnapshots.Capture(Player, SceneTransitionState.SpawnHomeEntrance));
        restore = GameSessionBootstrap.Load(home); yield return restore;
        Assert.That(restore.Result.Success, Is.True, restore.Result.Message);
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(SceneTransitionState.HomeScenePath));
        Assert.That(BambooCraftSession.Current.Coverage, Is.EqualTo(coverage));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator InvalidDataAndNativeLoadFailuresPreserveOriginalGame()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        var order = WorkshopOrder.Current; string runId = GameSessionBootstrap.PlaythroughId;
        Scene original = SceneManager.GetActiveScene(); var originalPlayer = Player;
        var valid = Record(GameStateSnapshots.Capture(Player));
        var invalid = Record(GameStateSnapshots.Capture(Player)); invalid.Snapshot.Craft.Removed = new bool[1];
        var operation = GameSessionBootstrap.Load(invalid);
        Assert.That(operation.IsDone, Is.True); Assert.That(operation.Result.Success, Is.False);
        Assert.That(WorkshopOrder.Current, Is.SameAs(order)); Assert.That(Player, Is.SameAs(originalPlayer));
        foreach (bool afterLoad in new[] { false, true })
        {
            operation = GameSessionBootstrap.Load(valid, null, new BrokenSceneAccess { AfterLoad = afterLoad }); yield return operation;
            Assert.That(operation.Result.Error, Is.EqualTo(SessionLaunchError.LoadFailed), operation.Result.Message);
            Assert.That(operation.Result.RolledBack, Is.True, operation.Result.Message);
            Assert.That(WorkshopOrder.Current, Is.SameAs(order)); Assert.That(Player, Is.SameAs(originalPlayer));
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(original.handle));
            Assert.That(GameSessionBootstrap.PlaythroughId, Is.EqualTo(runId));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(Player.enabled, Is.True); Assert.That(SceneTransitionState.IsLoading, Is.False);
        }
        operation = GameSessionBootstrap.Load(valid); yield return operation; Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
        yield return new ExitPlayMode();
    }

    static IEnumerator CloseFeatureGuide()
    {
        if (!FeatureTutorialOverlay.IsShowing) yield break;
        Object.FindFirstObjectByType<FeatureTutorialOverlay>().Close();
        yield return null;
        yield return null;
        Assert.That(FeatureTutorialOverlay.IsShowing, Is.False);
    }

    [UnityTest]
    public IEnumerator ConfirmedDeliveryDoesNotPayAgainAndUnconfirmedRhythmBlocksSessionChanges()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        var data = Snapshot(1, Player.CaptureLocationSnapshot(SceneTransitionState.SpawnWorkshopEntrance));
        // Seed one already finished batch; this is a restore/settlement test, not a complete rhythm-game run.
        data.GreenBamboo = 0;
        data.Craft.Stage = BambooCraftProgress.Step.CraftFinished;
        data.Craft.ThreadCount = 100; data.Craft.GatesCompleted = data.Craft.PerfectGates = data.Craft.GatePassCount;
        data.Craft.DrawingGroupsCompleted = BambooCraftProgress.FinishingGroups;
        data.Craft.FinishedInBatch = BambooCraftProgress.PiecesPerBatch;
        data.Craft.preparationCharged = data.Craft.finishingCharged = true;
        data.Inventory.HasTrackedCraft = data.Inventory.TracksSessionCraft = true;
        var operation = GameSessionBootstrap.Load(Record(data)); yield return operation;
        Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
        Assert.That(WorkshopOrder.Current.Begin(WorkshopOrder.Stage.Weaving), Is.True);
        var blocked = GameSessionBootstrap.StartNewGame();
        Assert.That(blocked.Result.Error, Is.EqualTo(SessionLaunchError.UnsafePoint));
        WorkshopOrder.Current.ConfirmWeaving(new WeavingMinigameController.WeavingResult { grade = WeavingMinigameController.WeavingGrade.D, gameMinutes = 60 });
        Assert.That(WorkshopInventory.TotalThreads, Is.Zero);
        Assert.That(WorkshopOrder.Current.Begin(WorkshopOrder.Stage.Lacquer), Is.True);
        WorkshopOrder.Current.ConfirmLacquer(new LacquerMinigameController.LacquerResult { grade = LacquerMinigameController.LacquerGrade.D, gameMinutes = 20 });
        Assert.That(WorkshopOrder.Current.BeginDrying(), Is.True); WorkshopOrder.Current.AdvanceTime(Rules.dryingMinutes);
        Assert.That(WorkshopOrder.Current.TryCollectDried(), Is.True);
        var ready = Record(GameStateSnapshots.Capture(Player));
        operation = GameSessionBootstrap.Load(ready); yield return operation;
        Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
        Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.ReadyToSubmit));
        Assert.That(WorkshopOrder.Current.Submit(), Is.True);
        int funds = WorkshopOrder.Current.Funds;
        Assert.That(WorkshopOrder.Current.FinalGrade, Is.EqualTo(WorkshopOrder.QualityGrade.D));
        yield return CloseFeatureGuide();
        // A first delivery can open the journal after the time tutorial closes.
        // Follow the journal's Esc path, including its follow-up tutorial, before saving.
        var journal = GameObject.Find("宣纸帘手册");
        if (journal != null)
        {
            Assert.Throws<ArgumentException>(() => GameStateSnapshots.Capture(Player));
            journal.SendMessageUpwards("CloseBook", SendMessageOptions.RequireReceiver);
            yield return null;
            yield return null;
            Assert.That(GameObject.Find("宣纸帘手册"), Is.Null);
            yield return CloseFeatureGuide();
        }
        Assert.That(GameFlowModalState.IsModalOpen, Is.False);
        var paid = Record(GameStateSnapshots.Capture(Player));
        for (int i = 0; i < 2; i++)
        {
            operation = GameSessionBootstrap.Load(paid); yield return operation;
            Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
            Assert.That(WorkshopOrder.Current.Submit(), Is.False);
            Assert.That(WorkshopOrder.Current.Funds, Is.EqualTo(funds)); Assert.That(WorkshopInventory.TotalThreads, Is.Zero);
        }
        Assert.That(WorkshopOrder.Current.CloseDay(), Is.True);
        // A closed day may reopen its existing report, but must never settle a second time.
        var closed = Record(GameStateSnapshots.Capture(Player));
        operation = GameSessionBootstrap.Load(closed); yield return operation;
        Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
        Assert.That(WorkshopOrder.Current.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Complete));
        Assert.That(WorkshopOrder.Current.CloseDay(), Is.False);
        Assert.That(WorkshopOrder.Current.Funds, Is.EqualTo(closed.Snapshot.Order.Funds));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator UnsafePositionFallsBackAndRestoredNpcAndKeyboardRemainInteractive()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        var data = GameStateSnapshots.Capture(Player, SceneTransitionState.SpawnHomeExterior);
        data.Location.Position = new Vector3(99999, 99999, 99999);
        var operation = GameSessionBootstrap.Load(Record(data)); yield return operation;
        Assert.That(operation.Result.Success, Is.True, operation.Result.Message); Assert.That(operation.Result.UsedSafeSpawn, Is.True);
        Assert.That(Player.transform.position.sqrMagnitude, Is.LessThan(1000000));
        SceneTransitionState.MustLeaveTrigger = false; SceneTransitionState.WaitForInteractRelease = false;
        // The village elder's opening dialogue is correctly unavailable during production; the uncle has a normal reminder.
        var elder = FindNpc("舅舅"); Assert.That(elder, Is.Not.Null);
        Teleport(Player, elder.transform.position + Vector3.right * 1.2f);
        yield return null;
        Assert.That(elder.GetComponent<NpcDialogueInteraction>().TryBeginInteraction(), Is.True);
        elder.GetComponent<TemporaryDialogueEntryPoint>().CloseDialogue(); yield return null;
        Assert.That(GameFlowModalState.IsModalOpen, Is.False); Assert.That(Player.enabled, Is.True);

        SessionState.SetInt(BackgroundKey, (int)InputSystem.settings.backgroundBehavior);
        SessionState.SetInt(InputKey, (int)InputSystem.settings.editorInputBehaviorInPlayMode);
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var keyboard = InputSystem.AddDevice<Keyboard>("SessionRestoreKeyboard"); keyboard.MakeCurrent();
        Vector3 before = Player.transform.position;
        for (int i = 0; i < 20; i++)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D)); InputSystem.Update();
            yield return null;
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
        InputSystem.RemoveDevice(keyboard);
        Assert.That(Vector3.Distance(before, Player.transform.position), Is.GreaterThan(.02f), "Actual keyboard movement after restore.");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator FinishingTrimAndPaperProgressSurviveSceneRebuild()
    {
        Preferences(); yield return new EnterPlayMode(); yield return Begin();
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        var location = Player.CaptureLocationSnapshot(SceneTransitionState.SpawnWorkshopEntrance);
        foreach (bool drawing in new[] { false, true })
        {
            var data = Snapshot(1, location);
            data.Craft.Stage = drawing ? BambooCraftProgress.Step.Drawing : BambooCraftProgress.Step.GatePassing;
            data.Craft.preparationCharged = true; data.Craft.FinishedInBatch = BambooCraftProgress.PiecesPerBatch;
            data.Craft.GateHeight = .55f; data.Craft.PieceX = .24f;
            data.Inventory.HasTrackedCraft = data.Inventory.TracksSessionCraft = true;
            if (drawing)
            {
                data.Craft.GatesCompleted = data.Craft.PerfectGates = data.Craft.GatePassCount;
                data.Craft.DrawProgress = .25f; data.Craft.Tension = .2f;
                data.Craft.RodCount = BambooCraftProgress.RodsPerGroup;
            }
            var operation = GameSessionBootstrap.Load(Record(data)); yield return operation;
            Assert.That(operation.Result.Success, Is.True, operation.Result.Message);
            Assert.That(BambooCraftSession.Current.Stage, Is.EqualTo(data.Craft.Stage));
            Assert.That(BambooCraftSession.Current.DrawProgress, Is.EqualTo(data.Craft.DrawProgress));
            Assert.That(BambooCraftSession.Current.GateHeight, Is.EqualTo(.55f));
            Assert.That(WorkshopInventory.BambooRods, Is.EqualTo(data.Craft.RodCount));
            var station = Object.FindFirstObjectByType<BambooWorkbench>(); Teleport(Player, station.transform.position + Vector3.right * .5f);
            yield return null;
            Assert.That(station.Open(), Is.True); yield return null; station.Close();
            Assert.That(BambooCraftSession.Current.Stage, Is.EqualTo(data.Craft.Stage));
        }
        var special = Snapshot(3, location); special.Order.Funds = 1000;
        var curtain = new WorkshopOrder.CurtainSnapshot { Id = Guid.NewGuid().ToString("N"), State = 3,
            Weaving = WorkshopOrder.QualityGrade.A, Lacquer = WorkshopOrder.QualityGrade.A };
        special.Order.Curtains.Add(curtain); special.Order.StockIds = new[] { curtain.Id };
        var model = WorkshopOrder.RestoreSnapshot(special.Order, Rules);
        var trim = model.OpenTrimDraft(CurtainEdgeStyle.DarkBrown); trim.TryGrip(trim.Front); trim.Drag(VermilionTrimDraft.GuidePoint(2)); trim.Release();
        model.AdvanceTime(360); Assert.That(model.TryBuyOfficialTip(), Is.True);
        Assert.That(model.OpenOfficialInspection(), Is.Null, "开工前不能提前验纸");
        model.AdvanceTime((WorkshopOrder.OfficialOpeningHour - model.Hour) * 60 - model.Minute);
        var paper = model.OpenOfficialInspection(); Assert.That(paper, Is.Not.Null); model.TryClassifyOfficialPaper(paper.Current.Defect);
        special.Order = model.CaptureSnapshot();
        var restore = GameSessionBootstrap.Load(Record(special)); yield return restore;
        Assert.That(restore.Result.Success, Is.True, restore.Result.Message);
        Assert.That(WorkshopOrder.Current.TrimDraft.LaidSteps, Is.EqualTo(2));
        Assert.That(WorkshopOrder.Current.OpenTrimDraft(CurtainEdgeStyle.DarkBrown), Is.SameAs(WorkshopOrder.Current.TrimDraft));
        Assert.That(WorkshopOrder.Current.OfficialInspection.Inspected, Is.EqualTo(1));
        Assert.That(WorkshopOrder.Current.OfficialInspection.Current.Defect, Is.EqualTo(special.Order.Inspection.Sheets[1].Defect));
        Assert.That(WorkshopOrder.Current.TryClassifyOfficialPaper(WorkshopOrder.Current.OfficialInspection.Current.Defect), Is.True);
        Assert.That(WorkshopOrder.Current.OfficialInspection.Inspected, Is.EqualTo(2));
        yield return new ExitPlayMode();
    }

    static void Teleport(PlayerController player, Vector3 position)
    {
        var body = player.GetComponent<CharacterController>(); body.enabled = false;
        player.transform.position = position; body.enabled = true; Physics.SyncTransforms();
    }

    static GameObject FindNpc(string name)
    {
        foreach (var npc in Object.FindObjectsByType<NpcCharacter>(FindObjectsSortMode.None))
            if (npc.DisplayName == name || npc.name == name) return npc.gameObject;
        return null;
    }

    sealed class BrokenSceneAccess : SessionSceneAccess
    {
        internal bool AfterLoad;
        public override AsyncOperation Load(string path)
        {
            if (!AfterLoad) throw new InvalidOperationException("Injected scene load failure");
            return base.Load(path);
        }
        public override bool Validate(Scene scene, out string error) { error = "Injected target validation failure"; return false; }
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying)
        {
            if (SessionState.GetInt(BackgroundKey, -1) >= 0)
                InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt(BackgroundKey, 0);
            if (SessionState.GetInt(InputKey, -1) >= 0)
                InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt(InputKey, 0);
            foreach (var device in InputSystem.devices)
                if (device.name == "SessionRestoreKeyboard") { InputSystem.RemoveDevice(device); break; }
            Time.timeScale = 1;
            yield return new ExitPlayMode();
        }
        RestorePreference(WorkshopPracticeMode.PreferenceKey, "SessionTests.Practice");
        RestorePreference("BambooHarvest.StartPreview", "SessionTests.Preview");
        SessionState.EraseInt(BackgroundKey); SessionState.EraseInt(InputKey);
        string directory = SessionState.GetString(TempKey, ""); SessionState.EraseString(TempKey);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            string full = Path.GetFullPath(directory);
            Assert.That(Path.GetDirectoryName(full), Is.EqualTo(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)).IgnoreCase);
            Assert.That(Path.GetFileName(full), Does.StartWith("GameSessionTests-"));
            Directory.Delete(full, true);
        }
    }

    static void RestorePreference(string key, string backup)
    {
        if (bool.TryParse(SessionState.GetString(backup, ""), out bool previous)) SessionState.SetBool(key, previous);
        SessionState.EraseString(backup);
    }
}
