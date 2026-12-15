using UnityEditor;
using UnityEngine;
public static class PaperUIImport {
 public static void Run(){AssetDatabase.Refresh();foreach(string id in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Resources/InventoryArt"})){
 var p=AssetDatabase.GUIDToAssetPath(id);var i=(TextureImporter)AssetImporter.GetAtPath(p);i.textureCompression=TextureImporterCompression.Uncompressed;i.maxTextureSize=4096;i.npotScale=TextureImporterNPOTScale.None;i.mipmapEnabled=false;i.alphaIsTransparency=true;i.SaveAndReimport();}}
}
