using UnityEditor;
using UnityEngine;

/// <summary>只配置夜间 BGM 的导入设置，不打开场景或运行测试。</summary>
public sealed class VillageNightMusicSetup : AssetPostprocessor
{
    public const string ClipPath = "Assets/Resources/" + VillageNightMusic.ResourcePath + ".ogg";

    void OnPreprocessAudio()
    {
        if (assetPath == ClipPath) Apply((AudioImporter)assetImporter);
    }

    [InitializeOnLoadMethod]
    static void ScheduleConfiguration() => EditorApplication.delayCall += ConfigureExisting;

    static void ConfigureExisting()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += ConfigureExisting;
            return;
        }
        var importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null) return;
        var settings = importer.defaultSampleSettings;
        if (settings.loadType == AudioClipLoadType.Streaming &&
            settings.compressionFormat == AudioCompressionFormat.Vorbis &&
            settings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate &&
            Mathf.Approximately(settings.quality, .7f) && !settings.preloadAudioData &&
            importer.loadInBackground) return;
        Apply(importer);
        importer.SaveAndReimport();
    }

    [MenuItem("宣纸帘/音频/配置主场景夜间音乐")]
    public static void Configure()
    {
        AssetDatabase.ImportAsset(ClipPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null) throw new System.InvalidOperationException("找不到夜间音乐：" + ClipPath);
        Apply(importer);
        importer.SaveAndReimport();
    }

    static void Apply(AudioImporter importer)
    {
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = .7f;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        settings.preloadAudioData = false;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = true;
    }
}
