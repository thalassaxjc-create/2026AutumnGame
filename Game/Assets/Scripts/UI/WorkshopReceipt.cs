using UnityEngine;
using UnityEngine.UI;

/// <summary>One scene-local receipt, independent of the trader window and of the order HUD.</summary>
public sealed class WorkshopReceipt : MonoBehaviour
{
    static WorkshopReceipt current;
    RectTransform ribbon;
    Text amount;
    CanvasGroup opacity;
    float start;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => current = null;

    internal static void Show(string reason, int yuan)
    {
        if (yuan <= 0) return;
        if (!current)
        {
            var root = new GameObject("入账", typeof(RectTransform));
            current = root.AddComponent<WorkshopReceipt>();
            WorkshopStoryUI.ConfigureOverlay(root, 380);
            current.opacity = root.AddComponent<CanvasGroup>();
            current.opacity.blocksRaycasts = false;
            current.opacity.interactable = false;
            current.ribbon = WorkshopStoryUI.Region(root.transform, "收据", new Rect(.5f,.5f,0,0));
            current.ribbon.sizeDelta = new Vector2(628,122);
            DialogueInk.Back(current.ribbon,"墨底",true);
            current.amount = WorkshopStoryUI.Label(current.ribbon,"金额","",new Rect(.05f,.05f,.9f,.9f),
                56,DialogueInk.Gold,TextAnchor.MiddleCenter,true);
        }
        current.amount.text = $"+{reason} {yuan} 元";
        current.start = Time.unscaledTime;
        current.gameObject.SetActive(true);
        current.Update();
    }

    void Update()
    {
        float elapsed = Time.unscaledTime - start;
        float t = Mathf.Clamp01(elapsed / .22f);
        opacity.alpha = Mathf.Clamp01((1.94f - elapsed) / .34f);
        ribbon.localScale = Vector3.one * (.85f + .15f*t + .12f*Mathf.Sin(t*Mathf.PI));
        ribbon.anchoredPosition = Vector2.up * (20 * (t-1) + 48 * (1-opacity.alpha));
        if (opacity.alpha <= 0) gameObject.SetActive(false);
    }

    void OnDestroy() { if (current == this) current = null; }
}
