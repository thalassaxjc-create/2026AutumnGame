using UnityEngine;
using UnityEngine.UI;

namespace GamePersistence
{
    // The title artwork has a Start and an Exit slip, but no Cancel slip.
    // Hand-letter the two missing characters in the same space on the blank slip.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TitleCancelInk : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            Vector2 Point(float x, float y) => new(r.center.x + (x - 100) * r.width * .0027f,
                                                   r.center.y - (y - 51) * r.height * .0067f);
            void Stroke(float x, float y, float u, float v, float endWidth = 5, float bend = 0)
            {
                Vector2 a = Point(x,y), b = Point(u,v);
                Vector2 tangent = (b-a).normalized;
                Vector2 nib = new(-tangent.y, tangent.x);
                float unit = r.height * .0067f;
                // Soft wet edge around a darker tapered core.
                for (int layer = 0; layer < 3; ++layer)
                {
                    Color32 ink = new(15,13,14,(byte)(layer == 0 ? 62 : layer == 1 ? 154 : 238));
                    for (int i = 0; i <= 9; ++i)
                    {
                        float t = i / 9f;
                        float radius = Mathf.Lerp(5.5f, endWidth, t) * (1.38f - layer*.31f);
                        if (i == 0 || i == 9) radius *= .52f;
                        Vector2 center = Vector2.Lerp(a,b,t) + nib * (4 * t * (1-t) * bend * unit);
                        Vector2 half = nib * (radius * unit) + tangent * (unit * 1.1f);
                        int k = mesh.currentVertCount;
                        mesh.AddVert(center + half, ink, Vector2.zero);
                        mesh.AddVert(center - half, ink, Vector2.zero);
                        if (i == 0) continue;
                        mesh.AddTriangle(k-2,k,k-1);
                        mesh.AddTriangle(k,k+1,k-1);
                    }
                }
            }

            // 取
            Stroke(8,21,55,17,4,1);
            Stroke(17,22,19,72,4);
            Stroke(41,20,42,91,3.8f,-1);
            Stroke(20,38,40,35,3);
            Stroke(21,54,41,51,3);
            Stroke(6,75,51,64,3,-1);
            Stroke(55,34,86,28,6);
            Stroke(86,29,51,86,2,-6);
            Stroke(56,46,96,81,7,3);
            // 消
            Stroke(112,21,125,29,4);
            Stroke(107,43,120,48,4);
            Stroke(111,77,129,58,2,-2);
            Stroke(137,21,146,32,4);
            Stroke(161,10,160,40,4,1);
            Stroke(187,17,174,31,3,-1);
            Stroke(139,40,137,88,3,1);
            Stroke(138,42,182,38,6,1);
            Stroke(182,38,183,88,6,-1);
            Stroke(183,87,169,81,1);
            Stroke(141,57,170,54,3,1);
            Stroke(140,72,171,69,3,.8f);
        }
    }
}
