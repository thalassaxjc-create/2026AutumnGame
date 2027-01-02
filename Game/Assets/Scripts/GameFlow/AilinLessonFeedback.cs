using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Short remarks from Ailin that drift across the lesson screen.</summary>
public sealed class AilinDanmaku : MonoBehaviour
{
    public static AilinDanmaku Current { get; private set; }
    RectTransform area;
    string[] lines;
    float next;
    int index;

    public static void Play(Transform parent, params string[] lines)
    {
        if (parent == null || lines == null || lines.Length == 0 || Current != null)
            return;
        var go = new GameObject("艾琳弹幕", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var view = go.AddComponent<AilinDanmaku>();
        view.area = rect;
        view.lines = lines;
        view.next = .35f;
        Current = view;
    }

    public static void Stop()
    {
        if (Current == null)
            return;
        var go = Current.gameObject;
        Current = null;
        Destroy(go);
    }

    void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    void Update()
    {
        next -= Time.deltaTime;
        if (next > 0f || lines == null || lines.Length == 0)
            return;
        next = 1.7f;
        Spawn(lines[index % lines.Length]);
        index++;
    }

    void Spawn(string line)
    {
        var text = WorkshopStoryUI.Label(area, "弹幕", line, new Rect(1.02f, .62f, .42f, .08f),
            30, new Color32(255, 244, 214, 255), TextAnchor.MiddleLeft);
        var mark = text.gameObject.AddComponent<AilinDanmakuMark>();
        mark.Begin(area, .58f + (index % 3) * .1f);
    }
}

/// <summary>Moves one remark from the right edge to the left.</summary>
public sealed class AilinDanmakuMark : MonoBehaviour
{
    RectTransform rect;
    RectTransform area;
    float y;
    float traveled;

    public void Begin(RectTransform parent, float normalizedY)
    {
        rect = (RectTransform)transform;
        area = parent;
        y = normalizedY;
        rect.anchorMin = rect.anchorMax = new Vector2(1.05f, y);
        rect.pivot = new Vector2(0f, .5f);
        rect.sizeDelta = new Vector2(520f, 46f);
        rect.anchoredPosition = Vector2.zero;
    }

    void Update()
    {
        if (rect == null || area == null)
            return;
        traveled += 280f * Time.deltaTime;
        rect.anchoredPosition = new Vector2(-traveled, 0f);
        if (traveled > area.rect.width + 620f)
            Destroy(gameObject);
    }
}

/// <summary>One line of feedback for Ailin. There is nothing to choose.</summary>
public sealed class AilinLessonTalk : MonoBehaviour
{
    public static AilinLessonTalk Current { get; private set; }
    public static bool IsOpen => Current != null;
    Action closed;
    CursorLockMode priorLock;
    bool priorVisible;

    internal static void CancelForSessionSwitch()
    {
        if (Current == null) return;
        Current.closed = null;
        GameFlowModalState.Release(Current, false);
        var root = Current.gameObject;
        Current.ReleaseCursor();
        Destroy(root);
    }

    void OnDestroy()
    {
        GameFlowModalState.Release(this, false);
        ReleaseCursor();
        closed = null;
    }

    public static void Show(string line, Action onClosed)
    {
        if (Current != null)
            return;
        AilinDanmaku.Stop();
        var root = new GameObject("艾琳的点评");
        var talk = root.AddComponent<AilinLessonTalk>();
        talk.closed = onClosed;
        talk.priorLock = Cursor.lockState;
        talk.priorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Current = talk;
        GameFlowModalState.Acquire(talk);
        WorkshopStoryUI.EnsureEventSystem(root.transform);
        WorkshopStoryUI.ConfigureOverlay(root, 320);
        var advance = WorkshopStoryUI.Button(root.transform, "点击继续", "", new Rect(0,0,1,1),
            new Color32(10,17,15,50), 1, talk.Close);
        advance.transition = Selectable.Transition.None;
        var plate = WorkshopStoryUI.Region(root.transform, "点评", new Rect(.095f,.042f,.81f,.26f));
        DialogueInk.Back(plate, "对话背景");
        WorkshopStoryUI.Label(plate, "说话人", "我", new Rect(.06f,.71f,.8f,.18f), 34, DialogueInk.Gold, TextAnchor.MiddleLeft, true);
        WorkshopStoryUI.Label(plate, "点评正文", line, new Rect(.06f,.22f,.88f,.44f), 30, DialogueInk.Ivory, TextAnchor.MiddleLeft);
        WorkshopStoryUI.Label(plate, "点评继续", "点击继续", new Rect(.06f,.06f,.88f,.13f), 21, DialogueInk.Mist, TextAnchor.MiddleRight);
    }

    void ReleaseCursor()
    {
        if (Current != this) return;
        Current = null;
        Cursor.lockState = priorLock;
        Cursor.visible = priorVisible;
    }

    void Close()
    {
        if (Current != this) return;
        ReleaseCursor();
        GameFlowModalState.Release(this);
        Action done = closed;
        closed = null;
        done?.Invoke();
        Destroy(gameObject);
    }
}
