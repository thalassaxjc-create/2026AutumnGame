using UnityEngine;
using UnityEngine.UI;

// Same off-white paper silhouette as the adjacent shortcuts. Keep strokes in icon space.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class FoldedMapIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        float unit = Mathf.Min(r.width, r.height) * .0095f;
        Vector2 P(float x, float y) => r.center + new Vector2(x-50, y-50) * unit;
        void Stroke(Vector2 a, Vector2 b, float w)
        {
            var offset = (b-a).normalized * (.5f*w*unit);
            var n = new Vector2(-offset.y, offset.x);
            a -= offset * .53f;
            b += offset * .53f;
            int i = vh.currentVertCount;
            vh.AddVert(a+n, color, Vector2.zero);
            vh.AddVert(b+n, color, Vector2.zero);
            vh.AddVert(b-n, color, Vector2.zero);
            vh.AddVert(a-n, color, Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);
            vh.AddTriangle(i,i+2,i+3);
        }
        var a=P(9,14); var b=P(35,25); var c=P(64,14); var d=P(91,25);
        var e=P(15,75); var f=P(39,86); var g=P(65,75); var h=P(86,85);
        Stroke(a,b,6); Stroke(b,c,6); Stroke(c,d,6); Stroke(d,h,6);
        Stroke(h,g,6); Stroke(g,f,6); Stroke(f,e,6); Stroke(e,a,6);
        Stroke(f,P(38,60),4); Stroke(b,P(36,41),4);
        Stroke(g,P(65,67),4); Stroke(c,P(64,33),4);
        Stroke(P(22,37),P(26,43),4); Stroke(P(32,50),P(38,53),4);
        Stroke(P(46,52),P(51,48),4); Stroke(P(57,44),P(63,45),4);
        Stroke(P(67,51),P(77,64),5); Stroke(P(66,63),P(78,53),5);
    }
}
