using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Explicit, reversible switches. No automatic per-frame material conversion.</summary>
public static class RenderStyleSwitcher
{
    const string LibraryPath = "Assets/Editor/Rendering/RenderStyleLibrary.asset";
    const string SelectionPath = "Assets/Resources/Rendering/RenderStyleSelection.asset";
    const string SoftPath = "Assets/Resources/Rendering/SoftIllustrationSettings.asset";
    const string SoftShaderPath = "Assets/Shaders/SoftIllustration/SoftIllustrationLit.shader";

    [MenuItem("宣纸帘/渲染风格/切换对比/1 柔和插画（参考图）")]
    public static void UseSoft() => Switch(RenderStyleSelection.Look.SoftIllustration);

    [MenuItem("宣纸帘/渲染风格/切换对比/2 切回版画（保留原参数）")]
    public static void UsePrint() => Switch(RenderStyleSelection.Look.Print);

    [MenuItem("宣纸帘/渲染风格/切换对比/3 编辑柔和插画参数")]
    public static void SelectSoft() => Selection.activeObject = AssetDatabase.LoadAssetAtPath<SoftIllustrationSettings>(SoftPath);

    [MenuItem("宣纸帘/渲染风格/切换对比/4 编辑版画参数")]
    public static void SelectPrint() => PrintStyleSetup.SelectSettings();

    static T Ensure<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    public static void Switch(RenderStyleSelection.Look desired)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请先退出 Play Mode，并等待编译完成再切换风格。");
        Shader softShader = AssetDatabase.LoadAssetAtPath<Shader>(SoftShaderPath);
        Shader requestedShader = desired == RenderStyleSelection.Look.Print
            ? AssetDatabase.LoadAssetAtPath<Shader>(PrintStyleSetup.ShaderPath) : softShader;
        // A broken experimental shader must never prevent recovery to the original look.
        if (requestedShader == null || ShaderUtil.ShaderHasError(requestedShader))
            throw new InvalidOperationException("目标风格 Shader 未就绪，未修改材质；仍可选择另一套风格。");
        var selection = Ensure<RenderStyleSelection>(SelectionPath);
        var softSettings = Ensure<SoftIllustrationSettings>(SoftPath);
        var printSettings = AssetDatabase.LoadAssetAtPath<PrintStyleSettings>(PrintStyleSetup.SettingsPath);
        var library = Ensure<RenderStyleLibrary>(LibraryPath);

        // Only register existing print-style surface assets; never touch UI, effects, or imported sub-assets.
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || path.Contains("/Editor/")) continue;
            Material target = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (softShader == null || target == null || target.shader == null || target.shader.name != PrintStyleSettings.ShaderName ||
                library.entries.Exists(e => e.target == target)) continue;
            var print = new Material(target) { name = target.name + "_Print" };
            var soft = new Material(target) { name = target.name + "_Soft", shader = softShader };
            // Identical property schema; keep vertex-color and alpha keywords, textures and queue intact.
            soft.shaderKeywords = target.shaderKeywords;
            soft.renderQueue = target.rawRenderQueue;
            AssetDatabase.AddObjectToAsset(print, library);
            AssetDatabase.AddObjectToAsset(soft, library);
            library.entries.Add(new RenderStyleLibrary.Entry { target = target, print = print, soft = soft });
        }
        if (library.entries.Any(e => e.target != null && (e.print == null || e.soft == null)))
            throw new InvalidOperationException("风格备份缺少材质，请恢复备份后重试。");
        string activeShader = selection.active == RenderStyleSelection.Look.Print
            ? PrintStyleSettings.ShaderName : SoftIllustrationSettings.ShaderName;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var entry in library.entries)
            {
                if (entry.target == null) continue;
            // Dedicated character shaders retain the bind-pose brush UVs in either village look.
            if (entry.target.shader != null && entry.target.shader.name == "GuiLian/Ink Figures") continue;
                // Preserve edits to each active preset independently. External shader replacements are not captured.
                if (entry.target.shader != null && entry.target.shader.name == activeShader)
                {
                    Material current = selection.active == RenderStyleSelection.Look.Print ? entry.print : entry.soft;
                    Copy(entry.target, current);
                    EditorUtility.SetDirty(current);
                }
                Copy(desired == RenderStyleSelection.Look.Print ? entry.print : entry.soft, entry.target);
                EditorUtility.SetDirty(entry.target);
                AssetDatabase.SaveAssetIfDirty(entry.target);
            }
            selection.active = desired;
            EditorUtility.SetDirty(selection);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            AssetDatabase.SaveAssetIfDirty(selection);
            AssetDatabase.SaveAssetIfDirty(softSettings);
            if (printSettings != null) AssetDatabase.SaveAssetIfDirty(printSettings);
        }
        finally { AssetDatabase.StopAssetEditing(); }
        PrintStyleRuntime.Initialize();
        SceneView.RepaintAll();
        Debug.Log($"[RenderStyle] {desired}: {library.entries.Count} 个材质；两套全局参数分别保留，镜头和场景未修改。");
    }

    static void Copy(Material source, Material destination)
    {
        destination.shader = source.shader;
        destination.CopyPropertiesFromMaterial(source);
        destination.shaderKeywords = source.shaderKeywords;
        destination.renderQueue = source.rawRenderQueue;
        destination.enableInstancing = source.enableInstancing;
        destination.doubleSidedGI = source.doubleSidedGI;
        destination.globalIlluminationFlags = source.globalIlluminationFlags;
        foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormals", "Meta", "MotionVectors", "XRMotionVectors" })
            destination.SetShaderPassEnabled(pass, source.GetShaderPassEnabled(pass));
    }
}
