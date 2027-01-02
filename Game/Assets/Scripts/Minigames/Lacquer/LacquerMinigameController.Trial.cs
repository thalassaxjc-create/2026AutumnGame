using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class LacquerMinigameController
{
    // Reuse two separate visuals so even a long warm-up can't touch the order,
    // pollute activeMarks or reserve a position on the actual curtain.
    readonly HandTrial[] samples = new HandTrial[2];
    readonly LacquerNoteGraphic[] swabs = new LacquerNoteGraphic[2];
    readonly Vector2[][] strokes = new Vector2[2][];
    bool firstLesson;
    Text helpOption;

    void BuildTrial(RectTransform intro)
    {
        Label(intro, "试一下", "F / J  试手", 21, Ink, -296, -51, 171, 47, TextAnchor.MiddleCenter, true);
        helpOption = Label(intro,"示范开关","",21, Ink,292,-51,185,47,TextAnchor.MiddleCenter,true);
        for (int i=0; i<2; i++)
        {
            int sign=i==0 ? -1 : 1;
            var node=CreateRect(intro,"试漆" + i,new Vector2(sign*236,362),new Vector2(184,441));
            swabs[i]=node.gameObject.AddComponent<LacquerNoteGraphic>();
            swabs[i].gameObject.SetActive(false);
            var points = new Vector2[17];
            for (int j=0;j<points.Length;j++)
            {
                float t=(float)j/(points.Length-1);
                points[j] = new Vector2(sign*22f*Mathf.Sin(t*Mathf.PI),-182*t);
            }
            strokes[i]=points;
        }
    }

    void ClearSpareBrushes()
    {
        for (int i=0; i<2; i++)
        {
            samples[i]=default;
            if (swabs[i]) swabs[i].gameObject.SetActive(false);
        }
    }

    void TrialInput(Keyboard keyboard)
    {
        if (keyboard.hKey.wasPressedThisFrame)
        {
            guide = guide == null ? new FirstCraftGuide() : null;
            helpOption.text = HandTrial.Tip(guide != null);
        }
        bool both=keyboard.fKey.isPressed && keyboard.jKey.isPressed;
        for (int i=0; i<2; i++)
        {
            bool pulling=samples[i].Pull;
            bool tap=samples[i].Read(i==0 ? keyboard.fKey : keyboard.jKey);
            var brush=swabs[i];
            if (brush.gameObject.activeSelf != samples[i].Visible)
                brush.gameObject.SetActive(samples[i].Visible);
            if (!samples[i].Visible) continue;
            if (tap || pulling != samples[i].Pull)
            {
                brush.Configure(i==0 ? RedLacquer : GreenLacquer, samples[i].Pull ? strokes[i] : null);
                brush.SetApproach(1, true, true);
                if (tap)
                {
                    foley.Touch(i,false,both);
                    foley.Accent();
                }
                else if (samples[i].Pull) brush.BeginStroke(true);
            }
            if (samples[i].Pull) brush.SetStrokeProgress(samples[i].Pressure, samples[i].Pressure >= .82f);
        }
    }
}
