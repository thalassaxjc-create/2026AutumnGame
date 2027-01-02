using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Keep the painted silhouettes uncluttered. Only the object under the pointer speaks.
internal sealed class HudSlipHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
{
    RectTransform slip;
    CanvasGroup tint;
    Vector2 rest;
    float start;
    WorkshopDayOverlay clock;
    bool onTop;

    internal static void Attach(Component icon, string title, WorkshopDayOverlay overlay, int top = 0)
    {
        var hint = icon.gameObject.AddComponent<HudSlipHint>();
        hint.clock = overlay;
        hint.onTop = top != 0;
        var rt = WorkshopStoryUI.Region(icon.transform,"悬签",new Rect());
        hint.slip = rt;
        rt.pivot = hint.onTop ? new Vector2(0,.5f) : new Vector2(.5f,0);
        rt.anchorMin = rt.anchorMax = hint.onTop ? new Vector2(1,.5f) : new Vector2(.5f,1);
        rt.sizeDelta = new Vector2(208,49);
        hint.rest = hint.onTop ? new Vector2(top == 1 ? 116 : 16,0) : new Vector2(0,11);
        rt.anchoredPosition = hint.rest;
        hint.tint=rt.gameObject.AddComponent<CanvasGroup>();
        hint.tint.blocksRaycasts = false;
        hint.tint.interactable = false;
        WorkshopStoryUI.Panel(rt,"墨",new Rect(0,0,1,1),new Color32(29,48,41,245));
        WorkshopStoryUI.Panel(rt,"金线", new Rect(.06f,.036f,.88f,.037f),new Color32(211,174,104,210));
        WorkshopStoryUI.Label(rt,"字",title,new Rect(.065f,.11f,.87f,.83f),23,DialogueInk.Ivory);
        rt.gameObject.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!gameObject.activeInHierarchy || FeatureTutorialOverlay.ConsumesInput ||
            GameFlowModalState.IsInteractionBlocked || (onTop && clock.ClockExpanded)) return;
        start = Time.unscaledTime;
        slip.gameObject.SetActive(true);
        Animate();
    }

    void Update()
    {
        if (!slip || !slip.gameObject.activeSelf) return;
        if ((onTop && clock.ClockExpanded) || FeatureTutorialOverlay.ConsumesInput ||
            GameFlowModalState.IsInteractionBlocked) Hide();
        else Animate();
    }

    void Animate()
    {
        float t = HandbookInk.ReduceMotion ? 1 : Mathf.SmoothStep(0,1,(Time.unscaledTime-start)/.135f);
        if (tint.alpha == 1 && t >= 1) return;
        tint.alpha = t;
        slip.anchoredPosition = rest + (onTop ? Vector2.left : Vector2.down) * (6*(1-t));
    }

    void Hide() { if (slip) slip.gameObject.SetActive(false); }
    public void OnPointerExit(PointerEventData e) => Hide();
    public void OnPointerDown(PointerEventData e) => Hide();
    void OnDisable() => Hide();
}
