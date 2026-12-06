using UnityEngine;

/// <summary>One shared palette for the project's print-style surface shader. No generated textures.</summary>
[CreateAssetMenu(menuName = "宣纸帘/版画渲染设置")]
public sealed class PrintStyleSettings : ScriptableObject
{
    public const string ResourceName = "Rendering/PrintStyleSettings";
    public const string ShaderName = "Game/Print Style Lit";

    [Header("整体风格（0 为原有 PBR 光照）")]
    [Range(0, 1)] public float strength = 1f;
    [Range(0, 2)] public float saturation = 1.25f;
    [Range(2, 12)] public int colorSteps = 5;
    [Range(0, 1)] public float colorQuantization = 0.6f;

    [Header("分段光照")]
    [Range(0.05f, 0.9f)] public float lightThreshold = 0.42f;
    [Range(0.005f, 0.3f)] public float lightSoftness = 0.045f;
    [Range(0, 1)] public float ambientFloor = 0.3f;
    [Range(0, 1)] public float additionalLightStrength = 0.7f;
    public Color lightTint = new Color(1f, 0.96f, 0.8f);
    public Color shadowTint = new Color(0.34f, 0.39f, 0.83f);
    public Color accentTint = new Color(0.87f, 0.40f, 0.69f);

    [Header("暗部套色与表面颗粒")]
    [Range(0, 1)] public float shadowColorMix = 0.45f;
    [Range(0, 1)] public float accentAmount = 0.3f;
    [Range(0, 0.3f)] public float grainAmount = 0.065f;
    [Range(1, 100)] public float grainScale = 35f;
    [Range(0, 1)] public float normalDetail = 0.35f;

    [Header("阴影边缘红紫柔和过渡")]
    [Tooltip("0 关闭色带；只影响主光投影边缘与分段明暗交界。")]
    [Range(0, 1)] public float shadowEdgeStrength = 0.85f;
    [Tooltip("过渡色带的近似屏幕宽度，建议 3～6；不改变阴影本身大小。")]
    [Range(0, 8)] public float shadowEdgeWidth = 3.8f;
    [Tooltip("越高越柔和，颜色逐渐融入阴影；不会模糊模型贴图。")]
    [Range(0, 1)] public float shadowEdgeSoftness = 0.85f;
    public Color shadowEdgeColor = new Color(0.95f, 0.04f, 0.52f, 1f);

    [Header("物体轮廓描边（邻近颜色／棕色）")]
    [Range(0, 1)] public float outlineStrength = 0.85f;
    [Tooltip("按渲染分辨率计算的线宽。建议 1～2。")]
    [Range(0, 4)] public float outlineWidth = 1.25f;
    [Tooltip("1 使用轮廓附近的背景色，0 使用固定棕色；天空背景自动使用棕色。")]
    [Range(0, 1)] public float outlineNearbyColor = 0.85f;
    [Tooltip("压暗采样到的颜色，使描边可见。数值越低越深。")]
    [Range(0.05f, 0.8f)] public float outlineBrightness = 0.35f;
    public Color outlineBrown = new Color(0.24f, 0.12f, 0.065f, 1f);

    static readonly int Controls = Shader.PropertyToID("_PrintControls");
    static readonly int Lighting = Shader.PropertyToID("_PrintLighting");
    static readonly int Surface = Shader.PropertyToID("_PrintSurface");
    static readonly int Light = Shader.PropertyToID("_PrintLightTint");
    static readonly int Shadow = Shader.PropertyToID("_PrintShadowTint");
    static readonly int Accent = Shader.PropertyToID("_PrintAccentTint");
    static readonly int Detail = Shader.PropertyToID("_PrintNormalDetail");
    static readonly int ShadowEdge = Shader.PropertyToID("_PrintShadowEdge");
    static readonly int ShadowEdgeTint = Shader.PropertyToID("_PrintShadowEdgeTint");
    static readonly int Outline = Shader.PropertyToID("_PrintOutline");
    static readonly int OutlineBrown = Shader.PropertyToID("_PrintOutlineBrown");

    public void ApplyGlobals()
    {
        Shader.SetGlobalVector(Controls, new Vector4(Mathf.Clamp01(strength), Mathf.Clamp(saturation, 0, 2),
            Mathf.Clamp(colorSteps, 2, 12), Mathf.Clamp01(colorQuantization)));
        Shader.SetGlobalVector(Lighting, new Vector4(Mathf.Clamp(lightThreshold, 0.05f, 0.9f),
            Mathf.Clamp(lightSoftness, 0.005f, 0.3f), Mathf.Clamp01(ambientFloor), Mathf.Clamp01(additionalLightStrength)));
        Shader.SetGlobalVector(Surface, new Vector4(Mathf.Clamp01(shadowColorMix), Mathf.Clamp01(accentAmount),
            Mathf.Clamp(grainAmount, 0, 0.3f), Mathf.Clamp(grainScale, 1, 100)));
        // Explicit conversion: these shader globals are raw vectors, the Inspector colors are sRGB.
        Shader.SetGlobalVector(Light, lightTint.linear);
        Shader.SetGlobalVector(Shadow, shadowTint.linear);
        Shader.SetGlobalVector(Accent, accentTint.linear);
        Shader.SetGlobalFloat(Detail, Mathf.Clamp01(normalDetail));
        Shader.SetGlobalVector(ShadowEdge, new Vector4(Mathf.Clamp01(shadowEdgeStrength),
            Mathf.Clamp(shadowEdgeWidth, 0, 8), Mathf.Clamp01(shadowEdgeSoftness), 0));
        Shader.SetGlobalVector(ShadowEdgeTint, shadowEdgeColor.linear);
        Shader.SetGlobalVector(Outline, new Vector4(Mathf.Clamp01(outlineStrength), Mathf.Clamp(outlineWidth, 0, 4),
            Mathf.Clamp01(outlineNearbyColor), Mathf.Clamp(outlineBrightness, 0.05f, 0.8f)));
        Shader.SetGlobalVector(OutlineBrown, outlineBrown.linear);
    }

    public static void ClearGlobals()
    {
        Shader.SetGlobalVector(Controls, Vector4.zero);
        Shader.SetGlobalVector(ShadowEdge, Vector4.zero);
        Shader.SetGlobalVector(Outline, Vector4.zero);
    }
}
