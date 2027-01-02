using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Stop = WorkshopJourney.Stop;
using Trip = WorkshopJourney.Errand;
using Job = WorkshopOrder.StreetJob;
using Order = WorkshopOrder;

public sealed class NightJourneyTests
{
    WorkshopOrderSettings rules;
    Order story;

    [SetUp]
    public void Begin()
    {
        GreenBambooBag.ClearForNewGame();
        WorkshopInventory.StartFirstDay();
        TutorialProgress.ResetForNewGame();
        rules = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        story = new Order(rules);
        story.CompleteOpening();
        Check(Stop.Elder);
        story.CloseIntroduction(Order.Phase.Village);
    }

    [TearDown]
    public void End()
    {
        GreenBambooBag.ClearForNewGame();
        TutorialProgress.ResetForNewGame();
        WorkshopInventory.StartFirstDay();
        Object.DestroyImmediate(rules);
    }

    [Test]
    public void AreaAndSideHintsFireOnceAndOpeningTheJournalAcknowledgesBoth()
    {
        Assert.False(story.TryJourneyHint(Stop.Elder, out _));
        Assert.True(story.TryJourneyHint(Stop.Uncle, out bool side));
        Assert.False(side);
        Assert.False(story.TryJourneyHint(Stop.Uncle, out _));
        StartToday();
        Assert.True(story.TryJourneyHint(Stop.Computer, out side));
        Assert.False(side);
        Assert.True(story.TryJourneyHint(Stop.Loom, out side));
        Assert.True(side, "同一工坊内换工位不再提示地图，茶摊支线仍可提示一次");
        Assert.False(story.NewSideJobsGone());
        Assert.False(story.TryJourneyHint(Stop.Rack, out _));
        Assert.True(story.TryFinishTeaNotice());
        Assert.True(story.NewSideJobsGone());
        story.ReadJourneyHints(Stop.Grove);
        Assert.False(story.TryJourneyHint(Stop.Grove,out _));
        Assert.False(story.TryJourneyHint(Stop.Brush,out _));
        story.AdvanceTime(story.MinutesUntilClose);
        Assert.True(story.TryStartNextDay());
        StartToday();
        Assert.True(story.TryJourneyHint(Stop.Computer,out side));
        Assert.True(side, "新的一天有新支线");
        story.ReadJourneyHints(Stop.Computer);
        Assert.False(story.TryJourneyHint(Stop.Computer,out _));
    }

    [TestCase(0, "歇几天")]
    [TestCase(1, "想帮忙")]
    public void TheReplyOnTheBridgeReachesTheCourtyard(int response, string expected)
    {
        var intro = new Order(rules);
        intro.CompleteOpening();
        intro.AnswerAtBridge(response);
        intro.CloseIntroduction(Order.Phase.Village);
        intro.AnswerAtBridge(1-response);
        intro = Order.RestoreSnapshot(intro.CaptureSnapshot(), rules);
        Assert.That(WorkshopOrderGuide.UncleLines(intro)[0], Does.Contain(expected));
        Assert.AreEqual(Order.Homecoming.Unsaid, story.Arrival, "跳过选择不代替玩家回答");
        Assert.That(WorkshopOrderGuide.UncleLines(story)[0], Does.Contain("接班"));
    }

    [Test]
    public void OnTheFourthMorningUncleExplainsTheNewSheetBeforeAcceptance()
    {
        while (story.Days<4)
        {
            story.AdvanceTime(story.MinutesUntilClose);
            Assert.That(story.TryStartNextDay(),Is.True);
        }
        Assert.False(story.ZhouOrder);
        var words = WorkshopOrderGuide.UncleLines(story);
        Assert.That(words[1], Does.Contain("转个方向"));
        Assert.That(words[2], Does.Contain("新素帘").And.Contain("旧帘"));
        StartToday();
        Assert.That(WorkshopOrderGuide.UncleCasualLine(story),Does.Contain("新帘"));
        WorkshopOrderTests.CompleteBaseCurtain(story);
        Assert.That(WorkshopOrderGuide.UncleCasualLine(story),Does.Contain("东窗边"));
    }

