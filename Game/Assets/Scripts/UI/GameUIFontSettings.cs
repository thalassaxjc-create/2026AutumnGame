using TMPro;
using UnityEngine;

/// <summary>References the existing font assets, shared by scene and runtime-created UI.</summary>
public sealed class GameUIFontSettings : ScriptableObject
{
    public Font regular;
    public Font bold;
    public TMP_FontAsset regularTMP;
    public TMP_FontAsset boldTMP;
    static GameUIFontSettings cached;

    public static GameUIFontSettings Current
    {
        get
        {
            if (cached == null)
                cached = Resources.Load<GameUIFontSettings>("GameUIFontSettings");
            return cached;
        }
    }

    public static Font ForStyle(FontStyle style) =>
        style == FontStyle.Bold || style == FontStyle.BoldAndItalic ? Current?.bold : Current?.regular;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => cached = null;
}
