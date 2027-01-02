using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;
using HandworkStep = BambooCraftProgress.Step;

public sealed partial class WorkshopOrderSceneTests
{
    // Play the same four stations as a player. Read the live workpiece for aiming
    // and diagnostics only. All progress is made by BambooWorkbench.Update.
    static IEnumerator PlayBambooByHand(BambooWorkbench workbench, Keyboard keyboard, Mouse mouse)
    {
        Assert.That(workbench && workbench.IsOpen, Is.True, "请先在篾竹台按 E");
        var order = WorkshopOrder.Current;
        var craft = workbench.Progress;
        var view = workbench.View;
        string batch = $"D{order.Days}-{order.CurrentSheetNumber}";
        bool evidence = order.Days == 1 && order.DeliveredCount == 0;
        double start = EditorApplication.timeSinceStartup;
        int nicks = 0, pulls = 0, frays = 0, sweeps = 0;
        int goodBefore = craft.ThreadCount, scrapBefore = craft.DefectiveThreadCount;
        Assert.That(craft.Stage, Is.EqualTo(HandworkStep.PlaceBamboo), batch);
        Assert.That(GreenBambooBag.Count, Is.EqualTo(1), batch);
        Assert.That(craft.UpgradedKnife || craft.HasDrawingComb, Is.False, batch + " 普通工具");

        string State() =>
            $"[NightHandwork] {batch} frame={Time.frameCount} step={craft.Stage} " +
            $"open={workbench && workbench.IsOpen} transition={workbench && workbench.IsTransitioning} " +
            $"split={craft.LastSplitMiss} scrape={craft.ScrapingRoundsCompleted} cleared={craft.Coverage:P1} " +
            $"gate={craft.GatesCompleted} feed={craft.FeedProgress:P1} " +
            $"draw={craft.DrawingGroupsCompleted} progress={craft.DrawProgress:P1} tension={craft.Tension:F2} " +
            $"space={keyboard.spaceKey.isPressed} mouse={mouse.position.ReadValue()} held={mouse.leftButton.isPressed} " +
            $"screen={Screen.width}x{Screen.height} scale={Time.timeScale:F2} {craft.Message}";

        void Check(string operation, double deadline)
        {
            double now = EditorApplication.timeSinceStartup;
            if (!workbench || !workbench.IsOpen || now > deadline || now > start + 150)
                Assert.Fail(operation + " 中断或超时 " + State());
        }

        IEnumerator Ready(HandworkStep step)
        {
            double deadline = EditorApplication.timeSinceStartup + 15;
            while (craft.Stage != step || workbench.IsTransitioning)
            {
                Check("等工位切换到 " + step, deadline);
                yield return null;
            }
            yield return Frames(1);
            Assert.That(craft.Stage, Is.EqualTo(step), State());
        }

        // The editor test runner can resume less often than Update. Send one
        // device sample per dynamic input update, including releases between taps.
        IEnumerator Operate(string operation, double budget, Func<bool> active, Action queue, Action observe = null)
        {
            double deadline = EditorApplication.timeSinceStartup + budget;
            int sampled = -1;
            void Sample()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic || sampled == Time.frameCount ||
                    !workbench || !workbench.IsOpen || !active()) return;
                sampled = Time.frameCount;
                queue();
            }
            InputSystem.onBeforeUpdate += Sample;
            try
            {
                while (active())
                {
                    Check(operation, deadline);
                    yield return null;
                    observe?.Invoke();
                }
            }
            finally { InputSystem.onBeforeUpdate -= Sample; }
        }

        void Space(bool pressed)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, pressed ? new KeyboardState(Key.Space) : new KeyboardState());
        }

        // Begin with both devices at rest. The workbench is deliberately left
        // on the final receipt, ready for the calling test to close with Esc.
        yield return SetKeys(keyboard);
        yield return SetMouse(mouse, mouse.position.ReadValue(), false);
        yield return Press(keyboard, Key.Space);
        Assert.That(craft.Stage, Is.EqualTo(HandworkStep.Splitting), State());
        Assert.That(GreenBambooBag.Count, Is.Zero, batch + " 放竹只扣一根");
        var surface = view.SurfaceRect;
        Assert.AreEqual(order.ShortWeave,craft.TiedEnd!=0,"只有回到台前做第二张，竹材才会系上红绳");
        bool fromRight=craft.TiedEnd>0;
        if (fromRight && order.Days==1) CaptureHandwork(view,"07-tied");
        for (int sample = 0; sample <= 8; sample++)
            yield return AimSurface(keyboard, mouse, surface, .03f + .94f * (fromRight ? 8-sample : sample) / 8f, .5f);
        Assert.That(craft.CanFinishSplit, Is.True, State());
        // ReadValue outside a dynamic update returns the editor pointer, often (0,0) in batch mode.
        var release = HandworkPoint(surface, fromRight ? .03f : .97f, .5f);
        if (evidence) CaptureHandwork(view, "01-split");
        Canvas.ForceUpdateCanvases();
        yield return SetMouse(mouse, release, false);
        Assert.That(craft.Splits, Is.EqualTo(1), State());

        Assert.AreEqual(order.ShortWeave,craft.CanStack,State());
        int expectedRounds=order.ShortWeave?1:2;
        for (int round = 0; round < expectedRounds; round++)
        {
            yield return Ready(HandworkStep.Scraping);
            var notice = view.transform.Find("WorkbenchFrame/初次剐青");
            if (notice && notice.gameObject.activeInHierarchy)
            {
                if (evidence) CaptureHandwork(view, "02-notice");
                yield return MouseClick(mouse, RectTransformUtility.WorldToScreenPoint(null, notice.position), MouseButton.Left);
                Assert.That(notice.gameObject.activeInHierarchy, Is.False, State());
            }

            // A clean split lets us lay the blade flatter on the second pair.
            // Use the true canvas coordinates even when the batch Game view is tall.
            int[] rows = craft.LayBladeFlat ? new[] { 2, 6, 9 } : new[] { 1, 4, 7, 10 };
            foreach (int row in rows)
            {
                if (craft.Stage != HandworkStep.Scraping) break;
                float y = row / (BambooCraftProgress.Rows - 1f);
                bool reverse = sweeps++ % 2 != 0;
                Canvas.ForceUpdateCanvases();
                Vector2 from = HandworkPoint(surface, reverse ? .99f : .01f, y);
                Vector2 to = HandworkPoint(surface, reverse ? .01f : .99f, y);
                float travel = 0;
                yield return SetMouse(mouse, from, true);
                yield return Operate("剐青", 12,
                    () => travel < 1 && craft.Stage == HandworkStep.Scraping,
                    () =>
                    {
                        travel = Mathf.Min(1, travel + 1.25f * Mathf.Clamp(Time.unscaledDeltaTime, .001f, .08f));
                        mouse.MakeCurrent();
                        var sample = new MouseState { position = Vector2.Lerp(from, to, travel) };
                        InputSystem.QueueStateEvent(mouse, sample.WithButton(MouseButton.Left, true));
                    });
                yield return SetMouse(mouse, to, false);
                if (evidence && sweeps == 2) CaptureHandwork(view, "03-scrape");
            }
            nicks += craft.Damage;
            Assert.That(craft.ScrapingRoundsCompleted, Is.EqualTo(round + 1), State());
        }

        yield return Ready(HandworkStep.GatePassing);
        bool gateShot = false;
        yield return Operate("过剑门", 45, () => craft.Stage == HandworkStep.GatePassing, () =>
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));
        }, () =>
        {
            if (!evidence || gateShot || craft.GatesCompleted < 1) return;
            gateShot = true;
            CaptureHandwork(view, "04-gates");
        });
        yield return SetKeys(keyboard);
        Assert.That(craft.GatesCompleted, Is.EqualTo(BambooCraftProgress.StandardGates), State());

        bool drawShot = false;
        for (int group = 0; group < BambooCraftProgress.FinishingGroups; group++)
        {
            yield return Ready(HandworkStep.Drawing);
            bool pulling = false;
            yield return Operate("抽丝", 30, () => craft.Stage == HandworkStep.Drawing, () =>
            {
                if (craft.Tension >= .42f || craft.DrawNeedsRelease) pulling = false;
                else if (!pulling && craft.Tension <= .16f)
                {
                    pulls++;
                    pulling = true;
                }
                Space(pulling);
            }, () =>
            {
                if (!evidence || drawShot || craft.DrawProgress < .5f) return;
                drawShot = true;
                CaptureHandwork(view, "05-draw");
            });
            frays += craft.DrawErrors;
            yield return SetKeys(keyboard);
            Assert.That(craft.DrawingGroupsCompleted, Is.EqualTo(group + 1), State());
        }

        yield return Ready(HandworkStep.CraftFinished);
        Assert.That(workbench.IsOpen, Is.True, State());
        int sound = craft.ThreadCount - goodBefore, scrap = craft.DefectiveThreadCount - scrapBefore;
        Assert.That(sound + scrap, Is.EqualTo(BambooCraftProgress.ThreadsPerBatch), State());
        Debug.Log($"[NightHandwork] {batch} strokes={sweeps} scrapes={craft.ScrapingRoundsCompleted} nicks={nicks} damagedPieces={craft.InheritedDefectivePieces} " +
            $"feed={craft.FeedProgress:P0} sections={craft.PerfectGates}/{craft.GatesCompleted} center={craft.CenterHits} grazes={craft.Grazes} " +
            $"pulls={pulls} frays={frays} good={sound} scrap={scrap} seconds={EditorApplication.timeSinceStartup - start:F1}");
        if (evidence)
        {
            yield return Frames(5);
            CaptureHandwork(view, "06-receipt");
        }
    }

    static Vector2 HandworkPoint(RectTransform surface, float x, float y)
    {
        Rect area = surface.rect;
        var local = new Vector2(Mathf.Lerp(area.xMin, area.xMax, x), Mathf.Lerp(area.yMin, area.yMax, y));
        return RectTransformUtility.WorldToScreenPoint(null, surface.TransformPoint(local));
    }

    static void CaptureHandwork(BambooWorkbenchView view, string step)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var canvas = view.GetComponent<Canvas>();
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        try
        {
            // This canvas uses a 1600 x 900 reference resolution.
            CaptureCanvas(canvas, image, 1f / Mathf.Max(.01f, canvas.scaleFactor));
            string path = Path.Combine("Logs", "BambooHarvest");
            Directory.CreateDirectory(path);
            File.WriteAllBytes(Path.Combine(path, "desktop-night-bamboo-" + step + ".png"), image.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(image); }
    }
}
