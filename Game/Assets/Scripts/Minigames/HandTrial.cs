using UnityEngine;
using UnityEngine.InputSystem.Controls;

/// <summary>Unscored contact on the bench before Space. A tap lingers briefly on screen,
/// a sustained press lets the player see the ribbon or brush head run out.</summary>
internal struct HandTrial
{
    float began;
    internal bool Visible { get; private set; }
    internal bool Pull { get; private set; }
    internal float Pressure => Mathf.Clamp01((Time.unscaledTime-began-.17f)/.65f);
    internal bool Read(KeyControl key)
    {
        bool tap = key != null && key.wasPressedThisFrame;
        if (tap)
        {
            began = Time.unscaledTime;
            Visible = true;
            Pull = false;
        }
        if (Visible && Time.unscaledTime-began > .17f)
        {
            Visible = key != null && key.isPressed;
            if (Visible) Pull = true;
        }
        return tap;
    }

    internal static string Tip(bool guide) => guide ? "H   关闭示范" : "H   开启示范";
}
