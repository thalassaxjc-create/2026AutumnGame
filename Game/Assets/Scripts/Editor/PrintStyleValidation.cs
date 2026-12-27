using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Explicit batch/menu visual check. Opens scenes read-only and restores editor scene setup.</summary>
public static class PrintStyleValidation
{
    const string Output = "Logs/BambooHarvest/PrintStyle";

    // Inspect the resolved material slots, including inactive objects and prefab overrides.
    public static void AuditModels()
    {
        var look = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        string expected = look && look.active == RenderStyleSelection.Look.SoftIllustration
            ? SoftIllustrationSettings.ShaderName : PrintStyleSettings.ShaderName;
        Directory.CreateDirectory(Output);
        using var report = new StreamWriter(Output + "/model-coverage.txt");
        report.WriteLine(expected);
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; ++i)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            int models = 0, slots = 0, integrated = 0, missing = 0;
            var materials = new System.Collections.Generic.HashSet<Material>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                models++;
                foreach (var mat in renderer.sharedMaterials)
                {
                    slots++;
                    bool sharedLighting = mat && mat.shader && mat.GetTag("SceneStyle", false) == "Global";
                    if (mat && mat.shader && (mat.shader.name == expected || sharedLighting)
                        && mat.shader.isSupported && !ShaderUtil.ShaderHasError(mat.shader))
                    {
                        if (sharedLighting) integrated++;
                        materials.Add(mat);
                        continue;
                    }
                    missing++;
                    report.WriteLine($"{renderer.name} | {mat?.name} | {mat?.shader?.name} | {(mat ? AssetDatabase.GetAssetPath(mat) : "null")}");
                }
            }
            report.WriteLine($"{scene.name} models={models} slots={slots} materials={materials.Count} integratedSlots={integrated} unmatched={missing} dirty={scene.isDirty}");
        }
    }

    [MenuItem("宣纸帘/渲染风格/8 检查环境补光与反射")]
    public static void CaptureEnvironment()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请退出播放并等待编译完成。");
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        if (selection == null || selection.active != RenderStyleSelection.Look.Print)
            throw new InvalidOperationException("请先切回版画风格。");
        var settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        var source = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : Camera.main;
        if (source == null || settings == null) throw new InvalidOperationException("缺少场景视角或版画参数。");
        float fill = settings.environmentDiffuseStrength, reflection = settings.environmentReflectionStrength;
        bool heightLimited = settings.limitEnvironmentHeight;
        float groundTintStrength = settings.environmentGroundTintStrength;
        string state = EditorJsonUtility.ToJson(settings);
        string output = Output + "/Environment";
        Directory.CreateDirectory(output);
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        GameObject go = null;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            go = new GameObject("EnvironmentCheck", typeof(Camera), typeof(UniversalAdditionalCameraData));
            go.hideFlags = HideFlags.HideAndDontSave;
            Camera camera = go.GetComponent<Camera>();
            camera.CopyFrom(source);
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            camera.enabled = false; camera.aspect = 16f / 9f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            Color32[] Draw(float diffuse, float specular, string name)
            {
                settings.environmentDiffuseStrength = diffuse;
                settings.environmentReflectionStrength = specular;
                settings.ApplyGlobals();
                return Render(camera, output + "/" + name + ".png");
            }
            Draw(0, 0, "00-before");
            var baseline = Draw(0, 0, "00-before");
            double Difference(Color32[] pixels)
            {
                double difference = 0;
                for (int p = 0; p < pixels.Length; p++)
                    difference += Math.Abs(pixels[p].r - baseline[p].r) + Math.Abs(pixels[p].g - baseline[p].g) + Math.Abs(pixels[p].b - baseline[p].b);
                return difference / (pixels.Length * 765.0);
            }
            double diffuseDifference = Difference(Draw(fill, 0, "01-fill-only"));
            double reflectionDifference = Difference(Draw(0, reflection, "02-reflection-only"));
            double combinedDifference = Difference(Draw(fill, reflection, "03-after"));
            settings.limitEnvironmentHeight = false;
            double unlimitedDifference = Difference(Draw(fill, reflection, "04-unlimited"));
            settings.limitEnvironmentHeight = heightLimited;
            settings.environmentGroundTintStrength = 0;
            double untintedDifference = Difference(Draw(fill, reflection, "05-without-ground-tint"));
            settings.environmentGroundTintStrength = groundTintStrength;
            settings.ApplyGlobals();
            if (ShaderUtil.ShaderHasError(Shader.Find(PrintStyleSettings.ShaderName)))
                throw new InvalidOperationException("Shader 编译错误。");
            if (EditorJsonUtility.ToJson(settings) != state) throw new InvalidOperationException("参数未完整恢复。");
            string report = $"Diffuse RGB difference: {diffuseDifference:F6}\nReflection RGB difference: {reflectionDifference:F6}\nCombined RGB difference: {combinedDifference:F6}\n";
            report += $"Unlimited RGB difference: {unlimitedDifference:F6}; without ground tint: {untintedDifference:F6}\nHeight limited: {heightLimited}; ground Y: {settings.environmentGroundHeight}; fill height: {settings.environmentFillHeight}; reflection height: {settings.environmentReflectionHeight}; ground tint strength: {groundTintStrength}\n";
            report += $"Ambient mode: {RenderSettings.ambientMode}; reflection intensity: {RenderSettings.reflectionIntensity}; probes in scene: {Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length}\n";
            report += diffuseDifference > 0.00001 && reflectionDifference > 0.00001
                ? "PASS: diffuse and reflection independently visible.\n" : "INCOMPLETE: one source not visible in this view; inspect environment inputs.\n";
            File.WriteAllText(output + "/verification.txt", report + "Settings restored exactly; no shader compile errors. Full EditMode tests not run.\n");
        }
        catch (Exception e)
        {
            File.WriteAllText(output + "/verification.txt", "FAILED: " + e);
            throw;
        }
        finally
        {
            settings.environmentDiffuseStrength = fill;
            settings.environmentReflectionStrength = reflection;
            settings.limitEnvironmentHeight = heightLimited;
            settings.environmentGroundTintStrength = groundTintStrength;
            settings.ApplyGlobals();
            ShaderUtil.allowAsyncCompilation = asynchronous;
            if (go != null) Object.DestroyImmediate(go);
            SceneView.RepaintAll();
        }
    }

    [MenuItem("宣纸帘/渲染风格/7 检查四项光影颜色")]
    public static void CaptureDepthColors()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请退出播放并等待编译完成。");
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        if (selection == null || selection.active != RenderStyleSelection.Look.Print)
            throw new InvalidOperationException("请先切回版画风格。");
        var settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        var source = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : Camera.main;
        if (source == null || settings == null) throw new InvalidOperationException("缺少场景视角或版画参数。");
        Color[] saved = { settings.formShadingColor, settings.castShadowColor, settings.hemisphereColor, settings.contactShadowColor };
        string state = EditorJsonUtility.ToJson(settings);
        string output = Output + "/DepthColors";
        Directory.CreateDirectory(output);
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        GameObject go = null;
        void SetColors(Color[] colors)
        {
            settings.formShadingColor = colors[0]; settings.castShadowColor = colors[1];
            settings.hemisphereColor = colors[2]; settings.contactShadowColor = colors[3];
            settings.ApplyGlobals();
        }
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            go = new GameObject("DepthColorCheck", typeof(Camera), typeof(UniversalAdditionalCameraData));
            go.hideFlags = HideFlags.HideAndDontSave;
            Camera camera = go.GetComponent<Camera>();
            camera.CopyFrom(source);
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            camera.enabled = false; camera.aspect = 16f / 9f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            Color[] neutral = { Color.white, Color.white, Color.white, Color.white };
            SetColors(neutral);
            Render(camera, output + "/00-neutral.png");
            var baseline = Render(camera, output + "/00-neutral.png");
            string report = $"User strengths preserved: {settings.formShading}, {settings.castShadowDepth}, {settings.hemisphereDetail}, {settings.contactShadowStrength}\n";
            string[] names = { "Form", "Cast", "Hemisphere", "Contact" };
            for (int i = 0; i < 4; i++)
            {
                var colors = (Color[])neutral.Clone(); colors[i] = new Color(1, 0.15f, 0.4f);
                SetColors(colors);
                var pixels = Render(camera, output + $"/{i + 1:00}-{names[i]}.png");
                double difference = 0;
                for (int p = 0; p < pixels.Length; p++)
                    difference += Math.Abs(pixels[p].r - baseline[p].r) + Math.Abs(pixels[p].g - baseline[p].g) + Math.Abs(pixels[p].b - baseline[p].b);
                difference /= pixels.Length * 765.0;
                report += $"{names[i]} RGB difference: {difference:F6}" + (difference > 0.00001 ? " PASS\n" : " NOT VISIBLE in this view/strength\n");
            }
            if (ShaderUtil.ShaderHasError(Shader.Find(PrintStyleSettings.ShaderName)))
                throw new InvalidOperationException("Shader 编译错误。");
            SetColors(saved);
            if (EditorJsonUtility.ToJson(settings) != state) throw new InvalidOperationException("参数未完整恢复。");
            File.WriteAllText(output + "/verification.txt", report + "Settings restored exactly; no shader compile errors. Full EditMode tests not run.\n");
        }
        finally
        {
            SetColors(saved);
            ShaderUtil.allowAsyncCompilation = asynchronous;
            if (go != null) Object.DestroyImmediate(go);
            SceneView.RepaintAll();
        }
    }

    [MenuItem("宣纸帘/渲染风格/6 导出当前视角光影层次对比")]
    public static void CaptureDepth()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请退出播放并等待编译完成。");
        var selection = Resources.Load<RenderStyleSelection>(RenderStyleSelection.ResourceName);
        if (selection == null || selection.active != RenderStyleSelection.Look.Print)
            throw new InvalidOperationException("此检查用于当前版画风格，请先切回版画。");
        Camera source = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : Camera.main;
        if (source == null) throw new InvalidOperationException("没有可用的场景视角。");
        var settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        if (settings == null) throw new InvalidOperationException("缺少版画参数。");
        var saved = new Vector4(settings.formShading, settings.castShadowDepth, settings.hemisphereDetail, settings.contactShadowStrength);
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        GameObject temporaryCamera = null;
        string output = Output + "/Depth";
        Directory.CreateDirectory(output);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            temporaryCamera = new GameObject("PrintDepthCapture", typeof(Camera), typeof(UniversalAdditionalCameraData));
            temporaryCamera.hideFlags = HideFlags.HideAndDontSave;
            Camera camera = temporaryCamera.GetComponent<Camera>();
            camera.CopyFrom(source);
            temporaryCamera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            camera.enabled = false;
            camera.aspect = 16f / 9f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            settings.formShading = settings.castShadowDepth = settings.hemisphereDetail = 0;
            settings.contactShadowStrength = 0;
            settings.ApplyGlobals();
            // Warm newly compiled variants and resident batches before the baseline image.
            Render(camera, output + "/01-before.png");
            var before = Render(camera, output + "/01-before.png");
            settings.formShading = saved.x;
            settings.castShadowDepth = saved.y;
            settings.hemisphereDetail = saved.z;
            settings.contactShadowStrength = saved.w;
            settings.ApplyGlobals();
            var after = Render(camera, output + "/02-after.png");
            var errors = ShaderUtil.GetShaderMessages(Shader.Find(PrintStyleSettings.ShaderName))
                .Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.message)));
            double difference = 0;
            for (int i = 0; i < before.Length; i++)
                difference += Math.Abs(before[i].r - after[i].r) + Math.Abs(before[i].g - after[i].g) + Math.Abs(before[i].b - after[i].b);
            difference /= before.Length * 3.0 * 255.0;
            if (difference < 0.0001) throw new InvalidOperationException("当前视角没有可见的光影差异。");
            File.WriteAllText(output + "/verification.txt", $"PASS: same-camera GPU renders; RGB difference {difference:F6}; no shader compiler errors.\nNo scenes or materials saved. Full EditMode tests not run.\n");
        }
        catch (Exception e)
        {
            File.WriteAllText(output + "/verification.txt", "FAILED: " + e);
            throw;
        }
        finally
        {
            settings.formShading = saved.x;
            settings.castShadowDepth = saved.y;
            settings.hemisphereDetail = saved.z;
            settings.contactShadowStrength = saved.w;
            settings.ApplyGlobals();
            ShaderUtil.allowAsyncCompilation = asynchronous;
            if (temporaryCamera != null) Object.DestroyImmediate(temporaryCamera);
            SceneView.RepaintAll();
        }
    }

    [MenuItem("宣纸帘/渲染风格/4 导出原光照与版画对比图")]
    public static void Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode。");
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("请先保存场景，再导出对比图。");
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("需要图形设备，不能使用 -nographics。");
        var setup = EditorSceneManager.GetSceneManagerSetup();
        var settings = Resources.Load<PrintStyleSettings>(PrintStyleSettings.ResourceName);
        if (settings == null) throw new InvalidOperationException("先启用版画风格。");
        float strength = settings.strength;
        bool asyncShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Output + "/validation.txt", "");
        try
        {
            foreach (string name in new[] { "WorkshopScene", "WorldScene" })
            {
                EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity");
                Camera original = Camera.main;
                if (original == null) throw new InvalidOperationException(name + " 没有 MainCamera。");
                GameObject go = new GameObject("PrintStyle_CaptureCamera", typeof(Camera), typeof(UniversalAdditionalCameraData));
                go.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    Camera camera = go.GetComponent<Camera>();
                    camera.CopyFrom(original);
                    go.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
                    var follow = original.GetComponent<CameraFollow>();
                    if (follow != null && follow.Target != null)
                        go.AddComponent<CameraFollow>().ApplyGameplayView(follow.Target);
                    camera.enabled = false;
                    camera.aspect = 16f / 9f;
                    var sourceData = original.GetUniversalAdditionalCameraData();
                    var data = camera.GetUniversalAdditionalCameraData();
                    data.renderPostProcessing = sourceData.renderPostProcessing;
                    data.volumeLayerMask = sourceData.volumeLayerMask;
                    settings.strength = 0;
                    settings.ApplyGlobals();
                    Color32[] before = Render(camera, Output + "/" + name + "-original-lighting.png");
                    settings.strength = strength;
                    settings.ApplyGlobals();
                    Color32[] after = Render(camera, Output + "/" + name + "-print-style.png");
                    double difference = 0;
                    for (int i = 0; i < before.Length; i++)
                        difference += Math.Abs(before[i].r - after[i].r) + Math.Abs(before[i].g - after[i].g) + Math.Abs(before[i].b - after[i].b);
                    difference /= before.Length * 3.0 * 255.0;
                    File.AppendAllText(Output + "/validation.txt", name + " mean RGB difference: " + difference.ToString("F5") + "\n");
                    if (difference < 0.005) throw new InvalidOperationException(name + " 对比图没有足够可见差异。");
                }
                finally { Object.DestroyImmediate(go); }
            }
            Shader shader = Shader.Find(PrintStyleSettings.ShaderName);
            var errors = ShaderUtil.GetShaderMessages(shader).Where(message => message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.message)));
            File.AppendAllText(Output + "/validation.txt", "PASS: actual scene GPU renders, no shader compiler errors.\n");
        }
        finally
        {
            settings.strength = strength;
            settings.ApplyGlobals();
            ShaderUtil.allowAsyncCompilation = asyncShaders;
            if (setup.Any(scene => scene.isLoaded && scene.isActive))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    public static Color32[] Render(Camera camera, string path)
    {
        RenderTexture target = null;
        Texture2D readable = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(camera, request);
            // A second draw also covers first-use initialization of the render pipeline and shadows.
            RenderPipeline.SubmitRenderRequest(camera, request);
            readable = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            readable.Apply();
            File.WriteAllBytes(path, readable.EncodeToPNG());
            return readable.GetPixels32();
        }
        finally
        {
            RenderTexture.active = previous;
            if (readable != null) Object.DestroyImmediate(readable);
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
        }
    }
}