    [Test]
    public void DoorMatchesTaskEvenIfTheOtherThresholdIsCloser()
    {
        string Pick(Stop task,Trip visit=Trip.None,bool prepared=false)
            => WorkshopJourney.ExitFor(task,visit,prepared);
        Assert.AreEqual("竹林侧门",WorkshopJourney.DoorName(Pick(Stop.Grove)));
        Assert.AreEqual("南街正门",WorkshopJourney.DoorName(Pick(Stop.Grove,Trip.Notice)));
        Assert.AreEqual("南街正门",WorkshopJourney.DoorName(Pick(Stop.Wait,Trip.Tools)));
        Assert.AreEqual(SceneTransitionState.SpawnWorkshopSouth,Pick(Stop.Zhou));
        Assert.AreEqual(SceneTransitionState.SpawnWorkshopSouth,Pick(Stop.Ailin));
        Assert.IsNull(Pick(Stop.Ailin,prepared:true));
        foreach (var task in new[]{ Stop.Wait,Stop.Computer,Stop.Brush,Stop.Clock,Stop.Pattern,Stop.Rack,Stop.Edge,Stop.Bench,Stop.Loom })
            Assert.IsNull(Pick(task),task.ToString());
    }

    [TestCase(true,true,0f,true)]
    [TestCase(false,false,.06f,true)]
    [TestCase(true,false,0f,false)]
    [TestCase(false,true,0f,false)]
    [TestCase(true,true,.20f,false)]
    public void BoundBambooOffersOneStackWithoutInventingAnyMaterial(bool redAtRight,bool right,float error,bool aligned)
    {
        int taken=0;
        var work = new BambooCraftProgress(()=>1f,()=>++taken==1);
        Assert.IsTrue(work.Place());
        work.TieReference(redAtRight);
        var saved=work.CaptureSnapshot();
        work=BambooCraftProgress.RestoreSnapshot(saved);
        Assert.AreEqual(redAtRight ? 1 : -1,work.TiedEnd);
        work.BeginStroke(new Vector2(right ? .97f : .03f,.5f+error));
        work.Drag(new Vector2(right ? .03f : .97f,.5f+error),.32f);
        Assert.IsTrue(work.EndStroke());
        work=BambooCraftProgress.RestoreSnapshot(work.CaptureSnapshot());
        Assert.AreEqual(aligned,work.CanStack);
        Assert.AreEqual(4,work.RoughCount);
        Assert.AreEqual(aligned?1:2,work.ScrapingRoundCount);
        Assert.IsTrue(work.StartNextStrip());
        Assert.AreEqual(aligned?4:2,work.ScrapingPiecesThisRound);
        Assert.AreEqual(4,work.RoughCount+work.ScrapingPiecesThisRound);
        Assert.AreEqual(1,taken);
    }

