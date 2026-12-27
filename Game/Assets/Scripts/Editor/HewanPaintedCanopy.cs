using System.Collections.Generic;
using UnityEngine;

// Branch fitting and hand-painted tree geometry from the village gate version.
// The two tree styles share the FBX anchors, tuft mesh, and ground-cover batches.
sealed partial class HewanFoliageImporter
{
    static List<Bounds> PaintedStems(MeshFilter wood)
    {
        var stems = IslandBounds(wood, 42);
        stems.RemoveAll(b => b.size.y <= 1.2f || b.size.y <= 2 * Mathf.Max(b.size.x, b.size.z));
        return stems;
    }

    static Cluster FitPaintedCluster(List<Bounds> stems, Vector3 centre, float radius, bool blossom)
    {
        Vector3 origin = centre;
        if (FindStem(stems, centre, out Bounds stem))
        {
            origin = stem.center + Vector3.up * (.38f * stem.size.y);
            centre = Vector3.Lerp(origin, centre, .96f);
            radius = Mathf.Clamp(radius * .88f, .235f * stem.size.y, .32f * stem.size.y);
        }
        return new Cluster(centre, origin, radius, blossom, false);
    }

    // Centre the shared sphere on the upper trunk. Distance is in units of
    // trunk height, so a nearby sapling cannot steal a mature tree's branches.
    static bool FindStem(List<Bounds> stems, Vector3 centre, out Bounds stem)
    {
        float best = .68f * .68f;
        stem = default;
        foreach (var candidate in stems)
        {
            var tip = candidate.center + Vector3.up * candidate.extents.y;
            float score = (centre - tip).sqrMagnitude / (candidate.size.y * candidate.size.y);
            if (score >= best) continue;
            best = score;
            stem = candidate;
        }
        return best < .68f * .68f;
    }

    sealed partial class FoliageMesh
    {
        // UV2.y distinguishes foliage from grass and planters. Negative values
        // are solid cores, positive values are masked sprays. Magnitude 2 = blossom.
        // Keep the original branch tips. Each tip carries one broad mass with
        // smaller, offset tufts. Seed from the imported position, never the
        // order of the batches or the game's random state.
        public void AddPaintedCluster(Cluster c)
        {
            float phase = Vector3.Dot(c.centre, new Vector3(3.73f, 4.86f, 2.67f));
            float size = 1.02f + .17f * Mathf.Sin(phase * 1.91f);
            float breadth = .88f + .15f * Mathf.Cos(phase * 2.31f);
            float lift = .66f + .11f * Mathf.Sin(phase * 3.27f);
            float tone = .5f + .32f * Mathf.Sin(phase);
            if (c.distant)
            {
                AddTuft(c, Vector3.zero, new Vector3(breadth, .55f, .83f) * (size * (.91f + .09f * Mathf.Sin(phase))), phase, tone, 9, 3, 15);
                return;
            }

            // The leader rises over the fork. Lower branches fan out to the
            // sides, leaving narrow windows between the different tiers.
            float leader = Mathf.Clamp01((c.centre.y - c.origin.y) / c.radius);
            var core = new Vector3(breadth, lift + .18f * leader, 1.61f - breadth);
            var centre = new Vector3(.08f * Mathf.Cos(phase), .06f * leader, .08f * Mathf.Sin(phase));
            Vector3 reach = Vector3.ProjectOnPlane(c.centre - c.origin, Vector3.up).normalized;
            float density = Mathf.Repeat(phase * .4731f, 1);
            if (density < .37f)
            {
                AddOpenCrown(c, core, phase, tone, size, reach);
                return;
            }

            size *= Mathf.Lerp(.77f, 1.03f, density);
            AddTuft(c, centre, core * (.87f * size), phase, tone, 11, 4, 21);

            // Let one shoulder follow the actual branch, while keeping its
            // opposite side recessed. Avoid a ring of equally sized puffs.
            int count = density < .65f ? 2 : 4;
            for (int k = 0; k < count; k++)
            {
                float az = phase + (k + .24f * Mathf.Sin(phase + k * 4)) * (2f * Mathf.PI / count);
                float seed = Mathf.Sin(phase * 2.51f + k * 2.4f);
                float radius = .385f + .107f * seed;
                var direction = new Vector3(Mathf.Cos(az), .54f * Mathf.Cos(phase * 1.37f + k * 4), Mathf.Sin(az));
                var offset = Vector3.Scale(core, direction) * (.87f + .115f * Mathf.Sin(az * 3));
                float extension = Mathf.Max(0, Vector3.Dot(reach, direction));
                offset += reach * (.16f * extension);
                offset.y += .085f * extension;
                radius *= 1 + .16f * extension;
                var extent = new Vector3(1.09f + .19f * Mathf.Cos(az), .71f + .14f * Mathf.Sin(az), .88f);
                // Small tufts cannot reach as far as big ones. Limit the
                // separation in ellipsoid space so their bases overlap.
                var local = new Vector3(offset.x / core.x, offset.y / core.y, offset.z / core.z);
                offset *= Mathf.Min(1f, (.76f + .53f * radius) / Mathf.Max(.001f, local.magnitude));
                AddTuft(c, centre + offset * size, extent * (radius * size), az, tone + .11f * seed, 8, 3, 9);
            }
            if (density < .91f)
            {
                float az = Mathf.Atan2(reach.z, reach.x) + .82f * Mathf.Sin(phase * 2);
                var dir = new Vector3(Mathf.Cos(az), .52f + .3f * Mathf.Cos(phase), Mathf.Sin(az));
                AddShoot(c, centre, centre + dir * (size * 1.24f), phase, tone, false);
            }
        }

