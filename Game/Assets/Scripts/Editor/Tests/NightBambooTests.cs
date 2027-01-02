using NUnit.Framework;
using UnityEngine;

public class NightBambooTests
{
    static BambooCraftProgress Scraping(float cutY = .5f)
    {
        var craft = new BambooCraftProgress(() => .5f, () => true);
        Assert.That(craft.Place(), Is.True);
        Stroke(craft, cutY);
        Assert.That(craft.StartNextStrip(), Is.True);
        return craft;
    }

    static void Stroke(BambooCraftProgress craft, float y)
    {
        craft.BeginStroke(new Vector2(0, y));
        craft.Drag(new Vector2(1, y), 1);
        craft.EndStroke();
    }

    static void Clean(BambooCraftProgress craft)
    {
        for (int i = 1; i < BambooCraftProgress.Rows; i += 3)
            Stroke(craft, i / 11f);
    }

    [Test]
    public void ExplainBadStartAndShortCutWithoutChargingAgain()
    {
        int stock = 1;
        var craft = new BambooCraftProgress(() => .5f, () => stock-- > 0);
        craft.Place();
        craft.BeginStroke(new Vector2(.5f, .5f));
        Assert.IsFalse(craft.EndStroke());
        Assert.AreEqual(BambooCraftProgress.SplitMiss.Start, craft.LastSplitMiss);
        craft.BeginStroke(new Vector2(.05f, .5f));
        craft.Drag(new Vector2(.4f, .5f), .3f);
        Assert.IsFalse(craft.EndStroke());
        Assert.AreEqual(BambooCraftProgress.SplitMiss.Short, craft.LastSplitMiss);
        Assert.That(craft.SplitCorrection, Does.Contain("再松手"));
        Stroke(craft, .5f);
        Assert.AreEqual(0, stock);
        Assert.AreEqual(4, craft.RoughCount);
        Assert.AreEqual(BambooCraftProgress.SplitMiss.None, craft.LastSplitMiss);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    [TestCase(144)]
    [TestCase(240)]
    public void SameFastPassNicksAllThreeNodesAtAllSampleRates(int fps)
    {
        var craft = Scraping();
        craft.BeginStroke(new Vector2(0, .5f));
        for (int sample = 1; sample <= Mathf.CeilToInt(fps / 2.5f); sample++)
            craft.Drag(new Vector2(Mathf.Min(1f, sample * 2.5f / fps), .5f), 1f / fps);
        Assert.AreEqual(3, craft.Damage);
        Assert.AreEqual(3, craft.Scars.Count);
        Assert.AreEqual(.25f, craft.Coverage, .0001f);
    }

    [Test]
    public void StraightGrainWidensOnlyTheNextPairAndSurvivesReload()
    {
        var straight = Scraping();
        var slanted = Scraping(.8f);
        Assert.That(straight.LayBladeFlat, Is.False);
        Clean(straight);
        Clean(slanted);
        Assert.That(straight.StartNextStrip(), Is.True);
        Assert.That(slanted.StartNextStrip(), Is.True);
        straight = BambooCraftProgress.RestoreSnapshot(straight.CaptureSnapshot());
        Assert.IsTrue(straight.LayBladeFlat);
        Assert.IsFalse(slanted.LayBladeFlat);
        Stroke(straight, 2f / 11);
        Stroke(slanted, 2f / 11);
        Assert.Greater(straight.Coverage, slanted.Coverage);
        Stroke(straight, 7f / 11);
        Stroke(straight, 10f / 11);
        Assert.AreEqual(BambooCraftProgress.Step.BatchFinished, straight.Stage);
        Assert.AreEqual(4, straight.FineCount);
        Assert.AreEqual(0, straight.DefectiveCount);
    }

    [Test]
    public void YieldWristToAccelerateWithoutAddingStockOrResettingOnReload()
    {
        var craft = Scraping();
        Clean(craft);
        craft.StartNextStrip();
        Clean(craft);
        craft.Advance();
        BambooFinishingTests.PassGates(craft);
        Assert.That(craft.BeginDrawingGroup(), Is.True);
        for (int i = 0; i < 30; i++) craft.TickFinishing(.05f, false, true);
        Assert.IsFalse(craft.QuickPull, "Holding down from the start should never earn a bonus.");
        for (int i = 0; i < 5; i++) craft.TickFinishing(.05f, false, false);
        Assert.IsTrue(craft.QuickPull);
        craft = BambooCraftProgress.RestoreSnapshot(craft.CaptureSnapshot());
        Assert.IsTrue(craft.QuickPull);
        float before = craft.DrawProgress;
        craft.TickFinishing(.2f, false, true);
        Assert.AreEqual(1.6f * .2f / BambooCraftProgress.DrawingSeconds, craft.DrawProgress - before, .001f);
        Assert.AreEqual(0, craft.TotalThreads);
        Assert.AreEqual(0, craft.DrawErrors);
    }

    [TestCase(99, 0, 0, 0, "不足", false)]
    [TestCase(100, 0, 0, 0, "消耗100竹丝", false)]
    [TestCase(98, 2, 0, 0, "含残丝", true)]
    [TestCase(150, 0, 50, 0, "消耗100竹丝", false)]
    [TestCase(198, 2, 98, 2, "订单基准价翻倍", true)]
    [TestCase(140, 0, 100, 0, "斑竹丝", false)]
    [TestCase(105, 0, 60, 0, "混用不翻倍", false)]
    public void WeavingPromptMatchesRealThreadSelection(int good, int flawed, int spottedGood, int spottedFlawed,
        string wording, bool usesFlawed)
    {
        var prior = WorkshopInventory.CaptureSnapshot();
        try
        {
            var source = new BambooCraftProgress().CaptureSnapshot();
            source.ThreadCount = good;
            source.DefectiveThreadCount = flawed;
            source.spottedGoodThreads = spottedGood;
            source.spottedDefectiveThreads = spottedFlawed;
            WorkshopInventory.RestoreSnapshot(new WorkshopInventory.Snapshot
            {
                HasTrackedCraft = true, OtherTrackedCraft = source
            }, false);
            string hint = WorkshopInventory.WeavingCostHint();
            Assert.That(hint, Does.Contain(wording));
            Assert.AreEqual(usesFlawed, hint.Contains("含残丝"));
            Assert.AreSame(hint, WorkshopInventory.WeavingCostHint());
            Assert.AreEqual(good + flawed, WorkshopInventory.TotalThreads);

            var craft = BambooCraftProgress.RestoreSnapshot(source);
            int before = craft.SpottedThreads;
            bool canWeave = craft.ConsumeThreads(100, out bool usedFlawed);
            Assert.AreEqual(good + flawed >= 100, canWeave);
            Assert.AreEqual(usesFlawed, usedFlawed);
            int consumedSpotted = before - craft.SpottedThreads;
            Assert.AreEqual(consumedSpotted == 100, hint.Contains("基准价翻倍"));
            Assert.AreEqual(consumedSpotted > 0 && consumedSpotted < 100, hint.Contains("混用"));
        }
        finally
        {
            WorkshopInventory.RestoreSnapshot(prior, false);
        }
    }
}
