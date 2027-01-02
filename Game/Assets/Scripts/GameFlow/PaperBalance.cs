using UnityEngine;

// Positive lean means the right handle is low. A and D lift the corresponding handle.
internal sealed class PaperBalance
{
    internal const float Tolerance = .18f;
    internal const float Slope = .394f;
    internal float Lean { get; private set; }
    internal float Filled { get; private set; }
    internal float TimeInWater { get; private set; }
    internal bool Level => Mathf.Abs(Lean) < Tolerance;
    internal bool Started { get; private set; }
    float velocity;

    internal void Reset()
    {
        Lean = .62f;
        velocity = Filled = TimeInWater = 0;
        Started = false;
    }

    internal void Lift(float displacement)
    {
        if (Mathf.Abs(displacement) < .0001f) return;
        Started = true;
        Lean = Mathf.Clamp(Lean + displacement, -1, 1);
    }

    // The slurry surges back and forth as water drains. A stationary mouse grip
    // cannot freeze the current. Integrate in small steps on slow frames.
    internal void Advance(float seconds, int direction, bool trial)
    {
        if (direction != 0) Started = true;
        if (!Started || Filled >= 1) return;
        float left = Mathf.Clamp(seconds, 0, .1f);
        while (left > 0 && Filled < 1)
        {
            float dt = Mathf.Min(left, 1f / 90f);
            left -= dt;
            TimeInWater += dt;
            float wave = Mathf.Sin(TimeInWater * 2.32f + .24f) + .35f * Mathf.Sin(TimeInWater * 4.79f)
                + .30f * Mathf.Sin(TimeInWater * 1.20f - 1);
            float surge = Mathf.SmoothStep(.32f, 1f, TimeInWater / 1.35f);
            // Pulp pools on the low side. A single correction cannot balance the whole pull.
            float force = wave * surge * (trial ? .53f : .44f) + .34f * Lean;
            // Keep the full lift for a deep tilt, but ease off near level so releasing
            // a key a little late doesn't send the other handle under the water.
            float lift = Mathf.SmoothStep(1f, 1.56f, Mathf.InverseLerp(.10f, .26f, Mathf.Abs(Lean)));
            float response = direction == 0 ? 23f : 16f;
            velocity += (direction * lift + force - velocity) * (1 - Mathf.Exp(-dt * response));
            Lean = Mathf.Clamp(Lean + velocity * dt, -1, 1);
            float speed = Level ? (Mathf.Abs(Lean) < .085f ? .235f : .178f)
                : Mathf.Abs(Lean) > .29f ? -.065f : 0;
            Filled = Mathf.Clamp01(Filled + speed * dt);
        }
    }
}
