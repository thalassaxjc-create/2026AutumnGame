using System;
using System.Collections.Generic;
using UnityEngine;

// One binding pass when the village loads. Window positions follow the saved lot transforms,
// including mirrored houses. Only the existing property blocks persist after binding.
internal sealed class HewanWindowLight
{
    const int MaxPanes = 8; // Matches HuiWindows.hlsl.
    static readonly int Count = Shader.PropertyToID("_HuiWindowCount");
    static readonly int Centres = Shader.PropertyToID("_HuiWindowCentres");
    static readonly int Shapes = Shader.PropertyToID("_HuiWindowShapes");
    static readonly int Paper = Shader.PropertyToID("_HuiWindowPaper");

    readonly struct Pane
    {
        public readonly Vector3 centre;
        public readonly Vector2 outward;
        public readonly float halfWidth, halfHeight, strength;

        public Pane(float x, float y, float z, float nx, float nz, float w, float h, float tag)
        {
            centre = new Vector3(x, y, z);
            outward = new Vector2(nx, nz);
            halfWidth = w;
            halfHeight = h;
            // The brightest gallery bay, kiln windows and a few shopfronts have amber paper.
            bool amber = tag is .743f or .445f or .248f or .39f or .622f;
            strength = amber ? tag : -tag;
        }
    }

    readonly Transform buildings;
    readonly List<(MeshRenderer source, Vector4 centre, Vector4 shape)> windows = new(160);
    readonly Vector4[] centres = new Vector4[MaxPanes], shapes = new Vector4[MaxPanes];
    readonly float[] distances = new float[MaxPanes];

