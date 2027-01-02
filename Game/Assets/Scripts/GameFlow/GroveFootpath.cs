using UnityEngine;

// The last stretch to a culm has no paved, baked edges. Look for a clear
// shoulder around a clump or a stone, leaving walking and collision to the player.
internal sealed class GroveFootpath
{
    const int Half = 8, Width = 2 * Half + 1, Count = Width * Width;
    const float Pitch = .75f;
    const int Middle = Count / 2;
    readonly int[] parent = new int[Count], queue = new int[Count];
    readonly Collider[] nearby = new Collider[16];
    Vector3 origin, turn;
    CharacterController body;
    float radius;
    bool turning;

    public void Reset() => turning = false;

    public Vector3 Steer(CharacterController player, Vector3 feet, Vector3 step)
    {
        if (turning)
        {
            Vector3 to = turn - feet;
            to.y = 0;
            if (to.sqrMagnitude > .64f && to.sqrMagnitude < 70 && Mathf.Abs(turn.y - feet.y)<.6f)
                return to;
            turning = false;
        }
        if (step.sqrMagnitude < 2 || !player || !player.enabled) return step;
        body = player;
        radius = Mathf.Max(.46f, player.radius + .19f);
        origin = feet;
        // Stop short of the stalk itself. It also has a solid collider.
        float reach = Mathf.Min(step.magnitude - .95f, Half * Pitch);
        Vector3 goal = origin + step.normalized * reach;
        if (Clear(goal)) return step;

        // Only search when blocked. A small, bounded flood fill also works when
        // the player already stands against the stone and a cast would start inside it.
        System.Array.Clear(parent, 0, Count);
        parent[Middle] = -1;
        int head = 0, tail = 1;
        queue[0] = Middle;
        int best = Middle;
        float score = float.MaxValue;
        while (head < tail)
        {
            int index = queue[head++];
            int row = index / Width, col = index % Width;
            for (int y = Mathf.Max(row-1,0); y <= Mathf.Min(row+1,Width-1); y++)
            for (int x = Mathf.Max(col-1,0); x <= Mathf.Min(col+1,Width-1); x++)
            {
                int id = y * Width + x;
                if (parent[id] != 0) continue;
                Vector3 p = At(id);
                if (Blocked(p)) { parent[id] = -2; continue; }
                // The upper left cell has index zero, so encode parents plus one.
                parent[id] = index + 1;
                queue[tail++] = id;
                float cost = (goal-p).sqrMagnitude;
                if (cost >= score) continue;
                score = cost;
                best = id;
            }
            if (score < .3f) break;
        }
        if (best == Middle) return step;
        while (parent[best] != Middle + 1 && !Clear(At(best))) best = parent[best]-1;
        turn = At(best);
        var previous = turn - origin;
        turning = previous.sqrMagnitude > .64f;
        return previous;
    }

    Vector3 At(int id) => origin + new Vector3(id % Width - Half,0,id / Width - Half) * Pitch;

    bool Clear(Vector3 end)
    {
        Vector3 path = end - origin;
        int steps = Mathf.Max(1,Mathf.CeilToInt(path.magnitude / .43f));
        for (int i = 1; i <= steps; i++)
            if (Blocked(origin + path * ((float)i / steps))) return false;
        return true;
    }

    bool Blocked(Vector3 p)
    {
        int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * (radius + .21f), radius, nearby,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var obstacle = nearby[i];
            if (obstacle == body || obstacle.transform.IsChildOf(body.transform) ||
                Physics.GetIgnoreLayerCollision(body.gameObject.layer,obstacle.gameObject.layer)) continue;
            return true;
        }
        return false;
    }
}
