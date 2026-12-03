using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One-time, local edit to the existing menu prefab; retains original title/illustration/paper assets.</summary>
public static class SaveMenuPresentationSetup
{
    public static void Apply()
    {
        Import("Assets/MainMenu/Art/新游戏图标.png");
        Import("Assets/Resources/SaveUI/读取图标.png");
        var root = PrefabUtility.LoadPrefabContents(MainMenuSetup.PrefabPath);
        try
        {
            var controller = root.GetComponent<MainMenuController>();
            var serialized = new SerializedObject(controller);
            var start = (Button)serialized.FindProperty("startButton").objectReferenceValue;
            var load = (Button)serialized.FindProperty("loadButton").objectReferenceValue;
            var quit = (Button)serialized.FindProperty("quitButton").objectReferenceValue;
            var newButton = serialized.FindProperty("newGameButton").objectReferenceValue as Button;
            if (newButton == null)
            {
                newButton = Object.Instantiate(start, start.transform.parent); newButton.name = "新游戏";
                serialized.FindProperty("newGameButton").objectReferenceValue = newButton;
            }
            var art = newButton.GetComponent<RawImage>();
            art.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MainMenu/Art/新游戏图标.png");
            art.uvRect = new Rect(805f / 3508, 1 - 1394f / 2480, 1913f / 3508, 711f / 2480);
            Place(start, 1800, 5850); Place(newButton, 5610, 5850);
            Place(load, 1800, 7340); Place(quit, 5610, 7340);
            load.interactable = true;
            var background = root.transform.Find("纸纹背景");
            if (background.Find("纸纹提亮") == null)
            {
                var image = new GameObject("纸纹提亮", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(background, false); image.raycastTarget = false;
                image.color = new Color(1, 1, 1, .42f);
                var rect = image.rectTransform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuSetup.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("Stage 5 menu presentation updated in existing prefab.");
    }
    static void Place(Button button, float x, float y)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(2869, 1066.3f);
    }
    static void Import(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default; importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false; importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
    }
}
