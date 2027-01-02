using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BambooBenchArt;

// Both tools live on the old curtain. A click elsewhere cannot set a stitch or move a roller.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class RepairDiagram : MaskableGraphic, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    static readonly Vector2[] Stitch =
    {
        new(.128f,.47f), new(.198f,.65f), new(.338f,.65f), new(.408f,.47f),
        new(.548f,.47f), new(.618f,.65f), new(.758f,.65f), new(.828f,.47f)
    };
    const float Tie = .921f, Margin = .026f;
    const float Rail = .178f, Bottom = .164f, Top = .836f;
    static readonly Color32 Silk = new(255,249,221,255);
    static readonly Color32 Cord = new(75,57,37,208);
    static readonly Color32 Brass = new(255,211,121,255);
    static readonly Color32 Red = new(172,57,36,255);

    Action<string> explain;
    Action finish;
    WorkshopOrder current;
    bool mending, dragging;
    int leg;
    float advance, end, pressed;
    string instruction;

    bool Tail => leg == Stitch.Length-1;
    bool Taut => Mathf.Abs(end-Tie) <= Margin;
    Vector2 Tool => !mending ? new Vector2(Rail, Mathf.Lerp(Bottom,Top,leg==0 ? pressed : 1-pressed))
        : Tail ? new Vector2(end, Stitch[leg].y) : Vector2.Lerp(Stitch[leg],Stitch[leg+1],advance);

    internal static RepairDiagram Create(Transform parent) =>
        WorkshopStoryUI.Region(parent, "旧帘返修图", new Rect(.189f,.403f,.622f,.544f))
            .gameObject.AddComponent<RepairDiagram>();

    internal void Show(WorkshopOrder order, bool thread, Action<string> cue, Action done)
    {
        if (current != order || thread != mending)
        {
            current = order;
            mending = thread;
            leg = 0;
            advance = pressed = 0;
            end = Stitch[^1].x;
        }
        explain = cue;
        finish = done;
        dragging = false;
        instruction = null;
        raycastTarget = true;
        gameObject.SetActive(true);
        Guide();
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        dragging = false;
        explain = null;
        finish = null;
    }

    void Say(string text)
    {
        if (text == instruction) return;
        instruction = text;
        explain?.Invoke(text);
    }

    void Guide()
    {
        if (!mending)
            Say(leg == 0 ? "第二张帘左边翘了。按住下方的木压辊，沿左边的金线往上推。" :
                "压到了头。顺着竹丝往回滚到底，把翘边压实，再松手。");
        else if (!Tail)
            Say(leg == 0 ? "按住左边的银针，沿金色虚线拖过断口，把龟纹接上。\n中途可以松手，再从针尖接着走。" :
                "贴着亮起的金线走针。走到右边，再把松线收紧。");
        else if (Taut)
            Say("线绷直了，松开鼠标打结。");
        else
            Say(end > Tie ? "太紧了，往回松一点。针尖停在两道红刻线之间时松手。" :
                "按住针往右拉，收掉余线。针尖停在两道红刻线之间时松手。");
    }

    Vector2 Point(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var p);
        var r = rectTransform.rect;
        return new Vector2((p.x-r.x)/r.width,(p.y-r.y)/r.height);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (finish == null || e.button != PointerEventData.InputButton.Left) return;
        Vector2 d = Point(e)-Tool;
        dragging = Mathf.Abs(d.x)<(mending ? .067f : .101f) && Mathf.Abs(d.y)<.11f;
        if (!dragging)
        {
            Say(mending ? "按住银针再拖。松手后，针会停在刚才的位置。" : "先按住木压辊，再顺着帘边推。");
            return;
        }
        Guide();
        SetVerticesDirty();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging || e.button != PointerEventData.InputButton.Left) return;
        Vector2 p = Point(e);
        if (!mending)
        {
            if (Mathf.Abs(p.x-Rail)>.135f)
            {
                Say("顺着左边的竹丝推，别让压辊滑出帘边。");
                return;
            }
            float t = Mathf.InverseLerp(Bottom,Top,p.y);
            pressed = Mathf.Max(pressed,leg==0 ? t : 1-t);
            if (pressed>.965f)
            {
                if (leg==0) { leg=1; pressed=0; UIClickAudio.PlayClick(); }
                else pressed=1;
            }
        }
        else if (!Tail)
        {
            // Only the current seam can advance. An off-course stroke keeps the last good stitch.
            Vector2 a = Stitch[leg], v = Stitch[leg+1] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude);
            Vector2 d = p-(a+t*v);
            if (d.x*d.x*2.8f + d.y*d.y > .0121f)
            {
                Say("偏离旧纹了。把鼠标移回针尖，沿亮线继续。");
                return;
            }
            advance = Mathf.Max(advance,t);
            if (advance >= .84f)
            {
                leg++;
                advance = 0;
                UIClickAudio.PlayClick();
            }
        }
        else end = Mathf.Clamp(p.x,Stitch[^1].x,.974f);
        Guide();
        SetVerticesDirty();
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!dragging || e.button != PointerEventData.InputButton.Left) return;
        dragging = false;
        SetVerticesDirty();
        if (mending ? !Tail || !Taut : leg != 1 || pressed < 1) return;
        Action done = finish;
        current = null;
        gameObject.SetActive(false);
        UIClickAudio.PlayClick();
        done?.Invoke();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width<1 || r.height<1) return;
        float u = Mathf.Min(r.width/980f,r.height/510f);
        Vector2 P(Vector2 xy) => At(r,xy.x,xy.y);
        void Line(float x,float y,float xx,float yy,float w,Color c) =>
            Stroke(mesh,At(r,x,y),At(r,xx,yy),u*w,c);
        void Edge(float x,float y,float w,float h,Color low,Color high) =>
            Wash(mesh,new Rect(At(r,x,y),new Vector2(w*r.width,h*r.height)),low,high);
        Edge(.007f,-.025f,1,1,Cast,Cast);
        Edge(0,0,1,1,Walnut,Oak);
        Edge(.006f,.012f,.988f,.977f,Oak,Honey);
        Edge(.009f,.02f,.982f,.962f,new Color32(23,42,36,255),new Color32(55,74,56,255));
        Edge(.051f,.084f,.906f,.825f,Walnut,Umber);
        // Each slat carries a narrow bevel and an irregular internal fibre.
        for(int i=0;i<100;i++)
        {
            float x=.055f+i*.0089f;
            float n=Noise(i);
            Color shade=Color.Lerp(Oak,BronzeWood,n*.88f);
            Edge(x,.095f,.00855f,.81f,shade,Color.Lerp(Honey,Flax,.12f+n*.55f));
            Line(x+.0013f,.099f,x+.0013f,.9f,1.2f,new Color(1,.93f,.66f,.53f));
            float y=.13f+.55f*Noise(i*11);
            Line(x+.0054f,y,x+.0051f,y+.12f,.9f,new Color(.3f,.2f,.1f,.22f));
        }
        for(int side=0;side<2;side++)
        {
            float y=side==0 ? .061f : .901f;
            Edge(.037f,y,.926f,.043f,Walnut,Oak);
            Line(.039f,y+.04f,.96f,y+.04f,2,Honey);
            for(int j=0;j<2;j++) Pin(mesh,At(r,.054f+j*.892f,y+.023f),6*u);
        }
        void CordLine(Vector2 a,Vector2 b,bool fresh=false)
        {
            Stroke(mesh,a+Vector2.down*2*u,b+Vector2.down*2*u,(fresh?6:3)*u,Cord);
            Stroke(mesh,a,b,(fresh?4:2)*u,fresh?Silk:new Color32(250,222,170,221));
        }
        for(int i=0;i<5;i++)
        {
            float y=.16f+i*.168f;
            if(i==2 && mending) continue;
            CordLine(At(r,.054f,y),At(r,.946f,y));
            for(int j=0;j<12;j++) Line(.089f+j*.074f,y-.007f,.092f+j*.074f,y+.007f,2,Flax);
        }
        if (mending)
        {
            // Intact lower halves show which band of the turtle pattern needs mending.
            for(int i=0;i<Stitch.Length-1;i++)
            {
                Vector2 a=Stitch[i], b=Stitch[i+1];
                if (a.y>.5f || b.y>.5f)
                    CordLine(At(r,a.x,.94f-a.y),At(r,b.x,.94f-b.y));
                if(i<leg)
                {
                    CordLine(P(a),P(b),true);
                    Vector2 p=P(a);
                    Stroke(mesh,p+new Vector2(-3,-6)*u,p+new Vector2(3,6)*u,3*u,Silk);
                }
                else
                {
                    for(int j=0;j<7;j++)
                    {
                        Vector2 from=P(Vector2.Lerp(a,b,j/7f)), to=P(Vector2.Lerp(a,b,(j+.67f)/7f));
                        if(i==leg) Stroke(mesh,from,to,9*u,Walnut);
                        Stroke(mesh,from,to,(i==leg ? 5 : 3)*u,i==leg ? Brass : Cord);
                    }
                    if(i==leg) CordLine(P(a),P(Tool),true);
                }
            }
            CordLine(At(r,.055f,.47f),P(Stitch[0]),true);
            if(Tail)
            {
                float slack=Mathf.InverseLerp(Tie,Stitch[^1].x,end);
                Vector2 prev=P(Stitch[^1]);
                for(int i=1;i<=18;i++)
                {
                    float k=i/18f;
                    var pos=Vector2.Lerp(P(Stitch[^1]),P(Tool),k)+Vector2.down*(slack*Mathf.Sin(k*Mathf.PI)*49*u);
                    CordLine(prev,pos,true);
                    prev=pos;
                }
                for(int side=-1;side<=1;side+=2)
                {
                    float x=Tie+side*Margin;
                    Line(x,.375f,x,.565f,6,Flax);
                    Line(x,.374f,x,.565f,3,Red);
                }
            }
            Vector2 tip=P(Tool);
            Vector2 tangent=Tail ? Vector2.right : (P(Stitch[leg+1])-P(Stitch[leg])).normalized;
            Vector2 n=Vector2.Perpendicular(tangent)*u;
            Vector2 basePoint=tip-tangent*59*u;
            Stroke(mesh,basePoint-3*n,tip-3*n,10*u,Cast);
            Facet(mesh,basePoint-6*n,basePoint+6*n,tip,tip,new Color32(82,74,60,255));
            Facet(mesh,basePoint-3*n,basePoint+4*n,tip,tip,new Color32(141,167,170,255),Silk);
            Stroke(mesh,basePoint+2*n,tip,2*u,Color.white);
            Stroke(mesh,basePoint,basePoint+12*u*tangent,3*u,Walnut);
            for(int j=0;j<3;j++)
            {
                Vector2 at=basePoint+(13+j*4)*u*tangent;
                Stroke(mesh,at-5*n,at+5*n,3*u,Red);
            }
            Stroke(mesh,basePoint-6*n,basePoint-16*n-25*u*tangent,3*u,Silk);
            if(Tail && Taut) Oval(mesh,tip,9*u,9*u,new Color(1,.94f,.6f,.56f));
        }
        else
        {
            // A lifted edge casts a tapering shadow; the second pass sets it flat.
            for(int k=0;k<36;k++)
            {
                float y=.11f+k*.0218f;
                float lift = leg==0 ? (y>Tool.y ? 1 : .27f) : y<Tool.y ? .27f : 0;
                float w=.13f*lift*(1+.22f*Mathf.Cos(y*13f));
                if(w<=0) continue;
                Edge(.055f,y,w+.023f,.022f,Cast,Cast);
                Edge(.055f,y,w,.022f,Honey,Color.Lerp(Honey,Flax,.44f));
                Line(.055f+w,y,.055f+w,y+.022f,2,Walnut);
            }
            Line(Rail,Bottom,Rail,Top,9,Walnut);
            Line(Rail,Bottom,Rail,Top,4,Brass);
            float sign=leg==0?1:-1;
            for(int i=0;i<4;i++)
            {
                float y=.27f+.15f*i;
                Line(Rail-.013f,y,Rail,y+.021f*sign,4,Flax);
                Line(Rail+.013f,y,Rail,y+.021f*sign,4,Flax);
            }
            float cy=Tool.y;
            Edge(.055f,cy-.046f,.248f,.082f,Cast,Cast);
            Edge(.056f,cy-.017f,.244f,.034f,Walnut,Honey);
            Edge(.09f,cy-.041f,.176f,.083f,Umber,Walnut);
            Edge(.094f,cy-.037f,.168f,.056f,Walnut,Oak);
            Edge(.094f,cy+.019f,.168f,.018f,BronzeWood,Honey);
            for(int j=0;j<2;j++)
            {
                float x=.105f+.137f*j;
                Line(x,cy-.036f,x,cy+.036f,7,Brass);
                Pin(mesh,At(r,x,cy),5*u);
            }
        }
    }
}
