using System;
using UnityEditor;

/// <summary>阻止历史白盒工具覆盖仍在使用的正式场景。</summary>
internal static class LegacySceneToolSafety
{
    internal static void RejectProductionSceneRewrite()
    {
        throw new InvalidOperationException(
            "此历史白盒工具直接修改正式场景，已停用。请使用当前河湾场景工具；" +
            "如需恢复白盒工具，须先改为使用独立演示场景。");
    }

    [MenuItem("宣纸帘/历史白盒（已停用）/初始化第一阶段场景", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/检查第一阶段场景", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/生成第二阶段大地图白盒", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/检查第二阶段大地图", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/生成第三阶段工坊白盒", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/检查第三阶段工坊白盒", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/生成家里室内白盒", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/配置第四阶段场景切换", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/检查第四阶段场景切换", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/应用村镇场景改造", true)]
    [MenuItem("宣纸帘/历史白盒（已停用）/应用院子正屋", true)]
    static bool HistoricalMenusAvailable() => false;
}
