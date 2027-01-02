using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PrintStyleSetup
{
    public const string SettingsPath = "Assets/Resources/Rendering/PrintStyleSettings.asset";
    public const string BackupPath = "Assets/Editor/Rendering/PrintStyleMaterialBackup.asset";
    const string StoneShader = "GuiLian/Riverside Stone";
    const string ForestSoilPath = "Assets/Art/NatureBamboo/ForestSoil.mat";
    public const string ShaderPath = "Assets/Shaders/PrintStyle/PrintStyleLit.shader";

    static PrintStyleSetup()
    {
        EditorApplication.delayCall += PrintStyleRuntime.Initialize;
        AssemblyReloadEvents.beforeAssemblyReload += PrintStyleRuntime.Shutdown;
        EditorApplication.quitting += PrintStyleRuntime.Shutdown;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) PrintStyleRuntime.Initialize();
        };
    }

    [MenuItem("宣纸帘/渲染风格/1 启用版画风格（自动备份）")]
    public static void Enable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode 再转换材质。");
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("版画 Shader 未导入或编译失败，未修改材质。");
        EnsureFolders(Path.GetDirectoryName(SettingsPath).Replace('\\', '/'));
        var settings = AssetDatabase.LoadAssetAtPath<PrintStyleSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<PrintStyleSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        EnsureFolders(Path.GetDirectoryName(BackupPath).Replace('\\', '/'));
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(BackupPath);
        if (backups == null)
        {
            backups = ScriptableObject.CreateInstance<PrintStyleMaterialBackup>();
            AssetDatabase.CreateAsset(backups, BackupPath);
        }
        int previousCount = backups.entries.Count;
        var targets = new System.Collections.Generic.List<Material>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            // Only standalone model materials. Leave embedded assets and editor backups alone.
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || path.Contains("/Editor/")) continue;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            // A manually styled model may never have had a URP material. Preserve its actual starting look.
            if (material && material.shader == shader)
            {
                Backup(backups, material);
                continue;
            }
            if (!CanConvert(material)) continue;
            Backup(backups, material);
            targets.Add(material);
        }
        if (backups.entries.Count != previousCount)
        {
            EditorUtility.SetDirty(backups);
            AssetDatabase.SaveAssetIfDirty(backups);
        }
        foreach (var material in targets)
        {
            SwitchShader(material, shader);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        // Register new targets in both presets, without resetting the selected look.
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        RenderStyleSwitcher.Switch(selection ? selection.active : RenderStyleSelection.Look.Print);
        SceneView.RepaintAll();
        Debug.Log($"[PrintStyle] 已转换 {targets.Count} 个模型材质。原材质备份：{BackupPath}。场景和摄像机未修改。");
    }

    public static bool CanConvert(Material material)
    {
        if (material == null || material.shader == null) return false;
        string name = material.shader.name;
        // The forest floor is a mesh with a feathered edge. Do not opt other transparencies in.
        if (name == "Universal Render Pipeline/Lit" && AssetDatabase.GetAssetPath(material) == ForestSoilPath)
            return true;
        if (material.renderQueue >= 3000) return false;
        if (name == "GuiLian/Riverside Matte" || name == StoneShader) return true;
        return (name == "Universal Render Pipeline/Lit" || name == "Universal Render Pipeline/Unlit") &&
            material.GetFloat("_Surface") < 0.5f;
    }

    public static void SwitchShader(Material material, Shader shader)
    {
        bool riverside = material.shader != null &&
            (material.shader.name == "GuiLian/Riverside Matte" || material.shader.name == StoneShader);
        string[] keywords = material.shaderKeywords;
        int queue = material.rawRenderQueue;
        string[] passes = { "ShadowCaster", "DepthOnly", "DepthNormals", "Meta", "MotionVectors", "XRMotionVectors" };
        bool[] enabled = new bool[passes.Length];
        for (int i = 0; i < passes.Length; i++) enabled[i] = material.GetShaderPassEnabled(passes[i]);
        material.shader = shader;
        material.shaderKeywords = keywords;
        material.renderQueue = queue;
        if (shader.name == PrintStyleSettings.ShaderName)
        {
            material.SetFloat("_PrintVertexColor", riverside ? 1 : 0);
            if (riverside)
            {
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Smoothness", 0);
                material.SetFloat("_Metallic", 0);
            }
            new PrintStyleShaderGUI().ValidateMaterial(material);
        }
        // URP validation can re-enable MotionVectors. Restore authored pass flags last.
        for (int i = 0; i < passes.Length; i++) material.SetShaderPassEnabled(passes[i], enabled[i]);
    }

    // New hand-authored materials can be added after the village's first
    // conversion. Record their authored look without running a style conversion.
    [MenuItem("宣纸帘/渲染/补齐手绘材质备份")]
    public static void PreserveAuthoredMaterials()
    {
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(BackupPath);
        if (!backups) throw new InvalidOperationException("找不到原始材质备份。");
        int before = backups.entries.Count;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || path.Contains("/Editor/")) continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material || !material.shader) continue;
            string shader = material.shader.name;
            if (shader != PrintStyleSettings.ShaderName && shader != SoftIllustrationSettings.ShaderName) continue;
            if (backups.entries.Exists(e => e.target == material)) continue;
            Backup(backups, material);
            Debug.Log("[Authored backup] " + path);
        }
        if (backups.entries.Count > before)
        {
            EditorUtility.SetDirty(backups);
            AssetDatabase.SaveAssetIfDirty(backups);
        }
        Debug.Log($"[Authored backup] {before} -> {backups.entries.Count}");
    }

    internal static void Backup(PrintStyleMaterialBackup backups, Material material)
    {
        if (backups.entries.Exists(entry => entry.target == material)) return;
        var original = new Material(material) { name = material.name + "_Original" };
        AssetDatabase.AddObjectToAsset(original, backups);
        backups.entries.Add(new PrintStyleMaterialBackup.Entry { target = material, original = original });
    }

    [MenuItem("宣纸帘/渲染风格/2 编辑全局颜色与明暗")]
    static void SelectActiveSettings()
    {
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        if (selection && selection.active == RenderStyleSelection.Look.SoftIllustration)
            RenderStyleSwitcher.SelectSoft();
        else
            SelectSettings();
    }

    public static void SelectSettings()
    {
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<PrintStyleSettings>(SettingsPath);
        if (Selection.activeObject == null) Debug.LogWarning("请先启用版画风格。");
    }

    [MenuItem("宣纸帘/渲染风格/3 恢复原 Shader（保留当前贴图颜色）")]
    public static void RestoreShaders()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode。");
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(BackupPath);
        if (backups == null) return;
        int changed = 0;
        foreach (var entry in backups.entries)
        {
            if (entry.target == null || entry.original == null || entry.target.shader.name != PrintStyleSettings.ShaderName) continue;
            if (entry.original.shader == entry.target.shader) continue;
            SwitchShader(entry.target, entry.original.shader);
            EditorUtility.SetDirty(entry.target);
            changed++;
        }
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        Debug.Log($"[PrintStyle] 已恢复 {changed} 个材质的原 Shader，当前贴图和颜色保留。");
    }

    static void EnsureFolders(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolders(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
