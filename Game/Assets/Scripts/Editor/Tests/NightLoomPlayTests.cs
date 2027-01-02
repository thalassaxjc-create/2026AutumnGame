using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// Play the second curtain at its two actual stations in the workshop.
/// Only the morning, earlier curtain and raw stock are arranged. Both rounds
/// use real input, their own clocks and normal station settlement.
public sealed class NightLoomPlayTests
{
    const string Practice = WorkshopPracticeMode.PreferenceKey;
    const string Preview = "BambooHarvest.StartPreview";
    const string RestorePrefix = "NightLoomPlayTests.Restore.";
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object Field(object target, string name) => target.GetType().GetField(name, Fields).GetValue(target);
    static object Property(object target, string name) => target.GetType().GetProperty(name, Fields).GetValue(target);
    static void SetOrder(WorkshopOrder value) => typeof(WorkshopOrder).GetProperty("Current").SetValue(null, value);
    InputSettings.BackgroundBehavior background;
    InputSettings.EditorInputBehaviorInPlayMode editor;
    Keyboard keyboard;
    bool restore;
    Action pump;

    static void SetPreference(string key)
    {
        if (SessionState.GetString(RestorePrefix + key, "") == "")
            SessionState.SetString(RestorePrefix + key, SessionState.GetBool(key, false).ToString());
        SessionState.SetBool(key, false);
    }

    [UnityTearDown]
    public IEnumerator Reset()
    {
        try
        {
            if (pump != null) InputSystem.onBeforeUpdate -= pump;
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (restore)
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
                SetOrder(null);
            }
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
        finally
        {
            foreach (string key in new[] { Practice, Preview })
            {
                if (!bool.TryParse(SessionState.GetString(RestorePrefix + key, ""), out bool old)) continue;
                SessionState.SetBool(key, old);
                SessionState.EraseString(RestorePrefix + key);
            }
        }
    }

    [UnityTest]
    public IEnumerator SecondCurtainRegripsRealHoldsAndSettlesEachWorkstationOnce()
    {
        SetPreference(Practice);
        SetPreference(Preview);
        EditorSceneManager.OpenScene(SceneTransitionState.WorkshopScenePath);
        yield return new EnterPlayMode();
        yield return null;
        // Captured references and result callbacks must be created after the
        // runner's domain reload when entering Play Mode.
        yield return ExerciseWorkstations();
    }

    IEnumerator ExerciseWorkstations()
    {
        Assert.IsTrue(Application.isPlaying);
        Assert.IsNotNull(InputSystem.settings, "进入工坊后应具备键盘输入配置");
        Assert.That(WorkshopOrder.Current, Is.Null);
        Assert.That(WorkshopPracticeMode.Enabled, Is.False);
        background = InputSystem.settings.backgroundBehavior;
        editor = InputSystem.settings.editorInputBehaviorInPlayMode;
        restore = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();

        WorkshopInventory.StartFirstDay();
        var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
        Assert.IsNotNull(settings, "正式工坊订单配置");
        var order = new WorkshopOrder(settings);
        order.CompleteOpening();
        order.CloseIntroduction(WorkshopOrder.Phase.Village);
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.AdvanceTime(order.MinutesUntilClose);
        Assert.That(order.TryStartNextDay(), Is.True);
        order.CloseIntroduction(WorkshopOrder.Phase.Home);
        order.ReadOrder();
        order.CloseComputer();
        order.SetClockSpeed(WorkshopOrder.ClockSpeed.Paused);
        WorkshopOrderTests.WeaveCurtain(order, WeavingMinigameController.WeavingGrade.A);
        WorkshopOrderTests.LacquerCurtain(order, LacquerMinigameController.LacquerGrade.A);
        typeof(WorkshopOrderTests).GetMethod("CompleteBamboo", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { order, false });
        SetOrder(order);
        Assert.That(order.ShortWeave && order.ShortCoat, Is.True);
        var player = Object.FindFirstObjectByType<PlayerController>();
        var weaving = Object.FindFirstObjectByType<WeavingStationTrigger>();
        var lacquer = Object.FindFirstObjectByType<LacquerStationTrigger>();
        Assert.IsTrue(player && weaving && lacquer, "工坊应包含主角、编帘台和刷漆台");
        var loom = weaving.GetComponent<WeavingMinigameController>();
        var paint = lacquer.GetComponent<LacquerMinigameController>();
        Assert.IsTrue(loom && paint, "工位必须使用正式编帘和刷漆控制器");
        int woven = 0, coated = 0;
        WeavingMinigameController.WeavingResult row = default;
        LacquerMinigameController.LacquerResult coat = default;
        loom.Completed += result => { woven++; row = result; };
        paint.Completed += result => { coated++; coat = result; };
        int start = order.ElapsedGameMinutes;
        var stock = (WorkshopInventory.TotalThreads, order.WovenCurtains, order.LacqueredCurtains);
        Assert.That(stock, Is.EqualTo((100, 0, 1)));

        yield return Approach(player, weaving, 0);
        Assert.That(weaving.IsMinigameOpen && !player.enabled, Is.True);
        yield return PlayRound(loom, () => {
            Assert.That((woven, WorkshopInventory.TotalThreads, order.WovenCurtains, order.ElapsedGameMinutes),
                Is.EqualTo((0, 100, 0, start)));
        });
        Assert.That(row.accuracy, Is.GreaterThan(.75f));
        Assert.That((woven, row.consumedThreads, WorkshopInventory.TotalThreads, order.WovenCurtains),
            Is.EqualTo((1, 100, 0, 1)));
        yield return WorkshopOrderSceneTests.AcknowledgeResult();
        Assert.That(!weaving.IsMinigameOpen && player.enabled, Is.True);
        Assert.That(order.ElapsedGameMinutes, Is.EqualTo(start + row.gameMinutes));

        yield return Approach(player, lacquer, .6f);
        Assert.That(lacquer.IsMinigameOpen && !player.enabled, Is.True);
        yield return PlayRound(paint, () => {
            Assert.That((coated, order.LacqueredCurtains, order.WovenCurtains, order.ElapsedGameMinutes),
                Is.EqualTo((0, 1, 1, start + row.gameMinutes)));
        });
        Assert.That(coat.accuracy, Is.GreaterThan(.75f));
        yield return WorkshopOrderSceneTests.AcknowledgeResult();
        Assert.That(!lacquer.IsMinigameOpen && player.enabled && !GameFlowModalState.IsModalOpen, Is.True);
        Assert.That((woven, coated, WorkshopInventory.TotalThreads, order.WovenCurtains, order.LacqueredCurtains),
            Is.EqualTo((1, 1, 0, 0, 2)));
        Assert.That(order.ElapsedGameMinutes, Is.EqualTo(start + row.gameMinutes + coat.gameMinutes));
        Debug.Log($"[NightLoom] 编帘 {row.grade} {row.accuracy:P1}，刷漆 {coat.grade} {coat.accuracy:P1}。");
    }

