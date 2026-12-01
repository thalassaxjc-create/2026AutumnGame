using UnityEngine;
using UnityEngine.UI;

/// <summary>Workshop-only presentation adapter. Existing Text continues to own marker availability and captions.</summary>
[DefaultExecutionOrder(300)]
public sealed class WorkshopMarkerGraphic : MonoBehaviour
{
    Text source, nameplate;
    Transform target;
    RawImage icon;
    bool followNameplate;
    readonly Vector3[] corners = new Vector3[4];
    public void SetTarget(Transform value) => target = value;

    public static void Attach(Text source, Transform target, bool yellow)
    {
        if (source.gameObject.scene.path != SceneTransitionState.WorkshopScenePath) return;
        var graphic = source.gameObject.AddComponent<WorkshopMarkerGraphic>();
        graphic.source = source; graphic.target = target;
        graphic.followNameplate = yellow;
        graphic.nameplate = target.Find("Nameplate/Name")?.GetComponent<Text>();
        var image = new GameObject(yellow ? "工坊黄色叹号" : "工坊红色叹号", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(source.transform.parent, false);
        image.texture = Resources.Load<Texture2D>("WorkshopPromptArt/" + (yellow ? "黄色叹号" : "红色叹号"));
        image.color = Color.white; image.raycastTarget = false;
        // Display the complete nontransparent bounds; the original PNG and all edge pixels stay intact on disk.
        image.uvRect = new Rect(1065f / 2480, 1 - 1659f / 3508, 338f / 2480, 729f / 3508);
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        float height = yellow ? 72 : 54;
        rect.sizeDelta = new Vector2(height * 338 / 729, height);
        graphic.icon = image;
    }

    void LateUpdate()
    {
        if (icon == null || source == null) return;
        bool show = source.enabled && source.text == "!";
        icon.enabled = show;
        // Clear the old glyph's vertices, including its Outline; keep the image outside that renderer's hierarchy.
        var color = source.color; color.a = show ? 0 : 1; source.color = color;
        source.canvasRenderer.SetAlpha(1);
        if (!show) return;
        var rect = icon.rectTransform;
        rect.position = source.rectTransform.TransformPoint(source.rectTransform.rect.center);
        if (followNameplate && nameplate == null && target != null)
            nameplate = target.Find("Nameplate/Name")?.GetComponent<Text>();
        var canvas = source.canvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera ?? Camera.main;
        Rect imageBounds = ScreenBounds(rect, camera, corners);
        float maximumTop = float.PositiveInfinity;
        bool hasPrompt = InteractionPromptUI.TryGetWorldPromptBounds(target, out Rect prompt);
        if (hasPrompt) maximumTop = prompt.yMin - 8 * source.canvas.rootCanvas.scaleFactor;
        if (nameplate != null && nameplate.enabled && nameplate.gameObject.activeInHierarchy)
            maximumTop = Mathf.Min(maximumTop, ScreenBounds(nameplate.rectTransform, Camera.main, corners).yMin - 8 * source.canvas.rootCanvas.scaleFactor);
        if (imageBounds.yMax <= maximumTop && !hasPrompt) return;
        // Shift only the image, never the text, canvas, target, collider or interaction marker root.
        Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, rect.position);
        if (hasPrompt) center.x = prompt.center.x;
        center.y -= Mathf.Max(0, imageBounds.yMax - maximumTop);
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)rect.parent, center, camera, out Vector3 position))
            rect.position = position;
    }

    void OnDisable()
    {
        if (icon != null) icon.enabled = false;
        if (source != null) { var color = source.color; color.a = 1; source.color = color; }
    }
    void OnDestroy() { if (icon != null) Destroy(icon.gameObject); }

    internal static Rect ScreenBounds(RectTransform rect, Camera camera, Vector3[] corners)
    {
        rect.GetWorldCorners(corners);
        Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity), max = new(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < 4; i++)
        {
            var point = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            min = Vector2.Min(min, point); max = Vector2.Max(max, point);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
