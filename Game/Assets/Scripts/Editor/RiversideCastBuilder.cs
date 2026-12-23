using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Import the skinned FBXs from Tools/RiversideVillagers.py as villager prefab variants.</summary>
public static class RiversideCastBuilder
{
    const string Root = "Assets/Art/Characters/Villagers/";
    const string Dyes = Root + "RiverDyes.png";
    internal static readonly string[] Characters =
        { "NightTrader", "OfficialSteward", "Blacksmith", "TeaOwner", "GoodsMerchant", "Ailin", "LaoZhou" };

    [MenuItem("宣纸帘/美术/更新集市和来客模型")]
    public static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var map = (TextureImporter)AssetImporter.GetAtPath(Dyes);
        map.mipmapEnabled = false; // Colours occupy separate rows, never average across them.
        map.filterMode = FilterMode.Bilinear;
        map.wrapMode = TextureWrapMode.Clamp;
        map.sRGBTexture = true;
        map.textureCompression = TextureImporterCompression.Uncompressed;
        map.maxTextureSize = 1024;
        map.SaveAndReimport();

        var template = AssetDatabase.LoadAssetAtPath<Material>(Root + "Uncle/Uncle.mat");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "RiverDyes.mat");
        if (!material)
        {
            material = new Material(template) { name = "RiverDyes" };
            AssetDatabase.CreateAsset(material, Root + "RiverDyes.mat");
        }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Dyes);
        material.shader = Shader.Find("GuiLian/Ink Figures") ??
            throw new System.InvalidOperationException("找不到村民材质着色器。");
        material.SetFloat("_PaperUV", 1f);
        material.SetFloat("_RuledInk", .66f);
        material.SetFloat("_Apricot", .28f);
        material.SetFloat("_Lamplight", 0f);
        material.mainTexture = texture;
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        EditorUtility.SetDirty(material);
        var backups = AssetDatabase.LoadAssetAtPath<PrintStyleMaterialBackup>(PrintStyleSetup.BackupPath);
        PrintStyleSetup.Backup(backups, material);
        EditorUtility.SetDirty(backups);

        foreach (string id in Characters)
            BuildVariant(id, material);
        AssetDatabase.SaveAssets();
    }

    static void BuildVariant(string id, Material material)
    {
        string stem = Root + id + "/" + id;
        string modelPath = stem + "_Bound.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.importCameras = importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.None;
        importer.isReadable = false;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.animationRotationError = .14f;
        importer.animationPositionError = .1f;
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.name = clip.takeName.Split('|').Last();
            clip.loopTime = true;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        var motions = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToDictionary(c => c.name);
        Debug.Log($"[Villagers] {id} takes: " + string.Join(", ", motions.Keys));
        bool walks = id == "Ailin";
        if (!motions.ContainsKey("Idle") || !motions.ContainsKey("Talk") || (walks && !motions.ContainsKey("Walk")))
            throw new InvalidOperationException("Missing a villager animation on " + id);
        var controller = Controller(stem + ".controller", motions, walks);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        try
        {
            instance.name = id;
            var renderer = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            renderer.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            var animator = instance.GetComponent<Animator>();
            if (!animator) animator = instance.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = controller;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            PrefabUtility.SaveAsPrefabAsset(instance, Root + "Resources/Villagers/" + id + ".prefab", out bool ok);
            if (!ok) throw new InvalidOperationException("Failed to save " + id);
            Debug.Log($"[Villagers] {id}  skin={renderer.sharedMesh.vertexCount}  bones={renderer.bones.Length}  {renderer.bounds}");
        }
        finally { Object.DestroyImmediate(instance); }
    }

    static AnimatorController Controller(string path, Dictionary<string, AnimationClip> clips, bool walks)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller)
        {
            // Preserve GUIDs, transitions and any hand tuning on a subsequent art export.
            foreach (var node in controller.layers[0].stateMachine.states)
                if (clips.TryGetValue(node.state.name, out var motion))
                {
                    node.state.motion = motion;
                    EditorUtility.SetDirty(node.state);
                }
            return controller;
        }

        controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Talking", AnimatorControllerParameterType.Bool);
        var machine = controller.layers[0].stateMachine;
        var idle = machine.AddState("Idle", new Vector3(240, 120, 0));
        var talk = machine.AddState("Talk", new Vector3(520, 120, 0));
        idle.motion = clips["Idle"];
        talk.motion = clips["Talk"];
        machine.defaultState = idle;
        Transition(idle, talk, "Talking", true);
        var endTalk = Transition(talk, idle, "Talking", false);
        if (walks)
        {
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            var walk = machine.AddState("Walk", new Vector3(360, 270, 0));
            walk.motion = clips["Walk"];
            endTalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Walking");
            Transition(idle, walk, "Walking", true).AddCondition(AnimatorConditionMode.IfNot, 0, "Talking");
            Transition(walk, idle, "Walking", false).AddCondition(AnimatorConditionMode.IfNot, 0, "Talking");
            Transition(walk, talk, "Talking", true);
            Transition(talk, walk, "Talking", false).AddCondition(AnimatorConditionMode.If, 0, "Walking");
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, string parameter, bool enabled)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = .14f;
        t.AddCondition(enabled ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, parameter);
        return t;
    }
}
