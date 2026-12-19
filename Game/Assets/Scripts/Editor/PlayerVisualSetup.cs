using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Installs only the player's visual child; movement, camera and collision stay on Player.</summary>
public static class PlayerVisualSetup
{
    public const string ModelPath = "Assets/Art/Characters/Protagonist/AquaSprout_v009.fbx";
    public const string PrefabPath = "Assets/Art/Characters/Protagonist/ProtagonistVisual.prefab";
    public const string ControllerPath = "Assets/Art/Characters/Protagonist/Animations/ProtagonistLocomotion.controller";
    const string MaterialPath = "Assets/Art/Characters/Protagonist/AquaSprout_v009.mat";
    const string BaseMapPath = "Assets/Art/Characters/Protagonist/AquaSprout_v009_BaseColor.png";
    const string Evidence = "Logs/BambooHarvest/PlayerVisual";
    public static readonly string[] ScenePaths = { SceneTransitionState.WorkshopScenePath,
        SceneTransitionState.HomeScenePath, SceneTransitionState.WorldScenePath };

    [MenuItem("宣纸帘/配置主角人物外观")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止游戏再配置人物外观。");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("场景有未保存的编辑，请先保存再配置主角。");
        Directory.CreateDirectory(Evidence);
        foreach (string path in ScenePaths)
        {
            string backup = Evidence + "/before-" + Path.GetFileName(path);
            if (!File.Exists(backup)) File.Copy(path, backup);
        }
        GameObject prefab = BuildPrefab();
        foreach (string path in ScenePaths)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var players = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).ToArray();
                if (players.Length != 1) throw new InvalidOperationException(path + " 必须只有一个主角。");
                PlayerController player = players[0];
                Transform visual = player.transform.Find("ProtagonistVisual");
                if (visual == null)
                    visual = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform)).transform;
                visual.name = "ProtagonistVisual";
                CharacterController controller = player.GetComponent<CharacterController>();
                visual.localScale = Vector3.one * (controller.height / 2f);
                visual.localRotation = Quaternion.identity;
                visual.localPosition = controller.center - Vector3.up * controller.height * .5f;
                MeshRenderer capsule = player.GetComponent<MeshRenderer>();
                if (capsule != null) capsule.enabled = false;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 " + path);
            }
            finally { if (opened && !scene.isDirty) EditorSceneManager.CloseScene(scene, true); }
        }
        AssetDatabase.SaveAssets();
        CapturePreview(prefab);
        File.WriteAllText(Evidence + "/setup-result.txt", "Configured animated Humanoid in WorkshopScene, HomeScene and WorldScene.\nProtagonistLocomotion assigned; root motion disabled.\n");
        Debug.Log("[PlayerVisual] 三个场景的主角外观已保存，移动、交互和碰撞组件保持不变。");
    }

    static GameObject BuildPrefab()
    {
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new InvalidOperationException("主角 FBX 尚未导入。");
        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().SingleOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            throw new InvalidOperationException("主角 Humanoid Avatar 无效，请先检查骨骼映射；尚未替换场景外观。");
        Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(BaseMapPath);
        if (!color) throw new InvalidOperationException("缺少主角底色贴图 " + BaseMapPath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Characters/Protagonist/ProtagonistFallback.mat"));
            material.name = "AquaSprout_v009";
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", color);
            material.SetColor("_Color", Color.white);
            material.SetTexture("_MainTex", color);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        var root = new GameObject("ProtagonistVisual");
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            var locomotion = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (locomotion == null) throw new InvalidOperationException("缺少主角移动动画控制器。");
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
            {
                animator.runtimeAnimatorController = locomotion;
                animator.applyRootMotion = false;
                animator.avatar = avatar;
                animator.enabled = true;
            }
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = false;
            }
            Bounds bounds = MeshBounds(instance);
            if (bounds.size.y < .001f || !float.IsFinite(bounds.size.y))
                throw new InvalidOperationException("主角模型高度无效。");
            float scale = 2f / bounds.size.y;
            instance.transform.localScale *= scale;
            instance.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
            File.WriteAllText(Evidence + "/model-bounds.txt", "Imported: " + bounds + "\nScale: " + scale + "\nNormalized: " + MeshBounds(instance));
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static Bounds MeshBounds(GameObject root)
    {
        Bounds bounds = default;
        bool found = false;
        foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = new Mesh();
            try
            {
                // Bake in renderer-local coordinates, then apply its transform exactly once.
                renderer.BakeMesh(mesh, true);
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 point = root.transform.parent != null
                        ? root.transform.parent.InverseTransformPoint(renderer.transform.TransformPoint(vertex))
                        : renderer.transform.TransformPoint(vertex);
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }
        if (!found) throw new InvalidOperationException("主角模型没有蒙皮网格。");
        return bounds;
    }

    static void CapturePreview(GameObject prefab)
    {
        var preview = new PreviewRenderUtility();
        Texture2D image = null;
        try
        {
            GameObject instance = Object.Instantiate(prefab);
            preview.AddSingleGO(instance);
            preview.camera.nearClipPlane = .01f;
            preview.camera.farClipPlane = 30;
            preview.camera.fieldOfView = 30;
            preview.camera.transform.position = new Vector3(0, 1.1f, 5.5f);
            preview.camera.transform.LookAt(new Vector3(0, 1, 0));
            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35, 145, 0);
            preview.lights[1].intensity = .8f;
            preview.ambientColor = new Color(.35f, .35f, .35f);
            preview.BeginStaticPreview(new Rect(0, 0, 512, 768));
            preview.Render(true);
            image = preview.EndStaticPreview();
            File.WriteAllBytes(Evidence + "/protagonist-preview.png", image.EncodeToPNG());
        }
        finally
        {
            if (image != null) Object.DestroyImmediate(image);
            preview.Cleanup();
        }
    }
}

