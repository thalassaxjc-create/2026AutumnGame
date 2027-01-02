using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BagMaterial = WorkshopOrder.BagMaterial;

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
public sealed class InventoryPaperView : MonoBehaviour
{
    public struct Item
    {
        public string name, icon;
        public int count;
        internal WorkshopOrder.BagCurtain? curtain;
        internal CurtainPatternKind imagePattern;
        public string GradeLabel => curtain.HasValue ? WorkshopOrder.GradeText(curtain.Value.Grade) : "";
        internal int tool;
        internal BagMaterial key;
        internal string hint;
        internal int NoticeRank(WorkshopOrder order) => order?.BagNoticeRank(key, curtain?.Id) ?? -1;

        public Item(string n, int c, string i = null)
        {
            name = n; count = c; icon = i; curtain = null; imagePattern = default; tool = 0; key = default; hint = null;
        }
    }

    static readonly (BagMaterial key, string name, string icon, int tool, string hint)[] Catalogue =
    {
        (BagMaterial.GreenBamboo, "完整青竹", "完整青竹素材", 0, "带回工坊，在篾竹台劈开"),
        (BagMaterial.Rough, "粗竹片", "粗竹片", 0, "回篾竹台，剐去外层竹青"),
        (BagMaterial.Fine, "精竹片", "精竹片", 0, "回篾竹台，过剑门压平竹条"),
        (BagMaterial.BadPiece, "残次竹片", "残次竹片", 0, "仍能过剑门，细裂会留到抽丝"),
        (BagMaterial.Rod, "竹条", "竹条", 0, "回篾竹台，抽成竹丝"),
        (BagMaterial.BadRod, "残次竹条", "残次竹条", 0, "受损的部分会抽出残丝"),
        (BagMaterial.Thread, "竹丝", "竹丝", 0, "攒够一百根，就能编一张帘"),
        (BagMaterial.BadThread, "残次竹丝", "残次竹丝", 0, "混入帘里会折价，也可卖给夜贩"),
        (BagMaterial.SpottedThread, "斑竹丝", "班竹丝", 0, "整张用斑竹，订单价翻倍"),
        (BagMaterial.BadSpottedThread, "残斑竹丝", "残次竹丝", 0, "也算斑竹，混入残丝会折价"),
        (BagMaterial.SpottedBamboo, "斑竹", "斑竹素材", 0, "在篾竹台加工，能抽出斑竹丝"),
        (BagMaterial.Brightener, "增白剂", "增白剂", 0, "小皮的过水桶就在编帘台边"),
        (BagMaterial.Knife, "嵌铜篾刀", null, 1, "已装好 · 一次剐四片，刀口更宽"),
        (BagMaterial.Shuttle, "自动木梭", null, 2, "已装好 · 编帘有机会得 S+"),
        (BagMaterial.Comb, "双排丝梳", null, 3, "已装好 · 双排一起抽丝")
    };

    public static List<Item> Materials()
    {
        var result = new List<Item>(Catalogue.Length);
        foreach (var entry in Catalogue)
        {
            int count = WorkshopOrder.MaterialCount(entry.key, WorkshopOrder.Current);
            if (count > 0)
                result.Add(new Item(entry.name, count, entry.icon) { tool = entry.tool, key = entry.key, hint = entry.hint });
        }
        return result;
    }

    public static List<Item> Products()
    {
        var list = new List<Item>();
        var order = WorkshopOrder.Current;
        if (order == null) return list;
        foreach (var piece in order.BagCurtains())
        {
            var label = order.DescribeBagSheet(piece);
            list.Add(new Item(label.name, 1) { curtain = piece, imagePattern = label.image, hint = label.note });
        }
        return list;
    }

    const int Slots = 8;
    readonly TMP_Text[,] labels = new TMP_Text[2, Slots];
    readonly RawImage[] icons = new RawImage[Slots];
    readonly CurtainPatternGraphic[] pieces = new CurtainPatternGraphic[Slots];
    readonly WorkshopToolGraphic[] tools = new WorkshopToolGraphic[Slots];
    readonly TMP_Text[] grades = new TMP_Text[Slots];
    readonly HandbookInk[] stamps = new HandbookInk[Slots];
    readonly HandbookInk[,] pockets = new HandbookInk[2, Slots];
    readonly GameObject[,] dots = new GameObject[2, Slots];
    readonly Item[,] visible = new Item[2, Slots];
    readonly GameObject[] pageNews = new GameObject[2], pagers = new GameObject[2];
    readonly TMP_Text[] numbers = new TMP_Text[2];
    readonly int[] pages = new int[2], counts = new int[2];
    TMP_Text headline, details, nextUse;
    int revision = -1, curtainRevision = -1, equipment;
    int focusSide, focusSlot = -1;
    float viewed;
    bool built, personal, showingNews;
    WorkshopOrder owner;
    internal RectTransform Board { get; private set; }
    public int MaterialPage => pages[0];
    public int ProductPage => pages[1];