        // All positions below are relative to the original branch tip in
        // units of crown radius. Sparse crowns have actual gaps between
        // tufts, so their branches show through from either side.
        void AddOpenCrown(Cluster c, Vector3 core, float phase, float tone, float size, Vector3 reach)
        {
            var baseTip = new Vector3(0, .08f, 0);
            AddTuft(c, baseTip, core * (.41f * size), phase, tone, 9, 3, 14);
            float bearing = Mathf.Atan2(reach.z, reach.x) + .46f * Mathf.Sin(phase);
            for (int k = 0; k < 3; k++)
            {
                float az = bearing + k * 2.0944f + .28f * Mathf.Cos(phase + k);
                var dir = new Vector3(Mathf.Cos(az), 0, Mathf.Sin(az));
                float seed = Mathf.Sin(phase * 1.37f + k * 2.4f);
                float y = k == 1 ? .52f : .12f + .24f * seed;
                var tip = size * (dir * (.686f + .135f * seed) + Vector3.up * y);
                float radius = (.338f + .089f * seed) * size;
                AddShoot(c, baseTip, tip, phase + k, tone, true);
                AddTuft(c, tip, new Vector3(1.16f, .76f, .91f) * radius,
                    az, tone + .14f * seed, 8, 3, 11);
                if (k == 0)
                {
                    // A loose tip beyond the outside tuft, branching back into it.
                    var freeTip = tip + dir * .46f + Vector3.up * (.29f + .13f * seed);
                    AddShoot(c, tip, freeTip, phase + .67f, tone, false);
                }
            }
        }

        // Curved tapered stems share the leaves' wind at each attachment.
        // UV2.y = -3 uses opaque bark in all passes. Buds are folded leaf
        // meshes, not separate renderers or camera-facing billboards.
        void AddShoot(Cluster c, Vector3 start, Vector3 tip, float phase, float tone, bool support)
        {
            Vector3 axis = (tip - start).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
            Vector3 bend = side * (.135f * Mathf.Sin(phase * 3)) - Vector3.up * .091f;
            Vector3 fork = Vector3.Lerp(start, tip, .62f) + bend;
            float r = support ? .033f : .025f;
            Stem(c, start, fork, r, r * .65f);
            Stem(c, fork, tip, r * .65f, .009f);
            float sign = Mathf.Sin(phase) < 0 ? -1 : 1;
            Vector3 spur = fork + .16f * axis + side * (.25f * sign) + Vector3.up * .22f;
            Stem(c, fork, spur, .014f, .005f);
            Bud(c, spur, (spur - fork).normalized, tone, phase, .21f);
            if (!support)
            {
                // A few side sprays break up long bare runs without closing the gaps.
                var outwards = (sign * side + .45f * axis + .7f * Vector3.up).normalized;
                LeafFan(c, Vector3.Lerp(start, fork, .81f), outwards, phase, tone);
                LeafFan(c, Vector3.Lerp(fork, tip, .36f), (axis - outwards * .82f).normalized, phase + 2, tone);
                Bud(c, tip, (tip - fork).normalized, tone, phase + 1, .24f);
                Bud(c, Vector3.Lerp(fork, tip, .55f), (axis - sign * side + Vector3.up).normalized,
                    tone, phase - 1, .18f);
                Bud(c, Vector3.Lerp(fork, spur, .58f), (side * sign + Vector3.up * .4f).normalized,
                    tone, phase + .39f, .125f);
            }
        }