public sealed class ProtagonistModelImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath != PlayerVisualSetup.ModelPath &&
            assetPath != "Assets/Art/Characters/Protagonist/character_unity_tpose.fbx") return;
        var importer = (ModelImporter)assetImporter;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.addCollider = false;
        importer.isReadable = false;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.optimizeGameObjects = false;
        // The supplied rig uses UE-style names. Explicit mapping avoids guessing leaf/twist bones.
        var mapping = new System.Collections.Generic.List<HumanBone>();
        void Map(string human, string bone) => mapping.Add(new HumanBone
        {
            humanName = human, boneName = bone, limit = new HumanLimit { useDefaultValues = true }
        });
        Map("Hips", "pelvis");
        Map("Spine", "spine_01");
        Map("Chest", "spine_02");
        Map("UpperChest", "spine_03");
        Map("Neck", "neck_01");
        Map("Head", "head");
        foreach (string side in new[] { "Left", "Right" })
        {
            string suffix = side == "Left" ? "_l" : "_r";
            Map(side + "Shoulder", "clavicle" + suffix);
            Map(side + "UpperArm", "upperarm" + suffix);
            Map(side + "LowerArm", "lowerarm" + suffix);
            Map(side + "Hand", "hand" + suffix);
            Map(side + "UpperLeg", "thigh" + suffix);
            Map(side + "LowerLeg", "calf" + suffix);
            Map(side + "Foot", "foot" + suffix);
            Map(side + "Toes", "ball" + suffix);
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] bones = { "thumb", "index", "middle", "ring", "pinky" };
            string[] segments = { "Proximal", "Intermediate", "Distal" };
            for (int f = 0; f < fingers.Length; f++)
                for (int joint = 0; joint < segments.Length; joint++)
                    Map(side + " " + fingers[f] + " " + segments[joint], bones[f] + "_0" + (joint + 1) + suffix);
        }
        HumanDescription description = importer.humanDescription;
        description.human = mapping.ToArray();
        importer.humanDescription = description;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
    }
}
