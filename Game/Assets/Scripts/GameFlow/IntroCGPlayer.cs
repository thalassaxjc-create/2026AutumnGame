using System;
using System.Collections;
using GamePersistence;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Presentation before session creation. The caller owns the black cover through scene loading.</summary>
public sealed class IntroCGPlayer : MonoBehaviour
{
    public const string SettingsPath = "IntroCG/Opening";
    public bool IsPlaying { get; private set; }
    public bool WasSkipped { get; private set; }
    public bool ShowingTitle { get; private set; }
    public int LineIndex { get; private set; } = -1;
    public float SkipProgress { get; private set; }
    public RawImage Picture { get; private set; }
    public TMP_Text Caption { get; private set; }
    IntroCGSettings settings;
    CanvasGroup pictureGroup, captionGroup, titleGroup;
    GameObject skipView;
    TMP_Text readingKeys;
    bool lineHeld, turnPage;
    int captionFrame;
    UnityEngine.UI.Image ring;
    Texture2D ringTexture;
    Sprite ringSprite;
    IDisposable pause;
    float previousTimeScale;
    bool ownsPause, started;

    public static IntroCGPlayer Create(IntroCGSettings configuration)
    {
        if (configuration == null || !configuration.IsValid) throw new ArgumentException("CG 序列或素材缺失。");
        var root = new GameObject("正式开头CG", typeof(RectTransform));
        DontDestroyOnLoad(root);
        var player = root.AddComponent<IntroCGPlayer>();
        player.settings = configuration; player.Build();
        return player;
    }
    void Build()
    {
        // Overlay canvases alone do not count as a rendering camera in Game View.
        // Keep this camera with the cover until the caller has finished loading the world.
        var cameraObject = new GameObject("CG过渡相机", typeof(Camera));
        cameraObject.transform.SetParent(transform, false);
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 0;
        camera.depth = -100;
        camera.allowHDR = camera.allowMSAA = false;
        WorkshopStoryUI.ConfigureOverlay(gameObject, 1100);
        WorkshopStoryUI.Panel(transform, "纯黑背景", new Rect(0, 0, 1, 1), Color.black, true);
        var stage = WorkshopStoryUI.Region(transform, "完整画面", new Rect(0, 0, 1, 1));
        var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = (float)settings.lines[0].picture.width / settings.lines[0].picture.height;
        Picture = Art(stage, "CG原图", settings.lines[0].picture);
        pictureGroup = Picture.gameObject.AddComponent<CanvasGroup>(); pictureGroup.alpha = 0;
        // Captions use the fitted image's coordinates, including its intentionally blank right-hand area.
        Caption = Text(stage, "单句台词", "", settings.lines[0].captionArea, settings.captionFontSize);
        Caption.alignment = TextAlignmentOptions.MidlineLeft;
        captionGroup = Caption.gameObject.AddComponent<CanvasGroup>(); captionGroup.alpha = 0;
        var titleArea = WorkshopStoryUI.Region(transform, "标题留白", settings.titleArea);
        var title = Art(titleArea, "正式标题原图", settings.title);
        titleGroup = title.gameObject.AddComponent<CanvasGroup>(); titleGroup.alpha = 0;
        skipView = WorkshopStoryUI.Region(transform, "长按跳过", new Rect(.74f, .025f, .235f, .055f)).gameObject;
        readingKeys = Text(skipView.transform, "翻页提示", "点击下一句　P 暂停", new Rect(-3.02f,0,1.55f,1),24);
        readingKeys.alignment = TextAlignmentOptions.MidlineLeft;
        Text(skipView.transform, "跳过提示", "长按空格跳过", new Rect(0, 0, .86f, 1), 24);
        var ringArea = WorkshopStoryUI.Region(skipView.transform, "长按进度", new Rect(0, 0, 1, 1));
        ringArea.anchorMin = ringArea.anchorMax = new Vector2(1, .5f);
        ringArea.sizeDelta = new Vector2(32, 32); ringArea.anchoredPosition = new Vector2(-16, 0);
        CreateSkipCircle();
        RingImage(ringArea, "圆环底色", new Color(1, 1, 1, .22f));
        ring = RingImage(ringArea, "进度", new Color32(255, 244, 218, 255));
        ring.type = UnityEngine.UI.Image.Type.Filled;
        ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        ring.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
        ring.fillClockwise = true; ring.fillAmount = 0;
        var center = RingImage(ringArea, "中空", Color.black);
        center.rectTransform.anchorMin = new Vector2(.13f, .13f);
        center.rectTransform.anchorMax = new Vector2(.87f, .87f);
    }
    static RawImage Art(Transform parent, string name, Texture2D texture)
    {
        var image = WorkshopStoryUI.Region(parent, name, new Rect(0, 0, 1, 1)).gameObject.AddComponent<RawImage>();
        image.texture = texture; image.raycastTarget = false;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = (float)texture.width / texture.height;
        return image;
    }
    static TMP_Text Text(Transform parent, string name, string value, Rect area, int size)
    {
        var text = WorkshopStoryUI.Region(parent, name, area).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = GameUIFontSettings.Current.regularTMP;
        text.fontSize = size; text.color = new Color32(255, 244, 218, 255);
        text.text = value; text.richText = false; text.textWrappingMode = TextWrappingModes.Normal;
        text.alignment = TextAlignmentOptions.MidlineRight; text.raycastTarget = false;
        return text;
    }
    UnityEngine.UI.Image RingImage(Transform parent, string name, Color tint)
    {
        var image = WorkshopStoryUI.Region(parent, name, new Rect(0, 0, 1, 1)).gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = ringSprite; image.color = tint; image.raycastTarget = false; return image;
    }
    void CreateSkipCircle()
    {
        // One small UI utility texture per player, shared by three Images and released in OnDestroy.
        const int size = 64;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(size / 2f - .5f - distance)));
            }
        ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            name = "IntroCG.SkipCircle", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
        };
        ringTexture.SetPixels32(pixels); ringTexture.Apply(false, true);
        ringSprite = Sprite.Create(ringTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        ringSprite.name = "IntroCG.SkipCircle"; ringSprite.hideFlags = HideFlags.DontSave;
    }
    public IEnumerator Play()
    {
        if (started) yield break;
        started = IsPlaying = true;
        previousTimeScale = Time.timeScale; ownsPause = true; Time.timeScale = 0;
        pause = SaveSafety.Pause("开头 CG 播放中。"); GameFlowModalState.Acquire(this);
        try
        {
            Texture2D current = null;
            for (int i = 0; i < settings.lines.Length && !WasSkipped; i++)
            {
                var line = settings.lines[i];
                if (current != line.picture)
                {
                    yield return Fade(pictureGroup, 0, settings.pictureFadeSeconds);
                    if (WasSkipped) break;
                    current = line.picture; Picture.texture = current;
                    Picture.GetComponent<AspectRatioFitter>().aspectRatio = (float)current.width / current.height;
                    Picture.transform.parent.GetComponent<AspectRatioFitter>().aspectRatio = (float)current.width / current.height;
                    yield return Fade(pictureGroup, 1, settings.pictureFadeSeconds);
                }
                if (WasSkipped) break;
                turnPage = lineHeld = false;
                captionFrame = Time.frameCount;
                readingKeys.gameObject.SetActive(i < 2);
                readingKeys.text = "点击下一句　P 暂停";
                LineIndex = i; Caption.text = line.caption;
                Caption.rectTransform.anchorMin = line.captionArea.min; Caption.rectTransform.anchorMax = line.captionArea.max;
                yield return Fade(captionGroup, 1, settings.captionFadeSeconds);
                float elapsed = 0;
                while (!WasSkipped && !turnPage && (lineHeld || elapsed < line.holdSeconds))
                {
                    if (!lineHeld) elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
                captionFrame = 0;
                readingKeys.gameObject.SetActive(false);
                yield return Fade(captionGroup, 0, settings.captionFadeSeconds);
            }
            yield return Fade(pictureGroup, 0, settings.pictureFadeSeconds);
            // Skipping the story must still show the title, even while Space remains held.
            ShowingTitle = true;
            SkipProgress = 0;
            skipView.SetActive(false);
            yield return Fade(titleGroup, 1, settings.titleFadeInSeconds);
            yield return Wait(settings.titleHoldSeconds);
            yield return Fade(titleGroup, 0, settings.titleFadeOutSeconds);
        }
        finally
        {
            IsPlaying = ShowingTitle = false;
            pictureGroup.alpha = captionGroup.alpha = titleGroup.alpha = 0;
            skipView.SetActive(false); ReleasePause();
        }
    }
    IEnumerator Fade(CanvasGroup group, float target, float seconds)
    {
        float start = group.alpha;
        if (Mathf.Approximately(start, target)) yield break;
        for (float elapsed = 0; elapsed < seconds && (!WasSkipped || ShowingTitle); elapsed += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, elapsed / Mathf.Max(.001f, seconds)); yield return null;
        }
        group.alpha = WasSkipped && !ShowingTitle ? 0 : target;
    }
    IEnumerator Wait(float seconds)
    {
        for (float elapsed = 0; elapsed < seconds && (!WasSkipped || ShowingTitle); elapsed += Time.unscaledDeltaTime) yield return null;
    }
    void Update()
    {
        if (!IsPlaying || WasSkipped || ShowingTitle) return;
        var keys = Keyboard.current;
        bool held = keys != null && keys.spaceKey.isPressed;
        if (captionFrame != 0 && captionFrame != Time.frameCount && !held)
        {
            if (keys?.pKey.wasPressedThisFrame == true)
            {
                lineHeld = !lineHeld;
                readingKeys.gameObject.SetActive(true);
                readingKeys.text = lineHeld ? "点击下一句　P 继续" : "点击下一句　P 暂停";
            }
            if (Mouse.current?.leftButton.wasPressedThisFrame == true)
                turnPage = true;
        }
        SkipProgress = held ? Mathf.Clamp01(SkipProgress + Time.unscaledDeltaTime / Mathf.Max(.01f, settings.skipHoldSeconds)) : 0;
        ring.fillAmount = SkipProgress;
        if (SkipProgress >= 1) { WasSkipped = true; pictureGroup.alpha = captionGroup.alpha = titleGroup.alpha = 0; }
    }
    void ReleasePause()
    {
        pause?.Dispose(); pause = null; GameFlowModalState.Release(this, false);
        if (ownsPause) { Time.timeScale = previousTimeScale; ownsPause = false; }
    }
    void OnDisable() => ReleasePause();
    void OnDestroy()
    {
        ReleasePause();
        if (ringSprite != null) Destroy(ringSprite);
        if (ringTexture != null) Destroy(ringTexture);
    }
}
