using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class PaperUI
{
    [Serializable] public class Bounds { public string name; public float x,y,width,height,aspect; }
    [Serializable] class Manifest { public Bounds[] items; }
    static Manifest manifest;
    public static readonly Color Ink = new Color32(65,34,21,255);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => manifest=null;
    public static RectTransform Region(Transform p,string n,Rect r) {
        var t=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(p,false);
        t.anchorMin=r.min;t.anchorMax=r.max;t.offsetMin=t.offsetMax=Vector2.zero;return t;
    }
    public static Bounds Info(string name) {
        manifest ??= JsonUtility.FromJson<Manifest>(Resources.Load<TextAsset>("InventoryArt/bounds").text);
        return Array.Find(manifest.items,x=>x.name==name);
    }
    public static void SetArt(RawImage image,string name) {
        var b=Info(name); image.texture=Resources.Load<Texture2D>("InventoryArt/"+name);
        image.uvRect=new Rect(b.x,b.y,b.width,b.height);
        var fit=image.GetComponent<AspectRatioFitter>()??image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=b.aspect;
    }
    public static RawImage Art(Transform p,string name,Rect r) {
        manifest ??= JsonUtility.FromJson<Manifest>(Resources.Load<TextAsset>("InventoryArt/bounds").text);
        var b=Array.Find(manifest.items,x=>x.name==name);
        var box=Region(p,name+"区域",r);var image=Region(box,name,new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();
        image.texture=Resources.Load<Texture2D>("InventoryArt/"+name);image.raycastTarget=false;
        image.uvRect=new Rect(b.x,b.y,b.width,b.height);
        var fit=image.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=b.aspect;
        return image;
    }
    public static TMP_Text Text(Transform p,string name,string value,Rect r,float size=26) {
        var t=Region(p,name,r).gameObject.AddComponent<TextMeshProUGUI>();t.font=GameUIFontSettings.Current.boldTMP;t.fontStyle=FontStyles.Bold;
        t.fontSize=size;t.color=Ink;t.text=value;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.Normal;t.raycastTarget=false;return t;
    }
    public static Button Arrow(Transform p,string name,Rect r,float rotation,UnityEngine.Events.UnityAction action) {
        var root=Region(p,name,r);var image=root.gameObject.AddComponent<Image>();image.color=Color.clear;
        var button=root.gameObject.AddComponent<Button>();button.targetGraphic=image;button.onClick.AddListener(action);
        var shape=Region(root,"三角",new Rect(.25f,.25f,.5f,.5f)).gameObject.AddComponent<PaperTriangle>();shape.color=Ink;
        shape.transform.localEulerAngles=new Vector3(0,0,rotation);shape.raycastTarget=false;return button;
    }
}
[RequireComponent(typeof(CanvasRenderer))]
public sealed class PaperTriangle:MaskableGraphic {
 protected override void OnPopulateMesh(VertexHelper v) {v.Clear();var r=rectTransform.rect;
 v.AddVert(new Vector3(r.xMin,r.yMin),color,Vector2.zero);v.AddVert(new Vector3(r.center.x,r.yMax),color,Vector2.zero);v.AddVert(new Vector3(r.xMax,r.yMin),color,Vector2.zero);v.AddTriangle(0,1,2);}
}
public sealed class InventoryPaperView:MonoBehaviour
{
    public struct Item
    {
        public string name, icon;
        public int count;
        internal WorkshopOrder.BagCurtain? curtain;
        public string GradeLabel => curtain.HasValue ? WorkshopOrder.GradeText(curtain.Value.Grade) : "";
        internal int tool;
        public Item(string n, int c, string i = null)
        {
            name = n; count = c; icon = i; curtain = null; tool = 0;
        }
    }
    readonly TMP_Text[,] labels = new TMP_Text[2,8];
    readonly RawImage[,] icons = new RawImage[2,8];
    readonly CurtainPatternGraphic[] pieces = new CurtainPatternGraphic[8];
    readonly WorkshopToolGraphic[] tools = new WorkshopToolGraphic[8];
    readonly TMP_Text[] grades = new TMP_Text[8];
    readonly Button[] arrows = new Button[2];
    readonly int[] pages = new int[2];
    int revision = -1, orderRevision = -1, curtainRevision = -1;
    bool built;
    internal RectTransform Board { get; private set; }
    public int MaterialPage => pages[0];
    public int ProductPage => pages[1];

    public static List<Item> Materials()
    {
        var o = WorkshopOrder.Current;
        var craft = WorkshopInventory.TrackedCraft;
        int spotted = craft?.SpottedSound ?? 0;
        int flawed = craft?.SpottedFlawed ?? 0;
        return new List<Item>
        {
            new("完整青竹", WorkshopInventory.GreenBamboo, "完整青竹素材"),
            new("粗竹片", WorkshopInventory.RoughPieces, "粗竹片"),
            new("精竹片", WorkshopInventory.FinePieces, "精竹片"),
            new("残次竹片", WorkshopInventory.DefectivePieces, "残次竹片"),
            new("竹条", WorkshopInventory.BambooRods, "竹条"),
            new("残次竹条", WorkshopInventory.DefectiveRods, "残次竹条"),
            new("竹丝", WorkshopInventory.BambooThreads - spotted, "竹丝"),
            new("残次竹丝", WorkshopInventory.DefectiveThreads - flawed, "残次竹丝"),
            new("斑竹丝", spotted, "班竹丝"), new("残斑竹丝", flawed, "残次竹丝"),
            new("斑竹", o?.SpottedBamboo ?? 0, "斑竹素材"),
            new("增白剂", o?.Brightener ?? 0, "增白剂"),
            new("嵌铜篾刀", o?.HasUpgradedKnife == true ? 1 : 0) { tool = 1 },
            new("自动木梭", o?.HasAutomaticShuttle == true ? 1 : 0) { tool = 2 },
            new("双排丝梳", o?.HasDrawingComb == true ? 1 : 0) { tool = 3 }
        }.Where(x => x.count > 0).ToList();
    }

    public static List<Item> Products()
    {
        var list = new List<Item>();
        if (WorkshopOrder.Current != null)
            foreach (var piece in WorkshopOrder.Current.BagCurtains())
                list.Add(new Item(piece.Name, 1) { curtain = piece });
        return list;
    }

 public void Build() {
 if(built)return;built=true;
 var board=Board=PaperUI.Art(transform,"背包底图素材",new Rect(0,0,1,1)).rectTransform;
 Canvas.ForceUpdateCanvases(); float unit=Mathf.Max(900,board.rect.height);
 for(int s=0;s<2;s++) {int section=s;float left=.105f+s*.425f;
 PaperUI.Text(board,s==0?"材料标题":"成品标题",s==0?"材料":"成品",new Rect(left,.79f,.36f,.065f),unit*.038f);
 for(int i=0;i<8;i++) {float x=left+(i%2)*.202f,y=.735f-(i/2)*.165f;
 var cell=PaperUI.Region(board,$"{s}-{i}",new Rect(x,y-.145f,.183f,.158f));
 PaperUI.Art(cell,s==0?"材料模块素材":"成品模块素材",new Rect(0,0,1,1));
 var iconArea=PaperUI.Region(cell,"图标区域",new Rect(.1f,.40f,.8f,.53f));
 icons[s,i]=PaperUI.Region(iconArea,"图标",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();icons[s,i].raycastTarget=false;
 var label = labels[s,i] = PaperUI.Text(cell, "物品", "",
     new Rect(.08f, .085f, s == 0 ? .84f : .60f, .23f), unit*.0205f);
 label.enableAutoSizing = true;
 label.fontSizeMax = unit * .0205f;
 label.fontSizeMin = unit * .012f;
 label.textWrappingMode = TextWrappingModes.NoWrap;
 if (s == 0)
     tools[i] = PaperUI.Region(iconArea, "铁匠铺工具", new Rect(0,0,1,1)).gameObject.AddComponent<WorkshopToolGraphic>();
 else
 {
     var plate = PaperUI.Region(cell, "帘面", new Rect(.16f,.37f,.68f,.48f));
     pieces[i] = plate.gameObject.AddComponent<CurtainPatternGraphic>();
     pieces[i].AlbumView = true;
     var seal = HandbookInk.Add(cell, "品相印", new Rect(.666f,.065f,.265f,.28f), HandbookInk.Motif.Seal);
     seal.Fill(1);
     grades[i] = PaperUI.Text(seal.transform, "品相", "", new Rect(.06f,.09f,.88f,.84f), unit*.025f);
     grades[i].color = HandbookInk.Light;
     grades[i].textWrappingMode = TextWrappingModes.NoWrap;
     grades[i].enableAutoSizing = true;
     grades[i].fontSizeMin = unit*.014f;
     grades[i].fontSizeMax = unit*.025f;
 }
 }
 arrows[s]=PaperUI.Arrow(board,"分区翻页"+s,new Rect(left+.13f,.025f,.09f,.07f),180,()=>Turn(section));
 }Refresh(); }
    public void OpenFirstPage()
    {
        pages[0] = pages[1] = 0;
        Refresh();
    }

    public void Turn(int section)
    {
        int count = section == 0 ? Materials().Count : Products().Count;
        pages[section] = (pages[section] + 1) % Math.Max(1, (count + 7) / 8);
        Refresh();
    }

    void LateUpdate()
    {
        if (built && (revision != WorkshopInventory.Revision || orderRevision != (WorkshopOrder.Current?.Revision ?? 0)
            || curtainRevision != (WorkshopOrder.Current?.CurtainRevision ?? 0))) Refresh();
    }

    public void Refresh()
    {
        if (!built) return;
        revision = WorkshopInventory.Revision;
        orderRevision = WorkshopOrder.Current?.Revision ?? 0;
        curtainRevision = WorkshopOrder.Current?.CurtainRevision ?? 0;
        for (int s = 0; s < 2; s++)
        {
            var list = s == 0 ? Materials() : Products();
            int last = Math.Max(0, (list.Count - 1) / 8);
            pages[s] = Math.Min(last, pages[s]);
            arrows[s].gameObject.SetActive(last > 0);
            arrows[s].transform.GetChild(0).localEulerAngles = new Vector3(0, 0, pages[s] < last ? 180 : 0);
            for (int i = 0; i < 8; i++)
            {
                int k = pages[s] * 8 + i;
                Item item = k < list.Count ? list[k] : default;
                labels[s,i].text = item.count == 0 ? "" : s == 1 || item.tool > 0 ? item.name : $"{item.name} ×{item.count}";
                var image = icons[s,i];
                image.enabled = item.icon != null;
                if (image.enabled && (image.texture == null || image.texture.name != item.icon)) PaperUI.SetArt(image, item.icon);
                if (s == 0)
                {
                    tools[i].gameObject.SetActive(item.tool != 0);
                    if (item.tool != 0) tools[i].Show(item.tool == 2, item.tool == 3);
                    continue;
                }
                pieces[i].gameObject.SetActive(item.curtain.HasValue);
                grades[i].transform.parent.gameObject.SetActive(item.curtain.HasValue);
                if (!item.curtain.HasValue) continue;
                var c = item.curtain.Value;
                pieces[i].Finish = c.Finish;
                pieces[i].Show(c.Style.Pattern, isSample:true, showGuide:false, finish:c.Style.Edge);
                grades[i].text = item.GradeLabel;
            }
        }
    }
}
