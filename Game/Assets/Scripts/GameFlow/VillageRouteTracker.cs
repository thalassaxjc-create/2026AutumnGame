using UnityEngine;

/// <summary>Follow the baked streets in map space. No per-frame pathfinding or allocations.</summary>
public sealed class VillageRouteTracker
{
    readonly Vector3[] points;
    readonly int[] edges;
    VillageWayfinding.Route route;
    int from = -1, toward = -1;
    Vector3 lastFeet;
    const float Stride = 3.15f;

    // A paper route can start on the same pavement as the feet indicator.
    internal int ExitNode => toward;
    internal Vector3 OnStreet { get; private set; }

    public VillageRouteTracker(Vector3[] points, int[] edges)
    {
        this.points = points;
        this.edges = edges;
    }

    public void Reset() => from = toward = -1;

    public bool TryAim(VillageWayfinding.Route destination, Vector3 feet, out Vector3 aim)
    {
        aim = default;
        if (points == null || edges == null || destination.next == null || destination.distance == null ||
            destination.next.Length != points.Length || destination.distance.Length != points.Length) return false;

        if (destination.next != route.next || (feet - lastFeet).sqrMagnitude > 36) Reset();
        lastFeet = feet;
        route = destination;
        float best = float.PositiveInfinity;
        int start = -1, end = -1;
        Vector3 projection = default;
        int next = toward < 0 ? -1 : route.next[toward];
        for (int i = 0; i + 1 < edges.Length; i += 2)
        {
            int a = edges[i], b = edges[i + 1];
            if (float.IsInfinity(route.distance[a]) || float.IsInfinity(route.distance[b])) continue;
            Vector3 line = points[b] - points[a];
            float planar = line.x * line.x + line.z * line.z;
            if (planar < .0001f) continue;
            Vector3 delta = feet - points[a];
            float t = Mathf.Clamp01((delta.x * line.x + delta.z * line.z) / planar);
            Vector3 p = points[a] + line * t;
            Vector3 gap = feet - p;
            // The tread underneath the player may differ slightly from the baked ramp.
            gap.y = Mathf.Max(0, Mathf.Abs(gap.y) - .24f) * 1.65f;
            float score = gap.sqrMagnitude;
            bool same = (from == a && toward == b) || (from == b && toward == a);
            bool forward = (toward == a && next == b) || (toward == b && next == a);
            if (same || forward) score -= 1.44f;
            if (forward) score -= .025f;
            if (score >= best) continue;

            // A shortest-path tree edge always has a single forward direction,
            // even if the player is exactly on its upstream endpoint.
            bool toB;
            if (route.next[a] == b) toB = true;
            else if (route.next[b] == a) toB = false;
            else
            {
                // Only cross-links have two genuinely different exits. Do not
                // swap doors repeatedly around the equal-distance boundary.
                float difference = route.distance[a] - route.distance[b] + (2 * t - 1) * line.magnitude;
                toB = same && Mathf.Abs(difference) < 2.4f ? toward == b : difference > 0;
            }
            best = score;
            projection = p;
            start = toB ? a : b;
            end = toB ? b : a;
        }
        if (end < 0) return false;
        from = start;
        toward = end;
        OnStreet = projection;

        // Spend a fixed look-ahead distance across as many short links as needed.
        // On a tight bend, keep the first corner in view until the player reaches it.
        float remaining = Stride;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 corner = points[end];
            Vector3 incoming = corner - projection;
            float length = incoming.magnitude;
            int following = route.next[end];
            // At a broad level junction the short connector may double back
            // along the street it joins. Aim along the outgoing street as
            // soon as the two paved widths overlap. Never shortcut stairs.
            if (following >= 0 && length < 2.2f && Mathf.Abs(incoming.y) < .12f)
            {
                Vector3 exit = points[following] - corner;
                if (Mathf.Abs(exit.y) < .12f && Vector3.Dot(incoming.normalized, exit.normalized) < -.78f)
                {
                    Vector3 join = Vector3.Project(projection - corner, exit);
                    if (join.sqrMagnitude < exit.sqrMagnitude && (projection - corner - join).sqrMagnitude < 1f)
                    {
                        projection = corner + join;
                        end = following;
                        continue;
                    }
                }
            }
            if (length >= remaining)
            {
                aim = projection + incoming * (remaining / length);
                return true;
            }
            if (following < 0)
            {
                aim = corner;
                return true;
            }
            if (length > 1.35f && Vector3.Dot(incoming.normalized, (points[following] - corner).normalized) < .35f)
                remaining = Mathf.Min(remaining, length + .55f);
            remaining -= length;
            projection = corner;
            end = following;
        }
        return false;
    }
}
