using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Order = WorkshopOrder;

// The ledger reuses the computer's shop page. These checks stay in a detached
// order on a hidden Canvas and do not inspect or change a player's save slots.
public sealed class NightMarketGuideTests
{
    Order original;
    WorkshopOrderSettings rules;
    GameObject root;
    Random.State random;

    [SetUp]
    public void SetUp()
    {
        random = Random.state;
        original = Order.Current;
        rules = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        rules.hideFlags = HideFlags.HideAndDontSave;
    }

    static void Install(Order value) => typeof(Order).GetProperty("Current").SetValue(null, value);

    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
        Install(original);
        Object.DestroyImmediate(rules);
        Random.state = random;
    }

    Order Commission(int day, bool legacy = false)
    {
        var order = new Order(rules);
        order.CompleteOpening();
        order.CloseIntroduction(Order.Phase.Village);
        while (true)
        {
            if (legacy) order.CloseIntroduction(Order.Phase.Home);
            else order.AcceptCourtyardOrder();
            order.ReadOrder();
            order.CloseComputer();
            if (order.Days == day) return order;
            Assert.IsTrue(order.CloseDay() && order.TryStartNextDay());
        }
    }

    OnlineShopPaperView Open(Order order)
    {
        Install(order);
        root = new GameObject("村里铺子测试", typeof(RectTransform), typeof(Canvas));
        root.hideFlags = HideFlags.HideAndDontSave;
        ((RectTransform)root.transform).sizeDelta = new Vector2(3840, 2160);
        var page = root.AddComponent<OnlineShopPaperView>();
        page.Build();
        return page;
    }

    string[] Visible(string label) => root.GetComponentsInChildren<TMP_Text>()
        .Where(t => t.name == label).Select(t => t.text).ToArray();

    string Destination(int slot)
    {
        var bag = root.GetComponentInChildren<InventoryPaperView>();
        typeof(InventoryPaperView).GetMethod("Focus",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(bag, new object[] { 1, slot });
        return Visible("帘子去处").Single();
    }

    [Test]
    public void BagPointsAtTheNextPieceRatherThanQuotingEveryMatchingCurtain()
    {
        var save = Commission(1).CaptureSnapshot();
        save.CurrentPhase = Order.Phase.ReadyToSubmit;
        save.StockIds = new[] { "first", "second", "wet", "woven" };
        foreach (var id in save.StockIds)
            save.Curtains.Add(new Order.CurtainSnapshot { Id = id,
                State = id == "woven" ? 0 : id == "wet" ? 1 : 3, UsedSpotted = id == "first",
                Weaving = Order.QualityGrade.A, Lacquer = Order.QualityGrade.A });
        var order = Order.RestoreSnapshot(save, rules);
        Open(order);
        Assert.That(Destination(0), Does.Contain("漆台"));
        Assert.That(Destination(1), Does.Contain("阴干架"));
        Assert.That(Destination(2), Is.Empty);
        var first = Destination(3);
        Assert.IsTrue(order.Submit());
        Assert.That(first, Does.Contain($"可收 {order.Reward} 元"));
    }

    [TestCase(2,"纹样台")]
    [TestCase(3,"漆边台")]
    [TestCase(4,"老周试捞")]
    public void CollectedPlainSheetHasADifferentUseEachDay(int day, string target)
    {
        var save = Commission(day).CaptureSnapshot();
        save.StockIds = new[] { "sample" };
        save.Curtains.Add(new Order.CurtainSnapshot { Id = "sample", State = 3,
            Weaving = Order.QualityGrade.B, Lacquer = Order.QualityGrade.B });
        if (day == 4) save.Festival.TrialId = "sample";
        Open(Order.RestoreSnapshot(save, rules));
        Assert.That(Destination(0), Does.Contain(target));
    }

    [Test]
    public void MillSheetsKeepTheirIdentityAndActualCombinedPayment()
    {
        var save = Commission(4).CaptureSnapshot();
        save.CurrentPhase = Order.Phase.ReadyToSubmit;
        save.TrialTurned = save.TrialResolved = save.ThreadRepaired = save.WarpRepaired = true;
        save.Festival.TrialId = "new";
        save.ThreadRepairId = "thread";
        save.WarpRepairId = "edge";
        save.StockIds = new[] { "new", "thread", "edge" };
        foreach (string id in save.StockIds)
            save.Curtains.Add(new Order.CurtainSnapshot { Id = id, State = 3,
                Weaving = Order.QualityGrade.B, Lacquer = Order.QualityGrade.B });
        var order = Order.RestoreSnapshot(save, rules);
        var page = Open(order);
        CollectionAssert.AreEqual(new[] { "压边旧帘", "补线旧帘", "试捞新帘" },
            InventoryPaperView.Products().Select(item => item.name));
        Assert.That(Destination(1), Does.Contain("老周验收"));
        Assert.That(Visible("物件来历").Single(), Does.Contain("龟纹"));
        page.Select(2);
        var quote = Visible("价钱")[0];
        Assert.IsTrue(order.AcceptPaperBatch(true));
        Assert.AreEqual($"可收 {order.Funds - save.Funds} 元", quote);
    }

    [Test]
    public void LedgerUsesRealPicturesAndOwnershipWithoutChangingFundsOrUnread()
    {
        var save = Commission(1).CaptureSnapshot();
        save.HasDrawingComb = save.BagUnread = true;
        var order = Order.RestoreSnapshot(save, rules);
        var view = Open(order);
        view.Build();
        Assert.AreEqual("村里铺子", Visible("商店标题").Single());
        Assert.AreEqual(5, root.GetComponentsInChildren<RawImage>()
            .Count(p => p.name == "材料图" && p.texture != null));
        CollectionAssert.Contains(Visible("价钱"), $"一捆 {Order.ThreadBundlePrice} 元");
        CollectionAssert.Contains(Visible("价钱"), $"每根 {Order.SpottedBambooPurchasePrice} 元");
        Assert.That(Visible("去处").Single(), Does.Contain($"{Order.NightMarketOpeningHour:00}:00"));
        root.GetComponentsInChildren<Button>().Single(b => b.name == "工具分类").onClick.Invoke();
        Assert.AreEqual(1, view.Category);
        Assert.AreEqual(3, root.GetComponentsInChildren<WorkshopToolGraphic>().Count(g => g.name == "工具图"));
        CollectionAssert.AreEqual(new[] { $"{Order.KnifeUpgradePrice} 元", "已装备", $"{Order.ShuttleUpgradePrice} 元" }, Visible("价钱"));
        view.Select(2);
        Assert.AreEqual(2, view.Category);
        view.Select(0);
        Assert.AreEqual(5, Visible("物名").Length);
        Assert.AreEqual(save.Funds, order.Funds);
        Assert.IsTrue(order.CaptureSnapshot().BagUnread);
        Assert.IsFalse(order.HasUpgradedKnife || order.HasAutomaticShuttle);
    }

    [Test]
    public void IllustratedQuoteMatchesSubmissionWithSpottedBambooAndFlawedThread()
    {
        rules.defectiveMaterialMultiplier = .73f;
        var data = Commission(1).CaptureSnapshot();
        data.CurrentPhase = Order.Phase.ReadyToSubmit;
        data.Curtains.Add(new Order.CurtainSnapshot { Id = "test-sheet", State = 3,
            Weaving = Order.QualityGrade.A, Lacquer = Order.QualityGrade.A, UsedDefective = true, UsedSpotted = true });
        data.StockIds = new[] { "test-sheet" };
        data.BagUnread = true;
        data.Learning.Notices.Stock.Add("test-sheet");
        var order = Order.RestoreSnapshot(data, rules);
        var view = Open(order);
        view.Select(2);
        var quote = Visible("价钱")[0];
        Assert.That(Visible("掌柜的话").Single(), Does.Contain("73%"));
        Assert.AreEqual(0, order.DeliveredCount);
        Assert.AreEqual(data.Funds, order.Funds);
        CollectionAssert.AreEqual(data.StockIds, order.CaptureSnapshot().Learning.Notices.Stock);
        Assert.IsTrue(order.Submit());
        Assert.AreEqual($"可收 {order.Reward} 元", quote);
        view.Select(2);
        Assert.AreEqual($"基准价 {order.BasePrice} 元", Visible("价钱")[0]);
    }

    [Test]
    public void CommissionStylesAndLegacyDayFourFollowTheSavedContract()
    {
        var page = Open(Commission(2));
        foreach (var order in new[] { Order.Current, Commission(3), Commission(4, legacy:true) })
        {
            Install(order);
            page.Select(2);
            CollectionAssert.AreEqual(new[] { order.RequestedSheet(0).Name, order.RequestedSheet(1).Name, "罗纹帘" }, Visible("物名"));
            Assert.AreEqual(3, root.GetComponentsInChildren<CurtainPatternGraphic>().Count(g => g.name == "帘样图"));
        }
    }

    [Test]
    public void RepairAndLessonUseTheirOwnPaymentsAndResetLayoutOnReturn()
    {
        var page = Open(Commission(4));
        page.Select(2);
        CollectionAssert.DoesNotContain(Visible("价钱"), "共 390 元");
        CollectionAssert.Contains(Visible("价钱"), "底价 350 元");
        Assert.That(Visible("交易说明")[0], Does.Contain(Order.SampleBatchBonus.ToString()));
        Install(Commission(5));
        page.Select(2);
        Assert.AreEqual("200 至 240 元", Visible("价钱").Single());
        Assert.That(Visible("去处").Single(), Does.Contain("艾琳"));
        page.Select(0);
        Assert.IsTrue(root.GetComponentsInChildren<TMP_Text>()
            .Where(t => t.name == "价钱").All(t => t.alignment == TextAlignmentOptions.MidlineRight));
    }
}
