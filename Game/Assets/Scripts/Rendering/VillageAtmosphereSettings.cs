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

    [Header("空气透视")]
    [InspectorName("远雾与低雾强度"), Range(0, 2)]
    [Tooltip("控制村庄远景、近地薄雾和室外庭院的雾，不改变 Unity 自带的 Fog。")]
    public float hazeStrength = 1f;
    [InspectorName("云影强度"), Range(0, 2)]
    [Tooltip("控制室外随时辰移动的云影，不改变物体投影。")]
    public float cloudShadowStrength = 1f;

    internal Vector4 Multipliers => new Vector4(sunStrength, ambientStrength, hazeStrength, cloudShadowStrength);
}
