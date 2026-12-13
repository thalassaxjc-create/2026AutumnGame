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
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("河湾村地图保存失败。");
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
        if(signs!=null || map.GetComponentInChildren<VillageSignpostDialogue>(true)!=null)
            throw new InvalidOperationException("河湾村仍有交互路牌。");
        if(trees==null || trees.childCount!=30 || banks==null || banks.GetComponentsInChildren<BoxCollider>().Length<4)
            throw new InvalidOperationException("河湾村缺少外围林带或沿岸碰撞。");
        return $"地图引导已应用：30 株边界林木，{banks.GetComponentsInChildren<BoxCollider>().Length} 段岸沿碰撞。";
    }
}

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        internal static bool InstallGuidance(Scene scene)
        {
            var root=scene.GetRootGameObjects().Single(g=>g.name==RootName).transform;
            var guidance=root.Find(GuidancePolishSetup.GuidanceRootName);
            if(guidance!=null)
            {
                var old=guidance.Find(GuidancePolishSetup.SignpostRootName);
                if(!old) return false;
                UnityEngine.Object.DestroyImmediate(old.gameObject);
                return true;
            }
            new RiversideLayout(scene,root).PlaceGuidance();
            AssetDatabase.SaveAssets();
            return true;
        }

        void PlaceGuidance()
        {
            var root=Group(map,GuidancePolishSetup.GuidanceRootName);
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
    }
}
