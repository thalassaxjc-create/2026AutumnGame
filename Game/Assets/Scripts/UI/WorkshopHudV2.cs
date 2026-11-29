using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Presentation only: business state remains owned by WorkshopOrder and WorkshopInventory.
[DefaultExecutionOrder(200)]
public sealed class WorkshopHudV2 : MonoBehaviour
{
    GameObject hud, modal;
    TMP_Text funds, clock, day, body, secondColumn;
    RawImage portrait, blur;
    WorkshopDayOverlay dayOverlay;
    PlayerController player;
    bool playerEnabled, cursorVisible;
    CursorLockMode cursorLock;
    string active;
    RenderTexture reduced;
    readonly List<(string text, float until)> gains = new();
    readonly List<TMP_Text> gainLabels = new();
    int[] previous;
    int orderRevision = -1;
    int spotted, brightener;

    public static RawImage Art(Transform parent,string name, Rect anchors)
    {
        var region=WorkshopStoryUI.Region(parent,name+"显示区域",anchors);
        var image=WorkshopStoryUI.Region(region,name,new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();
        image.texture=Resources.Load<Texture2D>("Hud2/"+name);
        image.raycastTarget=false;
        // Keep the whole PNG and its transparent margins, preserving its aspect ratio.
        if(image.texture!=null){
            Rect crop=new Rect(0,0,image.texture.width,image.texture.height);
            switch(name){
                case "七坨图标": crop=new Rect(817,1428,850,870);break;
                case "主菜单图标": crop=new Rect(813,1093,1888,692);break;
                case "保存图标": crop=new Rect(813,1093,1888,692);break;
                case "小皮图标": crop=new Rect(650,1574,1113,667);break;
                case "常驻右下底边栏": crop=new Rect(41,557,1186,150);break;
                case "手册图标": crop=new Rect(820,1320,676,732);break;
                case "时间控制图标": crop=new Rect(1475,1092,685,648);break;
                case "背包图标": crop=new Rect(801,1448,848,773);break;
                case "设置图标": crop=new Rect(1403,1125,726,734);break;
            }
            image.uvRect=new Rect(crop.x/image.texture.width,crop.y/image.texture.height,crop.width/image.texture.width,crop.height/image.texture.height);
            switch(name){
                case "七坨头像": image.uvRect=new Rect(0.20715513f,0.13873916f,0.58256522f,0.68830560f);break;
                case "主角头像": image.uvRect=new Rect(0.20699891f,0.13870665f,0.58256522f,0.68837863f);break;
                case "大爷头像": image.uvRect=new Rect(0.20699891f,0.13870665f,0.58272145f,0.68837863f);break;
                case "头像背景": image.uvRect=new Rect(0.20703125f,0.13867188f,0.58268229f,0.68847656f);break;
                case "小皮头像": image.uvRect=new Rect(0.20699891f,0.13870665f,0.58272145f,0.68837863f);break;
                case "深色框": image.uvRect=new Rect(0.16586922f,0.01993620f,0.66905901f,0.96331738f);break;
                case "舅舅头像": image.uvRect=new Rect(0.20703125f,0.13873916f,0.58265625f,0.68830560f);break;
            }
            var fitter=image.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=image.uvRect.width*image.texture.width/(image.uvRect.height*image.texture.height);
        }
        return image;
    }
    Button Icon(Transform parent,string name,Rect area,UnityEngine.Events.UnityAction action)
    {
        var hit=WorkshopStoryUI.Panel(parent,name+"按钮",area,Color.clear,true);
        hit.canvasRenderer.cullTransparentMesh=false;
        var art=Art(hit.transform,name,new Rect(0,0,1,1));
        var button=hit.gameObject.AddComponent<Button>();button.targetGraphic=art;
        button.onClick.AddListener(action);return button;
    }
    public void Build(WorkshopDayOverlay overlay)
    {
        dayOverlay=overlay;
        hud=new GameObject("新版常驻HUD",typeof(RectTransform));hud.transform.SetParent(transform,false);
        var rect=(RectTransform)hud.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        Icon(rect,"设置图标",new Rect(.022f,.895f,.045f,.083f),()=>Open("设置"));
        Icon(rect,"时间控制图标",new Rect(.073f,.895f,.045f,.083f),()=>{if(!GameFlowModalState.IsInteractionBlocked)dayOverlay.ClockExpanded=!dayOverlay.ClockExpanded;});
        Art(rect,"常驻右下底边栏",new Rect(.395f,0,.605f,.14f));
        Icon(rect,"背包图标",new Rect(.47f,.008f,.06f,.09f),()=>Open("背包"));
        Icon(rect,"手册图标",new Rect(.54f,.008f,.06f,.09f),()=>Open("手册"));
        Icon(rect,"小皮图标",new Rect(.61f,.008f,.065f,.09f),()=>Open("小皮"));
        Icon(rect,"七坨图标",new Rect(.68f,.008f,.06f,.09f),()=>Open("七坨"));
        Art(rect,"CurrencyIcon",new Rect(.77f,.058f,.028f,.05f));
        funds=Label(rect,"资金","",new Rect(.805f,.052f,.09f,.067f),36,Color.white,TextAnchor.MiddleLeft);
        clock=Label(rect,"时间","",new Rect(.90f,.048f,.095f,.065f),57,Color.white);
        day=Label(rect,"天数","",new Rect(.90f,.002f,.095f,.055f),36,Color.white);
        for(int i=0;i<6;i++)gainLabels.Add(Label(rect,"材料获得提示 "+i,"",new Rect(.024f,.70f-i*.038f,.38f,.035f),25,Color.white,TextAnchor.MiddleLeft));
        previous=Counts();spotted=WorkshopOrder.Current?.SpottedBamboo??0;brightener=WorkshopOrder.Current?.Brightener??0;WorkshopInventory.Changed+=OnStockChanged;
        BuildModal();
    }
    void BuildModal()
    {
        modal=new GameObject("随身界面",typeof(RectTransform));modal.transform.SetParent(transform,false);
        var r=(RectTransform)modal.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
        blur=WorkshopStoryUI.Region(r,"背景虚化",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();blur.raycastTarget=true;blur.color=new Color(.65f,.65f,.65f,1);
        Art(r,"深色框",new Rect(.28f,.12f,.44f,.78f));
        body=Label(r,"内容","",new Rect(.29f,.23f,.42f,.51f),29,Color.white,TextAnchor.UpperLeft);
        secondColumn=Label(r,"成品与其他材料","",new Rect(.51f,.26f,.13f,.45f),24,Color.white,TextAnchor.UpperLeft);
        portrait=Art(r,"小皮头像",new Rect(.38f,.40f,.24f,.30f));
        WorkshopStoryUI.Button(r,"关闭","关闭",new Rect(.52f,.17f,.10f,.05f),WorkshopStoryUI.Green,25,Close);
        Icon(r,"保存图标",new Rect(.44f,.51f,.12f,.19f),()=>body.text="存档功能暂未开放");
        Icon(r,"主菜单图标",new Rect(.44f,.27f,.12f,.19f),ReturnToMenu);
        modal.SetActive(false);
    }
    public void Open(string page)
    {
        if(active!=null){Close();return;}
        if(GameFlowModalState.IsInteractionBlocked || SceneTransitionState.IsLoading)return;
        active=page;dayOverlay.ClockExpanded=false;
        player=FindFirstObjectByType<PlayerController>();if(player!=null){playerEnabled=player.enabled;player.enabled=false;}
        cursorVisible=Cursor.visible;cursorLock=Cursor.lockState;Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
        GameFlowModalState.Acquire(this);
        modal.SetActive(true);modal.transform.SetAsLastSibling();
        foreach(Transform child in modal.transform)if(child.name.EndsWith("图标按钮"))child.gameObject.SetActive(page=="设置");
        portrait.gameObject.SetActive(page is "小皮" or "七坨");
        if(portrait.gameObject.activeSelf)portrait.texture=Resources.Load<Texture2D>("Hud2/"+page+"头像");
        body.rectTransform.anchorMin=page is "小皮" or "七坨"?new Vector2(.37f,.24f):new Vector2(.37f,.26f);
        body.rectTransform.anchorMax=page is "小皮" or "七坨"?new Vector2(.63f,.32f):new Vector2(page=="背包"?.50f:.63f,.74f);
        body.alignment=page is "小皮" or "七坨"?TextAlignmentOptions.Center:TextAlignmentOptions.TopLeft;
        body.fontSize=page=="背包"?24:29;
        secondColumn.gameObject.SetActive(page=="背包");
        RefreshBody();CaptureBackground();
    }
    void CaptureBackground()
    {
        var camera=Camera.main;if(camera==null)return;
        reduced=new RenderTexture(128,Mathf.Max(1,Mathf.RoundToInt(128/camera.aspect)),16){filterMode=FilterMode.Bilinear};reduced.Create();
        var oldTarget=camera.targetTexture;
        try{camera.targetTexture=reduced;camera.Render();blur.texture=reduced;}
        finally{camera.targetTexture=oldTarget;}
    }
    static TMP_Text Label(Transform parent,string name,string content,Rect anchors,int size,Color color,TextAnchor alignment=TextAnchor.MiddleCenter)
    {
        var text=WorkshopStoryUI.Region(parent,name,anchors).gameObject.AddComponent<TextMeshProUGUI>();
        text.font=GameUIFontSettings.Current.regularTMP;text.fontSize=size;text.color=color;text.text=content;text.raycastTarget=false;
        text.alignment=alignment switch{TextAnchor.UpperLeft=>TextAlignmentOptions.TopLeft,TextAnchor.MiddleLeft=>TextAlignmentOptions.MidlineLeft,_=>TextAlignmentOptions.Center};
        text.enableAutoSizing=false;return text;
    }
    void RefreshBody()
    {
        var o=WorkshopOrder.Current;if(o==null)return;
        secondColumn.text=$"斑竹 ×{o.SpottedBamboo}\n增白剂 ×{o.Brightener}\n\n成品\n编好帘 ×{o.WovenCurtains}\n漆帘 ×{o.LacqueredCurtains}\n阴干中 ×{o.DryingCurtains}\n阴干素帘 ×{o.PlainCurtains}\n花纹／包边帘 ×{o.FinishedCurtains}";
        body.text=active switch{
            "小皮"=>$"小皮  ¥{o.XiaoPiFunds}","七坨"=>$"七坨  ¥{o.XiaoBaiFunds}",
            "手册"=>"工艺手册\n\n手册内容暂未开放。",
            "背包"=>$"材料\n完整青竹 ×{WorkshopInventory.GreenBamboo}\n粗竹片 ×{WorkshopInventory.RoughPieces}\n精竹片 ×{WorkshopInventory.FinePieces}\n残次竹片 ×{WorkshopInventory.DefectivePieces}\n竹条 ×{WorkshopInventory.BambooRods}\n残次竹条 ×{WorkshopInventory.DefectiveRods}\n竹丝 ×{WorkshopInventory.BambooThreads}\n残次竹丝 ×{WorkshopInventory.DefectiveThreads}",_=>""};
    }
    public void Close()
    {
        if(active==null)return;active=null;StopAllCoroutines();modal.SetActive(false);
        if(player!=null)player.enabled=playerEnabled;player=null;
        Cursor.visible=cursorVisible;Cursor.lockState=cursorLock;GameFlowModalState.Release(this);
        blur.texture=null;if(reduced!=null){reduced.Release();Destroy(reduced);reduced=null;}
    }
    void ReturnToMenu(){Close();BambooCraftSession.ResetForNewGame();GreenBambooBag.ClearForNewGame();WorkshopInventory.StartFirstDay();WorkshopOrder.Current=null;SceneManager.LoadScene("MainMenu");}
    void Update()
    {
        var k=Keyboard.current;if(k==null)return;
        if(active!=null){if(k.escapeKey.wasPressedThisFrame || active=="背包"&&k.bKey.wasPressedThisFrame || active=="手册"&&k.nKey.wasPressedThisFrame)Close();}
        else if(k.escapeKey.wasPressedThisFrame)dayOverlay.ClockExpanded=false;
        else if(k.bKey.wasPressedThisFrame)Open("背包");else if(k.nKey.wasPressedThisFrame)Open("手册");
    }
    void LateUpdate()
    {
        var o=WorkshopOrder.Current;if(o==null||hud==null)return;
        bool visible=active==null&&(!GameFlowModalState.IsModalOpen||NpcDialogueInteraction.AnyDialogueOpen)&&!SceneTransitionState.IsLoading;
        hud.SetActive(visible);
        if(!visible)for(int i=0;i<gains.Count;i++)gains[i]=(gains[i].text,gains[i].until+Time.unscaledDeltaTime);
        if(orderRevision!=o.Revision){orderRevision=o.Revision;if(o.SpottedBamboo>spotted)gains.Add(($"获得 斑竹 ×{o.SpottedBamboo-spotted}",Time.unscaledTime+6));if(o.Brightener>brightener)gains.Add(($"获得 增白剂 ×{o.Brightener-brightener}",Time.unscaledTime+6));spotted=o.SpottedBamboo;brightener=o.Brightener;funds.text=o.Funds.ToString();clock.text=$"{o.Hour:00}:{o.Minute:00}";day.text=$"天数 {o.Days:00}";if(active!=null)RefreshBody();}
        gains.RemoveAll(g=>g.until<Time.unscaledTime);
        for(int i=0;i<gainLabels.Count;i++)gainLabels[i].text=i<gains.Count?gains[i].text:"";
    }
    static int[] Counts()=>new[]{WorkshopInventory.GreenBamboo,WorkshopInventory.RoughPieces,WorkshopInventory.FinePieces,WorkshopInventory.DefectivePieces,WorkshopInventory.BambooRods,WorkshopInventory.DefectiveRods,WorkshopInventory.BambooThreads,WorkshopInventory.DefectiveThreads};
    void OnStockChanged()
    {
        var next=Counts();string[] names={"青竹","粗竹片","精竹片","残次竹片","竹条","残次竹条","竹丝","残次竹丝"};
        for(int i=0;i<next.Length;i++)if(next[i]>previous[i])gains.Add(($"获得 {names[i]} ×{next[i]-previous[i]}",Time.unscaledTime+5+gains.Count*.6f));previous=next;
        if(active=="背包")RefreshBody();
    }
    void OnEnable(){if(previous!=null){WorkshopInventory.Changed-=OnStockChanged;WorkshopInventory.Changed+=OnStockChanged;}}
    void OnDisable(){WorkshopInventory.Changed-=OnStockChanged;Close();}
}
