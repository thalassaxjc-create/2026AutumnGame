using System;
using UnityEditor;
using UnityEngine;

/// <summary>Keep URP's full Lit inspector and validation, adding material-local controls.</summary>
public sealed class PrintStyleShaderGUI : ShaderGUI
{
    // URP 17's LitShader is internal. Delegate to the installed inspector rather than copying it.
    static readonly Type LitInspectorType = typeof(BaseShaderGUI)
        .Assembly.GetType("UnityEditor.Rendering.Universal.ShaderGUI.LitShader", true);
    readonly ShaderGUI litInspector = (ShaderGUI)Activator.CreateInstance(LitInspectorType, true);
    static readonly GUIContent StrengthLabel = new GUIContent("贴图强度 / Texture Strength",
        "只淡化 Base Map 的颜色纹理。0 = 纯底色，1 = 完整纹理；不改变透明度、裁剪轮廓或其他材质。");

    static readonly GUIContent LeafShadowLabel = new GUIContent("竹叶受影强度 / Bamboo Leaf Shadows",
        "减轻叶片接收的日光投影、接触阴影和斑驳树影。1 为原强度，0.1 仍保留少量阴影。不会改变地面投影。");

    bool showBake;
    static readonly GUIContent BakeMask = new GUIContent("地表 World Mask", "拖入烘焙的 PNG，自动读取旁边同名 JSON。只给地表材质使用。");

    void DrawBake(MaterialEditor editor, MaterialProperty[] properties)
    {
        var vertex = FindProperty("_NPRVertexAO", properties, false);
        showBake = EditorGUILayout.Foldout(showBake, vertex == null ? "NPR 烘焙（地表遮罩）" : "NPR 烘焙（模型 AO / 地表遮罩）", true);
        if (!showBake) return;
        var model = FindProperty("_TradeUseAO", properties, false);
        if (model != null)
        {
            editor.ShaderProperty(model, "读取模型 AO（UV2）");
            if (model.hasMixedValue || model.floatValue > 0.5f)
            {
                editor.ShaderProperty(FindProperty("_TradeModelAO", properties), "模型 AO 贴图");
                editor.ShaderProperty(FindProperty("_TradeAOStrength", properties), "模型 AO 强度");
            }
        }
        if (vertex != null) editor.ShaderProperty(vertex, "读取顶点 AO");
        if (vertex != null && (vertex.hasMixedValue || vertex.floatValue > 0.5f))
        {
            var channel = FindProperty("_NPRVertexChannel", properties);
            editor.ShaderProperty(channel, "顶点 AO 通道");
            editor.ShaderProperty(FindProperty("_NPRVertexStrength", properties), "顶点 AO 强度");
            if (channel.floatValue < 2.5f && FindProperty("_PrintVertexColor", properties).floatValue > 0.5f)
                EditorGUILayout.HelpBox("RGB 用于顶点配色，请改用空闲 A 通道重新烘焙。", MessageType.Warning);
        }

        var mask = FindProperty("_NPRWorldMask", properties);
        var rect = FindProperty("_NPRMapRect", properties);
        EditorGUI.BeginChangeCheck();
        editor.TexturePropertySingleLine(BakeMask, mask);
        bool changed = EditorGUI.EndChangeCheck();
        if (!mask.hasMixedValue && (changed || (mask.textureValue && GUILayout.Button("重新读取同名 JSON 范围"))))
        {
            // A missing/mismatched sidecar must not reuse the previous map projection.
            NprBakeKit.NPRBakeWindow.TryReadBounds(mask.textureValue, out var bounds);
            rect.vectorValue = bounds;
        }
        if (!mask.hasMixedValue && mask.textureValue)
        {
            editor.ShaderProperty(rect, "范围（起点 XZ，尺寸 XZ）");
            if (rect.vectorValue.z <= 0 || rect.vectorValue.w <= 0)
                EditorGUILayout.HelpBox("缺少有效范围，地表遮罩未生效。请恢复同名 JSON 或手动输入范围。", MessageType.Warning);
            if (FindProperty("_Plot", properties).vectorValue.z > 0)
                EditorGUILayout.HelpBox("此材质已有石坪图集，注意避免重复压暗。", MessageType.Info);
            editor.ShaderProperty(FindProperty("_NPRSkyStrength", properties), "天光遮挡");
            editor.ShaderProperty(FindProperty("_NPRContactStrength", properties), "近地遮挡");
            editor.ShaderProperty(FindProperty("_NPRTintStrength", properties), "AO 染色强度");
            editor.ShaderProperty(FindProperty("_NPRTintRange", properties), "AO 染色范围");
            editor.ShaderProperty(FindProperty("_NPRContactTint", properties), "近地 AO 颜色");
            EditorGUILayout.HelpBox("缩小范围，只给遮挡最强的地方上色。扩大范围，较浅的遮挡也会带上当前风格的阴影色。强度设为 0 可保留原有明暗。", MessageType.None);
        }
        EditorGUILayout.HelpBox("只影响使用此共享材质的物体。工具入口位于 宣纸帘 → 渲染风格 → NPR 烘焙。", MessageType.None);
    }

    public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
    {
        editor.ShaderProperty(FindProperty("_BaseMapStrength", properties), StrengthLabel);
        editor.ShaderProperty(FindProperty("_PrintVertexColor", properties), "使用模型顶点配色 / Vertex Colors");
        if (editor.target is Material leaf && leaf.name is "NatureBambooLeaf" or "NatureSpottedLeaf")
            editor.ShaderProperty(FindProperty("_BambooLeafShadowStrength", properties), LeafShadowLabel);
        EditorGUILayout.Space();
        DrawBake(editor, properties);
        litInspector.OnGUI(editor, properties);
    }

    public override void ValidateMaterial(Material material)
    {
        litInspector.ValidateMaterial(material);
        UnityEngine.Rendering.CoreUtils.SetKeyword(material, "_TRADE_MODEL_AO",
            material.HasProperty("_TradeUseAO") && material.GetFloat("_TradeUseAO") > 0.5f);
        UnityEngine.Rendering.CoreUtils.SetKeyword(material, "_NPR_VERTEX_AO",
            material.HasProperty("_NPRVertexAO") && material.GetFloat("_NPRVertexAO") > 0.5f);
        UnityEngine.Rendering.CoreUtils.SetKeyword(material, "_PRINT_VERTEX_COLOR",
            material.HasProperty("_PrintVertexColor") && material.GetFloat("_PrintVertexColor") > 0.5f);
    }
    public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader) =>
        litInspector.AssignNewShaderToMaterial(material, oldShader, newShader);
    public override void OnClosed(Material material) => litInspector.OnClosed(material);
}
