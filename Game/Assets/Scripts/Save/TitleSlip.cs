using UnityEngine;
using UnityEngine.UI;

namespace GamePersistence
{
    // Use the title's original UV region. For a different caption, extend the blank
    // wood grain between the inked edges without stretching the brush strokes.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TitleSlip : RawImage
    {
        bool keepInk;
        internal void Show(RawImage source, bool original)
        {
            keepInk = original;
            texture = source.texture;
            uvRect = source.uvRect;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            if (keepInk) { base.OnPopulateMesh(mesh); return; }
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            var uv = uvRect;
            void Strip(float x0, float y0, float x1, float y1, float u0, float u1)
            {
                void Point(float x, float y, float u) => mesh.AddVert(
                    new Vector2(rect.x + rect.width*x, rect.y + rect.height*y), color,
                    new Vector2(uv.x + uv.width*u, uv.y + uv.height*y));
                int index = mesh.currentVertCount;
                Point(x0,y0,u0); Point(x0,y1,u0); Point(x1,y1,u1); Point(x1,y0,u1);
                mesh.AddTriangle(index,index+1,index+2);
                mesh.AddTriangle(index,index+2,index+3);
            }
            Strip(0,0,1,.16f,0,1);
            Strip(0,.84f,1,1,0,1);
            Strip(0,.16f,.20f,.84f,0,.20f);
            Strip(.20f,.16f,.776f,.84f,.20f,.224f);
            Strip(.776f,.16f,1,.84f,.776f,1);
        }
    }
}
