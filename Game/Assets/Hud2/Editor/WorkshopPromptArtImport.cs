using UnityEditor;
using UnityEngine;

public static class WorkshopPromptArtImport
{
    public static void Configure()
    {
        foreach (string name in new[] { "红色叹号", "黄色叹号" })
        {
            string path = "Assets/Hud2/Resources/WorkshopPromptArt/" + name + ".png";
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
        }
    }
}
