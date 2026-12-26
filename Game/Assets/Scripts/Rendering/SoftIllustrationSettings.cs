using UnityEngine;

[CreateAssetMenu(menuName = "宣纸帘/柔和插画渲染设置")]
public sealed class SoftIllustrationSettings : ScriptableObject
{
    public const string ResourceName = "Rendering/SoftIllustrationSettings";
    public const string ShaderName = "Game/Soft Illustration Lit";

    [Header("哑光底色与纹理")]
    [Range(0, 1.5f)] public float saturation = 0.8f;
    [Range(0, 0.5f)] public float paperLift = 0.1f;
    [Range(0, 1)] public float textureDetail = 0.9f;
    [Range(0, 1)] public float normalDetail = 0.15f;
    public Color paperColor = new Color(0.92f, 0.9f, 0.79f);
    [Range(0, 1)] public float tealShift = 0.32f;

    [Header("简化明暗与环境光")]
    [Range(0.1f, 0.9f)] public float lightThreshold = 0.46f;
    [Range(0.01f, 0.3f)] public float lightSoftness = 0.075f;
    [Range(0.1f, 1)] public float shadowBrightness = 0.73f;
    [Range(0, 1)] public float ambientFloor = 0.36f;
    [Range(0, 1)] public float additionalLightStrength = 0.4f;
    public Color lightTint = new Color(1f, 0.99f, 0.92f);
    public Color shadowTint = new Color(0.77f, 0.83f, 0.77f);

    [Header("细灰棕轮廓")]
    [Range(0, 1)] public float outlineStrength = 0.48f;
    [Range(0, 4)] public float outlineWidth = 0.85f;
    [Range(0, 1)] public float outlineNearbyColor = 0.3f;
    [Range(0.05f, 0.8f)] public float outlineBrightness = 0.65f;
    public Color outlineColor = new Color(0.33f, 0.32f, 0.24f);

    static readonly int Palette = Shader.PropertyToID("_SoftPalette");
    static readonly int Lighting = Shader.PropertyToID("_SoftLighting");
    static readonly int Paper = Shader.PropertyToID("_SoftPaper");
    static readonly int Light = Shader.PropertyToID("_SoftLightTint");
    static readonly int Shadow = Shader.PropertyToID("_SoftShadowTint");
    static readonly int Detail = Shader.PropertyToID("_SoftDetail");
    static readonly int Outline = Shader.PropertyToID("_PrintOutline");
    static readonly int OutlineColor = Shader.PropertyToID("_PrintOutlineBrown");
    static readonly int PrintControls = Shader.PropertyToID("_PrintControls");
    static readonly int PrintEdge = Shader.PropertyToID("_PrintShadowEdge");

    public void ApplyGlobals()
    {
        Shader.SetGlobalFloat(PrintStyleSettings.SoftLook, 1);
        Shader.SetGlobalVector(Palette, new Vector4(saturation, paperLift, textureDetail, tealShift));
        Shader.SetGlobalVector(Lighting, new Vector4(lightThreshold, Mathf.Max(0.01f, lightSoftness), shadowBrightness, ambientFloor));
        // The palette operates in display-like space, before converting back to linear lighting.
        Shader.SetGlobalVector(Paper, paperColor);
        Shader.SetGlobalVector(Light, lightTint);
        Shader.SetGlobalVector(Shadow, shadowTint);
        Shader.SetGlobalVector(Detail, new Vector4(normalDetail, additionalLightStrength, 0, 0));
        // Reuse the existing URP depth outline pass, without editing its asset or the print preset.
        Shader.SetGlobalVector(PrintControls, new Vector4(1, 1, 5, 0));
        Shader.SetGlobalVector(PrintEdge, Vector4.zero);
        Shader.SetGlobalVector(Outline, new Vector4(outlineStrength, outlineWidth, outlineNearbyColor, outlineBrightness));
        Shader.SetGlobalVector(OutlineColor, outlineColor.linear);
    }
}
