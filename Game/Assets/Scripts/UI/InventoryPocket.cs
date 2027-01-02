using UnityEngine;
using UnityEngine.EventSystems;

// The paper slip itself is the hit surface; illustrations and seals never block it.
internal sealed class InventoryPocket : MonoBehaviour, IPointerMoveHandler, IPointerClickHandler
{
    InventoryPaperView bag;
    int section, slot;
    internal void Bind(InventoryPaperView owner, int side, int cell)
    {
        bag = owner;
        section = side;
        slot = cell;
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        // A stationary pointer should not replace the newly acquired item's details on open.
        if (eventData.delta.sqrMagnitude > 0) bag.Focus(section, slot);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) bag.Focus(section, slot);
    }
}
