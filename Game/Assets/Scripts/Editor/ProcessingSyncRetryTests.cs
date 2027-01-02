using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public class ProcessingSyncRetryTests
{
    static void Invoke(object target,string name) => target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
    static WorkshopOrder Order() { var o=new WorkshopOrder(Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings"));o.CompleteOpening();return o; }

    [Test] public void FailedAttemptSurvivesLoadButResetsNextDayAndSuccessDoesNotReset()
    {
        var settings=Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");var order=Order();
        Assert.IsTrue(order.TryResolveSpottedBambooTheft(true));
        var loaded=WorkshopOrder.RestoreSnapshot(order.CaptureSnapshot(),settings);
        Assert.IsFalse(loaded.CanStealSpottedBamboo);
        loaded.AdvanceTime(loaded.MinutesUntilClose);Assert.IsTrue(loaded.TryStartNextDay());
        loaded.CloseIntroduction(WorkshopOrder.Phase.Home);
        Assert.IsTrue(loaded.CanStealSpottedBamboo);Assert.IsTrue(loaded.TryResolveSpottedBambooTheft(false));
        Assert.AreEqual(2,loaded.SpottedBamboo);
        loaded.AdvanceTime(loaded.MinutesUntilClose);Assert.IsTrue(loaded.TryStartNextDay());
        Assert.IsFalse(loaded.CanStealSpottedBamboo);Assert.AreEqual(2,loaded.SpottedBamboo);
    }

    [Test] public void CompletedSplitProjectsAfterDayEndAndRoundTripsWithoutDuplicating()
    {
        var order=Order();var craft=new BambooCraftProgress(()=>1,()=>true);
        craft.Place();craft.BeginStroke(new Vector2(0,.5f));craft.Drag(new Vector2(1,.5f),1);craft.EndStroke();
        order.AdvanceTime(order.MinutesUntilClose);
        order.ObserveBamboo(craft);Assert.AreEqual(4,WorkshopInventory.RoughPieces);
        int revision=WorkshopInventory.Revision;order.ObserveBamboo(craft);Assert.AreEqual(revision,WorkshopInventory.Revision);
        var restored=BambooCraftProgress.RestoreSnapshot(craft.CaptureSnapshot());
        WorkshopInventory.CaptureCraft(restored);Assert.AreEqual(4,WorkshopInventory.RoughPieces);
        Assert.IsTrue(restored.StartNextStrip());WorkshopInventory.CaptureCraft(restored);
        Assert.AreEqual(2,WorkshopInventory.RoughPieces);Assert.AreEqual(2,restored.ScrapingPiecesThisRound);
        Assert.IsTrue(order.TryStartNextDay());Assert.AreEqual(2,WorkshopInventory.RoughPieces);
        WorkshopInventory.StartFirstDay();
    }

    [UnityTest] public IEnumerator RulesWaitForConfirmationAndOnlyThenStartOriginalTimer()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);yield return new EnterPlayMode();
        var order=Order();typeof(WorkshopOrder).GetProperty("Current").SetValue(null,order);
        // Immediate exit must flush a completed mutation even before the next workbench Update.
        BambooCraftSession.ResetForNewGame();GreenBambooBag.RestoreSnapshot(1);WorkshopInventory.StartFirstDay();
        var craft=BambooCraftSession.Current;craft.Place();craft.BeginStroke(new Vector2(0,.5f));craft.Drag(new Vector2(1,.5f),1);craft.EndStroke();
        var benchObject=new GameObject("退出同步验证");var bench=benchObject.AddComponent<BambooWorkbench>();
        typeof(BambooWorkbench).GetField("<IsOpen>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(bench,true);
        bench.Close();Assert.AreEqual(4,WorkshopInventory.RoughPieces);
        int revision=WorkshopInventory.Revision;bench.Close();Assert.AreEqual(revision,WorkshopInventory.Revision);
        Object.Destroy(benchObject);
        var root=new GameObject("斑竹规则局部验证");var grove=root.AddComponent<VillageSpottedGrove>();
        var start=new GameObject("入口");var bamboo=new GameObject("竹丛");
        grove.Configure(start.transform,bamboo.transform,null,Array.Empty<Transform>(),null,null);
        Invoke(grove,"BeginSneaking");Invoke(grove,"BeginChop");
        int minute=order.Hour*60+order.Minute;
        Assert.IsTrue(GameFlowModalState.IsModalOpen);Assert.IsFalse(grove.IsTiming);
        yield return new WaitForSecondsRealtime(VillageSpottedGrove.QteSeconds+.2f);
        order.Tick(20,!GameFlowModalState.IsModalOpen);
        Assert.AreEqual(minute,order.Hour*60+order.Minute);Assert.IsFalse(grove.IsTiming);
        Assert.IsTrue(order.CanStealSpottedBamboo);
        Invoke(grove,"StartTimedChop");Assert.IsTrue(grove.IsTiming);
        float deadline=(float)typeof(VillageSpottedGrove).GetField("deadline",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(grove);
        Assert.That(deadline-Time.unscaledTime,Is.InRange(4.8f,5f));
        Invoke(grove,"CloseTimingView");Assert.IsFalse(GameFlowModalState.IsModalOpen);
        Object.Destroy(root);Object.Destroy(start);Object.Destroy(bamboo);yield return null;
        yield return new ExitPlayMode();
    }
    [UnityTearDown] public IEnumerator Cleanup() {if(Application.isPlaying)yield return new ExitPlayMode();GameFlowModalState.NotifyInteractReleased();}
}
