using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GuiLian.Riverside;
using static GuiLian.Riverside.RiversideMesh;

public static class GuidancePolishSetup
{
    public const string MenuPath="宣纸帘/优化/应用地图引导";
    public const string GuidanceRootName="地图引导优化", SignpostRootName="交互路牌", BoundaryRootName="自然森林边界";
    internal const string BankPath="地形 · 河湾与山脊/行走边界";

    [MenuItem(MenuPath)]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先结束 Play Mode。");
        var scene=SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        bool opened=!scene.isLoaded;
        if(opened) scene=EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath,OpenSceneMode.Additive);
        try
        {
            if(RiversideLayout.InstallGuidance(scene))
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("河湾村路牌保存失败。");
            }
            Debug.Log(Validate(scene));
        }
        finally { if(opened && !scene.isDirty) EditorSceneManager.CloseScene(scene,true); }
    }

    public static void ApplyFromCommandLine()=>Apply();

    public static string Validate(Scene scene)
    {
        var map=scene.GetRootGameObjects().Single(obj=>obj.name==RiversideLayout.RootName).transform;
        var root=map.Find(GuidanceRootName);
        var signs=root?.Find(SignpostRootName);
        var trees=root?.Find(BoundaryRootName);
        var banks=map.Find(BankPath);
        if(signs==null || signs.GetComponentsInChildren<VillageSignpostDialogue>(true).Length!=5 ||
           trees==null || trees.childCount!=30 || banks==null || banks.GetComponentsInChildren<BoxCollider>().Length<4)
            throw new InvalidOperationException("河湾村缺少指路牌、外围林带或沿岸碰撞。");
        return $"地图引导已应用：5 个路牌，30 株边界林木，{banks.GetComponentsInChildren<BoxCollider>().Length} 段岸沿碰撞。";
    }
}

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        internal static bool InstallGuidance(Scene scene)
        {
            var root=scene.GetRootGameObjects().Single(g=>g.name==RootName).transform;
            if(root.Find(GuidancePolishSetup.GuidanceRootName)!=null) return false;
            new RiversideLayout(scene,root).PlaceGuidance();
            AssetDatabase.SaveAssets();
            return true;
        }

        void PlaceGuidance()
        {
            var root=Group(map,GuidancePolishSetup.GuidanceRootName);
            var signs=Group(root,GuidancePolishSetup.SignpostRootName);
            void Sign(string name,float x,float z,float yaw,string directions)
            {
                var sign=Block(signs,name,"VillageWaypost",At(x,z),DrawWaypost,yaw);
                var dialogue=sign.gameObject.AddComponent<VillageSignpostDialogue>();
                dialogue.Configure(name,directions);
                var interaction=sign.gameObject.AddComponent<NpcDialogueInteraction>();
                interaction.Configure(dialogue,"按 E 查看方向",2.6f);
                interaction.ConfigureOrdinaryMarker();
                interaction.ConfigureMarkerHeight(2.85f);
            }

            Sign("村口路牌",39.2f,43.5f,-15,"舅舅家在西南。往西过木桥，沿石板主街走到南街，再从东院门进院。北街的黄布棚是王老板的茶摊。");
            Sign("石桥西口路牌",23.6f,31.1f,8,"东北回村口牌楼。向西是北街集市，沿主街往西南可到舅舅家。");
            Sign("集市岔路牌",12.15f,27.8f,-8,"向北进集市，黄布棚卖茶，东头是客商看货的地方。向南下石阶，靠溪的是府宅，往西是李婶家。");
            Sign("工坊北岔路牌",-26.2f,4.7f,-9,"沿篾匠巷向西南，到挂着两幅样帘的大瓦屋就是工坊。向西北走林口横巷，可到青竹林。");
            Sign("宅院岔路牌",-.3f,-14.35f,6,"向西走院门巷，穿过东院门找舅舅。去工坊要从主街拐入北边的篾匠巷，再一直往西。");

            var trees=Group(root,GuidancePolishSetup.BoundaryRootName);
            var tree=AssetDatabase.LoadAssetAtPath<GameObject>(ArtPath+"/Models/OrchardTree1.prefab");
            if(!tree) throw new IOException("河湾村外围林带缺少阔叶树模型。");
            var forest=Original("BambooForest");
            var harvest=forest.Cast<Transform>().Where(t=>t.name.StartsWith("Bamboo_",StringComparison.Ordinal)).ToArray();
            for(int i=0;i<30;i++)
            {
                float z=i<18?Mathf.Lerp(-5,64,i/17f):Mathf.Lerp(50,71,(i-18)/11f);
                Vector4 bank=Bank(z);
                float inset=1.7f+1.4f*(1+Mathf.Sin(i*2.39f));
                float x=i<18?bank.y+inset:bank.z-inset;
                var at=At(x,z);
                if(harvest.Any(t=>(t.position-Origin-at).sqrMagnitude<13))
                    at.x=bank.y+.25f;
                var lot=Lot(trees,"边界林木_"+(i+1).ToString("D2"),at,Quaternion.Euler(0,i*137f,0));
                lot.localScale=Vector3.one*(.78f+.24f*(1+Mathf.Sin(i*1.47f)));
                var model=(GameObject)PrefabUtility.InstantiatePrefab(tree,lot);
                model.name="Model";
                PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            }
        }

        static void DrawWaypost(RiversideMesh m)
        {
            m.Box(P(0,.13f,0),P(.58f,.26f,.54f),RiversideModels.Stone);
            m.Box(P(0,1.19f,0),P(.19f,2.28f,.20f),RiversideModels.Beam);
            foreach(int side in new[]{-1,1})
            {
                float y=side<0?1.88f:1.40f;
                m.Box(P(side*.18f,y,-.16f),P(1.57f,.33f,.13f),side<0?0xbd995d:0xbb9358);
                Vector3 a=P(side*.95f,y-.17f,-.232f),b=P(side*.95f,y+.17f,-.232f),tip=P(side*1.24f,y,-.232f);
                m.Tri(a,b,tip,0xbb9358);m.Tri(tip,b,a,0xbb9358);
                m.Box(P(side*.17f,y,-.238f),P(.91f,.04f,.024f),RiversideModels.Beam);
            }
        }
    }
}
