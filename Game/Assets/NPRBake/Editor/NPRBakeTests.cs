using System.Collections.Generic;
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
    public sealed class NPRBakeTests
    {
        [Test]
        public void WorldMaskSeparatesSkyContactAndInvalidGround()
        {
            var floor = new Rays.Tree(new List<Rays.Tri> {
                new(new Vector3(0,0,0), new Vector3(0,0,4), new Vector3(8,0,0))
            });
            var roof = new Rays.Tree(new List<Rays.Tri> {
                new(new Vector3(-1,0.6f,-1), new Vector3(3,0.6f,-1), new Vector3(-1,0.6f,3)),
                new(new Vector3(-1,0.6f,3), new Vector3(3,0.6f,-1), new Vector3(3,0.6f,3))
            });
            var px = Rays.World(floor,roof,8,4,64,10,1,.01f);
            Assert.That(px[0].r, Is.LessThan(90));
            Assert.That(px[0].g, Is.GreaterThan(px[0].r));
            Assert.That(px[0].b, Is.EqualTo(255));
            Assert.That(px[6].r, Is.GreaterThan(225));
            Assert.That(px[31], Is.EqualTo(new Color32(255,255,0,255)));
        }

        [Test]
        public void VertexBakeKeepsOriginalPaintAndSourceMesh()
        {
            var m = new Mesh();
            try
            {
                m.vertices = new[] { new Vector3(-1,0,-1), Vector3.forward, new Vector3(1,0,-1),
                    Vector3.zero, new Vector3(-1,.1f,-1), new Vector3(0,.1f,1), new Vector3(1,.1f,-1) };
                m.triangles = new[] {0,1,3, 1,2,3, 2,0,3, 4,5,6};
                m.RecalculateNormals();
                var paint = new Color(.3f,.4f,.5f,.8f);
                var src = new Color[7];
                System.Array.Fill(src,paint);
                m.colors = src;
                var baked = Rays.Model(m,32,.25f,3);
                Assert.That(m.colors[3], Is.EqualTo(paint));
                Assert.That(baked[3].a, Is.LessThan(.65f));
                Assert.That(baked[4].a, Is.GreaterThan(.97f));
                for(int c=0;c<3;c++) Assert.That(baked[3][c], Is.EqualTo(paint[c]));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [TestCase("Game/Print Style Lit",true)]
        [TestCase("Game/Soft Illustration Lit",true)]
        [TestCase("Game/Print Style Lit",false)]
        [TestCase("Game/Soft Illustration Lit",false)]
        [TestCase("Game/Riverside/Mossy Road",false)]
        public void ForwardPassOptInUsesAOAndKeepsOffMapPixels(string shaderName, bool vertex)
        {
            Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
            var shader = Shader.Find(shaderName);
            Assert.That(shader, Is.Not.Null);
            var scene = EditorSceneManager.NewPreviewScene();
            var mat = new Material(shader);
            var mask = new Texture2D(1,1,TextureFormat.RGBA32,false,true);
            const int size = 64;
            var pixels = new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            var rt = new RenderTexture(size,size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var oldTarget = RenderTexture.active;
            var oldAsync = ShaderUtil.allowAsyncCompilation;
            var oldAO = Shader.GetGlobalFloat("_VillageAOStrength");
            var oldArt = Shader.GetGlobalFloat("_VillageArtView");
            Mesh copy = null;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Assert.That(mat.GetVector("_NPRMapRect"),Is.EqualTo(Vector4.zero));
                Assert.That(mat.GetFloat("_NPRTintStrength"),Is.Zero);
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                SceneManager.MoveGameObjectToScene(quad,scene);
                var filter = quad.GetComponent<MeshFilter>();
                copy = Object.Instantiate(filter.sharedMesh);
                var colors = new Color[copy.vertexCount];
                System.Array.Fill(colors,new Color(1,1,1,.1f));
                copy.colors = colors;
                filter.sharedMesh = copy;
                quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
                quad.layer=31;
                mat.SetTexture("_BaseMap",Texture2D.whiteTexture);
                mat.SetColor("_BaseColor",new Color(.78f,.78f,.78f,1));
                var sun = new GameObject("NPRBakeTestSun",typeof(Light));
                SceneManager.MoveGameObjectToScene(sun,scene);
                sun.GetComponent<Light>().type = LightType.Directional;
                sun.GetComponent<Light>().cullingMask = 1 << quad.layer;
                var go = new GameObject("NPRBakeTestCamera",typeof(Camera),typeof(UniversalAdditionalCameraData));
                SceneManager.MoveGameObjectToScene(go,scene);
                var camera=go.GetComponent<Camera>();
                camera.scene=scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.aspect=1;
                camera.enabled=false;
                camera.orthographic=true;
                camera.orthographicSize=.6f;
                camera.cullingMask=1<<31;
                camera.transform.position = new Vector3(0,0,-2);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.allowMSAA=false;
                camera.allowHDR=false;
                rt.Create();
                mask.SetPixel(0,0,new Color(1,0,1,1));
                mask.Apply();
                var inspector = new PrintStyleShaderGUI();
                float Sample()
                {
                    inspector.ValidateMaterial(mat);
                    PrintStyleRuntime.Shutdown();
                    // Measure the material in isolation, even when the editor has a village preview open.
                    Shader.SetGlobalFloat("_VillageAOStrength",0);
                    Shader.SetGlobalFloat("_VillageArtView",0);
                    Shader.SetGlobalVector("_PrintControls",new Vector4(1,1,5,0));
                    Shader.SetGlobalVector("_PrintLighting",new Vector4(.42f,.05f,1,0));
                    Shader.SetGlobalVector("_PrintSurface",Vector4.zero);
                    Shader.SetGlobalFloat("_PrintNormalDetail",1);
                    Shader.SetGlobalVector("_PrintLightTint",Vector4.one);
                    Shader.SetGlobalVector("_PrintShadowTint",Vector4.one);
                    Shader.SetGlobalVector("_SoftLighting",new Vector4(.42f,.05f,1,1));
                    Shader.SetGlobalVector("_SoftPalette",new Vector4(1,0,1,0));
                    Shader.SetGlobalVector("_SoftLightTint",Vector4.one);
                    Shader.SetGlobalVector("_SoftShadowTint",Vector4.one);
                    RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});
                    RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,size,size),0,0);
                    pixels.Apply();
                    RenderTexture.active=oldTarget;
                    return pixels.GetPixel(size/2,size/2).r;
                }
                float reference = Sample();
                Assert.That(reference,Is.GreaterThan(.1f));
                if (vertex)
                {
                    Assert.That(mat.GetFloat("_NPRVertexAO"),Is.Zero);
                    mat.SetFloat("_NPRVertexAO",1);
                    mat.SetFloat("_NPRVertexChannel",3);
                    mat.SetFloat("_NPRVertexStrength",1);
                    var ao = Sample();
                    Assert.That(mat.IsKeywordEnabled("_NPR_VERTEX_AO"),Is.True);
                    Assert.That(ao,Is.LessThan(reference-.02f),"vertex AO");
                    mat.SetFloat("_PrintVertexColor",1);
                    Assert.That(Sample(),Is.LessThan(reference-.02f),"vertex palette + AO");
                    Assert.That(ShaderUtil.ShaderHasError(shader),Is.False);
                    return;
                }
                mat.SetTexture("_NPRWorldMask",mask);
                mat.SetFloat("_NPRContactStrength",1);
                mat.SetVector("_NPRMapRect",new Vector4(-1,-1,2,2));
                float plain = Sample();
                Assert.That(plain,Is.LessThan(reference-.02f),"ground contact");
                mat.SetColor("_NPRContactTint",new Color(.3f,.4f,.9f));
                mat.SetFloat("_NPRTintStrength",1);
                Assert.That(Sample(),Is.LessThan(plain-.01f),"tinted ground contact");
                var tinted = pixels.GetPixel(size/2,size/2);
                Assert.That(tinted.b,Is.GreaterThan(tinted.r+.02f),"blue contact tint");
                mat.SetFloat("_NPRTintStrength",0);
                Assert.That(Sample(),Is.EqualTo(plain).Within(.01f),"tint off preserves occlusion");
                mat.SetFloat("_NPRTintStrength",1);
                mat.SetFloat("_NPRContactStrength",0);
                Assert.That(Sample(),Is.EqualTo(reference).Within(.02f),"no contact");
                mat.SetFloat("_NPRContactStrength",1);
                // 60% coverage is below the narrow range's 64% cutoff, but has a
                // measurable colour contribution even on an 8-bit URP target.
                mask.SetPixel(0,0,new Color(1,.4f,1,1));
                mask.Apply();
                mat.SetFloat("_NPRTintRange",.36f);
                float narrow = Sample();
                mat.SetFloat("_NPRTintRange",1);
                Assert.That(Sample(),Is.LessThan(narrow-.01f),"wider tint includes partial coverage");
                mat.SetFloat("_NPRTintStrength",0);
                Assert.That(Sample(),Is.EqualTo(narrow).Within(.01f),"narrow tint preserves partial AO");
                mat.SetFloat("_NPRTintStrength",1);
                mask.SetPixel(0,0,new Color(0,0,0,1));
                mask.Apply();
                Assert.That(Sample(),Is.EqualTo(reference).Within(.02f),"invalid ground");
                mask.SetPixel(0,0,new Color(0,0,1,1));
                mask.Apply();
                mat.SetVector("_NPRMapRect",new Vector4(10,10,2,2));
                Assert.That(Sample(),Is.EqualTo(reference).Within(.02f),"off map");
                Assert.That(ShaderUtil.ShaderHasError(shader),Is.False);
            }
            finally
            {
                RenderTexture.active=oldTarget;
                EditorSceneManager.ClosePreviewScene(scene);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(mask);
                if(copy) Object.DestroyImmediate(copy);
                Object.DestroyImmediate(mat);
                ShaderUtil.allowAsyncCompilation=oldAsync;
                PrintStyleRuntime.Initialize();
                Shader.SetGlobalFloat("_VillageAOStrength",oldAO);
                Shader.SetGlobalFloat("_VillageArtView",oldArt);
            }
        }
    }
}
