using UnityEngine;
using UnityEngine.UI;

// All ornaments draw through the canvas' shared white texture, including the red seals.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class HandbookInk : MaskableGraphic
{
    internal enum Motif { Bamboo, Seal, Dot, Rule, Bookmark }
    Motif motif;
    int amount;
    bool activeInk;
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
                    }
                    Quad(x, h*.16f, 2.2f, h*.7f, done > 0 ? pigment : blank);
                }
                Quad(w - 2.8f, h*.16f, 2.2f, h*.7f, amount == 100 ? Red : new Color32(144,118,74,66));
                return;
            case Motif.Rule:
                Quad(0, h*.35f, w, 1.2f, new Color32(121,91,49,71), .7f);
                return;
            case Motif.Seal:
                Color32 rim = activeInk ? Red : new Color32(116,92,59,110);
                float side = Mathf.Min(w,h);
                float a = (w - side) * .5f, b = (h - side) * .5f;
                if (activeInk) Quad(a+4, b+4, side-8, side-8, Red, .65f);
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
