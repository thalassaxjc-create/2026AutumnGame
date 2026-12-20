using System.Collections.Generic;
using UnityEngine;

public partial class PlayerController
{
    AudioSource steps;
    readonly AudioClip[] soles = new AudioClip[3];
    float stride;
    int foot;
    enum Surface { Grass, Stone, Wood }

    // The paving is visual only. Its collider is the same terrain as the grass.
    readonly List<(Bounds bounds, Vector3[] vertices, int[] indices)> paving = new();

    void InitializeFootsteps()
    {
        steps = gameObject.AddComponent<AudioSource>();
        steps.playOnAwake = false;
        steps.volume = .21f;
        for (int i = 0; i < soles.Length; i++) soles[i] = MakeStep((Surface)i);
        CachePaving();
    }

    void CachePaving()
    {
        if (gameObject.scene.name != "WorldScene") return;
        foreach (var group in new[] { "街巷 · 石板路", "石阶", "市集广场" })
        {
            var root = GameObject.Find(group);
            if (!root) continue;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !filter.TryGetComponent<Renderer>(out var renderer)) continue;
                var points = mesh.vertices;
                var matrix = filter.transform.localToWorldMatrix;
                for (int i = 0; i < points.Length; i++) points[i] = matrix.MultiplyPoint3x4(points[i]);
                paving.Add((renderer.bounds, points, mesh.triangles));
            }
        }
    }

    static float Side(Vector3 a, Vector3 b, Vector3 p) =>
        (b.x-a.x)*(p.z-a.z) - (b.z-a.z)*(p.x-a.x);

    // Bridge the narrow seams between neighbouring paving stones.
    static bool NearEdge(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector2 edge = new(b.x-a.x, b.z-a.z), offset = new(p.x-a.x, p.z-a.z);
        float t = Mathf.Clamp01(Vector2.Dot(offset, edge) / Mathf.Max(.000001f, edge.sqrMagnitude));
        return (offset - t*edge).sqrMagnitude <= .15f*.15f;
    }

    bool OnStone(Vector3 p)
    {
        foreach (var (bounds, v, indices) in paving)
        {
            if (bounds.SqrDistance(p) > .64f) continue;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = v[indices[i]], b = v[indices[i+1]], c = v[indices[i+2]];
                if (Mathf.Abs(a.y-p.y) > .8f || Mathf.Abs(Side(a,b,c)) < .00001f) continue;
                if (p.x < Mathf.Min(a.x, Mathf.Min(b.x,c.x))-.15f || p.x > Mathf.Max(a.x, Mathf.Max(b.x,c.x))+.15f ||
                    p.z < Mathf.Min(a.z, Mathf.Min(b.z,c.z))-.15f || p.z > Mathf.Max(a.z, Mathf.Max(b.z,c.z))+.15f) continue;
                if (NearEdge(a,b,p) || NearEdge(b,c,p) || NearEdge(c,a,p)) return true;
                float x = Side(a,b,p), y = Side(b,c,p), z = Side(c,a,p);
                if ((x >= 0 && y >= 0 && z >= 0) || (x <= 0 && y <= 0 && z <= 0)) return true;
            }
        }
        return false;
    }

    Surface Underfoot()
    {
        if (gameObject.scene.name != "WorldScene") return Surface.Wood;
        var feet = characterController.bounds;
        var point = new Vector3(feet.center.x, feet.min.y, feet.center.z);
        if (Physics.Raycast(point + Vector3.up * .35f, Vector3.down, out var hit, .8f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.name == "通行桥板")
            return Surface.Wood;
        return OnStone(point) ? Surface.Stone : Surface.Grass;
    }

    float groundGrace;
    bool wasSprinting;

    bool StepDue(float distance, bool grounded, bool sprinting, float dt)
    {
        // Ramps and stair seams can briefly drop the controller's grounded flag.
        groundGrace = grounded ? .1f : Mathf.Max(0, groundGrace - dt);
        if (distance < .0001f || groundGrace <= 0)
        {
            if (dt > 0 && distance < .0001f) stride = 0;
            wasSprinting = sprinting;
            return false;
        }
        const float spacing = 1.85f;
        if (sprinting && !wasSprinting && stride > spacing * .45f)
            stride = spacing;
        wasSprinting = sprinting;
        stride += distance;
        if (stride < spacing) return false;
        stride %= spacing;
        return true;
    }

    void PlayStep(bool sprinting)
    {
        steps.pitch = ((++foot & 1) == 0 ? .96f : 1.04f) * (sprinting ? 1.06f : 1f);
        steps.PlayOneShot(soles[(int)Underfoot()]);
    }

    static AudioClip MakeStep(Surface surface)
    {
        const int rate = 24000;
        var data = new float[rate / 4];
        var random = new System.Random(318 + (int)surface);
        float smooth = 0;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            float noise = (float)random.NextDouble() * 2 - 1;
            smooth += .25f * (noise - smooth);
            float heel = .32f * Mathf.Sin(6.283f * t * (108 - 140*t)) * Mathf.Exp(-34*t);
            float toe = Mathf.Exp(-Mathf.Abs(t-.068f)*48);
            float texture = surface switch
            {
                Surface.Grass => smooth * (.7f*Mathf.Exp(-14*t) + .6f*toe) + noise*.09f*toe,
                Surface.Stone => noise*.52f*Mathf.Exp(-125*t) + smooth*.48f*toe +
                    .13f*Mathf.Sin(6.283f*770*t)*Mathf.Exp(-62*t),
                _ => smooth*.6f*Mathf.Exp(-45*t) + .24f*Mathf.Sin(6.283f*243*t)*Mathf.Exp(-26*t)
            };
            data[i] = Mathf.Clamp(heel + texture, -1, 1) * Mathf.Clamp01((.25f-t)*80);
        }
        var clip = AudioClip.Create("Footstep " + surface, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnDestroy()
    {
        foreach (var clip in soles)
            if (clip) Destroy(clip);
        if (steps) Destroy(steps);
    }
}
