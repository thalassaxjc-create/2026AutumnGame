using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        static MeshCollider WalkingSurface()
        {
            var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded)
                throw new InvalidOperationException("请先在编辑模式打开村庄。");
            var floor = GameObject.Find(RootName).transform.Find("地形 · 河湾与山脊/村台与溪岸/地面碰撞")
                .GetComponent<MeshCollider>();
            if (floor.sharedMesh != AssetDatabase.LoadAssetAtPath<Mesh>(ArtPath + "/Meshes/VillageWalk.asset"))
                throw new InvalidOperationException("村庄地面碰撞资源已变更。");
            return floor;
        }

        public static void RebuildAndCheckWalk()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅用于批处理。");
            EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
            BakeWalkOnly();
            ProbePassages();
            Verify();
        }

        [MenuItem("宣纸帘/河湾场景/只更新村庄地面碰撞")]
        internal static void BakeWalkOnly()
        {
            var floor = WalkingSurface();
            var source = new RiversideMesh();
            MakeVillageFloor(source);
            var mesh = SaveMesh("VillageWalk", source);
            floor.sharedMesh = mesh;
            AssetDatabase.SaveAssetIfDirty(mesh);
            Physics.SyncTransforms();
        }

        [MenuItem("宣纸帘/河湾场景/检查台阶转角通行")]
        internal static void ProbePassages()
        {
            var ground = WalkingSurface();
            var player = Object.FindFirstObjectByType<PlayerController>().GetComponent<CharacterController>();
            var actor = new GameObject("台阶边缘测试") { hideFlags = HideFlags.HideAndDontSave };
            var report = new List<string>();
            int checks = 0, blocked = 0;
            Directory.CreateDirectory("Logs/Riverside");
            try
            {
                Physics.SyncTransforms();
                actor.SetActive(false);
                var body = actor.AddComponent<CharacterController>();
                body.height = player.height;
                body.radius = player.radius;
                body.center = player.center;
                body.slopeLimit = player.slopeLimit;
                body.skinWidth = player.skinWidth;
                body.stepOffset = player.stepOffset;
                body.minMoveDistance = player.minMoveDistance;
                void Place(Vector3 position)
                {
                    body.enabled = false;
                    actor.transform.position = position;
                    actor.SetActive(true);
                    body.enabled = true;
                }
                Vector3 Walk(Vector3 direction, float speed, int frames, int hz)
                {
                    for (int i=0; i<frames; i++)
                        body.Move((direction*speed + Vector3.down*2f) / hz);
                    return actor.transform.position;
                }
                void Escape(string label, Vector3 point, int hz, bool detail=false)
                {
                    checks++;
                    float best = 0;
                    for (int k=0;k<8;k++)
                    {
                        var dir = Quaternion.Euler(0,k*45,0)*Vector3.forward;
                        Place(point);
                        Vector3 end = Walk(dir,7f,hz/5,hz);
                        float dist = Vector3.Dot(end-point,dir);
                        best = Mathf.Max(best,dist);
                        if (detail) report.Add($"{label} {hz}Hz {dir:F2}: {dist:F3} m -> {end:F4}");
                        if (!detail && best>.65f) break;
                    }
                    if (best<.65f)
                    {
                        blocked++;
                        report.Add($"STUCK {label} {hz}Hz {point:F5} {best:F3}m");
                    }
                }
                // Recorded position at the open end of the north cheek, facing east.
                var caught = new Vector3(-45.245708f,2.1f,31.499685f);
                foreach(int hz in new[]{30,60,120}) Escape("李家上岭阶",caught,hz,true);
                foreach(var f in Flights)
                foreach(int side in new[]{-1,1})
                foreach(int hz in new[]{30,60,120})
                foreach(float margin in new[]{-.08f,.017f,.042f,.23f})
                {
                    Vector2 aim = f.Foot+f.Right*(side*(f.Width*.5f-margin));
                    Vector3 along=Point(f.Forward,0);
                    Vector3 start=Origin+Point(aim,f.Low+body.height*.5f+body.skinWidth)-along*1.12f;
                    Place(start);
                    var stop = Walk(along,hz==30?10.5f:7f,hz/3,hz);
                    Vector3 back = Walk(-along,7f,hz/5,hz);
                    checks++;
                    if (Vector3.Dot(stop-back,along)<.48f)
                    {
                        report.Add($"REVERSE {f.Name} {side} {hz}Hz {margin}: {start:F4} -> {stop:F5} -> {back:F5}");
                        Escape(f.Name,stop,hz);
                    }
                }
                // Approach terrace corners only from clear ground, including both
                // sides of each upper landing. A short retreat can mean a narrow
                // lane, so only fail if there is no clear exit in any direction.
                int corners = 0;
                foreach (var terrace in Levels)
                foreach (var corner in terrace.Rim)
                for (int k=0; k<8; k++)
                {
                    var dir = Quaternion.Euler(0,k*45,0)*Vector3.forward;
                    var from = Origin+Point(corner,10)-dir*1.23f;
                    if (!ground.Raycast(new Ray(from,Vector3.down),out var hit,15) ||
                        hit.normal.y<.93f || Mathf.Abs(hit.point.y-terrace.Level)>.05f) continue;
                    body.enabled = false;
                    var start = hit.point + Vector3.up*(body.height*.5f+body.skinWidth);
                    var half = Vector3.up*(body.height*.5f-body.radius);
                    if (Physics.CheckCapsule(start-half,start+half,body.radius,~0,QueryTriggerInteraction.Ignore))
                        continue;
                    Place(start);
                    var touch = Walk(dir,10.5f,10,60);
                    var back = Walk(-dir,7f,12,60);
                    corners++;
                    if (Vector3.Dot(touch-back,dir)<.48f) Escape(terrace.Name,touch,60);
                }
                report.Insert(0,$"{Flights.Length} flights, {checks} checks, {corners} corner approaches, {blocked} blocked.");
                if (blocked > 0) throw new InvalidOperationException(report[0]);
                WalkFlights(player);
            }
            finally
            {
                Object.DestroyImmediate(actor);
                File.WriteAllLines("Logs/Riverside/passage-check.txt",report);
            }
        }
    }

    public class RiversidePassageTests
    {
        [Test]
        public void MossyPavingIsContinuousAndConfinedToStreets()
        {
            var scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
            var village = GameObject.Find(RiversideLayout.RootName).transform;
            var streets = village.Find("街巷 · 石板路");
            var material = AssetDatabase.LoadAssetAtPath<Material>(RiversideLayout.RoadMaterialPath);
            Assert.IsNotNull(material);
            foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_OcclusionMap", "_MetallicGlossMap" })
            {
                var map = material.GetTexture(slot);
                Assert.IsNotNull(map, slot);
                Assert.AreEqual(TextureWrapMode.Repeat, map.wrapMode, slot);
            }
            // The tea lane uses the same stone, with an extra baked contact mask.
            var tea = AssetDatabase.LoadAssetAtPath<Material>("Assets/NPRBakes/TeaLane_MossyRoad.mat");
            Assert.IsNotNull(tea);
            Assert.AreSame(material.shader, tea.shader);
            Assert.IsNotNull(tea.GetTexture("_NPRWorldMask"));
            foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_OcclusionMap", "_MetallicGlossMap" })
                Assert.AreSame(material.GetTexture(slot), tea.GetTexture(slot), slot);
            var lanes = streets.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(lanes.Length, Is.GreaterThan(0));
            foreach (var lane in lanes)
            {
                Assert.That(lane.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(material).Or.SameAs(tea), lane.name);
                var mesh = lane.sharedMesh;
                Assert.IsTrue(mesh.isReadable, mesh.name);
                var uv = mesh.uv;
                var points = mesh.vertices;
                Assert.AreEqual(points.Length, uv.Length, mesh.name);
                Assert.AreEqual(points.Length, mesh.tangents.Length, mesh.name);
                var seams = new Dictionary<Vector3,Vector2>();
                for (int i=0; i<points.Length; i++)
                {
                    if (!float.IsFinite(uv[i].x) || !float.IsFinite(uv[i].y))
                        Assert.Fail($"无效的道路 UV {mesh.name} {i}");
                    if (seams.TryGetValue(points[i],out Vector2 other) && (uv[i]-other).sqrMagnitude>1e-6f)
                        Assert.Fail($"路面和路沿的 UV 不连续 {mesh.name} {i}");
                    seams[points[i]]=uv[i];
                }
            }

            // Sample the saved triangles, independently of the generator. The long
            // texture axis must follow both the straight approach and the bend.
            void CheckDirection(string name, Vector2 from, Vector2 to)
            {
                var lane = streets.Find(name+"/Model").GetComponent<MeshFilter>();
                var mesh = lane.sharedMesh;
                var matrix = village.worldToLocalMatrix * lane.transform.localToWorldMatrix;
                var p = Array.ConvertAll(mesh.vertices, vertex => {
                    var world = matrix.MultiplyPoint3x4(vertex);
                    return new Vector2(world.x,world.z);
                });
                var triangles = mesh.triangles;
                var uv = mesh.uv;
                float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;
                Vector2 Sample(Vector2 point)
                {
                    for (int i=0; i<triangles.Length; i+=3)
                    {
                        int a=triangles[i], b=triangles[i+1], c=triangles[i+2];
                        Vector2 ab=p[b]-p[a], ac=p[c]-p[a], ap=point-p[a];
                        float area=Cross(ab,ac);
                        if (Mathf.Abs(area)<1e-6f) continue;
                        float u=Cross(ap,ac)/area, v=Cross(ab,ap)/area;
                        if (u>=-.0001f && v>=-.0001f && u+v<=1.0001f)
                            return uv[a]+u*(uv[b]-uv[a])+v*(uv[c]-uv[a]);
                    }
                    throw new AssertionException($"石板路上找不到采样点 {name} {point}");
                }
                var delta = Sample(to)-Sample(from);
                Assert.That(Mathf.Abs(delta.x)/Vector2.Distance(from,to),Is.InRange(.88f,1.12f),name);
                Assert.That(Mathf.Abs(delta.normalized.y),Is.LessThan(.18f),name);
            }
            CheckDirection("石板主街",new(11.95f,9.3f),new(11.88f,12.2f));
            CheckDirection("院门巷",new(-7.35f,-20.75f),new(-5.42f,-18.20f));
            CheckDirection("院门巷",new(-1.8f,-16.14f),new(.4f,-16.09f));
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial == material || r.sharedMaterial == tea)
                        Assert.IsTrue(r.transform.IsChildOf(streets), r.name);
        }

        [Test]
        public void CanTurnAwayFromEveryStairEntrance()
        {
            EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
            RiversideLayout.ProbePassages();
        }
    }
}
