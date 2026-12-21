using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using GamePersistence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SaveFileStoreTests
{
    string root;
    WorkshopOrderSettings rules;
    SaveFileStore store;
    SaveContext context;
    GameStateSnapshot snapshot;
    DateTimeOffset now;

    [SetUp]
    public void SetUp()
    {
        root = Path.Combine(Path.GetTempPath(), "GameSaveFileTests-" + Guid.NewGuid().ToString("N"));
        rules = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        rules.hideFlags = HideFlags.HideAndDontSave;
        rules.initialFunds = 1000;
        now = new DateTimeOffset(2026, 12, 1, 9, 8, 7, TimeSpan.Zero).AddTicks(1234567);
        context = new SaveContext { PlaythroughId = SaveContext.NewPlaythroughId(), ActivePlaySeconds = 1444.125, AutoSaveElapsedSeconds = 244.125 };
        snapshot = NewSnapshot();
        store = NewStore();
    }

    SaveFileStore NewStore(SaveFileAccess disk = null) => new(rules, root, disk, () => now);

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(rules);
        // Only remove the uniquely owned, verified test directory, never persistentDataPath/Saves.
        string resolved = Path.GetFullPath(root);
        string temporary = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        Assert.That(Path.GetDirectoryName(resolved), Is.EqualTo(temporary).IgnoreCase);
        Assert.That(Path.GetFileName(resolved), Does.StartWith("GameSaveFileTests-"));
        if (Directory.Exists(resolved)) Directory.Delete(resolved, true);
    }

    GameStateSnapshot NewSnapshot(int day = 1)
    {
        var order = new WorkshopOrder(rules);
        if (day > 1)
        {
            Production(order);
            while (order.Days < day)
            {
                Assert.That(order.CloseDay(), Is.True); Assert.That(order.TryStartNextDay(), Is.True); Production(order);
            }
        }
        return new GameStateSnapshot { Order = order.CaptureSnapshot(), Craft = new BambooCraftProgress().CaptureSnapshot(),
            Inventory = new WorkshopInventory.Snapshot(), GreenBamboo = 2, Tutorial = new TutorialProgress.Snapshot { CompletedSteps = new[] { "move", "interact" } },
            Location = new PlayerController.LocationSnapshot { ScenePath = SceneTransitionState.WorldScenePath,
                SafeSpawnId = SceneTransitionState.SpawnHomeExterior, Position = new Vector3(-78.125f, .000012345f, 36.333332f), Rotation = Quaternion.Euler(0, 63.25f, 0) } };
    }

    static void Production(WorkshopOrder order)
    {
        order.CompleteOpening(); order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.CloseIntroduction(WorkshopOrder.Phase.Home); order.ReadOrder(); order.CloseComputer();
    }

    string FileFor(SaveRecord record) => Path.Combine(root, record.Kind == SaveKind.Manual ? "manual" : "auto",
        record.Kind == SaveKind.Manual ? record.SaveId + ".sav" : "auto-" + record.AutoSlot + ".sav");

    SaveRecord Manual()
    {
        var result = store.SaveManual(snapshot, context); Assert.That(result.Success, Is.True, result.Message); return result.Value;
    }

    SaveRecord Auto()
    {
        now = now.AddMinutes(1);
        var result = store.SaveAutomatic(snapshot, context); Assert.That(result.Success, Is.True, result.Message); return result.Value;
    }

    [Test]
    public void HandbookRestoresProgressAndSelectedSealAndHandlesOlderSaves()
    {
        snapshot = NewSnapshot(5);
        snapshot.Order.Festival.ZhouOrder = true;
        snapshot.Order.Settlements[3].RequiredSheets = 3;
        snapshot.Order.Festival.Titles = 1;
        snapshot.Order.Festival.Samples = 2;
        var book = snapshot.Order.Learning;
        book.Signed = 0;
        book.Skill[1] = 61;
        book.Works.Add(new WorkshopOrder.Work { Day = 2, Pattern = CurtainPatternKind.Turtle,
            Grade = WorkshopOrder.QualityGrade.B });
        var save = Manual();
        var read = store.ReadById(save.SaveId);
        Assert.That(read.Success, Is.True, read.Message);
        var copy = read.Value.Snapshot.Order.Learning;
        Assert.That((copy.Signed, copy.Skill[1], copy.Works[0].Day), Is.EqualTo((0,61,2)));
        MutatePayload(FileFor(save), p => ((JObject)p["Snapshot"]["Order"]).Remove("Learning"));
        var legacy = store.ReadById(save.SaveId);
        Assert.That(legacy.Success, Is.True, legacy.Message);
        var recovered = WorkshopOrder.RestoreSnapshot(legacy.Value.Snapshot.Order,rules).CaptureSnapshot();
        Assert.That(recovered.Learning.Works[0].Pattern, Is.EqualTo(CurtainPatternKind.Turtle));
        Assert.That(recovered.Learning.Works[0].Grade, Is.Null);
        Assert.That(recovered.Learning.Signed, Is.EqualTo(-1));
        Assert.That(recovered.Festival.Titles & 1, Is.EqualTo(1));
        recovered.Learning.Signed = 6;
        Assert.Throws<ArgumentException>(() => WorkshopOrder.RestoreSnapshot(recovered, rules));
    }

    [Test]
    public void FullSnapshotAndUtcMetadataRoundTripWithoutInstallingState()
    {
        var previousOrder = WorkshopOrder.Current;
        var previousCraft = BambooCraftSession.Current;
        int bag = GreenBambooBag.Count, changes = 0;
        Action onChanged = () => changes++;
        WorkshopInventory.Changed += onChanged;
        try
        {
            var saved = Manual(); var read = store.ReadById(saved.SaveId);
            Assert.That(read.Success, Is.True, read.Message);
            Same(saved, read.Value);
            Assert.That(read.Value.SavedAtUtc, Is.EqualTo(now));
            Assert.That(read.Value.ActivePlaySeconds, Is.EqualTo(context.ActivePlaySeconds));
            Assert.That(read.Value.AutoSaveElapsedSeconds, Is.EqualTo(context.AutoSaveElapsedSeconds));
            Assert.That(read.Value.PlaythroughId, Is.EqualTo(context.PlaythroughId));
            Assert.That(WorkshopOrder.Current, Is.SameAs(previousOrder));
            Assert.That(BambooCraftSession.Current, Is.SameAs(previousCraft));
            Assert.That(GreenBambooBag.Count, Is.EqualTo(bag)); Assert.That(changes, Is.Zero);
            snapshot.Craft.Removed[0] = true;
            Assert.That(store.ReadById(saved.SaveId).Value.Snapshot.Craft.Removed[0], Is.False);
        }
        finally { WorkshopInventory.Changed -= onChanged; }
    }

    [Test]
    public void DecimalsNullableGradesAndPhotoQueuesKeepAllBits()
    {
        snapshot.Order.Deliveries.Add(new WorkshopOrder.DeliverySnapshot { CurtainId = Guid.NewGuid().ToString("N"),
            QualityMultiplier = 0.1234567890123456789012345678m, MaterialMultiplier = 0.9000m,
            Weaving = WorkshopOrder.QualityGrade.SPlus, Lacquer = WorkshopOrder.QualityGrade.A,
            Grade = WorkshopOrder.QualityGrade.A, PatternGrade = null, Reward = 115 });
        snapshot.Order.Journal.Events.Add(new WorkshopJournal.EntrySnapshot { Id = "photo-event", Title = "制帘记录", Notes = "中文、换行\n完整记录", Photo = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray() });
        snapshot.Order.Journal.Unread = snapshot.Order.Journal.Unphotographed = new[] { "photo-event" };
        var saved = Manual(); var read = store.ReadById(saved.SaveId).Value;
        Same(saved, read);
        var before = saved.Snapshot.Order.Deliveries[0]; var after = read.Snapshot.Order.Deliveries[0];
        Assert.That(decimal.GetBits(after.QualityMultiplier), Is.EqualTo(decimal.GetBits(before.QualityMultiplier)));
        Assert.That(decimal.GetBits(after.MaterialMultiplier), Is.EqualTo(decimal.GetBits(before.MaterialMultiplier)));
        Assert.That(after.PatternGrade, Is.Null);
        foreach (WorkshopOrder.QualityGrade grade in Enum.GetValues(typeof(WorkshopOrder.QualityGrade)))
        {
            snapshot.Order.Deliveries[0].PatternGrade = grade;
            var next = Manual(); Assert.That(store.ReadById(next.SaveId).Value.Snapshot.Order.Deliveries[0].PatternGrade, Is.EqualTo(grade));
        }
        snapshot.Order.Deliveries[0].QualityMultiplier = decimal.MaxValue;
        var max = Manual(); Assert.That(store.ReadById(max.SaveId).Value.Snapshot.Order.Deliveries[0].QualityMultiplier, Is.EqualTo(decimal.MaxValue));
    }

    [Test]
    public void FourthAndFifthDaySpecialCurtainIdsAndDraftsSurviveFiles()
    {
        foreach (int day in new[] { 4, 5 })
        {
            var order = WorkshopOrder.RestoreSnapshot(NewSnapshot(day).Order, rules);
            if (day == 4) Assert.That(order.TryFinishThreadRepair(), Is.True);
            else
            {
                Assert.That(order.PrepareAilinLesson(), Is.True);
                order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape); order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave);
            }
            Assert.That(order.TrySelectPattern(CurtainPatternKind.TiedFlower), Is.True);
            var draft = order.PatternDraft;
            draft.TryGrip(draft.Shuttle); draft.Drag(draft.GuidePosition(0, .3f), draft.GoesUnder(0, 0)); draft.Release();
            snapshot = NewSnapshot(day); snapshot.Order = order.CaptureSnapshot();
            var saved = Manual(); var read = store.ReadById(saved.SaveId);
            Assert.That(read.Success, Is.True, read.Message); Same(saved, read.Value);
            var restored = WorkshopOrder.RestoreSnapshot(read.Value.Snapshot.Order, rules);
            Assert.That(restored.PatternDraft, Is.Not.Null);
            Assert.That(restored.PatternDraft.WorkedFraction(0), Is.EqualTo(.3f).Within(.001));
            Assert.That(read.Value.Snapshot.Order.PatternOwnerId,
                Is.EqualTo(day == 4 ? read.Value.Snapshot.Order.ThreadRepairId : read.Value.Snapshot.Order.AilinId));
        }
    }

    [Test]
    public void SevenAutomaticWritesRotateAcrossRestartAndKeepManualBytes()
    {
        var manual = Manual(); byte[] bytes = File.ReadAllBytes(FileFor(manual));
        for (int i = 1; i <= 7; i++)
        {
            store = NewStore(); var saved = Auto();
            Assert.That(saved.AutoSequence, Is.EqualTo(i)); Assert.That(saved.AutoSlot, Is.EqualTo((i - 1) % 3 + 1));
        }
        Assert.That(Directory.GetFiles(Path.Combine(root, "auto"), "*.sav").Length, Is.EqualTo(3));
        Assert.That(File.ReadAllBytes(FileFor(manual)), Is.EqualTo(bytes));
        Assert.That(store.List().Value.Count, Is.EqualTo(4));
    }

    [Test]
    public void RotationUsesSequenceEvenIfRealClockMovesBackwards()
    {
        Auto(); Auto(); Auto(); now = now.AddYears(-1);
        var saved = Auto(); Assert.That(saved.AutoSequence, Is.EqualTo(4)); Assert.That(saved.AutoSlot, Is.EqualTo(1));
    }

    [Test]
    public void ListSortsBySavedUtcAndLatestSkipsCorruptNewestFile()
    {
        var first = Manual(); now = now.AddHours(1); var second = Manual(); now = now.AddHours(1); var third = Manual();
        var list = store.List().Value;
        Assert.That(list.Select(e => e.SaveId), Is.EqualTo(new[] { third.SaveId, second.SaveId, first.SaveId }));
        File.WriteAllText(FileFor(third), "truncated{");
        list = store.List().Value;
        Assert.That(list.Single(e => e.FileName == third.SaveId + ".sav").IsValid, Is.False);
        Assert.That(store.LatestValid().Value.SaveId, Is.EqualTo(second.SaveId));
    }

    [Test]
    public void SeparatePlaythroughsRetainTheirOwnIdsInSharedAutomaticSlots()
    {
        string runA = context.PlaythroughId;
        var manualA = Manual(); var autoA = Auto();
        context.PlaythroughId = SaveContext.NewPlaythroughId(); var manualB = Manual(); var autoB = Auto();
        Assert.That(store.ReadById(manualA.SaveId).Value.PlaythroughId, Is.EqualTo(runA));
        Assert.That(store.ReadById(autoA.SaveId).Value.PlaythroughId, Is.EqualTo(runA));
        Assert.That(store.ReadById(manualB.SaveId).Value.PlaythroughId, Is.EqualTo(context.PlaythroughId));
        Assert.That(store.ReadById(autoB.SaveId).Value.PlaythroughId, Is.EqualTo(context.PlaythroughId));
        Assert.That(manualA.SaveId, Is.Not.EqualTo(manualB.SaveId));
    }

    [TestCase("partial")]
    [TestCase("replace")]
    [TestCase("denied")]
    public void FailedOverwriteKeepsOldPrimaryAndDoesNotAdvanceRotation(string fault)
    {
        var old = Auto(); Auto(); Auto();
        byte[] bytes = File.ReadAllBytes(FileFor(old));
        var disk = new FaultDisk { Fault = fault }; store = NewStore(disk);
        var failure = store.SaveAutomatic(snapshot, context);
        Assert.That(failure.Success, Is.False);
        Assert.That(failure.Error, Is.EqualTo(fault == "denied" ? SaveError.AccessDenied : SaveError.StorageFull));
        Assert.That(File.ReadAllBytes(FileFor(old)), Is.EqualTo(bytes));
        Assert.That(NewStore().ReadById(old.SaveId).Success, Is.True);
        Assert.That(Directory.GetFiles(Path.Combine(root, "auto"), "*.tmp").Length, Is.Zero);
        disk.Fault = null;
        Assert.That(Auto().AutoSequence, Is.EqualTo(4));
    }

    [Test]
    public void DamagedTemporaryBytesNeverReplaceOldSave()
    {
        var old = Auto(); Auto(); Auto();
        byte[] bytes = File.ReadAllBytes(FileFor(old));
        store = NewStore(new FaultDisk { Fault = "corrupt-temp" });
        var failed = store.SaveAutomatic(snapshot, context);
        Assert.That(failed.Success, Is.False); Assert.That(File.ReadAllBytes(FileFor(old)), Is.EqualTo(bytes));
    }

    [Test]
    public void CorruptPrimaryReadsBackupAndRepairPreservesThatValidBackup()
    {
        var old = Auto(); Auto(); Auto(); var fourth = Auto();
        string primary = FileFor(fourth); byte[] backup = File.ReadAllBytes(primary + ".bak");
        File.WriteAllText(primary, "broken");
        var read = store.ReadFile(SaveKind.Automatic, "auto-1.sav");
        Assert.That(read.Success, Is.True, read.Message); Assert.That(read.UsedBackup, Is.True);
        Assert.That(read.Value.SaveId, Is.EqualTo(old.SaveId)); Assert.That(read.PrimaryError, Is.EqualTo(SaveError.InvalidJson));
        Assert.That(store.List().Value.Single(e => e.AutoSlot == 1).UsedBackup, Is.True);
        var repaired = Auto(); Assert.That(repaired.AutoSlot, Is.EqualTo(1));
        Assert.That(File.ReadAllBytes(primary + ".bak"), Is.EqualTo(backup));
        Assert.That(File.ReadAllText(primary), Is.Not.EqualTo("broken"));
    }

    [Test]
    public void MissingPrimaryCanReadBackupWithoutRewritingFiles()
    {
        Auto(); Auto(); Auto(); var latest = Auto(); string primary = FileFor(latest);
        File.Delete(primary);
        var read = store.ReadFile(SaveKind.Automatic, "auto-1.sav");
        Assert.That(read.Success, Is.True); Assert.That(read.UsedBackup, Is.True);
        Assert.That(File.Exists(primary), Is.False); Assert.That(store.List().Value.Count, Is.EqualTo(3));
    }

    [TestCase(0, SaveError.OlderVersion)]
    [TestCase(2, SaveError.FutureVersion)]
    public void UnsupportedFileVersionsAreExplicitAndNeverLoaded(int version, SaveError expected)
    {
        var save = Manual(); MutateEnvelope(FileFor(save), e => e["FormatVersion"] = version);
        Assert.That(store.ReadById(save.SaveId).Error, Is.EqualTo(expected));
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(expected));
        Assert.That(store.List().Value.Single().Error, Is.EqualTo(expected));
    }

    [Test]
    public void FuturePrimaryDoesNotSilentlyFallBackAndAllProtectedSlotsStopRotation()
    {
        Auto(); Auto(); Auto(); var fourth = Auto();
        for (int i = 1; i <= 3; i++) MutateEnvelope(Path.Combine(root, "auto", "auto-" + i + ".sav"), e => e["FormatVersion"] = 9);
        Assert.That(store.ReadFile(SaveKind.Automatic, "auto-1.sav").Error, Is.EqualTo(SaveError.FutureVersion));
        byte[] before = File.ReadAllBytes(FileFor(fourth));
        Assert.That(store.SaveAutomatic(snapshot, context).Error, Is.EqualTo(SaveError.NoWritableAutoSlot));
        Assert.That(File.ReadAllBytes(FileFor(fourth)), Is.EqualTo(before));
    }

    [Test]
    public void ProtectedBackupIsNotOverwrittenAndCorruptSlotWithoutBackupCanBeReused()
    {
        var first = Auto(); Auto(); Auto(); var fourth = Auto();
        MutateEnvelope(FileFor(fourth) + ".bak", e => e["FormatVersion"] = 9);
        // Next slot 2 is corrupt, but holds no valid backup. It may safely receive a fresh generation.
        File.WriteAllText(Path.Combine(root, "auto", "auto-2.sav"), "broken");
        var next = Auto(); Assert.That(next.AutoSlot, Is.EqualTo(2));
        byte[] protectedBytes = File.ReadAllBytes(FileFor(first) + ".bak");
        Auto(); var skipped = Auto(); Assert.That(skipped.AutoSlot, Is.EqualTo(2));
        Assert.That(File.ReadAllBytes(FileFor(first) + ".bak"), Is.EqualTo(protectedBytes));
    }

    [Test]
    public void ChecksumDetectsPayloadChangesAndSnapshotChecksDetectRehashedInvalidState()
    {
        var save = Manual();
        MutateEnvelope(FileFor(save), e => e["Payload"] = e["Payload"].Value<string>() + " ");
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.ChecksumMismatch));
        save = Manual(); MutatePayload(FileFor(save), p => p["Snapshot"]["Craft"]["Removed"] = new JArray(true));
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidSnapshot));
    }

    [Test]
    public void MissingFieldsUnknownFieldsAndFutureSnapshotVersionAreRejected()
    {
        var save = Manual(); MutatePayload(FileFor(save), p => ((JObject)p["Snapshot"]).Remove("GreenBamboo"));
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidJson));
        save = Manual(); MutatePayload(FileFor(save), p => p["UnexpectedField"] = "not allowed");
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidJson));
        save = Manual(); MutatePayload(FileFor(save), p => p["Snapshot"]["Version"] = 99);
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.UnsupportedSnapshotVersion));
    }

    [Test]
    public void DuplicateJsonKeysAndTrailingDocumentsAreRejected()
    {
        var save = Manual(); string path = FileFor(save), original = File.ReadAllText(path);
        File.WriteAllText(path, original.Insert(1, "\"FormatVersion\":1,"));
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidJson));
        File.WriteAllText(path, original + "{}");
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidJson));
    }

    [Test]
    public void InvalidMetadataEnumsNonFiniteValuesAndDecimalsAreRejected()
    {
        var save = Manual(); MutatePayload(FileFor(save), p => p["GameDay"] = 99);
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidMetadata));
        save = Manual(); MutatePayload(FileFor(save), p => p["Snapshot"]["Craft"]["Stage"] = 999);
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidSnapshot));
        context.AutoSaveElapsedSeconds = double.NaN;
        Assert.That(store.SaveManual(snapshot, context).Error, Is.EqualTo(SaveError.InvalidMetadata));
        context.AutoSaveElapsedSeconds = 0; snapshot.Craft.GateHeight = float.PositiveInfinity;
        Assert.That(store.SaveManual(snapshot, context).Error, Is.EqualTo(SaveError.InvalidSnapshot));
        snapshot = NewSnapshot(); snapshot.Order.Deliveries.Add(new WorkshopOrder.DeliverySnapshot { CurtainId = Guid.NewGuid().ToString("N"), Reward = 1, QualityMultiplier = 1, MaterialMultiplier = 1 });
        save = Manual(); MutatePayload(FileFor(save), p => p["Snapshot"]["Order"]["Deliveries"][0]["QualityMultiplier"] = "1,2");
        Assert.That(store.ReadFile(SaveKind.Manual, save.SaveId + ".sav").Error, Is.EqualTo(SaveError.InvalidJson));
    }

    [Test]
    public void DeleteByIdRemovesOnlySelectedRecordAndItsBackup()
    {
        var first = Manual(); var second = Manual(); var auto = Auto();
        byte[] secondBytes = File.ReadAllBytes(FileFor(second));
        File.Copy(FileFor(first), FileFor(first) + ".bak");
        Assert.That(store.Delete(first.SaveId).Success, Is.True);
        Assert.That(File.Exists(FileFor(first)), Is.False); Assert.That(File.Exists(FileFor(first) + ".bak"), Is.False);
        Assert.That(File.ReadAllBytes(FileFor(second)), Is.EqualTo(secondBytes)); Assert.That(store.ReadById(auto.SaveId).Success, Is.True);
        Assert.That(store.Delete(first.SaveId).Error, Is.EqualTo(SaveError.NotFound));
    }

    [Test]
    public void StaleAutomaticIdCannotDeleteNewerGeneration()
    {
        var old = Auto(); Auto(); Auto(); var replacement = Auto();
        Assert.That(store.Delete(old.SaveId).Error, Is.EqualTo(SaveError.NotFound));
        Assert.That(store.ReadById(replacement.SaveId).Success, Is.True);
    }

    [Test]
    public void CorruptEntryDeletionUsesContentBoundId()
    {
        var first = Manual(); var second = Manual(); File.WriteAllText(FileFor(first), "broken");
        var entry = store.List().Value.Single(e => !e.IsValid);
        File.WriteAllText(FileFor(first), "changed again");
        Assert.That(store.Delete(entry.EntryId).Error, Is.EqualTo(SaveError.NotFound));
        entry = store.List().Value.Single(e => !e.IsValid);
        Assert.That(store.Delete(entry.EntryId).Success, Is.True);
        Assert.That(store.ReadById(second.SaveId).Success, Is.True);
    }

    [Test]
    public void PathsRenamedRecordsAndAbandonedTempFilesCannotEscapeManagedStorage()
    {
        var save = Manual(); string outside = Path.Combine(root, "keep.txt"); File.WriteAllText(outside, "keep");
        Assert.That(store.ReadFile(SaveKind.Manual, "../keep.txt").Error, Is.EqualTo(SaveError.InvalidArgument));
        Assert.That(store.Delete("../keep.txt").Success, Is.False); Assert.That(File.ReadAllText(outside), Is.EqualTo("keep"));
        string renamed = Guid.NewGuid().ToString("N") + ".sav";
        File.Copy(FileFor(save), Path.Combine(root, "manual", renamed));
        Assert.That(store.ReadFile(SaveKind.Manual, renamed).Error, Is.EqualTo(SaveError.InvalidMetadata));
        File.Copy(FileFor(save), FileFor(save) + ".abandoned.tmp");
        File.WriteAllText(Path.Combine(root, "manual", "unknown.sav"), "ignore");
        Assert.That(store.List().Value.Count, Is.EqualTo(2));
    }

    [Test]
    public void ReadPermissionFailureIsListedWithoutHidingOtherSaves()
    {
        var first = Manual(); var second = Manual();
        store = NewStore(new FaultDisk { DeniedRead = FileFor(first) });
        var list = store.List(); Assert.That(list.Success, Is.True, list.Message);
        Assert.That(list.Value.Single(e => e.FileName == first.SaveId + ".sav").Error, Is.EqualTo(SaveError.AccessDenied));
        Assert.That(store.ReadById(second.SaveId).Success, Is.True);
    }

    [Test]
    public void SharedMutationLockReturnsBusyWithoutTouchingSaves()
    {
        var save = Manual(); byte[] bytes = File.ReadAllBytes(FileFor(save));
        using (new FileStream(Path.Combine(root, ".store.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            Assert.That(store.SaveManual(snapshot, context).Error, Is.EqualTo(SaveError.Busy));
        Assert.That(File.ReadAllBytes(FileFor(save)), Is.EqualTo(bytes));
    }

    [Test]
    public void EmptyFolderNeedsNoCreationAndDefaultPathUsesPersistentDataPath()
    {
        Assert.That(store.List().Value, Is.Empty); Assert.That(store.LatestValid().Error, Is.EqualTo(SaveError.NoValidSave));
        Assert.That(Directory.Exists(root), Is.False);
        Assert.That(SaveFileStore.DefaultRootDirectory, Is.EqualTo(Path.Combine(Application.persistentDataPath, "Saves")));
        TestContext.WriteLine("Default save root (not written by tests): " + SaveFileStore.DefaultRootDirectory);
    }

    [Test]
    public void PartialCraftTrimAndInspectionSamplesRoundTrip()
    {
        snapshot = NewSnapshot(3);
        var curtain = new WorkshopOrder.CurtainSnapshot { Id = Guid.NewGuid().ToString("N"), State = 3,
            Weaving = WorkshopOrder.QualityGrade.B, Lacquer = WorkshopOrder.QualityGrade.A };
        snapshot.Order.Curtains.Add(curtain); snapshot.Order.StockIds = new[] { curtain.Id };
        var order = WorkshopOrder.RestoreSnapshot(snapshot.Order, rules);
        var trim = order.OpenTrimDraft(CurtainEdgeStyle.DarkBrown);
        Assert.That(trim, Is.Not.Null); trim.TryGrip(trim.Front); trim.Drag(VermilionTrimDraft.GuidePoint(1)); trim.Release();
        order.AdvanceTime(6 * 60); Assert.That(order.TryBuyOfficialTip(), Is.True);
        Assert.That(order.OpenOfficialInspection(), Is.Null, "开工前不能提前验纸");
        order.AdvanceTime((WorkshopOrder.OfficialOpeningHour - order.Hour) * 60 - order.Minute);
        var papers = order.OpenOfficialInspection(); Assert.That(papers, Is.Not.Null);
        order.TryClassifyOfficialPaper(papers.Current.Defect);
        snapshot.Order = order.CaptureSnapshot();
        var craft = new BambooCraftProgress(() => .75f, () => true);
        craft.Place(); craft.BeginStroke(new Vector2(0, .5f)); craft.Drag(new Vector2(1, .5f), 1); craft.EndStroke();
        craft.StartNextStrip(); craft.BeginStroke(new Vector2(0, .2f)); craft.Drag(new Vector2(.45f, .5f), .01f); craft.EndStroke();
        Assert.That(craft.Coverage, Is.GreaterThan(0));
        snapshot.Craft = craft.CaptureSnapshot();
        snapshot.Inventory.HasTrackedCraft = snapshot.Inventory.TracksSessionCraft = true;
        var saved = Manual(); var read = store.ReadById(saved.SaveId);
        Assert.That(read.Success, Is.True, read.Message); Same(saved, read.Value);
        Assert.That(read.Value.Snapshot.Order.Inspection.Inspected, Is.EqualTo(1));
        Assert.That(read.Value.Snapshot.Order.Curtains[0].TrimDrafts[0].LaidSteps, Is.EqualTo(1));
    }

    [Test]
    public void CultureAndExternalJsonDefaultsCannotChangeFileFormat()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        Func<JsonSerializerSettings> original = JsonConvert.DefaultSettings;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            JsonConvert.DefaultSettings = () => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.All,
                PreserveReferencesHandling = PreserveReferencesHandling.All, NullValueHandling = NullValueHandling.Ignore };
            var saved = Manual(); var read = store.ReadById(saved.SaveId);
            Assert.That(read.Success, Is.True, read.Message); Same(saved, read.Value);
            Assert.That(File.ReadAllText(FileFor(saved)), Does.Not.Contain("$type"));
        }
        finally { CultureInfo.CurrentCulture = culture; JsonConvert.DefaultSettings = original; }
    }

    [Test]
    public void OversizedFileRemainsVisibleAsInvalidAndCanBeDeletedByItsEntryId()
    {
        var save = Manual();
        using (var file = new FileStream(FileFor(save), FileMode.Open, FileAccess.Write)) file.SetLength(SaveFileCodec.MaxFileBytes + 1L);
        var list = store.List(); Assert.That(list.Success, Is.True, list.Message);
        var entry = list.Value.Single(); Assert.That(entry.Error, Is.EqualTo(SaveError.FileTooLarge));
        Assert.That(store.Delete(entry.EntryId).Success, Is.True);
        Assert.That(File.Exists(FileFor(save)), Is.False);
    }

    [Test]
    public void DuplicateIdsCannotSelectOrDeleteAnUnintendedFile()
    {
        var manual = Manual(); var auto = Auto();
        MutatePayload(FileFor(auto), p => p["SaveId"] = manual.SaveId);
        var list = store.List().Value;
        Assert.That(list.Count, Is.EqualTo(2)); Assert.That(list.All(e => !e.IsValid && e.Error == SaveError.InvalidMetadata), Is.True);
        Assert.That(store.ReadById(manual.SaveId).Error, Is.EqualTo(SaveError.InvalidMetadata));
        Assert.That(store.Delete(manual.SaveId).Error, Is.EqualTo(SaveError.NotFound));
        Assert.That(store.Delete(list.Single(e => e.Kind == SaveKind.Automatic).EntryId).Success, Is.True);
        Assert.That(store.ReadById(manual.SaveId).Success, Is.True);
    }

    sealed class FaultDisk : SaveFileAccess
    {
        internal string Fault, DeniedRead;
        public override void WriteNewDurably(string path, byte[] data)
        {
            if (Fault == "denied") throw new UnauthorizedAccessException("test access denial");
            if (Fault == "partial") { File.WriteAllBytes(path, new byte[] { 1, 2, 3 }); throw new IOException("test disk full", unchecked((int)0x80070070)); }
            base.WriteNewDurably(path, Fault == "corrupt-temp" ? new byte[] { 1, 2, 3 } : data);
        }
        public override void Replace(string source, string target, string backup)
        {
            if (Fault == "replace") throw new IOException("test replace failure", unchecked((int)0x80070070));
            base.Replace(source, target, backup);
        }
        public override byte[] ReadBounded(string path, int limit)
        {
            if (path == DeniedRead) throw new UnauthorizedAccessException("test read denial");
            return base.ReadBounded(path, limit);
        }
    }

    static JObject Parse(string value)
    {
        using var text = new StringReader(value);
        using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(reader);
    }

    static void MutateEnvelope(string path, Action<JObject> change)
    {
        JObject json = Parse(File.ReadAllText(path)); change(json); File.WriteAllText(path, json.ToString(Formatting.None), new UTF8Encoding(false));
    }

    static void MutatePayload(string path, Action<JObject> change)
    {
        MutateEnvelope(path, envelope =>
        {
            JObject payload = Parse(envelope["Payload"].Value<string>()); change(payload);
            string value = payload.ToString(Formatting.None); envelope["Payload"] = value;
            using var hash = SHA256.Create();
            envelope["Sha256"] = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        });
    }

    static void Same(object a, object b)
    {
        Assert.That(b == null, Is.EqualTo(a == null)); if (a == null) return;
        Type type = a.GetType(); Assert.That(b.GetType(), Is.EqualTo(type));
        if (type.IsValueType || a is string) { Assert.That(b, Is.EqualTo(a)); return; }
        if (a is IEnumerable sequence)
        {
            object[] aa = sequence.Cast<object>().ToArray(), bb = ((IEnumerable)b).Cast<object>().ToArray();
            Assert.That(bb.Length, Is.EqualTo(aa.Length)); for (int i = 0; i < aa.Length; i++) Same(aa[i], bb[i]); return;
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) Same(field.GetValue(a), field.GetValue(b));
    }
}
