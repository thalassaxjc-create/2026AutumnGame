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

    [Header("光影层次（全部为 0 恢复原双色光照）")]
    [Tooltip("在版画色块中保留面朝光源的连续变化，建议 0.35～0.6。")]
    [Range(0, 1)] public float formShading = 0.45f;
    [InspectorName("明暗层次颜色 / Form Color"), ColorUsage(false)]
    [Tooltip("为明暗层次的暗侧叠色。白色保持原效果；对应强度为 0 时不生效。")]
    public Color formShadingColor = Color.white;
    [Tooltip("真实投影比普通背光面更深；不会在未遮挡处生成阴影。")]
    [Range(0, 0.8f)] public float castShadowDepth = 0.35f;
    [InspectorName("投影颜色 / Cast Shadow Color"), ColorUsage(false)]
    [Tooltip("只在主光实际投影处叠色。白色保持原效果。")]
    public Color castShadowColor = Color.white;
    [Tooltip("区分朝天面和屋檐底面的环境补光；保留已有 AO。")]
    [Range(0, 1)] public float hemisphereDetail = 0.4f;
    [InspectorName("环境补光颜色 / Hemisphere Color"), ColorUsage(false)]
    [Tooltip("调整侧面与底面环境补光的色调。白色保持原效果。")]
    public Color hemisphereColor = Color.white;
    [Tooltip("屋檐和窗框挡住环境光产生的局部暗部，不依赖墙面是否朝向太阳。需要渲染器启用 SSAO。")]
    [Range(0, 1)] public float contactShadowStrength = 0.9f;
    [InspectorName("接触阴影颜色 / Contact Color"), ColorUsage(false)]
    [Tooltip("只在环境遮蔽或 AO 贴图遮挡的区域叠色。白色保持原效果。")]
    public Color contactShadowColor = Color.white;

    [Header("环境补光与反射（强度均为 0 时关闭）")]
    [InspectorName("环境补光强度 / Environment Fill"), Range(0, 2)]
    [Tooltip("接入天空环境光、光照探针或烘焙间接光的颜色；暗部较明显，AO 遮蔽仍然保留。")]
    public float environmentDiffuseStrength = 0.3f;
    [InspectorName("环境补光颜色 / Fill Tint"), ColorUsage(false)]
    public Color environmentDiffuseTint = Color.white;
    [InspectorName("环境反射强度 / Environment Reflection"), Range(0, 2)]
    [Tooltip("使用现有反射探针或天空盒；反射程度同时受材质的金属度和平滑度影响。不会自动捕捉周围物体。")]
    public float environmentReflectionStrength = 0.5f;
    [InspectorName("环境反射颜色 / Reflection Tint"), ColorUsage(false)]
    public Color environmentReflectionTint = Color.white;
    [InspectorName("反射柔和度下限 / Reflection Softness"), Range(0, 1)]
    [Tooltip("限制反射的最小粗糙度。越高越柔和；0 完全遵循材质的平滑度。")]
    public float environmentRoughnessFloor = 0.55f;

    [Header("近地环境光范围与草地反色")]
    [InspectorName("限制到近地范围 / Limit Height")]
    [Tooltip("关闭时环境补光和反射覆盖所有高度。开启后两者随离地高度减弱。地面反色始终只影响近地表面。")]
    public bool limitEnvironmentHeight;
    [InspectorName("参考地面高度 Y / Ground Height")]
    [Tooltip("世界坐标中的地面 Y。手动指定，不自动采样地形；坡地或高台需按实际地面调整。")]
    public float environmentGroundHeight = 0f;
    [InspectorName("补光影响高度 / Fill Height"), Range(0.1f, 10)]
    public float environmentFillHeight = 2f;
    [InspectorName("反射影响高度 / Reflection Height"), Range(0.1f, 10)]
    public float environmentReflectionHeight = 1.2f;
    [InspectorName("地面反光颜色 / Ground Tint"), ColorUsage(false)]
    [Tooltip("美术指定的地面反色，例如草地绿色、泥地暖棕；不是实时读取附近地表贴图。朝上的表面不染色。")]
    public Color environmentGroundTint = new Color(0.62f, 0.8f, 0.4f);
    [InspectorName("近地染色强度 / Ground Tint Strength"), Range(0, 1)]
    [Tooltip("调到 0 可单独关闭地面反色。染色距离由补光和反射影响高度控制。")]
    public float environmentGroundTintStrength = 0.65f;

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

    internal static readonly int SoftLook = Shader.PropertyToID("_GameSoftIllustration");
    static readonly int Controls = Shader.PropertyToID("_PrintControls");
    static readonly int Lighting = Shader.PropertyToID("_PrintLighting");
    static readonly int Surface = Shader.PropertyToID("_PrintSurface");
    static readonly int Light = Shader.PropertyToID("_PrintLightTint");
    static readonly int Shadow = Shader.PropertyToID("_PrintShadowTint");
    static readonly int Accent = Shader.PropertyToID("_PrintAccentTint");
    static readonly int Detail = Shader.PropertyToID("_PrintNormalDetail");
    static readonly int Depth = Shader.PropertyToID("_PrintDepth");
    static readonly int FormColor = Shader.PropertyToID("_PrintFormColor");
    static readonly int CastColor = Shader.PropertyToID("_PrintCastColor");
    static readonly int HemisphereColor = Shader.PropertyToID("_PrintHemisphereColor");
    static readonly int ContactColor = Shader.PropertyToID("_PrintContactColor");
    static readonly int Environment = Shader.PropertyToID("_PrintEnvironment");
    static readonly int EnvironmentDiffuseTint = Shader.PropertyToID("_PrintEnvironmentDiffuseTint");
    static readonly int EnvironmentReflectionTint = Shader.PropertyToID("_PrintEnvironmentReflectionTint");
    static readonly int EnvironmentHeight = Shader.PropertyToID("_PrintEnvironmentHeight");
    static readonly int GroundTint = Shader.PropertyToID("_PrintGroundTint");
    static readonly int ShadowEdge = Shader.PropertyToID("_PrintShadowEdge");
    static readonly int ShadowEdgeTint = Shader.PropertyToID("_PrintShadowEdgeTint");
    static readonly int Outline = Shader.PropertyToID("_PrintOutline");
    static readonly int OutlineBrown = Shader.PropertyToID("_PrintOutlineBrown");

    public void ApplyGlobals()
    {
        Shader.SetGlobalFloat(SoftLook, 0);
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
        Shader.SetGlobalVector(Depth, new Vector4(Mathf.Clamp01(formShading),
            Mathf.Clamp(castShadowDepth, 0, 0.8f), Mathf.Clamp01(hemisphereDetail), Mathf.Clamp01(contactShadowStrength)));
        Shader.SetGlobalVector(FormColor, formShadingColor.linear);
        Shader.SetGlobalVector(CastColor, castShadowColor.linear);
        Shader.SetGlobalVector(HemisphereColor, hemisphereColor.linear);
        Shader.SetGlobalVector(ContactColor, contactShadowColor.linear);
        Shader.SetGlobalVector(Environment, new Vector4(Mathf.Clamp(environmentDiffuseStrength, 0, 2),
            Mathf.Clamp(environmentReflectionStrength, 0, 2), Mathf.Clamp01(environmentRoughnessFloor), 0));
        Shader.SetGlobalVector(EnvironmentDiffuseTint, environmentDiffuseTint.linear);
        Shader.SetGlobalVector(EnvironmentReflectionTint, environmentReflectionTint.linear);
        Shader.SetGlobalVector(EnvironmentHeight, new Vector4(environmentGroundHeight,
            Mathf.Max(0.1f, environmentFillHeight), Mathf.Max(0.1f, environmentReflectionHeight), limitEnvironmentHeight ? 1 : 0));
        Color groundTint = environmentGroundTint.linear;
        Shader.SetGlobalVector(GroundTint, new Vector4(groundTint.r, groundTint.g, groundTint.b, Mathf.Clamp01(environmentGroundTintStrength)));
        Shader.SetGlobalVector(ShadowEdge, new Vector4(Mathf.Clamp01(shadowEdgeStrength),
            Mathf.Clamp(shadowEdgeWidth, 0, 8), Mathf.Clamp01(shadowEdgeSoftness), 0));
        Shader.SetGlobalVector(ShadowEdgeTint, shadowEdgeColor.linear);
        Shader.SetGlobalVector(Outline, new Vector4(Mathf.Clamp01(outlineStrength), Mathf.Clamp(outlineWidth, 0, 4),
            Mathf.Clamp01(outlineNearbyColor), Mathf.Clamp(outlineBrightness, 0.05f, 0.8f)));
        Shader.SetGlobalVector(OutlineBrown, outlineBrown.linear);
    }

    public static void ClearGlobals()
    {
        Shader.SetGlobalFloat(SoftLook, 0);
        Shader.SetGlobalVector(Controls, Vector4.zero);
        Shader.SetGlobalVector(Depth, Vector4.zero);
        Shader.SetGlobalVector(FormColor, Color.white);
        Shader.SetGlobalVector(CastColor, Color.white);
        Shader.SetGlobalVector(HemisphereColor, Color.white);
        Shader.SetGlobalVector(ContactColor, Color.white);
        Shader.SetGlobalVector(Environment, Vector4.zero);
        Shader.SetGlobalVector(EnvironmentDiffuseTint, Color.white);
        Shader.SetGlobalVector(EnvironmentReflectionTint, Color.white);
        Shader.SetGlobalVector(EnvironmentHeight, new Vector4(0, 1, 1, 0));
        Shader.SetGlobalVector(GroundTint, new Vector4(1, 1, 1, 0));
        Shader.SetGlobalVector(ShadowEdge, Vector4.zero);
        Shader.SetGlobalVector(Outline, Vector4.zero);
    }
}
