using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CurtainVillageArt
{
    public static class VillageArtSetup
    {
        internal const string Evidence = "Logs/EnvironmentArt";

        [MenuItem("宣纸帘/历史白盒（已停用）/应用村镇场景改造")]
        public static void Apply()
        {
            LegacySceneToolSafety.RejectProductionSceneRewrite();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在 Edit Mode 应用场景改造。");

            string[] names = { "WorldScene", "WorkshopScene", "HomeScene" };
            foreach (string name in names)
            {
                Scene open = SceneManager.GetSceneByName(name);
                if (open.IsValid() && open.isDirty)
                    throw new InvalidOperationException($"{name} 有未保存的改动。");
            }

            Directory.CreateDirectory(Evidence);
            Directory.CreateDirectory(Evidence + "/Original");
            var palette = new VillagePalette();
            Scene previous = SceneManager.GetActiveScene();
            using var report = new StreamWriter(Evidence + "/build.txt", false);
            try
            {
                foreach (string name in names)
                {
                    string path = $"Assets/Scenes/{name}.unity";
                    string backup = $"{Evidence}/Original/{name}.unity";
                    if (!File.Exists(backup)) File.Copy(path, backup);
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                    if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    SceneManager.SetActiveScene(scene);
                    try
                    {
                        var art = new VillageSceneArt(scene, palette);
                        if (!art.HasArt) VillageArtPreview.Capture(scene, "before", report);
                        art.Begin();
                        switch (name)
                        {
                            case "WorldScene": VillageOutdoorArt.Build(art); break;
                            case "WorkshopScene": VillageIndoorArt.Workshop(art); break;
                            case "HomeScene": VillageIndoorArt.Home(art); break;
                        }
                        art.FinishScene(report);
                        EditorSceneManager.MarkSceneDirty(scene);
                        if (!EditorSceneManager.SaveScene(scene))
                            throw new IOException($"无法保存 {path}。");
                        VillageArtPreview.Capture(scene, "after", report);
                    }
                    finally
                    {
                        if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("宣纸帘村镇美术已保存到三个场景。");
        }
    }

    sealed class VillageSceneArt
    {
        const string RootName = "村镇美术";
        readonly Scene scene;
        readonly VillagePalette palette;
        readonly Dictionary<string, Transform> objects = new();
        Transform root;

        public VillageSceneArt(Scene scene, VillagePalette palette)
        {
            this.scene = scene;
            this.palette = palette;
            foreach (GameObject obj in scene.GetRootGameObjects())
                foreach (Transform child in obj.GetComponentsInChildren<Transform>(true))
                    objects.TryAdd(child.name, child);
        }

        public Transform Find(string name) => objects.TryGetValue(name, out Transform item) ? item : null;
        public Vector3 Position(string name, Vector3 fallback) => Find(name) is { } item ? item.position : fallback;
        public bool HasArt => Find(RootName) != null;

        public void Begin()
        {
            if (Find(RootName) is { } previous) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            root = new GameObject(RootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        }

        public void ReuseRoot() => root = Find(RootName) ??
            throw new InvalidOperationException($"{scene.name} 缺少村镇美术根节点。");

        public Transform Group(string name, Transform parent = null)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent != null ? parent : root, false);
            return item.transform;
        }

        public Transform Model(string name, Action<VillageMesh> draw, bool shadow = true, Transform parent = null)
        {
            var builder = new VillageMesh();
            draw(builder);
            string path = $"{VillagePalette.AssetFolder}/Geometry/{scene.name}-{name}.asset";
            Mesh asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool needsAsset = asset == null;
            if (needsAsset) asset = new Mesh { name = name };
            Material[] materials = builder.Populate(asset, palette);
            if (needsAsset) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            Transform model = (parent != null ? parent : root).Find(name) ?? Group(name, parent);
            var filter = model.GetComponent<MeshFilter>() ?? model.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = asset;
            var renderer = model.GetComponent<MeshRenderer>() ?? model.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(model.gameObject, StaticEditorFlags.BatchingStatic);
            return model;
        }

        public void Refinish(Transform item, Finish finish)
        {
            if (item != null && item.TryGetComponent(out MeshRenderer renderer))
            {
                renderer.sharedMaterial = palette[finish];
                EditorUtility.SetDirty(renderer);
            }
        }

        public void RefinishTree(Transform item, Finish finish)
        {
            if (item == null) return;
            foreach (MeshRenderer renderer in item.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = palette[finish];
        }

        public void Hide(Transform item, bool descendants = false)
        {
            if (item == null) return;
            Renderer[] renderers = descendants ? item.GetComponentsInChildren<Renderer>(true) : item.GetComponents<Renderer>();
            foreach (Renderer renderer in renderers) renderer.enabled = false;
        }

        public void Block(Transform parent, Vector3 center, Vector3 size)
        {
            var bounds = parent.GetComponent<BoxCollider>() ?? parent.gameObject.AddComponent<BoxCollider>();
            bounds.center = parent.InverseTransformPoint(center);
            bounds.size = size;
        }

        public void Lantern(string name, Vector3 position, VillageMarketDialogue vendor)
        {
            Transform lantern = Group(name);
            Model("夜市灯笼", m =>
            {
                m.Beam(Finish.DarkWood, position + Vector3.up * .23f, position + Vector3.up * .74f, .055f, .055f);
                m.Blob(Finish.Canvas, position, new Vector3(.43f, .55f, .43f), 10);
                m.Box(Finish.DarkWood, position + Vector3.up * .24f, new Vector3(.31f, .06f, .31f));
                m.Box(Finish.DarkWood, position - Vector3.up * .25f, new Vector3(.29f, .06f, .29f));
            }, true, lantern);
            Transform glow = Model("夜市灯光", m => m.Blob(Finish.Ember, position,
                new Vector3(.451f, .55f, .451f), 10), false, lantern);
            Transform light = Group("暖灯", glow);
            light.position = position - Vector3.up * .18f;
            var bulb = light.gameObject.AddComponent<Light>();
            bulb.type = LightType.Point;
            bulb.color = new Color(1f, .63f, .28f);
            bulb.intensity = 3.1f;
            bulb.range = 6.2f;
            bulb.shadows = LightShadows.None;
            lantern.gameObject.AddComponent<VillageNightLantern>().Configure(vendor, glow.gameObject);
        }

        public void Light(bool outdoors)
        {
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(outdoors ? 43 : 48, outdoors ? -34 : -37, 0);
                sun.color = outdoors ? new Color(1, .94f, .84f) : new Color(1, .92f, .82f);
                sun.intensity = outdoors ? 1.18f : .93f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = .75f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.54f, .58f, .60f);
            RenderSettings.ambientEquatorColor = new Color(.43f, .42f, .39f);
            RenderSettings.ambientGroundColor = new Color(.31f, .32f, .29f);
            RenderSettings.fog = outdoors;
            if (outdoors)
            {
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(.69f, .76f, .76f);
                RenderSettings.fogStartDistance = 53f;
                RenderSettings.fogEndDistance = 154f;
            }
        }

        public void FinishScene(TextWriter output)
        {
            MeshFilter[] meshes = root.GetComponentsInChildren<MeshFilter>(true);
            ulong triangles = 0;
            foreach (var mesh in meshes)
            {
                if (mesh.sharedMesh == null)
                    throw new InvalidDataException($"{mesh.name} 缺少美术网格。");
                for (int i = 0; i < mesh.sharedMesh.subMeshCount; i++)
                    triangles += mesh.sharedMesh.GetIndexCount(i) / 3;
            }
            output.WriteLine($"{scene.name}: {meshes.Length} art groups, {triangles:N0} art triangles");
            output.Flush();
        }
    }

    static class VillageArtPreview
    {
        public static void Capture(Scene scene, string stage, TextWriter report)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Dictionary<string, Vector3> shots = scene.name switch
            {
                "WorldScene" => new()
                {
                    ["gate"] = new(72, 1, 70),
                    ["bridge"] = new(57, 1, 48),
                    ["market"] = new(13, 1, 43),
                    ["courtyard"] = new(31, 1, -31),
                    ["workshop-outside"] = new(-39, 1, -5),
                    ["bamboo"] = new(-82, 1, 36)
                },
                "WorkshopScene" => new() { ["loom"] = new(-8, 1, -3), ["stations"] = new(3, 1, -2) },
                _ => new() { ["living"] = new(0, 1, -4), ["bedroom"] = new(-2, 1, -13) }
            };
            Camera source = scene.GetRootGameObjects().Select(go => go.GetComponent<Camera>()).FirstOrDefault(c => c);
            if (source == null) return;

            var preview = new GameObject("场景美术预览") { hideFlags = HideFlags.HideAndDontSave };
            var camera = preview.AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.enabled = false;
            camera.scene = scene;
            ulong previousMask = EditorSceneManager.GetSceneCullingMask(scene);
            ulong previewMask = EditorSceneManager.CalculateAvailableSceneCullingMask();
            EditorSceneManager.SetSceneCullingMask(scene, previewMask);
            camera.overrideSceneCullingMask = previewMask;
            camera.aspect = 1920f / 1080f;
            var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                foreach (var shot in shots)
                {
                    Vector3 cameraPosition = shot.Value + new Vector3(0, 19.7f, -22);
                    Vector3 targetPosition = shot.Value + new Vector3(0, 1.2f, 4.4f);
                    camera.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(targetPosition - cameraPosition));
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes($"{VillageArtSetup.Evidence}/{stage}-{shot.Key}.png", pixels.EncodeToPNG());
                }
            }
            catch (Exception error)
            {
                report.WriteLine($"Capture {scene.name} {stage}: {error.Message}");
            }
            finally
            {
                EditorSceneManager.SetSceneCullingMask(scene, previousMask);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(preview);
            }
        }
    }
}




