using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
public static class WorkshopFooterSetup
{
    public const string Path="Assets/Hud2/Resources/Hud2/WorkshopFooter.prefab";
    public static void Create()
    {
        if(AssetDatabase.LoadAssetAtPath<GameObject>(Path)!=null)throw new System.InvalidOperationException("Footer already exists; edit the prefab directly.");
        var host=new GameObject("HUD authoring canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        var root=new GameObject("右下HUD预制体",typeof(RectTransform));root.transform.SetParent(host.transform,false);
        try{
            var rect=(RectTransform)root.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var canvas=host.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=host.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            WorkshopHudV2.BuildFooterForMigration(root.transform);
            var view=root.AddComponent<WorkshopFooterView>();
            var buttons=root.GetComponentsInChildren<Button>();
            view.backpack=buttons.Single(b=>b.name=="背包图标按钮");view.journal=buttons.Single(b=>b.name=="手册图标按钮");
            view.xiaoPi=buttons.Single(b=>b.name=="小皮图标按钮");view.dog=buttons.Single(b=>b.name=="七坨图标按钮");
            var texts=root.GetComponentsInChildren<TMP_Text>();view.funds=texts.Single(t=>t.name=="资金");view.clock=texts.Single(t=>t.name=="时间");view.day=texts.Single(t=>t.name=="天数");
            view.funds.text="0";view.clock.text="06:00";view.day.text="天数 01";
            var bag=(RectTransform)view.backpack.transform;bag.offsetMin=new Vector2(20,0);bag.offsetMax=Vector2.zero;bag.localScale=Vector3.one;
            foreach(var b in buttons)b.onClick.RemoveAllListeners();
            PrefabUtility.SaveAsPrefabAsset(root,Path);AssetDatabase.SaveAssets();
        }finally{Object.DestroyImmediate(host);}
    }
}
