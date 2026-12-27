using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HewanTreePreview
{
    const string Source = "Assets/Resources/Rendering/HewanScenery.fbx";
    const string Lots = "Assets/Art/HewanVillage/HewanBuildingLots.fbx";
    static string Output => HewanTreeStyle.UsesCards ? "场景设计/面片树/" : "场景设计/手绘团簇树/";

    [MenuItem("宣纸帘/昼夜与大气/重新导入河湾树木")]
    public static void Reimport()
    {
        foreach (var file in new[] { Source, Lots })
        {
            AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(file);
            if (!source) throw new InvalidOperationException("无法导入 " + file);
            var foliage = source.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m.name.StartsWith("Town_", StringComparison.Ordinal) &&
                            m.name.EndsWith("_Leaves", StringComparison.Ordinal) && m.sharedMesh).ToArray();
            Debug.Log($"{file} imported. Foliage batches {foliage.Length}, vertices {foliage.Sum(m => (long)m.sharedMesh.vertexCount)}.");
        }
    }

    // A clean batch process owns the scene and camera. Never replace a user's open scene.
    public static void ImportAndCapture() => Capture(false);
    public static void CaptureMeadow() => Capture(true);

    internal static void RenderMeadow(Camera camera, string prefix)
    {
        void Meadow(string key, Vector3 target, float distance, float pitch, float yaw)
        {
            var q = Quaternion.Euler(pitch, yaw, 0);
            camera.transform.SetPositionAndRotation(target - q * Vector3.forward * distance, q);
            PrintStyleValidation.Render(camera, prefix + key + ".png");
        }
        Meadow("trail", new Vector3(-68.8f,.28f,29.35f), 5.4f,39,-16);
        Meadow("flowers", new Vector3(-66.72f,.29f,29.77f), 3.75f,40,1);
        Meadow("garden", new Vector3(-69.4f,.29f,44.32f), 4.1f,37,2);
        Meadow("shade", new Vector3(-71.75f,.29f,41.22f), 4.5f,39,15);
        Meadow("orchard", new Vector3(-62.8f,2.19f,25.2f), 9.4f,21,-32);
        Meadow("bank", new Vector3(-50.1f,1.58f,20.27f), 5.3f,34,0);
    }

    static void Capture(bool meadow)
    {
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("请在带图形设备的 Unity 批处理模式导出。");
        if (!meadow) Reimport();
        const string grassDir = "Logs/BambooHarvest/CwxStoneGarden/";
        Directory.CreateDirectory(meadow ? grassDir : Output);
        var scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        var roots = scene.GetRootGameObjects();
        var camera = roots.SelectMany(o => o.GetComponentsInChildren<Camera>())
            .First(c => c.CompareTag("MainCamera") && c.enabled);
        foreach (var root in roots)
        {
            foreach (var canvas in root.GetComponentsInChildren<Canvas>()) canvas.enabled = false;
            foreach (var text in root.GetComponentsInChildren<TextMesh>())
                if (text.TryGetComponent<Renderer>(out var ink)) ink.enabled = false;
        }
        const int width = 1280, height = 720;
        var asyncShaders = ShaderUtil.allowAsyncCompilation;
        var previous = RenderTexture.active;
        RenderTexture large = null, image = null;
        Texture2D readable = null;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            PrintStyleRuntime.Initialize();
            using var rig = new VillageLighting(camera);
            camera.orthographic = false;
            camera.aspect = 16f / 9;
            camera.fieldOfView = 44;
            camera.nearClipPlane = .15f;
            camera.farClipPlane = 600;
            rig.Apply(11);
            if (meadow)
            {
                RenderMeadow(camera, grassDir + "meadow-final-");
                return;
            }
            // Sample at twice the final resolution for clean cutout edges in stills.
            large = RenderTexture.GetTemporary(width * 2, height * 2, 24, RenderTextureFormat.ARGB32);
            large.filterMode = FilterMode.Bilinear;
            image = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            readable = new Texture2D(width, height, TextureFormat.RGB24, false);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = large };
            void Shot(string label, Vector3 target, float distance, float pitch, float yaw)
            {
                var q = Quaternion.Euler(pitch, yaw, 0);
                camera.transform.SetPositionAndRotation(target - q * Vector3.forward * distance, q);
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderPipeline.SubmitRenderRequest(camera, request);
                Graphics.Blit(large, image);
                RenderTexture.active = image;
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = previous;
                File.WriteAllBytes(Output + "Unity-" + label + ".png", readable.EncodeToPNG());
            }
            Shot("村口", new Vector3(7.6f, 3.2f, 59), 21, 34, 0);
            Shot("河岸", new Vector3(-50.6f, 3.72f, 24.85f), 10.25f, 19, -20);
            Shot("街巷", new Vector3(-27.1f, 4.52f, 24), 8.6f, 23, -15);
            Shot("小径", new Vector3(-48.12f, 3.62f, 26), 8.45f, 13, -53);
            Shot("林边", new Vector3(-62.8f, 2.19f, 25.2f), 9.4f, 21, -32);
            Shot("花树", new Vector3(-52.95f, 3.89f, 23.7f), 8.85f, 18, 34);
            Shot("庭院", new Vector3(-44.07f, 5.22f, 1.94f), 9.55f, 25, 20);
        }
        finally
        {
            RenderTexture.active = previous;
            if (readable) UnityEngine.Object.DestroyImmediate(readable);
            if (image) RenderTexture.ReleaseTemporary(image);
            if (large) RenderTexture.ReleaseTemporary(large);
            PrintStyleRuntime.Shutdown();
            ShaderUtil.allowAsyncCompilation = asyncShaders;
        }
    }
}
