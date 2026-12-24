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
        public void CanTurnAwayFromEveryStairEntrance()
        {
            EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
            RiversideLayout.ProbePassages();
        }
    }
}
