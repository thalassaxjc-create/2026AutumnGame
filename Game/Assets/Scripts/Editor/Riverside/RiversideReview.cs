using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        public static void BuildAndReview()
        {
            Build();
            Overview();
        }

        static Scene World()
        {
            Scene scene=SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
            return scene.isLoaded?scene:EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        }

        [MenuItem("宣纸帘/河湾场景/俯瞰整个村落")]
        public static void FrameMap()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(!SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath).isLoaded &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            World(); var v=SceneView.lastActiveSceneView;
            if(v!=null) {v.LookAt(Origin+P(-21,4,24),Quaternion.Euler(38,17,0),77,true,true); v.Repaint();}
        }

        [MenuItem("宣纸帘/河湾场景/检查入口与采竹通路")]
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(!SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath).isLoaded && !Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene=World();
            Physics.SyncTransforms();
            T[] All<T>() where T:Component =>scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(false)).ToArray();
            Transform root=GameObject.Find(RootName).transform;
            var doors=All<DoorTransition>(); var spawns=All<SceneSpawnPoint>();
            var merchants=All<VillageMarketDialogue>();
            var forest=All<BambooHarvest>().Single();
            var stalks=forest.GetComponentsInChildren<ChopableBamboo>().Where(c=>c.enabled).ToArray();
            if(doors.Length!=3 || spawns.Select(s=>s.SpawnId).Distinct().Count()!=5 || merchants.Length!=7 || stalks.Length!=6)
                throw new InvalidOperationException($"场景交互数异常 门 {doors.Length} 出生点 {spawns.Length} 商贩 {merchants.Length} 竹 {stalks.Length}");
            var ground = root.GetComponentsInChildren<Collider>().Where(c=>c.name=="地面碰撞" || c.name=="通行桥板").ToArray();
            bool Support(Vector3 w,out float y)
            {
                y=float.NegativeInfinity;
                var ray=new Ray(new Vector3(w.x,12,w.z),Vector3.down);
                foreach(var c in ground) if(c.Raycast(ray,out var hit,22) && hit.normal.y>.75f)y=Mathf.Max(y,hit.point.y);
                return y> -1f;
            }
            var player=All<PlayerController>().Single();
            var targets=new List<Transform>(doors.Select(d=>d.transform));
            targets.AddRange(spawns.Select(s=>s.transform)); targets.AddRange(merchants.Select(n=>n.transform));
            targets.Add(GameObject.Find("村口大爷").transform); targets.Add(GameObject.Find("舅舅").transform);
            targets.Add(GameObject.Find("斑竹地入口").transform);
            var candidates=forest.transform.Cast<Transform>().Where(t=>t.name.StartsWith("Bamboo_",StringComparison.Ordinal)).ToArray();
            if(candidates.Length!=90)throw new InvalidOperationException("原竹林的候选竹根数量有变。");
            targets.AddRange(candidates);
            targets.AddRange(All<VillageSignpostDialogue>().Select(sign=>sign.transform));
            foreach(var p in spawns.Select(s=>s.transform).Append(player.transform))
                if(!Support(p.position,out float y)||Mathf.Abs(p.position.y-1-y)>.3f)
                    throw new InvalidOperationException("出生点脚下缺少可行走地面 "+p.name);
            // Flood from the actual village entrance using a capsule footprint. This detects severed
            // banks, paved-over doorways, fenced-in vendors and isolated daily spawn points.
            var ignore=new HashSet<Collider>(player.GetComponentsInChildren<Collider>());
            var hitBuffer=new Collider[32];
            const float grid=.70f;
            Vector2Int Cell(Vector3 pos)=>new(Mathf.RoundToInt((pos.x-Origin.x)/grid),Mathf.RoundToInt((pos.z-Origin.z)/grid));
            Vector3 Center(Vector2Int c)=>Origin+P(c.x*grid,0,c.y*grid);
            var explored=new HashSet<Vector2Int>();
            var reached=new HashSet<Vector2Int>();
            var queue=new Queue<Vector2Int>();
            Vector2Int start=Cell(player.transform.position);
            explored.Add(start); reached.Add(start); queue.Enqueue(start);
            Vector2Int[] steps={Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
            while(queue.Count>0)
            {
                var at=queue.Dequeue();
                foreach(var step in steps)
                {
                    Vector2Int cell=at+step;
                    if(!explored.Add(cell))continue;
                    Vector3 p=Center(cell); if(!Support(p,out float y)) continue;
                    p.y=y+.38f;
                    int hits=Physics.OverlapCapsuleNonAlloc(p,p+Vector3.up, .26f,hitBuffer,~0,QueryTriggerInteraction.Ignore);
                    bool clear=true;
                    for(int i=0;i<hits && clear;i++) if(!ignore.Contains(hitBuffer[i]) && Array.IndexOf(ground,hitBuffer[i])<0) clear=false;
                    if(clear){ reached.Add(cell); queue.Enqueue(cell); }
                }
            }
            var missing=new List<string>();
            foreach(var target in targets)
            {
                Vector2Int cell=Cell(target.position);
                float radius=target.GetComponent<DoorTransition>()!=null?1.15f:1.8f;
                bool near=false;
                for(int dx=-3;dx<=3;dx++)for(int dz=-3;dz<=3;dz++)
                {
                    var c=cell+new Vector2Int(dx,dz);
                    Vector3 delta=Center(c)-target.position;delta.y=0;
                    if(reached.Contains(c)&&delta.magnitude<=radius)near=true;
                }
                if(!near) missing.Add(target.name);
            }
            if(missing.Count>0)throw new InvalidOperationException("从村口无法走到 "+string.Join("、",missing));
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Model"))
                if(filter.sharedMesh==null || !PrefabUtility.IsPartOfPrefabInstance(filter) || filter.GetComponent<Renderer>().sharedMaterial==null)
                    throw new InvalidOperationException("模型引用丢失 "+filter.transform.parent.name);
            Directory.CreateDirectory("Logs/Riverside");
            File.WriteAllText("Logs/Riverside/layout-check.txt",$"Playable grid cells {reached.Count}; reachable targets {targets.Count}; doors {doors.Length}; spawns {spawns.Length}; vendors {merchants.Length}; harvest stalks {stalks.Length}; reachable daily candidates {candidates.Length}.");
            Debug.Log(File.ReadAllText("Logs/Riverside/layout-check.txt"));
        }

        [MenuItem("宣纸帘/河湾场景/导出村落全景图")]
        public static void Overview()
        {
            if(!SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath).isLoaded && !Application.isBatchMode &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene=World(); var root=GameObject.Find(RootName);
            var cameraObject=new GameObject("全景图临时相机"){hideFlags=HideFlags.HideAndDontSave};
            var camera=cameraObject.AddComponent<Camera>();
            camera.enabled=false; camera.orthographic=true;camera.allowHDR=false;camera.allowMSAA=true;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color32(246,246,235,255);
            camera.nearClipPlane=.2f;camera.farClipPlane=480;
            Quaternion angle=Quaternion.Euler(37,17,0);
            Vector3 right=angle*Vector3.right, up=angle*Vector3.up, forward=angle*Vector3.forward;
            float minX=float.MaxValue,minY=float.MaxValue,maxX=float.MinValue,maxY=float.MinValue,minZ=float.MaxValue;
            void Fit(Vector3 v)
            {
                float x=Vector3.Dot(v,right),y=Vector3.Dot(v,up);
                minX=Mathf.Min(minX,x);maxX=Mathf.Max(maxX,x);minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);minZ=Mathf.Min(minZ,Vector3.Dot(v,forward));
            }
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Model"))
                foreach(var v in filter.sharedMesh.vertices)Fit(filter.transform.TransformPoint(v));
            const int w=1800,h=1200;
            camera.aspect=w/(float)h;camera.orthographicSize=Mathf.Max((maxY-minY)*.50f,(maxX-minX)*.5f/camera.aspect)*1.05f;
            camera.transform.SetPositionAndRotation(right*((minX+maxX)*.5f)+up*((minY+maxY)*.5f)+forward*(minZ-20),angle);
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var old=RenderTexture.active;bool fog=RenderSettings.fog;
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float originalDistance=pipeline==null?0:pipeline.shadowDistance;
            var labels=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>(true)).Where(c=>c.enabled).ToArray();
            try
            {
                foreach(var label in labels)label.enabled=false;
                RenderSettings.fog=false;
                if(pipeline!=null)pipeline.shadowDistance=255;
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();
                Directory.CreateDirectory("场景设计");
                File.WriteAllBytes("场景设计/河湾村全景.png",image.EncodeToPNG());
            }
            finally
            {
                foreach(var label in labels)label.enabled=true;
                if(pipeline!=null)pipeline.shadowDistance=originalDistance;
                camera.targetTexture=null; RenderTexture.active=old;RenderSettings.fog=fog;
                Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);
            }
        }
    }
}
