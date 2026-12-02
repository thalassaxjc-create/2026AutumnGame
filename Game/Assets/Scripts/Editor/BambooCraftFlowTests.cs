using NUnit.Framework;
using UnityEngine;

public class BambooCraftFlowTests
{
    static void FinishSlide(BambooCraftFlow flow, BambooCraftProgress craft, bool released = true)
    {
        for (int i = 0; i < 150; i++) flow.Tick(craft, .016f, released);
    }

    [Test]
    public void WholeSpottedBatchContinuesWithoutSpaceAndConsumesOnlyOneBamboo()
    {
        int stock = 2;
        var craft = new BambooCraftProgress(() => .5f, () => stock-- > 0);
        var placeSpotted = typeof(BambooCraftProgress).GetMethod("PlaceSpotted",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.That(placeSpotted.Invoke(craft, new object[] { new System.Func<bool>(() => stock-- > 0) }), Is.True);
        Assert.That(craft.IsSpottedBatch, Is.True);
        var flow = new BambooCraftFlow();
        craft.BeginStroke(new Vector2(0, .5f));
        craft.Drag(new Vector2(1, .5f), 1);
        craft.EndStroke();
        Assert.That(craft.RoughCount, Is.EqualTo(4));
        FinishSlide(flow, craft);
        Assert.That(craft.Stage, Is.EqualTo(BambooCraftProgress.Step.Scraping));
        for (int round = 0; round < 2; round++)
        {
            for (int row = 1; row < 12; row += 3)
            {
                craft.BeginStroke(new Vector2(0, row / 11f));
                craft.Drag(new Vector2(1, row / 11f), 2);
                craft.EndStroke();
            }
            FinishSlide(flow, craft);
        }
        Assert.That(craft.Stage, Is.EqualTo(BambooCraftProgress.Step.GatePassing));
        for (int i = 0; i < 30000 && craft.Stage != BambooCraftProgress.Step.CraftFinished; i++)
        {
            flow.Tick(craft, .016f, true);
            if (!flow.BlocksInput)
            {
                float vertical = Mathf.Abs(craft.PieceY - craft.GateHeight) > .006f
                    ? Mathf.Sign(craft.GateHeight - craft.PieceY) : 0;
                craft.TickFinishing(.016f, vertical, craft.Tension < .42f);
            }
        }
        Assert.That(craft.Stage, Is.EqualTo(BambooCraftProgress.Step.CraftFinished));
        Assert.That(craft.TotalThreads, Is.EqualTo(100));
        Assert.That(craft.SpottedThreads, Is.EqualTo(100));
        Assert.That(craft.RoughCount + craft.ProcessedPieceCount + craft.RodCount + craft.DefectiveRodCount, Is.Zero);
        FinishSlide(flow, craft);
        Assert.That(stock, Is.EqualTo(1), "Completed work must not auto-consume the next bamboo.");
    }

    [Test]
    public void HeldMouseCannotCarryIntoNextJobAndReopenDoesNotDoubleReservePieces()
    {
        var craft = new BambooCraftProgress(() => .5f, () => true);
        craft.Place();
        craft.BeginStroke(new Vector2(0, .5f)); craft.Drag(new Vector2(1, .5f), 1); craft.EndStroke();
        var flow = new BambooCraftFlow();
        flow.Tick(craft, .1f, true);
        Assert.That(craft.Stage, Is.EqualTo(BambooCraftProgress.Step.RoughReady), "Show the result before advancing.");
        flow.Reset(); // Escape and reopen while result is displayed.
        FinishSlide(flow, craft, false);
        Assert.That(craft.Stage, Is.EqualTo(BambooCraftProgress.Step.Scraping));
        Assert.That(craft.RoughCount, Is.EqualTo(2));
        Assert.That(flow.AwaitingRelease, Is.True);
        flow.Tick(craft, .016f, true);
        Assert.That(flow.BlocksInput, Is.False);
        flow.Reset(true); FinishSlide(flow, craft);
        Assert.That(craft.RoughCount, Is.EqualTo(2));
        Assert.That(craft.Coverage, Is.Zero);
    }
}
