using UnityEngine;

/// <summary>Presentation pacing only: preserve a result, slide to the next job, require fresh input.</summary>
public sealed class BambooCraftFlow
{
    const float ResultTime = .34f, OutTime = .14f, InTime = .18f;
    BambooCraftProgress.Step source;
    int phase;
    float elapsed;
    bool requireRelease;
    public bool IsTransitioning => phase != 0;
    public bool AwaitingRelease => phase == 0 && requireRelease;
    public bool BlocksInput => IsTransitioning || requireRelease;
    public float Offset { get; private set; }
    public float Alpha { get; private set; } = 1;

    public void Reset(bool waitForRelease = false)
    {
        phase = 0; elapsed = Offset = 0; Alpha = 1; requireRelease = waitForRelease;
    }

    public static bool CanContinue(BambooCraftProgress.Step step) =>
        step == BambooCraftProgress.Step.RoughReady || step == BambooCraftProgress.Step.StripFinished
        || step == BambooCraftProgress.Step.BatchFinished || step == BambooCraftProgress.Step.DrawingReady;

    public void Tick(BambooCraftProgress model, float dt, bool mouseReleased)
    {
        if (mouseReleased) requireRelease = false;
        if (phase == 0)
        {
            if (!CanContinue(model.Stage)) return;
            // GateResult already holds the last impact before revealing the
            // drawing station. Sliding DrawingReady out would hide it again.
            if (model.Stage == BambooCraftProgress.Step.DrawingReady && model.DrawingGroupsCompleted == 0)
            {
                model.Advance();
                requireRelease = !mouseReleased;
                return;
            }
            source = model.Stage; phase = 1; elapsed = 0;
        }
        // A lesson, new batch, or external state change must never advance a stale result.
        if (phase <= 2 && model.Stage != source) { Reset(); return; }
        elapsed += Mathf.Max(0, Mathf.Min(dt, .1f));
        if (phase == 1)
        {
            if (elapsed < ResultTime) return;
            phase = 2; elapsed = 0;
        }
        if (phase == 2)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / OutTime);
            Offset = -160 * t; Alpha = 1-t;
            if (elapsed < OutTime) return;
            model.Advance();
            phase = 3; elapsed = 0; Offset = 160; Alpha = 0;
            requireRelease = !mouseReleased;
        }
        else if (phase == 3)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / InTime);
            Offset = 160 * (1-t); Alpha = t;
            if (elapsed >= InTime) { phase = 0; Offset = 0; Alpha = 1; requireRelease = !mouseReleased; }
        }
    }
}
