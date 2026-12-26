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

    public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
    {
        editor.ShaderProperty(FindProperty("_BaseMapStrength", properties), StrengthLabel);
        editor.ShaderProperty(FindProperty("_PrintVertexColor", properties), "使用模型顶点配色 / Vertex Colors");
        if (editor.target is Material leaf && leaf.name is "NatureBambooLeaf" or "NatureSpottedLeaf")
            editor.ShaderProperty(FindProperty("_BambooLeafShadowStrength", properties), LeafShadowLabel);
        EditorGUILayout.Space();
        litInspector.OnGUI(editor, properties);
    }

    public override void ValidateMaterial(Material material)
    {
        litInspector.ValidateMaterial(material);
        UnityEngine.Rendering.CoreUtils.SetKeyword(material, "_PRINT_VERTEX_COLOR",
            material.HasProperty("_PrintVertexColor") && material.GetFloat("_PrintVertexColor") > 0.5f);
    }
    public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader) =>
        litInspector.AssignNewShaderToMaterial(material, oldShader, newShader);
    public override void OnClosed(Material material) => litInspector.OnClosed(material);
}
