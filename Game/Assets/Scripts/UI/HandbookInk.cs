using UnityEngine;
using UnityEngine.UI;

// All ornaments draw through the canvas' shared white texture, including the red seals.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class HandbookInk : MaskableGraphic
{
    internal enum Motif { Bamboo, Seal, Dot, Rule, Bookmark, Pocket, Honor }
    Motif motif;
    int amount;
    bool activeInk;
    float shine;
    const string MotionKey = "Riverside.Notebook.ReduceMotion";
    static int reduceMotion = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetMotion() => reduceMotion = -1;
    internal static bool ReduceMotion
    {
        get
        {
            if (reduceMotion < 0) reduceMotion = PlayerPrefs.GetInt(MotionKey, 0);
            return reduceMotion != 0;
        }
        set
        {
            reduceMotion = value ? 1 : 0;
            PlayerPrefs.SetInt(MotionKey, reduceMotion);
            PlayerPrefs.Save();
        }
    }
    internal static readonly Color32 Moss = new(58, 99, 76, 255);
    internal static readonly Color32 Red = new(163, 60, 40, 255);
    internal static readonly Color32 Quiet = new(119, 102, 77, 255);
    internal static readonly Color32 Light = new(255, 244, 212, 255);

    internal static HandbookInk Add(Transform parent, string name, Rect region, Motif shape)
    {
        var ink = PaperUI.Region(parent, name, region).gameObject.AddComponent<HandbookInk>();
        ink.raycastTarget = false;
        ink.motif = shape;
        return ink;
    }

    internal void Fill(int value, bool inked = true)
    {
        if (amount == value && activeInk == inked) return;
        amount = value;
        activeInk = inked;
        SetVerticesDirty();
    }

    internal void Glint(float progress)
    {
        if (Mathf.Approximately(shine, progress)) return;
        shine = progress;
        SetVerticesDirty();
    }

    // One fall, a short squash on contact and a dry impression. Both views
    // drive the same gesture in unscaled time while gameplay is paused.
    internal const float Contact = .19f, Settled = .55f;
    internal void PressAt(float age)
    {
        float nextShine = 0f;
        if (age < Settled && !ReduceMotion)
        {
            float t = Mathf.Clamp01(age / Contact);
            float lift = 1 - t * t;
            float rebound = Mathf.Clamp01((age - Contact) / .21f);
            float squash = Mathf.Cos(rebound * Mathf.PI * 1.6f) * (1f-rebound);
            float scale = 1f + .17f * lift - .09f * squash;
            rectTransform.anchoredPosition = new Vector2(0, Mathf.Min(13f, rectTransform.rect.height * .27f) * lift);
            rectTransform.localScale = new Vector3(scale + .07f * squash, scale, 1);
            nextShine = Mathf.Max(0, 1 - Mathf.Abs(age - Contact) / (age < Contact ? .08f : Settled - Contact));
        }
        else
        {
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.localScale = Vector3.one;
        }
        if (Mathf.Approximately(shine,nextShine)) return;
        shine = nextShine;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0 || r.height <= 0) return;
        float w = r.width, h = r.height;
        void Quad(float x, float y, float width, float height, Color32 c, float rise = 0, float inset = 0)
        {
            var i = mesh.currentVertCount;
            x += r.xMin; y += r.yMin;
            mesh.AddVert(new Vector3(x,y),c,Vector2.zero);
            mesh.AddVert(new Vector3(x + inset,y + height),c,Vector2.zero);
            mesh.AddVert(new Vector3(x + width - inset,y + height + rise),c,Vector2.zero);
            mesh.AddVert(new Vector3(x + width,y + rise),c,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i+2,i+3,i);
        }

        switch (motif)
        {
            case Motif.Pocket:
            {
                // Small pressed paper slips. Empty pockets let the satchel cloth show through.
                Color32 edge = activeInk ? Moss : new Color32(113,77,44,(byte)(amount > 0 ? 147 : 71));
                float stroke = activeInk ? 2.8f : 1.35f;
                if (amount > 0)
                {
                    Quad(1,-2,w,h,new Color32(88,58,27,60),.9f);
                    Quad(0,0,w,h,amount == 1 ? new Color32(255,244,211,240) : new Color32(241,237,203,238),.65f);
                    Quad(5, h*.326f, w-10, 1, new Color32(113,77,44,74), -.55f);
                }
                else Quad(0,0,w,h,new Color32(106,74,37,24),.65f);
                Quad(0,0,w,stroke,edge,.65f);
                Quad(0,0,stroke,h,edge);
                Quad(0,h-stroke,w,stroke,edge,.65f);
                Quad(w-stroke,0,stroke,h,edge);
                if (activeInk)
                {
                    Quad(4, h-6, w*.17f, 2, Moss);
                    Quad(4, h*.82f, 2, h*.18f-5, Moss);
                    Quad(w*.83f-4,4,w*.17f,2,Moss);
                    Quad(w-6,4,2,h*.18f-5,Moss);
                }
                return;
            }
            case Motif.Bookmark:
                // Folded paper tabs with clipped corners and a shadow along the lower edge.
                float cut = h * .13f;
                var paper = activeInk ? Moss : new Color32(215, 191, 144, 255);
                var shade = new Color32(82, 55, 32, 135);
                Quad(1, -3, w, h - cut, new Color32(45, 30, 20, 55));
                Quad(0, 0, w, h - cut, shade);
                Quad(0, h - cut, w, cut, shade, inset: cut);
                Quad(1, 2, w - 2, h - cut - 2, paper);
                Quad(1, h - cut, w - 2, cut - 1, paper, inset: cut - 1);
                Quad(cut, h - 3, w - 2 * cut, 1.5f, new Color32(255, 246, 200, 110));
                Quad(1, 2, w - 2, 4, new Color32(60, 42, 30, 47));
                return;
            case Motif.Bamboo:
                // A single five-jointed culm fills continuously, even between named levels.
                float section = w / 5f;
                for (int i = 0; i < 5; i++)
                {
                    float x = section * i;
                    float span = section - 2.5f;
                    float done = Mathf.Clamp01(amount / 20f - i);
                    var blank = new Color32(144, 118, 74, 66);
                    var pigment = amount >= 100 ? Red : Moss;
                    Quad(x, h*.27f, span, h*.48f, blank, .5f);
                    if (done > 0)
                    {
                        Quad(x, h*.27f, span * done, h*.48f, pigment, .5f);
                        Quad(x, h*.6f, span * done, h*.07f, new Color32(254,227,152,130), -.6f);
                        if (shine > 0)
                        {
                            float sweep = (w * Mathf.Clamp01(amount * .01f) + 28) * shine;
                            float begin = Mathf.Max(x, sweep - 28);
                            float end = Mathf.Min(x + span * done, sweep);
                            if (end > begin)
                                Quad(begin, h*.27f, end-begin, h*.48f, new Color32(255,216,119,194), .5f);
                        }
                    }
                    Quad(x, h*.16f, 2.2f, h*.7f, done > 0 ? pigment : blank);
                }
                Quad(w - 2.8f, h*.16f, 2.2f, h*.7f, amount == 100 ? Red : new Color32(144,118,74,66));
                return;
            case Motif.Rule:
                Quad(0, h*.35f, w, 1.2f, new Color32(121,91,49,71), .7f);
                return;
            case Motif.Honor:
                HonorPrint.Draw(mesh, r, (WorkshopOrder.Honor)amount, activeInk, shine);
                return;
            case Motif.Seal:
                var ink = Color32.Lerp(Red,new Color32(223,109,45,255),shine);
                Color32 rim = activeInk ? ink : new Color32(116,92,59,110);
                float side = Mathf.Min(w,h);
                float a = (w - side) * .5f, b = (h - side) * .5f;
                if (side <= 10) return;
                if (activeInk) Quad(a+4, b+4, side-8, side-8, ink, .65f);
                if (shine > 0)
                {
                    var light = new Color32(195,118,34,(byte)(shine*188));
                    float spread = 4 + 6 * (1-shine);
                    Quad(a-spread,b+side+spread,side*.28f,2,light);
                    Quad(a-spread,b+side*.72f+spread,2,side*.28f,light);
                    Quad(a+side*.72f+spread,b-spread,side*.28f,2,light);
                    Quad(a+side+spread,b-spread,2,side*.28f,light);
                }
                Quad(a+1,b,side-2,2.4f,rim,.6f);
                Quad(a,b+1,2.2f,side-2,rim);
                Quad(a+side-2,b+2,2.2f,side-3,rim);
                Quad(a+1,b+side-2,side-2,2.2f,rim,-.6f);
                if (activeInk)
                {
                    // Worn edges of the block.
                    for (int i = 0; i < 11; i++)
                    {
                        float x = a + 5 + Mathf.Repeat(i * 29 + amount * 17, side - 10);
                        Quad(x, b + (i % 2 == 0 ? 4 : side-6), 1.4f+i%3, 1.3f, new Color32(255,236,189,137));
                    }
                }
                return;
            case Motif.Dot:
                float radius = Mathf.Min(w,h)*.47f;
                for (int layer=0; layer<2; layer++)
                {
                    var c = layer == 0 ? Light : Red;
                    float size = radius * (layer == 0 ? 1 : .78f);
                    int center = mesh.currentVertCount;
                    mesh.AddVert(r.center, c, Vector2.zero);
                    for (int i=0;i<=20;i++)
                    {
                        float angle = -i * Mathf.PI * .1f;
                        mesh.AddVert(r.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size,c,Vector2.zero);
                        if (i > 0) mesh.AddTriangle(center,center+i,center+i+1);
                    }
                }
                return;
        }
    }
}
