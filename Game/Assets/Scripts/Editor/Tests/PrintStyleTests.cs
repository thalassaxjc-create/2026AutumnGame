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
    public void TextureStrengthFadesColorWithoutFillingAlphaCutouts()
    {
        Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var material = new Material(Shader.Find(PrintStyleSettings.ShaderName));
        var otherMaterial = new Material(material);
        var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false, true);
        var target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
        var previousTarget = RenderTexture.active;
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            Assert.That(material.GetFloat("_BaseMapStrength"), Is.EqualTo(1f));
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.5f);
            new PrintStyleShaderGUI().ValidateMaterial(material);
            Assert.That(material.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
            texture.filterMode = FilterMode.Point;
            texture.SetPixels(new[] { new Color(0.15f, 0.15f, 0.15f, 0), new Color(0.15f, 0.15f, 0.15f, 1) });
            texture.Apply();
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(quad, scene);
            quad.transform.localScale = new Vector3(2, 2, 1);
            quad.layer = 31;
            quad.GetComponent<Renderer>().sharedMaterial = material;
            var cameraObject = new GameObject("TextureStrengthProbe", typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.aspect = 1;
            camera.transform.position = new Vector3(0, 0, -2);
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            target.Create();
            var values = new float[3];
            var strengths = new[] { 0f, 0.25f, 1f };
            for (int i = 0; i < strengths.Length; i++)
            {
                material.SetFloat("_BaseMapStrength", strengths[i]);
                // Isolate this GPU probe from the game's global palette callback.
                PrintStyleRuntime.Shutdown();
                Shader.SetGlobalVector("_PrintControls", new Vector4(1, 1, 5, 0));
                Shader.SetGlobalVector("_PrintLighting", new Vector4(0.42f, 0.045f, 1, 0));
                Shader.SetGlobalVector("_PrintSurface", Vector4.zero);
                Shader.SetGlobalVector("_PrintLightTint", Vector4.one);
                Shader.SetGlobalVector("_PrintShadowTint", Vector4.one);
                Shader.SetGlobalFloat("_PrintNormalDetail", 1);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                pixels.Apply();
                values[i] = pixels.GetPixel(48, 32).r;
                Assert.That(pixels.GetPixel(16, 32).grayscale, Is.LessThan(0.01f), "Alpha hole must stay open even at strength zero.");
            }
            Assert.That(values[0], Is.GreaterThan(values[1] + 0.05f), "Zero strength must approach the solid tint.");
            Assert.That(values[1], Is.GreaterThan(values[2] + 0.05f), "Quarter strength must fade the texture.");
            Assert.That(otherMaterial.GetFloat("_BaseMapStrength"), Is.EqualTo(1f), "Materials must be independent.");
            Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(otherMaterial);
            Object.DestroyImmediate(material);
            ShaderUtil.allowAsyncCompilation = asynchronous;
            PrintStyleRuntime.Initialize();
        }
    }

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
            CollectionAssert.Contains(new[] { "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit", "GuiLian/Riverside Matte", "GuiLian/Riverside Stone",
                PrintStyleSettings.ShaderName }, entry.original.shader.name, entry.target.name);
            Assert.That(AssetDatabase.IsSubAsset(entry.original), Is.True);
            Assert.That(entry.original, Is.Not.SameAs(entry.target));
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material.shader.name == PrintStyleSettings.ShaderName ||
                material.shader.name == SoftIllustrationSettings.ShaderName)
            {
                if (backups.entries.Any(entry => entry.target == material)) continue;
                // Baked copies must still refer to a backed-up source and carry their own AO.
                Assert.IsTrue(path.StartsWith("Assets/NPRBakes/"), path);
                var source = backups.entries.Select(entry => entry.target).FirstOrDefault(original =>
                    path.EndsWith("_" + System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(original))) &&
                    original.shader == material.shader && original.GetTexture("_BaseMap") == material.GetTexture("_BaseMap"));
                Assert.IsNotNull(source, path);
                Assert.IsTrue(material.GetTexture("_TradeModelAO") || material.GetTexture("_NPRWorldMask"), path);
            }
        }
    }

    [Test]
    public void BothStylesPreserveCourtyardAtlasAndForestTransparency()
    {
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(PrintStyleSetup.BackupPath);
        var styles = AssetDatabase.LoadAssetAtPath<RenderStyleLibrary>("Assets/Editor/Rendering/RenderStyleLibrary.asset");
        foreach (var path in new[] { "Assets/Art/Riverside/CourtyardStone.mat", "Assets/Art/NatureBamboo/ForestSoil.mat" })
        {
            var target = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.That(target, Is.Not.Null, path);
            var original = backups.entries.Single(e => e.target == target).original;
            var entry = styles.entries.Single(e => e.target == target);
            Assert.That(entry.print.shader.name, Is.EqualTo(PrintStyleSettings.ShaderName));
            Assert.That(entry.soft.shader.name, Is.EqualTo(SoftIllustrationSettings.ShaderName));
            foreach (var mat in new[] { entry.print, entry.soft })
            {
                if (path.EndsWith("CourtyardStone.mat"))
                {
                    Assert.That(original.shader.name, Is.EqualTo("GuiLian/Riverside Stone"));
                    Assert.That(mat.IsKeywordEnabled("_PRINT_VERTEX_COLOR"), Is.True);
                    Assert.That(mat.GetTexture("_LightMap"), Is.Not.Null);
                    Assert.That(mat.GetTexture("_LightMap"), Is.SameAs(original.GetTexture("_LightMap")));
                    Assert.That(mat.GetVector("_Plot"), Is.EqualTo(original.GetVector("_Plot")));
                }
                else
                {
                    Assert.That(original.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
                    Assert.That(mat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), Is.True);
                    Assert.That(mat.GetFloat("_ZWrite"), Is.Zero);
                    Assert.That(mat.renderQueue, Is.EqualTo(original.renderQueue));
                    Assert.That(mat.GetTexture("_BaseMap"), Is.SameAs(original.GetTexture("_BaseMap")));
                    Assert.That(mat.GetTexture("_BumpMap"), Is.SameAs(original.GetTexture("_BumpMap")));
                }
            }
        }
    }
}