        // Align the centre stroke's base with the stem. Other strokes fan
        // out from behind it and share the original canopy cutout.
        void LeafFan(Cluster c, Vector3 root, Vector3 axis, float phase, float tone)
        {
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var across = Vector3.Cross(axis, side);
            var span = .295f + .064f * Mathf.Cos(phase);
            var width = side * Mathf.Cos(phase) + across * Mathf.Sin(phase);
            int first = positions.Count;
            for (int j = 0; j < 4; j++)
            {
                int u = j % 2, v = j / 2;
                var delta = root + span * ((u - .5f) * width + (v - .32f) * axis);
                var p = c.centre + delta * c.radius;
                var n = (axis * .45f + delta.normalized + Vector3.up * .47f).normalized;
                positions.Add(toMesh.MultiplyPoint3x4(p));
                normals.Add(toLocalNormal.MultiplyVector(n).normalized);
                uv.Add(new Vector2(u, v));
                shape.Add(new Vector2(Mathf.Clamp01(.5f + .36f * (p.y - c.origin.y) / c.radius), 1));
                colors.Add(new Color(tone, .21f + .07f * delta.y + .075f * (v - .32f), Mathf.Repeat(phase, 1), 1));
            }
            Triangle(first, first + 1, first + 2);
            Triangle(first + 2, first + 1, first + 3);
        }

        void Stem(Cluster c, Vector3 a, Vector3 b, float startWidth, float endWidth)
        {
            Vector3 axis = (b - a).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var up = Vector3.Cross(axis, side);
            int first = positions.Count;
            for (int j = 0; j < 3; j++)
            {
                float angle = j * 2.094395f;
                Vector3 n = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                AddShootVertex(c, a + n * startWidth, n, -3, .5f);
                AddShootVertex(c, b + n * endWidth, n, -3, .5f);
                int i = first + 2 * j, next = first + 2 * ((j + 1) % 3);
                Triangle(i, next, i + 1);
                Triangle(next, next + 1, i + 1);
            }
        }

        void Bud(Cluster c, Vector3 root, Vector3 axis, float tone, float phase, float length)
        {
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var up = Vector3.Cross(axis, side);
            for (int j = 0; j < 3; j++)
            {
                float angle = phase + j * 2.4f;
                var radial = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                var dir = (axis * (j == 0 ? 1.7f : .55f) + radial).normalized;
                var span = length * (1 - .135f * j);
                var across = Vector3.Cross(dir, axis).normalized * (.245f * span);
                var mid = root + dir * (.47f * span);
                var n = (axis + radial * .42f + Vector3.up * .74f).normalized;
                int i = positions.Count;
                float dye = Mathf.Clamp01(tone + .16f * Mathf.Cos(angle));
                AddShootVertex(c, root, n, -1, dye);
                AddShootVertex(c, mid - across, n, -1, dye);
                AddShootVertex(c, mid + across, n, -1, dye);
                AddShootVertex(c, root + dir * span + Vector3.up * (.13f * span), n, -1, dye);
                Triangle(i, i + 1, i + 2);
                Triangle(i + 1, i + 3, i + 2);
            }
        }

        void AddShootVertex(Cluster c, Vector3 delta, Vector3 normal, int kind, float dye)
        {
            var p = c.centre + delta * c.radius;
            positions.Add(toMesh.MultiplyPoint3x4(p));
            normals.Add(toLocalNormal.MultiplyVector(normal).normalized);
            uv.Add(Vector2.zero);
            shape.Add(new Vector2(Mathf.Clamp01(.5f + .36f * (p.y - c.origin.y) / c.radius), kind));
            colors.Add(new Color(dye, .21f + .07f * delta.y, .3f, 1));
        }
    }
}
