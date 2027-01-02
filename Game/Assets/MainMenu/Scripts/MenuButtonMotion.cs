using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
internal sealed class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    Button button;
    Vector3 rest;
    float amount;
    bool hover, pressed, keyboard;

    internal static void Attach(Button item)
    {
        if (item && !item.TryGetComponent<MenuButtonMotion>(out _))
            item.gameObject.AddComponent<MenuButtonMotion>();
    }

    void Awake()
    {
        button = GetComponent<Button>();
        var rect = (RectTransform)transform;
        Vector3 center = rect.TransformPoint(rect.rect.center);
        rect.pivot = new Vector2(.5f, .5f);
        rect.position = center;
        rest = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData e) => hover = true;
    public void OnPointerExit(PointerEventData e) { hover = pressed = keyboard = false; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) pressed = true; }
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSelect(BaseEventData e) => keyboard = e is not PointerEventData;
    public void OnDeselect(BaseEventData e) => keyboard = false;

    void Update()
    {
        float goal = !button.IsInteractable() ? 0 : pressed ? -.48f : hover || keyboard ? 1 : 0;
        if (amount == goal) return;
        amount = HandbookInk.ReduceMotion ? goal : Mathf.MoveTowards(amount, goal, Time.unscaledDeltaTime * (pressed ? 18 : 7));
        float ease = Mathf.Sign(amount) * Mathf.SmoothStep(0, 1, Mathf.Abs(amount));
        transform.localScale = rest * (1 + (HandbookInk.ReduceMotion ? .015f : .065f) * ease);
    }

    void OnDisable()
    {
        hover = pressed = keyboard = false;
        amount = 0;
        transform.localScale = rest;
    }
}
