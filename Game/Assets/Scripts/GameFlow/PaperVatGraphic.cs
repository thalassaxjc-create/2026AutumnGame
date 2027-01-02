using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

// The oak vat and the fixed water marks are independent of the moving bamboo screen.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class PaperVatGraphic : MaskableGraphic
{
    bool filled;
    internal void Fill(bool water)
    {
        if (filled==water) return;
        filled=water;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper m)
    {
        m.Clear();
        Rect r=rectTransform.rect;
        if(r.width<1 || r.height<1) return;
        float unit=Mathf.Min(r.height/430f,r.width/1090f);
        Vector2 P(float x,float y)=>At(r,x,y);
        Rect Area(float x,float y,float w,float h)=>new Rect(P(x,y),new Vector2(w*r.width,h*r.height));
        void Line(float x,float y,float u,float v,float size,Color color)=>
            Stroke(m,P(x,y),P(u,v),unit*size,color);
        Box(m,Area(.006f,-.026f,1,1),new Color32(26,20,13,118));
        Wash(m,r,Walnut,BronzeWood);
        Wash(m,Area(.004f,.011f,.992f,.98f),new Color32(86,48,28,255),new Color32(156,100,51,255));
        for(int i=0;i<300;i++)
        {
            float x=.009f+.945f*Noise(i*11), y=.014f+.968f*Noise(i*7);
            Line(x,y,x+.008f+.036f*Noise(i),y+.001f,.8f+i%3*.25f,
                i%3==0?new Color(1,.88f,.57f,.22f):new Color(.21f,.12f,.07f,.23f));
        }
        for(int i=1;i<8;i++)
        {
            float y=i*.108f+.02f;
            Line(.012f,y,.988f,y,2,Cast);
            Line(.012f,y+.003f,.988f,y+.003f,.95f,new Color(1,.83f,.5f,.31f));
        }
        for(int i=0;i<2;i++)
        {
            float y=i==0?.006f:.89f;
            Wash(m,Area(.014f,y,.972f,.103f),Walnut,new Color32(121,72,43,255));
            Line(.015f,y+.006f,.98f,y+.006f,3,Walnut);
            Line(.015f,y+.094f,.98f,y+.094f,2,Honey);
            for(int j=0;j<2;j++)
            {
                float x=j==0?.018f:.944f;
                Wash(m,Area(x,y+.01f,.038f,.079f),new Color32(44,47,34,255),new Color32(97,93,68,255));
                Line(x,y+.087f,x+.038f,y+.087f,2,Honey);
                Pin(m,P(x+.019f,y+.05f),6.2f*unit);
            }
        }
        Wash(m,Area(.312f,.899f,.376f,.087f),Umber,new Color32(75,53,32,255));
        Line(.318f,.902f,.682f,.902f,1,BronzeWood);
        Pin(m,P(.323f,.944f),4*unit);
        Pin(m,P(.677f,.944f),4*unit);
        if(filled)
        {
            Wash(m,Area(.022f,.11f,.956f,.776f),new Color32(38,85,79,255),new Color32(130,176,149,255));
            Wash(m,Area(.022f,.78f,.956f,.106f),Color.clear,new Color(0,.12f,.16f,.65f));
            Wash(m,Area(.022f,.11f,.956f,.11f),new Color(0,.12f,.16f,.53f),Color.clear);
            // Light from the mullioned window, broken up by reflected wavelets.
            for (int i=0;i<5;i++)
            {
                float x=.093f+.17f*i;
                Facet(m,P(x-.05f,.11f),P(x+.075f,.886f),P(x+.137f,.886f),P(x+.012f,.11f),
                    new Color(1,.99f,.76f,.018f),new Color(1,.99f,.85f,.132f));
            }
            for(int i=0;i<203;i++)
            {
                float x=.028f+Noise(i+7)*.9f;
                float y=.119f+Noise(i*13)*.748f;
                Line(x,y,x+.008f+.037f*Noise(i),y+.004f*Noise(i*21),.6f+Noise(i+23)*1.8f,
                    i%3==0?new Color(.04f,.22f,.18f,.28f):new Color(1,.98f,.82f,.46f));
            }
            for(int i=0;i<2;i++)
            {
                float x=i==0?.025f:.915f;
                for(int j=-3;j<=3;j++)
                {
                    float y=.5f+j*.04f;
                    bool mid=j==0;
                    float left=i==0?x:mid?x:x+.03f;
                    float right=i==0&&!mid?x+.03f:x+.06f;
                    Line(left,y,right,y,mid?7:2.5f,Cast);
                    Line(left,y,right,y,mid?4:1.2f,mid?Color.white:Flax);
                }
            }
        }
        else
        {
            // A slant of light on a dry board.
            Facet(m,P(.11f,.11f),P(.23f,.88f),P(.46f,.88f),P(.34f,.11f),new Color(1,.83f,.55f,.09f));
            Facet(m,P(.372f,.11f),P(.492f,.88f),P(.518f,.88f),P(.398f,.11f),new Color(1,.83f,.55f,.09f));
        }
        Line(.018f,.11f,.982f,.11f,4,BronzeWood);
        Line(.018f,.89f,.982f,.89f,3,Walnut);
    }
}
