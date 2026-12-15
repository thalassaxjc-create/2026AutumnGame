using UnityEngine;
using UnityEngine.UI;
using TMPro;
public sealed class OnlineShopPaperView:MonoBehaviour
{
    int category;
    TMP_Text title;
    Button previousCategory,nextCategory,previousPage,nextPage;
    RawImage[] cells = new RawImage[8];
    string[] names = {"材料","工具","成品"};
    public int Category => category;
    public void Build() {
        var left=PaperUI.Art(transform,"商店底图素材",new Rect(.11f,.02f,.375f,.96f)).rectTransform;
        var right=PaperUI.Region(transform,"商店同源背包",new Rect(.51f,.02f,.47f,.96f));right.gameObject.AddComponent<InventoryPaperView>().Build();
        PaperUI.Text(left,"商店标题","·竹之家·网上商店～",new Rect(.06f,.9f,.88f,.065f),38);
        title=PaperUI.Text(left,"分类标题","材料",new Rect(.25f,.81f,.5f,.07f),32);
        previousCategory=PaperUI.Arrow(left,"上一分类",new Rect(.14f,.81f,.08f,.07f),90,()=>Select(category-1));
        nextCategory=PaperUI.Arrow(left,"下一分类",new Rect(.78f,.81f,.08f,.07f),-90,()=>Select(category+1));
        for(int i=0;i<8;i++) cells[i]=PaperUI.Art(left,"材料模块素材",new Rect(.25f+(i%2)*.26f,.62f-(i/2)*.16f,.22f,.145f));
        PaperUI.Text(left,"空状态","暂无商品",new Rect(.25f,.04f,.5f,.06f),26);
        previousPage=PaperUI.Arrow(left,"上一商品页",new Rect(.05f,.44f,.09f,.09f),90,()=>Select(category-1));
        nextPage=PaperUI.Arrow(left,"下一商品页",new Rect(.86f,.44f,.09f,.09f),-90,()=>Select(category+1));
        Select(0);
    }
    public void Select(int value) {
        category=Mathf.Clamp(value,0,2);title.text=names[category];
        // Empty categories each have one nontransactional page. Crossing it visits the adjacent category.
        foreach(var cell in cells) PaperUI.SetArt(cell,names[category]+"模块素材");
        previousCategory.interactable=previousPage.interactable=category>0;
        nextCategory.interactable=nextPage.interactable=category<2;
    }
}
