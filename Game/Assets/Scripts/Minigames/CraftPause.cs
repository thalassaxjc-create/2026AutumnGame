using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Freeze the workpiece, not Time.timeScale. A held strand or wet brush must be
/// picked up again before time moves. Esc can never spend the rest of the order.
internal sealed class CraftPause
{
    internal enum Decision { Wait, Resume, Finish }
    readonly Controls controls = new();
    internal sealed class Controls
    {
        const float CountIn = 1.20f;
        const float ConfirmSeconds = 1f;
        bool armed;
        float elapsed;
        internal float Progress => elapsed / ConfirmSeconds;
        internal bool Counting { get; private set; }
        internal float Remaining { get; private set; }
        internal int Required { get; private set; }

        internal void Reset(int hands)
        {
            Required = hands;
            Counting = armed = false;
            Remaining = elapsed = 0f;
        }

        internal Decision Step(bool resume, bool back, bool beginFinish, bool finishHeld,
            int hands, float dt)
        {
            // A stalled frame or focus transition must never count as a long press.
            dt = Mathf.Clamp(dt, 0f, .10f);
            if (Counting)
            {
                if (back)
                {
                    Reset(Required);
                    return Decision.Wait;
                }
                Remaining = Mathf.Max(0f, Remaining - dt);
                return Remaining <= 0f && (hands & Required) == Required ? Decision.Resume : Decision.Wait;
            }
            if (resume || back)
            {
                Counting = true;
                Remaining = CountIn;
                armed = false;
                elapsed = 0f;
                return Decision.Wait;
            }
            armed = finishHeld && (armed || beginFinish);
            elapsed = armed ? elapsed + dt : 0f;
            return elapsed >= ConfirmSeconds ? Decision.Finish : Decision.Wait;
        }
    }

    readonly GameObject panel;
    readonly Text title, help, warning, cue;
    readonly RectTransform progress;
    readonly bool weave;
    AudioSource frozenMusic;
    double began, leadIn;
    int startSample;
    bool guiding, ordered, cursorBeforePause;

    internal bool Active => panel && panel.activeSelf;

    internal CraftPause(RectTransform parent, bool weave)
    {
        this.weave = weave;
        Color ink = weave ? new Color32(255, 244, 218, 255) : new Color32(57, 39, 28, 255);
        Color accent = weave ? new Color32(246, 199, 120, 255) : new Color32(133, 57, 35, 255);
        var frame = Rect(parent, "歇手", 0, 650, 286);
        panel = frame.gameObject;
        frame.gameObject.AddComponent<WeavingSurfaceGraphic>().Configure(
            weave ? new Color32(30,20,14,250) : new Color32(228,208,173,253),
            weave ? new Color32(54,37,26,251) : new Color32(251,239,216,253),
            new Color32(184,135,77,255), 16f);
        title = Line(frame, "暂歇", 83, 40, accent);
        help = Line(frame, "续作", 20, 27, ink);
        warning = Line(frame, "余料", -38, 21, ink);
        cue = Line(frame, "收尾", -84, 24, accent);
        progress = Rect(frame, "确认", -114, 396, 4);
        progress.pivot = new Vector2(0f,.5f);
        progress.anchoredPosition = new Vector2(-198, -114);
        var image = progress.gameObject.AddComponent<Image>();
        image.color = accent;
        image.raycastTarget = false;
        panel.SetActive(false);
    }

