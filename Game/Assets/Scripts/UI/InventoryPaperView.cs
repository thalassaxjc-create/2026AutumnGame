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
 public struct Item { public string name,icon; public int count; public Item(string n,int c,string i=null){name=n;count=c;icon=i;} }
 readonly TMP_Text[,] labels=new TMP_Text[2,8];readonly RawImage[,] icons=new RawImage[2,8];
 readonly Button[] arrows=new Button[2];readonly int[] pages=new int[2];
 int revision=-1,orderRevision=-1,curtainRevision=-1;bool built;
 public int MaterialPage=>pages[0];public int ProductPage=>pages[1];
 public static List<Item> Materials() {
 var o=WorkshopOrder.Current;
 return new List<Item>{new("完整青竹",WorkshopInventory.GreenBamboo,"完整青竹素材"),new("粗竹片",WorkshopInventory.RoughPieces,"粗竹片"),
 new("精竹片",WorkshopInventory.FinePieces,"精竹片"),new("残次竹片",WorkshopInventory.DefectivePieces,"残次竹片"),
 new("竹条",WorkshopInventory.BambooRods,"竹条"),new("残次竹条",WorkshopInventory.DefectiveRods,"残次竹条"),
 new("竹丝",WorkshopInventory.BambooThreads,"竹丝"),new("残次竹丝",WorkshopInventory.DefectiveThreads,"残次竹丝"),
 new("斑竹丝",WorkshopInventory.SpottedThreads,"班竹丝"),new("斑竹",o?.SpottedBamboo??0,"斑竹素材"),new("增白剂",o?.Brightener??0,"增白剂")}.Where(x=>x.count>0).ToList(); }
 public static List<Item> Products() {var o=WorkshopOrder.Current;return o==null?new List<Item>():new List<Item>{new("编好帘",o.WovenCurtains,"编好帘"),new("漆帘",o.LacqueredCurtains,"漆帘"),new("阴干素帘",o.PlainCurtains,"阴干素帘"),new("花纹／包边帘",o.FinishedCurtains,"花纹包边帘图标")}.Where(x=>x.count>0).ToList();}
 public void Build() {
 if(built)return;built=true;
 var board=PaperUI.Art(transform,"背包底图素材",new Rect(0,0,1,1)).rectTransform;
 Canvas.ForceUpdateCanvases(); float unit=Mathf.Max(900,board.rect.height);
 for(int s=0;s<2;s++) {int section=s;float left=.105f+s*.425f;
 PaperUI.Text(board,s==0?"材料标题":"成品标题",s==0?"材料":"成品",new Rect(left,.79f,.36f,.065f),unit*.038f);
 for(int i=0;i<8;i++) {float x=left+(i%2)*.202f,y=.735f-(i/2)*.165f;
 var cell=PaperUI.Region(board,$"{s}-{i}",new Rect(x,y-.145f,.183f,.158f));
 PaperUI.Art(cell,s==0?"材料模块素材":"成品模块素材",new Rect(0,0,1,1));
 var iconArea=PaperUI.Region(cell,"图标区域",new Rect(.1f,.40f,.8f,.53f));
 icons[s,i]=PaperUI.Region(iconArea,"图标",new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();icons[s,i].raycastTarget=false;
 labels[s,i]=PaperUI.Text(cell,"物品","",new Rect(.12f,.10f,.76f,.24f),unit*.020f);labels[s,i].alignment=TextAlignmentOptions.BottomLeft;
 }
 arrows[s]=PaperUI.Arrow(board,"分区翻页"+s,new Rect(left+.13f,.025f,.09f,.07f),180,()=>Turn(section));
 }Refresh(); }
 public void Turn(int section) {var list=section==0?Materials():Products();int last=Math.Max(0,(list.Count-1)/8);pages[section]=pages[section]<last?pages[section]+1:Math.Max(0,pages[section]-1);Refresh();}
 void LateUpdate(){if(!built)return;if(revision!=WorkshopInventory.Revision||orderRevision!=(WorkshopOrder.Current?.Revision??0)||curtainRevision!=(WorkshopOrder.Current?.CurtainRevision??0))Refresh();}
 public void Refresh(){if(!built)return;revision=WorkshopInventory.Revision;orderRevision=WorkshopOrder.Current?.Revision??0;curtainRevision=WorkshopOrder.Current?.CurtainRevision??0;
 for(int s=0;s<2;s++){var list=s==0?Materials():Products();int last=Math.Max(0,(list.Count-1)/8);pages[s]=Math.Min(last,pages[s]);arrows[s].gameObject.SetActive(last>0);
 arrows[s].transform.GetChild(0).localEulerAngles=new Vector3(0,0,pages[s]<last?180:0);
 for(int i=0;i<8;i++){int k=pages[s]*8+i;labels[s,i].text=k<list.Count?$"{list[k].name} ×{list[k].count}":"";var image=icons[s,i];image.enabled=k<list.Count&&list[k].icon!=null;
 if(image.enabled){var name=list[k].icon;var art=Resources.Load<Texture2D>("InventoryArt/"+name);image.texture=art;
 // Icon UVs are configured from the same immutable alpha bounds as the panels.
 PaperUI.SetArt(image,name);
 }
 }} }
 [Serializable] class IconBounds {public PaperUI.Bounds[] items;}
}
