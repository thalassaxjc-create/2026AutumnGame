using UnityEngine;

/// <summary>Separate left/right contacts and bristles so a tap never cuts off the other hand.</summary>
internal sealed class LacquerFoley
{
    enum Sound { Red, Green, Press, Drag, Lift, Dry, Pair, Chime, Seal }
    const int Variants = 3;
    readonly AudioClip[,] clips = new AudioClip[(int)Sound.Seal + 1, Variants];
    readonly int[] next = new int[(int)Sound.Seal + 1];
    readonly AudioSource[] contact = new AudioSource[2];
    readonly AudioSource[] bristles = new AudioSource[2];
    readonly AudioSource accents;
    double lastChime;

    internal LacquerFoley(GameObject owner)
    {
        for (int i = 0; i < next.Length; i++)
            for (int j = 0; j < Variants; j++)
                clips[i, j] = Resources.Load<AudioClip>("Audio/Lacquer/Foley/" + (Sound)i + j);

        accents = Source(0f);
        for (int i = 0; i < 2; i++)
        {
            float pan = i == 0 ? -.21f : .21f;
            contact[i] = Source(pan);
            bristles[i] = Source(pan);
            bristles[i].loop = true;
            bristles[i].priority = 96;
        }

        AudioSource Source(float pan)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.panStereo = pan;
            source.priority = 42;
            source.dopplerLevel = 0f;
            return source;
        }
    }

    AudioClip Take(Sound sound)
    {
        int index = (int)sound;
        int variant = next[index];
        next[index] = (variant + 1) % Variants;
        return clips[index, variant];
    }

    void Play(AudioSource source, Sound sound, float strength)
    {
        var clip = Take(sound);
        if (clip != null) source.PlayOneShot(clip, strength);
    }

    internal void Touch(int hand, bool hold, bool paired)
    {
        float gain = paired ? .78f : 1f;
        Play(contact[hand], hand == 0 ? Sound.Red : Sound.Green, gain * (hold ? .4f : .49f));
        if (!hold) return;
        Play(contact[hand], Sound.Press, gain * .36f);
        var source = bristles[hand];
        source.clip = Take(Sound.Drag);
        source.volume = 0f;
        source.pitch = .92f;
        if (source.clip != null) source.Play();
    }

    internal void Brush(int hand, float speed, bool paired)
    {
        var source = bristles[hand];
        float step = Time.unscaledDeltaTime;
        source.pitch = Mathf.MoveTowards(source.pitch, .77f + .47f * speed, step * 3.8f);
        float gain = (.063f + .12f * speed) * (paired ? .7f : 1f);
        source.volume = Mathf.MoveTowards(source.volume, gain, step * 2.9f);
    }

    internal void EndMark(int hand, bool held, bool missed, bool perfect)
    {
        if (held) bristles[hand].Stop();
        if (missed) Play(contact[hand], Sound.Dry, .46f);
        else if (held) Play(contact[hand], Sound.Lift, .37f);
        if (!held && perfect) Accent();
    }

    internal void LiftBrushes()
    {
        // Let the last tap or dry brush sound ring into the reveal.
        for (int i = 0; i < bristles.Length; i++) bristles[i].Stop();
    }

    internal void Accent()
    {
        // One shared overtone for a chord, even if the two presses are a frame apart.
        if (AudioSettings.dspTime - lastChime > .095)
        {
            lastChime = AudioSettings.dspTime;
            Play(accents, Sound.Chime, .34f);
        }
    }

    internal void Pair() => Play(accents, Sound.Pair, .24f);
    internal void Stamp() => Play(accents, Sound.Seal, .47f);

    internal void ScheduleClick(double when)
    {
        accents.volume = .55f;
        accents.clip = clips[(int)Sound.Green, 0];
        if (accents.clip != null) accents.PlayScheduled(when);
    }

    internal void Pause()
    {
        // Keep the drag phase but never replay a percussive touch after a pause.
        accents.Stop();
        for (int i = 0; i < 2; i++)
        {
            contact[i].Stop();
            bristles[i].Pause();
        }
    }

    internal void Resume()
    {
        for (int i = 0; i < 2; i++) bristles[i].UnPause();
    }

    internal void Stop()
    {
        lastChime = -1;
        accents.Stop();
        accents.volume = 1f;
        accents.clip = null;
        for (int i = 0; i < 2; i++)
        {
            contact[i].Stop();
            bristles[i].Stop();
        }
    }

    // Unity owns the imported samples. Only the added voices belong to this controller.
    internal void Dispose()
    {
        if (accents) Object.Destroy(accents);
        for (int i = 0; i < 2; i++)
        {
            if (contact[i]) Object.Destroy(contact[i]);
            if (bristles[i]) Object.Destroy(bristles[i]);
        }
    }
}
