using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NprBakeKit
{
    public sealed class ArtMaskTests
    {
        [Test]
        public void SweepsUseWorldDistanceAndOneOpacityPerStroke()
        {
            const int w = 32, h = 16;
            var image = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            var original = new byte[w*h];
            var coverage = new byte[w*h];
            ArtMaskStroke Pen(int channel, byte target, float intensity) =>
                new ArtMaskStroke(w, h, new Rect(-16, -8, w, h), channel, target, 3, intensity, .8f, original, coverage);
            try
            {
                var pixels = image.GetPixelData<Color32>(0);
                for (int i = 0; i < pixels.Length; ++i) pixels[i] = new Color32(128, 128, 53, 200);
                var start = new Vector2(-11.5f, .5f);
                var end = new Vector2(11.5f, .5f);
                var dark = Pen(0, 0, .5f);
                Assert.IsTrue(dark.Sweep(image, start, end));
                Assert.IsFalse(dark.Sweep(image, end, start));
                pixels = image.GetPixelData<Color32>(0);
                for (int x = 4; x <= 27; ++x) Assert.That(pixels[w*8+x].r, Is.EqualTo(64));
                Assert.That(pixels[w*10+16].r, Is.InRange(65, 127));
                Assert.That(pixels[w*11+16].r, Is.EqualTo(128));
                Assert.IsFalse(dark.Sweep(image, new Vector2(-30, 0), new Vector2(-25, 0)));
                Pen(1, 255, 1).Sweep(image, end, end);
                Assert.AreEqual(new Color32(64, 255, 53, 200), image.GetPixelData<Color32>(0)[w*8+27]);
                Pen(0, 128, 1).Sweep(image, end, end);
                Assert.AreEqual(new Color32(128, 255, 53, 200), image.GetPixelData<Color32>(0)[w*8+27]);
                Pen(0, 255, 1).Sweep(image, start, start);
                Pen(1, 0, 1).Sweep(image, start, start);
                Assert.AreEqual(new Color32(255, 0, 53, 200), image.GetPixelData<Color32>(0)[w*8+4]);
            }
            finally { Object.DestroyImmediate(image); }
        }

        [Test]
        public void MaskSurvivesSaveUndoRedoAndRuntimeDecode()
        {
            var mask = ScriptableObject.CreateInstance<WorldArtMask>();
            Texture2D image = null, restored = null, play = null;
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/ArtMaskUndoTest.asset");
            try
            {
                AssetDatabase.CreateAsset(mask, path);
                Assert.IsNull(mask.Decode(false));
                image = mask.Decode(true);
                var data = image.GetPixelData<Color32>(0);
                Assert.AreEqual(new Color32(128, 128, 128, 255), data[102]);
                var sample = new Color32(201, 8, 128, 255);
                data[102] = sample;
                image.Apply(false);
                ArtMaskPreview.Commit(mask, image);
                Assert.That(EditorUtility.IsDirty(mask), Is.False);
                Undo.PerformUndo();
                Assert.That(mask.HasPaint, Is.False);
                Undo.PerformRedo();
                Assert.That(mask.HasPaint, Is.True);
                restored = mask.Decode(true);
                Assert.AreEqual(sample, restored.GetPixelData<Color32>(0)[102]);
                Assert.IsFalse(restored.isDataSRGB);
                play = mask.Decode(false);
                Assert.IsFalse(play.isReadable);
                Assert.IsFalse(play.isDataSRGB);
            }
            finally
            {
                if (mask) Undo.ClearUndo(mask);
                if (image) Object.DestroyImmediate(image);
                if (restored) Object.DestroyImmediate(restored);
                if (play) Object.DestroyImmediate(play);
                if (AssetDatabase.Contains(mask)) AssetDatabase.DeleteAsset(path);
                else if (mask) Object.DestroyImmediate(mask);
            }
        }

        [TestCase("Game/Print Style Lit")]
        [TestCase("Game/Soft Illustration Lit")]
        [TestCase("Game/Riverside/Mossy Road")]
        public void ArtMaskModulatesDaylightOnGpu(string shaderName)
        {
            Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
            var shader = Shader.Find(shaderName);
            Assert.NotNull(shader);
            var scene = EditorSceneManager.NewPreviewScene();
            var mat = new Material(shader);
            var brush = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            var read = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            var target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var asyncBefore = ShaderUtil.allowAsyncCompilation;
            var previousMap = Shader.GetGlobalTexture("_VillageArtMask");
            float previousView = Shader.GetGlobalFloat("_VillageArtView");
            var previousUV = Shader.GetGlobalVector("_VillageArtUV");
            var air = Shader.GetGlobalVector("_VillageAir");
            var phase = Shader.GetGlobalVector("_VillageLightPhases");
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                SceneManager.MoveGameObjectToScene(quad, scene);
                quad.layer = 31;
                quad.GetComponent<Renderer>().sharedMaterial = mat;
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                mat.SetColor("_BaseColor", new Color(.55f, .55f, .55f));
                new PrintStyleShaderGUI().ValidateMaterial(mat);
                var light = new GameObject("ArtMask Sun", typeof(Light)).GetComponent<Light>();
                SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                light.type = LightType.Directional;
                light.cullingMask = 1 << quad.layer;
                var camera = new GameObject("ArtMask Camera", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.cullingMask = 1 << quad.layer;
                camera.transform.position = new Vector3(0, 0, -2);
                camera.orthographic = true;
                camera.aspect = 1;
                camera.orthographicSize = .6f;
                camera.enabled = camera.allowHDR = camera.allowMSAA = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                target.Create();
                PrintStyleRuntime.Shutdown();
                Shader.SetGlobalVector("_PrintControls", new Vector4(1, 1, 5, 0));
                Shader.SetGlobalVector("_PrintLighting", new Vector4(.42f, .05f, 1, 0));
                Shader.SetGlobalVector("_PrintSurface", Vector4.zero);
                Shader.SetGlobalFloat("_PrintNormalDetail", 1);
                Shader.SetGlobalVector("_PrintLightTint", Vector4.one);
                Shader.SetGlobalVector("_SoftLighting", new Vector4(.42f, .05f, 1, 1));
                Shader.SetGlobalVector("_SoftPalette", new Vector4(1, 0, 1, 0));
                Shader.SetGlobalVector("_SoftLightTint", Vector4.one);
                Shader.SetGlobalVector("_VillageAir", Vector4.zero);
                Shader.SetGlobalVector("_VillageLightPhases", Vector4.zero);

                Color Sample(byte r, byte g, bool enabled = true, bool offMap = false, int view = 1)
                {
                    var data = brush.GetPixelData<Color32>(0);
                    data[0] = new Color32(r, g, 128, 255);
                    brush.Apply(false);
                    WorldArtMask.Bind(enabled ? brush : null, view);
                    if (offMap) Shader.SetGlobalVector("_VillageArtUV", new Vector4(100, 100, 1, 1));
                    RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                    read.Apply();
                    RenderTexture.active = previous;
                    return read.GetPixel(32, 32);
                }

                // The first draw can still be compiling variants after a script reload.
                Sample(0, 0, false);
                var reference = Sample(0, 0, false);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
                Assert.That(reference.r, Is.InRange(.08f, .86f));
                Assert.That(Sample(128, 128).r, Is.EqualTo(reference.r).Within(.005f));
                Assert.That(Sample(0, 0, true, true).r, Is.EqualTo(reference.r).Within(.005f));
                var dark = Sample(0, 128);
                Assert.Less(dark.r, reference.r - .025f);
                Assert.Greater(Sample(255, 128).r, reference.r + .025f);
                var warm = Sample(128, 255);
                var cool = Sample(128, 0);
                Assert.Greater(warm.r, cool.r + .01f);
                Assert.Less(warm.b, cool.b - .01f);
                Assert.Less(Sample(0, 255, view: 2).r, .03f);
                Assert.Greater(Sample(0, 255, view: 3).r, .9f);
                var gray = Sample(128, 255, view: 4);
                Assert.That(gray.r, Is.EqualTo(gray.b).Within(.01f));
                Assert.Greater(gray.r, Sample(0, 255, view: 4).r + .02f);
                Shader.SetGlobalVector("_VillageAir", new Vector4(0, 0, 0, 1));
                Assert.Greater(Sample(0, 128).r, dark.r + .01f);
            }
            finally
            {
                Shader.SetGlobalTexture("_VillageArtMask", previousMap);
                Shader.SetGlobalVector("_VillageArtUV", previousUV);
                Shader.SetGlobalFloat("_VillageArtView", previousView);
                Shader.SetGlobalVector("_VillageAir", air);
                Shader.SetGlobalVector("_VillageLightPhases", phase);
                RenderTexture.active = previous;
                EditorSceneManager.ClosePreviewScene(scene);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(mat);
                Object.DestroyImmediate(read);
                Object.DestroyImmediate(brush);
                ShaderUtil.allowAsyncCompilation = asyncBefore;
                PrintStyleRuntime.Initialize();
            }
        }
    }
}
