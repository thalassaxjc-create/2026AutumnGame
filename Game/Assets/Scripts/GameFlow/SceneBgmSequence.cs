using UnityEngine;

/// <summary>单个场景内的原曲、Ambient 变体与曲间留白状态。</summary>
internal sealed class SceneBgmSequence
{
    bool queuedOriginal;

    public bool Original { get; private set; }
    public bool IsWaiting { get; private set; }
    public float RemainingSilence { get; private set; }

    public void Reset(bool playOriginal)
    {
        Original = playOriginal;
        IsWaiting = false;
        RemainingSilence = 0f;
        queuedOriginal = false;
    }

    public void RequestOriginal()
    {
        if (IsWaiting) queuedOriginal = true;
        else Original = true;
    }

    public void Complete(float silenceSeconds)
    {
        if (IsWaiting) return;
        Original = false;
        queuedOriginal = false;
        RemainingSilence = float.IsNaN(silenceSeconds) ? 8f : Mathf.Clamp(silenceSeconds, 8f, 20f);
        IsWaiting = true;
    }

    /// <returns>本次推进是否恰好结束曲间留白。</returns>
    public bool Tick(float unscaledDelta)
    {
        if (!IsWaiting || unscaledDelta <= 0f || float.IsNaN(unscaledDelta) || float.IsInfinity(unscaledDelta))
            return false;

        RemainingSilence = Mathf.Max(0f, RemainingSilence - unscaledDelta);
        if (RemainingSilence > 0f) return false;

        IsWaiting = false;
        Original = queuedOriginal;
        queuedOriginal = false;
        return true;
    }
}

/// <summary>先等待旧音乐完全淡出，再计算场景入场静音；独立于曲终留白。</summary>
internal sealed class SceneBgmEntrySilence
{
    public bool IsPending { get; private set; }
    public bool WaitingForFade { get; private set; }
    public float RemainingSilence { get; private set; }

    public void Begin(float silenceSeconds)
    {
        RemainingSilence = float.IsNaN(silenceSeconds) || float.IsInfinity(silenceSeconds)
            ? 2f : Mathf.Max(0f, silenceSeconds);
        WaitingForFade = IsPending = true;
    }

    public void Cancel()
    {
        IsPending = WaitingForFade = false;
        RemainingSilence = 0f;
    }

    /// <returns>本次推进是否完成入场静音。</returns>
    public bool Tick(float unscaledDelta, bool outgoingMusicIsSilent)
    {
        if (!IsPending || !outgoingMusicIsSilent) return false;
        if (WaitingForFade)
        {
            // The previous frame may still have been audible. Start the clock
            // here without subtracting any time belonging to that fade.
            WaitingForFade = false;
        }
        else if (unscaledDelta > 0f && !float.IsNaN(unscaledDelta) && !float.IsInfinity(unscaledDelta))
            RemainingSilence = Mathf.Max(0f, RemainingSilence - unscaledDelta);

        if (RemainingSilence > 0f) return false;
        IsPending = false;
        return true;
    }
}
