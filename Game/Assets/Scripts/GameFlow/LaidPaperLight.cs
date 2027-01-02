using UnityEngine;
using UnityEngine.UI;

// The light reveals the bindings of the selected screen, including the
// player's day-two pattern. A coloured hem never stains the paper.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class LaidPaperLight : MaskableGraphic
{
    CurtainPatternDesign design;
    float raised;
    internal bool Lit { get; private set; }

    internal bool PawPrint { get; private set; }

    internal void Prepare(CurtainPatternKind pattern, bool pawPrint = false)
    {
        design = CurtainPatternDesign.Get(pattern);
        PawPrint = pawPrint;
        raycastTarget = false;
        Lit = false;
        raised = 0;
        SetVerticesDirty();
    }

    internal void Toggle()
    {
        Lit = !Lit;
        Advance();
    }

    void Update()
    {
        if (raised != (Lit ? 1 : 0)) Advance();
    }

    void Advance()
    {
        float goal = Lit ? 1 : 0;
        raised = HandbookInk.ReduceMotion ? goal : Mathf.MoveTowards(raised, goal, Time.unscaledDeltaTime * 2.4f);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        if (rect.width < 1 || rect.height < 1) return;
        Vector2 At(float x, float y) => new(rect.xMin + rect.width * x, rect.yMin + rect.height * y);
        float lift = Mathf.SmoothStep(0,1,raised);
        Color32 shade = new(152,95,42,(byte)(lift*23));
        Color32 sun = new(255,255,240,(byte)(lift*204));
        mesh.AddVert(At(0,0),shade,Vector2.zero);
        mesh.AddVert(At(0,1),sun,Vector2.zero);
        mesh.AddVert(At(1,1),sun,Vector2.zero);
        mesh.AddVert(At(1,0),sun,Vector2.zero);
        mesh.AddTriangle(0,1,2);
        mesh.AddTriangle(2,3,0);

        // Spaced laid lines and the much fainter impression of bamboo.
        Color32 stem = new(146,104,58,(byte)(9 + 23 * lift));
        for (int j=1; j<70; j++)
        {
            float x=j/70f;
            CurtainPatternGraphic.Line(mesh,At(x,.014f),At(x+.001f,.984f),1.1f,stem);
        }
        Color32 fibre = new(143,86,39,(byte)(15+75*lift));
        Color32 glint = new(255,255,254,(byte)(26+205*lift));
        void Thread(Vector2 a, Vector2 b, float w)
        {
            var offset = Vector2.down * w;
            CurtainPatternGraphic.Line(mesh,a+offset,b+offset,w,fibre);
            CurtainPatternGraphic.Line(mesh,a,b,w,glint);
        }
        float width = Mathf.Max(1.4f,rect.height*.0062f);
        if (design == null)
        {
            for (int i=1; i<9; i++)
                Thread(At(.017f,i/9f),At(.983f,i/9f),width*.75f);
        }
        else foreach (var band in design.Bands)
            foreach (var stroke in band)
            {
                Vector2 FromCloth(Vector2 p) => At(.017f+.966f*p.x,.03f+.94f*p.y);
                Thread(FromCloth(stroke.Start),FromCloth(stroke.End),stroke.Fine ? width*.56f : width);
            }
        if (PawPrint && lift > .02f) Emboss(mesh, At(.175f,.22f), Mathf.Min(rect.width,rect.height)*.085f, lift);
    }

    // Indentation in the pulp, visible only when the sheet is backlit.
    // A dark lower bevel and a thin upper rim keep it separate from the red village seal.
    static void Emboss(VertexHelper mesh, Vector2 origin, float size, float amount)
    {
        Vector2 Turn(float x,float y) => new Vector2(.965f*x+.259f*y,.965f*y-.259f*x)*size;
        void Pad(float x,float y,float w,float tall,float angle,bool palm=false)
        {
            const int count=24;
            Vector2 middle = origin + Turn(x,y);
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            for (int pass=0;pass<2;pass++)
            {
                int start=mesh.currentVertCount;
                Vector2 offset = pass==0 ? Vector2.down * (size*.082f) : Vector2.zero;
                Color32 tone = pass==0 ? new Color32(103,68,26,(byte)(amount*113)) :
                    new Color32(255,255,235,(byte)(amount*221));
                mesh.AddVert(middle+offset,tone,Vector2.zero);
                for (int i=0;i<count;i++)
                {
                    float t=i*(2*Mathf.PI/count);
                    float a=Mathf.Cos(t),b=Mathf.Sin(t);
                    float u=w*a, v=tall*b;
                    if (palm)
                    {
                        u *= 1 - .32f*b;
                        if (b<0) v += tall*.3f*Mathf.Pow(-b,12);
                    }
                    mesh.AddVert(middle+offset+Turn(c*u-s*v,c*v+s*u),tone,Vector2.zero);
                    mesh.AddTriangle(start,start+1+(i+1)%count,start+1+i);
                }
            }
        }
        Pad(0,-.41f,.65f,.55f,0,true);
        Pad(-.78f,.22f,.19f,.31f,.56f);
        Pad(-.29f,.65f,.22f,.34f,.15f);
        Pad(.25f,.68f,.21f,.34f,-.13f);
        Pad(.74f,.27f,.195f,.31f,-.48f);
    }
}
