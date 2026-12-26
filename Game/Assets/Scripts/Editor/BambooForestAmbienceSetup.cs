using UnityEditor;
using UnityEngine;

/// <summary>只配置鸟鸣导入器，不打开场景、不进入 Play Mode。</summary>
public static class BambooForestAmbienceSetup
{
    [MenuItem("宣纸帘/音频/配置竹林鸟鸣")]
    public static void Configure()
    {
        string path = "Assets/Resources/" + BambooForestAmbience.ResourcePath + ".ogg";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) throw new System.InvalidOperationException("找不到竹林鸟鸣：" + path);
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = .7f;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}
