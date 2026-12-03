using System;
using System.Collections;
using System.IO;
using System.Linq;
using GamePersistence;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class SaveScheduleTests
{
    [TestCase(599.999, false)]
    [TestCase(600, true)]
    [TestCase(1800, true)]
    public void ThresholdUsesEligibleRealSeconds(double elapsed, bool due)
    {
        Assert.That(new SaveSchedule().Step(elapsed, 1, true, true), Is.EqualTo(due));
    }

    [Test]
    public void UnsafePeriodQueuesOnlyOneRequestWithoutCatchupBurst()
    {
        var clock = new SaveSchedule();
        Assert.That(clock.Step(2400, 2400, true, false), Is.False);
        Assert.That(clock.Pending, Is.True);
        Assert.That(clock.Step(2401, 1, true, true), Is.True);
        clock.Completed(true);
        Assert.That(clock.Step(0, 0, true, true), Is.False);
        Assert.That(clock.Pending, Is.False);
    }

    [Test]
    public void FailureRetainsRequestAndWaitsThirtyRealSeconds()
    {
        var clock = new SaveSchedule();
        Assert.That(clock.Step(600, 600, true, true), Is.True); clock.Completed(false);
        for (int i = 0; i < 29; i++) Assert.That(clock.Step(600, 1, true, true), Is.False);
        Assert.That(clock.Pending, Is.True);
        Assert.That(clock.Step(600, 1, true, true), Is.True);
    }

    [Test]
    public void RestoredOverdueCycleWaitsForActivePlayAndResetClearsOldRequest()
    {
        var clock = new SaveSchedule();
        Assert.That(clock.Step(800, 10, false, true), Is.False);
        Assert.That(clock.Step(800, 0, true, true), Is.False);
        Assert.That(clock.Step(801, 1, true, true), Is.True);
        clock.Completed(false); clock.Reset();
        Assert.That(clock.Pending, Is.False);
        Assert.That(clock.Step(0, 1, true, true), Is.False);
    }

    [TestCase(-1)]
    [TestCase(double.NaN)]
    [TestCase(double.PositiveInfinity)]
    public void InvalidDeltasCannotEnterClock(double delta) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SaveSchedule().Step(0, delta, true, true));
}

/// <summary>Real WorldScene, singleton, modal owners, snapshots and isolated filesystem; no full playthrough.</summary>
public sealed class SaveManagerSceneTests
{
    const string DirectoryKey = "SaveManagerTests.Directory";
    static WorkshopOrderSettings Rules => Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
    static SaveManager Manager => SaveManager.Instance;
    static SaveRequestResult duringChange;
    static void CaptureDuringChange() => duringChange = Manager.SaveManual();
    static string DirectoryPath => SessionState.GetString(DirectoryKey, "");

    sealed class Clock : SaveManager.IFrameClock
    {
        public double Delta;
        public bool Focus = true;
        public double DeltaSeconds { get { double value = Delta; Delta = 0; return value; } }
        public bool Focused => Focus;
    }
    sealed class FaultDisk : SaveFileAccess
    {
        public bool Fail;
        public int Writes;
        public SaveRequestResult Reentrant;
        public bool Reenter;
        public override void WriteNewDurably(string path, byte[] data)
        {
            Writes++;
            if (Reenter) { Reenter = false; Reentrant = Manager.SaveManual(); }
            if (Fail) throw new IOException("Injected storage failure");
            base.WriteNewDurably(path, data);
        }
    }

    static void Prepare()
    {
        Backup(WorkshopPracticeMode.PreferenceKey, "SaveManagerTests.Practice");
        Backup("BambooHarvest.StartPreview", "SaveManagerTests.Preview");
        SessionState.SetString(DirectoryKey, Path.Combine(Path.GetTempPath(), "GameSaveManagerTests-" + Guid.NewGuid().ToString("N")));
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
    }
    static void Backup(string key, string backup)
    { SessionState.SetBool(backup, SessionState.GetBool(key, false)); SessionState.SetBool(key, false); }