    internal HewanWindowLight(Transform village)
    {
        buildings = village.Find("01 建筑");
        if (!buildings) return;
        foreach (var filter in buildings.GetComponentsInChildren<MeshFilter>())
        {
            if (!filter.sharedMesh) continue;
            string id = filter.sharedMesh.name;
            if (!Models.TryGetValue(id, out var panes) ||
                !filter.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
            // Combined town meshes and the original courtyard use the FBX Z-up basis.
            bool zUp = id.StartsWith("Town_", StringComparison.Ordinal) || id == "V4_DoorsAndWindows";
            var t = filter.transform;
            foreach (var pane in panes)
            {
                Vector3 p = t.TransformPoint(pane.centre);
                var axis = pane.outward;
                Vector3 horizontal = t.TransformVector(zUp
                    ? new Vector3(-axis.y, axis.x, 0) : new Vector3(-axis.y, 0, axis.x));
                Vector3 vertical = t.TransformVector(zUp ? Vector3.forward : Vector3.up);
                Vector3 front = t.worldToLocalMatrix.transpose.MultiplyVector(zUp
                    ? new Vector3(axis.x, axis.y, 0) : new Vector3(axis.x, 0, axis.y)).normalized;
                windows.Add((r, new Vector4(p.x, p.y, p.z, pane.strength),
                    new Vector4(front.x, front.z, pane.halfWidth * horizontal.magnitude,
                        pane.halfHeight * vertical.magnitude)));
            }
        }
    }

    internal int Select(MeshRenderer target, float kind)
    {
        if (!buildings || (kind != 1 && kind != 12 && !target.transform.IsChildOf(buildings))) return 0;
        var bounds = target.bounds;
        int count = 0;
        foreach (var (source, centre, shape) in windows)
        {
            // Always retain the actual panes on this mesh, even when several lots overlap.
            float distance = source == target ? -1 : bounds.SqrDistance(centre);
            float reach = Mathf.Max(shape.z, shape.w) + 1.9f;
            if (distance > reach * reach) continue;
            int slot = count;
            while (slot > 0 && distances[slot - 1] > distance)
            {
                if (slot < MaxPanes)
                {
                    distances[slot] = distances[slot - 1];
                    centres[slot] = centres[slot - 1];
                    shapes[slot] = shapes[slot - 1];
                }
                --slot;
            }
            if (slot == MaxPanes) continue;
            distances[slot] = distance;
            centres[slot] = centre;
            shapes[slot] = shape;
            if (count < MaxPanes) ++count;
        }
        return count;
    }

    internal void Apply(MaterialPropertyBlock block, int count, string mesh)
    {
        block.SetFloat(Count, count);
        block.SetVectorArray(Centres, centres);
        block.SetVectorArray(Shapes, shapes);
        block.SetFloat(Paper, mesh == "V4_DoorsAndWindows" ? 2 : Models.ContainsKey(mesh) ? 1 : 0);
    }

    // Local rectangles from the UV0.y-marked quads in the non-readable village meshes.
    // Each row stores centre XYZ, outward direction in the horizontal plane, half sizes and UV tag.
    // The courtyard uses atlas tile (1,1). Only its two front quads flank the main door.
    static readonly Dictionary<string, Pane[]> Models = new(StringComparer.Ordinal)
    {
        ["V4_DoorsAndWindows"] = new Pane[] {
            new(.000275f, .000230f, .001925f, 0, -1, .000373f, .000623f, .622f),
            new(-.002425f, .000230f, .001925f, 0, -1, .000523f, .000623f, .559f),
        },
        ["Town_BambooHouse"] = new Pane[] {
            new(83.5406f, 7.9812f, 2.126f, -0.2924f, -0.9563f, 0.8535f, 0.9895f, 0.72f),
            new(81.738f, 8.5323f, 2.126f, -0.2924f, -0.9563f, 0.8535f, 0.9895f, 0.72f),
            new(79.9353f, 9.0834f, 2.126f, -0.2924f, -0.9563f, 0.8535f, 0.9895f, 0.72f),
            new(78.1327f, 9.6345f, 2.126f, -0.2924f, -0.9563f, 0.8535f, 0.9895f, 0.72f),
        },
        ["Town_CoveB"] = new Pane[] {
            new(-3.0532f, -3.4183f, 1.096f, 0.9272f, -0.3746f, 0.759f, 0.5885f, 0.52f),
        },
        ["Town_Herbalist"] = new Pane[] {
            new(36.0962f, 37.3835f, 4.7857f, 0.9613f, -0.2756f, 0.3725f, 0.461f, 0.31f),
            new(29.551f, 39.2603f, 4.7857f, -0.9613f, 0.2756f, 0.3725f, 0.461f, 0.31f),
            new(33.4993f, 35.208f, 3.794f, -0.2756f, -0.9613f, 0.9972f, 0.5765f, 0.559f),
        },
        ["Town_LanternEast"] = new Pane[] {
            new(-14.5555f, 75.4574f, 5.9163f, 0.2249f, 0.9744f, 0.3725f, 0.461f, 0.31f),
            new(-16.1203f, 68.6797f, 5.9163f, -0.2249f, -0.9744f, 0.3725f, 0.461f, 0.31f),
            new(-12.3028f, 72.948f, 3.458f, 0.9744f, -0.225f, 1.0194f, 0.5765f, 0.559f),
        },
        ["Town_LanternKitchen"] = new Pane[] {
            new(1.5493f, 68.089f, 3.397f, -0.0698f, -0.9976f, 0.5204f, 0.5765f, 0.559f),
        },
        ["Town_LiBamboo"] = new Pane[] {
            new(49.2258f, 37.5376f, 3.3274f, 0.9397f, -0.342f, 0.3725f, 0.461f, 0.31f),
            new(41.7168f, 40.2707f, 3.3274f, -0.9397f, 0.342f, 0.3725f, 0.461f, 0.31f),
            new(42.9608f, 37.1745f, 2.606f, -0.342f, -0.9397f, 1.003f, 0.637f, 0.622f),
            new(49.1087f, 37.1982f, 2.783f, 0.9397f, -0.342f, 0.607f, 0.4585f, 0.563f),
        },
        ["Town_MarketTerrace"] = new Pane[] {
            new(35.7146f, 58.8814f, 11.224f, -0.0872f, -0.9962f, 0.95f, 1.167f, 0.39f),
            new(33.5878f, 59.0675f, 11.224f, -0.0872f, -0.9962f, 0.95f, 1.167f, 0.39f),
            new(31.429f, 59.2563f, 11.224f, -0.0872f, -0.9962f, 0.95f, 1.167f, 0.39f),
            new(29.3539f, 59.4379f, 11.224f, -0.0872f, -0.9962f, 0.95f, 1.167f, 0.39f),
        },
        ["Town_RiversideB"] = new Pane[] {
            new(-9.7525f, 29.8427f, 2.1329f, 0.9998f, -0.0175f, 0.3725f, 0.461f, 0.31f),
            new(-15.9305f, 29.9505f, 2.1329f, -0.9998f, 0.0175f, 0.3725f, 0.461f, 0.31f),
            new(-11.9109f, 26.8579f, 1.224f, -0.0175f, -0.9998f, 0.79f, 0.586f, 0.52f),
        },
        ["Town_Steward"] = new Pane[] {
            new(16.4426f, 36.1831f, 6.3686f, 0.9563f, 0.2924f, 0.3725f, 0.461f, 0.31f),
            new(9.3574f, 34.0169f, 6.3686f, -0.9563f, -0.2924f, 0.3725f, 0.461f, 0.31f),
            new(15.8958f, 32.6995f, 4.014f, 0.2924f, -0.9563f, 0.604f, 0.655f, 0.233f),
            new(11.7587f, 31.4347f, 4.014f, 0.2924f, -0.9563f, 0.604f, 0.655f, 0.233f),
            new(15.8501f, 32.6813f, 6.6926f, 0.2924f, -0.9563f, 0.8541f, 1.0253f, 0.743f),
            new(13.8284f, 32.0633f, 6.6926f, 0.2924f, -0.9563f, 0.8541f, 1.0253f, 0.269f),
            new(11.8068f, 31.4452f, 6.6926f, 0.2924f, -0.9563f, 0.8541f, 1.0253f, 0.269f),
        },
        ["Town_StewardKitchen"] = new Pane[] {
            new(15.4234f, 40.1028f, 6.4308f, 0.9945f, 0.1045f, 0.3725f, 0.461f, 0.31f),
            new(8.6407f, 39.3899f, 6.4308f, -0.9945f, -0.1045f, 0.3725f, 0.461f, 0.31f),
            new(13.7088f, 38.3399f, 6.45f, 0.1045f, -0.9945f, 0.581f, 0.654f, 0.52f),
            new(10.4945f, 38.002f, 6.45f, 0.1045f, -0.9945f, 0.581f, 0.654f, 0.52f),
        },
        ["Trim_AlleyEnd"] = new Pane[] {
            new(-3.0485f, 2.1074f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_AlleyHome"] = new Pane[] {
            new(-3.19f, 2.5243f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.19f, 2.5243f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CoveA"] = new Pane[] {
            new(-3.661f, 3.4934f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.82f, 3.4934f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CoveC"] = new Pane[] {
            new(-3.699f, 2.5128f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.54f, 2.5128f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CoveD"] = new Pane[] {
            new(-3.881f, 3.983f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(4.04f, 3.983f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CoveE"] = new Pane[] {
            new(-3.3625f, 2.3767f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.2035f, 2.3767f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CreekBack"] = new Pane[] {
            new(-3.455f, 2.4163f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.614f, 2.4163f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_CreekHome"] = new Pane[] {
            new(-3.601f, 3.4733f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.442f, 3.4733f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_ForestHome"] = new Pane[] {
            new(-3.6795f, 2.327f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.8385f, 2.327f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternBackA"] = new Pane[] {
            new(-3.2595f, 3.1003f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.4185f, 3.1003f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternBackB"] = new Pane[] {
            new(-3.7905f, 3.5129f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.9495f, 3.5129f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternBackC"] = new Pane[] {
            new(-3.4925f, 2.376f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.6515f, 2.376f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternBackD"] = new Pane[] {
            new(-3.654f, 2.9743f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.813f, 2.9743f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternCourt"] = new Pane[] {
            new(-3.919f, 3.9096f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.76f, 3.9096f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LanternNorth"] = new Pane[] {
            new(-3.3965f, 3.5568f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.5555f, 3.5568f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_LotusHome"] = new Pane[] {
            new(-3.104f, 2.3018f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.263f, 2.3018f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_MillA"] = new Pane[] {
            new(-3.834f, 3.5208f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.834f, 3.5208f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_MillB"] = new Pane[] {
            new(-3.6525f, 2.1506f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_MillC"] = new Pane[] {
            new(-3.984f, 4.0579f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(4.143f, 4.0579f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_MillD"] = new Pane[] {
            new(-3.648f, 2.5538f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.489f, 2.5538f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_QuayHouse"] = new Pane[] {
            new(-3.528f, 3.7051f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.369f, 3.7051f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RidgeA"] = new Pane[] {
            new(-4.193f, 3.6914f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(4.034f, 3.6914f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RidgeB"] = new Pane[] {
            new(-2.914f, 2.741f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(2.755f, 2.741f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RidgeC"] = new Pane[] {
            new(-3.383f, 2.9808f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.224f, 2.9808f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RidgeD"] = new Pane[] {
            new(-3.8015f, 2.6532f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.6425f, 2.6532f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RiversideA"] = new Pane[] {
            new(-4.403f, 4.055f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(4.244f, 4.055f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_RiversideC"] = new Pane[] {
            new(-3.414f, 2.5452f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.573f, 2.5452f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_SouthernGate"] = new Pane[] {
            new(-3.9005f, 2.5661f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(4.0595f, 2.5661f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(-3.946f, 1.804f, 0, -1.0f, 0, 0.6585f, 0.488f, 0.52f),
        },
        ["Trim_SunTea"] = new Pane[] {
            new(-3.5685f, 2.2514f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.5685f, 2.2514f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_TwinHome"] = new Pane[] {
            new(-3.1655f, 3.5446f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.0065f, 3.5446f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["Trim_WestHome"] = new Pane[] {
            new(-3.3935f, 3.5057f, 0, -1.0f, 0, 0.3725f, 0.461f, 0.31f),
            new(3.2345f, 3.5057f, 0, 1.0f, 0, 0.3725f, 0.461f, 0.31f),
        },
        ["cedar_Front"] = new Pane[] {
            new(1.4791f, 1.524f, -0.048f, 0, -1.0f, 1.0326f, 0.5765f, 0.445f),
        },
        ["cedar_Gallery"] = new Pane[] {
            new(-2.083f, 1.1f, -0.077f, 0, -1.0f, 0.8415f, 0.8982f, 0.269f),
            new(2.083f, 1.1f, -0.077f, 0, -1.0f, 0.8415f, 0.8982f, 0.269f),
            new(0, 1.1f, -0.077f, 0, -1.0f, 0.8415f, 0.8982f, 0.743f),
        },
        ["courtyard_Front"] = new Pane[] {
            new(1.2901f, 1.524f, -0.048f, 0, -1.0f, 0.9007f, 0.5765f, 0.559f),
        },
        ["courtyard_Gallery"] = new Pane[] {
            new(-1.7927f, 1.1f, -0.077f, 0, -1.0f, 0.7242f, 0.8982f, 0.743f),
            new(0, 1.1f, -0.077f, 0, -1.0f, 0.7242f, 0.8982f, 0.269f),
            new(1.7927f, 1.1f, -0.077f, 0, -1.0f, 0.7242f, 0.8982f, 0.269f),
        },
        ["home_Front"] = new Pane[] {
            new(1.6781f, 1.524f, -0.048f, 0, -1.0f, 1.1715f, 0.5765f, 0.559f),
        },
        ["kiln_Front"] = new Pane[] {
            new(1.2393f, 1.524f, -0.048f, 0, -1.0f, 0.8652f, 0.5765f, 0.445f),
        },
        ["linen_Front"] = new Pane[] {
            new(1.6171f, 1.524f, -0.048f, 0, -1.0f, 1.129f, 0.5765f, 0.559f),
        },
        ["linen_Gallery"] = new Pane[] {
            new(-2.295f, 1.1f, -0.077f, 0, -1.0f, 0.9272f, 0.8982f, 0.743f),
            new(0, 1.1f, -0.077f, 0, -1.0f, 0.9272f, 0.8982f, 0.269f),
            new(2.295f, 1.1f, -0.077f, 0, -1.0f, 0.9272f, 0.8982f, 0.269f),
        },
        ["old_Front"] = new Pane[] {
            new(1.4847f, 1.524f, -0.048f, 0, -1.0f, 1.0366f, 0.5765f, 0.559f),
        },
        ["porcelain_Front"] = new Pane[] {
            new(1.4593f, 1.524f, -0.048f, 0, -1.0f, 1.0188f, 0.5765f, 0.559f),
        },
        ["porcelain_Gallery"] = new Pane[] {
            new(-2.0527f, 1.1f, -0.077f, 0, -1.0f, 0.8293f, 0.8982f, 0.269f),
            new(0, 1.1f, -0.077f, 0, -1.0f, 0.8293f, 0.8982f, 0.269f),
            new(2.0527f, 1.1f, -0.077f, 0, -1.0f, 0.8293f, 0.8982f, 0.743f),
        },
        ["store_Front"] = new Pane[] {
            new(1.5821f, 1.524f, -0.048f, 0, -1.0f, 1.1046f, 0.5765f, 0.445f),
        },
        ["tea_Front"] = new Pane[] {
            new(1.534f, 1.524f, -0.048f, 0, -1.0f, 1.071f, 0.5765f, 0.559f),
        },
    };
}
