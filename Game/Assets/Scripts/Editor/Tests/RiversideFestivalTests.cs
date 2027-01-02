using NUnit.Framework;
using UnityEngine;
using Job = WorkshopOrder.StreetJob;
using Destination = WorkshopOrder.PaperDestination;

public sealed class RiversideFestivalTests
{
    WorkshopOrder order;
    WorkshopOrderSettings settings;

    [SetUp]
    public void SetUp()
    {
        WorkshopInventory.StartFirstDay();
        settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        order = new WorkshopOrder(settings);
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(settings);

    void Morning(int day)
    {
        while (order.Days < day)
        {
            order.AdvanceTime(order.MinutesUntilClose);
            Assert.That(order.TryStartNextDay(), Is.True);
        }
        order.AcceptCourtyardOrder();
        order.ReadOrder();
        order.CloseComputer();
    }
    void Reload() => order = WorkshopOrder.RestoreSnapshot(order.CaptureSnapshot(),settings);

    [TestCase(true,470)]
    [TestCase(false,470)] // Older callers also settle the three sheets together.
    public void NewSheetCannotBeReplacedByInventory(bool together, int reward)
    {
        Morning(1);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        Assert.That(order.ShortWeave && order.ShortCoat, Is.True);
        Reload();
        Assert.That(order.ShortWeave && order.ShortCoat, Is.True);
        Morning(4);
        Assert.That(order.ShortWeave || order.ShortCoat, Is.False);
        Assert.That(order.RequiredSheets, Is.EqualTo(3));
        Assert.That(order.PendingTrial || order.TryFinishThreadRepair() || order.Submit(), Is.False);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        Assert.That(order.PendingTrial, Is.True);
        Assert.That(order.TurnTrial(), Is.True);
        bool loose = order.ThinCornerFollowsCurtain;
        Reload();
        Assert.That(order.DiagnoseTrial(!loose), Is.False);
        Reload();
        Assert.That(order.DiagnoseTrial(loose), Is.True);
        Assert.That(order.TryFinishWarpRepair(), Is.False);
        Assert.That(order.TryFinishThreadRepair(), Is.True);
        Reload();
        Assert.That(order.AcceptPaperBatch(together), Is.False);
        Assert.That(order.TryFinishWarpRepair(), Is.True);
        Assert.That(order.Submit(), Is.False);
        Assert.That(order.AcceptPaperBatch(together), Is.True);
        Reload();
        Assert.That(order.AcceptPaperBatch(!together), Is.False);
        Assert.That(order.PlainCurtains, Is.EqualTo(1));
        Assert.That(order.TodayIncome, Is.EqualTo(reward));
        Assert.That(order.DeliveredCount, Is.EqualTo(3));
        Assert.That(order.CaptureSnapshot().Learning.Skill[5], Is.EqualTo(100));
        Assert.That(order.EarnedTitles, Does.Contain("妙手回春").And.Not.Contain("火眼金睛"));
    }

    [Test]
    public void HandbookFirstDiagnosisUnlocksOnlyAfterFindingTheActualCause()
    {
        Morning(4);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        Assert.That(order.DiagnoseTrial(order.ThinCornerFollowsCurtain), Is.False);
        Assert.That(order.TurnTrial(), Is.True);
        Assert.That(order.DiagnoseTrial(order.ThinCornerFollowsCurtain), Is.True);
        Reload();
        Assert.That(order.EarnedTitles, Does.Contain("火眼金睛"));
        Assert.That(order.CaptureSnapshot().Learning.Skill[5], Is.EqualTo(34));
    }

    [TestCase(Destination.Journal)]
    [TestCase(Destination.Visitor)]
    [TestCase(Destination.Workshop)]
    public void FirstPaperMustBeStampedBeforeGivingItAway(Destination destination)
    {
        Morning(5);
        order.AdvanceTime(13 * 60);
        Assert.That(order.StartPaperLesson(0,false), Is.True);
        Assert.That(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape), Is.True);
        Assert.That(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave), Is.True);
        for (int step = 0; step < 3; step++)
        {
            Assert.That(order.TryFinishLesson(destination), Is.False);
            Assert.That(order.CompletePaperStep(step), Is.True);
            Reload();
            Assert.That(order.CompletePaperStep(step), Is.False);
        }
        Assert.That(order.TryFinishLesson(destination), Is.True);
        Reload();
        Assert.That(order.TryFinishLesson(destination), Is.False);
        Assert.That(order.FirstPaperDestination, Is.EqualTo(destination));
        Assert.That(order.DeliveredCount, Is.EqualTo(1));
        Assert.That(order.TodayIncome, Is.EqualTo(240));
        Assert.That(order.CaptureSnapshot().Learning.Skill[6], Is.EqualTo(100));
        Assert.That(order.EarnedTitles, Does.Contain("非遗小师傅"));
    }

    [Test]
    public void WrongAnswerEndsApplicationEvenAfterLoading()
    {
        Morning(4);
        int before = order.Funds;
        Assert.That(order.JobOpen(Job.Scholarship), Is.True);
        Assert.That(order.AnswerRegistrar(false), Is.False);
        Reload();
        Assert.That(order.JobOpen(Job.Scholarship), Is.False);
        Assert.That(order.JobDone(Job.Scholarship), Is.False);
        Assert.That(order.AnswerRegistrar(true), Is.False);
        Assert.That(order.PayStreetJob(Job.Scholarship, "人才"), Is.False);
        Assert.That(order.Funds, Is.EqualTo(before));
    }

    [Test]
    public void OptionalErrandsKeepProgressAndPayOnce()
    {
        Assert.That(order.JobOpen(Job.Review), Is.False);
        Morning(2);
        Assert.That(order.JobOpen(Job.Scuffle), Is.False);
        order.DraftReview(0,2);
        order.DraftReview(1,1);
        Reload();
        Assert.That(order.ReviewChoice(0), Is.EqualTo(2));
        Assert.That(order.PayStreetJob(Job.Review, "代写"), Is.True);
        Morning(3);
        Assert.That(order.JobOpen(Job.Scholarship), Is.False);
        Assert.That(order.PayStreetJob(Job.Scuffle, "回执"), Is.True);
        Morning(4);
        Assert.That(order.AnswerRegistrar(true), Is.True);
        Reload();
        Assert.That(order.RegistrationRound, Is.EqualTo(1));
        Assert.That(order.AnswerRegistrar(true) && order.AnswerRegistrar(true), Is.True);
        Assert.That(order.PayStreetJob(Job.Scholarship, "人才"), Is.True);
        Reload();
        foreach (Job job in System.Enum.GetValues(typeof(Job)))
            Assert.That(order.PayStreetJob(job, ""), Is.False);
        Assert.That(order.Funds, Is.EqualTo(settings.initialFunds + 60));
    }
}
