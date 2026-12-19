using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class RenderStyleComparison
{
    static bool capturing;

    [MenuItem("宣纸帘/渲染风格/切换对比/5 导出当前视角对比与切换检查", true)]
    static bool CanCapture() => !capturing && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem("宣纸帘/渲染风格/切换对比/5 导出当前视角对比与切换检查")]
    public static async void Capture()
    {
        if (capturing || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode。");
        Camera source = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : Camera.main;
        if (source == null) throw new InvalidOperationException("没有可用的场景视角。");
        string output = "Logs/BambooHarvest/SoftIllustration";
        Directory.CreateDirectory(output);
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        var previous = selection != null ? selection.active : RenderStyleSelection.Look.Print;
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        GameObject temporaryCamera = null;
        capturing = true;
        File.WriteAllText(output + "/verification.txt", "RUNNING\n");
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            RenderStyleSwitcher.UsePrint();
            var library = AssetDatabase.LoadAssetAtPath<RenderStyleLibrary>("Assets/Editor/Rendering/RenderStyleLibrary.asset");
            var baseline = library.entries.Where(e => e.target != null)
                .ToDictionary(e => e.target, e => EditorJsonUtility.ToJson(e.target));
            string settingsBefore = File.ReadAllText(PrintStyleSetup.SettingsPath);
            int materialCount = Resources.FindObjectsOfTypeAll<Material>().Length;
            for (int i = 0; i < 3; i++)
            {
                RenderStyleSwitcher.UseSoft();
                RenderStyleSwitcher.UsePrint();
            }
            foreach (var pair in baseline)
                if (EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("切回版画后材质不一致：" + pair.Key.name);
            if (File.ReadAllText(PrintStyleSetup.SettingsPath) != settingsBefore)
                throw new InvalidOperationException("版画全局参数发生变化。");
            int materialCountAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            if (materialCountAfter != materialCount)
                throw new InvalidOperationException($"反复切换后 Material 数量变化：{materialCount} → {materialCountAfter}");

            temporaryCamera = new GameObject("StyleComparisonCamera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            temporaryCamera.hideFlags = HideFlags.HideAndDontSave;
            Camera camera = temporaryCamera.GetComponent<Camera>();
            camera.CopyFrom(source);
            temporaryCamera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            camera.enabled = false;
            camera.aspect = 16f / 9f;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            EditorApplication.QueuePlayerLoopUpdate();
            await Task.Delay(500);
            var printPixels = PrintStyleValidation.Render(camera, output + "/01-print.png");
            RenderStyleSwitcher.UseSoft();
            EditorApplication.QueuePlayerLoopUpdate();
            // GPU Resident Drawer refreshes material batches between frames, not between two requests in one frame.
            await Task.Delay(500);
            var softPixels = PrintStyleValidation.Render(camera, output + "/02-soft-illustration.png");
            int Colored(Color32[] pixels) => pixels.Count(p => Math.Max(p.r, Math.Max(p.g, p.b)) - Math.Min(p.r, Math.Min(p.g, p.b)) > 24);
            if (Colored(softPixels) < Colored(printPixels) * 0.35f)
                throw new InvalidOperationException("插画截图丢失大部分配色，需要检查渲染结果。");
            Shader shader = Shader.Find(SoftIllustrationSettings.ShaderName);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.message)));
            File.WriteAllText(output + "/verification.txt", $"PASS: 3 round trips; {baseline.Count} materials restored exactly; print settings unchanged.\nMaterial count {materialCount} -> {materialCountAfter}.\nSame camera framing exported for both looks; no shader compile errors.\nFull project EditMode tests not run.\n");
            Debug.Log("[RenderStyle] 对比图与切换检查已保存：" + output);
        }
        catch (Exception e)
        {
            File.WriteAllText(output + "/verification.txt", "FAILED: " + e);
            throw;
        }
        finally
        {
            if (temporaryCamera != null) Object.DestroyImmediate(temporaryCamera);
            ShaderUtil.allowAsyncCompilation = asynchronous;
            capturing = false;
            RenderStyleSwitcher.Switch(previous);
        }
    }
}
