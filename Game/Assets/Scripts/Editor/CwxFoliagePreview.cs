using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

[InitializeOnLoad] static class CwxFoliagePreview
{
    const string D = "Logs/BambooHarvest/CwxStoneGarden/";
    static CwxFoliagePreview(){ EditorApplication.update+=Poll; }
    static void Poll(){
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(D+"shot"))return;
        string tag = File.ReadAllText(D+"shot").Trim(); File.Delete(D+"shot");
        string log = D+tag+".log";
        void Log(string s)=>File.AppendAllText(log,s+"\n");
        var scene=SceneManager.GetActiveScene();
        bool async=ShaderUtil.allowAsyncCompilation;
        GameObject go=null;
        try{
            File.WriteAllText(log,scene.name+" dirty="+scene.isDirty+"\n");
            if(scene.path!=SceneTransitionState.WorldScenePath || scene.isDirty) return;
            var source=Resources.Load<GameObject>("Rendering/HewanScenery");
            var meshes=source.GetComponentsInChildren<MeshFilter>().Where(m=>m.name.EndsWith("_Leaves")).ToArray();
            Log("foliage vertices="+meshes.Sum(m=>(long)m.sharedMesh.vertexCount)+" triangles="+meshes.Sum(m=>(long)m.sharedMesh.GetIndexCount(0)/3));Log("leaf meshes "+meshes.Length+" count with uv2 "+meshes.Count(m=>m.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)));
            bool meadow=tag.StartsWith("meadow-",StringComparison.Ordinal);
            if(!meadow) ShaderUtil.allowAsyncCompilation=false;
            PrintStyleRuntime.Initialize();
            go=new GameObject("CwxCamera",typeof(Camera),typeof(UniversalAdditionalCameraData)){hideFlags=HideFlags.HideAndDontSave};
            var cam=go.GetComponent<Camera>();
            cam.enabled=false;cam.aspect=16f/9;cam.fieldOfView=44;cam.nearClipPlane=.15f;cam.farClipPlane=600;
            using (var rig=new VillageLighting(cam)){
                void Shot(string key, Vector3 target, float dist, float pitch,float yaw,float hour){
                    rig.Apply(hour);
                    var q=Quaternion.Euler(pitch,yaw,0);
                    cam.transform.SetPositionAndRotation(target-q*Vector3.forward*dist,q);
                    PrintStyleValidation.Render(cam,D+tag+"-"+key+".png"); Log("rendered "+key);
                }
                if(meadow){
                    rig.Apply(11);
                    HewanTreePreview.RenderMeadow(cam,D+tag+"-");
                    return;
                }
                Shot("bank",new Vector3(-50,2.22f,22.45f),14.6f,34,0,11);
                Shot("path",new Vector3(-41,1.65f,24),23,36,0,11);
                Shot("street",new Vector3(-36.2f,1.8f,32.2f),17.6f,36,0,11);
                Shot("gate",new Vector3(7.6f,3.2f,59),21,34,0,11);
                Shot("evening",new Vector3(-50,2.22f,22.45f),16.3f,34,0,17);
                Shot("south",new Vector3(-36,1.7f,18),17,34,0,11);
                var renderers=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.sharedMaterial);
                File.WriteAllLines(D+tag+".txt",renderers.Where(r=>r.sharedMaterial.name=="CourtyardStone"||r.name.Contains("CherryBank")||r.name.Contains("Hills_-2_0")).Select(r=>r.name+" "+r.bounds+" "+r.sharedMaterial.shader.name));
                foreach(var sh in renderers.Select(r=>r.sharedMaterial.shader).Distinct()){
                    if(!sh)continue;
                    if(sh.name.Contains("GuiLian")||sh.name.StartsWith("Game/")||ShaderUtil.ShaderHasError(sh))
                        Log(sh.name+" errors="+ShaderUtil.ShaderHasError(sh));
                    foreach(var msg in ShaderUtil.GetShaderMessages(sh).Take(3)) Log(msg.severity+" "+msg.file+" "+msg.line+" "+msg.message);
                }
            }
        }catch(Exception e){Log(e.ToString());}
        finally{ if(go)Object.DestroyImmediate(go);ShaderUtil.allowAsyncCompilation=async;Log("done dirty="+scene.isDirty); }
    }
}