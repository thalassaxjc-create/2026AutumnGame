using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class GameStateSnapshotTests
{
    WorkshopOrderSettings settings;
    GameStateSnapshot previous;

    [SetUp]
    public void SetUp()
    {
        if (WorkshopOrder.Current != null) previous = GameStateSnapshots.Capture();
        settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        settings.hideFlags = HideFlags.HideAndDontSave;
        settings.initialFunds = 500;
        GameStateSnapshots.ResetForNewGame(settings);
    }

    [TearDown]
    public void TearDown()
    {
        GameStateSnapshots.ResetForNewGame(settings);
        if (previous != null) GameStateSnapshots.RestoreBusinessState(previous, settings);
        if (previous == null) typeof(WorkshopOrder).GetProperty("Current").SetValue(null, null);
        Object.DestroyImmediate(settings);
    }

    static WorkshopOrder Order => WorkshopOrder.Current;
    static void Production(WorkshopOrder order)
    {
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder(); order.CloseComputer();
    }

    static void Day(int target)
    {
        Production(Order);
        while (Order.Days < target)
        {
            Assert.That(Order.CloseDay(), Is.True);
            Assert.That(Order.TryStartNextDay(), Is.True);
            Production(Order);
        }
    }

    [Test]
    public void BackpackKeepsEachCurtainsGradeAndUnreadStateThroughCollection()
    {
        Production(Order);
        void ReadBag()
        {
            Assert.That(Order.BagUnread, Is.True);
            typeof(WorkshopOrder).GetMethod("ReadBag", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(Order, null);
            Assert.That(Order.BagUnread, Is.False);
        }

        WorkshopOrderTests.WeaveCurtain(Order, WeavingMinigameController.WeavingGrade.S);
        Assert.That(InventoryPaperView.Products().Single().GradeLabel, Is.EqualTo("S"));
        ReadBag();
        WorkshopOrderTests.LacquerCurtain(Order, LacquerMinigameController.LacquerGrade.B);
        var wet = InventoryPaperView.Products().Single();
        Assert.That((wet.name, wet.GradeLabel), Is.EqualTo(("漆帘", "A")));
        ReadBag();
        Assert.That(Order.BeginDrying(), Is.True);
        Order.AdvanceTime(Order.RemainingDryingMinutes);
        Assert.That(InventoryPaperView.Products(), Is.Empty, "在架上的帘不重复放入背包");
        Assert.That(Order.TryCollectDried(), Is.True);
        Assert.That(Order.TryCollectDried(), Is.False);
        GameStateSnapshots.RestoreBusinessState(GameStateSnapshots.Capture(), settings);
        var dry = InventoryPaperView.Products().Single();
        Assert.That((dry.name, dry.GradeLabel), Is.EqualTo(("阴干素帘", "A")));
        ReadBag();
        GameStateSnapshots.RestoreBusinessState(GameStateSnapshots.Capture(), settings);
        Assert.That(Order.BagUnread, Is.False);
        WorkshopOrderTests.WeaveCurtain(Order, WeavingMinigameController.WeavingGrade.B);
        Assert.That(InventoryPaperView.Products().Select(x=>x.GradeLabel), Is.EqualTo(new[]{"B","A"}));
        ReadBag();
    }

    [Test]
    public void SpottedBambooAttemptResolutionSurvivesSaveAndBlocksReplay()
    {
        Production(Order);
        Assert.That(Order.BeginSpottedBambooAttempt(), Is.True);
        Assert.That(Order.TryResolveSpottedBambooTheft(true), Is.True);
        int funds = Order.Funds;
        var data = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(data, settings);
        Assert.That(Order.TryResolveSpottedBambooTheft(true), Is.False);
        Assert.That(Order.Funds, Is.EqualTo(funds));
        Assert.That(Order.BeginSpottedBambooAttempt(), Is.False);
        Assert.That(Order.TryResolveSpottedBambooTheft(false), Is.False);
        Assert.That(Order.SpottedBamboo, Is.Zero);
        Assert.That(Order.SpottedGroveHarvested, Is.False);
    }

    [Test]
    public void BusinessRoundTripIsIdempotentAndDoesNotAwardOrChargeAgain()
    {
        Production(Order);
        Assert.That(Order.TryBuyKnifeUpgrade(), Is.True);
        Assert.That(Order.TryBuyDrawingComb(), Is.True);
        Assert.That(Order.TryBuySpottedBamboo(), Is.True);
        Assert.That(Order.TryFinishTeaNotice(), Is.True);
        GreenBambooBag.RestoreSnapshot(3);
        TutorialProgress.MarkCompleted("movement");
        Order.Tick(.5f, true);
        GameStateSnapshot data = GameStateSnapshots.Capture();
        for (int i = 0; i < 3; i++)
        {
            GameStateSnapshots.RestoreBusinessState(data, settings);
            Same(data, GameStateSnapshots.Capture());
            Assert.That(Order.TryBuyKnifeUpgrade(), Is.False);
            Assert.That(Order.HasDrawingComb, Is.True);
            Assert.That(Order.TryBuyDrawingComb(), Is.False);
            Assert.That(Order.TryFinishTeaNotice(), Is.False);
            Assert.That(GreenBambooBag.Count, Is.EqualTo(3));
        }
    }

    [Test]
    public void SnapshotsAreIndependentAndInvalidRestoreDoesNotCommit()
    {
        Production(Order);
        var a = GameStateSnapshots.Capture();
        Order.TryBuyShuttleUpgrade();
        var b = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(a, settings);
        Assert.That(Order.HasAutomaticShuttle, Is.False);
        GameStateSnapshots.RestoreBusinessState(b, settings);
        Assert.That(Order.HasAutomaticShuttle, Is.True);
        int funds = Order.Funds;
        a.Craft.Removed = new bool[1];
        Assert.Throws<ArgumentException>(() => GameStateSnapshots.RestoreBusinessState(a, settings));
        Assert.That(Order.Funds, Is.EqualTo(funds));
        Assert.That(Order.HasAutomaticShuttle, Is.True);
    }

    [Test]
    public void PartialScrapingCopiesGridAndDoesNotConsumeAnotherBamboo()
    {
        GreenBambooBag.RestoreSnapshot(2);
        var craft = BambooCraftSession.Current;
        Assert.That(craft.Place(), Is.True);
        craft.BeginStroke(new Vector2(0, .5f)); craft.Drag(new Vector2(1, .5f), 1); craft.EndStroke();
        Assert.That(craft.StartNextStrip(), Is.True);
        craft.BeginStroke(new Vector2(0, .2f)); craft.Drag(new Vector2(.4f, .2f), 1); craft.EndStroke();
        WorkshopInventory.CaptureCraft(craft);
        var data = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(data, settings);
        Same(data, GameStateSnapshots.Capture());
        Assert.That(GreenBambooBag.Count, Is.EqualTo(1));
        Assert.That(BambooCraftSession.Current.Coverage, Is.GreaterThan(0));
        var before = data.Craft.Removed.ToArray();
        BambooCraftSession.Current.BeginStroke(new Vector2(0, .8f));
        BambooCraftSession.Current.Drag(new Vector2(1, .8f), 2);
        Assert.That(data.Craft.Removed, Is.EqualTo(before));
        GameStateSnapshots.RestoreBusinessState(data, settings);
        Assert.That(WorkshopInventory.RoughPieces, Is.EqualTo(BambooCraftSession.Current.RoughCount));
    }

    [Test]
    public void GateAndDrawingProgressRestoreWithoutTimeChargeReplay()
    {
        Production(Order);
        var craft = CompletePreparation();
        Order.ObserveBamboo(craft);
        Assert.That(craft.BeginGates(), Is.True);
        craft.TickFinishing(.2f, true, false);
        var gate = craft.CaptureSnapshot();
        Same(gate, BambooCraftProgress.RestoreSnapshot(gate).CaptureSnapshot());
        FinishGates(craft);
        Assert.That(craft.BeginDrawingGroup(), Is.True);
        craft.TickFinishing(.2f, false, true);
        WorkshopInventory.CaptureCraft(craft);
        var data = GameStateSnapshots.Capture();
        var restored = GameStateSnapshots.RestoreBusinessState(data, settings);
        Same(data, GameStateSnapshots.Capture());
        int elapsed = restored.ElapsedGameMinutes;
        restored.ObserveBamboo(BambooCraftSession.Current);
        Assert.That(restored.ElapsedGameMinutes, Is.EqualTo(elapsed));
        Assert.That(BambooCraftSession.Current.DrawProgress, Is.EqualTo(craft.DrawProgress));
    }

    [Test]
    public void ConfirmedDeliveryAndDaySettlementCannotPayTwiceAfterRestore()
    {
        Production(Order);
        var craft = CompletePreparation(); FinishGates(craft);
        for (int group = 0; group < BambooCraftProgress.FinishingGroups; group++)
        {
            Assert.That(craft.BeginDrawingGroup(), Is.True);
            bool pulling = true;
            for (int i = 0; i < 1500 && craft.Stage == BambooCraftProgress.Step.Drawing; i++)
            {
                if (craft.Tension >= .44f) pulling = false;
                if (craft.Tension <= .08f) pulling = true;
                craft.TickFinishing(.05f, false, pulling);
            }
        }
        WorkshopInventory.CaptureCraft(craft);
        Assert.That(Order.Begin(WorkshopOrder.Stage.Weaving), Is.True);
        Order.ConfirmWeaving(new WeavingMinigameController.WeavingResult { grade = WeavingMinigameController.WeavingGrade.D, gameMinutes = 60 });
        Assert.That(Order.Begin(WorkshopOrder.Stage.Lacquer), Is.True);
        Order.ConfirmLacquer(new LacquerMinigameController.LacquerResult { grade = LacquerMinigameController.LacquerGrade.D, gameMinutes = 20 });
        Assert.That(Order.BeginDrying(), Is.True); Order.AdvanceTime(settings.dryingMinutes);
        var onRack = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(onRack, settings);
        Assert.That(Order.RackReadyCount, Is.EqualTo(1));
        Assert.That(Order.Submit(), Is.False);
        Assert.That(Order.TryCollectDried(), Is.True);
        Assert.That(Order.Submit(), Is.True);
        var submitted = GameStateSnapshots.Capture();
        for (int i = 0; i < 2; i++)
        {
            GameStateSnapshots.RestoreBusinessState(submitted, settings);
            int funds = Order.Funds;
            Assert.That(Order.Submit(), Is.False);
            Assert.That(Order.Funds, Is.EqualTo(funds));
            Same(submitted, GameStateSnapshots.Capture());
        }
        Assert.That(Order.CloseDay(), Is.True);
        var closed = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(closed, settings);
        Assert.That(Order.CloseDay(), Is.False);
        Same(closed, GameStateSnapshots.Capture());
    }

    [Test]
    public void FourthDayRestoresExactSpecialCurtainsAndTheirDraftOwnership()
    {
        Day(4);
        Assert.That(Order.TryFinishThreadRepair(), Is.True);
        Assert.That(Order.TrySelectPattern(CurtainPatternKind.TiedFlower), Is.True);
        var data = GameStateSnapshots.Capture();
        Assert.That(data.Order.ThreadRepairId, Is.EqualTo(data.Order.PatternOwnerId));
        GameStateSnapshots.RestoreBusinessState(data, settings);
        Assert.That(Order.TryFinishThreadRepair(), Is.False);
        FinishPattern(Order.PatternDraft);
        Assert.That(Order.TryConfirmPattern(), Is.True);
        Assert.That(Order.Submit(), Is.True);
        Assert.That(Order.TryFinishWarpRepair(), Is.True);
        Assert.That(Order.OpenTrimDraft(), Is.Not.Null);
        var second = GameStateSnapshots.Capture();
        Assert.That(second.Order.WarpRepairId, Is.Not.EqualTo(second.Order.ThreadRepairId));
        GameStateSnapshots.RestoreBusinessState(second, settings);
        Same(second, GameStateSnapshots.Capture());
        // The delivered thread-repair curtain remains a valid story reference even outside stock.
        Assert.That(second.Order.StockIds, Does.Not.Contain(second.Order.ThreadRepairId));
        Assert.That(Order.TryFinishWarpRepair(), Is.False);
        var trim = Order.TrimDraft;
        for (int i = trim.LaidSteps; i < VermilionTrimDraft.TotalSteps; i++)
        {
            if (!trim.Held) trim.TryGrip(trim.Front);
            trim.Drag(VermilionTrimDraft.GuidePoint(i + 1));
        }
        Assert.That(Order.TryConfirmVermilionTrim(), Is.True);
        Assert.That(Order.Submit(), Is.True);
    }

    [Test]
    public void FifthDayLessonCurtainAndRewardGuardRestore()
    {
        Day(5);
        Assert.That(Order.PrepareAilinLesson(), Is.True);
        Assert.That(Order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape), Is.True);
        Assert.That(Order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave), Is.True);
        Assert.That(Order.TrySelectPattern(CurtainPatternKind.TiedFlower), Is.True);
        var data = GameStateSnapshots.Capture();
        Assert.That(data.Order.PatternOwnerId, Is.EqualTo(data.Order.AilinId));
        GameStateSnapshots.RestoreBusinessState(data, settings);
        FinishPattern(Order.PatternDraft);
        Assert.That(Order.TryConfirmPattern(), Is.True);
        var advice = Order.CaptureSnapshot().PatternFault;
        Assert.That(Order.TryGivePatternAdvice(advice), Is.True);
        Assert.That(Order.TryFinishLesson(WorkshopOrder.PaperDestination.Journal), Is.True);
        var finished = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(finished, settings);
        int funds = Order.Funds;
        Assert.That(Order.TryFinishLesson(WorkshopOrder.PaperDestination.Journal), Is.False);
        Assert.That(Order.Funds, Is.EqualTo(funds));
        Same(finished, GameStateSnapshots.Capture());
        Assert.That(TutorialProgress.IsCompleted("Ailin"), Is.False);
    }

    [Test]
    public void PapersRestoreActualOrderAndDoNotConsumeRandomNumbers()
    {
        // Acquire a real round through the existing side-quest interface.
        Day(2); Order.AdvanceTime(6 * 60);
        Assert.That(Order.TryBuyOfficialTip(), Is.True);
        Assert.That(Order.OpenOfficialInspection(), Is.Null, "开工前不能提前验纸");
        Order.AdvanceTime((WorkshopOrder.OfficialOpeningHour - Order.Hour) * 60 - Order.Minute);
        var round = Order.OpenOfficialInspection(); Assert.That(round, Is.Not.Null);
        Order.TryClassifyOfficialPaper(round.Current.Defect);
        var data = round.CaptureSnapshot();
        UnityEngine.Random.State random = UnityEngine.Random.state;
        var restored = PaperInspectionRound.RestoreSnapshot(data);
        Assert.That(UnityEngine.Random.state, Is.EqualTo(random));
        Same(data, restored.CaptureSnapshot());
        var session = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(session, settings);
        while (!Order.OfficialInspection.Complete)
            Assert.That(Order.TryClassifyOfficialPaper(Order.OfficialInspection.Current.Defect), Is.True);
        var paid = GameStateSnapshots.Capture();
        GameStateSnapshots.RestoreBusinessState(paid, settings);
        int funds = Order.Funds;
        Assert.That(Order.TryClassifyOfficialPaper(PaperInspectionRound.Condition.Clean), Is.False);
        Assert.That(Order.Funds, Is.EqualTo(funds));
    }

    [Test]
    public void PatternAndTrimKeepPartialWorkButReleasePointerOwnership()
    {
        var draft = new CurtainPatternDraft(CurtainPatternKind.Turtle);
        draft.TryGrip(draft.Shuttle); draft.Drag(draft.GuidePosition(0, .3f), draft.GoesUnder(0, 0));
        var data = draft.CaptureSnapshot();
        var restored = CurtainPatternDraft.RestoreSnapshot(data);
        Assert.That(restored.IsGripped, Is.False); Same(data, restored.CaptureSnapshot());
        restored.TryGrip(restored.Shuttle); restored.Drag(restored.GuidePosition(0, .7f), false);
        Assert.That(data.Passes[0].Shuttle.x, Is.EqualTo(.3f).Within(.001));
        var trim = new VermilionTrimDraft(); trim.TryGrip(trim.Front); trim.Drag(VermilionTrimDraft.GuidePoint(1));
        var t = trim.CaptureSnapshot();
        var r = VermilionTrimDraft.RestoreSnapshot(t);
        Assert.That(r.Held, Is.False); Assert.That(r.LaidSteps, Is.EqualTo(1));
    }

    [Test]
    public void JournalPhotosAndQueuesAreDeepCopiedAndKeepEntryIdentity()
    {
        var journal = new WorkshopJournal();
        var data = new WorkshopJournal.Snapshot
        {
            Events = { new WorkshopJournal.EntrySnapshot { Id = "event-1", Title = "标题", Notes = "正文", Photo = new byte[] { 1, 2, 3 } } },
            People = { new WorkshopJournal.EntrySnapshot { Id = "person-1", Title = "老周", Notes = "初次交谈" } },
            Unphotographed = new[] { "event-1" }, Unread = new[] { "event-1" }, KnownPeople = new[] { "老周" }
        };
        journal.RestoreSnapshot(data); data.Events[0].Photo[0] = 99;
        var captured = journal.CaptureSnapshot(); Assert.That(captured.Events[0].Photo[0], Is.EqualTo(1));
        journal.RestoreSnapshot(captured); Same(captured, journal.CaptureSnapshot());
        captured.Events[0].Photo[0] = 88;
        Assert.That(journal.CaptureSnapshot().Events[0].Photo[0], Is.EqualTo(1));
        captured.Unread[0] = "missing";
        Assert.Throws<ArgumentException>(() => journal.RestoreSnapshot(captured));
        Assert.That(journal.CaptureSnapshot().Unread[0], Is.EqualTo("event-1"));
    }

    [Test]
    public void RunningRhythmCannotBeCapturedAndResetClearsSession()
    {
        Production(Order);
        var craft = BambooCraftSession.Current.CaptureSnapshot();
        craft.ThreadCount = 100;
        BambooCraftSession.RestoreSnapshot(craft);
        WorkshopInventory.CaptureCraft(BambooCraftSession.Current);
        Assert.That(Order.Begin(WorkshopOrder.Stage.Weaving), Is.True);
        Assert.Throws<InvalidOperationException>(() => GameStateSnapshots.Capture());
        Order.Leave(WorkshopOrder.Stage.Weaving);
        TutorialProgress.MarkCompleted("test"); GreenBambooBag.RestoreSnapshot(2);
        GameStateSnapshots.ResetForNewGame(settings);
        Assert.That(WorkshopInventory.TotalThreads, Is.Zero);
        Assert.That(GreenBambooBag.Count, Is.Zero);
        Assert.That(BambooCraftSession.Current.Stage, Is.EqualTo(BambooCraftProgress.Step.PlaceBamboo));
        Assert.That(TutorialProgress.IsCompleted("test"), Is.False);
        Assert.That(Order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Opening));
    }

    [Test]
    public void WorldIdsAreUniqueAndStableAndPartialChopsRestoreWithoutPickup()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var bamboo = Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None);
        Assert.That(bamboo.Select(b => b.PersistenceId).Distinct().Count(), Is.EqualTo(bamboo.Length));
        var first = bamboo[0]; string id = first.PersistenceId;
        var data = first.CaptureSnapshot(); data.Chops = 3;
        first.RestoreSnapshot(data);
        Assert.That(first.Chops, Is.EqualTo(3));
        Assert.That(GreenBambooBag.Count, Is.Zero);
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        Assert.That(Object.FindObjectsByType<ChopableBamboo>(FindObjectsSortMode.None).Any(b => b.PersistenceId == id), Is.True);
    }

    [Test]
    public void SeparateTrackedCraftIsRestoredAsItsOwnAuthority()
    {
        var other = new BambooCraftProgress();
        var data = other.CaptureSnapshot(); data.ThreadCount = 40;
        other = BambooCraftProgress.RestoreSnapshot(data);
        WorkshopInventory.CaptureCraft(other);
        var snapshot = GameStateSnapshots.Capture();
        Assert.That(snapshot.Inventory.TracksSessionCraft, Is.False);
        GameStateSnapshots.RestoreBusinessState(snapshot, settings);
        Assert.That(WorkshopInventory.BambooThreads, Is.EqualTo(40));
        Assert.That(BambooCraftSession.Current.ThreadCount, Is.Zero);
        Assert.That(WorkshopInventory.ConsumeThreads(10, out _), Is.True);
        Assert.That(WorkshopInventory.BambooThreads, Is.EqualTo(30));
        Assert.That(snapshot.Inventory.OtherTrackedCraft.ThreadCount, Is.EqualTo(40));
    }

    [Test]
    public void DrawingDamageReleaseRequirementIsBusinessStateNotMouseOwnership()
    {
        var data = BambooCraftSession.CaptureSnapshot();
        data.Stage = BambooCraftProgress.Step.Drawing;
        data.DrawProgress = .4f; data.Tension = .6f; data.DrawNeedsRelease = true;
        var craft = BambooCraftProgress.RestoreSnapshot(data);
        craft.TickFinishing(.05f, false, true);
        Assert.That(craft.DrawProgress, Is.EqualTo(.4f));
        Assert.That(craft.DrawNeedsRelease, Is.True);
    }

    [Test]
    public void DuplicateCurtainIdsAreRejectedWithoutChangingLiveState()
    {
        Day(4); Order.TryFinishThreadRepair();
        var data = GameStateSnapshots.Capture();
        data.Order.Curtains.Add(data.Order.Curtains[0]);
        var original = Order;
        Assert.Throws<ArgumentException>(() => GameStateSnapshots.RestoreBusinessState(data, settings));
        Assert.That(Order, Is.SameAs(original));
        Assert.That(Order.ThreadRepaired, Is.True);
    }

    [Test]
    public void PlayerLocationInterfacePreservesControllerStateAndFallbackSpawn()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var root = new GameObject("Snapshot test player");
        try
        {
            var player = root.AddComponent<PlayerController>();
            var controller = root.GetComponent<CharacterController>();
            controller.enabled = false;
            root.transform.SetPositionAndRotation(new Vector3(1, 2, 3), Quaternion.Euler(0, 70, 0));
            var data = player.CaptureLocationSnapshot(SceneTransitionState.SpawnHomeExterior);
            root.transform.position = Vector3.zero;
            player.RestoreLocationSnapshot(data);
            Assert.That(root.transform.position, Is.EqualTo(data.Position));
            Assert.That(Quaternion.Angle(root.transform.rotation, data.Rotation), Is.LessThan(.001));
            Assert.That(controller.enabled, Is.False);
            Assert.That(data.SafeSpawnId, Is.EqualTo(SceneTransitionState.SpawnHomeExterior));
            data.ScenePath = "invalid";
            Assert.Throws<ArgumentException>(() => player.RestoreLocationSnapshot(data));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void SnapshotTreeContainsOnlyDataAndNoUnityObjectsOrCallbacks()
    {
        PlainData(GameStateSnapshots.Capture());
    }

    static void PlainData(object value)
    {
        if (value == null || value is string) return;
        Assert.That(value is Object || value is Delegate, Is.False, value.GetType().FullName);
        if (value is IEnumerable sequence) { foreach (object entry in sequence) PlainData(entry); return; }
        if (value.GetType().IsPrimitive || value is decimal || value.GetType().IsEnum) return;
        foreach (var field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)) PlainData(field.GetValue(value));
    }

    static BambooCraftProgress CompletePreparation()
    {
        GreenBambooBag.RestoreSnapshot(1);
        var craft = BambooCraftSession.Current;
        Assert.That(craft.Place(), Is.True);
        craft.BeginStroke(new Vector2(0, .5f)); craft.Drag(new Vector2(1, .5f), 1); craft.EndStroke();
        for (int round = 0; round < BambooCraftProgress.ScrapingRounds; round++)
        {
            Assert.That(craft.StartNextStrip(), Is.True);
            for (int row = 1; row < 12; row += 3)
            {
                craft.BeginStroke(new Vector2(0, row / 11f));
                craft.Drag(new Vector2(1, row / 11f), 2); craft.EndStroke();
            }
        }
        return craft;
    }

    static void FinishGates(BambooCraftProgress craft)
    {
        if (!craft.IsGateStage) Assert.That(craft.BeginGates(), Is.True);
        BambooFinishingTests.PassGates(craft);
    }

    static void FinishPattern(CurtainPatternDraft draft)
    {
        for (int row = draft.CompletedRows; row < CurtainPatternDraft.RowCount; row++)
            for (int crossing = 0; crossing < CurtainPatternDraft.CrossingsPerRow; crossing++)
            {
                if (!draft.IsGripped) Assert.That(draft.TryGrip(draft.Shuttle), Is.True);
                float to = crossing == CurtainPatternDraft.CrossingsPerRow - 1 ? 1 : CurtainPatternDraft.CrossingProgress(crossing) + .01f;
                Assert.That(draft.Drag(draft.GuidePosition(row, to), draft.GoesUnder(row, crossing)), Is.True);
            }
        draft.Release(); Assert.That(draft.CanConfirm, Is.True);
    }

    // Compares every public schema field recursively; catches omissions without using a serializer.
    static void Same(object a, object b)
    {
        Assert.That(b == null, Is.EqualTo(a == null)); if (a == null) return;
        Type type = a.GetType(); Assert.That(b.GetType(), Is.EqualTo(type));
        if (type.IsValueType || a is string) { Assert.That(b, Is.EqualTo(a)); return; }
        if (a is IEnumerable left)
        {
            var aa = left.Cast<object>().ToArray(); var bb = ((IEnumerable)b).Cast<object>().ToArray();
            Assert.That(bb.Length, Is.EqualTo(aa.Length)); for (int i = 0; i < aa.Length; i++) Same(aa[i], bb[i]); return;
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public)) Same(field.GetValue(a), field.GetValue(b));
    }
}
