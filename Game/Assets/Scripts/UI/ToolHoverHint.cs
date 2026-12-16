using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Pointer events also reach unaffordable and already equipped tools.
internal sealed class ToolHoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    internal const string Prompt = "悬停或选中工具，查看用途";
    Text label;
    string hint;
    bool hovered;

    internal void Bind(Text target, string description)
    {
        label = target;
        hint = description;
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; label.text = hint; }
    public void OnPointerExit(PointerEventData e) => Clear();
    public void OnSelect(BaseEventData e) => label.text = hint;
    public void OnDeselect(BaseEventData e) { if (!hovered) Clear(); }
    void OnDisable() => Clear();

    void Clear()
    {
        hovered = false;
        if (label != null && label.text == hint) label.text = Prompt;
    }
}
