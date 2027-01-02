using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class LacquerMinigameController
{
    const string OffsetKey = "GuiLian.Lacquer.MusicLeadMs";
    const int OffsetLimit = 180;
    const double ClickInterval = .56;
    readonly int[] offsets = new int[8];
    GameObject calibrationCard;
    Text offsetValue, calibrationHelp;
    bool calibrating, measuring, beatUsed;
    int candidateOffset, sampleCount;
    double clickTime, calibrationOrigin;

    static int MusicLeadMs => Mathf.Clamp(PlayerPrefs.GetInt(OffsetKey, 0), -OffsetLimit, OffsetLimit);

    void BuildCalibration(RectTransform layout, RectTransform intro)
    {
        Label(intro, "Calibrate", "C  音频校准", 20, MutedInk, -645f, -157f, 320f, 41f, TextAnchor.MiddleLeft);
        var card = PaperCard(layout, "AudioCalibration", 0f, -12f, 798f, 380f);
        calibrationCard = card.gameObject;
        Label(card, "Title", "音频校准", 42, Ink, 0f, 132f, 630f, 66f, TextAnchor.MiddleCenter, true);
        Rule(card, "Line", 0f, 83f, 671f);
        calibrationHelp = Label(card, "Instructions", "", 25, MutedInk, 0f, 46f, 752f, 46f, TextAnchor.MiddleCenter);
        offsetValue = Label(card, "Offset", "", 34, Stamp, 0f, -13f, 727f, 60f, TextAnchor.MiddleCenter, true);
        Label(card, "Adjust", "左右键微调 5 毫秒     R 归零     C 重新测量", 21, MutedInk,
            0f, -81f, 730f, 40f, TextAnchor.MiddleCenter);
        CraftDeskGraphic.Action(card,"取消","取消",new Rect(.14f,.06f,.32f,.14f),()=>FinishCalibration(false));
        CraftDeskGraphic.Action(card,"保存","保存",new Rect(.54f,.06f,.32f,.14f),()=>FinishCalibration(true),true);
        calibrationCard.SetActive(false);
    }

    void FinishCalibration(bool save)
    {
        if (!calibrating) return;
        if (save)
        {
            PlayerPrefs.SetInt(OffsetKey, candidateOffset);
            PlayerPrefs.Save();
        }
        foley.Stop();
        hands.Stop();
        calibrationCard.SetActive(false);
        introPanel.SetActive(true);
        calibrating = measuring = false;
        Cursor.visible = false;
    }

    bool HandleCalibration(Keyboard keys)
    {
        if (!calibrating)
        {
            if (keys == null || !keys.cKey.wasPressedThisFrame) return false;
            calibrating = true;
            Cursor.visible = true;
            candidateOffset = MusicLeadMs;
            introPanel.SetActive(false);
            calibrationCard.SetActive(true);
            StartMeasurement();
            return true;
        }

        if (keys != null)
        {
            if (keys.cKey.wasPressedThisFrame)
            {
                StartMeasurement();
                return true;
            }
            int step = keys.leftArrowKey.wasPressedThisFrame ? -5 : keys.rightArrowKey.wasPressedThisFrame ? 5 : 0;
            if (step != 0 || keys.rKey.wasPressedThisFrame)
            {
                SetCandidate(step == 0 ? 0 : candidateOffset + step);
                return true;
            }
        }
        if (!measuring) return true;

        // Only score against a click we actually scheduled. A paused editor cannot produce phantom beats.
        double now = AudioSettings.dspTime;
        hands.Sync((float)(now - calibrationOrigin), false);
        while (hands.TryPop(out var edge, out float stamp))
        {
            double offset = calibrationOrigin + stamp - clickTime;
            if (beatUsed || edge.pressed == 0 || Math.Abs(offset) > .21) continue;
            offsets[sampleCount++] = Mathf.RoundToInt((float)(offset * 1000.0));
            beatUsed = true;
            if (sampleCount == offsets.Length)
            {
                Array.Sort(offsets);
                // The middle pair rejects a single very late or early response.
                int middle = offsets.Length / 2;
                SetCandidate(Mathf.RoundToInt((offsets[middle - 1] + offsets[middle]) * .5f));
                return true;
            }
            UpdateCalibrationLabels();
        }
        if (now > clickTime + .22)
        {
            clickTime += ClickInterval;
            if (clickTime < now + .12) clickTime = now + .35;
            foley.ScheduleClick(clickTime);
            beatUsed = false;
        }
        return true;
    }

    void StartMeasurement()
    {
        foley.Stop();
        measuring = true;
        beatUsed = false;
        sampleCount = 0;
        calibrationOrigin = AudioSettings.dspTime;
        hands.Begin(0f);
        clickTime = calibrationOrigin + .48;
        foley.ScheduleClick(clickTime);
        UpdateCalibrationLabels();
    }

    void SetCandidate(int value)
    {
        measuring = false;
        foley.Stop();
        hands.Stop();
        candidateOffset = Mathf.Clamp(value, -OffsetLimit, OffsetLimit);
        UpdateCalibrationLabels();
    }

    void UpdateCalibrationLabels()
    {
        calibrationHelp.text = measuring
            ? $"每听到一声竹响，按 F 或 J     {sampleCount} / {offsets.Length}"
            : "仅调整漆台的声音与笔触同步";
        offsetValue.text = candidateOffset == 0 ? "声音同步   0 毫秒" :
            (candidateOffset > 0 ? "声音提前   " : "声音延后   ") + Mathf.Abs(candidateOffset) + " 毫秒";
    }
}