    static IEnumerator Begin(Clock clock, SaveFileAccess disk = null)
    {
        yield return null;
        Assert.That(Manager, Is.Not.Null);
        Manager.FrameClock = clock;
        Manager.ConfigureStore(new SaveFileStore(Rules, DirectoryPath, disk));
        yield return GameSessionBootstrap.StartNewGame();
        Object.FindFirstObjectByType<OpeningSequence>().CompleteImmediately();
        var order = WorkshopOrder.Current;
        order.CloseIntroduction(WorkshopOrder.Phase.Village); order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer(); order.SetClockSpeed(WorkshopOrder.ClockSpeed.Normal);
        GameFlowModalState.NotifyInteractReleased();
        yield return null; yield return null;
        Assert.That(SaveSafety.Check(out string reason), Is.EqualTo(SaveBlockReason.None), reason);
    }

    static IEnumerator Tick(Clock clock, double seconds)
    { clock.Delta = seconds; yield return null; yield return null; }
    static SaveFileStore Store() => new(Rules, DirectoryPath);
    static SaveListEntry[] Entries() => Store().List().Value.ToArray();

    [UnityTest]
    public IEnumerator RealSceneTimerAndIndependentManualFilesUseExistingStore()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        yield return Tick(clock, 599);
        Assert.That(Entries(), Is.Empty);
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Quadruple);
        yield return Tick(clock, 1);
        Assert.That(Manager.LastAutomaticResult.Success, Is.True, Manager.LastAutomaticResult.Message);
        Assert.That(Entries().Length, Is.EqualTo(1));
        Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.EqualTo(600));
        Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.Zero);
        var automatic = Store().LatestValid().Value;
        Assert.That(automatic.AutoSaveElapsedSeconds, Is.Zero);
        Assert.That(automatic.ActivePlaySeconds, Is.EqualTo(600));
        Assert.That(automatic.Snapshot.Location.ScenePath, Is.EqualTo(SceneTransitionState.WorldScenePath));

        var first = Manager.SaveManual(); var second = Manager.SaveManual();
        Assert.That(first.Success && second.Success, Is.True, first.Message + second.Message);
        Assert.That(first.SaveId, Is.Not.EqualTo(second.SaveId));
        Assert.That(first.SavedAtUtc.HasValue, Is.True);
        var funds = WorkshopOrder.Current.Funds; var bamboo = GreenBambooBag.Count;
        for (int i = 0; i < 5; i++) yield return Tick(clock, 600);
        Assert.That(Entries().Count(x => x.Kind == SaveKind.Automatic), Is.EqualTo(3));
        Assert.That(Entries().Count(x => x.Kind == SaveKind.Manual), Is.EqualTo(2));
        Assert.That(Store().ReadById(first.SaveId).Success && Store().ReadById(second.SaveId).Success, Is.True);
        Assert.That(WorkshopOrder.Current.Funds, Is.EqualTo(funds)); Assert.That(GreenBambooBag.Count, Is.EqualTo(bamboo));
    }

    [UnityTest]
    public IEnumerator PauseFocusMenusAndLoadingDoNotAccumulateButCraftDialogsDo()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        clock.Focus = false; yield return Tick(clock, 40); clock.Focus = true;
        Time.timeScale = 0; yield return Tick(clock, 40); Time.timeScale = 1;
        WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        yield return Tick(clock, 40); WorkshopOrder.Current.SetClockSpeed(WorkshopOrder.ClockSpeed.Normal);
        using (SaveSafety.Pause("存档列表已打开")) { yield return Tick(clock, 40); }
        var hud = Object.FindFirstObjectByType<WorkshopHudV2>(); Assert.That(hud, Is.Not.Null);
        GameFlowModalState.Acquire(hud); yield return Tick(clock, 40); GameFlowModalState.Release(hud, false);
        SceneTransitionState.IsLoading = true; yield return Tick(clock, 40); SceneTransitionState.IsLoading = false;
        Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.Zero);

        object dialogue = new object(); GameFlowModalState.Acquire(dialogue);
        yield return Tick(clock, 700);
        Assert.That(Manager.HasPendingAutomaticSave, Is.True); Assert.That(Entries(), Is.Empty);
        Assert.That(Manager.SaveManual().Status, Is.EqualTo(SaveRequestStatus.Unsafe));
        GameFlowModalState.Release(dialogue, false); yield return Tick(clock, 1);
        Assert.That(Entries().Length, Is.EqualTo(1)); Assert.That(Manager.HasPendingAutomaticSave, Is.False);
        yield return Tick(clock, 0); Assert.That(Entries().Length, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator FailedAutomaticSaveRetainsOldFilesAndRetriesWithoutReentrancy()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); var disk = new FaultDisk(); yield return Begin(clock, disk);
        var manual = Manager.SaveManual(); Assert.That(manual.Success, Is.True, manual.Message);
        for (int i = 0; i < 3; i++) yield return Tick(clock, 600);
        var ids = Entries().Select(x => x.SaveId).ToArray();
        disk.Fail = true; yield return Tick(clock, 600);
        Assert.That(Manager.LastAutomaticResult.Status, Is.EqualTo(SaveRequestStatus.FileFailure));
        Assert.That(Manager.HasPendingAutomaticSave, Is.True);
        Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.EqualTo(600));
        Assert.That(Manager.SaveManual().Status, Is.EqualTo(SaveRequestStatus.FileFailure));
        int attempts = disk.Writes;
        yield return Tick(clock, 29); Assert.That(disk.Writes, Is.EqualTo(attempts));
        CollectionAssert.AreEquivalent(ids, Entries().Select(x => x.SaveId));
        disk.Fail = false; disk.Reenter = true;
        yield return Tick(clock, 1);
        Assert.That(Manager.LastAutomaticResult.Success, Is.True, Manager.LastAutomaticResult.Message);
        Assert.That(disk.Reentrant.Status, Is.EqualTo(SaveRequestStatus.Busy));
        Assert.That(Store().ReadById(manual.SaveId).Success, Is.True);
        Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.Zero);
        yield return Tick(clock, 0); Assert.That(disk.Writes, Is.EqualTo(attempts + 1));
    }

    [UnityTest]
    public IEnumerator LoadingSameRunRestoresTimersAndNewGameResetsWithoutDuplicateWriter()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        yield return Tick(clock, 234);
        var saved = Manager.SaveManual(); Assert.That(saved.Success, Is.True, saved.Message);
        string run = saved.Record.PlaythroughId;
        for (int i = 0; i < 2; i++)
        {
            yield return Tick(clock, 50);
            var load = GameSessionBootstrap.Load(Store().ReadById(saved.SaveId)); yield return load;
            Assert.That(load.Result.Success, Is.True, load.Result.Message);
            Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.EqualTo(234));
            Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.EqualTo(234));
            Assert.That(Object.FindObjectsByType<SaveManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }
        saved.Record.ActivePlaySeconds = 720; saved.Record.AutoSaveElapsedSeconds = 600;
        var overdue = GameSessionBootstrap.Load(saved.Record); yield return overdue;
        Assert.That(overdue.Result.Success, Is.True, overdue.Result.Message);
        yield return Tick(clock, 0);
        Assert.That(Entries().Length, Is.EqualTo(1), "Loading an overdue cycle must not itself create a save.");
        GameFlowModalState.NotifyInteractReleased(); yield return Tick(clock, 1);
        Assert.That(Entries().Length, Is.EqualTo(2));
        yield return GameSessionBootstrap.StartNewGame();
        Assert.That(GameSessionBootstrap.PlaythroughId, Is.Not.EqualTo(run));
        Assert.That(GameSessionBootstrap.GetSaveContext().ActivePlaySeconds, Is.Zero);
        Assert.That(GameSessionBootstrap.GetSaveContext().AutoSaveElapsedSeconds, Is.Zero);
        Assert.That(Entries().Length, Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator ActualNpcDialogueDefersSaveUntilClosed()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        var npc = Object.FindObjectsByType<NpcCharacter>(FindObjectsSortMode.None).First(x => x.DisplayName == "舅舅");
        var player = Object.FindFirstObjectByType<PlayerController>();
        var body = player.GetComponent<CharacterController>(); body.enabled = false;
        player.transform.position = npc.transform.position + Vector3.right * 1.2f;
        body.enabled = true; Physics.SyncTransforms();
        SceneTransitionState.MustLeaveTrigger = false; SceneTransitionState.WaitForInteractRelease = false;
        yield return null;
        Assert.That(npc.GetComponent<NpcDialogueInteraction>().TryBeginInteraction(), Is.True);
        yield return Tick(clock, 600);
        Assert.That(Manager.HasPendingAutomaticSave, Is.True); Assert.That(Entries(), Is.Empty);
        Assert.That(Manager.SaveManual().Status, Is.EqualTo(SaveRequestStatus.Unsafe));
        npc.GetComponent<TemporaryDialogueEntryPoint>().CloseDialogue();
        GameFlowModalState.NotifyInteractReleased(); yield return Tick(clock, 1);
        Assert.That(Manager.LastAutomaticResult.Success, Is.True, Manager.LastAutomaticResult.Message);
        Assert.That(Entries().Length, Is.EqualTo(1)); Assert.That(player.enabled, Is.True);
    }

    [UnityTest]
    public IEnumerator OpenRhythmControllerWithoutModalOwnerStillBlocksSaving()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        Assert.That(SceneTransitionManager.TryRequest(SceneTransitionState.WorkshopSceneName, SceneTransitionState.SpawnWorkshopEntrance), Is.True);
        while (SceneTransitionState.IsLoading) yield return null;
        yield return null; yield return null;
        var rhythm = Object.FindFirstObjectByType<WeavingMinigameController>(FindObjectsInactive.Include);
        Assert.That(rhythm, Is.Not.Null); rhythm.OpenPreview();
        Assert.That(rhythm.IsOpen, Is.True);
        Assert.That(Manager.SaveManual().BlockReason, Is.EqualTo(SaveBlockReason.UnconfirmedResult));
        yield return Tick(clock, 700);
        Assert.That(Manager.HasPendingAutomaticSave, Is.True); Assert.That(Entries(), Is.Empty);
        rhythm.Close(); yield return Tick(clock, 1);
        Assert.That(Manager.LastAutomaticResult.Success, Is.True, Manager.LastAutomaticResult.Message);
        Assert.That(Entries().Length, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator BusinessNotificationAndExplicitLocksRefuseIncompleteCapture()
    {
        Prepare(); yield return new EnterPlayMode();
        var clock = new Clock(); yield return Begin(clock);
        using (SaveSafety.Block("奖励尚未结算"))
        {
            var result = Manager.SaveManual(); Assert.That(result.Status, Is.EqualTo(SaveRequestStatus.Unsafe));
            Assert.That(result.Message, Is.EqualTo("奖励尚未结算"));
        }
        duringChange = null;
        WorkshopInventory.Changed += CaptureDuringChange;
        try { GreenBambooBag.AddOne(); }
        finally { WorkshopInventory.Changed -= CaptureDuringChange; }
        Assert.That(duringChange, Is.Not.Null);
        Assert.That(duringChange.BlockReason, Is.EqualTo(SaveBlockReason.StateChanging));
        Assert.That(Entries(), Is.Empty);
        yield return Tick(clock, 0);
        Assert.That(Manager.SaveManual().Success, Is.True);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (Application.isPlaying) { SceneTransitionState.IsLoading = false; Time.timeScale = 1; yield return new ExitPlayMode(); }
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool("SaveManagerTests.Practice", false));
        SessionState.SetBool("BambooHarvest.StartPreview", SessionState.GetBool("SaveManagerTests.Preview", false));
        SessionState.EraseBool("SaveManagerTests.Practice"); SessionState.EraseBool("SaveManagerTests.Preview");
        string directory = DirectoryPath; SessionState.EraseString(DirectoryKey);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            string full = Path.GetFullPath(directory);
            Assert.That(Path.GetDirectoryName(full), Is.EqualTo(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar)).IgnoreCase);
            Assert.That(Path.GetFileName(full), Does.StartWith("GameSaveManagerTests-"));
            Directory.Delete(full, true);
        }
    }
}
