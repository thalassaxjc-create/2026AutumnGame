using UnityEngine;
using UnityEngine.SceneManagement;

internal static class WorkshopStoryBootstrap
{
#if UNITY_EDITOR
    internal static void SetRecordingSpawn()
    {
        if (SegmentPractice.Requested) SegmentPractice.Initialize();
        else if (WorkshopOrderGuide.DayThreeRecordingRequested)
            SceneTransitionState.PendingSpawnId = SceneTransitionState.SpawnHomeExteriorEast;
    }
#endif

    internal static void ResetSession()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        WorkshopOrder.Current = null;
    }

    internal static void StartStory()
    {
        if (WorkshopPracticeMode.Enabled)
            return;
#if UNITY_EDITOR
        if (!SegmentPractice.Active && UnityEditor.SessionState.GetBool("BambooHarvest.StartPreview", false))
            return;
#endif
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || GamePersistence.GameSessionBootstrap.IsSwitching)
            return;

        if (WorkshopOrder.Current == null)
        {
#if UNITY_EDITOR
            if (SegmentPractice.Active) return;
#endif
            if (scene.name != SceneTransitionState.WorldSceneName)
                return;
            var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
            if (settings == null)
            {
                Debug.LogError("找不到 WorkshopOrderSettings 订单配置。");
                return;
            }
#if UNITY_EDITOR
            if (WorkshopOrderGuide.DayThreeRecordingRequested)
            {
                WorkshopInventory.StartFirstDay();
                UnityEditor.SessionState.EraseBool(WorkshopOrderGuide.DayThreeRecordingKey);
                WorkshopOrder.Current = WorkshopOrder.StartDayThreeRecording(settings);
                GamePersistence.GameSessionBootstrap.AdoptLegacyRecording();
            }
            else
#endif
            {
                WorkshopOrder.Current = GamePersistence.GameSessionBootstrap.InitializeLegacyNewGame(settings);
            }
        }

        WorkshopOrderGuide.AttachSessionScene(scene);
    }

}