    static TMP_Text Line(Transform parent, string name, Rect bounds, float size)
    {
        var label = PaperUI.Text(parent, name, "", bounds, size);
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = size * .68f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    public void Build()
    {
        if (built) return;
        built = true;
        Board = PaperUI.Art(transform, "背包底图素材", new Rect(0,0,1,1)).rectTransform;
        Canvas.ForceUpdateCanvases();
        float unit = Mathf.Max(900, Board.rect.height);
        // Between the two straps: one item and its next use, or that sheet's own grades.
        headline = Line(Board, "翻看物件", new Rect(.285f,.921f,.389f,.044f), unit*.026f);
        details = Line(Board, "物件来历", new Rect(.284f,.884f,.391f,.041f), unit*.022f);
        nextUse = Line(Board, "帘子去处", new Rect(.516f,.749f,.39f,.038f), unit*.0205f);
        nextUse.color = HandbookInk.Moss;
        for (int s = 0; s < 2; ++s)
        {
            int section = s;
            float left = .105f + s*.425f;
            PaperUI.Text(Board, s == 0 ? "材料标题" : "成品标题", s == 0 ? "材料" : "成品",
                new Rect(left,.79f,.36f,.065f),unit*.038f);
            for (int i = 0; i < Slots; ++i)
            {
                float x = left + i % 2 * .202f, y = .735f - i / 2 * .165f;
                var pocket = pockets[s,i] = HandbookInk.Add(Board, $"{s}-{i}", new Rect(x,y-.142f,.18f,.153f),
                    HandbookInk.Motif.Pocket);
                var cell = pocket.rectTransform;
                pocket.gameObject.AddComponent<InventoryPocket>().Bind(this, s, i);
                labels[s,i] = Line(cell, "物品", new Rect(s == 0 ? .068f : .04f,.04f,s == 0 ? .864f : .58f,.25f), unit*.0205f);
                if (s == 0)
                {
                    var iconArea = PaperUI.Region(cell, "图标区域", new Rect(.1f,.39f,.8f,.55f));
                    icons[i] = PaperUI.Region(iconArea, "图标", new Rect(0,0,1,1)).gameObject.AddComponent<RawImage>();
                    icons[i].raycastTarget = false;
                    tools[i] = PaperUI.Region(iconArea, "铁匠铺工具", new Rect(0,0,1,1)).gameObject.AddComponent<WorkshopToolGraphic>();
                }
                else
                {
                    var plate = PaperUI.Region(cell, "帘面", new Rect(.15f,.39f,.70f,.53f));
                    pieces[i] = plate.gameObject.AddComponent<CurtainPatternGraphic>();
                    pieces[i].AlbumView = true;
                    pieces[i].raycastTarget = false;
                    var seal = stamps[i] = HandbookInk.Add(cell, "品相印", new Rect(.683f,.038f,.273f,.26f), HandbookInk.Motif.Seal);
                    seal.Fill(1);
                    grades[i] = Line(seal.transform, "品相", new Rect(.117f,.09f,.766f,.84f), unit*.024f);
                    grades[i].color = HandbookInk.Light;
                }
                dots[s,i] = HandbookInk.Add(cell, "新入袋", new Rect(.847f,.827f,.13f,.15f), HandbookInk.Motif.Dot).gameObject;
            }
            var pager = PaperUI.Region(Board, "分区翻页"+s, new Rect(left+.04f,.022f,.31f,.073f));
            pagers[s] = pager.gameObject;
            var back = PaperUI.Arrow(pager, "前一页", new Rect(.015f,0,.27f,1),90,() => TurnBy(section,-1));
            numbers[s] = Line(pager, "页码", new Rect(.295f,.06f,.41f,.88f),unit*.023f);
            var forward = PaperUI.Arrow(pager, "后一页", new Rect(.71f,0,.27f,1),-90,() => Turn(section));
            back.navigation = forward.navigation = new Navigation { mode = Navigation.Mode.None };
            pageNews[s] = HandbookInk.Add(pager, "还有新物件", new Rect(.909f,.57f,.075f,.27f), HandbookInk.Motif.Dot).gameObject;
        }
        Refresh();
    }

    public void OpenFirstPage()
    {
        // The copy of this widget in the online shop must never consume an alert.
        personal = true;
        pages[0] = pages[1] = 0;
        focusSlot = -1;
        Populate(true);
        owner?.ReadLegacyBagNotice();
    }

    public void Turn(int section) => TurnBy(section, 1);

    void TurnBy(int section, int delta)
    {
        int total = Mathf.Max(1, (counts[section] + Slots - 1) / Slots);
        pages[section] = (pages[section] + delta + total) % total;
        focusSide = section;
        focusSlot = -1;
        Populate(false);
    }

    static int Equipment(WorkshopOrder order) => (order?.HasUpgradedKnife == true ? 1 : 0) |
        (order?.HasAutomaticShuttle == true ? 2 : 0) | (order?.HasDrawingComb == true ? 4 : 0);

    void LateUpdate()
    {
        if (!built) return;
        var order = WorkshopOrder.Current;
        if (owner != order || revision != WorkshopInventory.Revision || curtainRevision != (order?.CurtainRevision ?? 0)
            || equipment != Equipment(order)) Refresh();
        if (!personal || owner == null || !Application.isFocused || GamePersistence.SaveMenuUI.ConsumesInput ||
            GamePersistence.GameSessionBootstrap.IsSwitching || FeatureTutorialOverlay.ConsumesInput) return;
        if (showingNews) AdvanceNotices(Mathf.Min(.10f, Time.unscaledDeltaTime));
        if (Keyboard.current != null) ReadKeys(Keyboard.current);
    }

    void ReadKeys(Keyboard keys)
    {
        if (keys.tabKey.wasPressedThisFrame)
        {
            Focus(1 - focusSide, 0);
            return;
        }
        int delta = keys.leftArrowKey.wasPressedThisFrame ? -1 : keys.rightArrowKey.wasPressedThisFrame ? 1 :
            keys.upArrowKey.wasPressedThisFrame ? -2 : keys.downArrowKey.wasPressedThisFrame ? 2 : 0;
        if (delta == 0 || counts[focusSide] == 0) return;
        int index = Mathf.Clamp(pages[focusSide] * Slots + focusSlot + delta, 0, counts[focusSide]-1);
        if (index / Slots != pages[focusSide]) TurnBy(focusSide, Math.Sign(delta));
        Focus(focusSide, index % Slots);
    }

    public void Refresh() => Populate(false);

    void Populate(bool locateNewest)
    {
        if (!built) return;
        owner = WorkshopOrder.Current;
        revision = WorkshopInventory.Revision;
        curtainRevision = owner?.CurtainRevision ?? 0;
        equipment = Equipment(owner);
        showingNews = false;
        viewed = 0;
        int changedSide = -1, changedSlot = -1;
        for (int s = 0; s < 2; ++s)
        {
            var list = s == 0 ? Materials() : Products();
            counts[s] = list.Count;
            int latest = -1, rank = -1;
            for (int j = 0; j < list.Count; ++j)
            {
                int r = list[j].NoticeRank(owner);
                if (r <= rank) continue;
                rank = r;
                latest = j;
            }
            int last = Mathf.Max(0, (list.Count - 1) / Slots);
            pages[s] = locateNewest && latest >= 0 ? latest / Slots : Mathf.Min(last, pages[s]);
            pagers[s].SetActive(last > 0);
            numbers[s].text = $"{pages[s] + 1} / {last + 1}";
            bool elsewhere = false;
            for (int j = 0; j < list.Count; ++j)
                if (j / Slots != pages[s] && list[j].NoticeRank(owner) >= 0) { elsewhere = true; break; }
            pageNews[s].SetActive(elsewhere);
            if (latest >= 0 && latest / Slots == pages[s] && (locateNewest || focusSide == s))
            {
                changedSide = s;
                changedSlot = latest % Slots;
            }
            for (int i = 0; i < Slots; ++i)
            {
                int index = pages[s] * Slots + i;
                Item item = visible[s,i] = index < list.Count ? list[index] : default;
                bool fresh = item.count > 0 && item.NoticeRank(owner) >= 0;
                showingNews |= fresh;
                dots[s,i].SetActive(fresh);
                pockets[s,i].raycastTarget = item.count > 0;
                pockets[s,i].Fill(item.count == 0 ? 0 : s+1, false);
                labels[s,i].text = item.count == 0 ? "" : s == 1 || item.tool > 0 ? item.name : $"{item.name} ×{item.count}";
                if (s == 0)
                {
                    var image = icons[i];
                    image.enabled = item.icon != null;
                    if (image.enabled && (image.texture == null || image.texture.name != item.icon)) PaperUI.SetArt(image, item.icon);
                    tools[i].gameObject.SetActive(item.tool != 0);
                    if (item.tool != 0) tools[i].Show(item.tool == 2, item.tool == 3);
                    continue;
                }
                pieces[i].gameObject.SetActive(item.curtain.HasValue);
                stamps[i].gameObject.SetActive(item.curtain.HasValue);
                if (!item.curtain.HasValue) continue;
                var c = item.curtain.Value;
                pieces[i].Finish = c.Finish;
                pieces[i].Show(item.imagePattern, isSample:true, showGuide:false, finish:c.Style.Edge);
                grades[i].text = item.GradeLabel;
                stamps[i].PressAt(fresh && personal ? 0 : HandbookInk.Settled);
            }
        }

        // A finished item takes priority if both panels changed during one action.
        int side = focusSide, slot = focusSlot;
        focusSlot = -1;
        if (changedSlot >= 0) Focus(changedSide, changedSlot);
        else if (slot >= 0 && visible[side,slot].count > 0) Focus(side,slot);
        else if (counts[side] > 0) Focus(side,0);
        else if (counts[1-side] > 0) Focus(1-side,0);
        else
        {
            headline.text = "随身竹篓";
            details.text = "还没有收进东西";
            nextUse.text = "";
        }
    }

    void AdvanceNotices(float elapsed)
    {
        if (!personal || !showingNews || owner == null || owner != WorkshopOrder.Current) return;
        viewed += elapsed;
        for (int i = 0; i < Slots; ++i)
            if (dots[1,i].activeSelf) stamps[i].PressAt(viewed);
        if (viewed < HandbookInk.Settled) return;
        showingNews = false;
        for (int s = 0; s < 2; ++s)
        for (int i = 0; i < Slots; ++i)
        {
            if (!dots[s,i].activeSelf) continue;
            Item item = visible[s,i];
            owner.ReadItem(item.key, item.curtain?.Id);
            dots[s,i].SetActive(false);
        }
    }

    internal void Focus(int side, int slot)
    {
        if (focusSide == side && focusSlot == slot) return;
        var item = visible[side, slot];
        if (item.count == 0) return;
        if (focusSlot >= 0) pockets[focusSide,focusSlot].Fill(focusSide + 1, false);
        focusSide = side;
        focusSlot = slot;
        pockets[side,slot].Fill(side + 1, true);
        if (!item.curtain.HasValue)
        {
            nextUse.text = "";
            headline.text = item.tool > 0 ? item.name : $"{item.name} ×{item.count}";
            details.text = item.hint;
            return;
        }

        var piece = item.curtain.Value;
        nextUse.text = owner?.SheetDestination(piece) ?? "";
        if (item.hint != null)
        {
            headline.text = $"{item.name} · 品相 {item.GradeLabel}";
            details.text = item.hint;
            return;
        }
        string material = piece.UsedSpotted ? "斑竹" : "竹丝";
        if (piece.UsedDefective) material += " · 含残丝";
        if (piece.Finish == WorkshopOrder.Surface.Woven)
        {
            headline.text = $"{item.name} · 编帘 {item.GradeLabel}";
            details.text = material;
        }
        else
        {
            headline.text = $"{item.name} · 综合 {item.GradeLabel}";
            string gradesLine = $"编帘 {WorkshopOrder.GradeText(piece.Weaving)}　刷漆 {WorkshopOrder.GradeText(piece.Lacquer)}";
            if (piece.Pattern.HasValue) gradesLine += "　纹样 " + WorkshopOrder.GradeText(piece.Pattern.Value);
            details.text = gradesLine + "　" + material;
        }
    }
}
