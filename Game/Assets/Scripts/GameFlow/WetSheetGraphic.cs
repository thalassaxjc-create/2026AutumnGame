using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

// Pulp, the wet edge and the lifted curl are built on the same laid-paper surface.
// Geometry follows the screen, while the waterline stays horizontal in the vat.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class WetSheetGraphic : MaskableGraphic
{
    enum Stage { Scooping, Peeling, Dry }
    Stage stage;
    float slope, amount, elapsed, finger;
    const int Columns=48, Rows=20;

    internal void Scoop(float lean, float filled, float time)
    {
        if (stage==Stage.Scooping && slope==lean && amount==filled && elapsed==time) return;
        stage=Stage.Scooping;
        slope=lean;
        amount=filled;
        elapsed=time;
        SetVerticesDirty();
    }

    internal void Lift(float height,float x)
    {
        stage=Stage.Peeling;
        amount=height;
        finger=x;
        SetVerticesDirty();
    }

    internal void Lay()
    {
        stage=Stage.Dry;
        amount=1;
        SetVerticesDirty();
    }

    float Curl(float x)
    {
        float skew=Mathf.Abs(finger-x)*.107f;
        float flex=(.021f+amount*.051f)*Mathf.Cos((x-finger)*4.5f);
        float y=.045f+.926f*amount+flex-skew*Mathf.Clamp01(amount*3);
        return Mathf.Clamp(y,.012f,.962f);
    }

    float Pulp(float x)
    {
        float wave=Mathf.Sin(22*x+elapsed*2)*.012f+Mathf.Sin(41*x+elapsed*1.7f)*.007f;
        float top=.068f+.928f*amount+(slope*(x-.5f)+wave)*(1-amount);
        return Mathf.Clamp(top,.018f,1);
    }

    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        Rect r=rectTransform.rect;
        if (r.width<1 || r.height<1) return;
        float u=Mathf.Min(r.width/790f,r.height/292f);
        Rect paper=new Rect(At(r,.05f,.073f),new Vector2(r.width*.9f,r.height*.854f));
        bool scooping=stage==Stage.Scooping, lifting=stage==Stage.Peeling;
        if(scooping)
        {
            Wash(m,r,new Color32(19,90,85,159),new Color32(108,170,156,103));
            for(int i=1;i<=66;i++)
            {
                float x=.012f+.901f*Noise(i*3);
                float y=.041f+.898f*Noise(i*41)+.01f*Mathf.Sin(elapsed*1.2f+i);
                float len=.007f+.034f*Noise(i+87);
                Stroke(m,At(r,x,y),At(r,x+len,y+slope*len),1.3f*u,new Color(1,.95f,.74f,.54f));
            }
        }
        int start=m.currentVertCount;
        for(int j=0;j<=Rows;j++)
        for(int i=0;i<=Columns;i++)
        {
            int seed=j*181+i*13;
            float x=i/(float)Columns;
            float v=j/(float)Rows;
            float y=Mathf.Lerp(lifting?Curl(x):0,scooping?Pulp(x):1,v);
            Vector2 pt=At(paper,x,y);
            pt.x+=(Noise(seed)-.5f)*3.4f*u;
            pt.y+=(Noise(seed+19)-.5f)*3.6f*u;
            Color colour=Color.Lerp(new Color32(227,204,159,255),new Color32(255,247,217,255),
                .28f+Noise(seed+113)*.28f+.39f*v);
            if(scooping)
            {
                colour=Color.Lerp(new Color32(192,209,174,207),colour,.21f+.67f*amount);
                colour.a*=.72f+.25f*amount;
            }
            else if(lifting)
            {
                colour=Color.Lerp(colour,new Color32(136,171,145,231),.21f+v*.18f);
                if(j==0) colour=new Color32(169,148,115,235);
            }
            m.AddVert(pt,colour,Vector2.zero);
        }
        for(int y=0;y<Rows;y++)
        for(int x=0;x<Columns;x++)
        {
            int i=start+y*(Columns+1)+x;
            m.AddTriangle(i,i+Columns+1,i+1);
            m.AddTriangle(i+1,i+Columns+1,i+Columns+2);
        }
        // The fibres are stationary. Drainage reveals them rather than stretching the paper.
        for(int i=1;i<=368;i++)
        {
            float x=.017f+.958f*Noise(i*23);
            float y=.018f+.964f*Noise(i*11);
            if (scooping && y>Pulp(x)-.01f || lifting && y<Curl(x)+.015f) continue;
            Vector2 p=At(paper,x,y), d=new Vector2(2+9*Noise(i+69),-4+9*Noise(i+91))*u;
            Stroke(m,p,p+d,u*(.48f+Noise(i*71)),i%3==0?new Color( .45f,.28f,.14f,.18f):new Color(1,.985f,.89f,.59f));
        }
        if(scooping) Water(m,r,paper,u);
        if(lifting) Roll(m,paper,u);
    }

    void Water(VertexHelper m, Rect r, Rect paper, float u)
    {
        Vector2 prev=At(paper,0,Pulp(0));
        for(int i=1;i<=Columns;i++)
        {
            float x=i/(float)Columns;
            Vector2 next=At(paper,x,Pulp(x));
            Stroke(m,prev,next,4*u,new Color(1,.99f,.83f,.67f));
            prev=next;
        }
        // Mark the actual surface of the water, not an extra balance gauge.
        Vector2 Waterline(float x)=>At(r,x,.5f+(x-.5f)*slope);
        bool level=Mathf.Abs(slope)<PaperBalance.Slope*PaperBalance.Tolerance;
        Stroke(m,Waterline(-.117f),Waterline(1.117f),6*u,new Color(0,.15f,.19f,.33f));
        Stroke(m,Waterline(-.117f),Waterline(1.117f),3*u,new Color(1,1,.96f,level ? .94f : .74f));
        for(int i=0;i<2;i++)
        {
            int s=i==0?-1:1;
            float x=i==0?-.049f:1.049f;
            Vector2 centre=At(r,x,.5f);
            Vector2 outside=centre+Vector2.right*(.045f*s*r.width);
            Vector2 inside=centre-Vector2.right*(.073f*s*r.width);
            Stroke(m,inside+Vector2.down*4*u,outside+Vector2.down*4*u,44*u,Cast);
            Stroke(m,inside,outside,41*u,Walnut);
            Stroke(m,inside,outside,35*u,Oak);
            Stroke(m,inside+Vector2.up*12*u,outside+Vector2.up*12*u,6*u,BronzeWood);
            Stroke(m,inside+Vector2.up*14*u,outside+Vector2.up*14*u,2*u,Honey);
            for(int j=0;j<3;j++)
            {
                Vector2 p=inside+Vector2.right*s*(10+j*5)*u;
                Stroke(m,p+Vector2.down*17*u,p+Vector2.up*17*u,3*u,Flax);
            }
            Pin(m,centre,12*u);
            if (!level && s*slope>0)
            {
                Vector2 hint=centre+Vector2.up*(36+4*Mathf.Sin(elapsed*4))*u;
                Stroke(m,hint-Vector2.one*11*u,hint,4*u,Flax);
                Stroke(m,hint+new Vector2(11,-11)*u,hint,4*u,Flax);
            }
        }
    }

    void Roll(VertexHelper m, Rect r, float u)
    {
        Vector2 Lip(float x)=>At(r,x,Curl(x));
        float Fold(float x)=>u*(12+8*amount+8*Mathf.Max(0,1-Mathf.Abs(x-finger)*3));
        for(int i=0;i<Columns;i++)
        {
            float a=i/(float)Columns,b=(i+1)/(float)Columns;
            Vector2 p=Lip(a), q=Lip(b);
            Vector2 w=Vector2.up*Fold(a), v=Vector2.up*Fold(b);
            Facet(m,p-w*1.46f,p+w*.45f,q+v*.45f,q-v*1.46f,Color.clear,new Color(.20f,.15f,.08f,.57f));
            Facet(m,p-w*.45f,p+w*.22f,q+v*.22f,q-v*.45f,new Color32(177,147,103,255),new Color32(255,252,228,255));
            Facet(m,p+w*.22f,p+w,q+v,q+v*.22f,new Color32(255,252,228,255),new Color32(224,211,178,255));
            Stroke(m,p+w,q+v,2*u,new Color(1,1,.93f,.92f));
            Stroke(m,p-w*.44f,q-v*.44f,1.4f*u,new Color(.37f,.31f,.21f,.45f));
        }
        if(amount<.015f)
        {
            Vector2 tip=Lip(.5f)+Vector2.up*(52*u);
            Stroke(m,tip-Vector2.up*22*u,tip,4*u,Walnut);
            Stroke(m,tip-Vector2.one*10*u,tip,4*u,Walnut);
            Stroke(m,tip+new Vector2(10,-10)*u,tip,4*u,Walnut);
        }
    }
}
