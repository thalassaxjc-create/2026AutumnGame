using System;
using System.Linq;
using UnityEngine;

namespace GuiLian.Riverside
{
    // Map the masonry only. The bridge landing stores its riverbank before the wall.
    internal static class RiversideWallUV
    {
        // MossyBlockWall uses a 4 x 8 atlas. Keep each brick's cut faces on the same tile.
        static int TileIndex(Vector3 center, int index, int previous)
        {
            int hash = Mathf.RoundToInt(center.x * 313) * 359 ^ Mathf.RoundToInt(center.z * 197) * 41
                ^ Mathf.RoundToInt(center.y * 137) * 97 ^ index * 79;
            int tile = Mathf.Abs(hash % 32);
            return tile == previous ? (tile + 11) % 32 : tile;
        }

        // A stair side consists of tall, narrow boxes. Map the whole flight in metres
        // so joints line up across the boxes. Negative V marks the staggered courses
        // in StepStone. The separate cap blocks retain their own positive UVs.
        static void MapPost(Vector3[] p, Vector2[] uv, int start, int seed)
        {
            const float width = 1.16f;
            for (int face = 0; face < 6; face++)
            {
                int i = start + 4 * face;
                var n = Vector3.Cross(p[i+1] - p[i], p[i+2] - p[i+1]).normalized;
                for (int j = i; j < i+4; j++)
                {
                    var v = p[j];
                    if (face < 2)
                    {
                        uv[j] = new Vector2(v.x / width, 8 + v.z / .64f);
                        continue;
                    }
                    float u = Mathf.Abs(n.x) > .5f ? -n.x * v.z / width : n.z * v.x / width;
                    int offset = seed + (v.x > 0 ? 3 : 0);
                    uv[j] = new Vector2(u + offset % 4, (v.y + .022f) / .64f + offset % 8 - 16);
                }
            }
        }

        internal static bool Apply(Mesh mesh, bool stairSides = false, int wallSubmesh = 0)
        {
            var p = mesh.vertices;
            var uv = mesh.uv;
            var tangents = mesh.tangents;
            void Check(bool valid)
            {
                if (!valid) throw new InvalidOperationException("挡墙网格结构与 Masonry 不一致 " + mesh.name);
            }
            Check(wallSubmesh >= 0 && wallSubmesh < mesh.subMeshCount && mesh.subMeshCount >= 2);
            Check(p.Length == uv.Length && tangents.Length == p.Length);
            var indices = mesh.GetTriangles(wallSubmesh);
            var wall = mesh.GetSubMesh(wallSubmesh);
            int wallEnd = wall.firstVertex + wall.vertexCount;
            Check(indices.Length > 0 && wallEnd <= p.Length);
            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                if (slot == wallSubmesh) continue;
                var other = mesh.GetSubMesh(slot);
                Check(wallEnd <= other.firstVertex || other.firstVertex + other.vertexCount <= wall.firstVertex);
            }

            void Face(int i, Vector2 tile, float left, float right, float bottom, float top)
            {
                uv[i] = tile + new Vector2(left, bottom);
                uv[i+1] = tile + new Vector2(left, top);
                uv[i+2] = tile + new Vector2(right, top);
                uv[i+3] = tile + new Vector2(right, bottom);
            }

            int seed = stairSides ? Mathf.Abs(Mathf.RoundToInt(p[0].x * 127) + wallEnd) % 32 : 0;
            int index = seed, last = -1;
            for (int t = 0; t < indices.Length;)
            {
                int start = indices[t];
                Check(t + 6 <= indices.Length && start + 4 <= wallEnd);
                if (indices[t+3] == start)
                {
                    // Box starts with a horizontal quad, terrace backing with a
                    // vertical quad, and rocks with a sloping quad.
                    if (stairSides && p[start].y == p[start+1].y)
                    {
                        Check(t + 36 <= indices.Length && start + 24 <= wallEnd && indices[t+35] == start + 23);
                        MapPost(p, uv, start, seed);
                        t += 36;
                        continue;
                    }
                    if (!stairSides && p[start].x == p[start+1].x && p[start].z == p[start+1].z)
                    {
                        Face(start, Vector2.zero, .001f, .004f, .23f, .26f);
                        t += 6;
                        continue;
                    }
                    int sides = stairSides ? 5 : 6;
                    Check(t + 12 * sides <= indices.Length && start + 10 * sides <= wallEnd
                        && indices[t + 12 * sides - 1] == start + 10 * sides - 1);
                    for (int j = 0; j < 10 * sides; j++)
                        uv[start+j] = new Vector2(.42f + .08f * Mathf.Cos(j), 6.13f + .08f * Mathf.Sin(j));
                    t += 12 * sides;
                    continue;
                }

                // CutBlock emits eight sectors, each with a top triangle, bevel and side quad.
                const int sector = 3 + 4 + 4, sectorIndices = 3 + 6 + 6;
                Check(t + 8 * sectorIndices <= indices.Length && start + 8 * sector <= wallEnd
                    && indices[t + 8 * sectorIndices - 1] == start + 8 * sector - 1);
                var center = p[start];
                var along = (p[start+10] - p[start+7]).normalized;
                var inward = new Vector3(-along.z, 0, along.x);
                float width = 2 * Vector3.Dot(center - p[start + 6 * sector + 7], along);
                float depth = 2 * Vector3.Dot(center - p[start+7], inward);
                Check(width > .01f && depth > .02f);
                bool cap = center.y - p[start+7].y < .38f;
                float shoulder = cap ? .874f : .923f;
                last = TileIndex(center, index++, last);
                var tile = new Vector2(last % 4, last / 4);
                for (int side = 0; side < 8; side++)
                {
                    int i = start + side * sector;
                    Check(indices[t + side * sectorIndices] == i && p[i] == center);
                    for (int j = i; j < i+3; j++)
                    {
                        var delta = p[j] - center;
                        uv[j] = tile + new Vector2(.5f + .987f * Vector3.Dot(delta, along) / width,
                            .5f - .881f * Vector3.Dot(delta, inward) / depth);
                    }
                    // Narrow chips use the corresponding margin of the front face.
                    (float left, float right) = side switch
                    {
                        1 or 5 => (.848f, .983f),
                        3 or 7 => (.017f, .152f),
                        2 or 6 => cap ? (.079f, .921f) : (.236f, .764f),
                        _ => (.008f, .992f)
                    };
                    Face(i+7, tile, left, right, .012f, shoulder);
                    var edge = p[i+10] - p[i+7];
                    for (int j = i+3; j < i+7; j++)
                    {
                        float u = Vector3.Dot(p[j] - p[i+8], edge) / edge.sqrMagnitude;
                        uv[j] = tile + new Vector2(Mathf.Lerp(left, right, u),
                            p[j].y < center.y - .002f ? shoulder : .942f);
                    }
                }
                t += 8 * sectorIndices;
            }

            if (uv.SequenceEqual(mesh.uv)) return false;
            mesh.uv = uv;
            mesh.RecalculateTangents();
            // Only replace the wall's tangent basis. Preserve all neighbouring surfaces.
            Array.Copy(mesh.tangents, wall.firstVertex, tangents, wall.firstVertex, wall.vertexCount);
            mesh.tangents = tangents;
            return true;
        }
    }
}
