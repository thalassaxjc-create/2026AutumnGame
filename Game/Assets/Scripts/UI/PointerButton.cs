using UnityEngine.EventSystems;
using UnityEngine.UI;

// Leave Submit to the game. Focus retained by the EventSystem must not pick a reply.
internal sealed class PointerButton : Button
{
    public override void OnSubmit(BaseEventData eventData) { }
}
