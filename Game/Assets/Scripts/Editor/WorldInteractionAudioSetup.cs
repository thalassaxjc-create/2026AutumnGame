using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>通过 Unity 导入器配置短音效，保留既有 .meta 与 GUID。</summary>
public static class WorldInteractionAudioSetup
{
    public static readonly string[] AssetPaths =
    {
        "Assets/Resources/" + WorldInteractionAudio.Chop1Path + ".wav",
        "Assets/Resources/" + WorldInteractionAudio.Chop2Path + ".wav",
        "Assets/Resources/" + WorldInteractionAudio.PickupPath + ".wav"
    };

    [MenuItem("宣纸帘/音频/配置角色与世界交互音效")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止 Play Mode。");
        long total = 0;
        var report = new System.Text.StringBuilder();
        foreach (string path in AssetPaths)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new InvalidOperationException("无法导入音效：" + path);
            string guid = AssetDatabase.AssetPathToGUID(path);
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
            if (AssetDatabase.AssetPathToGUID(path) != guid)
                throw new InvalidOperationException("音效 GUID 发生变化：" + path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null || clip.channels != 1 || clip.frequency != 44100)
                throw new InvalidOperationException("音效格式验证失败：" + path);
            long bytes = new FileInfo(path).Length;
            if (bytes > 10000000) throw new InvalidOperationException("音效超过 10 MB：" + path);
            total += bytes;
            report.AppendLine($"{path} | {guid} | {bytes} bytes | {clip.length:F3}s | PCM / DecompressOnLoad / Preload");
        }
        report.AppendLine($"Total: {total} bytes");
        Directory.CreateDirectory("Logs/BambooHarvest");
        File.WriteAllText("Logs/BambooHarvest/world-interaction-audio-import.txt", report.ToString());
        Debug.Log(report.ToString());
    }
}
