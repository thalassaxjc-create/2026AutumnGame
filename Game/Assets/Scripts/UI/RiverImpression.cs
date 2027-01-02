using UnityEngine;
using UnityEngine.UI;
using static BambooBenchArt;

/// <summary>A two-ink riverbank printed into the unruled foot of the account book.</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class RiverImpression : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = GetPixelAdjustedRect();
        if (r.width < 1 || r.height < 1) return;
        var stone = new Color32(49,82,68,82);
        var mist = new Color32(93,115,98,8);
        var moss = new Color32(68,95,81,38);
        Vector2 P(float x, float y) => At(r,x,y);
        float pen = Mathf.Max(1f, .007f*r.height);
        // Successive washes leave a pale opening below the button.
        for (int band=0;band<3;band++)
        {
            var upper = new Color32(77,103,82,(byte)(21+13*band));
            float Skyline(float t) =>
                .11f + Mathf.Pow(Mathf.Abs(t*2-1),2) *
                (.55f-.17f*band + .081f*Mathf.Sin(t*32+band*4) + .045f*Mathf.Sin(t*60+band*5)) +
                .024f * Noise(band*257 + Mathf.RoundToInt(t*146));
            for (int i=0;i<146;i++)
            {
                float a=i/146f, b=(i+1)/146f;
                Facet(mesh,P(a,.045f),P(b,.045f),P(b,Skyline(b)),P(a,Skyline(a)),mist,upper);
            }
        }
        for (int j=0;j<48;j++)
        {
            float u=.02f+.87f*Noise(104+j), v=.02f+.08f*Noise(j+31);
            Stroke(mesh,P(u,v),P(u+.014f+.09f*Noise(851+j),v),pen*.75f,moss);
        }
        void House(float x, float y, float size)
        {
            Vector2 origin=P(x,y);
            float h=r.height*size;
            Vector2 H(float u,float v) => origin + new Vector2(u,v)*h;
            Facet(mesh,H(0,0),H(1.28f,0),H(1.28f,.64f),H(0,.64f),new Color32(242,238,218,241));
            Facet(mesh,H(0,.64f),H(1.28f,.64f),H(1.06f,.97f),H(.23f,.97f),stone);
            Stroke(mesh,H(-.12f,.69f),H(1.39f,.69f),pen*1.9f,stone);
            Stroke(mesh,H(.05f,.60f),H(.05f,1.06f),pen*1.7f,stone);
            Stroke(mesh,H(1.23f,.60f),H(1.23f,1.06f),pen*1.7f,stone);
            Stroke(mesh,H(.42f,.21f),H(.42f,.48f),h*.14f,stone);
            Stroke(mesh,H(.96f,.02f),H(.96f,.45f),h*.22f,stone);
            Stroke(mesh,H(-.17f,0),H(1.44f,0),pen*1.3f,stone);
        }
        House(.862f,.104f,.15f);
        House(.925f,.105f,.19f);
        House(.035f,.104f,.123f);
        Stroke(mesh,P(.07f,.091f),P(.203f,.091f),pen*1.8f,stone);
        Stroke(mesh,P(.14f,.1f),P(.143f,.37f),pen,stone);
        Facet(mesh,P(.142f,.128f),P(.179f,.14f),P(.155f,.258f),P(.144f,.344f),stone);
    }
}
