using UnityEngine;
using UnityEngine.UI;
using TMPro;
public sealed class OnlineShopPaperView:MonoBehaviour
{
    int category;
    int productPage;
    // The current UI has no configured catalogue; do not invent products or pages.
    public int ProductPage => productPage;
    public int ProductPageCount => 0;
    static readonly Color ArrowBlue = new Color32(67,91,152,255);
    public static int WrapPage(int value,int count) => count<=0 ? 0 : ((value%count)+count)%count;
    public void TurnPage(int offset) {
        if(ProductPageCount<=1)return;
        productPage=WrapPage(productPage+offset,ProductPageCount);
    }
    static Button BlueArrow(Transform parent,string name,Rect rect,float rotation,UnityEngine.Events.UnityAction action) {
        var button=PaperUI.Arrow(parent,name,rect,rotation,action);
        button.GetComponentInChildren<PaperTriangle>().color=ArrowBlue;
        return button;
    }
    TMP_Text title;
    Button previousCategory,nextCategory,previousPage,nextPage;
    RawImage[] cells = new RawImage[8];
    string[] names = {"材料","工具","成品"};
    public int Category => category;
    public void Build() {
        var left=PaperUI.Art(transform,"商店底图素材",new Rect(.11f,.02f,.375f,.96f)).rectTransform;
        var right=PaperUI.Region(transform,"商店同源背包",new Rect(.51f,.02f,.47f,.96f));right.gameObject.AddComponent<InventoryPaperView>().Build();
        Canvas.ForceUpdateCanvases();float height=left.rect.height;
        PaperUI.Text(left,"商店标题","·竹之家·网上商店～",new Rect(.05f,.925f,.90f,.06f),height*.043f);
        title=PaperUI.Text(left,"分类标题","材料",new Rect(.40f,.86f,.20f,.065f),height*.034f);
        previousCategory=BlueArrow(left,"上一分类",new Rect(.345f,.86f,.055f,.065f),90,()=>Select(category-1));
        nextCategory=BlueArrow(left,"下一分类",new Rect(.60f,.86f,.055f,.065f),-90,()=>Select(category+1));
        for(int i=0;i<8;i++) cells[i]=PaperUI.Art(left,"材料模块素材",new Rect(.255f+(i%2)*.27f,.675f-(i/2)*.183f,.205f,.145f));
        PaperUI.Text(left,"空状态","暂无商品",new Rect(.34f,.46f,.32f,.027f),height*.017f);
        PaperUI.Text(left,"发货说明","*注：48小时内发货 最快次日达～",new Rect(.06f,.035f,.88f,.055f),height*.030f);
        previousPage=BlueArrow(left,"上一商品页",new Rect(.035f,.45f,.09f,.09f),90,()=>TurnPage(-1));
        nextPage=BlueArrow(left,"下一商品页",new Rect(.875f,.45f,.09f,.09f),-90,()=>TurnPage(1));
        Select(0);
    }
    public void Select(int value) {
        category=WrapPage(value,names.Length);productPage=0;title.text=names[category];
        // Category arrows wrap; product arrows stay within their current category.
        foreach(var cell in cells) PaperUI.SetArt(cell,names[category]+"模块素材");
        previousCategory.interactable=nextCategory.interactable=true;
        previousPage.gameObject.SetActive(ProductPageCount>1);nextPage.gameObject.SetActive(ProductPageCount>1);
    }
}
