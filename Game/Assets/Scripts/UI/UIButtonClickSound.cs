using UnityEngine;
using UnityEngine.UI;

/// <summary>复用 Button.onClick 的鼠标、触摸和键盘提交判定。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonClickSound : MonoBehaviour
{
    Button button;
    Button.ButtonClickedEvent boundEvent;

    internal void Bind(Button target)
    {
        if (boundEvent != null) boundEvent.RemoveListener(UIClickAudio.PlayClick);
        button = target;
        boundEvent = target.onClick;
        boundEvent.RemoveListener(UIClickAudio.PlayClick);
        boundEvent.AddListener(UIClickAudio.PlayClick);
    }

    void OnEnable()
    {
        if (button != null) Bind(button);
    }

    void OnDestroy()
    {
        if (boundEvent != null) boundEvent.RemoveListener(UIClickAudio.PlayClick);
    }
}
