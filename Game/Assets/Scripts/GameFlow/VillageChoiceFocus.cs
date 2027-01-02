using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The underline follows the pointer. Only a button's own click may commit a choice.
internal sealed class VillageChoiceFocus : MonoBehaviour
{
    Button[] choices;
    RectTransform line;
    Button current;
    int changed;

    internal void Bind(RectTransform parent, Button[] list)
    {
        choices = list;
        line = WorkshopStoryUI.Panel(parent, "落笔", new Rect(), DialogueInk.Gold).rectTransform;
        ResetChoice();
    }

    internal void ResetChoice()
    {
        current = null;
        line.gameObject.SetActive(false);
        changed = Time.frameCount;
    }

    void OnDisable()
    {
        if (line) ResetChoice();
    }

    void LateUpdate()
    {
        if (choices == null || changed == Time.frameCount || Mouse.current == null) return;
        var point = Mouse.current.position.ReadValue();
        foreach (var button in choices)
        {
            if (!button || !button.isActiveAndEnabled || !button.IsInteractable()) continue;
            var rect = (RectTransform)button.transform;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rect, point)) continue;
            if (button == current) return;
            current = button;
            float margin = (rect.anchorMax.x - rect.anchorMin.x) * .1f;
            line.anchorMin = rect.anchorMin + new Vector2(margin, .003f);
            line.anchorMax = new Vector2(rect.anchorMax.x - margin, line.anchorMin.y);
            line.sizeDelta = new Vector2(0, 3);
            line.anchoredPosition = Vector2.zero;
            line.gameObject.SetActive(true);
            line.SetAsLastSibling();
            return;
        }
        if (current) ResetChoice();
    }
}
