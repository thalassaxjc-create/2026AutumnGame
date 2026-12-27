using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>通过编辑器 API 导入工坊音乐，创建共享混音配置；不重建或保存场景。</summary>
public sealed class WorkshopMusicSetup : AssetPostprocessor
{
    public const string ClipPath = "Assets/Resources/Audio/Audio/BGM/Workshop_V2.ogg";
    public const string VillageDayClipPath = "Assets/Resources/Audio/Audio/BGM/BGM_Village_Day.wav";
    public const string WorkshopAmbientClipPath = "Assets/Resources/Audio/Audio/BGM/Workshop_Ambient.wav";
    public const string VillageDayAmbientClipPath = "Assets/Resources/Audio/Audio/BGM/Village_Day_Ambient.wav";
    public const string MixerPath = "Assets/Resources/Audio/Audio/Mixers/SceneBgm.mixer";
    public const string SettingsPath = "Assets/Resources/" + SceneBgmSettings.ResourcePath + ".asset";
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    void OnPreprocessAudio()
    {
        if (assetPath == ClipPath || assetPath == VillageDayClipPath ||
            assetPath == WorkshopAmbientClipPath || assetPath == VillageDayAmbientClipPath)
            ApplyImportSettings((AudioImporter)assetImporter);
    }

    static void ApplyImportSettings(AudioImporter importer)
    {
        var sample = importer.defaultSampleSettings;
        sample.loadType = AudioClipLoadType.Streaming;
        sample.compressionFormat = AudioCompressionFormat.Vorbis;
        sample.quality = .85f;
        sample.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        sample.preloadAudioData = false;
        importer.defaultSampleSettings = sample;
        importer.loadInBackground = true;
        importer.forceToMono = false;
    }

    [MenuItem("宣纸帘/音频/配置工坊与场景音乐")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑模式配置音频资产。");
        AssetDatabase.ImportAsset(ClipPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null) throw new InvalidOperationException("缺少工坊 OGG：" + ClipPath);
        ApplyImportSettings(importer);
        importer.SaveAndReimport();
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null) mixer = CreateMixer();
        var settings = AssetDatabase.LoadAssetAtPath<SceneBgmSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<SceneBgmSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        settings.workshop = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        settings.villageNight = AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Resources/" + VillageNightMusic.ResourcePath + ".ogg");
        settings.mixer = mixer;
        if (File.Exists(WorkshopAmbientClipPath))
            settings.workshopAmbient = AssetDatabase.LoadAssetAtPath<AudioClip>(WorkshopAmbientClipPath);
        if (File.Exists(VillageDayAmbientClipPath))
            settings.villageDayAmbient = AssetDatabase.LoadAssetAtPath<AudioClip>(VillageDayAmbientClipPath);
        if (File.Exists(VillageDayClipPath))
        {
            AssetDatabase.ImportAsset(VillageDayClipPath, ImportAssetOptions.ForceSynchronousImport);
            var dayImporter = (AudioImporter)AssetImporter.GetAtPath(VillageDayClipPath);
            ApplyImportSettings(dayImporter);
            dayImporter.SaveAndReimport();
            settings.villageDay = AssetDatabase.LoadAssetAtPath<AudioClip>(VillageDayClipPath);
        }
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        Debug.Log("工坊音乐已配置：Streaming / Vorbis，2D 音源与曲间留白由 SceneBgmController 管理。GUID=" +
            AssetDatabase.AssetPathToGUID(ClipPath));
    }

    [MenuItem("宣纸帘/音频/配置村庄白天音乐")]
    public static void ConfigureVillageDay()
    {
        if (!File.Exists(VillageDayClipPath)) throw new InvalidOperationException("缺少村庄白天 WAV：" + VillageDayClipPath);
        Configure();
        Debug.Log("村庄白天音乐已接入共享场景配置：Streaming / Vorbis 0.85，保留原 BGM 音量设置。");
    }

    static AudioMixer CreateMixer()
    {
        // Unity has no public factory for mixer graphs. Resolve only the editor
        // API verified for 6000.3, keeping internal types out of runtime code.
        Type type = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController") ??
            Type.GetType("UnityEditor.Audio.AudioMixerController, UnityEditor.CoreModule");
        if (type == null) throw new NotSupportedException("找不到 Unity AudioMixer 编辑器 API。");
        var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Members)
            .Invoke(null, new object[] { MixerPath });
        object master = type.GetProperty("masterGroup", Members).GetValue(mixer);
        object scene = type.GetMethod("CreateNewGroup", Members).Invoke(mixer, new object[] { "SceneMusic", false });
        object rhythm = type.GetMethod("CreateNewGroup", Members).Invoke(mixer, new object[] { "RhythmMusic", false });
        var attach = type.GetMethod("AddChildToParent", Members);
        attach.Invoke(mixer, new[] { scene, master });
        attach.Invoke(mixer, new[] { rhythm, master });
        object snapshot = type.GetProperty("TargetSnapshot", Members).GetValue(mixer);
        foreach (var group in new[] { master, scene, rhythm })
            group.GetType().GetMethod("SetValueForVolume", Members).Invoke(group, new[] { mixer, snapshot, (object)0f });
        PropertyInfo exposed = type.GetProperty("exposedParameters", Members);
        Type parameter = exposed.PropertyType.GetElementType();
        Array parameters = Array.CreateInstance(parameter, 2);
        object[] groups = { master, rhythm };
        string[] names = { "BGMVolume", "RhythmVolume" };
        for (int i = 0; i < groups.Length; i++)
        {
            object entry = Activator.CreateInstance(parameter);
            parameter.GetField("name", Members).SetValue(entry, names[i]);
            parameter.GetField("guid", Members).SetValue(entry,
                groups[i].GetType().GetMethod("GetGUIDForVolume", Members).Invoke(groups[i], null));
            parameters.SetValue(entry, i);
        }
        exposed.SetValue(mixer, parameters);
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(MixerPath)) EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(mixer);
        return mixer;
    }

    [MenuItem("宣纸帘/音频/检查工坊音频场景接线")]
    public static void InspectWorkshop()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑模式检查场景资产。");
        var scene = EditorSceneManager.OpenPreviewScene(SceneTransitionState.WorkshopScenePath);
        try
        {
            var sources = new List<object>();
            int bamboo = 0, weaving = 0, lacquer = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                bamboo += root.GetComponentsInChildren<BambooWorkbench>(true).Length;
                weaving += root.GetComponentsInChildren<WeavingMinigameController>(true).Length;
                lacquer += root.GetComponentsInChildren<LacquerMinigameController>(true).Length;
                foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                    sources.Add(new { name = source.name, clip = source.clip ? source.clip.name : "",
                        mixer = source.outputAudioMixerGroup ? source.outputAudioMixerGroup.name : "", source.loop, source.spatialBlend });
            }
            Debug.Log("工坊音频场景检查：篾竹=" + bamboo + "，编帘=" + weaving + "，上漆=" + lacquer +
                "，已保存 AudioSource=" + sources.Count + "。运行时音乐由共享控制器接入。场景未保存。");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
