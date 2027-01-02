using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// Long-form production run. Read the gesture positions, play a virtual keyboard
/// in real time, and let the two stations alone own judging and order settlement.
public sealed partial class WorkshopOrderSceneTests
{
    const BindingFlags HandMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static IEnumerator PlayCraftByHand(MonoBehaviour controller, Keyboard keyboard)
    {
        bool weave = controller is WeavingMinigameController;
        var loom = controller as WeavingMinigameController;
        var paint = controller as LacquerMinigameController;
        var order = WorkshopOrder.Current;
        Assert.IsNotNull(order);
        Assert.IsTrue(loom || paint);
        int day = order.Days;
        bool second = LacquerField<bool>(controller, "shortRound");
        string craft = weave ? "编帘" : "刷大漆";
        string label = $"第{day}天 {(second ? "第二张" : "第一张")} {craft}";
        string Phase() => LacquerField<object>(controller, "phase").ToString();
        Assert.AreEqual("Ready", Phase(), label);
        object bench = weave ? LacquerField<object>(loom, "table") : paint;
        object hands = LacquerField<object>(bench, "hands");
        object pause = LacquerField<object>(bench, "pause");
        var pauseActive = pause.GetType().GetProperty("Active", HandMembers);
        var inputZero = hands.GetType().GetField("inputZero", HandMembers);
        var guideField = bench.GetType().GetField(weave ? "liveGuide" : "guide", HandMembers);
        var waiting = guideField.FieldType.GetProperty("Waiting", HandMembers);
        var hint = LacquerField<Text>(bench, weave ? "hint" : "guideText");
        bool guided = weave ? LacquerField<bool>(loom, "guide") : guideField.GetValue(bench) != null;
        var cues = LacquerField<IList>(controller, "schedule");
        var input = new List<(float at, int change, bool wait)>(cues.Count * 3);
        int doubles = 0, holds = 0, singles = 0, gestures = 0, skipped = 0;
        int reversed=0, clipped=0, delayed=0, splitLate=0;
        float shortest = float.PositiveInfinity, longest = 0, previous = 0;
        bool seenPair = false, seenHold = false;
        for (int i = 0; i < cues.Count; i++)
        {
            int slot = i;
            var cue = cues[i];
            float at = weave ? LacquerField<float>(cue, "beat") : Beat(cue);
            float end = weave ? at + LacquerField<float>(cue, "pullSeconds") : LacquerField<float>(cue, "endTime");
            int mask = weave ? Convert.ToInt32(LacquerField<object>(cue, "kind")) :
                1 << Convert.ToInt32(LacquerField<object>(cue, "color"));
            if (!weave && i + 1 < cues.Count && Beat(cues[i + 1]) == at)
            {
                mask |= 1 << Convert.ToInt32(LacquerField<object>(cues[++i], "color"));
            }
            bool hold = end > at;
            bool dual = mask == 3;
            bool wait = guided && (slot < 4 || (hold && !seenHold) || (!weave && dual && !seenPair));
            seenPair |= dual;
            seenHold |= hold;
            if (hold) holds++;
            if (dual) doubles++; else singles++;
            if (gestures++ > 0)
            {
                shortest = Mathf.Min(shortest, at - previous);
                longest = Mathf.Max(longest, at - previous);
            }
            previous = at;
            // On the first curtain miss one ordinary, unprotected tap on
            // purpose. Later knots and lifts must mend it using the same
            // keyboard path as the player. Never skip a teaching prompt.
            if (day == 1 && !second && skipped == 0 && slot >= cues.Count / 3 &&
                !wait && !dual && !hold && seenHold && seenPair)
            {
                skipped = slot + 1;
                continue;
            }
            // Vary reactions deterministically, including two-handed presses
            // straddling frame boundaries. Do not seek or move the craft clock.
            float delay = wait ? 0f : gestures % 13 == 0 ? .073f :
                .031f * Mathf.Sin(gestures * 1.71f + day);
            // This separate run is an input stress profile, not a model of a real user.
            // Keep the same recording and timing, vary hand order and release pressure.
            bool learner = LearningTrip && !wait;
            if (learner)
            {
                delay = .052f + .069f * Mathf.Sin(gestures*1.73f+day);
                if (gestures%17==0) { delay=.183f; delayed++; }
                if (!hold && !dual && singles%11==0) { mask=3^mask; reversed++; }
            }
            float press = at + delay;
            bool split = dual && !wait && gestures % 3 != 0;
            int lead = gestures % 2 == 0 ? 1 : 2;
            input.Add((press, split ? lead : mask, wait));
            bool separated = learner && split && doubles%4==0;
            if(separated) splitLate++;
            if (split) input.Add((press + (separated ? .103f : .024f), 3 ^ lead, false));
            bool cinch = weave && dual && (i + 1 == cues.Count ||
                LacquerField<float>(cues[i + 1], "beat") - at >= .55f);
            float release = hold ? end + .019f : press + (cinch ? .245f : separated ? .128f : .084f);
            if (learner && hold && holds%3==0)
            {
                release=Mathf.Max(press+.13f,end-.15f);
                clipped++;
            }
            input.Add((release, -mask, false));
        }
        input.Sort((a, b) => a.at.CompareTo(b.at));
        Assert.Greater(input.Count, 0, label);
        float length = input[^1].at;
        AudioClip source = LacquerField<AudioClip>(controller, "musicClip");
        if (!second && source != null) length = Mathf.Max(source.length, length);

        string grade = "";
        int results = 0, hits = 0, misses = 0, best = 0;
        void Woven(WeavingMinigameController.WeavingResult receipt)
        {
            results++;
            grade = receipt.grade.ToString();
            hits = receipt.perfectCount + receipt.greatCount + receipt.goodCount;
            misses = receipt.missCount;
            best = receipt.maxCombo;
        }
        void Coated(LacquerMinigameController.LacquerResult receipt)
        {
            results++;
            grade = receipt.grade.ToString();
            hits = receipt.perfectCount + receipt.greatCount + receipt.goodCount;
            misses = receipt.missCount;
            best = receipt.maxCombo;
        }

        int index = 0, keys = 0, demonstrations = 0, lateFrames = 0, snapshots = 0;
        double previousFrame = 0, maxFrame = 0, readSince = 0, lastEvent = 0;
        bool waitingForPlayer = false, sentResume = false;
        Exception inputError = null;
        void Send(int mask, double when)
        {
            keys = mask;
            var state = mask switch
            {
                3 => new KeyboardState(Key.F, Key.J), 1 => new KeyboardState(Key.F),
                2 => new KeyboardState(Key.J), _ => new KeyboardState()
            };
            // A guide can pause between updates. Keep the device timeline
            // monotone on release without pushing a key into a future frame.
            lastEvent = Math.Max(when, lastEvent);
            InputSystem.QueueStateEvent(keyboard, state, lastEvent);
        }
        void PlayKeys()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic || inputError != null) return;
            try
            {
                if (Phase() != "Playing") return;
                double now = Time.realtimeSinceStartupAsDouble;
                if ((bool)pauseActive.GetValue(pause))
                {
                    // A focus change in the hidden editor must not strand the
                    // full journey or turn into a premature settlement.
                    if (!sentResume)
                    {
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                        sentResume = true;
                    }
                    else
                    {
                        object controls = LacquerField<object>(pause, "controls");
                        Send((int)controls.GetType().GetProperty("Required", HandMembers).GetValue(controls), now);
                    }
                    return;
                }
                sentResume = false;
                object guide = guideField.GetValue(bench);
                if (guide != null && (bool)waiting.GetValue(guide))
                {
                    // Deliberately wait for the real floating instruction. It is
                    // the label, not a forced acknowledgement, that picks F or J.
                    if (!waitingForPlayer)
                    {
                        readSince = now;
                        waitingForPlayer = true;
                    }
                    if (now - readSince < .28 || !hint || !hint.enabled) return;
                    int shown = (hint.text.Contains("F") ? 1 : 0) | (hint.text.Contains("J") ? 2 : 0);
                    if (shown == 0) return;
                    if ((keys & shown) != 0)
                    {
                        Send(keys & ~shown, now);
                        return;
                    }
                    Send(keys | shown, now);
                    if (index < input.Count && input[index].wait && input[index].change == shown) index++;
                    demonstrations++;
                    previousFrame = 0;
                    return;
                }
                waitingForPlayer = false;
                if (previousFrame > 0)
                {
                    double delta = now - previousFrame;
                    if (delta > .1) lateFrames++;
                    maxFrame = Math.Max(maxFrame, delta);
                }
                previousFrame = now;
                double zero = (double)inputZero.GetValue(hands);
                while (index < input.Count && zero + input[index].at <= now)
                {
                    var step = input[index];
                    if (step.wait && guide != null && now - zero - step.at < .4) break;
                    index++;
                    int mask = step.change > 0 ? keys | step.change : keys & ~(-step.change);
                    Send(mask, zero + step.at);
                }
            }
            catch (Exception ex) { inputError = ex; }
        }

        double began = EditorApplication.timeSinceStartup;
        double deadline = began + length + 80;
        if (weave) loom.Completed += Woven; else paint.Completed += Coated;
        InputSystem.onBeforeUpdate += PlayKeys;
        try
        {
            Debug.Log($"[Hands] {label} 进入工位，{gestures}次操作，{doubles}次双手，{holds}次按住，示范 {guided}" +
                (skipped == 0 ? "" : $"，故意漏第 {skipped} 处，观察后续补救"));
            keyboard.MakeCurrent();
            yield return Press(keyboard, Key.Space);
            while (Phase() != "Result")
            {
                if (inputError != null) throw inputError;
                if (Phase() == "Closed" || EditorApplication.timeSinceStartup > deadline)
                    Assert.Fail($"{label} 未正常收工，阶段 {Phase()}，输入 {index}/{input.Count}，提示 {hint?.text}");
                // Only capture the naturally frozen first-day lesson. Rendering
                // a screenshot while playing would bias frame-time observations.
                if (waitingForPlayer && hint && hint.enabled && hint.text.Length > 0)
                {
                    int kind = hint.text.Contains("+") ? 2 : hint.text.Contains("长按") ? 4 : 1;
                    if ((snapshots & kind) == 0)
                    {
                        snapshots |= kind;
                        CaptureHandGuide(controller, weave, kind);
                    }
                }
                yield return null;
            }
        }
        finally
        {
            InputSystem.onBeforeUpdate -= PlayKeys;
            if (weave) loom.Completed -= Woven; else paint.Completed -= Coated;
        }
        double elapsed = EditorApplication.timeSinceStartup - began;
        yield return SetKeys(keyboard);
        object seal = weave ? LacquerField<object>(bench, "view") : paint;
        while (LacquerField<float>(seal, weave ? "reveal" : "revealTime") < (weave ? 1f : 1.25f))
        {
            if (Phase() != "Result" || EditorApplication.timeSinceStartup > deadline)
                Assert.Fail(label + " 结果页未显示印记");
            yield return null;
        }
        int repairs = weave ? LacquerField<int>(bench, "<Repaired>k__BackingField") : LacquerField<int>(paint, "mended");
        if (repairs > 0)
        {
            string words = weave ? $"补回 {repairs} 道脱线" : $"补匀 {repairs} 笔";
            string receipt = weave ? LacquerField<Text>(seal, "mending").text : LacquerField<Text>(paint, "resultCombo").text;
            Assert.That(receipt, Does.Contain(words));
            if (order.Days==1) CaptureHandGuide(controller, weave, 8);
        }
        NoteJourney(order, $"{craft}收工 {grade} · 命中 {hits}/{cues.Count} · 失手 {misses} · 补回 {repairs} · 实测 {elapsed:F1} 秒");
        Debug.Log($"[Hands] {label} {elapsed:F2}秒，品相 {grade}，命中 {hits}/{cues.Count}，失手 {misses}，" +
            $"补回 {repairs}，最长连续 {best}，单手 {singles}，双手 {doubles}，长按 {holds}，示范响应 {demonstrations}，" +
            $"相邻操作间隔 {shortest:F2}–{longest:F2}秒，最大输入帧间隔 {maxFrame * 1000:F1}ms，超过100ms {lateFrames}帧");
        if (LearningTrip)
            NoteJourney(order,$"输入扰动 · 反手 {reversed} · 提前松 {clipped} · 慢按 {delayed} · 错开双手 {splitLate}");
        Assert.AreEqual(1, results, label + " 应只结算一次");
        Assert.AreEqual(cues.Count, hits + misses, label);
        Assert.Greater(hits, 0, label + " 应有实际击中");
        Assert.That(repairs, Is.InRange(0, misses), label + " 补救不能抹掉原始失手记录");
        if (guided) Assert.Greater(demonstrations, 0, label + " 首次入门应有按键响应");
    }

    static void CaptureHandGuide(MonoBehaviour controller, bool weave, int kind)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var canvas = LacquerField<GameObject>(controller, "canvasRoot").GetComponent<Canvas>();
        var screenshot = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        try
        {
            Canvas.ForceUpdateCanvases();
            CaptureCanvas(canvas, screenshot, (1600f / 1920f) / Mathf.Max(.01f, canvas.scaleFactor));
            string dir = Path.Combine("Logs", "BambooHarvest");
            Directory.CreateDirectory(dir);
            string name = weave ? "loom" : "lacquer";
            string gesture = kind == 8 ? "mended" : kind == 2 ? "pair" : kind == 4 ? "hold" : "tap";
            File.WriteAllBytes(Path.Combine(dir, $"desktop-night-{name}-guide-{gesture}.png"), screenshot.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(screenshot); }
    }
}
