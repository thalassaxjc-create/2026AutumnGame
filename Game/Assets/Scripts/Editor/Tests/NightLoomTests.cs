using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

/// The workshop classes are in Assembly-CSharp. Exercise the actual input
/// buffer, pause controls and craft resolution without changing player saves.
public sealed class NightLoomTests
{
    const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static Type Runtime(string name) => typeof(WeavingTablePreview).Assembly.GetType(name, true);
    static object Get(object target, string name) => target.GetType().GetField(name, Instance).GetValue(target);
    static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Instance).SetValue(target, value);
    static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Instance).Invoke(target, args);
    static int Count(object target, string name) => (int)Get(target, name);

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void ChordBoundaryUsesEventTimesAtEveryFramePhase(int hz)
    {
        var keys = Activator.CreateInstance(Runtime("CraftKeyStream"), true);
        var expired = typeof(WeavingTablePreview).GetMethod("ChordTimedOut", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (double delay in new[] { .080, .084, .085, .086 })
        for (int phase = 0; phase < 12; phase++)
        {
            const double zero = 13531.25;
            double first = zero + 70 + phase / (12.0 * hz);
            Call(keys, "Reset", zero, 0);
            int queued = 0, pressed = 0;
            float stamp = 0;
            for (int frame = 0; frame < 15; frame++)
            {
                double now = zero + 70 + frame / (double)hz;
                if (queued == 0 && first <= now) { Call(keys, "Push", first, 1); queued++; }
                if (queued == 1 && first + delay <= now) { Call(keys, "Push", first + delay, 3); queued++; }
                var args = new object[] { null, 0f };
                while ((bool)Call(keys, "TryPop", args))
                {
                    pressed++;
                    Assert.AreEqual(pressed, Count(args[0], "pressed"));
                    if (pressed == 1) stamp = (float)args[1];
                    else Assert.AreEqual(delay > .085, expired.Invoke(null, new object[] { stamp, args[1] }),
                        $"delay {delay} at {hz} Hz phase {phase}");
                }
            }
            Assert.AreEqual(2, pressed);
        }
    }

    [Test]
    public void PressReleaseAndRepressInOneFrameRemainDistinct()
    {
        var keys = Activator.CreateInstance(Runtime("CraftKeyStream"), true);
        Call(keys, "Reset", 10d, 0);
        Call(keys, "Push", 10.001, 1);
        Call(keys, "Push", 10.012, 0);
        Call(keys, "Push", 10.013, 3);
        Call(keys, "Push", 10.015, 3);
        var args = new object[] { null, 0f };
        foreach (var pair in new[] { (1, 0), (0, 1), (3, 0) })
        {
            Assert.IsTrue((bool)Call(keys, "TryPop", args));
            Assert.AreEqual(pair.Item1, Count(args[0], "pressed"));
            Assert.AreEqual(pair.Item2, Count(args[0], "released"));
        }
        Assert.IsFalse((bool)Call(keys, "TryPop", args));
    }

    [Test]
    public void EscapeSpamCannotFinishAndBothBrushesMustBeRegripped()
    {
        var controls = Activator.CreateInstance(Runtime("CraftPause+Controls"), true);
        Call(controls, "Reset", 3);
        string Tick(bool esc, int held) =>
            Call(controls, "Step", false, esc, false, false, held, .05f).ToString();
        for (int i = 0; i < 10; i++) Assert.AreEqual("Wait", Tick(true, 3));
        Assert.AreEqual("Wait", Tick(true, 0));
        for (int i = 0; i < 40; i++) Assert.AreEqual("Wait", Tick(false, 1));
        Assert.AreEqual("Resume", Tick(false, 3));
    }

    [Test]
    public void EarlyFinishNeedsFreshUninterruptedConfirmation()
    {
        var controls = Activator.CreateInstance(Runtime("CraftPause+Controls"), true);
        Call(controls, "Reset", 0);
        string Tick(bool press, bool down, float elapsed = .0625f) =>
            Call(controls, "Step", false, false, press, down, 0, elapsed).ToString();
        for (int i = 0; i < 40; i++) Assert.AreEqual("Wait", Tick(false, true));
        Assert.AreEqual("Wait", Tick(true, true, 8f));
        Assert.AreEqual("Wait", Tick(false, false));
        for (int i = 0; i < 15; i++) Assert.AreEqual("Wait", Tick(i == 0, true));
        Assert.AreEqual("Finish", Tick(false, true));
    }

    [UnityTearDown]
    public IEnumerator LeaveStage()
    {
        if (Application.isPlaying) yield return new ExitPlayMode();
    }

    [Test]
    public void ShortageHintsFollowStockAndDoNotRerouteFinishedWork()
    {
        var route = Runtime("CraftStationHint").GetMethod("Shortage", BindingFlags.Static | BindingFlags.NonPublic);
        var settings = ScriptableObject.CreateInstance<WorkshopOrderSettings>();
        WorkshopInventory.StartFirstDay();
        try
        {
            var order = new WorkshopOrder(settings);
            string Read(bool paint) => route.Invoke(null, new object[] { order, paint }) as string;
            Assert.IsNull(Read(false));
            order.CompleteOpening();
            order.CloseIntroduction(WorkshopOrder.Phase.Village);
            order.CloseIntroduction(WorkshopOrder.Phase.Home);
            order.ReadOrder();
            order.CloseComputer();
            Assert.That(Read(false), Does.Contain("竹丝").And.Not.Contain("按 E"));
            Assert.That(Read(true), Does.Contain("编好帘").Or.Contain("编帘台"));
            typeof(WorkshopOrderTests).GetMethod("CompleteBamboo", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { order, false });
            Assert.IsNull(Read(false));
            Assert.That(Read(true), Does.Contain("编帘台"));
            Assert.IsTrue(order.Begin(WorkshopOrder.Stage.Weaving));
            order.ConfirmWeaving(new WeavingMinigameController.WeavingResult { gameMinutes = 60 });
            Assert.IsNull(Read(false));
            WorkshopOrderTests.LacquerCurtain(order, LacquerMinigameController.LacquerGrade.A);
            Assert.IsNull(Read(true));
        }
        finally
        {
            WorkshopInventory.StartFirstDay();
            UnityEngine.Object.DestroyImmediate(settings);
        }
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(144)]
    public void PaintSweepAndInputShareTheClockBetweenAudioBlocks(int hz)
    {
        var keys = Activator.CreateInstance(Runtime("CraftKeyStream"), true);
        const double origin = 1457;
        Call(keys, "Reset", origin, 0);
        float previous = 0;
        for (int frame = 1; frame <= hz * 2; frame++)
        {
            double elapsed = frame / (double)hz;
            float dsp = (float)(Math.Floor(elapsed * 48000 / 1024) * 1024 / 48000);
            float at = (float)Call(keys, "FollowAudio", origin + elapsed, dsp, 1f / hz);
            Assert.That(at - previous, Is.InRange(.80f / hz, 1.20f / hz), "扫线不跟音频缓冲区跳格");
            Call(keys, "Push", origin + elapsed, frame % 2);
            object[] args = { null, 0f };
            Assert.IsTrue((bool)Call(keys, "TryPop", args));
            Assert.That((float)args[1], Is.EqualTo(at).Within(.0001f));
            previous = at;
        }
        Assert.That((float)Call(keys, "FollowAudio", origin + 3, 8f, 1f / hz), Is.EqualTo(8f));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void WetPaperWaitsForFirstLiftThenNeedsBothHands(bool repair)
    {
        var trough = Activator.CreateInstance(Runtime("PaperBalance"), true);
        object Read(string name) => trough.GetType().GetProperty(name, Instance).GetValue(trough);
        void Step(int hand) => Call(trough, "Advance", 1f / 30, hand, repair);
        Call(trough, "Reset");
        for (int i=0; i<90; i++) Step(0);
        Assert.IsFalse((bool)Read("Started"));
        Assert.AreEqual(0f, Read("TimeInWater"));
        Call(trough, "Lift", -.62f);
        for (int i=0; i<900; i++) Step(0);
        Assert.Less((float)Read("Filled"), 1f, "只扶平一次，不能自动铺满");
        Call(trough, "Reset");
        int sides = 0;
        for (int i=0; i<120 && (float)Read("Filled") < 1f; i++)
        {
            float tilt = (float)Read("Lean");
            int direction = tilt > .07f ? -1 : tilt < -.07f ? 1 : 0;
            sides |= direction < 0 ? 1 : direction > 0 ? 2 : 0;
            for (int frame = 0; frame < 3; frame++) Step(direction);
        }
        Assert.AreEqual(1f, Read("Filled"));
        Assert.AreEqual(3, sides);
    }

    [UnityTest]
    public IEnumerator LacquerRingMatchesKeyDownAndConsumesWrongColourOnce()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        yield return new EnterPlayMode();
        new GameObject("LacquerMinigameCanvas", typeof(RectTransform), typeof(Canvas));
        var paint = new GameObject("Coat").AddComponent<LacquerMinigameController>();
        foreach (var (offset, wrong, expected) in new[]
                 { (-.20f,false,"偏早"), (.08f,false,"完美"), (.26f,false,"偏晚"), (0f,true,"漏漆 · 错色") })
        {
            paint.Open(paint.Close);
            Call(paint, "StartRound");
            var marks = (IList)Get(paint, "schedule");
            var first = marks[0];
            int hand = Get(first, "color").ToString() == "Red" ? 1 : 2;
            float beat = (float)Get(first, "targetTime");
            Set(paint, "songTime", beat + offset);
            Call(paint, "PaintInput", 0, 0, 0, true);
            object dot = Get(((IList)Get(paint, "activeMarks"))[0], "graphic");
            Assert.IsTrue((bool)Get(dot, "inWindow"));
            Assert.AreEqual(Math.Abs(offset) < .1f, Get(dot, "onBeat"));
            int key = wrong ? 3 ^ hand : hand;
            Call(paint, "PaintInput", key, key, 0, false);
            object side = ((IList)Get(paint, "feedback"))[hand-1];
            Assert.AreEqual(expected, ((UnityEngine.UI.Text)Get(side, "label")).text);
            if (wrong) Call(paint, "PaintInput", hand, hand, key, false);
            Assert.AreEqual(1, Count(paint, "judgedCount"));
            Assert.AreEqual(wrong ? 1 : 0, Count(paint, "missCount"));
            paint.Close();
        }
    }

    [UnityTest]
    public IEnumerator WetCorrectionsWorkBeforeLiftingAndTrialPullsLeadToKnots()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        yield return new EnterPlayMode();
        new GameObject("WeavingMinigameCanvas", typeof(RectTransform), typeof(Canvas));
        var weaving = new GameObject("Weave").AddComponent<WeavingMinigameController>();
        weaving.Open(weaving.Close, 4);
        var rows = (IList)Get(weaving, "schedule");
        int edges = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            float pull = (float)Get(rows[i], "pullSeconds");
            if (pull <= 0) continue;
            Assert.That(i + 1, Is.LessThan(rows.Count));
            Assert.AreEqual("Both", Get(rows[i + 1], "kind").ToString());
            Assert.IsTrue((bool)Get(rows[i + 1], "sustain"));
            Assert.Less((float)Get(rows[i], "beat") + pull + .12f, (float)Get(rows[i + 1], "beat"));
            edges++;
        }
        Assert.Greater(edges, 1);
        weaving.Close();

        new GameObject("LacquerMinigameCanvas", typeof(RectTransform), typeof(Canvas));
        var paint = new GameObject("Coat").AddComponent<LacquerMinigameController>();
        foreach (int day in new[] { 2, 3 })
        {
            paint.Open(paint.Close, day, true);
            Call(paint, "StartRound");
            var marks = (IList)Get(paint, "schedule");
            object stroke = null;
            foreach (object candidate in marks)
            {
                if ((bool)Get(candidate, "paired") != (day == 3)) continue;
                if ((float)Get(candidate, "endTime") - (float)Get(candidate, "targetTime") < .78f) continue;
                stroke = candidate;
                break;
            }
            Assert.NotNull(stroke);
            int hand = Get(stroke, "color").ToString() == "Red" ? 1 : 2;
            float start = (float)Get(stroke, "targetTime"), end = (float)Get(stroke, "endTime");
            float timing = (float)stroke.GetType().GetProperty("Tolerance").GetValue(stroke);
            Set(paint, "songTime", start + (day == 2 ? .205f * timing : 0));
            Call(paint, "PaintInput", hand, hand, 0, false);
            var active = (IList)Get(paint, "activeMarks");
            foreach (object brush in active)
                if ((bool)Get(brush, "holding"))
                    Assert.AreEqual(day == 2 ? "Good" : "Perfect", Get(brush, "startJudgement").ToString());
            Set(paint, "songTime", day == 2 ? (start + end) * .5f : start + .205f * timing);
            Call(paint, "PaintInput", 3 ^ hand, 3, 0, false);
            int smoothed = 0;
            foreach (object brush in active)
                if ((bool)Get(brush, "holding") && Get(brush, "startJudgement").ToString() == "Great") smoothed++;
            Assert.That(smoothed, Is.EqualTo(1));
            int missed = Count(paint, "missCount");
            Call(paint, "PaintInput", 0, 0, 3, false);
            Assert.That(Count(paint, "missCount"), Is.GreaterThan(missed), "匀漆后中途松手仍会断笔");
            paint.Close();
        }
    }

    [UnityTest]
    public IEnumerator PocketRepairsDoNotRestartOrEraseOriginalMisses()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        yield return new EnterPlayMode();
        // The main iterator survives a domain reload. Only create the local
        // functions and callbacks in the new domain, where their owner lives.
        yield return ExerciseRepairs();
    }

    static IEnumerator ExerciseRepairs()
    {
        Assert.IsTrue(Application.isPlaying);
        var canvas = new GameObject("WeavingMinigameCanvas", typeof(RectTransform), typeof(Canvas));
        var weaving = new GameObject("Weave").AddComponent<WeavingMinigameController>();
        int settled = 0;
        WeavingMinigameController.WeavingResult receipt = default;
        weaving.ResultConfirmed += result => { receipt = result; settled++; };
        weaving.Open(weaving.Close);
        Call(weaving, "StartRound");
        var table = canvas.GetComponent<WeavingTablePreview>();
        Assert.IsNotNull(table, "启动后应挂载编帘桌");
        var rows = (IList)Get(weaving, "schedule");
        void Strike(int row, int pressed, int held, float offset = 0)
        {
            float when = (float)Get(rows[row], "beat");
            Set(table, "<Clock>k__BackingField", when + offset);
            Call(table, "Evaluate", pressed, held);
        }
        Strike(0, 2, 2); // wrong hand
        Strike(1, 2, 2);
        Strike(2, 1, 1);
        Strike(2, 2, 3, .080f);
        Assert.That(Count(table, "combo"), Is.EqualTo(2));
        Assert.IsTrue((bool)Call(table, "CanSetKnot", 2));
        int raw = Count(table, "score");
        Strike(2, 0, 3, .270f);
        Strike(2, 0, 3, .330f);
        Assert.AreEqual(raw + 65, Count(table, "score"), "one repair only");
        Assert.IsTrue((bool)Get(rows[0], "mended"));
        Assert.Less(Count(rows[0], "points"), 0);
        Assert.AreEqual(2, Count(table, "best"));
        Call(weaving, "OnApplicationFocus", false);
        yield return null;
        Assert.AreEqual(0, settled);
        Assert.AreEqual(3, Count(table, "<Next>k__BackingField"));
        Call(weaving, "FinishRound");
        Call(weaving, "FinishRound");
        Assert.AreEqual(1, settled);
        Assert.Greater(receipt.missCount, 0);
        weaving.Close();

        new GameObject("LacquerMinigameCanvas", typeof(RectTransform), typeof(Canvas));
        var paint = new GameObject("Coat").AddComponent<LacquerMinigameController>();
        settled = 0;
        paint.ResultConfirmed += _ => settled++;
        paint.Open(paint.Close);
        Call(paint, "StartRound");
        var marks = (IList)Get(paint, "schedule");
        object stroke = null;
        foreach (var mark in marks)
            if ((float)Get(mark, "endTime") > 0f) { stroke = mark; break; }
        Assert.IsNotNull(stroke);
        int hand = Get(stroke, "color").ToString() == "Red" ? 1 : 2;
        void StrokeAt(float time, int press, int held, int released)
        {
            Set(paint, "songTime", time);
            Call(paint, "PaintInput", press, held, released, false);
        }
        float start = (float)Get(stroke, "targetTime"), end = (float)Get(stroke, "endTime");
        StrokeAt(start, hand, hand, 0);
        int marksBefore = Count(paint, "missCount");
        StrokeAt(end, 0, hand, 0);
        int unpatched = Count(paint, "score");
        StrokeAt(end + .060f, 0, 0, hand);
        StrokeAt(end + .080f, 0, 0, hand);
        Assert.AreEqual(1, Count(paint, "mended"));
        Assert.AreEqual(unpatched + 65, Count(paint, "score"));
        Assert.GreaterOrEqual(Count(paint, "missCount"), marksBefore);
        Call(paint, "OnApplicationFocus", false);
        yield return null;
        Assert.AreEqual(0, settled);
        Call(paint, "FinishRound");
        Call(paint, "FinishRound");
        Assert.AreEqual(1, settled);
        paint.Close();
    }
}
