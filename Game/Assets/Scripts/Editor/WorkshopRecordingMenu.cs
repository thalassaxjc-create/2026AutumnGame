using UnityEditor;
using UnityEditor.SceneManagement;

static class WorkshopRecordingMenu
{
    const string DayThreePath = "宣纸帘/录制/第三天（435 元）";

    [InitializeOnLoadMethod]
    static void Register()
    {
        EditorApplication.playModeStateChanged -= ClearPendingStart;
        EditorApplication.playModeStateChanged += ClearPendingStart;
    }

    [MenuItem(DayThreePath)]
    static void StartDayThree()
    {
        if (!CanStartDayThree() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath);
        SessionState.SetBool(WorkshopOrderGuide.DayThreeRecordingKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(DayThreePath, true)]
    static bool CanStartDayThree() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        !EditorApplication.isCompiling;

    static void ClearPendingStart(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            SessionState.EraseBool(WorkshopOrderGuide.DayThreeRecordingKey);
    }
}
