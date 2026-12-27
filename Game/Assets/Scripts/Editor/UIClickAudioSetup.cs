using UnityEditor;
using UnityEngine;

/// <summary>只配置通用点击音效的导入设置，不运行场景或测试。</summary>
public sealed class UIClickAudioSetup : AssetPostprocessor
{
    const string ClipPath = "Assets/Resources/" + UIClickAudio.ResourcePath + ".wav";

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
        if (settings.loadType == AudioClipLoadType.DecompressOnLoad &&
            settings.compressionFormat == AudioCompressionFormat.PCM &&
            settings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate &&
            settings.preloadAudioData && !importer.loadInBackground) return;
        Apply(importer);
        importer.SaveAndReimport();
    }

    [MenuItem("宣纸帘/音频/配置通用界面点击音效")]
    public static void Configure()
    {
        AssetDatabase.ImportAsset(ClipPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(ClipPath) as AudioImporter;
        if (importer == null) throw new System.InvalidOperationException("找不到界面点击音效：" + ClipPath);
        Apply(importer);
        importer.SaveAndReimport();
    }

    static void Apply(AudioImporter importer)
    {
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = false;
    }
}
