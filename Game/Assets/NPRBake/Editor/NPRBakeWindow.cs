using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NprBakeKit {
public class NPRBakeWindow : EditorWindow {
    const string Dir = "Assets/NPRBakes";
    [SerializeField] GameObject ground,blockers;
    int tab=0,samples=32,resolution=128,channel=3;
    float fraction=.12f,skyDistance=30,aoDistance=1.5f,bias=.03f;
    bool assign;
    string report="";
    Vector2 scroll;
    [SerializeField] Texture2D lastTexture;
    [SerializeField] Vector4 rect;
    static readonly string[] Channels={"R","G","B","A"};
    static string[] Names(int[] ns)=>Array.ConvertAll(ns,n=>n.ToString());
    static readonly int[] Res={64,128,256,512,1024,2048}, N={8,16,32,64,128};
    [MenuItem("宣纸帘/渲染风格/NPR 烘焙")]
    [MenuItem("Tools/NPR Bake/打开烘焙面板")]
    static void Open(){
        var w=GetWindow<NPRBakeWindow>("NPR Bake");
        w.minSize=new Vector2(352,390);
    }
    static void InitDir(){
        if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets","NPRBakes");
    }
    void OnGUI(){
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(6);
        int t=GUILayout.Toolbar(tab,new[]{"模型顶点 AO","地表 World Mask"});
        if(tab!=t){tab=t;report="";}
        EditorGUILayout.Space(8);
        samples=EditorGUILayout.IntPopup("每点采样数",samples,Names(N),N);
        if(tab==0){
            EditorGUILayout.HelpBox("选中 Project 中的模型，或 Hierarchy 中的静态模型。每个独立 Mesh 计算自身遮挡，生成新的 .asset 副本。顶点稀疏的大平面建议使用 Blender 贴图。",MessageType.Info);
            fraction=EditorGUILayout.Slider("半径 / 最长边",fraction,.01f,.6f);
            channel=EditorGUILayout.Popup("AO 写入通道",channel,Channels);
            assign=EditorGUILayout.ToggleLeft("将副本赋给所选场景实例（可撤销）",assign);
            EditorGUILayout.HelpBox("副本会改写顶点色 "+Channels[channel]+" 通道。河湾模型的 RGB 常用于配色，优先使用未占用的 A。请避开专用树叶、风动和摊位模型。",MessageType.Warning);
            if(GUILayout.Button("烘焙选中模型",GUILayout.Height(32)))Run(()=>{
                var set=new HashSet<Mesh>();
                var targets=new HashSet<MeshFilter>();
                foreach(Object o in Selection.objects){
                    if(o is Mesh m)set.Add(m);
                    if(o is GameObject root){
                        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){
                            if(!f.sharedMesh)continue;
                            set.Add(f.sharedMesh);
                            if(!EditorUtility.IsPersistent(f)&&f.gameObject.scene.IsValid()&&f.gameObject.scene.isLoaded&&
                               !UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(f.gameObject.scene))targets.Add(f);
                        }
                    }
                }
                if(set.Count==0)throw new Exception("请选中包含 MeshFilter 的物体或 Mesh 资产。暂不处理蒙皮模型。");
                int done=0,failed=0,linked=0;
                var map=new Dictionary<Mesh,Mesh>();
                foreach(var mesh in set){
                    try{map.Add(mesh,SaveModel(mesh,samples,fraction,channel));done++;}
                    catch(OperationCanceledException){throw;}
                    catch(Exception e){failed++;Debug.LogWarning(mesh.name+" | "+e.Message);}
                }
                if(assign)foreach(var f in targets){
                    if(!map.TryGetValue(f.sharedMesh,out var result))continue;
                    Undo.RecordObject(f,"Assign NPR AO mesh");
                    f.sharedMesh=result;
                    if(PrefabUtility.IsPartOfPrefabInstance(f))PrefabUtility.RecordPrefabInstancePropertyModifications(f);
                    linked++;
                }
                if(done==0)throw new Exception("没有可用结果，请看 Console。");
                report="生成 "+done+" 个 Mesh，跳过 "+failed+" 个，更新 "+linked+" 个实例。在版画或柔和插画材质的“NPR 烘焙”启用顶点 AO，选 "+Channels[channel]+" 通道。";
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(Dir));
            });
            if(GUILayout.Button("创建顶点 AO 查看材质"))Run(()=>{
                var mat=Preview(channel,null,new Vector4(0,0,1,1));
                report="已创建 "+mat.name+"。拖到使用烘焙 Mesh 的副本上检查。";
            });
        }else{
            EditorGUILayout.HelpBox("两个根物体请分开。地面只放可行走表面，遮挡组放静态墙体、树冠代理和石块。自动使用世界 XZ 范围，每个位置只采最高地表。不需要碰撞体。",MessageType.Info);
            ground=(GameObject)EditorGUILayout.ObjectField("地面根物体",ground,typeof(GameObject),true);
            blockers=(GameObject)EditorGUILayout.ObjectField("静态遮挡根物体",blockers,typeof(GameObject),true);
            resolution=EditorGUILayout.IntPopup("长边分辨率",resolution,Names(Res),Res);
            skyDistance=EditorGUILayout.FloatField("天光检测距离",skyDistance);
            aoDistance=EditorGUILayout.FloatField("局部 AO 半径",aoDistance);
            bias=EditorGUILayout.FloatField("地表上移量",bias);
            EditorGUILayout.HelpBox("每个三角形均双面遮挡。透明树叶卡片请换成稀疏低模代理。R 为天光可见度，G 为近距离可见度，B 为有效地面。",MessageType.None);
            if(GUILayout.Button("生成地表遮罩",GUILayout.Height(32)))Run(()=>{
                lastTexture=BakeWorld(ground,blockers,resolution,samples,skyDistance,aoDistance,bias,out rect);
                report=AssetDatabase.GetAssetPath(lastTexture)+"  ·  "+lastTexture.width+" × "+lastTexture.height+"。把图拖进地面材质的“NPR 烘焙”，自动读取同名 JSON。";
                EditorGUIUtility.PingObject(lastTexture);
            });
            if(lastTexture){
                EditorGUILayout.LabelField("范围向量  (minX, minZ, sizeX, sizeZ)");
                EditorGUILayout.SelectableLabel(Vec(rect),GUILayout.Height(20));
                if(GUILayout.Button("复制范围"))EditorGUIUtility.systemCopyBuffer=Vec(rect);
                if(GUILayout.Button("为这张图创建地表查看材质"))Run(()=>{
                    var mat=Preview(5,lastTexture,rect);
                    report="已创建 "+mat.name+"。用于网格地面副本，或与地图同范围的 Plane。";
                });
                Rect p=GUILayoutUtility.GetRect(100,172,GUILayout.ExpandWidth(true));
                EditorGUI.DrawPreviewTexture(p,lastTexture,null,ScaleMode.ScaleToFit);
                EditorGUILayout.LabelField("打包图预览，单通道请在 Shader 中查看。",EditorStyles.miniLabel);
            }
        }
        if(!string.IsNullOrEmpty(report))EditorGUILayout.HelpBox(report,MessageType.Info);
        EditorGUILayout.LabelField("输出目录   "+Dir,EditorStyles.miniLabel);
        EditorGUILayout.EndScrollView();
    }
    internal static Material Preview(int channel,Texture2D texture,Vector4 bounds){
        InitDir();
        var shader=Shader.Find("NPR Bake/Preview");
        if(!shader)throw new Exception("未找到 NPR Bake/Preview，请检查导入的 Shader。");
        string dest=AssetDatabase.GenerateUniqueAssetPath(Dir+(texture?"/Check_Ground.mat":"/Check_Vertex.mat"));
        var mat=new Material(shader);
        try {
            mat.SetVector("_MapRect",bounds);mat.SetFloat("_Mode",channel);
            if(texture)mat.SetTexture("_Mask",texture);
            SaveCopy(mat,dest);
            EditorGUIUtility.PingObject(mat);
            return mat;
        } finally { if(mat && !EditorUtility.IsPersistent(mat)) DestroyImmediate(mat); }
    }
    static void SaveCopy(Object copy,string dest){
        copy.name=Path.GetFileNameWithoutExtension(dest);
        AssetDatabase.CreateAsset(copy,dest);
        if(!EditorUtility.IsPersistent(copy)) throw new IOException("无法保存 "+dest);
    }
    void Run(Action fn){
        if(EditorApplication.isPlayingOrWillChangePlaymode){report="请退出运行模式。";return;}
        try{fn();}
        catch(OperationCanceledException){report="已取消。此前生成的副本保留在输出目录。";}
        catch(Exception e){report=e.Message;Debug.LogException(e);}
        finally{EditorUtility.ClearProgressBar();}
    }
    static string Vec(Vector4 v)=>string.Format(CultureInfo.InvariantCulture,"({0:R}, {1:R}, {2:R}, {3:R})",v.x,v.y,v.z,v.w);
    internal static Mesh SaveModel(Mesh mesh,int count,float radius,int channel){
        var c=Rays.Model(mesh,count,radius,channel);
        string clean=System.Text.RegularExpressions.Regex.Replace(mesh.name,@"[^\w\-]","_");
        if(clean.Length>50)clean=clean.Substring(0,50);
        InitDir();
        var dest=AssetDatabase.GenerateUniqueAssetPath(Dir+"/"+clean+"_AO_"+Channels[channel]+".asset");
        var result=Instantiate(mesh);
        try {
            result.colors=c;
            SaveCopy(result,dest);
            return result;
        } finally { if(result && !EditorUtility.IsPersistent(result)) DestroyImmediate(result); }
    }
    static Rays.Tree Geometry(GameObject root){
        var list=new List<Rays.Tri>();
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(false)){
            if(!f.gameObject.activeInHierarchy||!f.sharedMesh)continue;
            var render=f.GetComponent<MeshRenderer>();
            if(render && !render.enabled)continue;
            Rays.AddMesh(list,f.sharedMesh,f.transform.localToWorldMatrix);
        }
        foreach(var t in root.GetComponentsInChildren<Terrain>(false))
            if(t.enabled && t.terrainData)Rays.AddTerrain(list,t);
        return new Rays.Tree(list);
    }
    [Serializable] class Info {
        public Vector4 minX_minZ_sizeX_sizeZ;
        public int width,height,samples;
        public float farDistance,localRadius,bias;
        public string channels="R sky visibility; G near visibility; B valid ground. +X right, +Z up.";
    }
    internal static bool TryReadBounds(Texture texture,out Vector4 bounds){
        bounds=default;
        if(!texture) return false;
        string path=Path.ChangeExtension(AssetDatabase.GetAssetPath(texture),".json");
        if(!File.Exists(path)) return false;
        try {
            var data=JsonUtility.FromJson<Info>(File.ReadAllText(path));
            if(data==null || data.width!=texture.width || data.height!=texture.height)return false;
            var size=data.minX_minZ_sizeX_sizeZ;
            if(!(size.z>0 && size.w>0) || !float.IsFinite(size.sqrMagnitude))return false;
            bounds=size;
            return true;
        } catch(Exception e) when(e is IOException || e is ArgumentException || e is UnauthorizedAccessException){
            return false;
        }
    }
    internal static Texture2D BakeWorld(GameObject ground,GameObject props,int res,int count,float sky,float local,float shift,out Vector4 rect){
        if(!ground||!props||!ground.scene.IsValid()||!props.scene.IsValid()||ground.scene!=props.scene)
            throw new Exception("请从同一场景拖入地面和遮挡根物体。");
        if(ground.transform.IsChildOf(props.transform)||props.transform.IsChildOf(ground.transform))
            throw new Exception("两个根物体不能相同或互为父子。");
        if(!(shift>0 && local>shift && sky>=local && sky<1000000))
            throw new Exception("需要 0 < 地表上移量 < 局部半径 ≤ 天光检测距离。");
        var floor=Geometry(ground);var blocks=Geometry(props);
        Vector3 size=floor.Max-floor.Min;
        if(size.x<.001f||size.z<.001f)throw new Exception("地面需要有 XZ 面积。");
        rect=new Vector4(floor.Min.x,floor.Min.z,size.x,size.z);
        float pix=res/Mathf.Max(size.x,size.z);
        int w=Mathf.Max(1,Mathf.RoundToInt(pix*size.x)),h=Mathf.Max(1,Mathf.RoundToInt(pix*size.z));
        var result=Rays.World(floor,blocks,w,h,count,sky,local,shift);
        InitDir();
        string path=AssetDatabase.GenerateUniqueAssetPath(Dir+"/World_"+Guid.NewGuid().ToString("N").Substring(0,8)+".png");
        string json=Path.ChangeExtension(path,".json");
        if(File.Exists(path)||File.Exists(json))throw new IOException("发生重名，请再试一次。");
        var tmp=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
        try{
            tmp.SetPixels32(result);tmp.Apply(false,false);
            File.WriteAllBytes(path,tmp.EncodeToPNG());
        }finally{DestroyImmediate(tmp);}
        var meta=new Info{minX_minZ_sizeX_sizeZ=rect,width=w,height=h,samples=count,farDistance=sky,localRadius=local,bias=shift};
        File.WriteAllText(json,JsonUtility.ToJson(meta,true));
        AssetDatabase.ImportAsset(json,ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture=false;importer.wrapMode=TextureWrapMode.Clamp;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=false;
        importer.npotScale=TextureImporterNPOTScale.None;importer.filterMode=FilterMode.Bilinear;
        importer.alphaSource=TextureImporterAlphaSource.None;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
}
