using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Plain source data can be read by the FBX import worker before assets are loaded.
[Serializable]
internal sealed class HewanMeadowSettings
{
    internal const string Source = "Assets/Editor/Rendering/HewanMeadow.json";
    public float density = 1f;
    public float clustering = .8f;
    public float spread = 1f;
    public float flowers = 1.1f;

    internal static HewanMeadowSettings Read()
    {
        var s = JsonUtility.FromJson<HewanMeadowSettings>(File.ReadAllText(Source));
        s.density = Mathf.Clamp(s.density, .25f, 2f);
        s.clustering = Mathf.Clamp01(s.clustering);
        s.spread = Mathf.Clamp(s.spread, .6f, 1.4f);
        s.flowers = Mathf.Clamp(s.flowers, 0f, 2.5f);
        return s;
    }
}

internal sealed class HewanMeadowWindow : EditorWindow
{
    [SerializeField] HewanMeadowSettings draft;

    [MenuItem("宣纸帘/河湾场景/打开草地预制体")]
    static void BrowseGrass()
    {
        var folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(HewanMeadowImporter.Library);
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = folder;
        EditorGUIUtility.PingObject(folder);
    }

    [MenuItem("宣纸帘/河湾场景/定位荷塘小院疏草")]
    static void LocateYard()
    {
        var layout = FindFirstObjectByType<HewanVillageLayout>();
        var yard = layout ? layout.transform.Find("03 植被/可编辑散草/01 荷塘小院 · 疏草") : null;
        if (!yard)
        {
            Debug.Log("请在 WorldScene 中查看荷塘小院疏草。");
            return;
        }
        Selection.activeGameObject = yard.gameObject;
        EditorGUIUtility.PingObject(yard.gameObject);
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
    }

    [MenuItem("宣纸帘/昼夜与大气/草地疏密")]
    static void Open()
    {
        bool existing = HasOpenInstances<HewanMeadowWindow>();
        var window = GetWindow<HewanMeadowWindow>("草地疏密");
        if (!existing) window.draft = HewanMeadowSettings.Read();
        window.minSize = new Vector2(360, 260);
    }

    void OnEnable() => draft ??= HewanMeadowSettings.Read();

    void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("河湾草地", EditorStyles.boldLabel);
        draft.density = EditorGUILayout.Slider("草量", draft.density, .25f, 2f);
        draft.clustering = EditorGUILayout.Slider("聚簇程度", draft.clustering, 0f, 1f);
        draft.spread = EditorGUILayout.Slider("草丛宽度", draft.spread, .6f, 1.4f);
        draft.flowers = EditorGUILayout.Slider("小花数量", draft.flowers, 0f, 2.5f);
        EditorGUILayout.Space(5);
        EditorGUILayout.HelpBox("草量控制每丛的叶片数量。聚簇程度越高，密处更茂盛，疏处留白更多。草丛宽度控制每丛向外伸展的范围。小花数量设为 0 可关闭草地小花。", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("重读已保存值")) draft = HewanMeadowSettings.Read();
            if (GUILayout.Button("恢复默认值")) draft = new HewanMeadowSettings();
        }
        bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
        using (new EditorGUI.DisabledScope(busy))
        {
            if (GUILayout.Button("应用并更新草地", GUILayout.Height(28)))
            {
                string json = JsonUtility.ToJson(draft, true) + "\n";
                if (File.ReadAllText(HewanMeadowSettings.Source) != json)
                    File.WriteAllText(HewanMeadowSettings.Source, json, new UTF8Encoding(false));
                // Rebuild dependent geometry once on Apply, never on slider drags.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                SceneView.RepaintAll();
                ShowNotification(new GUIContent("已应用草地设置"));
            }
        }
        EditorGUILayout.LabelField(busy ? "请退出运行模式并等待导入完成。" : "应用后进入 WorldScene 运行模式查看。", EditorStyles.miniLabel);
    }
}
