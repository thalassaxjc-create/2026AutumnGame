using UnityEngine;

/// <summary>Art direction shared by both looks. The clock still owns the sun path and time palette.</summary>
public sealed class VillageAtmosphereSettings : ScriptableObject
{
    public const string ResourceName = "Rendering/VillageAtmosphereSettings";

    [Header("昼夜光照（进入游戏后生效，白色和 1 保留原值）")]
    [InspectorName("日光与天光染色"), ColorUsage(false)]
    [Tooltip("调节版画和柔和插画的整体冷暖，保留灯笼和炉火的暖色。")]
    public Color daylightTint = Color.white;
    [InspectorName("主光颜色"), ColorUsage(false)]
    public Color sunTint = Color.white;
    [InspectorName("主光强度"), Range(0, 2)]
    public float sunStrength = 1f;
    [InspectorName("环境光强度"), Range(0, 2)]
    public float ambientStrength = 1f;

    [Header("室外日照明暗")]
    [InspectorName("直射阳光增幅"), Range(0, 1.5f)]
    [Tooltip("白天加强室外直射光。0.8 表示增加 80%，向阳的浅色表面会产生更明显的辉光。")]
    public float outdoorSunBoost = .95f;
    [InspectorName("阴影加深"), Range(0, .5f)]
    [Tooltip("减少室外白天的环境补光，阴影略偏冷。两个滑块都设为 0 可恢复原来的室外明暗。")]
    public float outdoorShadeDepth = .26f;
    [InspectorName("亮部桃粉色调"), Range(0, 1)]
    [Tooltip("只给室外受光亮面和边缘光晕加桃粉色，保留背阴处原来的颜色。")]
    public float outdoorRose = .86f;
    [InspectorName("亮边光晕强度"), Range(0, 1)]
    [Tooltip("从亮面向外散开的柔光。设为 0 只保留常规 Bloom。")]
    public float outdoorHalo = .42f;
    [InspectorName("光晕扩散半径"), Range(.5f, 2)]
    public float outdoorHaloRadius = 1.2f;

    [Header("竹林夜景")]
    [InspectorName("局部月光强度"), Range(0, 2)]
    [Tooltip("只照亮竹林小路和斑竹地入口。随夜色渐亮，设为 0 关闭，不影响萤火虫。")]
    public float bambooMoonlight = 1f;

    [Header("室外绿叶（树冠与灌木）")]
    [InspectorName("叶片透光"), Range(0, 1.5f)]
    [Tooltip("向阳的叶簇和薄叶尖透出黄绿色。随太阳和投影变化，夜间淡出。")]
    public float leafTransmission = 1f;
    [InspectorName("树荫青绿"), Range(0, 1)]
    [Tooltip("使背光的叶簇偏向青绿。室外绿叶三项都设为 0 可恢复原有叶色。")]
    public float leafCoolShade = 1f;
    [InspectorName("暗面反光"), Range(0, 2)]
    [Tooltip("树冠和灌木的暗面接收天光和地面反光。调高可提亮树荫，设为 0 可关闭这层补光。")]
    public float leafBounce = 1f;

    [Header("室外日光辉光（URP Bloom）")]
    [InspectorName("亮度阈值"), Min(0)]
    [Tooltip("降低阈值，浅色石路和树叶也会泛光。调高可让光晕集中在最亮的区域。")]
    public float bloomThreshold = 1f;
    [InspectorName("日光辉光强度"), Range(0, 3)]
    [Tooltip("在室外预览正午效果。设为 0 关闭日间辉光，夜间保留原有灯光效果。")]
    public float sunGlow = 1.05f;
    [InspectorName("散射范围"), Range(0, 1)]
    [Tooltip("范围越大，光晕越宽。如果树荫和屋檐发灰，先调低这个值。")]
    public float bloomScatter = .66f;
    [InspectorName("附加日间调色")]
    [Tooltip("在 Bloom 之外，额外调整对比度 +5、饱和度 +5、色温 +4。")]
    public bool daylightGrading = true;

    [Header("室内日光辉光（工坊与住宅）")]
    [InspectorName("室内亮度阈值"), Min(0)]
    public float indoorBloomThreshold = .8f;
    [InspectorName("室内辉光强度"), Range(0, 2)]
    public float indoorGlow = .22f;
    [InspectorName("室内散射范围"), Range(0, 1)]
    public float indoorBloomScatter = .85f;
    [InspectorName("室内附加日间调色")]
    public bool indoorDaylightGrading;

    [Header("室内外共用")]
    [InspectorName("辉光颜色"), ColorUsage(false)]
    public Color bloomTint = new Color(1f, .965f, .9f);
    [InspectorName("亮度上限"), Min(0)]
    public float bloomClamp = 6f;

    [Header("空气透视")]
    [InspectorName("远雾与低雾强度"), Range(0, 2)]
    [Tooltip("控制村庄远景、近地薄雾和室外庭院的雾，不改变 Unity 自带的 Fog。")]
    public float hazeStrength = 1f;
    [InspectorName("云影强度"), Range(0, 2)]
    [Tooltip("控制室外随时辰移动的云影，不改变物体投影。")]
    public float cloudShadowStrength = 1f;

    internal Vector4 Multipliers => new Vector4(sunStrength, ambientStrength, hazeStrength, cloudShadowStrength);
    internal (float threshold, float intensity, float scatter, float clamp) BloomParameters(bool outside) =>
        outside ? (bloomThreshold, sunGlow, bloomScatter, bloomClamp)
                : (indoorBloomThreshold, indoorGlow, indoorBloomScatter, bloomClamp);
}
