using System;
using System.Linq;
using System.Reflection;
using GamePersistence;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

// Detached saves and hidden UI roots only. These tests never open a scene or use a player's files.
public sealed class NightRewardsTests
{
    const BindingFlags Local = BindingFlags.Instance | BindingFlags.NonPublic;
    WorkshopOrderSettings rules;
    WorkshopOrder original;
    GameObject root;
    static void Install(WorkshopOrder order) => typeof(WorkshopOrder).GetProperty("Current").SetValue(null, order);
    static object Invoke(object owner, string name, params object[] arguments)
        => owner.GetType().GetMethod(name, Local).Invoke(owner, arguments);
    static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Local).GetValue(owner);
    static object Choice(object owner, string type, string name) =>
        Enum.Parse(owner.GetType().GetNestedType(type, BindingFlags.NonPublic), name);

    [SetUp]
    public void Begin()
    {
        original = WorkshopOrder.Current;
        rules = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        rules.hideFlags = HideFlags.HideAndDontSave;
    }

    [TearDown]
    public void End()
    {
        if (root != null) Object.DestroyImmediate(root);
        Install(original);
        Object.DestroyImmediate(rules);
    }

    GameObject CanvasRoot()
    {
        root = new GameObject("称号与背包排版", typeof(RectTransform), typeof(Canvas));
        root.hideFlags = HideFlags.HideAndDontSave;
        ((RectTransform)root.transform).sizeDelta = new Vector2(1600, 900);
        return root;
    }

    WorkshopOrder EarnTwoSeals()
    {
        var order = new WorkshopOrder(rules);
        Invoke(order, "GrantTitle", Choice(order, "Honor", "NoMiss"));
        Invoke(order, "SignWith", 0);
        Invoke(order, "GrantTitle", Choice(order, "Honor", "Centered"));
        Invoke(order, "GrantTitle", Choice(order, "Honor", "NoMiss"));
        return order;
    }

    GameStateSnapshot State(WorkshopOrder.Snapshot order) => new()
    {
        Order = order, Craft = new BambooCraftProgress().CaptureSnapshot(),
        Inventory = new WorkshopInventory.Snapshot(),
        Tutorial = new TutorialProgress.Snapshot(),
        Location = new PlayerController.LocationSnapshot
        {
            ScenePath = SceneTransitionState.WorldScenePath, SafeSpawnId = SceneTransitionState.SpawnHomeExterior,
            Position = new Vector3(-78, 0, 36), Rotation = Quaternion.identity
        }
    };

    WorkshopOrder RoundTrip(WorkshopOrder.Snapshot data)
    {
        var record = new SaveRecord
        {
            SaveId = Guid.NewGuid().ToString("N"), PlaythroughId = SaveContext.NewPlaythroughId(),
            SavedAtUtc = DateTimeOffset.UtcNow, GameDay = data.Days, GameMinute = data.minuteOfDay,
            Snapshot = State(data), Kind = SaveKind.Manual
        };
        var read = SaveFileCodec.Decode(SaveFileCodec.Encode(record, rules), rules);
        return WorkshopOrder.RestoreSnapshot(read.Snapshot.Order, rules);
    }

    [Test]
    public void SealReadsSurviveCodecWithoutChangingSignatureOrClearingOtherSeals()
    {
        var order = EarnTwoSeals();
        Invoke(order, "ReadPage", Choice(order, "BookMark", "Honors"));
        var before = order.CaptureSnapshot();
        CollectionAssert.AreEqual(new[] { 0, 13 }, before.Learning.Notices.Honors);
        Assert.AreEqual(13, Invoke(order, "LatestUnreadHonor", -1, 0, int.MaxValue));
        Invoke(order, "ReadHonor", 13);
        var loaded = RoundTrip(order.CaptureSnapshot());
        CollectionAssert.AreEqual(new[] { 0 }, loaded.CaptureSnapshot().Learning.Notices.Honors);
        Assert.AreEqual(0, loaded.CaptureSnapshot().Learning.Signed);
        Assert.AreEqual(4, loaded.CaptureSnapshot().Learning.Unread & 4);
        Invoke(loaded, "ReadHonor", 0);
        Assert.AreEqual(0, loaded.CaptureSnapshot().Learning.Unread & 4);
        Assert.AreEqual(2, before.Learning.Notices.Honors.Count, "Snapshot must be detached from reads");
    }

    [Test]
    public void LegacySingleDotRecoversEarnedSealsOnlyWhenItWasSet()
    {
        var before = EarnTwoSeals().CaptureSnapshot();
        before.Learning.Notices = null;
        var restored = WorkshopOrder.RestoreSnapshot(before, rules);
        CollectionAssert.AreEqual(new[] { 0, 13 }, restored.CaptureSnapshot().Learning.Notices.Honors);
        before.Learning.Unread = 0;
        restored = WorkshopOrder.RestoreSnapshot(before, rules);
        Assert.IsEmpty(restored.CaptureSnapshot().Learning.Notices.Honors);
        Assert.AreEqual(0, restored.CaptureSnapshot().Learning.Signed);
    }

    [Test]
    public void SkillGlintSurvivesSaveAndReadingItKeepsDailySummaryAndSeal()
    {
        var order = EarnTwoSeals();
        Invoke(order, "Learn", Choice(order, "Craft", "Weave"), 41);
        var loaded = RoundTrip(order.CaptureSnapshot());
        int mask = 1 << 1;
        Assert.AreEqual(mask, loaded.CaptureSnapshot().Learning.Notices.Skills);
        Invoke(loaded, "ReadPage", Choice(loaded, "BookMark", "Skills"));
        var after = loaded.CaptureSnapshot().Learning;
        Assert.AreEqual(0, after.Notices.Skills);
        Assert.AreEqual(mask, after.Today);
        Assert.AreEqual(4, after.Unread & 4);
        Invoke(loaded, "Learn", Choice(loaded, "Craft", "Weave"), 1);
        Assert.AreEqual(0, loaded.CaptureSnapshot().Learning.Notices.Skills, "No repeat below next level");
    }

    [Test]
    public void RejectsUnearnedDuplicateAndMissingItemReferences()
    {
        var broken = EarnTwoSeals().CaptureSnapshot();
        broken.Learning.Notices.Honors.Add(1);
        Assert.Throws<ArgumentException>(() => WorkshopOrder.RestoreSnapshot(broken, rules));
        broken.Learning.Notices.Honors[2] = 0;
        Assert.Throws<ArgumentException>(() => WorkshopOrder.RestoreSnapshot(broken, rules));
        broken.Learning.Notices.Honors.RemoveAt(2);
        broken.Learning.Notices.Stock.Add("missing");
        Assert.Throws<ArgumentException>(() => WorkshopOrder.RestoreSnapshot(broken, rules));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ANewSealShowsContactThenReadsOnlyAfterItSettles(bool quiet)
    {
        // Use an isolated clock. Keep the player's real motion setting and volume unchanged.
        var pref = typeof(HandbookInk).GetField("reduceMotion", BindingFlags.NonPublic | BindingFlags.Static);
        object originalMotion = pref.GetValue(null);
        try
        {
            pref.SetValue(null, quiet ? 1 : 0);
            var order = EarnTwoSeals();
            Install(order);
            var view = CanvasRoot().AddComponent<WorkshopJournalView>();
            view.Build(new WorkshopJournal());
            Invoke(view, "BuildPage");
            Field<GameObject>(view, "page").SetActive(true);
            var audio = Field<AudioSource>(view, "sealSound");
            Assert.IsNotNull(audio.clip, "落印音效没有载入");
            Assert.Greater(audio.volume, 0);
            audio.clip = null; // The test doesn't play audio into the editor.
            Invoke(view, "Browse", Choice(view, "Section", "Honors"));
            var seal = Field<HandbookInk[]>(view, "seals")[4];
            var badge = Field<GameObject[]>(view, "newSeals")[4];
            Assert.AreEqual(13, Field<int>(view, "selectedHonor"));
            Assert.IsTrue(badge.activeInHierarchy);
            Assert.AreEqual(!quiet, seal.rectTransform.localScale.y > 1);
            Snapshot("lift");
            Invoke(view, "AdvanceHonor", HandbookInk.Contact);
            Assert.AreEqual(!quiet, seal.rectTransform.localScale.y < 1);
            Assert.AreEqual(quiet ? 0f : 1f, Field<float>(seal, "shine"), .001f);
            Snapshot("press");
            Invoke(view, "AdvanceHonor", .12f);
            Assert.AreEqual(!quiet, seal.rectTransform.localScale.y > 1);
            Snapshot("spring");
            Invoke(view, "AdvanceHonor", .30f);
            Assert.AreEqual(Vector3.one, seal.rectTransform.localScale);
            Assert.AreEqual(0f, Field<float>(seal, "shine"));
            Assert.IsTrue(badge.activeInHierarchy, "落印后仍保留短阅读期");
            Snapshot("settled");
            Invoke(view, "AdvanceHonor", .20f);
            Assert.IsFalse(badge.activeSelf);
            CollectionAssert.AreEqual(new[] { 0 }, order.CaptureSnapshot().Learning.Notices.Honors);
            Snapshot("read");

            void Snapshot(string mark)
            {
                if (quiet || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
                var canvas = root.GetComponent<Canvas>();
                var sample = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                try
                {
                    WorkshopOrderSceneTests.CaptureCanvas(canvas, sample, (1600f/1920f) / Mathf.Max(.01f, canvas.scaleFactor));
                    var dir = System.IO.Directory.CreateDirectory(System.IO.Path.Combine("Logs", "BambooHarvest"));
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir.FullName, "seal-" + mark + ".png"), sample.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(sample); }
            }
        }
        finally { pref.SetValue(null, originalMotion); }
    }

    [Test]
    public void StampDwellIgnoresPassingGlanceAndDoesNotReplayAfterReading()
    {
        var order = EarnTwoSeals();
        Install(order);
        var view = CanvasRoot().AddComponent(typeof(WorkshopOrder).Assembly.GetType("WorkshopJournalView"));
        Invoke(view, "Build", new WorkshopJournal());
        Invoke(view, "BuildPage");
        Field<GameObject>(view, "page").SetActive(true);
        Field<AudioSource>(view, "sealSound").clip = null;
        var honors = Choice(view, "Section", "Honors");
        Invoke(view, "Browse", honors);
        Assert.AreEqual(13, Field<int>(view, "selectedHonor"));
        Invoke(view, "AdvanceHonor", .25f);
        Invoke(view, "JumpToNextSeal");
        CollectionAssert.AreEqual(new[] { 0, 13 }, order.CaptureSnapshot().Learning.Notices.Honors);
        Invoke(view, "AdvanceHonor", .65f);
        Assert.AreEqual(2, order.CaptureSnapshot().Learning.Notices.Honors.Count);
        Invoke(view, "AdvanceHonor", .20f);
        CollectionAssert.AreEqual(new[] { 13 }, order.CaptureSnapshot().Learning.Notices.Honors);
        Invoke(view, "JumpToNextSeal");
        Invoke(view, "AdvanceHonor", .85f);
        Assert.AreEqual(13, Field<int>(view, "selectedHonor"), "Keep the displayed seal selectable");
        Invoke(view, "Browse", honors);
        Assert.AreEqual(0, Field<int>(view, "selectedHonor"));
        Assert.AreEqual(-1, Field<int>(view, "pendingHonor"));
    }

    [Test]
    public void BagOpensOnModifiedSheetAndOnlyReadsVisiblePage()
    {
        var data = new WorkshopOrder(rules).CaptureSnapshot();
        data.StockIds = Enumerable.Range(0, 10).Select(i => "piece" + i).ToArray();
        foreach (var id in data.StockIds)
            data.Curtains.Add(new WorkshopOrder.CurtainSnapshot { Id = id, State = 3,
                Weaving = WorkshopOrder.QualityGrade.B, Lacquer = WorkshopOrder.QualityGrade.A });
        data.BagUnread = true;
        data.Learning.Notices.Stock.AddRange(new[] { "piece9", "piece0" });
        var order = RoundTrip(data);
        Install(order);
        var view = CanvasRoot().AddComponent<InventoryPaperView>();
        view.Build();
        Invoke(view, "AdvanceNotices", 1f);
        Assert.AreEqual(2, order.CaptureSnapshot().Learning.Notices.Stock.Count, "Shop preview cannot consume");
        view.OpenFirstPage();
        Assert.AreEqual(1, view.ProductPage);
        Assert.That(Field<TMP_Text>(view, "headline").text, Does.Contain("综合").And.Contain("B"));
        Assert.That(Field<TMP_Text>(view, "details").text, Does.Contain("B").And.Contain("A"));
        Invoke(view, "AdvanceNotices", .7f);
        CollectionAssert.AreEqual(new[] { "piece9" }, order.CaptureSnapshot().Learning.Notices.Stock);
        Assert.IsTrue(order.BagUnread);
        view.Turn(1);
        Assert.AreEqual(0, view.ProductPage);
        Invoke(view, "AdvanceNotices", .7f);
        Assert.IsFalse(order.BagUnread);
    }

    [Test]
    public void CheckpointsKeepTheFiveDaysDistinctAndIgnoreAlreadyDeliveredStock()
    {
        var state = State(new WorkshopOrder(rules).CaptureSnapshot());
        var card = new SaveListEntry();
        string Next()
        {
            Invoke(card, "Describe", state);
            return card.Checkpoint;
        }
        state.Order.CurrentPhase = WorkshopOrder.Phase.Production;
        var piece = new WorkshopOrder.CurtainSnapshot { Id = "one", State = 0 };
        state.Order.Curtains.Add(piece);
        Assert.AreEqual("竹林采青竹", Next());
        state.Order.StockIds = new[] { piece.Id };
        Assert.AreEqual("刷大漆", Next());
        piece.State = 1;
        Assert.AreEqual("上架阴干", Next());
        piece.State = 2;
        Assert.AreEqual("等帘阴干", Next());
        piece.State = 4;
        Assert.AreEqual("晾晒架收帘", Next());
        piece.State = 3;
        state.Order.Days = 2;
        Assert.AreEqual("纹样台织纹", Next());
        state.Order.Days = 3;
        Assert.AreEqual("漆台旁包边", Next());
        state.Order.Days = 4;
        state.Order.Festival.ZhouOrder = true;
        state.Order.Festival.TrialId = piece.Id;
        Assert.AreEqual("找老周试捞", Next());
        state.Order.TrialResolved = true;
        Assert.AreEqual("找老周补断线", Next());
        state.Order.ThreadRepaired = true;
        Assert.AreEqual("找老周压翘边", Next());
        state.Order.Days = 5;
        state.Order.Festival.AilinOrder = true;
        Assert.AreEqual("给艾琳挑样帘", Next());
        state.Order.LessonPrepared = true;
        state.Order.CurrentLesson = WorkshopOrder.LessonBeat.Weave;
        Assert.AreEqual("教艾琳编帘", Next());
        state.Order.LessonAdviceGiven = true;
        state.Order.CurrentLesson = WorkshopOrder.LessonBeat.Advice;
        string[] paper = { "提醒艾琳放平", "帮艾琳揭纸", "给纸盖村印", "选纸的去处" };
        for (int i = 0; i < paper.Length; i++)
        {
            state.Order.Festival.PaperStep = i;
            Assert.AreEqual(paper[i], Next());
        }
    }

    [Test]
    public void SaveCardUsesTheSavedPlaceAndClockWithoutInstallingAnOrder()
    {
        var state = State(new WorkshopOrder(rules).CaptureSnapshot());
        var entry = new SaveListEntry { IsValid = true, GameDay = 1, GameMinute = 6 * 60 + 9 };
        Invoke(entry, "Describe", state);
        Assert.That(entry.GameTime, Does.Contain("06:09"));
        Assert.AreEqual("村里", entry.Place);
        state.Location.ScenePath = SceneTransitionState.WorkshopScenePath;
        state.Order.CurrentPhase = WorkshopOrder.Phase.Production;
        state.Inventory.HasTrackedCraft = state.Inventory.TracksSessionCraft = true;
        state.Craft.Stage = BambooCraftProgress.Step.Drawing;
        Invoke(entry, "Describe", state);
        Assert.AreEqual("工坊", entry.Place);
        Assert.AreEqual("抽丝", entry.Checkpoint);
        Assert.AreSame(original, WorkshopOrder.Current);
    }
}