    static RectTransform Rect(RectTransform parent, string name, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0, y);
        return rect;
    }

    static Text Line(RectTransform parent, string name, float y, int size, Color color)
    {
        Text label = Rect(parent, name, y, 620, size * 1.55f).gameObject.AddComponent<Text>();
        InteractionPromptUI.EnsureChineseFont(label);
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    internal void Begin(AudioSource music, double scheduledStart, bool guideWaiting,
        int held, bool order, int remaining)
    {
        controls.Reset(held);
        if (Active)
        {
            ShowOptions(remaining);
            return;
        }
        cursorBeforePause = Cursor.visible;
        Cursor.visible = true;
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        guiding = guideWaiting;
        ordered = order;
        began = AudioSettings.dspTime;
        frozenMusic = guiding ? null : music;
        leadIn = scheduledStart - began;
        if (frozenMusic)
        {
            // Pausing an as-yet scheduled AudioSource is platform dependent.
            if (leadIn > 0)
            {
                startSample = frozenMusic.timeSamples;
                frozenMusic.Stop();
            }
            else frozenMusic.Pause();
        }
        ShowOptions(remaining);
    }

    void ShowOptions(int remaining)
    {
        SetLayout(false);
        title.text = weave ? "搁  梭" : "搁  笔";
        help.text = weave ? "点击继续编帘" : "点击继续刷漆";
        warning.text = !ordered ? "离开后结束本次练习" : weave ?
            $"提前收帘，剩下 {remaining} 道算作脱线" :
            $"提前收笔，剩下 {remaining} 笔算作漏漆";
        cue.text = !ordered ? "按住这里一秒，退出练习" : weave ?
            "按住这里一秒，提前收帘" : "按住这里一秒，提前收笔";
        progress.localScale = Vector3.zero;
    }

    // Slide the countdown off the workpiece so the player can already
    // see which hand to place while the craft clock is still stopped.
    void SetLayout(bool counting)
    {
        var rect = (RectTransform)panel.transform;
        rect.sizeDelta = counting ? new Vector2(460f, 144f) : new Vector2(650f, 286f);
        rect.anchoredPosition = counting ? new Vector2(0f, -425f) : Vector2.zero;
        title.rectTransform.anchoredPosition = Vector2.up * (counting ? 31f : 83f);
        help.rectTransform.anchoredPosition = Vector2.up * (counting ? -25f : 20f);
        warning.enabled = cue.enabled = !counting;
    }

    internal Decision Poll(Keyboard keyboard, int remaining, ref double origin)
    {
        bool counting = controls.Counting;
        var mouse = Mouse.current;
        bool pressed = mouse?.leftButton.wasPressedThisFrame == true;
        bool Over(Text line) => mouse != null &&
            RectTransformUtility.RectangleContainsScreenPoint(line.rectTransform, mouse.position.ReadValue());
        bool finish = !counting && Over(cue);
        var state = controls.Step(pressed && Over(help), counting && keyboard?.escapeKey.wasPressedThisFrame == true,
            finish && pressed, finish && mouse.leftButton.isPressed,
            CraftKeyStream.Held(keyboard), Time.unscaledDeltaTime);
        if (state == Decision.Wait)
        {
            if (controls.Counting)
            {
                if (!counting) SetLayout(true);
                title.text = controls.Remaining > .8f ? "三" : controls.Remaining > .4f ? "二" :
                    controls.Remaining > 0f ? "一" : "等你接手";
                help.text = controls.Required switch
                {
                    CraftKeyStream.Both => "按住 F + J 接着刷",
                    CraftKeyStream.F => "按住 F 接续",
                    CraftKeyStream.J => "按住 J 接续",
                    _ => weave ? "准备落梭" : "准备落笔"
                };
            }
            else if (counting) ShowOptions(remaining);
            progress.localScale = new Vector3(controls.Progress, 1f, 1f);
            return state;
        }
        if (state == Decision.Resume && !guiding)
        {
            double now = AudioSettings.dspTime;
            origin += now - began;
            if (frozenMusic)
            {
                if (leadIn > 0)
                {
                    frozenMusic.timeSamples = startSample;
                    frozenMusic.PlayScheduled(now + leadIn);
                }
                else frozenMusic.UnPause();
            }
        }
        Clear();
        return state;
    }

    internal void Clear()
    {
        frozenMusic = null;
        if (Active) Cursor.visible = cursorBeforePause;
        if (panel) panel.SetActive(false);
    }
}
