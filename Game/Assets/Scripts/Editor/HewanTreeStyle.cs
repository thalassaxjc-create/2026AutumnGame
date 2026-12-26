using System.IO;
using UnityEditor;
using UnityEngine;

// The style is a project asset so editor imports, worker imports and builds agree.
internal static class HewanTreeStyle
{
    internal const string Source = "Assets/Editor/Rendering/HewanTreeStyle.txt";
    const string PaintedMenu = "宣纸帘/昼夜与大气/树冠样式/手绘团簇";
    const string CardsMenu = "宣纸帘/昼夜与大气/树冠样式/Blender 面片";

    internal static bool UsesCards => File.ReadAllText(Source).Trim() switch
    {
        "Painted" => false,
        "Cards" => true,
        _ => throw new InvalidDataException("树冠样式应为 Painted 或 Cards，请检查 " + Source)
    };

    [MenuItem(PaintedMenu)]
    static void Painted() => Select(false);

    [MenuItem(CardsMenu)]
    static void Cards() => Select(true);

    [MenuItem(PaintedMenu, true)]
    [MenuItem(CardsMenu, true)]
    static bool CanSelect() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        !EditorApplication.isCompiling && !EditorApplication.isUpdating;

    static void Select(bool cards)
    {
        if (!CanSelect()) return;
        string style = cards ? "Cards" : "Painted";
        if (File.ReadAllText(Source).Trim() != style)
        {
            File.WriteAllText(Source, style + "\n");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SceneView.RepaintAll();
        }
        Debug.Log(cards ? "河湾树冠已选用 Blender 面片。" : "河湾树冠已选用手绘团簇。");
    }
}
