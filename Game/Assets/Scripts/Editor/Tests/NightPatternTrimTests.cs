using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class NightPatternTrimTests
{
    WorkshopOrderSettings settings;

    [TearDown]
    public void TearDown()
    {
        if (settings != null)
        {
            Object.DestroyImmediate(settings);
            WorkshopInventory.StartFirstDay();
        }
    }

    WorkshopOrder AtDay(int day)
    {
        WorkshopInventory.StartFirstDay();
        settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        var order = new WorkshopOrder(settings);
        while (order.Days < day)
        {
            order.AdvanceTime(order.MinutesUntilClose);
            Assert.True(order.TryStartNextDay());
        }
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        if (day < 5)
        {
            order.OpenComputer();
            order.ReadOrder();
            order.CloseComputer();
        }
        return order;
    }

    [Test]
    public void CatalogLeavesSamplesOpenAndCountsFinishedUndeliveredCurtains()
    {
        var order = AtDay(2);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        var other = new CurtainFinishPlan(order, CurtainPatternKind.DoubleThread);
        Assert.True(other.Allowed && other.NeedsConsent);
        Assert.True(order.TrySelectPattern(CurtainPatternKind.DoubleThread));
        Assert.True(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.DarkBrown).NeedsConsent);
        Assert.AreEqual(1, order.PlainCurtains);
        Assert.True(new CurtainFinishPlan(order, CurtainPatternKind.Turtle).Wanted);
        Assert.True(order.TrySelectPattern(CurtainPatternKind.Turtle));
        WorkshopPatternOrderTests.WeavePattern(order.PatternDraft);
        Assert.True(order.TryConfirmPattern());
        var stocked = new CurtainFinishPlan(order, CurtainPatternKind.Turtle);
        Assert.False(stocked.Wanted);
        Assert.AreEqual("已备好", stocked.Label);
        Assert.True(stocked.NeedsConsent);
        Assert.True(new CurtainFinishPlan(order, CurtainPatternKind.SingleThread).Wanted);
        Assert.True(order.Submit());
        Assert.AreEqual("已交", new CurtainFinishPlan(order, CurtainPatternKind.Turtle).Label);
    }

    [Test]
    public void EdgesAllowEitherCommissionFirstAndDoNotAskForAnUnsubmittedCopy()
    {
        var order = AtDay(3);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        var offOrder = new CurtainFinishPlan(order, edge: CurtainEdgeStyle.LacquerRusset);
        Assert.True(offOrder.Allowed && offOrder.NeedsConsent);
        Assert.NotNull(order.OpenTrimDraft(CurtainEdgeStyle.LacquerRusset));
        Assert.True(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.DarkBrown).Wanted);
        var draft = order.OpenTrimDraft(CurtainEdgeStyle.DarkBrown);
        RollAll(draft, 60);
        Assert.True(order.TryConfirmVermilionTrim());
        Assert.True(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.DarkBrown).NeedsConsent);
        Assert.True(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.VermilionJade).Wanted);
        Assert.True(order.Submit());
        Assert.AreEqual("已交", new CurtainFinishPlan(order, edge: CurtainEdgeStyle.DarkBrown).Label);
    }

    [Test]
    public void ReturnedCurtainsAreReservedForTheCorrectOperation()
    {
        var order = AtDay(4);
        Assert.True(order.TryFinishThreadRepair());
        Assert.False(new CurtainFinishPlan(order, CurtainPatternKind.Turtle).Allowed);
        Assert.True(new CurtainFinishPlan(order, CurtainPatternKind.TiedFlower).Wanted);
        Assert.True(order.TrySelectPattern(CurtainPatternKind.TiedFlower));
        WorkshopPatternOrderTests.WeavePattern(order.PatternDraft);
        Assert.True(order.TryConfirmPattern());
        Assert.True(order.Submit());
        Assert.True(order.TryFinishWarpRepair());
        Assert.False(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.DarkBrown).Allowed);
        Assert.True(new CurtainFinishPlan(order, edge: CurtainEdgeStyle.VermilionJade).Wanted);
    }

    [Test]
    public void AilinLessonKeepsOneChoiceWhilePracticeIsUnrestricted()
    {
        var order = AtDay(5);
        Assert.True(order.PrepareAilinLesson());
        Assert.True(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Scrape));
        Assert.True(order.CompleteLessonPass(WorkshopOrder.LessonBeat.Weave));
        foreach (var kind in CurtainPatternDesign.Choices)
        {
            var lesson = new CurtainFinishPlan(order, kind);
            Assert.AreEqual(kind == order.AilinPattern, lesson.Allowed);
            Assert.AreEqual(lesson.Allowed, lesson.Wanted);
            var practice = new CurtainFinishPlan(null, kind);
            Assert.True(practice.Allowed && !practice.NeedsConsent);
        }
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(144)]
    public void BothDayTwoPatternsReadTheSameWayAcrossFrameRates(int fps)
    {
        foreach (var kind in new[] { CurtainPatternKind.SingleThread, CurtainPatternKind.Turtle })
        {
            var draft = new CurtainPatternDraft(kind);
            float[] duration = new float[CurtainPatternDraft.RowCount];
            for (int row = 0; row < duration.Length; ++row)
            {
                int forward = row == 1 ? -1 : 1;
                Assert.AreEqual(forward, draft.Forward);
                while (draft.CompletedRows == row && duration[row] < 8f)
                {
                    int index = draft.CheckedCrossings(row);
                    bool under = index < CurtainPatternDraft.CrossingsPerRow && draft.GoesUnder(row, index);
                    Assert.True(draft.MoveShuttle(forward, 1f / fps, under));
                    duration[row] += 1f / fps;
                }
                Assert.AreEqual(row + 1, draft.CompletedRows);
            }
            Assert.AreEqual(100, draft.Score);
            Assert.Less(duration[2], duration[0]);
            Assert.AreEqual(0, draft.Forward);
        }
    }

    [Test]
    public void AilinNeedsHelpOnTheReturnRunThenRemembersTheLastPass()
    {
        var draft = new CurtainPatternDraft(CurtainPatternKind.TiedFlower);
        for (int frame = 0; frame < 500 && draft.CompletedRows == 0; ++frame)
            draft.MoveShuttle(1, .02f, draft.GoesUnder(0, Mathf.Min(3, draft.CheckedCrossings(0))));
        Assert.AreEqual(1, draft.CompletedRows);
        for (int row = 1; row <= 2; ++row)
        for (int crossing = 0; crossing < CurtainPatternDraft.CrossingsPerRow; ++crossing)
        {
            bool first = draft.GoesUnder(0, crossing);
            bool desired = draft.GoesUnder(row, crossing);
            Assert.AreEqual(first, draft.PupilUnder(false, !first));
            Assert.AreEqual(row == 1 ? !desired : desired, draft.PupilUnder(true, !desired));
            Assert.True(draft.TeachCrossing(draft.PupilUnder(true, desired)));
        }
        Assert.True(draft.CanConfirm);
        Assert.AreEqual(100, draft.Score);
    }

    [TestCase(2)]
    [TestCase(3)]
    public void OffOrderPreviewAndDoubleClickNeverConsumeTheLastBlank(int day)
    {
        var order = AtDay(day);
        WorkshopOrderTests.CompleteBaseCurtain(order);
        var root = new GameObject("选样保护", typeof(RectTransform));
        try
        {
            if (day == 2)
            {
                Assert.True(order.TrySelectPattern(CurtainPatternKind.DoubleThread));
                WorkshopPatternOrderTests.WeavePattern(order.PatternDraft);
                var view = root.AddComponent<CurtainPatternView>();
                view.Open(order, null);
                view.Select(CurtainPatternKind.DoubleThread);
            }
            else
            {
                RollAll(order.OpenTrimDraft(CurtainEdgeStyle.PaleBamboo), 60);
                var view = root.AddComponent<VermilionTrimView>();
                view.Open(order, null);
                view.Select(CurtainEdgeStyle.PaleBamboo);
            }
            int before = order.ElapsedGameMinutes;
            Button confirm = Find(day == 2 ? "预览纹样" : "确认包边");
            Assert.True(confirm.interactable);
            confirm.onClick.Invoke();
            Assert.AreEqual("另做一张", confirm.GetComponentInChildren<Text>().text);
            confirm.onClick.Invoke();
            Find("返回选样").onClick.Invoke();
            Assert.AreEqual(1, order.PlainCurtains);
            Assert.Zero(order.FinishedCurtains);
            Assert.AreEqual(before, order.ElapsedGameMinutes);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        Button Find(string label)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>())
                if (button.name == label) return button;
            Assert.Fail(label + " 按钮应可用");
            return null;
        }
    }

    [Test]
    public void WrongLayerSlowsNearThreadAndRewindPicksOnlyThisKnot()
    {
        var draft = new CurtainPatternDraft(CurtainPatternKind.Turtle);
        for (int i = 0; i < 160 && draft.Shuttle.x < .37f; ++i) draft.MoveShuttle(1, .02f, false);
        Assert.Less(draft.ForwardSpeed(false), draft.ForwardSpeed(true));
        for (int i = 0; i < 60 && draft.Shuttle.x < .42f; ++i) draft.MoveShuttle(1, .02f, false);
        Assert.True(draft.MissedLast);
        draft = CurtainPatternDraft.RestoreSnapshot(draft.CaptureSnapshot());
        Assert.True(draft.MissedLast);
        for (int i = 0; i < 60 && draft.Shuttle.x > .37f; ++i) draft.MoveShuttle(-1, .02f, true);
        Assert.False(draft.MissedLast);
        Assert.AreEqual(1, draft.CheckedCrossings(0));
        Assert.AreEqual(5, draft.ThreadingScore);
        for (int i = 0; i < 60 && draft.Shuttle.x < .42f; ++i) draft.MoveShuttle(1, .02f, true);
        Assert.AreEqual(10, draft.ThreadingScore);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(144)]
    public void KeyboardRequiresDirectionAndPressureAtEveryFold(int fps)
    {
        var draft = new VermilionTrimDraft();
        for (int frame = 0; frame < fps * 2; ++frame)
            draft.RollWithKeys(1, true, 1f / fps);
        Assert.AreEqual(0, draft.LaidSteps);
        for (int frame = 0; frame < fps * 2; ++frame)
            draft.RollWithKeys(0, false, 1f / fps);
        Assert.True(draft.Turning);
        Assert.AreEqual(VermilionTrimDraft.SectionsPerSide, draft.LaidSteps);
        RollAll(draft, fps);
        Assert.AreEqual(4, draft.SealedCorners);
        Assert.False(draft.Held);
    }

    static void RollAll(VermilionTrimDraft draft, int fps)
    {
        for (int frame = 0; frame < fps * 9 && !draft.Complete; ++frame)
            draft.RollWithKeys(draft.Turning ? -1 : draft.ActiveSide, draft.Turning, 1f / fps);
        Assert.True(draft.Complete);
    }

    [Test]
    public void PressedCornerAndFreehandTraceMeetAtTheSameCheckpoint()
    {
        var pressed = new VermilionTrimDraft();
        Assert.True(pressed.TryGrip(pressed.Front));
        Assert.True(pressed.Drag(VermilionTrimDraft.EdgePosition(0, 1f)));
        var traced = VermilionTrimDraft.RestoreSnapshot(pressed.CaptureSnapshot());
        Assert.True(traced.TryGrip(traced.Front));
        while (traced.Turning)
            Assert.True(traced.Drag(VermilionTrimDraft.GuidePoint(traced.LaidSteps + 1)));
        for (int i = 0; i < 14; ++i) pressed.PressFold(1f / 60);
        Assert.False(pressed.Pressing);
        for (int i = 0; i < 60; ++i) pressed.PressFold(1f / 60);
        Assert.False(pressed.Held);
        Assert.AreEqual(traced.Front, pressed.Front);
        Assert.AreEqual(1, pressed.SealedCorners);
        Assert.True(pressed.TryGrip(pressed.Front));
        Assert.True(pressed.Drag(VermilionTrimDraft.GuidePoint(pressed.LaidSteps + 1)));
    }

    [Test]
    public void JumpToNextSideCannotAddAStitchButTwoShortSweepsCanTurnEachFold()
    {
        var draft = new VermilionTrimDraft();
        for (int side = 0; side < VermilionTrimDraft.SideCount; side++)
        {
            if (!draft.Held) Assert.True(draft.TryGrip(draft.Front));
            Assert.True(draft.Drag(VermilionTrimDraft.EdgePosition(side, 1f)));
            int cornerStart = side * VermilionTrimDraft.StepsPerSide + VermilionTrimDraft.SectionsPerSide;
            Assert.AreEqual(cornerStart, draft.LaidSteps);
            Assert.False(draft.Drag(VermilionTrimDraft.EdgePosition((side + 1) % VermilionTrimDraft.SideCount, .25f)));
            Assert.False(draft.Held);
            Assert.AreEqual(cornerStart, draft.LaidSteps);
            Assert.True(draft.TryGrip(draft.Front));
            Assert.True(draft.Drag(VermilionTrimDraft.CornerPosition(side, .5f)));
            Assert.True(draft.Drag(VermilionTrimDraft.CornerPosition(side, 1f)));
            Assert.AreEqual(side + 1, draft.SealedCorners);
        }
        Assert.True(draft.Complete);
    }

    [Test]
    public void RollerSlipPreservesWorkAndCancelsPressureOnLoad()
    {
        var draft = new VermilionTrimDraft();
        Assert.True(draft.TryGrip(draft.Front));
        Assert.True(draft.Drag(VermilionTrimDraft.EdgePosition(0, 1f)));
        Assert.False(draft.Drag(VermilionTrimDraft.EdgePosition(1, .6f)));
        Assert.AreEqual(VermilionTrimDraft.SectionsPerSide, draft.LaidSteps);
        Assert.False(draft.Held);
        Assert.True(draft.TryGrip(draft.Front));
        for (int i = 0; i < 5; ++i) draft.PressFold(.1f);
        Assert.True(draft.Pressing);
        var loaded = VermilionTrimDraft.RestoreSnapshot(draft.CaptureSnapshot());
        Assert.AreEqual(draft.LaidSteps, loaded.LaidSteps);
        Assert.False(loaded.Pressing);
        Assert.False(loaded.Held);
        Assert.AreEqual(loaded.Front, loaded.Roller);
    }
}
