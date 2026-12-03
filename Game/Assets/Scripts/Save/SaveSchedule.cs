using System;

namespace GamePersistence
{
    /// <summary>Real-time scheduling policy only. Authoritative elapsed values remain in the session context.</summary>
    public sealed class SaveSchedule
    {
        public const double PeriodSeconds = 600;
        public const double RetrySeconds = 30;
        public bool Pending { get; private set; }
        double retryRemaining;
        bool observedPlay;

        public void Reset() { Pending = observedPlay = false; retryRemaining = 0; }
        public bool Step(double elapsed, double delta, bool eligible, bool safe)
        {
            if (double.IsNaN(delta) || double.IsInfinity(delta) || delta < 0) throw new ArgumentOutOfRangeException(nameof(delta));
            retryRemaining = Math.Max(0, retryRemaining - delta);
            // A restored overdue cycle never writes during load/commit; wait for active play to resume.
            if (eligible && delta > 0) observedPlay = true;
            if (observedPlay && elapsed >= PeriodSeconds) Pending = true;
            return Pending && eligible && safe && retryRemaining <= 0;
        }
        public void Completed(bool success)
        {
            if (success) { Pending = false; retryRemaining = 0; }
            else { Pending = true; retryRemaining = RetrySeconds; }
        }
    }
}
