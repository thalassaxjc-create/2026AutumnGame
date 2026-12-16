using UnityEngine;

/// <summary>Difficulty follows the audio clock. A held gesture keeps its starting difficulty.</summary>
internal readonly struct CraftRhythm
{
    public readonly int stage;
    public readonly float intensity;

    public CraftRhythm(int day, bool sprint, float time, float lastBeat)
    {
        float progress = Mathf.Clamp01(time / Mathf.Max(.01f, lastBeat));
        stage = sprint ? (progress < .42f ? 3 : 4) : Mathf.Min(4, (int)(progress * 5f));
        intensity = (sprint ? Mathf.Lerp(.78f, 1.13f, progress) : progress) + (day - 1) * .04f;
    }

    // Keep the original BPM. Only the warning time and the player's tolerance change.
    public float Timing => 1f - intensity * .235f;
    public float Fall => 1f - intensity * .395f;
    public float Approach => 1f - intensity * .27f;
}
