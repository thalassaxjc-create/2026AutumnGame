using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class PaperInspectionGraphic : MaskableGraphic
{
    static readonly Color32 Shade = new(163,146,115,255);
    static readonly Color32 Light = new(246,223,176,255);
    bool specimen;
    PaperInspectionRound.Sample sample;
    float lamp;
    const int SegmentCount = 28;
    uint scanned;
    internal bool ScannedAcross => scanned == (1u << SegmentCount) - 1;
    internal float Lamp => lamp;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
        useLegacyMeshGeneration = false;
    }

    internal void LayPaper(PaperInspectionRound.Sample sheet)
    {
        specimen = false;
        sample = sheet;
        lamp = -.17f;
        scanned = 0;
        SetVerticesDirty();
    }

    internal void ShowSpecimen(PaperInspectionRound.Condition condition)
    {
        specimen = true;
        sample = new PaperInspectionRound.Sample(condition,new Vector2(.5f,.5f),.78f);
        lamp = .5f;
        SetVerticesDirty();
    }

    internal void MoveLamp(Vector2 pointer)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,pointer,null,out var local)
            || !rectTransform.rect.Contains(local)) return;
        Rect paper = PaperRect();
        SetLamp((local.x - paper.xMin) / paper.width);
    }

    internal void Nudge(int direction, float dt)
    {
        if (direction == 0) return;
        float start = lamp < 0 ? (direction == 1 ? 0 : 1) : lamp;
        SetLamp(start + direction * .69f * Mathf.Min(dt, .1f));
    }

    void SetLamp(float x)
    {
        x = Mathf.Clamp01(x);
        if (Mathf.Abs(x-lamp) < .001f) return;
        lamp = x;
        for (int i = 0; i < SegmentCount; i++)
            if (Mathf.Abs((i+.5f) / SegmentCount - x) < .08f) scanned |= 1u << i;
        SetVerticesDirty();
    }

    Rect PaperRect()
    {
        Rect board = rectTransform.rect;
        return new Rect(board.xMin + board.width * .056f, board.yMin + board.height * .146f,
            board.width * .888f, board.height * .78f);
    }

    float Illumination(Vector2 point)
    {
        if (lamp < 0) return 0;
        float distance = Mathf.Abs(point.x - lamp - (point.y - .5f) * (specimen ? .06f : .24f));
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, specimen ? .56f : .19f, distance));
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        if (bounds.width <= 0f || bounds.height <= 0f)
            return;
        Rect paper = specimen ? bounds : PaperRect();
        if (!specimen)
        {
            var shadow = bounds;
            shadow.x += 5; shadow.y -= 9;
            Box(mesh,shadow,Cast);
            Wash(mesh,bounds,new Color32(50,35,27,255),new Color32(94,65,45,255));
            for (int i = 0; i < 180; ++i)
            {
                Vector2 p=At(bounds,.92f*Noise(i*11),Noise(i*9));
                Stroke(mesh,p,p+Vector2.right*(bounds.width*.073f*Noise(743+i)),.8f,
                    i%3==0 ? new Color32(224,188,109,49) : (Color32)Cast);
            }
            float lip = bounds.height*.018f;
            for(int side=0;side<2;side++)
            {
                float y = side==0 ? bounds.yMin : bounds.yMax-lip;
                Wash(mesh,new Rect(bounds.xMin,y,bounds.width,lip),Walnut,BronzeWood);
                for (int end=0;end<2;end++)
                {
                    float x = end==0 ? bounds.xMin+.024f*bounds.width : bounds.xMax-.024f*bounds.width;
                    Pin(mesh,new Vector2(x,side==0 ? y+lip*2.2f : y-lip*1.25f),lip*.64f);
                }
            }
            for (int i=2;i>=1;i--)
            {
                shadow = paper;
                shadow.x += 3*i; shadow.y -= 4*i;
                Box(mesh,shadow,Cast);
            }
        }

        int columns = specimen ? 12 : 43;
        int rows = specimen ? 4 : 9;
        int seed = (int)(sample.Position.x * 1024f);
        for(int row=0;row<rows;row++)
            for(int col=0;col<columns;col++)
            {
                float x=col/(float)columns, y=row/(float)rows;
                AddPaperCell(mesh,paper,new Vector2(x,y),new Vector2((col+1f)/columns,(row+1f)/rows));
            }

        // Sparse laid lines, short bast fibres and the feathered deckle are stable as the lamp moves.
        float grain = specimen ? .85f : paper.height*.0047f;
        int lines = specimen ? 6 : 42;
        for (int i=1; i<lines; i++)
        {
            float y=paper.yMin+paper.height*(i+Noise(i)*.12f)/lines;
            float inset=paper.width*.019f*Noise(i*7);
            Vector2 a=new(paper.xMin+inset,y), b=new(paper.xMax-inset,y+grain*.3f);
            Stroke(mesh,a,b,grain*.57f,new Color32(126,86,40,28));
            Stroke(mesh,a+Vector2.up*grain,b+Vector2.up*grain,grain*.42f,new Color32(255,241,205,55));
        }
        for(int i=0; i<(specimen?42:870); i++)
        {
            float x=Noise(seed+17*i);
            float y=Noise(seed+73*i);
            Vector2 p=At(paper,x,y);
            Vector2 fibre=new Vector2(1.1f+6.2f*Noise(i),Noise(i+251)*4-2)*grain;
            if (x > .975f) fibre.x = -fibre.x;
            var c=i%3==0 ? new Color32(116,84,43,39) : new Color32(255,250,218,83);
            Stroke(mesh,p,p+fibre,grain*.53f,c);
            if (!specimen && i%4==0)
            {
                bool top=(i&4)==0;
                Vector2 edge=At(paper,x,top?1:0);
                Stroke(mesh,edge,edge+new Vector2(fibre.x*.4f,grain*(top?1:-1)*(1+Noise(i+111)*1.4f)),grain*.8f,
                    Color32.Lerp(Shade,Light,Illumination(new Vector2(x,top?1:0))));
            }
        }
        DrawDefect(mesh,paper);
        if (specimen) return;
        // A brass index rides the rule. It records coverage, never the answer.
        float notch=paper.width/SegmentCount, h=bounds.height*.014f;
        float bottom=bounds.yMin+bounds.height*.066f;
        Box(mesh,new Rect(paper.xMin-4,bottom-3,paper.width+8,h+6),Umber);
        for(int i=0;i<SegmentCount;i++)
        {
            Color tint=(scanned&(1u<<i))==0 ? new Color32(117,90,60,255) :
                ScannedAcross ? new Color32(167,208,149,255) : (Color32)Honey;
            Wash(mesh,new Rect(paper.xMin+notch*i,bottom,notch-1,h),tint,Color.Lerp(tint,Flax,.35f));
        }
        if(lamp<0) return;
        Vector2 center=new(paper.xMin+lamp*paper.width,bottom+h*.5f);
        Vector2 dx=Vector2.right*h*1.3f,dy=Vector2.up*h*2.1f;
        Facet(mesh,center-dx,center+dy,center+dx,center-dy,Walnut,Honey);
        Facet(mesh,center-dx*.53f,center+dy*.65f,center+dx*.53f,center-dy*.65f,Flax);
    }

    void AddPaperCell(VertexHelper mesh, Rect paper, Vector2 min, Vector2 max)
    {
        int start = mesh.currentVertCount;
        Vector2 topLeft = new(min.x, max.y), bottomRight = new(max.x, min.y);
        mesh.AddVert(At(paper, min.x, min.y), Color32.Lerp(Shade, Light, Illumination(min)), Vector2.zero);
        mesh.AddVert(At(paper, topLeft.x, topLeft.y), Color32.Lerp(Shade, Light, Illumination(topLeft)), Vector2.zero);
        mesh.AddVert(At(paper, max.x, max.y), Color32.Lerp(Shade, Light, Illumination(max)), Vector2.zero);
        mesh.AddVert(At(paper, bottomRight.x, bottomRight.y), Color32.Lerp(Shade, Light, Illumination(bottomRight)), Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }

    void DrawDefect(VertexHelper mesh, Rect paper)
    {
        Vector2 origin=At(paper,sample.Position.x,sample.Position.y);
        float strength=Illumination(sample.Position);
        if (strength<.025f) return;
        float size=specimen ? Mathf.Min(paper.height,paper.width)*1.7f : Mathf.Min(paper.height,paper.width*.8f);
        switch(sample.Defect)
        {
            case PaperInspectionRound.Condition.Crease:
            {
                Vector2 axis=new Vector2(1f,sample.Slant).normalized;
                Vector2 n=Vector2.Perpendicular(axis)*size*.006f;
                Vector2 p=origin-axis*size*.224f;
                for(int i=1;i<=14;i++)
                {
                    float t=i/14f;
                    float weight=Mathf.Sin((i-.5f)*Mathf.PI/14);
                    Vector2 q=origin+axis*((t-.5f)*size*.448f)+n*Noise(i)*.68f;
                    Stroke(mesh,p-n,q-n,size*.014f,Fade(136,91,50,strength*weight*.34f));
                    Stroke(mesh,p,q,size*.0065f,Fade(103,62,28,strength*weight*.96f));
                    Stroke(mesh,p+n,q+n,size*.0078f,Fade(255,255,246,strength*weight));
                    p=q;
                }
                break;
            }
            case PaperInspectionRound.Condition.ThinSpot:
            {
                // Pulp loss has a feathered, irregular falloff rather than a punched outline.
                Bloom(mesh,origin,new Vector2(size*.184f,size*.119f),Fade(255,254,232,strength),sample.Slant);
                Bloom(mesh,origin+Vector2.right*size*.024f,new Vector2(size*.137f,size*.078f),
                    Fade(255,255,251,strength),-sample.Slant);
                for(int i=0;i<27;i++)
                {
                    var p=origin+new Vector2(Noise(i+27)-.5f,(Noise(37*i)-.5f)*.67f)*size*.17f;
                    Stroke(mesh,p,p+new Vector2(size*.021f,size*.003f),size*.003f,Fade(255,255,251,strength*.88f));
                }
                break;
            }
            case PaperInspectionRound.Condition.Pinholes:
            {
                // One tiny tear, with loose fibres catching the light at its two lips.
                // No dark contour, repeated circles or deep cavity.
                float unit=Mathf.Max(1.8f,size*(specimen ? .018f : .0095f));
                Vector2 axis=new Vector2(1f,sample.Slant*.58f).normalized*unit;
                Vector2 n=Vector2.Perpendicular(axis);
                Bloom(mesh,origin,Vector2.one*unit*5.3f,Fade(255,255,238,strength),sample.Slant);
                Vector2 a=origin-axis*1.24f, b=origin+axis*1.11f;
                Stroke(mesh,a-n*.72f,b-n*.46f,unit*.83f,Fade(168,106,46,strength*.88f));
                Facet(mesh,a,origin+n*.86f-axis*.42f,b,origin-n*.76f,Fade(255,255,255,strength));
                for(int i=-1;i<=1;i+=2)
                {
                    var tip=origin+axis*i*.77f;
                    var end=tip+axis*(1.83f*i)+n*(.19f*i);
                    Stroke(mesh,tip-n*.12f,end,unit*.24f,Fade(144,106,58,strength*.86f));
                    Stroke(mesh,tip,end+n*.44f,unit*.30f,Fade(255,255,255,strength));
                    Stroke(mesh,tip,tip+axis*.83f*i+n*1.1f,unit*.25f,Fade(255,255,255,strength));
                }
                break;
            }
        }
    }

    static Color32 Fade(byte r, byte g, byte b, float alpha) => new(r, g, b, (byte)Mathf.RoundToInt(alpha * 255f));

    static void Bloom(VertexHelper mesh, Vector2 center, Vector2 radius, Color32 tint, float slant)
    {
        const int segments=20;
        int first=mesh.currentVertCount;
        mesh.AddVert(center,tint,Vector2.zero);
        tint.a=0;
        for(int i=0;i<=segments;i++)
        {
            float angle=2f*Mathf.PI*i/segments;
            float r=1f+.19f*Mathf.Sin(angle*3f)*slant+.08f*Mathf.Sin(angle*7f);
            Vector2 edge=Vector2.Scale(radius*r,new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
            mesh.AddVert(center+edge,tint,Vector2.zero);
            if (i>0) mesh.AddTriangle(first,first+i+1,first+i);
        }
    }
}
