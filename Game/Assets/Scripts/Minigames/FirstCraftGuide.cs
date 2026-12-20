using UnityEngine;

// Freeze only the local song clock. The rest of the game and UI keep running.
internal sealed class FirstCraftGuide
{
    double pausedAt;
    internal bool Waiting { get; private set; }

    internal void Wait(AudioSource music)
    {
        if (Waiting) return;
        Waiting = true;
        pausedAt = AudioSettings.dspTime;
        if (music) music.Pause();
    }

    internal void Continue(AudioSource music, ref double origin)
    {
        if (!Waiting) return;
        Waiting = false;
        origin += AudioSettings.dspTime - pausedAt;
        if (music) music.UnPause();
    }
}
