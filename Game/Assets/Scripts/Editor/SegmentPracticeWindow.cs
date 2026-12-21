#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Entry = SegmentPractice.Entry;

// SessionState survives the Enter Play Mode domain reload. Never replace the scene
// currently being edited, or persist a preview scene as the project's start scene.
[InitializeOnLoad]
internal static class SegmentPracticeLaunch
{
    const string Previous = "GuiLian.Segments.PreviousStart";
    const string Starting = "GuiLian.Segments.Starting";
    const string Last = "GuiLian.Segments.Last";
    public static Entry LastEntry => SegmentPractice.Find(SessionState.GetString(Last, ""));
    public static bool Running => EditorApplication.isPlaying && SegmentPractice.Active;
    public static bool CanLaunch => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
        !SessionState.GetBool(Starting, false) && !EditorApplication.isPaused &&
        (!EditorApplication.isPlayingOrWillChangePlaymode || (Running && !SegmentPractice.Busy));

    static SegmentPracticeLaunch()
    {
        EditorApplication.playModeStateChanged += StateChanged;
        EditorApplication.delayCall += CheckCancelled;
    }

    internal static void Launch(Entry entry)
    {
        if (!CanLaunch || entry == null) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.ScenePath);
        if (!scene || SceneUtilityIndex(entry.ScenePath) < 0)
        {
            Debug.LogError("找不到可播放的场景 " + entry.ScenePath);
            return;
        }
        SessionState.SetString(Last, entry.Key);
        if (Running)
        {
            SegmentPractice.SwitchTo(entry);
            FocusGame();
            return;
        }
        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetString(Previous, previous ? AssetDatabase.GetAssetPath(previous) : "");
        SessionState.SetBool(Starting, true);
        SessionState.SetString(SegmentPractice.SessionKey, entry.Key);
        EditorSceneManager.playModeStartScene = scene;
        try
        {
            EditorApplication.EnterPlaymode();
            EditorApplication.delayCall += CheckCancelled;
        }
        catch { Clear(); throw; }
    }

    static int SceneUtilityIndex(string path) =>
        UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(path);

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Starting, false))
        {
            RestoreScene();
            FocusGame();
        }
        if (state == PlayModeStateChange.EnteredEditMode) Clear();
    }

    static void CheckCancelled()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) Clear();
    }

    static void RestoreScene()
    {
        if (!SessionState.GetBool(Starting, false)) return;
        string original = SessionState.GetString(Previous, "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(original)
            ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(original);
        SessionState.EraseBool(Starting);
        SessionState.EraseString(Previous);
    }

    static void Clear()
    {
        RestoreScene();
        SessionState.EraseString(SegmentPractice.SessionKey);
    }

    static void FocusGame()
    {
        var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        if (type != null) EditorWindow.GetWindow(type).Focus();
    }
}

internal sealed class SegmentPracticeWindow : EditorWindow
{
    [MenuItem("宣纸帘/分段试玩", false, 2)]
    [MenuItem("宣纸帘/工位试玩/全部环节…", false, 1)]
    static void ShowWindow()
    {
        var window = GetWindow<SegmentPracticeWindow>("分段试玩");
        window.minSize = new Vector2(415, 355);
        window.Show();
    }

    static readonly string[] Days = { "全部", "第一天", "第二天", "第三天", "第四天", "第五天" };
    [SerializeField] string query = "";
    [SerializeField] int day, group;
    [SerializeField] Vector2 scroll;
    string[] groups;
    readonly List<Entry> visible = new();
    readonly Dictionary<Entry, (GUIContent title, GUIContent hint)> labels = new();
    GUIStyle titleStyle, small, heading, badge;
    bool busy;
    string error;

    void OnEnable()
    {
        var names = new List<string> { "全部分类" };
        foreach (var item in SegmentPractice.Entries)
        {
            if (!names.Contains(item.Group)) names.Add(item.Group);
            labels[item] = (new GUIContent(item.Title, item.Title), new GUIContent(item.Hint, item.Hint));
        }
        groups = names.ToArray();
        group = Mathf.Clamp(group, 0, groups.Length - 1);
        Filter();
        EditorApplication.playModeStateChanged += OnPlayState;
    }

    void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayState;
    void OnPlayState(PlayModeStateChange _) => Repaint();
    void OnInspectorUpdate()
    {
        if (busy == SegmentPractice.Busy && error == SegmentPractice.Error) return;
        busy = SegmentPractice.Busy;
        error = SegmentPractice.Error;
        Repaint();
    }

    static string Keywords(Entry item)
    {
        string aliases = item.Group switch
        {
            "北街奇遇" => "支线 对话",
            "集市与支线" => "对话",
            "编帘与刷漆" => "小游戏 minigame 手艺 工坊",
            "采竹与篾竹" or "阴干与装饰" => "小游戏 minigame 工坊",
            "老周返修" => "对话 第四天 纸坊",
            "艾琳教学" => "对话 第五天",
            "收工与结局" => "结算",
            _ => ""
        };
        if (item.Title.Contains("富商")) aliases += " 东边商人";
        if (item.Title.Contains("请证明")) aliases += " 补贴 登记员";
        if (item.Title.Contains("过招") || item.Title.Contains("风波")) aliases += " 斗殴 打架 阿旺";
        if (item.Title.Contains("抽竹丝")) aliases += " 抽丝";
        if (item.Title.Contains("舅舅")) aliases += " 对话 找舅舅";
        return aliases;
    }

