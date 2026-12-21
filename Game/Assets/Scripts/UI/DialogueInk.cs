using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared ink wash, folded gold edges and bamboo leaves. Uses the canvas white atlas pixel.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class DialogueInk : MaskableGraphic
{
    internal static readonly Color32 Gold = new(255, 213, 137, 255);
    internal static readonly Color32 Ivory = new(255, 244, 218, 255);
    internal static readonly Color32 Mist = new(185, 204, 185, 255);
    enum Kind { Panel, Choice, Action, Reward }
    Kind kind;

    internal static DialogueInk Back(Transform parent, string title, bool reward = false)
    {
        var ink = WorkshopStoryUI.Region(parent, title, new Rect(0,0,1,1)).gameObject.AddComponent<DialogueInk>();
        ink.kind = reward ? Kind.Reward : Kind.Panel;
        ink.raycastTarget = false;
        ink.transform.SetAsFirstSibling();
        return ink;
    }

    internal static void Style(Button button, bool primary = false)
    {
        var image = button.GetComponent<Image>();
        image.color = Color.clear;
        image.canvasRenderer.cullTransparentMesh = false;
        var ink = Back(button.transform, "描金");
        ink.kind = primary ? Kind.Action : Kind.Choice;
        ink.raycastTarget = true;
        button.targetGraphic = ink;
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = Color.white;
        colors.highlightedColor = new Color(1f, .94f, .76f);
        colors.pressedColor = new Color(.86f,.76f,.53f);
        colors.disabledColor = new Color(.64f,.70f,.68f,.58f);
        colors.colorMultiplier = 1.14f;
        button.colors = colors;
    }

    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        Rect r = rectTransform.rect;
        float w = r.width, h = r.height;
        if (w < 4 || h < 4) return;
        bool small = kind == Kind.Choice || kind == Kind.Action;
        float cut = Mathf.Min(w * .044f, h * (small ? .44f : .24f));
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 lower, Color32 upper)
        {
            int i = v.currentVertCount;
            v.AddVert(r.min + a, lower, Vector2.zero);
            v.AddVert(r.min + b, lower, Vector2.zero);
            v.AddVert(r.min + c, upper, Vector2.zero);
            v.AddVert(r.min + d, upper, Vector2.zero);
            v.AddTriangle(i,i+1,i+2);
            v.AddTriangle(i+2,i+3,i);
        }
        void Band(float inset, float drop, Color32 lower, Color32 upper)
        {
            float lo = inset - drop, hi = h - inset - drop;
            Quad(new(cut,lo),new(w-cut,lo),new(w-cut,hi),new(cut,hi),lower,upper);
            Quad(new(inset,.21f*h-drop),new(cut,lo),new(cut,hi),new(inset,.79f*h-drop),lower,upper);
            Quad(new(w-cut,lo),new(w-inset,.21f*h-drop),new(w-inset,.79f*h-drop),new(w-cut,hi),lower,upper);
        }
        void Stroke(float x, float y, float length, float width, Color32 shade)
            => Quad(new(x,y),new(x+length,y),new(x+length,y+width),new(x,y+width),shade,shade);

        var line = new Color32(224,184,111,190);
        var shade = new Color32(9,14,13,90);
        Band(0, small ? 2 : 8, shade, shade);
        if (small)
        {
            bool accent = kind == Kind.Action;
            var edge = accent ? line : new Color32(174,162,118,105);
            Band(0,0,edge,edge);
            Band(1.5f,0, accent ? new Color32(119,47,29,255) : new Color32(29,51,47,255),
                accent ? new Color32(166,73,45,255) : new Color32(51,76,67,255));
            return;
        }

        Band(0,0,new Color32(12,24,24,249),new Color32(34,56,50,251));
        Stroke(cut,h-2,w-2*cut,2,line);
        Stroke(cut,5,w-2*cut,1,new Color32(211,180,113,113));
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? cut : w-cut;
            float y = h-1;
            Quad(new(x-9,y),new(x,y-6),new(x+9,y),new(x,y+6),line,Gold);
        }
        if (kind == Kind.Reward) return;
        // Staggered slivers of paper grain and a spray of leaves at the far edge.
        for (int i = 0; i < 78; i++)
        {
            float x = cut + (w-2*cut-50) * Mathf.Repeat(i*.618034f,1);
            Stroke(x, 8 + (h-16) * Mathf.Repeat(i*.4179f,1), 12+i%5*9, 1, new Color32(243,225,168,10));
        }
        float scale = Mathf.Min(w*.12f, h*.76f);
        for (int i = 0; i < 14; i++)
        {
            float t = i / 14f;
            Vector2 a = new Vector2(w-cut*.5f-scale*.73f*t, h*.24f+scale*.64f*t);
            Vector2 b = a + new Vector2(i%2 == 0 ? -.39f : .17f, .14f + (i%3)*.052f)*scale;
            Vector2 mid = Vector2.Lerp(a,b,.43f);
            Vector2 normal = new Vector2(a.y-b.y,b.x-a.x).normalized * (scale*.048f);
            var leaf = new Color32(137,181,129,(byte)(20+i%3*6));
            Quad(a,mid+normal,b,mid-normal*.65f,leaf,leaf);
        }
    }
}
