using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using static GuiLian.Riverside.RiversideMesh;
using static GuiLian.Riverside.RiversideModels;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        internal const string RootName="河湾山村";
        const string ArtPath="Assets/Art/Riverside";
        internal static readonly Vector3 Origin=new(-35,0,16);
        readonly Dictionary<string,GameObject> prefabs=new();
        readonly Dictionary<string,Transform> inherited;
        readonly Transform map;
        readonly Material matte;

        RiversideLayout(Scene scene,Transform existingMap=null)
        {
            inherited=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true))
                .GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            map=existingMap!=null?existingMap:Group(null,RootName);
            if(existingMap==null) map.position=Origin;
            EnsureFolder(ArtPath,"Meshes"); EnsureFolder(ArtPath,"Models");
            string path=ArtPath+"/VillagePaint.mat";
            matte=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(matte==null)
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(ArtPath+"/RiversidePaint.shader");
                if(shader==null || !shader.isSupported) throw new InvalidOperationException("河湾着色器无法加载");
                matte=new Material(shader){name="河湾哑光设色"};
                AssetDatabase.CreateAsset(matte,path);
            }
        }

        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放模式。");
            Scene world=EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath,OpenSceneMode.Single);
            if(world.GetRootGameObjects().Any(g=>g.name==RootName))
                throw new InvalidOperationException("河湾布局已经保存。可以直接在场景中移动物件和替换 Model。");
            var village=new RiversideLayout(world);
            village.Landscape();
            Physics.SyncTransforms();
            village.Paths(Group(village.map,"街巷 · 石板路"));
            village.Town();
            village.FinishTerraces();
            village.Connect();
            village.RemoveOldScenery();
            village.PlaceGuidance();
            village.Lighting();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(world);
            if(!EditorSceneManager.SaveScene(world)) throw new IOException("WorldScene 保存失败。");
            Verify();
        }

        static void EnsureFolder(string path,string child)
        {
            if(!AssetDatabase.IsValidFolder(path+"/"+child)) AssetDatabase.CreateFolder(path,child);
        }

        internal static Transform Group(Transform owner,string name)
        {
            var t=new GameObject(name).transform;
            if(owner!=null) t.SetParent(owner,false);
            return t;
        }

        static Transform Lot(Transform parent,string name,Vector3 pos,Quaternion rot)
        {
            Transform t=Group(parent,name);
            t.SetLocalPositionAndRotation(pos,rot);
            return t;
        }

        Transform Lot(Transform parent,string name,float x,float z,float yaw=0)=>
            Lot(parent,name,At(x,z),Quaternion.Euler(0,yaw,0));

        static Mesh SaveMesh(string key, RiversideMesh brush)
        {
            string path = ArtPath + "/Meshes/" + key + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var mesh = brush.Bake(key,existing);
            if (existing == null) AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        GameObject Visual(string key,Action<RiversideMesh> draw)
        {
            if(prefabs.TryGetValue(key,out var asset)) return asset;
            Mesh mesh;
            if (draw==null)
            {
                mesh=AssetDatabase.LoadAssetAtPath<Mesh>(ArtPath+"/Meshes/"+key+".asset");
                if (mesh==null) throw new IOException("缺少已导入的草木模型 "+key);
            }
            else
            {
                var brush=new RiversideMesh();
                draw(brush);
                mesh=SaveMesh(key,brush);
            }
            asset=AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath+"/Models/"+key+".prefab");
            if(asset!=null)
            {
                prefabs.Add(key,asset);
                return asset;
            }
            var prototype=new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
            prototype.GetComponent<MeshFilter>().sharedMesh=mesh;
            prototype.GetComponent<MeshRenderer>().sharedMaterial=matte;
            try
            {
                asset=PrefabUtility.SaveAsPrefabAsset(prototype,ArtPath+"/Models/"+key+".prefab");
                if(asset==null) throw new IOException("模型保存失败 "+key);
                prefabs.Add(key,asset); return asset;
            }
            finally { Object.DestroyImmediate(prototype); }
        }

        Transform Block(Transform parent,string name,string key,Vector3 pos,Action<RiversideMesh> draw,float yaw=0)
        {
            var t=parent.Find(name);
            var model=Visual(key,draw);
            if(t!=null)
            {
                t.SetLocalPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));
                return t;
            }
            t=Lot(parent,name,pos,Quaternion.Euler(0,yaw,0));
            var child=(GameObject)PrefabUtility.InstantiatePrefab(model,t);
            child.name="Model";
            PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            return t;
        }

        static void Solid(Transform parent,string name,Vector3 pos,Vector3 size)
        {
            var obj=Group(parent,name);
            obj.localPosition=pos;
            obj.gameObject.AddComponent<BoxCollider>().size=size;
        }

        static void WalkSurface(Transform root)
        {
            Mesh m=root.Find("Model").GetComponent<MeshFilter>().sharedMesh;
            Group(root,"地面碰撞").gameObject.AddComponent<MeshCollider>().sharedMesh=m;
        }

        Transform HouseAt(Transform parent,string label,Vector3 at,float yaw,float w,float d,float h,HouseUse use,int style)
        {
            var lot=Block(parent,label,"House_"+use+"_"+style,at,m=>House(m,w,d,h,use,style),yaw);
            Solid(lot,"建筑碰撞",P(0,h*.5f,0),P(w,h,d));
            return lot;
        }

        Transform hall,work,estate,entrance,market,li,official;
        Transform nightLot;

        void Town()
        {
            var gateZone=Group(map,"桥头 · 牌楼与夜市");
            entrance=Lot(gateZone,"桥东村口",42.8f,43.1f,62);
            Block(entrance,"悬灯牌楼","Gatehouse",Vector3.zero,m=>Gate(m,4.0f));
            Solid(entrance,"西柱座",P(-2,.75f,0),P(.94f,1.5f,1.04f));
            Solid(entrance,"东柱座",P(2,.75f,0),P(.94f,1.5f,1.04f));
            nightLot=Lot(gateZone,"小贩歇脚处",40.7f,45.3f,-23);
            Block(nightLot,"小贩货架","NightGoods",Vector3.zero,m=>{
                m.Box(P(0,.73f,0),P(2.22f,.17f,.79f),Beam);
                for(int s=-1;s<=1;s+=2)m.Box(P(s*.87f,.36f,0),P(.16f,.72f,.52f),Wood);
                Jar(m,P(.53f,.83f,0),.25f,0x7b6659); Jar(m,P(-.29f,.83f,0),.22f,0x868b75);
                m.Rod(P(-1.04f,0,0),P(-1.04f,2.55f,0),.08f,.08f,Beam);
                m.Rod(P(-1.04f,2.55f,0),P(-.48f,2.55f,0),.06f,.06f,Beam);
            });

            var south=Group(map,"南街 · 舅舅宅院与工坊");
            estate=Lot(south,"舅舅家", -19,-14,-13);
            estate.localScale=new Vector3(1.24f,1.16f,1.20f);
            hall=HouseAt(estate,"正屋 · 堂屋入口",P(-1,0,7.25f),0,14.0f,6.20f,4.18f,HouseUse.Manor,1);
            HouseAt(estate,"西厢房",P(-9.5f,0,-1.3f),89,7.0f,3.70f,3.14f,HouseUse.Cottage,2);
            Yard(estate);
            PlaceWorkshop(south);

            var north=Group(map,"北街 · 市集");
            market=Lot(north,"市集广场",0,33.1f);
            MarketPaving(market);
            HouseAt(north,"北市楼 · 朱白布幌",At(.4f,46.3f),-5,11.6f,6.3f,5.9f,HouseUse.Market,4);
            HouseAt(north,"王家茶铺",At(-10.5f,40.1f),-10,7.0f,5.0f,3.65f,HouseUse.Cottage,5);
            HouseAt(north,"铁匠铺",At(11.0f,42.8f),10,7.1f,5.2f,3.78f,HouseUse.Smith,6);
            Tea=StallAt(north,"王老板茶摊",-9.2f,35.8f,0,-9);
            Goods=StallAt(north,"杂货摊",1.2f,37.8f,1,-3);
            Smith=StallAt(north,"铁匠铺外炉",10.0f,38.2f,2,8);
            Block(Tea,"茶客长凳","TeaBench",P(-2.8f,0,-.08f),m=>{
                m.Box(P(0,.46f,0),P(.50f,.13f,1.67f),Wood);
                foreach(float z in new[]{-.55f,.55f})m.Box(P(0,.23f,z),P(.33f,.46f,.18f),Beam);
            });
            var lanes=Group(map,"中街 · 街坊与府邸");
            li=HouseAt(lanes,"李婶家 · 斑竹地外巷",At(-10.7f,23.3f),-20,7.8f,5.7f,3.82f,HouseUse.Cottage,7);
            official=HouseAt(lanes,"府上管事宅",At(22.1f,19.1f),17,7.05f,6.25f,4.70f,HouseUse.Cottage,8);
            HouseAt(lanes,"药草人家",At(2.1f,22.3f),-16,6.6f,5.55f,3.85f,HouseUse.Cottage,9);
            HouseAt(lanes,"双溪人家",At(.7f,6.6f),-11,6.0f,4.7f,3.57f,HouseUse.Cottage,10);
            HouseAt(lanes,"溪边后屋",At(25.5f,7.5f),20,6.9f,5.4f,3.90f,HouseUse.Cottage,11);
            HouseAt(lanes,"河埠人家",At(20.1f,-3.7f),16,6.7f,5.2f,3.82f,HouseUse.Cottage,12);
            HouseAt(lanes,"南溪染坊",At(13.3f,-18.4f),15,8f,5.4f,3.65f,HouseUse.Dye,13);
            HouseAt(lanes,"巷尾小屋",At(4.3f,-31.0f),-10,5.7f,4.50f,3.15f,HouseUse.Cottage,14);
            HouseAt(lanes,"巷中民居",At(-1.3f,-8.2f),-23,6.3f,4.6f,3.56f,HouseUse.Cottage,16);
            HouseAt(south,"南门人家",At(-23.50f,-37.35f),-3,8.8f,6f,3.85f,HouseUse.Cottage,15);
            Planting(Group(map,"果树 · 巷口与溪岸"));
            GardenEdges(Group(map,"竹丛 · 篱落与石埠"));
        }

        Transform Tea,Goods,Smith;
        Transform StallAt(Transform zone,string name,float x,float z,int type,int yaw)
        {
            var t=Block(zone,name,"MarketStall"+type,At(x,z),m=>Stall(m,type),yaw);
            Solid(t,"柜台碰撞",P(0,.51f,0),P(3.00f,1.02f,1.04f));
            return t;
        }

        void MarketPaving(Transform plaza)
        {
            Paving(plaza,"市集晒场",21.8f,5.25f,false);
            plaza.Find("市集晒场").localPosition=P(0,.016f,1.9f);
        }

        void Paving(Transform parent,string name,float w,float d,bool clay)
        {
            Block(parent,name,name,P(0,.016f,0),m=>{
                int cols=Mathf.RoundToInt(w/1.2f),rows=Mathf.RoundToInt(d/.98f);
                float sx=w/cols,sz=d/rows;
                int[] swatch=clay?new[]{0xd7b394,0xd6bda1,0xe2c8a7,0xc6aa90}:new[]{0xc9c6ae,0xd5cdb7,0xbfc2ad,0xded5b9};
                var r=new System.Random(37);
                for(int j=0;j<rows;j++)for(int i=-1;i<cols;i++)
                {
                    float left=Mathf.Max(0,(i+(j%2)*.46f)*sx),right=Mathf.Min(w,(i+1+(j%2)*.46f)*sx);
                    if(right-left<.12f)continue;
                    Vector3 Corner(float x,float z)
                    {
                        Vector3 world=parent.TransformPoint(P(x,0,z));
                        world.y=parent.position.y+.052f;
                        return parent.InverseTransformPoint(world)-P(0,.016f,0);
                    }
                    float x0=left-w*.5f+.031f,x1=right-w*.5f-.031f;
                    float z0=j*sz-d*.5f+.028f,z1=(j+1)*sz-d*.5f-.028f;
                    m.Top(Corner(x0,z0),Corner(x1,z0),Corner(x1,z1),Corner(x0,z1),swatch[r.Next(swatch.Length)]);
                }
            });
        }

        void Yard(Transform t)
        {
            Paving(t,"院内晒帘坪",16.75f,14.40f,true);
            // The east gate is the main approach; a second gap leads to the south lane.
            void Wall(string label,float x,float z,float length,float yaw)
            {
                var segment=Block(t,label,label,P(x,0,z),m=>{
                    m.Box(P(0,.16f,0),P(length,.32f,.48f),Stone);
                    m.Box(P(0,.87f,0),P(length,1.52f,.40f),Lime);
                    m.Box(P(0,1.68f,0),P(length+.16f,.14f,.61f),Tile);
                    for(int s=-1;s<=1;s+=2)m.Box(P(s*(length*.5f-.14f),.99f,0),P(.32f,1.98f,.48f),Lime);
                },yaw);
                Solid(segment,"矮墙碰撞",P(0,.82f,0),P(length,1.65f,.4f));
            }
            Wall("东墙北段",8.70f,3.10f,8.30f,90); Wall("东墙南段",8.70f,-6.40f,2.6f,90);
            Wall("南墙东段",5.20f,-7.70f,7.0f,0); Wall("南墙西段",-5.75f,-7.70f,7.6f,0);
            Wall("西墙",-10.6f,-5.84f,3.72f,90); Wall("后院墙",7.32f,7.35f,2.80f,0);
            var gate=Block(t,"东院门","CourtyardGate",P(8.70f,0,-3.05f),m=>Gate(m,3.5f),90);
            gate.localScale=Vector3.one*.87f;
            Block(t,"舅舅的竹椅与茶几","CourtyardFurniture",P(-5.3f,0,-2.0f),m=>{
                m.Box(P(0,.41f,0),P(.95f,.16f,1.55f),Wood); m.Box(P(0,.88f,.65f),P(.95f,.88f,.15f),Wood);
                for(int i=0;i<4;i++)m.Box(P((i%2-.5f)*.72f,.2f,(i/2-.5f)*1.2f),P(.13f,.4f,.13f),Beam);
                m.Box(P(1.30f,.33f,0),P(.68f,.66f,.66f),Wood); Jar(m,P(1.32f,.67f,-.07f),.14f,0x758a74);
            });
            Block(t,"院门陶缸","ClayJars",P(7.3f,0,1.6f),m=>{Jar(m,P(0,0,0),.51f,0x9c7958);Jar(m,P(.68f,0,.47f),.34f,0xb18a64);});
        }

        // Low orchard trees mark the former workshop plot and leave the lane open.
        static readonly Vector3[] OrchardTrees={P(-22.36f,.65f,-19.84f),P(-26.4f,.83f,10.8f),P(-17.9f,.78f,7.7f),P(-32.25f,.85f,-30.17f),
                P(-10.02f,.55f,-19.94f),P(-4.55f,.73f,-35.39f),P(-1.81f,.78f,-19.62f),P(9.2f,.77f,-25.1f),P(21,1.1f,-14),
                P(26,.91f,-7),P(29.9f,.93f,7.75f),P(30,1.12f,15),P(27f,1.03f,22.25f),P(23.5f,.89f,27.25f),
                P(18,1.18f,42),P(15f,.92f,49.75f),P(-10.8f,1.02f,46.5f),P(-17,.96f,38),P(-6.85f,.77f,26.14f),
                P(-13,.88f,10),P(8,.76f,8),P(-29.25f,.66f,7.53f),P(41,.69f,47.7f)};

        void Planting(Transform area)
        {
            for(int i=0;i<OrchardTrees.Length;i++)
            {
                var p=OrchardTrees[i];int variant=i%4;
                var t=Block(area,"果树 "+(i+1).ToString("00"),"OrchardTree"+variant,At(p.x,p.z),null,i*137f%360);
                t.localScale=Vector3.one*p.y;
                Solid(t,"树干碰撞",P(0,.70f,0),P(.39f,1.4f,.39f));
            }
        }
    }
}
