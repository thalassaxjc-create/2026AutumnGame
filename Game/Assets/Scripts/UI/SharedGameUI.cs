using UnityEngine;
using UnityEngine.UI;

internal static class SharedGameUI
{
    internal static readonly Color32 Ink = new(54, 42, 31, 255);
    internal static readonly Color32 Paper = new(245, 231, 199, 255);
    internal static readonly Color32 Green = new(77, 115, 97, 255);

    internal static bool PressedOutside(RectTransform panel)
    {
        var mouse = UnityEngine.InputSystem.Mouse.current;
        return panel != null && mouse?.leftButton.wasPressedThisFrame == true &&
            !RectTransformUtility.RectangleContainsScreenPoint(panel, mouse.position.ReadValue());
    }

    internal static void ConfigureOverlay(GameObject root, int sortingOrder)
    {
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
    }

    internal static RectTransform Region(Transform parent, string name, Rect anchors)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchors.min;
        rect.anchorMax = anchors.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    internal static Image Panel(Transform parent, string name, Rect anchors, Color color, bool block = false)
    {
        var image = Region(parent, name, anchors).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = block;
        return image;
    }

}

internal static class HudArtwork
{
    public static RawImage Art(Transform parent, string name, Rect anchors)
    {
        var region = SharedGameUI.Region(parent, name + "显示区域", anchors);
        var image = SharedGameUI.Region(region, name, new Rect(0, 0, 1, 1)).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        SetArt(image, name);
        return image;
    }

    internal static void SetArt(RawImage image, string name)
    {
        var texture = name == "读取图标" ? Resources.Load<Texture2D>("SaveUI/读取图标") : Resources.Load<Texture2D>("Hud2/" + name);
        image.texture = texture;
        if (texture == null)
            return;

        Rect crop = name switch
        {
            "七坨图标" => new Rect(817, 1428, 850, 870),
            "主菜单图标" or "保存图标" => new Rect(813, 1093, 1888, 692),
            "读取图标" => new Rect(805, 1086, 1913, 711),
            "小皮图标" => new Rect(650, 1574, 1113, 667),
            "常驻右下底边栏" => new Rect(41, 557, 1186, 150),
            "手册图标" => new Rect(820, 1320, 676, 732),
            "时间控制图标" => new Rect(1475, 1092, 685, 648),
            "背包图标" => new Rect(801, 1448, 848, 773),
            "设置图标" => new Rect(1403, 1125, 726, 734),
            _ => new Rect(0, 0, texture.width, texture.height)
        };
        image.uvRect = name switch
        {
            "七坨头像" => new Rect(.20715513f, .13873916f, .58256522f, .68830560f),
            "主角头像" => new Rect(.20699891f, .13870665f, .58256522f, .68837863f),
            "大爷头像" or "小皮头像" => new Rect(.20699891f, .13870665f, .58272145f, .68837863f),
            "头像背景" => new Rect(.20703125f, .13867188f, .58268229f, .68847656f),
            "深色框" => new Rect(.16586922f, .01993620f, .66905901f, .96331738f),
            "舅舅头像" => new Rect(.20703125f, .13873916f, .58265625f, .68830560f),
            _ => new Rect(crop.x / texture.width, crop.y / texture.height,
                crop.width / texture.width, crop.height / texture.height)
        };
        var fitter = image.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = image.uvRect.width * texture.width / (image.uvRect.height * texture.height);
    }

}
