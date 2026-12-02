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
