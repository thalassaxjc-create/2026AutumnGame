using UnityEngine;
using UnityEngine.UI;

/// <summary>Fits only the market dialogue's background edge to the live footer; content geometry is untouched.</summary>
[DefaultExecutionOrder(400)]
public sealed class SideDialogueBackgroundFit : MonoBehaviour
{
    RectTransform background, footer;
    readonly Vector3[] corners = new Vector3[4];
    void Awake() => background = (RectTransform)transform;
    void LateUpdate()
    {
        if (footer == null)
        {
            var view = FindFirstObjectByType<WorkshopFooterView>(FindObjectsInactive.Include);
            if (view == null) return;
            foreach (var image in view.GetComponentsInChildren<RawImage>(true))
                if (image.name == "常驻右下底边栏") { footer = image.rectTransform; break; }
        }
        if (footer == null) return;
        var footerCanvas = footer.GetComponentInParent<Canvas>().rootCanvas;
        Camera footerCamera = footerCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : footerCanvas.worldCamera;
        Rect screen = WorkshopMarkerGraphic.ScreenBounds(footer, footerCamera, corners);
        var canvas = background.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var parent = (RectTransform)background.parent;
        // Half a physical pixel under the foreground brush edge prevents a subpixel seam.
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(screen.center.x, screen.yMax - .5f), camera, out var local))
            background.offsetMin = new Vector2(0, local.y - parent.rect.yMin);
    }
}
