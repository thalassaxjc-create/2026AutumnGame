using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// A direct launch uses the existing practice sandbox for one Play session.
// Neither the current editing scene nor the player's workshop is changed.
[InitializeOnLoad]
internal static class WeavingTablePreviewMenu
{
    const string Menu = "宣纸帘/俯视编帘试玩/";
    const string Pending = "GuiLian.LoomPreview.Pending";
    const string PreviousScene = "GuiLian.LoomPreview.StartScene";
    const string Practice = "GuiLian.LoomPreview.Practice";
    const string Recording = "GuiLian.LoomPreview.Recording";

    static WeavingTablePreviewMenu()
    {
        EditorApplication.playModeStateChanged += StateChanged;
        if (SessionState.GetInt(Pending, 0) != 0) EditorApplication.update += WaitForWorkshop;
    }

    [MenuItem(Menu + "第一天", false, 1)]
    static void DayOne() => Launch(1);
    [MenuItem(Menu + "第二天", false, 2)]
    static void DayTwo() => Launch(2);
    [MenuItem(Menu + "第三天", false, 3)]
    static void DayThree() => Launch(3);

    [MenuItem(Menu + "第一天", true)]
    [MenuItem(Menu + "第二天", true)]
    [MenuItem(Menu + "第三天", true)]
    static bool Available() => !EditorApplication.isCompiling && !EditorApplication.isPaused &&
        SessionState.GetInt(Pending, 0) == 0 &&
        (!EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying && InWorkshop());

    static bool InWorkshop() => WorkshopPracticeMode.Enabled &&
        SceneManager.GetActiveScene().name == SceneTransitionState.WorkshopSceneName &&
        !SceneTransitionState.IsLocked && !GameFlowModalState.IsInteractionBlocked;

    static void Launch(int day)
    {
        if (!Available()) return;
        if (EditorApplication.isPlaying)
        {
            Open(day, false);
            return;
        }
        var workshop = AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneTransitionState.WorkshopScenePath);
        if (!workshop) throw new System.InvalidOperationException("找不到工坊场景。");
        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetString(PreviousScene, previous ? AssetDatabase.GetAssetPath(previous) : "");
        SessionState.SetBool(Practice, SessionState.GetBool(WorkshopPracticeMode.PreferenceKey, false));
        SessionState.SetBool(Recording, SessionState.GetBool(WorkshopOrderGuide.DayThreeRecordingKey, false));
        SessionState.SetInt(Pending, day);
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, true);
        SessionState.SetBool(WorkshopOrderGuide.DayThreeRecordingKey, false);
        EditorSceneManager.playModeStartScene = workshop;
        EditorApplication.update += WaitForWorkshop;
        EditorApplication.EnterPlaymode();
    }

    static void StateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredEditMode || change == PlayModeStateChange.ExitingPlayMode)
            RestoreLaunchSettings();
    }

    static void WaitForWorkshop()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            RestoreLaunchSettings();
            return;
        }
        if (!EditorApplication.isPlaying || !InWorkshop() || !Object.FindFirstObjectByType<PlayerController>()) return;
        int day = SessionState.GetInt(Pending, 0);
        RestoreLaunchSettings();
        if (day != 0) Open(day, true);
    }

    static void RestoreLaunchSettings()
    {
        EditorApplication.update -= WaitForWorkshop;
        if (SessionState.GetInt(Pending, 0) == 0) return;
        string path = SessionState.GetString(PreviousScene, "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        SessionState.SetBool(WorkshopPracticeMode.PreferenceKey, SessionState.GetBool(Practice, false));
        SessionState.SetBool(WorkshopOrderGuide.DayThreeRecordingKey, SessionState.GetBool(Recording, false));
        SessionState.EraseInt(Pending);
        SessionState.EraseString(PreviousScene);
        SessionState.EraseBool(Practice);
        SessionState.EraseBool(Recording);
    }

    static void Open(int day, bool standalone)
    {
        if (!WeavingTablePreview.Open(day, standalone)) return;
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
    }
}