    [Test]
    public void MissedReferenceStillLetsYouSplitTheSamePieceAndWideKnifeDoesNotNeedATie()
    {
        var wood = new BambooCraftProgress(()=>1f,()=>true);
        wood.Place();
        wood.TieReference(false);
        wood.BeginStroke(new Vector2(.03f,.5f));
        wood.Drag(new Vector2(.11f,.5f),.08f);
        Assert.IsFalse(wood.EndStroke());
        Assert.AreEqual(0,wood.TiedEnd);
        wood.BeginStroke(new Vector2(.03f,.5f));
        wood.Drag(new Vector2(.97f,.5f),.35f);
        Assert.IsTrue(wood.EndStroke());
        Assert.AreEqual(2,wood.ScrapingRoundCount);
        var wide=new BambooCraftProgress(()=>1f,()=>true){UpgradedKnife=true};
        wide.Place();
        wide.TieReference(true);
        Assert.AreEqual(0,wide.TiedEnd);
        wide.BeginStroke(new Vector2(.03f,.5f));
        wide.Drag(new Vector2(.97f,.5f),.28f);
        Assert.IsTrue(wide.EndStroke());
        Assert.AreEqual(1,wide.ScrapingRoundCount);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void GuestsCanReadTheSamplesBeforeOwningAnythingAndPayOnce(bool match)
    {
        StartToday();
        Assert.IsFalse(story.CanReadSwatches);
        Assert.IsTrue(story.TryFinishTeaNotice());
        Assert.IsFalse(story.CanReadSwatches);
        story.AdvanceTime(story.MinutesUntilClose);
        Assert.IsTrue(story.TryStartNextDay());
        StartToday();
        Assert.IsTrue(story.CanReadSwatches);
        Assert.IsTrue(WorkshopJourney.Available(story,Trip.Collector));
        Assert.That(WorkshopJourney.Invitation(story,Trip.Collector),Does.Not.Contain("出 0 元"));
        int cash=story.Funds;
        Assert.IsFalse(story.TryReadSwatches(-1,out _));
        Assert.IsFalse(story.TryReadSwatches(3,out _));
        int seat=Enumerable.Range(0,3).First(i=>(story.Swatch(i)==CurtainPatternKind.Ribbed)==match);
        Assert.IsTrue(story.TryReadSwatches(seat,out bool correct));
        Assert.AreEqual(match,correct);
        Assert.AreEqual(cash+(match?Order.SwatchReward:0),story.Funds);
        story=Order.RestoreSnapshot(story.CaptureSnapshot(),rules);
        Assert.IsFalse(story.CanReadSwatches);
        Assert.IsFalse(story.TryReadSwatches(seat,out _));
        Assert.IsFalse(story.CollectorBoughtToday);
        Assert.AreEqual(0,story.DeliveredCount);
        Assert.AreEqual(0,story.PlainCurtains);
        Assert.AreEqual(0,story.CollectorOffer);
        Assert.AreEqual(cash+(match?Order.SwatchReward:0),story.Funds);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void PatrolGlanceIsRecoverableButStayingInViewIsNot(int frames)
    {
        float alert=0f;
        for (int i=0; i<frames/5; i++) alert=VillageSpottedGrove.AdvanceAlert(alert,true,4f,1f/frames);
        Assert.That(alert, Is.InRange(.20f, .38f));
        for (int i=0; i<frames/2; i++) alert=VillageSpottedGrove.AdvanceAlert(alert,false,4f,1f/frames);
        Assert.That(alert,Is.Zero);
        for (int i=0; i<frames; i++) alert=VillageSpottedGrove.AdvanceAlert(alert,true,4f,1f/frames);
        Assert.That(alert,Is.EqualTo(1f));
        Assert.That(VillageSpottedGrove.AdvanceAlert(0,true,.3f,1f/frames),Is.EqualTo(1f));
    }

    [Test]
    public void KeyboardLampCoversInBothDirectionsWithoutChangingTheAnswer()
    {
        var sample = new PaperInspectionRound();
        var go = new GameObject("验纸灯",typeof(RectTransform));
        try
        {
            var light = go.AddComponent<PaperInspectionGraphic>();
            var condition = sample.Current.Defect;
            foreach (int dir in new[]{1,-1})
            {
                light.LayPaper(sample.Current);
                Assert.That(light.ScannedAcross, Is.False);
                for(int i=0;i<100;i++) light.Nudge(dir,1f/60);
                Assert.That(light.ScannedAcross, Is.True);
                Assert.That(light.Lamp,Is.EqualTo(dir==1?1f:0f));
                Assert.That(sample.Current.Defect,Is.EqualTo(condition));
                Assert.That(sample.Inspected,Is.Zero);
            }
        }
        finally {Object.DestroyImmediate(go);}
    }

    void Check(Stop expected)
    {
        var cue = WorkshopJourney.Resolve(story);
        Assert.That(cue.Place, Is.EqualTo(expected), cue.Line);
        Assert.That(cue.Line, Is.Not.Empty);
        TestContext.WriteLine($"{story.DayName} {story.Hour:00}:{story.Minute:00}  {cue.Line}");
    }

    void StartToday()
    {
        Check(Stop.Uncle);
        story.AcceptCourtyardOrder();
        if (story.IsTeachingDay) return;
        Check(Stop.Computer);
        story.OpenComputer();
        story.CloseComputer();
        Assert.That(story.CurrentPhase,Is.EqualTo(Order.Phase.NewOrder));
        story.ReadOrder();
        story.CloseComputer();
    }

    void Rack()
    {
        WorkshopOrderTests.WeaveCurtain(story, WeavingMinigameController.WeavingGrade.A);
        Check(Stop.Brush);
        WorkshopOrderTests.LacquerCurtain(story, LacquerMinigameController.LacquerGrade.S);
        Check(Stop.Rack);
        Assert.IsTrue(story.BeginDrying());
        Check(Stop.Wait);
    }

    [Test]
    public void BlankIsAOnceOnlyPaidChoiceAndSurvivesReload()
    {
        StartToday();
        Assert.IsFalse(story.TryExchangeBlank());
        Rack();
        story.WaitForRack();
        Assert.IsTrue(story.TryCollectDried());
        Assert.IsFalse(story.CanOfferBlank);
        Assert.IsTrue(story.Submit());
        Assert.IsTrue(story.CanOfferBlank);
        Assert.IsFalse(story.TryExchangeBlank());
        int myPurse = story.Funds, other = story.XiaoPiFunds;
        GreenBambooBag.AddOne();
        Assert.IsTrue(story.TryExchangeBlank());
        Check(Stop.Brush);
        Assert.AreEqual(0, WorkshopInventory.GreenBamboo);
        story = Order.RestoreSnapshot(story.CaptureSnapshot(), rules);
        GreenBambooBag.AddOne();
        Assert.IsFalse(story.TryExchangeBlank());
        Assert.AreEqual(1, WorkshopInventory.GreenBamboo);
        Assert.AreEqual((myPurse-35, other+35), (story.Funds, story.XiaoPiFunds));
        Assert.IsTrue(story.TookBlank);
        Assert.AreEqual(1, story.SharedBlanks);
        Assert.That(story.RivalReply(), Does.Contain("小皮"));
        Assert.IsFalse(story.CanSabotageXiaoPi);
        WorkshopOrderTests.LacquerCurtain(story, LacquerMinigameController.LacquerGrade.S);
        Assert.IsTrue(story.BeginDrying());
        story.WaitForRack();
        Assert.IsTrue(story.TryCollectDried());
        Assert.IsTrue(story.Submit());
        Check(Stop.Clock);
        Assert.That(WorkshopStoryUI.SheetDetails(story.LastDelivery.Value, 2, story.BasePrice),
            Does.Contain($"基价 {story.BasePrice} 元").And.Contain("品相 +15%"));
        Assert.IsTrue(story.TryFinishTeaNotice());
        Assert.IsTrue(story.CloseDay());
        Assert.AreEqual("小皮工钱  -35 元　　其余收支  +30 元",
            WorkshopStoryUI.OtherBusiness(story, story.Settlements[0]));
    }

    [Test]
    public void PickingOneStalkSendsPlayerToTheBenchAndNeverBackToTheGrove()
    {
        StartToday();
        Check(Stop.Grove);
        GreenBambooBag.AddOne();
        Check(Stop.Bench);
        Assert.That(WorkshopJourney.Resolve(story).Line,Does.Contain("劈"));
        Assert.That(story.UnfinishedNotice(),Does.Contain("2 张"));
    }

    [Test]
    public void ClockStopsAtFirstReadyCurtainEvenWhenPaused()
    {
        StartToday();
        story.SetClockSpeed(Order.ClockSpeed.Paused);
        Rack();
        story.AdvanceTime(17);
        int before = story.ElapsedGameMinutes;
        Assert.That(story.WaitForRack(),Is.True);
        Assert.That(story.ElapsedGameMinutes-before,Is.EqualTo(103));
        Assert.That(story.Speed,Is.EqualTo(Order.ClockSpeed.Paused));
        Assert.That(story.WaitForRack() || story.Submit(),Is.False);
        Assert.That((story.RackReadyCount,story.PlainCurtains),Is.EqualTo((1,0)));
        Check(Stop.Rack);
        Assert.That(story.TryCollectDried(),Is.True);
        Check(Stop.Computer);
        Assert.That(story.UnfinishedNotice(),Does.Contain("背包"));
        Assert.That(story.Submit(),Is.True);
        Assert.That(story.UnfinishedNotice(),Does.Contain("1 张"));
    }

    [Test]
    public void TheSlipDistinguishesASheetOnTheRackFromASheetPaidFor()
    {
        StartToday();
        Rack();
        Assert.AreEqual("第一张",OrderSlip.WorkLabel(story,Stop.Wait));
        Assert.That(OrderSlip.Reason(story,Stop.Wait),Does.Contain("下一根"));
        GreenBambooBag.AddOne();
        Check(Stop.Bench);
        Assert.AreEqual("第二张",OrderSlip.WorkLabel(story,Stop.Bench));
        Assert.AreEqual(0,story.DeliveredCount);
        story.WaitForRack();
        Assert.True(story.TryCollectDried());
        Assert.True(story.Submit());
        Assert.AreEqual("第二张",OrderSlip.WorkLabel(story,Stop.Bench));
        Assert.That(OrderSlip.Reason(story,Stop.Bench),Does.Contain("竹子有了"));
        Rack();
        Assert.That(OrderSlip.Reason(story,Stop.Wait),Does.Contain("电脑").And.Not.Contain("下一根"));
    }

    [Test]
    public void AWorkstationNeverSendsThePlayerBackForBambooWhileRunning()
    {
        StartToday();
        WorkshopOrderTests.WeaveCurtain(story, WeavingMinigameController.WeavingGrade.B);
        Assert.True(story.Begin(Order.Stage.Lacquer));
        Check(Stop.Brush);
        story.Leave(Order.Stage.Lacquer);
        Check(Stop.Brush);
    }

    [Test]
    public void SoldOutForestStillHasAWayBackWithoutPrintingMoney()
    {
        StartToday();
        int funds = story.Funds;
        for (int i = 0; i < BambooHarvest.HarvestCount; ++i)
        {
            Assert.IsFalse(story.TakeReserve());
            story.HarvestedStalks.Add("harvest-" + i);
            GreenBambooBag.AddOne();
            Assert.IsTrue(story.TrySellGreenBamboo());
        }
        int afterSale = story.Funds;
        Assert.That(afterSale, Is.EqualTo(funds + BambooHarvest.HarvestCount * Order.GreenBambooSalePrice));
        Check(Stop.Reserve);
        Assert.IsTrue(story.TakeReserve());
        Assert.That(story.Funds, Is.EqualTo(afterSale - Order.GreenBambooSalePrice));
        Assert.IsFalse(story.TakeReserve());
        Check(Stop.Bench);
        Assert.IsTrue(story.TrySellGreenBamboo());
        Assert.AreEqual(afterSale, story.Funds);
    }

    [Test]
    public void DryingNeverHidesWorkForTheSecondSheet()
    {
        StartToday();
        Rack();
        WorkshopOrderTests.WeaveCurtain(story, WeavingMinigameController.WeavingGrade.A);
        Check(story.CanCollectDried ? Stop.Rack : Stop.Brush);
    }

    [TestCase(2)]
    [TestCase(3)]
    public void NoAccidentalMidnightFromFinishingTheLastStep(int day)
    {
        for (int d = 1; d < day; ++d)
        {
            StartToday();
            story.AdvanceTime(story.MinutesUntilClose);
            Assert.IsTrue(story.TryStartNextDay());
        }
        StartToday();
        Rack();
        story.AdvanceTime(story.MinutesUntilClose - story.WorkAfterDrying);
        Assert.IsTrue(story.TryCollectDried());
        Check(Stop.Clock);
        // The other station is still available if its shorter job can finish tonight.
        Assert.AreEqual(story.MinutesUntilClose > story.PatternMinutes, story.CanUsePatternStation);
        Assert.AreEqual(story.MinutesUntilClose > story.TrimMinutes, story.CanUseTrimStation);
        Assert.IsFalse(day == 2 ? story.CanUsePatternStation : story.CanUseTrimStation);
        Assert.IsFalse(story.DayEnded);
        Assert.AreEqual(1, story.PlainCurtains);
    }

    [Test]
    public void WaitingNeverCausesUnintentionalMidnightSettlement()
    {
        StartToday();
        rules.dryingMinutes = 1800;
        Rack();
        Assert.That(story.WaitForRack(),Is.False);
        Assert.That(story.DayEnded,Is.False);
        Assert.That(story.UnfinishedNotice(),Does.Contain("架上"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void FiveDayRoutesWithAndWithoutErrands(bool town)
    {
        for (int day = 1; day <= 5; ++day)
        {
            StartToday();
            if (day == 5)
            {
                Check(Stop.Ailin);
                Assert.AreEqual(town,story.HasPawPrint);
                Assert.That(story.StartPaperLesson(town ? 3 : 0,false),Is.True);
                Check(Stop.Bench);
                Assert.That(story.CompleteLessonPass(Order.LessonBeat.Scrape),Is.True);
                Check(Stop.Loom);
                Assert.That(story.CompleteLessonPass(Order.LessonBeat.Weave),Is.True);
                Check(Stop.Ailin);
                Assert.That(WorkshopJourney.Resolve(story).Line, Does.Contain("放平"));
                string[] afterReturn = { "揭起", "盖村印", "留在哪里" };
                for (int i = 0; i < 3; ++i)
                {
                    Assert.IsTrue(story.CompletePaperStep(i));
                    story = Order.RestoreSnapshot(story.CaptureSnapshot(), rules);
                    Assert.IsFalse(story.CompletePaperStep(i));
                    var cue = WorkshopJourney.Resolve(story);
                    Assert.AreEqual(Stop.Ailin, cue.Place);
                    Assert.That(cue.Line, Does.Contain(afterReturn[i]));
                }
                Assert.IsTrue(story.TryFinishLesson(town ? Order.PaperDestination.Journal : Order.PaperDestination.Visitor));
                Check(Stop.Uncle);
            }
            else
            {
                int sheets = day == 4 ? 1 : 2;
                for (int i = 0; i < sheets; ++i)
                {
                    Check(Stop.Grove);
                    Rack();
                    if (i == 0 && town)
                    {
                        var trip = WorkshopJourney.Suggest(story,Stop.Wait);
                        Assert.AreEqual(trip,WorkshopJourney.DogTrail(story));
                        Assert.That(trip,Is.EqualTo(new[]{ Trip.Notice,Trip.Review,Trip.Scuffle,Trip.Register }[day-1]));
                        story.PinOuting(trip);
                        TestContext.WriteLine(WorkshopJourney.Invitation(story, trip));
                        Assert.That(story.CurrentOuting(),Is.EqualTo(trip));
                        switch (trip)
                        {
                            case Trip.Notice: Assert.IsTrue(story.TryFinishTeaNotice()); break;
                            case Trip.Review:
                                story.DraftReview(0,1); story.DraftReview(1,2); story.DraftReview(2,1);
                                Assert.IsTrue(story.PayStreetJob(Job.Review, "好评")); break;
                            case Trip.Scuffle: Assert.IsTrue(story.PayStreetJob(Job.Scuffle, "回执")); break;
                            case Trip.Register:
                                for (int n = 0; n < 3; n++) Assert.IsTrue(story.AnswerRegistrar(true));
                                Assert.IsTrue(story.PayStreetJob(Job.Scholarship, "就业证明")); break;
                        }
                        Assert.That(story.CurrentOuting(),Is.EqualTo(Trip.None));
                    }
                    Assert.IsTrue(story.WaitForRack());
                    Check(Stop.Rack);
                    Assert.IsTrue(story.TryCollectDried());
                    if (day == 4)
                    {
                        Check(Stop.Zhou);
                        Assert.IsTrue(story.TurnTrial());
                        Assert.IsTrue(story.DiagnoseTrial(story.ThinCornerFollowsCurtain));
                        Check(Stop.Zhou);
                        Assert.IsTrue(story.TryFinishThreadRepair());
                        Check(Stop.Zhou);
                        Assert.IsTrue(story.TryFinishWarpRepair());
                        Check(Stop.Zhou);
                        Assert.IsTrue(story.AcceptPaperBatch(town));
                        break;
                    }
                    var style = story.RequestedSheet(town ? 1-i : i);
                    if (day == 2)
                    {
                        Check(Stop.Pattern);
                        Assert.IsTrue(story.TrySelectPattern(style.Pattern));
                        WorkshopPatternOrderTests.WeavePattern(story.PatternDraft);
                        Assert.IsTrue(story.TryConfirmPattern());
                    }
                    if (day == 3)
                    {
                        Check(Stop.Edge);
                        var trim = story.OpenTrimDraft(style.Edge);
                        Assert.IsTrue(trim.TryGrip(trim.Front));
                        for (int k=0; !trim.Complete && k<2000; k++)
                            Assert.IsTrue(trim.Drag(VermilionTrimDraft.GuidePoint(trim.LaidSteps+1)));
                        Assert.IsTrue(story.TryConfirmVermilionTrim());
                    }
                    Check(Stop.Computer);
                    Assert.IsTrue(story.Submit());
                    Assert.IsFalse(story.Submit());
                }
                Check(Stop.Clock);
            }
            Assert.That(story.DeliveredCount,Is.EqualTo(story.RequiredSheets));
            Assert.IsTrue(story.CloseDay());
            TestContext.WriteLine($"已交 {story.DeliveredCount} · 余额 {story.Funds}");
            if (day < 5) Assert.IsTrue(story.TryStartNextDay());
        }
        Assert.AreEqual(5,story.Settlements.Count);
        Assert.IsTrue(story.Settlements.All(s => s.Delivered));
    }

    [Test]
    public void NewTargetRouteConnectsAll128StreetNodesToGroveGate()
    {
        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var map = Object.FindFirstObjectByType<VillageWayfinding>();
        T Read<T>(string name) => (T)typeof(VillageWayfinding)
            .GetField(name, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(map);
        var nodes=Read<Vector3[]>("points");
        var edges=Read<int[]>("edges");
        Vector3 gate=map.transform.InverseTransformPoint(BambooHarvest.PathAnchor);
        var path=VillageWayfinding.SolveApproach(nodes,edges,gate,out var entrance);
        Assert.Less((gate-entrance).magnitude,1f);
        for (int node=0;node<nodes.Length;node++)
        {
            int at=node;
            for (int count=0;path.next[at]>=0;count++)
            {
                Assert.Less(count,nodes.Length);
                Assert.Less(path.distance[path.next[at]],path.distance[at]);
                at=path.next[at];
            }
            Assert.AreEqual(entrance,nodes[at]);
        }
    }
}
