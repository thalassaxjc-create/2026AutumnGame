using UnityEngine;
using UnityEngine.UI;

// Vertex colour washes let the scene show through the paper. No textures,
// temporary render passes, or separate materials per list entry.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class JourneyWash : MaskableGraphic
{
    internal enum Finish { Page, Focus }
    Finish kind;

    internal static JourneyWash Add(Transform parent, Finish finish)
    {
        var area = WorkshopStoryUI.Region(parent,"墨色",new Rect(0,0,1,1));
        var g = area.gameObject.AddComponent<JourneyWash>();
        g.kind = finish;
        g.raycastTarget = false;
        return g;
    }

    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        var r = rectTransform.rect;
        void Band(float x0, float x1, Color32 left, Color32 right)
        {
            int n = v.currentVertCount;
            v.AddVert(new Vector2(r.xMin+x0*r.width,r.yMin),left,Vector2.zero);
            v.AddVert(new Vector2(r.xMin+x0*r.width,r.yMax),left,Vector2.zero);
            v.AddVert(new Vector2(r.xMin+x1*r.width,r.yMax),right,Vector2.zero);
            v.AddVert(new Vector2(r.xMin+x1*r.width,r.yMin),right,Vector2.zero);
            v.AddTriangle(n,n+1,n+2); v.AddTriangle(n,n+2,n+3);
        }
        if (kind == Finish.Page)
        {
            Color32 pine = new(13,29,28,254), black = new(19,30,28,251);
            Band(0,.33f,pine,new(22,39,37,251));
            Band(.33f,.73f,new(22,39,37,251),black);
            Band(.73f,1,black,new(15,22,21,233));
        }
        else
        {
            Band(0,1,new(255,217,141,44),new(255,217,141,0));
            Band(0,.006f,DialogueInk.Gold,DialogueInk.Gold);
        }
    }
}
