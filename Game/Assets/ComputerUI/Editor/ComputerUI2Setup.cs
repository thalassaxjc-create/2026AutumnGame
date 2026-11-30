using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class ComputerUI2Setup
{
    const string PrefabPath = "Assets/ComputerUI/ComputerUI.prefab";
    const string Art = "Assets/ComputerUI/Art/V2/";
    static TMP_FontAsset bold;
    static TMP_FontAsset regular;

    public static void Configure()
    {
        ConfigureFonts();
        ConfigureComputer();
        ApplySceneFonts();
        AssetDatabase.SaveAssets();
        Debug.Log("ComputerUI2: shared template, original footer metrics and shared fonts saved.");
    }

    static void ConfigureFonts()
    {
        bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ComputerUI/Fonts/ChillHuoSong Bold SDF.asset");
        regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ComputerUI/Fonts/ChillHuoSong Regular SDF.asset");
        Directory.CreateDirectory("Assets/Scripts/UI/Resources");
        AssetDatabase.Refresh();
        const string path = "Assets/Scripts/UI/Resources/GameUIFontSettings.asset";
        var settings = AssetDatabase.LoadAssetAtPath<GameUIFontSettings>(path);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<GameUIFontSettings>();
            AssetDatabase.CreateAsset(settings, path);
        }
        settings.regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/ComputerUI/Fonts/ChillHuoSong_F_Regular.otf");
        settings.bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/ComputerUI/Fonts/ChillHuoSong_F_Bold.otf");
        settings.regularTMP = regular;
        settings.boldTMP = bold;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
    }

    static void ConfigureComputer()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var computer = root.GetComponent<ComputerUI>();
            root.SetActive(false);
            var binding = new SerializedObject(computer);
            var funds = (TMP_Text)binding.FindProperty("fundsLabel").objectReferenceValue;
            var time = (TMP_Text)binding.FindProperty("timeLabel").objectReferenceValue;
            var day = (TMP_Text)binding.FindProperty("dayLabel").objectReferenceValue;
            var footer = funds.transform.parent;
            var board = footer.parent;
            var originalFooter = new[] { funds, time, day }.Select(label => new
            {
                label.name, label.fontSize,
                color = new[] { label.color.r, label.color.g, label.color.b, label.color.a },
                alignment = (int)label.alignment,
                label.characterSpacing, label.lineSpacing,
                position = new[] { label.rectTransform.anchoredPosition.x, label.rectTransform.anchoredPosition.y },
                size = new[] { label.rectTransform.sizeDelta.x, label.rectTransform.sizeDelta.y }
            }).ToArray();
            Directory.CreateDirectory("Logs/BambooHarvest/ComputerUI2");
            File.WriteAllText("Logs/BambooHarvest/ComputerUI2/footer-before.json", Newtonsoft.Json.JsonConvert.SerializeObject(originalFooter));

            foreach (Transform child in board.Cast<Transform>().ToArray())
                if (child != footer)
                    UnityEngine.Object.DestroyImmediate(child.gameObject);

            var footerImage = footer.GetComponent<Image>();
            footerImage.color = Color.clear;
            if (footer.GetComponent<RectMask2D>() == null)
                footer.gameObject.AddComponent<RectMask2D>();
            var oldPaper = footer.Find("绿色纸纹");
            if (oldPaper != null) UnityEngine.Object.DestroyImmediate(oldPaper.gameObject);
            var paper = Graphic(footer, "绿色纸纹", "电脑下边栏替换.png",
                new Rect(-106.93f, 415.19f - 1892.57f, 1254 * 3.23f, 1254 * 2.53f));
            paper.transform.SetAsFirstSibling();
            var exit = footer.Find("离开按钮");
            foreach (Transform child in exit.Cast<Transform>().ToArray())
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            exit.GetComponent<Image>().color = Color.clear;
            exit.GetComponent<Image>().canvasRenderer.cullTransparentMesh = false;
            var exitArt = Graphic(exit, "退出Logo", "电脑左下角退出图标.png",
                new Rect(-12.05f - 74.02f, 1615.46f - 1892.57f, 2480 * .22f, 3508 * .22f));
            exitArt.rectTransform.localEulerAngles = new Vector3(0, 0, -2.29f);
            var exitButton = exit.GetComponent<Button>();
            exitButton.targetGraphic = exitArt;
            exitButton.onClick = new Button.ButtonClickedEvent();
            UnityEventTools.AddPersistentListener(exitButton.onClick, computer.RequestClose);
            funds.font = time.font = day.font = bold;

            var pagePanel = Box(board, "双栏面板", new Rect(0, 0, 3840, 1892.57f));
            Graphic(pagePanel, "订单进度纸框", "订单进度框.png", new Rect(478.1f, 65.9f, 1254 * 1.43f, 1254 * 1.43f));
            Graphic(pagePanel, "订单要求纸框", "订单要求框.png", new Rect(2036.29f, -29.38f, 1090 * 1.35f, 1443 * 1.35f));
            var orderPage = Box(pagePanel, "订单内容", new Rect(0, 0, 3840, 1892.57f));
            var shopPage = Box(pagePanel, "商店内容", new Rect(0, 0, 3840, 1892.57f));
            // Existing shop had no products or transactions. Keep its content blank.
            shopPage.gameObject.SetActive(false);
            var tabs = new[]
            {
                Icon(board, "订单", "ChatGPT 图像 2026年11月28日 13_55_09-1.png",
                    new Rect(-39.01f, -93.2f, 1254 * .54f, 1254 * .54f), -2.72f, computer.ShowOrders),
                Icon(board, "商店", "ChatGPT 图像 2026年11月28日 13_55_18-2.png",
                    new Rect(-9.88f, 450.67f, 1254 * .43f, 1254 * .43f), 0, computer.ShowShop)
            };

            var view = root.GetComponent<ComputerOrderView>();
            if (view == null) view = root.AddComponent<ComputerOrderView>();
            var v = new SerializedObject(view);
            Reference(v, "screen", computer);
            Reference(v, "overview", Text(orderPage, "订单概览", "", new Rect(890, 180, 1000, 170), 68, true));
            Reference(v, "target", Text(orderPage, "当前制作状态", "", new Rect(890, 370, 1000, 150), 46, true));
            var labels = new TMP_Text[7];
            var markers = new ComputerUIShape[7];
            for (int i = 0; i < labels.Length; i++)
            {
                var row = Box(orderPage, "工序 " + i, new Rect(890, 570 + i * 123, 1000, 105));
                markers[i] = Shape(row, "工序圆点", new Rect(0, 29, 42, 42), Color.white);
                labels[i] = Text(row, "工序文字", "", new Rect(92, 0, 900, 105), 51, true);
            }
            References(v, "stepLabels", labels);
            References(v, "completedMarkers", markers);
            Shape(orderPage, "进度轨道", new Rect(890, 1570, 1020, 26), Color.white);
            Reference(v, "progressFill", Shape(orderPage, "进度填充", new Rect(890, 1570, 1020, 26), new Color32(113,166,148,255)));
            Reference(v, "progressLabel", Text(orderPage, "进度数值", "", new Rect(890, 1610, 1030, 100), 45, true));
            Reference(v, "orderTitle", Text(orderPage, "当日订单名称", "", new Rect(2320, 180, 1070, 140), 70, false));
            Reference(v, "requirements", Text(orderPage, "订单基础要求", "", new Rect(2320, 340, 1070, 400), 49, false));
            Reference(v, "details", Text(orderPage, "订单详细要求", "", new Rect(2320, 750, 1070, 240), 42, false));
            var sample = Panel(orderPage, "样稿区域", new Rect(2316.9f, 1003, 1069.71f, 665.14f), Color.white);
            var frame = sample.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color32(150, 138, 114, 255);
            frame.effectDistance = new Vector2(2,-2);
            Reference(v, "sampleArea", sample.gameObject);
            var graphic = Box(sample.transform, "订单样稿", new Rect(28,28,1013.71f,609.14f)).gameObject.AddComponent<CurtainPatternGraphic>();
            graphic.raycastTarget = false;
            Reference(v, "patternSample", graphic);
            Reference(v, "noSample", Text(sample.transform, "无样稿状态", "暂无样稿", new Rect(0,0,1069.71f,665.14f), 64, false, TextAlignmentOptions.Center));
            var submit = Button(orderPage, "提交订单", new Rect(2860,1710,530,115), view.Submit);
            Reference(v, "submit", submit);
            submit.gameObject.SetActive(false);

            var dim = Panel(board, "订单结算", new Rect(0,0,3840,2160), new Color(0,0,0,.5f));
            dim.raycastTarget = true;
            var card = Panel(dim.transform, "结算面板", new Rect(910,480,2020,1200), new Color32(186,166,148,255));
            Reference(v,"settlement",dim.gameObject);
            Reference(v,"settlementTitle", Text(card.transform,"结算标题","订单结算",new Rect(110,90,1800,126),96,true));
            Reference(v,"settlementText", Text(card.transform,"结算明细","",new Rect(130,261,1760,650),72,true));
            Button(card.transform,"确认",new Rect(620,962,780,145),view.LeaveReport,"返回工坊");
            dim.gameObject.SetActive(false);
            v.ApplyModifiedPropertiesWithoutUndo();

            binding.Update();
            References(binding, "tabs", tabs);
            Reference(binding, "pagePanel", pagePanel.gameObject);
            Reference(binding, "orderPage", orderPage.gameObject);
            Reference(binding, "shopPage", shopPage.gameObject);
            Reference(binding, "orderView", view);
            binding.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            var afterFooter = new[] { funds, time, day }.Select(label => new
            {
                label.name, label.fontSize,
                color = new[] { label.color.r, label.color.g, label.color.b, label.color.a },
                alignment = (int)label.alignment,
                label.characterSpacing, label.lineSpacing,
                position = new[] { label.rectTransform.anchoredPosition.x, label.rectTransform.anchoredPosition.y },
                size = new[] { label.rectTransform.sizeDelta.x, label.rectTransform.sizeDelta.y }
            }).ToArray();
            File.WriteAllText("Logs/BambooHarvest/ComputerUI2/footer-after.json", Newtonsoft.Json.JsonConvert.SerializeObject(afterFooter));
            if (!File.ReadAllBytes("Logs/BambooHarvest/ComputerUI2/footer-before.json")
                .SequenceEqual(File.ReadAllBytes("Logs/BambooHarvest/ComputerUI2/footer-after.json")))
                throw new InvalidOperationException("Footer text metrics changed.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ApplySceneFonts()
    {
        string[] scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes", "Assets/MainMenu" })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        foreach (string path in scenes)
        {
            var scene = EditorSceneManager.OpenScene(path);
            bool changed = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                {
                    Font font = GameUIFontSettings.ForStyle(label.fontStyle);
                    if (label.font == font) continue;
                    label.font = font;
                    EditorUtility.SetDirty(label);
                    changed = true;
                }
                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    var font = (label.fontStyle & FontStyles.Bold) != 0 ? bold : regular;
                    if (label.font == font) continue;
                    label.font = font;
                    EditorUtility.SetDirty(label);
                    changed = true;
                }
            }
            if (changed) EditorSceneManager.SaveScene(scene);
        }
    }

    static RectTransform Box(Transform parent, string name, Rect bounds)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
        rect.anchoredPosition = new Vector2(bounds.x,-bounds.y);
        rect.sizeDelta = bounds.size;
        return rect;
    }

    static RawImage Graphic(Transform parent, string name, string file, Rect bounds)
    {
        string path = Art + file;
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();
        var graphic = Box(parent,name,bounds).gameObject.AddComponent<RawImage>();
        graphic.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        graphic.raycastTarget = false;
        return graphic;
    }

    static Button Icon(Transform parent, string name, string file, Rect bounds, float rotation, UnityAction action)
    {
        // Keep the full supplied picture for exact positioning. Restrict raycasts
        // to the visible icon area so transparent image margins cannot overlap.
        var hit = Panel(parent,name, name == "订单" ? new Rect(85,140,380,300) : new Rect(85,570,330,330), Color.clear);
        hit.raycastTarget = true;
        hit.canvasRenderer.cullTransparentMesh = false;
        var art = Graphic(hit.transform,name + "图标",file,
            new Rect(bounds.x-hit.rectTransform.anchoredPosition.x, bounds.y+hit.rectTransform.anchoredPosition.y, bounds.width,bounds.height));
        art.rectTransform.localEulerAngles = new Vector3(0,0,rotation);
        var button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = art;
        Bind(button,action);
        return button;
    }

    static ComputerUIShape Shape(Transform parent,string name,Rect bounds,Color color)
    {
        var shape=Box(parent,name,bounds).gameObject.AddComponent<ComputerUIShape>();
        shape.color=color;
        shape.raycastTarget=false;
        return shape;
    }

    static TMP_Text Text(Transform parent,string name,string value,Rect bounds,float size,bool white,
        TextAlignmentOptions alignment=TextAlignmentOptions.TopLeft)
    {
        var text=Box(parent,name,bounds).gameObject.AddComponent<TextMeshProUGUI>();
        text.font=white?bold:regular;
        text.fontSize=size;
        text.color=white?Color.white:Color.black;
        text.alignment=alignment;
        text.text=value;
        text.raycastTarget=false;
        text.enableAutoSizing=true;
        text.fontSizeMin=size*.8f;
        text.fontSizeMax=size;
        text.textWrappingMode=TextWrappingModes.Normal;
        return text;
    }

    static Image Panel(Transform parent,string name,Rect bounds,Color color)
    {
        var image=Box(parent,name,bounds).gameObject.AddComponent<Image>();
        image.color=color;
        image.raycastTarget=false;
        return image;
    }

    static Button Button(Transform parent,string name,Rect bounds,UnityAction action,string caption=null)
    {
        var image=Panel(parent,name,bounds,new Color32(113,166,148,255));
        image.raycastTarget=true;
        Text(image.transform,"文字",caption??name,new Rect(0,0,bounds.width,bounds.height),54,true,TextAlignmentOptions.Center);
        var button=image.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        Bind(button,action);
        return button;
    }

    static void Bind(Button button,UnityAction action)
    {
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        var colors=button.colors;
        colors.highlightedColor=new Color(.92f,.92f,.92f);
        colors.selectedColor=Color.white;
        button.colors=colors;
        UnityEventTools.AddPersistentListener(button.onClick,action);
    }

    static void Reference(SerializedObject target,string name,UnityEngine.Object value) =>
        target.FindProperty(name).objectReferenceValue=value;

    static void References(SerializedObject target,string name,UnityEngine.Object[] values)
    {
        var array=target.FindProperty(name);
        array.arraySize=values.Length;
        for(int index=0;index<values.Length;index++)
            array.GetArrayElementAtIndex(index).objectReferenceValue=values[index];
    }
}
