using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static BambooBenchArt;

// Shared paper, tools and timber for the finishing benches. The stationary ink
// belongs to its own mesh so moving the lamp or shuttle never rebuilds the desk.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CraftDeskGraphic : MaskableGraphic
{
    enum Print { Desk, Sample, Button, Note, Seal }
    Print surface;

    internal static readonly Color32 Ink = new(47, 43, 32, 255);
    internal static readonly Color32 Jade = new(42, 82, 69, 255);
    internal static readonly Color32 Cinnabar = new(157, 56, 35, 255);
    internal static readonly Color32 Rice = new(246, 232, 197, 255);
    internal static readonly Color32 Wanted = new(221, 230, 197, 255);
    static readonly Rect Full = new(0, 0, 1, 1);

    internal static CurtainPatternGraphic Cloth(Transform parent,string name,Rect area)
    {
        var cloth = WorkshopStoryUI.Region(parent,name,area).gameObject.AddComponent<CurtainPatternGraphic>();
        cloth.OnDesk = true;
        return cloth;
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        useLegacyMeshGeneration = false;
    }

    static void Draw(Transform root, Print kind)
    {
        var g = WorkshopStoryUI.Region(root, "刻线", Full).gameObject.AddComponent<CraftDeskGraphic>();
        g.raycastTarget = false;
        g.surface = kind;
        g.transform.SetAsFirstSibling();
    }

    static RectTransform Paper(Transform parent, string name, Rect area, BambooPaperGraphic.Material stock)
    {
        var r = WorkshopStoryUI.Region(parent, name, area);
        var g = r.gameObject.AddComponent<BambooPaperGraphic>();
        g.Kind = stock;
        g.raycastTarget = false;
        return r;
    }

    internal static Transform Table(Transform parent, string name)
    {
        var background = Paper(parent, name, Full, BambooPaperGraphic.Material.Paper);
        background.GetComponent<BambooPaperGraphic>().raycastTarget = true;
        WorkshopStoryUI.Panel(background, "案底", new Rect(.038f,.049f,.932f,.891f), new Color32(50,29,15,40));
        var desk = Paper(background,"案面",new Rect(.034f,.059f,.932f,.891f), BambooPaperGraphic.Material.Workmat);
        Draw(desk, Print.Desk);
        return desk;
    }

    internal static RectTransform Note(Transform parent, string name, Rect area)
    {
        var r = WorkshopStoryUI.Region(parent, name, area);
        var shadow = new Rect(.003f,-.009f,.996f,.975f);
        WorkshopStoryUI.Panel(r,"纸影",shadow,new Color32(75,44,20,62));
        var paper = Paper(r,"宣纸",Full,BambooPaperGraphic.Material.Note);
        Draw(paper, Print.Note);
        return r;
    }

    internal static void Seal(Transform parent, string caption, Rect area)
    {
        var seal = WorkshopStoryUI.Region(parent,"朱印",area);
        seal.localRotation = Quaternion.Euler(0, 0, -5f);
        var square = seal.gameObject.AddComponent<AspectRatioFitter>();
        square.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        square.aspectRatio = 1;
        Draw(seal,Print.Seal);
        WorkshopStoryUI.Label(seal,"印文",caption,new Rect(.09f,.11f,.82f,.78f),31,Rice,bold:true);
    }

    internal static Button Action(Transform parent, string name, string label, Rect area, UnityAction run,
        bool primary = false, bool sample = false, bool shelf = true)
    {
        var button = WorkshopStoryUI.Button(parent,name,label,area,
            sample ? Rice : primary ? Jade : WorkshopStoryUI.Wood,primary ? 31 : 27,run);
        Draw(button.transform, sample && shelf ? Print.Sample : Print.Button);
        var colors = button.colors;
        colors.highlightedColor = sample ? new Color(1,.9f,.74f) : new Color(1.28f,1.22f,1.1f);
        colors.pressedColor = new Color(.86f,.76f,.61f);
        colors.disabledColor = new Color(.64f,.63f,.58f,.54f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        return button;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r = rectTransform.rect;
        if (r.width < 1 || r.height < 1) return;
        switch (surface)
        {
            case Print.Desk:
                Wash(mesh,Rect.MinMaxRect(r.xMin+4,r.yMin+6,r.xMax-4,r.yMax-6),
                    new Color32(63,39,20,27),new Color32(255,243,176,53));
                Rule(mesh,r,.041f,.959f,.821f);
                Rule(mesh,r,.041f,.959f,.139f);
                // Soft bamboo silhouettes sit in the unworked margins.
                Branch(mesh,At(r,.57f,.98f),r.height*.14f,1);
                Branch(mesh,At(r,.38f,.032f),r.height*.105f,-1);
                break;
            case Print.Note:
                Branch(mesh,At(r,.062f,.976f),Mathf.Min(r.height,r.width)*.27f,1);
                Rule(mesh,r,.07f,.93f,.94f);
                Rule(mesh,r,.07f,.93f,.06f);
                break;
            case Print.Sample:
            case Print.Button:
                bool sample = surface == Print.Sample;
                Wash(mesh,r,new Color32(60,36,11,32),new Color32(255,231,171,14));
                Box(mesh,new Rect(r.xMin,r.yMin-3,r.width,3),Cast);
                Color rule = sample ? new Color32(117,86,51,137) : new Color32(242,204,134,156);
                Frame(mesh,r,4,1.35f,rule);
                if (sample)
                {
                    for(int i=0;i<50;i++)
                    {
                        var a=At(r,.06f+.82f*Noise(217+i),.06f+.86f*Noise(63+i));
                        Stroke(mesh,a,a+new Vector2(1f,3+Noise(i)*5),.73f,new Color32(87,61,30,38));
                    }
                    Rule(mesh,r,.12f,.88f,.261f);
                }
                break;
            case Print.Seal:
                Box(mesh,r,Cinnabar);
                Frame(mesh,r,4,1.7f,Rice);
                for (int i=0;i<45;i++)
                {
                    var a=At(r,Noise(i*5),Noise(73+i));
                    Stroke(mesh,a,a+Vector2.right*Noise(i)*3,1.1f,new Color32(255,219,178,103));
                }
                break;
        }
    }

    static void Rule(VertexHelper m,Rect r,float start,float end,float y)
    {
        var a=At(r,start,y);
        var b=At(r,end,y);
        Stroke(m,a,b,1.8f,new Color32(81,55,33,144));
        Stroke(m,a+Vector2.down*1.6f,b+Vector2.down*1.6f,1,new Color32(255,226,149,121));
        for(int i=0;i<2;i++)
        {
            var p = i==0?a:b;
            Facet(m,p+Vector2.left*5,p+Vector2.up*3,p+Vector2.right*5,p+Vector2.down*3,Walnut);
        }
    }

    static void Frame(VertexHelper m,Rect r,float inset,float width,Color tint)
    {
        if (r.height < 2*inset || r.width < 2*inset) return;
        var lo=r.min+Vector2.one*inset;
        var hi=r.max-Vector2.one*inset;
        var bl=new Vector2(lo.x,hi.y);
        var tr=new Vector2(hi.x,lo.y);
        Stroke(m,lo,bl,width,tint);
        Stroke(m,bl,hi,width,tint);
        Stroke(m,hi,tr,width,tint);
        Stroke(m,tr,lo,width,tint);
    }

    static void Branch(VertexHelper mesh,Vector2 p,float size,int sign)
    {
        Color tint = new Color32(49,76,51,32);
        var stem = new Vector2(size,-size*.31f)*sign;
        Stroke(mesh,p,p+stem,size*.013f,tint);
        for(int i=0;i<7;i++)
        {
            Vector2 a=p+stem*(.12f+i*.138f);
            var leaf = new Vector2(.25f+.19f*Noise(i),i%2==0 ? -.39f : .083f)*(size*sign);
            Vector2 n=Vector2.Perpendicular(leaf)*.074f;
            var bend=a+leaf*.34f;
            Facet(mesh,a,bend+n*1.4f,a+leaf,bend-n*.42f,tint);
        }
    }
}
