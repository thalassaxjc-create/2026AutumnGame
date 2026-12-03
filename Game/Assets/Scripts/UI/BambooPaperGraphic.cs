using UnityEngine;
using UnityEngine.UI;

/// <summary>Flat, ink-edged craft materials. Deterministic mesh grain; no native resource allocation.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BambooPaperGraphic : MaskableGraphic
{
    public enum Material { Paper, Workmat, Note, Ribbon, Basket }
    public Material Kind;
    static readonly Color Ink = new Color(.16f, .19f, .17f);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Color fill = Kind == Material.Paper ? new Color(.95f,.94f,.89f)
            : Kind == Material.Workmat ? new Color(.73f,.62f,.43f)
            : Kind == Material.Note ? new Color(.91f,.88f,.76f)
            : Kind == Material.Ribbon ? new Color(.29f,.44f,.36f) : new Color(.65f,.52f,.32f);
        // Small, deliberate offsets preserve the silhouette of cut paper and ink drawing.
        Vector2[] outline = {
            new Vector2(r.xMin + 2,r.yMin + 3), new Vector2(r.xMin,r.yMax - 5),
            new Vector2(r.xMin + r.width*.32f,r.yMax - 2), new Vector2(r.xMax - 3,r.yMax),
            new Vector2(r.xMax,r.yMin + 7), new Vector2(r.xMin + r.width*.64f,r.yMin)
        };
        if (Kind == Material.Paper)
            outline = new[] { new Vector2(r.xMin,r.yMin), new Vector2(r.xMin,r.yMax),
                new Vector2(r.xMax,r.yMax), new Vector2(r.xMax,r.yMin) };
        if (Kind == Material.Note) {
            outline = new[] { new Vector2(r.xMin,r.yMin+2), new Vector2(r.xMin+3,r.yMax-7),
                new Vector2(r.xMax-24,r.yMax),new Vector2(r.xMax,r.yMax-25),new Vector2(r.xMax-2,r.yMin+6) };
        }
        if (Kind == Material.Ribbon && r.width > 500)
            outline = new[] { new Vector2(r.xMin,r.yMin+2), new Vector2(r.xMin,r.yMax-22),
                new Vector2(r.xMin+29,r.yMax-22), new Vector2(r.xMin+29,r.yMax-6),
                new Vector2(r.xMin+81,r.yMax-6), new Vector2(r.xMin+81,r.yMax),
                new Vector2(r.xMax-3,r.yMax-2), new Vector2(r.xMax,r.yMin+6) };
        Vector2 center = r.center;
        for(int i=0;i<outline.Length;i++) {
            Triangle(vh,center,outline[i],outline[(i+1)%outline.Length],fill);
            if(Kind != Material.Paper) Line(vh,outline[i],outline[(i+1)%outline.Length],3.3f,Ink);
        }
        // Fibres are low contrast and finite; they are rebuilt only when the UI mesh is dirtied.
        var rng = new System.Random(Kind == Material.Paper ? 211 : 37);
        int count = Mathf.Min(Kind == Material.Paper ? 2400 : Kind == Material.Workmat ? 1400 : 480,
            Mathf.Max(12, Mathf.RoundToInt(r.width * r.height * .004f)));
        for(int i=0;i<count;i++) {
            Vector2 a = new Vector2(Mathf.Lerp(r.xMin+7,r.xMax-7,(float)rng.NextDouble()),
                Mathf.Lerp(r.yMin+8,r.yMax-28,(float)rng.NextDouble()));
            Color fibre = i%3==0 ? new Color(1,1,.93f,.12f) : new Color(.19f,.22f,.17f,.055f);
            Vector2 length = Kind == Material.Workmat || Kind == Material.Ribbon
                ? new Vector2(3+(float)rng.NextDouble()*19,.3f) : new Vector2(.8f,(float)rng.NextDouble()*3+1);
            Vector2 end = a + length;
            end.x = Mathf.Min(end.x,r.xMax-8); end.y = Mathf.Min(end.y,r.yMax-9);
            // Leave the stepped cut and folded corner free of stray fibres.
            if (Kind == Material.Ribbon && r.width > 500 && a.x < r.xMin+83 && a.y > r.yMax-25) continue;
            if (Kind == Material.Note && a.x > r.xMax-28 && a.y > r.yMax-30) continue;
            Line(vh,a,end,.65f,fibre);
        }
        if(Kind == Material.Workmat) {
            for(int i=0;i<21;i++) {
                float y = r.yMin+12+i*(r.height-24)/20;
                Line(vh,new Vector2(r.xMin+9,y),new Vector2(r.xMax-9,y+1.5f),.7f,new Color(.25f,.24f,.14f,.12f));
            }
            Line(vh,new Vector2(r.xMin+19,r.yMin+12),new Vector2(r.xMin+17,r.yMax-12),2,Ink);
            Line(vh,new Vector2(r.xMax-18,r.yMin+12),new Vector2(r.xMax-16,r.yMax-12),2,Ink);
        }
        if(Kind == Material.Basket) {
            for(int i=1;i<11;i++) Line(vh,new Vector2(r.xMin+i*r.width/11,r.yMin+5),new Vector2(r.xMin+i*r.width/11-4,r.yMax-8),2,new Color(.28f,.29f,.19f,.6f));
            for(int i=1;i<5;i++) Line(vh,new Vector2(r.xMin+5,r.yMin+i*r.height/5),new Vector2(r.xMax-5,r.yMin+i*r.height/5+2),3,new Color(.87f,.77f,.53f));
            Line(vh,new Vector2(r.xMin+1,r.yMax-8),new Vector2(r.xMax-2,r.yMax-6),6,Ink);
        }
    }

    static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color) {
        int i=vh.currentVertCount;
        vh.AddVert(a,color,Vector2.zero); vh.AddVert(b,color,Vector2.zero); vh.AddVert(c,color,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);
    }
    static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color) {
        Vector2 d=(b-a).normalized; Vector2 n=new Vector2(-d.y,d.x)*width*.5f;
        Triangle(vh,a-n,a+n,b+n,color); Triangle(vh,b+n,b-n,a-n,color);
    }
}
