using UnityEngine;
using UnityEngine.UI;

// A deckled sheet held against a lit window. The backlight follows the
// thin corner, while the screen and the paper fibres stay in room space.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class TransmittedPaper : MaskableGraphic
{
    const int Across = 34, Down = 20;
    static readonly Color32 Dull = new(215,184,129,255);
    static readonly Color32 Fibre = new(135,99,56,54);
    static readonly Color32 Light = new(255,255,242,255);
    bool turned;
    int corner;
    float shown;
    const float TurnDuration = 1.05f;
    float turnAge;
    Text clue, demoCaption;

    internal void Lay(int thin,bool fresh,bool rotated=false, Text caption=null)
    {
        corner = thin;
        turned = rotated;
        if (!clue)
        {
            clue = WorkshopStoryUI.Label(transform,"薄角","纸薄",new Rect(),22,
                new Color32(124,55,27,255), TextAnchor.MiddleCenter,true);
            clue.raycastTarget = false;
        }
        clue.gameObject.SetActive(thin>=0);
        Vector2 position = thin==0 ? new Vector2(.239f,.692f) : new Vector2(.761f,.308f);
        var anchor=clue.rectTransform;
        anchor.anchorMin=anchor.anchorMax=position;
        anchor.anchoredPosition=Vector2.zero;
        anchor.sizeDelta = new Vector2(90,40);
        shown = fresh && !HandbookInk.ReduceMotion ? 0 : 1;
        turnAge = turned && shown == 0 ? 0 : TurnDuration;
        demoCaption = caption;
        if (demoCaption) demoCaption.text = "只转竹帘 · 夹架不动";
        Settle();
        SetVerticesDirty();
    }

    void Update()
    {
        if (shown>=1) return;
        if (turnAge < TurnDuration)
            turnAge = Mathf.Min(TurnDuration,turnAge + Time.unscaledDeltaTime);
        else
            shown=Mathf.Min(1,shown+Time.unscaledDeltaTime*2.4f);
        Settle();
        SetVerticesDirty();
    }

    void Settle()
    {
        // The fixed clamp is the reference, so the paper and frame never spin.
        if (clue) clue.canvasRenderer.SetAlpha(shown);
        if (demoCaption && shown >= .55f)
        {
            demoCaption.text = corner == 0 ? "第二张 · 左上角亮" : "第二张 · 右下角亮";
            demoCaption = null;
        }
    }

    static float Grain(int n)
    {
        uint x=(uint)n;
        x^=x<<13; x^=x>>17; x^=x<<5;
        return (x%239)/238f;
    }

    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        Rect r=rectTransform.rect;
        if (r.width<2 || r.height<2) return;
        Vector2 At(float x,float y)=>new(r.x+x*r.width,r.y+y*r.height);
        float scale=Mathf.Min(r.width/435f,r.height/260f);
        Vector2 tilt=new(.013f,-.026f);
        Rect frame=new(At(-.028f,-.043f),new Vector2(r.width*1.056f,r.height*1.086f));
        BambooBenchArt.Wash(m,frame,BambooBenchArt.Walnut,BambooBenchArt.BronzeWood);
        BambooBenchArt.Stroke(m,At(-.026f,1.039f),At(1.026f,1.039f),2*scale,BambooBenchArt.Honey);
        for (int i=0;i<2;i++)
            BambooBenchArt.Pin(m,At(i==0 ? -.014f : 1.014f,.5f),4*scale);
        if (turnAge < TurnDuration)
        {
            TurnBamboo(m,r,scale,turnAge/TurnDuration);
            return;
        }
        for (int pass=0; pass<2; ++pass)
        {
            int begin=m.currentVertCount;
            for (int y=0; y<=Down; ++y)
            for (int x=0; x<=Across; ++x)
            {
                float u=x/(float)Across,v=y/(float)Down;
                int j=x*157+y*971;
                float dx=(Grain(j)-.5f)*.012f,dy=(Grain(j+9)-.5f)*.017f;
                Vector2 p=new Vector2(u+dx,v+dy);
                float depth=corner<0 ? 1 : (corner==0 ? new Vector2(u,1-v) : new Vector2(1-u,v)).magnitude;
                float through=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.19f,.59f,depth+(Grain(j+3)-.5f)*.045f));
                var baseColour=Color.Lerp((Color)Dull,new Color(1,.916f,.765f),.18f+Grain(j+1)*.22f+v*.22f);
                Color tone=pass==0 ? new Color(.05f,.025f,0,.43f) :
                    Color.Lerp(baseColour,Light,through*Mathf.Lerp(.57f,1f,shown));
                if (pass==0) p+=tilt;
                m.AddVert(At(p.x,p.y),tone,Vector2.zero);
            }
            for(int y=0; y<Down; ++y)
            for(int x=0; x<Across; ++x)
            {
                int i=begin+y*(Across+1)+x;
                m.AddTriangle(i,i+Across+1,i+1);
                m.AddTriangle(i+1,i+Across+1,i+Across+2);
            }
        }
        for(int i=1;i<=260;i++)
        {
            Vector2 p=At(.035f+.93f*Grain(23*i),.036f+.93f*Grain(131*i));
            Vector2 delta=new Vector2(1+10*Grain(73*i),12*Grain(79*i)-6)*scale;
            BambooBenchArt.Stroke(m,p,p+delta,scale*(.8f+Grain(97*i)),i%3==0?Fibre:new Color32(255,250,224,142));
        }
        // Light through the slats is visible only where the paper is thin.
        if (corner<0) return;
        Vector2 Near(float u,float v)=>corner==0 ? At(u,1-v) : At(1-u,v);
        Color32 lattice=new(148,116,64,(byte)(92*shown));
        for(int i=1;i<=6;i++)
        {
            float u=i*.064f;
            float edge=.422f-u;
            BambooBenchArt.Stroke(m,Near(u,.002f),Near(u,edge),scale*2.1f,lattice);
            if(i%2==0) BambooBenchArt.Stroke(m,Near(.002f,u),Near(edge,u),scale*2.1f,lattice);
        }
        // The knot belongs to the bamboo, never to the stationary clamp.
        Vector2 Knot(float x,float y)=>turned?At(1-x,y):At(x,1-y);
        Tie(m,Knot,scale);
    }

    // Show the tied mat lifting free of the stationary frame. A new sheet
    // forms only after it is seated in the opposite orientation.
    static void TurnBamboo(VertexHelper m,Rect r,float scale,float t)
    {
        float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.89f,t));
        float tilt=turn * Mathf.PI;
        float shrink=1-.55f*Mathf.Sin(tilt);
        Vector2 right = new Vector2(Mathf.Cos(tilt),-Mathf.Sin(tilt))*shrink*r.width;
        Vector2 up = new Vector2(-right.y,right.x)*(r.height/r.width);
        Vector2 At(float u,float v) => r.center+right*(u-.5f)+up*(v-.5f);
        BambooBenchArt.Facet(m,At(0,0),At(1,0),At(1,1),At(0,1),BambooBenchArt.Oak,BambooBenchArt.Honey);
        for(int i=1; i<44; ++i)
        {
            float u=i/44f;
            BambooBenchArt.Stroke(m,At(u,0),At(u,1),scale*shrink*1.7f,BambooBenchArt.BronzeWood);
        }
        for(int i=0; i<5; ++i)
        {
            float v=.06f+.22f*i;
            BambooBenchArt.Stroke(m,At(0,v),At(1,v),scale*shrink*3f,BambooBenchArt.Flax);
        }
        Tie(m,(x,y)=>At(x,1-y),scale*shrink);
    }

    static void Tie(VertexHelper m,System.Func<float,float,Vector2> Knot,float scale)
    {
        Color32 ribbon=new(184,47,27,255);
        Color32 shade=new(107,33,27,255);
        BambooBenchArt.Facet(m,Knot(.006f,-.058f),Knot(.082f,-.051f),Knot(.075f,.034f),Knot(.004f,.029f),
            shade,ribbon);
        BambooBenchArt.Facet(m,Knot(.033f,-.008f),Knot(.069f,.003f),Knot(.052f,.142f),Knot(.03f,.111f),
            shade,ribbon);
        BambooBenchArt.Facet(m,Knot(.052f,-.017f),Knot(.072f,-.024f),Knot(.146f,.055f),Knot(.111f,.08f),
            ribbon,shade);
        BambooBenchArt.Stroke(m,Knot(.012f,-.03f),Knot(.069f,-.024f),scale*2.6f,new Color32(255,149,83,255));
    }
}