    IEnumerator Approach(PlayerController player, MonoBehaviour station, float z)
    {
        var bounds = station.GetComponent<BoxCollider>().bounds;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(bounds.center.x, bounds.min.y + .18f, bounds.center.z + z);
        body.enabled = true;
        Physics.SyncTransforms();
        yield return Until(() => Field(station, "playerInRange") != null && !GameFlowModalState.IsInteractionBlocked &&
            !SceneTransitionState.IsLocked, station.name);
        yield return Press(Key.E);
    }

    static IEnumerator Until(Func<bool> condition, string description, int timeout = 20)
    {
        double deadline = EditorApplication.timeSinceStartup + timeout;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > deadline) Assert.Fail("等待超时 " + description);
            yield return null;
        }
    }

    IEnumerator State(params Key[] keys)
    {
        int frame = -1;
        void Queue()
        {
            if (frame >= 0 || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            frame = Time.frameCount;
        }
        InputSystem.onBeforeUpdate += Queue;
        try { yield return Until(() => frame >= 0 && Time.frameCount > frame, "键盘事件"); }
        finally { InputSystem.onBeforeUpdate -= Queue; }
    }

    IEnumerator Press(Key key)
    {
        yield return State(key);
        yield return State();
    }

    static Key[] Grip(int mask) => mask switch
    {
        3 => new[] { Key.F, Key.J }, 2 => new[] { Key.J }, 1 => new[] { Key.F }, _ => Array.Empty<Key>()
    };

    // Render the real workbench with the suite's hidden camera. Do this only
    // before the clock starts, while it is frozen, or after the reveal ends.
    static void Capture(MonoBehaviour controller, string label)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var canvas = ((GameObject)Field(controller, "canvasRoot")).GetComponent<Canvas>();
        var render = typeof(WorkshopOrderSceneTests).GetMethod("CaptureCanvas",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        try
        {
            Canvas.ForceUpdateCanvases();
            float scale = (1600f / 1920f) / Mathf.Max(.01f, canvas.scaleFactor);
            render.Invoke(null, new object[] { canvas, image, scale });
            string craft = controller is WeavingMinigameController ? "loom" : "lacquer";
            string directory = Path.Combine("Logs", "BambooHarvest");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, $"desktop-night-{craft}-{label}.png"), image.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(image); }
    }

    IEnumerator PlayRound(MonoBehaviour controller, Action assertPending)
    {
        bool weave = controller is WeavingMinigameController;
        object work = weave ? Field(controller, "table") : controller;
        object pause = Field(work, "pause");
        object controls = Field(pause, "controls");
        object hands = Field(work, "hands");
        bool Paused() => (bool)Property(pause, "Active");
        int HeldHands()
        {
            if (weave) return (bool)Property(work, "Pulling") ? 1 : 0;
            int count = 0;
            foreach (object mark in (IList)Field(work, "activeMarks"))
                if ((bool)Field(mark, "holding")) count++;
            return count;
        }
        float Clock() => (float)(weave ? Property(work, "Clock") : Field(work, "songTime"));
        bool In(string phase) => Field(controller, "phase").ToString() == phase;
        var shortcut = (UnityEngine.UI.Text)(weave ? Field(Field(work, "view"), "exit") : Field(work, "leaveLabel"));
        var edges = new List<(float time, int mask)>();
        foreach (object item in (IList)Field(controller, "schedule"))
        {
            float start = (float)Field(item, weave ? "beat" : "targetTime");
            float end = weave ? start + (float)Field(item, "pullSeconds") : (float)Field(item, "endTime");
            int key = weave ? Convert.ToInt32(Field(item, "kind")) : 1 << Convert.ToInt32(Field(item, "color"));
            edges.Add((start, key));
            edges.Add((end > start ? end + .01f : start + .05f, -key));
        }
        edges.Sort((a, b) => a.time.CompareTo(b.time));
        int next = 0, mask = 0;
        bool stopAtHold = true;
        // Send only keys already due, even on a slow batch frame. The timestamps
        // are delivered through the Input System, never into a judgement method.
        pump = () =>
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic || !In("Playing") || Paused()) return;
            if (stopAtHold && HeldHands() == (weave ? 1 : 2))
            {
                stopAtHold = false;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                return;
            }
            double origin = (double)Field(hands, "inputZero");
            double now = Time.realtimeSinceStartupAsDouble;
            while (next < edges.Count && origin + edges[next].time <= now)
            {
                float t = edges[next].time;
                do
                {
                    int action = edges[next++].mask;
                    mask = action > 0 ? mask | action : mask & ~(-action);
                } while (next < edges.Count && edges[next].time == t);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Grip(mask)), origin + t);
            }
        };
        InputSystem.onBeforeUpdate += pump;
        try
        {
            Capture(controller, "ready");
            yield return Press(Key.Space);
            yield return Until(() => Paused() || In("Result"), "工序中途暂停", 100);
            Assert.That(Paused() && !stopAtHold, Is.True, "长按时 Esc 应保留工件");
            Assert.IsFalse(shortcut.enabled, "搁手时不能同时提示 Esc 暂停和继续");
            int needed = (int)Property(controls, "Required");
            Assert.That(needed, Is.EqualTo(mask));
            if (weave) Assert.That(needed, Is.InRange(1, 2));
            else Assert.That(needed, Is.EqualTo(3), "双色长条要接回双笔");
            float at = Clock();
            yield return State();
            Capture(controller, "pause");
            yield return Press(Key.Enter);
            Assert.That(Paused(), Is.True, "点按确认不能提前收工");
            yield return WorkshopOrderSceneTests.PointerTap("续作");
            yield return Until(() => !(bool)Property(controls, "Counting") ||
                (float)Property(controls, "Remaining") <= 0, "接手倒数");
            Assert.That(Paused(), Is.True, "还没接住，工件应停在原处");
            Assert.That((bool)Property(controls, "Counting"), Is.True);
            Assert.IsFalse(shortcut.enabled, "等候接手期间仍应隐藏暂停提示");
            Capture(controller, "regrip");
            yield return State(Grip(needed == 1 ? 2 : 1));
            Assert.That(Paused(), Is.True, "手别不对或少接一笔，不得恢复");
            Assert.That(Clock(), Is.EqualTo(at));
            assertPending();
            yield return State();
            yield return State(Grip(needed));
            yield return Until(() => !Paused(), "接手长按");
            Assert.IsTrue(shortcut.enabled, "续作后应重新显示暂停提示");
            yield return Until(() => In("Result"), "自然收工", 100);
            Assert.IsFalse(shortcut.enabled, "收工时不再提示暂停");
        }
        finally
        {
            InputSystem.onBeforeUpdate -= pump;
            pump = null;
        }
        yield return State();
        if (weave)
        {
            object view = Field(work, "view");
            yield return Until(() => (float)Field(view, "reveal") >= 1f, "收帘落印");
        }
        else yield return Until(() => (float)Field(work, "revealTime") >= 1.25f, "漆面落印");
        Capture(controller, "result");
    }
}
