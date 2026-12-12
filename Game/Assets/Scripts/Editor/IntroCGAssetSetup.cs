using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>Imports final supplied art and creates the editable sequence without changing any scene.</summary>
public static class IntroCGAssetSetup
{
    public static void Configure()
    {
        AssetDatabase.Refresh();
        if (!AssetDatabase.IsValidFolder("Assets/Resources/IntroCG"))
            AssetDatabase.CreateFolder("Assets/Resources", "IntroCG");
        const string art = "Assets/Art/IntroCG/";
        foreach (string path in Directory.GetFiles(art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            importer.textureType = TextureImporterType.Default;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096; importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false; importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true; importer.isReadable = false; importer.SaveAndReimport();
        }
        const string destination = "Assets/Resources/IntroCG/Opening.asset";
        if (AssetDatabase.LoadAssetAtPath<IntroCGSettings>(destination) != null) return;
        var settings = ScriptableObject.CreateInstance<IntroCGSettings>();
        var lines = new List<IntroCGSettings.Line>();
        float[] times = { 3.5f, 3, 3, 3, 4.5f, 4, 3.5f, 3.5f, 3.5f, 4.5f };
        int picture = 0;
        foreach (string source in File.ReadAllLines(art + "开头cg台词.txt"))
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            var match = Regex.Match(source, "^([1-7])[:：](.*)$"); string caption = source;
            if (match.Success) { picture = int.Parse(match.Groups[1].Value); caption = match.Groups[2].Value; }
            lines.Add(new IntroCGSettings.Line {
                picture = AssetDatabase.LoadAssetAtPath<Texture2D>(art + picture + ".png"),
                caption = caption, holdSeconds = times[lines.Count]
            });
        }
        settings.lines = lines.ToArray(); settings.title = AssetDatabase.LoadAssetAtPath<Texture2D>(art + "Title.png");
        AssetDatabase.CreateAsset(settings, destination); AssetDatabase.SaveAssets();
        Debug.Log("[IntroCG] Seven original pictures, ten exact captions and the original transparent title PNG imported.");
    }
}
