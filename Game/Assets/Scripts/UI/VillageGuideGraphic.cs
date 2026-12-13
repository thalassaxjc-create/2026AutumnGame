using UnityEngine;
using UnityEngine.UI;

/// <summary>Small ink plaques and a gold folded chevron, drawn in the existing HUD atlas.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class VillageGuideGraphic : MaskableGraphic
{
    bool isArrow;

    protected override void Awake()
    {
        useLegacyMeshGeneration = false;
        base.Awake();
    }

    static VillageGuideGraphic Create(RectTransform hud, string title, float width, float height)
    {
        var g = new GameObject(title, typeof(RectTransform), typeof(VillageGuideGraphic))
            .GetComponent<VillageGuideGraphic>();
        g.raycastTarget = false;
        g.rectTransform.SetParent(hud, false);
        g.rectTransform.SetAsFirstSibling();
        g.rectTransform.sizeDelta = new Vector2(width, height);
        return g;
    }

    public static RectTransform Arrow(RectTransform hud)
    {
        var g = Create(hud, "主线方向", 50, 42);
        g.isArrow = true;
        g.SetVerticesDirty();
        return g.rectTransform;
    }

    public static RectTransform Plaque(RectTransform hud, string title)
    {
        var g = Create(hud, title + "地名", title.Length * 27 + 55, 48);
        var text = new GameObject("地名", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(g.transform, false);
        text.rectTransform.sizeDelta = g.rectTransform.sizeDelta;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.fontSize = 26;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color32(255, 246, 212, 255);
        InteractionPromptUI.EnsureChineseFont(text);
        text.text = title;
        return g.rectTransform;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 tint)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, tint, new Vector2(.5f,.5f));
            vh.AddVert(b, tint, new Vector2(.5f,.5f));
            vh.AddVert(c, tint, new Vector2(.5f,.5f));
            vh.AddTriangle(i, i+1, i+2);
        }
        void Fold(float w, float bottom, float top, float notch, Color32 lit, Color32 shade)
        {
            Tri(new(-w,bottom),new(0,top),new(0,notch),lit);
            Tri(new(w,bottom),new(0,notch),new(0,top),shade);
        }
        Color32 ink = new(35,43,34,245), gold = new(241,198,113,255);
        if (isArrow)
        {
            Color32 rim = new(78,45,22,244);
            Fold(24,-17,20,-5,rim,rim);
            Fold(20,-12,16,-2,new(255,251,202,255),new(255,235,160,255));
            Fold(15,-8,12,1,new(255,198,59,255),new(251,128,27,255));
            return;
        }

        void Frame(float w, float h, Color32 color)
        {
            Tri(new(-w,-h),new(-w,h),new(w,h),color);
            Tri(new(-w,-h),new(w,h),new(w,-h),color);
            for (int s=-1; s<=1; s+=2)
                Tri(new(s*w,h),new(s*(w+9),0),new(s*w,-h),color);
        }
        float r = rectTransform.rect.width * .5f - 10;
        Frame(r,24,ink);
        Frame(r-2,22,gold);
        Frame(r-3.6f,20.4f,new(44,72,60,255));
        for (int i=-1; i<=1; i+=2)
        {
            float x = i*(r-4);
            Tri(new(x-4,0),new(x,5),new(x+4,0),gold);
            Tri(new(x-4,0),new(x+4,0),new(x,-5),gold);
        }
        Tri(new(-10,-23),new(10,-23),new(0,-34),ink);
        Tri(new(-6,-24),new(6,-24),new(0,-30),gold);
    }
}
