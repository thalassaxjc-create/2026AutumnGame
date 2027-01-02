using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// Capture the original F/J transitions. One render frame can contain a full tap,
/// two different hands or a release followed by another strike on the same hand.
internal sealed class CraftKeyStream
{
    internal const int F = 1, J = 2, Both = F | J;

    internal readonly struct Edge
    {
        internal readonly double time;
        internal readonly int pressed, released, down;
        internal Edge(double time, int previous, int down)
        {
            this.time = time;
            this.down = down;
            pressed = down & ~previous;
            released = previous & ~down;
        }
    }

    readonly Edge[] buffer = new Edge[64];
    int head, count, down;
    double inputZero;
    bool listening;

    internal static int Held(Keyboard keyboard) => keyboard == null ? 0 :
        (keyboard.fKey.isPressed ? F : 0) | (keyboard.jKey.isPressed ? J : 0);

    internal void Begin(float clock)
    {
        if (!listening)
        {
            InputSystem.onEvent += Capture;
            listening = true;
        }
        Reset(Time.realtimeSinceStartupAsDouble - clock, Held(Keyboard.current));
    }

    internal void Stop()
    {
        if (listening) InputSystem.onEvent -= Capture;
        listening = false;
        count = 0;
    }

    void Reset(double zero, int held)
    {
        inputZero = zero;
        head = count = 0;
        down = held;
    }

    // The DSP clock advances in blocks. Keep a stable conversion, instead of
    // rounding each key to the current frame. Re-anchor on a seek or guide wait.
    internal void Sync(float clock, bool waiting)
    {
        double sample = Time.realtimeSinceStartupAsDouble - clock;
        if (waiting || Math.Abs(sample - inputZero) > .080) inputZero = sample;
    }

    // Smooth audio buffer-sized clock steps for continuous sweeps. Use the very same
    // origin for queued key edges, and snap straight back after a pause or a seek.
    internal float FollowAudio(double now, float clock, float seconds)
    {
        double delta = now - clock - inputZero;
        inputZero += Math.Abs(delta) > .080 ? delta : delta * Math.Min(1, seconds * 4);
        return (float)(now - inputZero);
    }

    void Capture(InputEventPtr e, InputDevice device)
    {
        if (device is not Keyboard keyboard || (!e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>())) return;
        int mask = down;
        if (keyboard.fKey.ReadValueFromEvent(e, out float left))
            mask = left > .5f ? mask | F : mask & ~F;
        if (keyboard.jKey.ReadValueFromEvent(e, out float right))
            mask = right > .5f ? mask | J : mask & ~J;
        Push(e.time, mask);
    }

    void Push(double time, int next)
    {
        if (next == down) return;
        if (count == buffer.Length)
        {
            head = (head + 1) % buffer.Length;
            count--;
        }
        buffer[(head + count) % buffer.Length] = new Edge(time, down, next);
        down = next;
        count++;
    }

    internal bool TryPop(out Edge edge, out float stamp)
    {
        if (count == 0)
        {
            edge = default;
            stamp = 0;
            return false;
        }
        edge = buffer[head];
        head = (head + 1) % buffer.Length;
        count--;
        stamp = (float)(edge.time - inputZero);
        return true;
    }
}
