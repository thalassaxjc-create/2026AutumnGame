using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 场景内共用的交互提示，不跨场景持久化。
/// </summary>
[DisallowMultipleComponent]
public class InteractionPromptUI : MonoBehaviour
{
    static InteractionPromptUI instance;
    static Font sharedChineseFont;
    static bool ownsFallbackFont;
    Transform worldTarget;
    bool trackingWorldTarget;
    Camera promptCamera;
    readonly Vector3[] promptCorners = new Vector3[4];
    Transform measuredTarget;
    Renderer targetRenderer;

    Text localPrompt;
    Text CurrentLabel => localPrompt != null && localPrompt.isActiveAndEnabled ? localPrompt : label;

    public static bool IsVisible => instance != null && instance.CurrentLabel != null && instance.CurrentLabel.enabled;
    public static string CurrentMessage => IsVisible ? instance.CurrentLabel.text : string.Empty;

    // A world-space marker can own the current interaction without drawing a second HUD caption.
    internal static void TrackLocalPrompt(Text source, bool active)
    {
        if (instance == null) return;
        if (!active)
        {
            if (instance.localPrompt == source) instance.localPrompt = null;
            return;
        }
        if (instance.trackingWorldTarget || (instance.label != null && instance.label.enabled))
            Hide();
        instance.localPrompt = source;
    }

    // Read-only layout query used solely by workshop marker presentation. Does not change prompt text or placement.
    public static bool TryGetWorldPromptBounds(Transform target, out Rect bounds)
    {
        bounds = default;
        if (!IsVisible || !instance.trackingWorldTarget || instance.worldTarget == null || target == null) return false;
        var source = instance.worldTarget;
        if (source != target && !source.IsChildOf(target) && !target.IsChildOf(source)) return false;
        var canvas = instance.label.canvas;
        bounds = WorkshopMarkerGraphic.ScreenBounds(instance.label.rectTransform,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, instance.promptCorners);
        return true;
    }

    [SerializeField] Text label;
    [SerializeField] CanvasGroup canvasGroup;

    void Awake()
    {
        instance = this;
        EnsureLabel();
        EnsureChineseFont(label);
        HideImmediate();
    }

    void OnEnable()
    {
        instance = this;
    }

    void OnDisable()
    {
        if (instance == this)
            instance = null;
    }

    public static void Show(string message)
    {
        if (instance == null || GameFlowModalState.IsInteractionBlocked)
            return;
        instance.localPrompt = null;
        instance.worldTarget=null;instance.trackingWorldTarget=false;
        instance.EnsureLabel();
        if (instance.label == null)
            return;

        EnsureChineseFont(instance.label);
        instance.label.text = message;
        SetVisible(true);
    }

    // Use the existing scene label and lifetime; only its presentation follows the source.
    public static void ShowAt(string message, Transform source)
    {
        Show(message);
        if(instance==null||source==null||GameFlowModalState.IsInteractionBlocked)return;
        instance.worldTarget=source;instance.trackingWorldTarget=true;
        if(instance.measuredTarget!=source){instance.measuredTarget=source;instance.targetRenderer=source.GetComponentInChildren<Renderer>();}
        instance.label.fontSize=22;
        instance.label.resizeTextForBestFit=true;instance.label.resizeTextMinSize=16;instance.label.resizeTextMaxSize=22;
        instance.label.alignment=TextAnchor.LowerCenter;
        instance.LateUpdate();
    }

    void LateUpdate()
    {
        if(!trackingWorldTarget)return;
        if(worldTarget==null){Hide();return;}
        if(promptCamera==null)promptCamera=Camera.main;
        if(promptCamera==null||label==null)return;
        var canvas=label.canvas;float scale=Mathf.Max(.001f,canvas.scaleFactor);
        var rect=label.rectTransform;
        rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.pivot=new Vector2(.5f,0);
        rect.sizeDelta=new Vector2(Mathf.Min(560,Screen.width*.8f/scale),110);
        Vector3 above=worldTarget.position+Vector3.up*2.2f;
        if(targetRenderer!=null)above.y=Mathf.Max(above.y,targetRenderer.bounds.max.y+.4f);
        Vector3 screen=promptCamera.WorldToScreenPoint(above);
        bool visible=screen.z>0&&!GameFlowModalState.IsInteractionBlocked;
        SetVisible(visible);
        float half=rect.rect.width*scale*.5f;
        screen.x=Mathf.Clamp(screen.x,half+12,Mathf.Max(half+12,Screen.width-half-12));
        screen.y=Mathf.Clamp(screen.y,Screen.height*.20f,Mathf.Max(Screen.height*.20f,Screen.height-rect.rect.height*scale-12));
        var parent=(RectTransform)rect.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out var local);
        rect.anchoredPosition=local-parent.rect.center;
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.localPrompt = null;
        instance.worldTarget = null;
        instance.trackingWorldTarget = false;
        SetVisible(false);
    }

    public static void HideImmediate() => Hide();

    static void SetVisible(bool visible)
    {
        if (instance == null)
            return;

        instance.EnsureLabel();
        if (instance.canvasGroup != null)
        {
            instance.canvasGroup.alpha = visible ? 1f : 0f;
            instance.canvasGroup.blocksRaycasts = false;
            instance.canvasGroup.interactable = false;
        }

        if (instance.label != null)
            instance.label.enabled = visible;
    }

    void EnsureLabel()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();
        if (label == null)
            label = GetComponentInChildren<Text>(true);
    }

    public static void EnsureChineseFont(Text text)
    {
        if (text == null)
            return;

        // 所有提示、NPC 名字和背包文字共用一个字体。这个 API 每次都会创建原生资源，
        // 不能放在每帧 Show/Hide 的路径上反复创建。
        if (sharedChineseFont == null)
        {
            var settings = GameUIFontSettings.Current;
            sharedChineseFont = settings != null ? settings.regular : null;
            ownsFallbackFont = sharedChineseFont == null;
            if (ownsFallbackFont)
                sharedChineseFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "Arial Unicode MS", "Arial" }, 28);
            if (sharedChineseFont == null)
                return;

            if (ownsFallbackFont)
                sharedChineseFont.hideFlags = HideFlags.HideAndDontSave;

#if UNITY_EDITOR
            // 场景生成工具也会调用此方法；在静态引用丢失前释放编辑器中的原生字体。
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= ReleaseChineseFont;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += ReleaseChineseFont;
            UnityEditor.EditorApplication.quitting -= ReleaseChineseFont;
            UnityEditor.EditorApplication.quitting += ReleaseChineseFont;
#else
            Application.quitting -= ReleaseChineseFont;
            Application.quitting += ReleaseChineseFont;
#endif
        }

        Font font = GameUIFontSettings.ForStyle(text.fontStyle) ?? sharedChineseFont;
        if (text.font != font)
            text.font = font;
    }

    static void ReleaseChineseFont()
    {
        if (sharedChineseFont == null)
            return;

        if (ownsFallbackFont)
        {
#if UNITY_EDITOR
            DestroyImmediate(sharedChineseFont);
#else
            Destroy(sharedChineseFont);
#endif
        }
        sharedChineseFont = null;
        ownsFallbackFont = false;
    }
}
