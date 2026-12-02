using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public sealed class PrintStyleTests
{
    [Test]
    public void ShaderHasRequiredPassesAndNoImportErrors()
    {
        Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "GPU pass verification needs a graphics device.");
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(PrintStyleSetup.ShaderPath);
        Assert.That(shader, Is.Not.Null);
        Assert.That(ShaderUtil.ShaderHasError(shader), Is.False,
            string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(message => message.message)));
        var material = new Material(shader);
        var cameraObject = new GameObject("PrintStyle_PassProbe", typeof(Camera));
        var target = new RenderTexture(16, 16, 24);
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 0;
            target.Create();
            // EditMode tests that just exited Play Mode may leave the active SRP uninitialized.
            // Establish the real URP context before querying its eligible SubShader/pass list.
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            foreach (string pass in new[] { "ForwardLit", "ShadowCaster", "DepthOnly", "DepthNormals", "Meta", "MotionVectors" })
                Assert.That(material.FindPass(pass), Is.GreaterThanOrEqualTo(0), pass);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asynchronous;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void ConversionRoundTripPreservesTextureTintUVAlphaAndQueue()
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var texture = new Texture2D(2, 2);
        try
        {
            Color tint = new Color(0.2f, 0.8f, 0.4f, 0.7f);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", tint);
            material.SetTextureScale("_BaseMap", new Vector2(2, 3));
            material.SetTextureOffset("_BaseMap", new Vector2(0.1f, 0.3f));
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.42f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetShaderPassEnabled("MotionVectors", false);
            material.renderQueue = 2450;
            Shader original = material.shader;
            Assert.That(PrintStyleSetup.CanConvert(material), Is.True);
            for (int i = 0; i < 10; i++)
            {
                PrintStyleSetup.SwitchShader(material, Shader.Find(PrintStyleSettings.ShaderName));
                Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(texture));
                // Unity's linear/sRGB material accessor can round by a few float ULPs.
                Assert.That(Vector4.Distance(material.color, tint), Is.LessThan(0.00001f));
                Assert.That(material.GetTextureScale("_BaseMap"), Is.EqualTo(new Vector2(2, 3)));
                Assert.That(material.GetTextureOffset("_BaseMap"), Is.EqualTo(new Vector2(0.1f, 0.3f)));
                Assert.That(material.GetFloat("_Cutoff"), Is.EqualTo(0.42f));
                Assert.That(material.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
                Assert.That(material.renderQueue, Is.EqualTo(2450));
                Assert.That(material.GetShaderPassEnabled("MotionVectors"), Is.False);
                PrintStyleSetup.SwitchShader(material, original);
            }
        }
        finally { Object.DestroyImmediate(material); Object.DestroyImmediate(texture); }
    }

    [Test]
    public void ConversionExcludesTransparentAndUIShaders()
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        try
        {
            material.SetFloat("_Surface", 1);
            Assert.That(PrintStyleSetup.CanConvert(material), Is.False);
            material.shader = Shader.Find("UI/Default");
            Assert.That(PrintStyleSetup.CanConvert(material), Is.False);
        }
        finally { Object.DestroyImmediate(material); }
    }

    [Test]
    public void RepeatedGlobalUpdatesDoNotGrowNativeResources()
    {
        var settings = ScriptableObject.CreateInstance<PrintStyleSettings>();
        try
        {
            settings.ApplyGlobals();
            int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int textures = Resources.FindObjectsOfTypeAll<Texture>().Length;
            int fonts = Resources.FindObjectsOfTypeAll<Font>().Length;
            for (int i = 0; i < 10000; i++) settings.ApplyGlobals();
            Assert.That(Resources.FindObjectsOfTypeAll<Material>().Length, Is.EqualTo(materials));
            Assert.That(Resources.FindObjectsOfTypeAll<Texture>().Length, Is.EqualTo(textures));
            Assert.That(Resources.FindObjectsOfTypeAll<Font>().Length, Is.EqualTo(fonts));
        }
        finally { Object.DestroyImmediate(settings); PrintStyleRuntime.Initialize(); }
    }

    [Test]
    public void RepeatedInitializationAndShutdownAreIdempotent()
    {
        PrintStyleRuntime.Initialize();
        int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
        int textures = Resources.FindObjectsOfTypeAll<Texture>().Length;
        try
        {
            for (int i = 0; i < 100; i++)
            {
                PrintStyleRuntime.Initialize();
                PrintStyleRuntime.Shutdown();
                Assert.That(Shader.GetGlobalVector("_PrintControls").x, Is.Zero);
            }
            Assert.That(Resources.FindObjectsOfTypeAll<Material>().Length, Is.EqualTo(materials));
            Assert.That(Resources.FindObjectsOfTypeAll<Texture>().Length, Is.EqualTo(textures));
        }
        finally { PrintStyleRuntime.Initialize(); }
    }

    [Test]
    public void EveryConvertedMaterialHasOriginalBackup()
    {
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(PrintStyleSetup.BackupPath);
        Assert.That(backups, Is.Not.Null);
        Assert.That(backups.entries.Count, Is.GreaterThan(0));
        Assert.That(backups.entries.Select(entry => entry.target).Distinct().Count(), Is.EqualTo(backups.entries.Count));
        foreach (var entry in backups.entries)
        {
            Assert.That(entry.target, Is.Not.Null);
            Assert.That(entry.original, Is.Not.Null);
            Assert.That(entry.original.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
            Assert.That(AssetDatabase.IsSubAsset(entry.original), Is.True);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material.shader.name == PrintStyleSettings.ShaderName)
                Assert.That(backups.entries.Any(entry => entry.target == material), Is.True, path);
        }
    }
}