    void Filter()
    {
        visible.Clear();
        string[] terms = query.Trim().Split(new[] { ' ', '　' }, StringSplitOptions.RemoveEmptyEntries);
        for (int index = 1; index < groups.Length; index++)
        {
            if (group > 0 && index != group) continue;
            foreach (var item in SegmentPractice.Entries)
            {
                if (item.Group != groups[index] || day != 0 && item.Day != day) continue;
                string text = item.Group + " " + Days[item.Day] + " " + item.Title + " " + item.Hint + " " + Keywords(item);
                if (Array.TrueForAll(terms, term => text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0))
                    visible.Add(item);
            }
        }
    }

    void OnGUI()
    {
        titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
        small ??= new GUIStyle(EditorStyles.miniLabel) { fontSize = 11, clipping = TextClipping.Clip };
        heading ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        badge ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
        bool playing = SegmentPracticeLaunch.Running;
        bool available = SegmentPracticeLaunch.CanLaunch;
        var last = SegmentPracticeLaunch.LastEntry;
        var accent = EditorGUIUtility.isProSkin ? new Color(.52f, .84f, .68f) : new Color(.12f, .38f, .28f);
        heading.normal.textColor = accent;
        badge.normal.textColor = accent;
        GUILayout.Space(9);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(9);
            GUILayout.Label("分段试玩", titleStyle, GUILayout.Height(24));
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(!available || last == null))
                if (GUILayout.Button(playing ? "重玩本段" : "重玩上次", GUILayout.Width(82), GUILayout.Height(23)))
                    Launch(last);
            if (playing && GUILayout.Button("结束试玩", GUILayout.Width(76), GUILayout.Height(23)))
            {
                EditorApplication.ExitPlaymode();
                GUIUtility.ExitGUI();
            }
            GUILayout.Space(9);
        }
        string status = last == null ? "选择环节自动进入播放，试玩进度不会写入存档。" :
            (playing ? SegmentPractice.Busy ? "准备中　" : "正在试玩　" : "上次试玩　") +
            Days[last.Day] + "  /  " + last.Title;
        EditorGUILayout.LabelField("  " + status, EditorStyles.miniLabel);
        if (playing && !string.IsNullOrEmpty(SegmentPractice.Error))
            EditorGUILayout.HelpBox(SegmentPractice.Error, MessageType.Error);
        else if (EditorApplication.isPlaying && !playing)
            EditorGUILayout.HelpBox("请先停止当前播放，再从列表启动独立试玩。", MessageType.Info);
        else if (EditorApplication.isPaused)
            EditorGUILayout.HelpBox("请先取消暂停。", MessageType.Info);
        GUILayout.Space(4);
        EditorGUI.BeginChangeCheck();
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            group = EditorGUILayout.Popup(group, groups, EditorStyles.toolbarPopup, GUILayout.Width(112));
            GUI.SetNextControlName("SegmentSearch");
            query = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("重置", EditorStyles.toolbarButton, GUILayout.Width(42)))
            {
                query = "";
                day = group = 0;
                GUI.FocusControl(null);
                GUI.changed = true;
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(7);
            day = GUILayout.Toolbar(day, Days, GUILayout.Height(24));
            GUILayout.Space(7);
        }
        if (EditorGUI.EndChangeCheck()) { scroll = Vector2.zero; Filter(); }
        if (available && visible.Count > 0 && GUI.GetNameOfFocusedControl() == "SegmentSearch" &&
            Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
            Launch(visible[0]);

        EditorGUILayout.LabelField($"  {visible.Count} 个环节　·　可按人名、工序或剧情搜索", EditorStyles.miniLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll, false, true);
        string section = null;
        if (visible.Count == 0) EditorGUILayout.HelpBox("没有匹配的环节，试试重置筛选。", MessageType.Info);
        foreach (var item in visible)
        {
            if (item.Group != section)
            {
                section = item.Group;
                var bar = EditorGUILayout.GetControlRect(false, 25);
                EditorGUI.DrawRect(bar, new Color(.23f, .52f, .4f, .11f));
                GUI.Label(new Rect(bar.x + 10, bar.y, bar.width - 12, bar.height), section, heading);
            }
            Rect row = EditorGUILayout.GetControlRect(false, 46f);
            if (row.yMax < scroll.y || row.yMin > scroll.y + position.height) continue;
            bool active = playing && last == item;
            if (active) EditorGUI.DrawRect(row, new Color(.23f, .52f, .4f, .18f));
            GUI.Label(new Rect(row.x + 4, row.y, 51, 46), Days[item.Day], badge);
            GUI.Label(new Rect(row.x + 62, row.y + 4, row.width - 135, 19), labels[item].title, EditorStyles.boldLabel);
            GUI.Label(new Rect(row.x + 62, row.y + 24, row.width - 135, 17), labels[item].hint, small);
            using (new EditorGUI.DisabledScope(!available))
                if (GUI.Button(new Rect(row.xMax - 67, row.y + 10, 58, 25), active ? "重玩" : "进入"))
                    Launch(item);
            EditorGUI.DrawRect(new Rect(row.x + 6, row.yMax, row.width - 12, 1), new Color(.5f, .5f, .5f, .17f));
        }
        EditorGUILayout.EndScrollView();
        GUILayout.Label("  切换或重玩会重置本次试玩。停止播放可回到原编辑场景。", EditorStyles.miniLabel);
    }

    static void Launch(Entry item)
    {
        SegmentPracticeLaunch.Launch(item);
        GUIUtility.ExitGUI();
    }
}
#endif
