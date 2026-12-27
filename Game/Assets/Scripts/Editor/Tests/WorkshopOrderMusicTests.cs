using System.Reflection;
using GamePersistence;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class WorkshopOrderMusicTests
{
    WorkshopOrderSettings settings;

    [SetUp]
    public void CreateDetachedRules()
    {
        settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        settings.hideFlags = HideFlags.HideAndDontSave;
    }

    [TearDown]
    public void DestroyDetachedRules() => Object.DestroyImmediate(settings);

    [TestCase(100, 100, 100, false)]
    [TestCase(100, 100, 99, false)]
    [TestCase(100, 99, 99, false)]
    [TestCase(100, 101, 0, true)]
    [TestCase(100, 0, 101, true)]
    [TestCase(100, 101, 101, true)]
    [TestCase(0, 0, 0, false)]
    [TestCase(-1, 0, -5, true)]
    [TestCase(-1, -2, -3, false)]
    [TestCase(-2, -2, -1, true)]
    [TestCase(int.MaxValue, int.MinValue, int.MaxValue, false)]
    [TestCase(int.MinValue, int.MinValue, int.MinValue, false)]
    [TestCase(int.MinValue, int.MaxValue, int.MinValue, true)]
    public void WorkshopVariantUsesStrictMoneyComparisonAgainstEitherRival(
        int player, int xiaoPi, int xiaoBai, bool original)
    {
        settings.initialFunds = player;
        settings.initialXiaoPiFunds = xiaoPi;
        settings.initialXiaoBaiFunds = xiaoBai;
        var order = new WorkshopOrder(settings);
        Assert.That(UseOriginal(order), Is.EqualTo(original),
            "仅主角资金严格低于任一竞争角色时使用原工坊曲；打平或领先使用 Ambient。");
    }

    [Test]
    public void RealSpendingAndIncomeImmediatelyChangeTheWorkshopVariant()
    {
        settings.initialFunds = 100;
        settings.initialXiaoPiFunds = 100;
        settings.initialXiaoBaiFunds = 90;
        var order = Morning(1);
        order.AcceptCourtyardOrder();
        order.ReadOrder();
        order.CloseComputer();
        MarkPlayed(order);
        Assert.That(UseOriginal(order), Is.False, "与最高竞争角色打平应使用 Ambient。");
        Assert.That(order.TryBuyKnifeUpgrade(), Is.True);
        Assert.That(order.Funds, Is.EqualTo(80));
        Assert.That(UseOriginal(order), Is.True, "正常交易使主角落后后，应即时选择原曲。");
        Assert.That(order.TryFinishTeaNotice(), Is.True);
        Assert.That(order.Funds, Is.EqualTo(110));
        Assert.That(UseOriginal(order), Is.False, "任务收入使主角重新领先后，应恢复 Ambient。");
        Assert.That(Played(order), Is.True, "保留的旧每日标记不能锁定资金驱动的选曲。");
    }

    [TestCase(WorkshopOrder.Phase.Opening)]
    [TestCase(WorkshopOrder.Phase.Village)]
    [TestCase(WorkshopOrder.Phase.Home)]
    public void UnacceptedPhasesCannotMarkWorkshopOriginal(WorkshopOrder.Phase phase)
    {
        var order = new WorkshopOrder(settings);
        if (phase != WorkshopOrder.Phase.Opening) order.CompleteOpening();
        if (phase == WorkshopOrder.Phase.Home) order.CloseIntroduction(WorkshopOrder.Phase.Village);
        Assert.That(order.CurrentPhase, Is.EqualTo(phase));
        Assert.That(Accepted(order), Is.False);
        MarkPlayed(order);
        Assert.That(Played(order), Is.False);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.Zero);
    }

    [TestCase(1)]
    [TestCase(5)]
    public void AcceptedCommissionAllowsOriginalInNewOrderOrTeachingProduction(int day)
    {
        var order = Morning(day);
        Assert.That(Accepted(order), Is.False);
        order.AcceptCourtyardOrder();
        Assert.That(order.CurrentPhase, Is.EqualTo(day == 5 ? WorkshopOrder.Phase.Production : WorkshopOrder.Phase.NewOrder),
            "第五天接单后直接进入教学制作，旧存档兼容标记仍应识别为已接单。");
        Assert.That(Accepted(order), Is.True);
        Assert.That(Played(order), Is.False, "接单本身不能更改保留的旧播放标记。");
        MarkPlayed(order);
        Assert.That(Played(order), Is.True);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(day));
        order.ReadOrder();
        order.CloseComputer();
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Production));
        Assert.That(Accepted(order), Is.True);
        MarkPlayed(order);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(day), "重复播放标记应幂等。");
    }

    [TestCase(1)]
    [TestCase(5)]
    public void SnapshotRoundtripKeepsTheConsumedDailyOriginal(int day)
    {
        var currentBefore = WorkshopOrder.Current;
        var order = Morning(day);
        order.AcceptCourtyardOrder();
        MarkPlayed(order);
        var snapshot = order.CaptureSnapshot();
        Assert.That(snapshot.WorkshopOriginalMusicDay, Is.EqualTo(day));
        var restored = WorkshopOrder.RestoreSnapshot(snapshot, settings);
        Assert.That(restored.Days, Is.EqualTo(day));
        Assert.That(restored.CurrentPhase, Is.EqualTo(order.CurrentPhase));
        Assert.That(Accepted(restored), Is.True);
        Assert.That(Played(restored), Is.True, "读档应保留旧版本写入的同日播放标记。");
        Assert.That(restored.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(day));
        Assert.That(WorkshopOrder.Current, Is.SameAs(currentBefore), "纯模型恢复不能安装或覆盖玩家当前会话。");
    }

    [Test]
    public void LegacySnapshotWithoutMusicDayRestoresAsUnplayed()
    {
        var order = Morning(1);
        order.AcceptCourtyardOrder();
        MarkPlayed(order);
        const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
        var serialize = typeof(SaveFileCodec).GetMethod("Serialize", statics);
        var deserialize = typeof(SaveFileCodec).GetMethod("Deserialize", statics);
        Assert.That(serialize, Is.Not.Null);
        Assert.That(deserialize, Is.Not.Null);
        // Exercise the actual field serializer used by saves, with the newly
        // introduced field absent, as it is in older version-one snapshots.
        string json = (string)serialize.Invoke(null, new object[] { order.CaptureSnapshot() });
        var legacy = JObject.Parse(json);
        Assert.That(legacy.Remove(nameof(WorkshopOrder.Snapshot.WorkshopOriginalMusicDay)), Is.True);
        var snapshot = (WorkshopOrder.Snapshot)deserialize.MakeGenericMethod(typeof(WorkshopOrder.Snapshot))
            .Invoke(null, new object[] { legacy.ToString() });
        Assert.That(snapshot.WorkshopOriginalMusicDay, Is.Zero);
        var restored = WorkshopOrder.RestoreSnapshot(snapshot, settings);
        Assert.That(Accepted(restored), Is.True);
        Assert.That(Played(restored), Is.False, "缺少字段的旧存档应恢复默认未标记状态。");
        MarkPlayed(restored);
        Assert.That(Played(restored), Is.True);
    }

    [Test]
    public void NewDayDoesNotReuseThePreviousDaysMusicMarker()
    {
        var order = Morning(1);
        order.AcceptCourtyardOrder();
        MarkPlayed(order);
        Assert.That(Played(order), Is.True);
        order.AdvanceTime(order.MinutesUntilClose);
        Assert.That(order.DayEnded, Is.True);
        Assert.That(Accepted(order), Is.False, "结算后的订单不应继续获得播放资格。");
        MarkPlayed(order);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(1));
        Assert.That(order.TryStartNextDay(), Is.True);
        Assert.That(order.Days, Is.EqualTo(2));
        Assert.That(Played(order), Is.False);
        Assert.That(Accepted(order), Is.False);
        MarkPlayed(order);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(1), "新一天未接单时不能提前标记。");
        order.AcceptCourtyardOrder();
        Assert.That(Accepted(order), Is.True);
        Assert.That(Played(order), Is.False);
        MarkPlayed(order);
        Assert.That(Played(order), Is.True);
        Assert.That(order.CaptureSnapshot().WorkshopOriginalMusicDay, Is.EqualTo(2));
    }

    WorkshopOrder Morning(int day)
    {
        var order = new WorkshopOrder(settings);
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        while (order.Days < day)
        {
            order.AdvanceTime(order.MinutesUntilClose);
            Assert.That(order.TryStartNextDay(), Is.True);
        }
        Assert.That(order.Days, Is.EqualTo(day));
        Assert.That(order.CurrentPhase, Is.EqualTo(WorkshopOrder.Phase.Home));
        return order;
    }

    static bool Accepted(WorkshopOrder order) => Flag(order, "DailyOrderAccepted");
    static bool Played(WorkshopOrder order) => Flag(order, "HasPlayedWorkshopOriginalToday");
    static bool UseOriginal(WorkshopOrder order) => Flag(order, "UseOriginalWorkshopMusic");

    static bool Flag(WorkshopOrder order, string name)
    {
        var property = typeof(WorkshopOrder).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(property, Is.Not.Null, name);
        return (bool)property.GetValue(order);
    }

    static void MarkPlayed(WorkshopOrder order)
    {
        var method = typeof(WorkshopOrder).GetMethod("MarkWorkshopOriginalPlayed", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);
        method.Invoke(order, null);
    }
}
