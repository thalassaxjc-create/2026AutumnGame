using UnityEngine;
using UnityEngine.UI;

/// <summary>Lightweight ink slip behind a world prompt. Ends taper along the paper fibres.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class QuestRibbon : MaskableGraphic
{
    bool accent;
    static readonly Color32 Ink = new(25,44,40,244);
    static readonly Color32 Edge = new(187,152,94,165);
    static readonly Color32 Gold = new(252,202,122,255);
    internal static QuestRibbon Behind(Text text, bool lead)
    {
        var slip = new GameObject(text.name + " · 笺底", typeof(RectTransform), typeof(QuestRibbon)).GetComponent<QuestRibbon>();
        slip.transform.SetParent(text.transform.parent, false);
        slip.transform.SetSiblingIndex(text.transform.GetSiblingIndex());
        slip.raycastTarget = false;
        slip.accent = lead;
        var rt = slip.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = text.rectTransform.pivot;
        slip.enabled = false;
        var outline = text.GetComponent<Outline>();
        if (outline) outline.enabled = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        return slip;
    }
    string oldLine;
    internal void Sync(Text text)
    {
        if (enabled != text.enabled) enabled = text.enabled;
        if (!enabled) return;
        var r = text.rectTransform;
        rectTransform.anchoredPosition = r.anchoredPosition + Vector2.left * 31;
        if (oldLine == text.text) return;
        oldLine = text.text;
        float length = Mathf.Min(r.rect.width, text.preferredWidth);
        rectTransform.sizeDelta = new Vector2(Mathf.Max(125, length) + 94, r.rect.height);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        float w = rect.width, h = rect.height, x = rect.xMin, y = rect.yMin;
        var clear = new Color32(25,44,40,0);
        var baseInk = accent ? Ink : new Color32(27,43,38,236);
        void Band(float left, float right, float low, float high, Color32 a, Color32 b)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x + left,y + low,0),a,Vector2.zero);
            mesh.AddVert(new Vector3(x + left,y + high,0),a,Vector2.zero);
            mesh.AddVert(new Vector3(x + right,y + high,0),b,Vector2.zero);
            mesh.AddVert(new Vector3(x + right,y + low,0),b,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
        }
        Band(0,11,2,h-2,clear,baseInk);
        Band(11,w-57,2,h-2,baseInk,baseInk);
        float stride = (h-4)/9;
        for (int i = 0; i < 9; ++i)
            Band(w-57,w-2-(i*19%27),2+i*stride,2+(i+1)*stride,baseInk,clear);
        if (accent)
        {
            Band(12,w-32,2,3.4f,Edge,clear);
            Band(12,w-64,h-3,h-2,Edge,clear);
        }
        float mid = h*.5f, size = accent ? 6 : 4;
        int v = mesh.currentVertCount;
        mesh.AddVert(new Vector3(x+16-size,y+mid,0),Edge,Vector2.zero);
        mesh.AddVert(new Vector3(x+16,y+mid+size*1.3f,0),Gold,Vector2.zero);
        mesh.AddVert(new Vector3(x+16+size,y+mid,0),Gold,Vector2.zero);
        mesh.AddVert(new Vector3(x+16,y+mid-size*1.3f,0),Edge,Vector2.zero);
        mesh.AddTriangle(v,v+1,v+2);mesh.AddTriangle(v,v+2,v+3);
    }
}
