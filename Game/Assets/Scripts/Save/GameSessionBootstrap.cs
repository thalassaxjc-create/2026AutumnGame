using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GamePersistence
{
    /// <summary>One transactional session entry; existing menu/buttons remain unchanged.</summary>
    public sealed class GameSessionBootstrap : MonoBehaviour
    {
        static GameSessionBootstrap instance;
        static SaveContext current;
        public static int Generation { get; private set; }
        public static bool IsSwitching { get; private set; }
        public static bool IsRestoring { get; private set; }
        public static string PlaythroughId => Application.isPlaying && WorkshopOrder.Current != null ? current?.PlaythroughId : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; current = null; Generation = 0; IsSwitching = IsRestoring = false; }

        internal static void AccumulatePlayTime(double seconds)
        {
            if (current == null || IsSwitching || seconds <= 0) return;
            current.ActivePlaySeconds += seconds;
            current.AutoSaveElapsedSeconds += seconds;
        }
        internal static void CompleteAutomaticSave() { if (current != null) current.AutoSaveElapsedSeconds = 0; }
        static void SessionCommitted()
        {
            Generation++;
            SaveSafety.SessionCommitted();
            SaveManager.EnsureCreated();
        }

        public static SaveContext GetSaveContext()
        {
            if (!Application.isPlaying || IsSwitching || current == null || WorkshopOrder.Current == null)
                throw new InvalidOperationException("当前没有可导出的稳定游戏会话。");
            return new SaveContext { PlaythroughId = current.PlaythroughId,
                ActivePlaySeconds = current.ActivePlaySeconds, AutoSaveElapsedSeconds = current.AutoSaveElapsedSeconds };
        }

        public static SessionLaunchOperation StartNewGame(WorkshopOrderSettings rules = null, SessionSceneAccess scenes = null,
            bool openingAlreadyShown = false) => Launch(null, rules, scenes, false, openingAlreadyShown);

        public static SessionLaunchOperation Load(SaveRecord record, WorkshopOrderSettings rules = null, SessionSceneAccess scenes = null) =>
            record == null ? SessionLaunchOperation.Failed(SessionLaunchError.InvalidSave, "没有有效存档。") : Launch(record, rules, scenes, false);

        public static SessionLaunchOperation Load(SaveResult<SaveRecord> read, WorkshopOrderSettings rules = null, SessionSceneAccess scenes = null)
        {
            if (read == null || !read.Success)
                return SessionLaunchOperation.Failed(SessionLaunchError.InvalidSave, read?.Message ?? "没有有效存档。", read?.Error ?? SaveError.InvalidArgument);
            return Launch(read.Value, rules, scenes, read.UsedBackup);
        }

        static SessionLaunchOperation Launch(SaveRecord source, WorkshopOrderSettings rules, SessionSceneAccess scenes, bool backup,
            bool openingAlreadyShown = false)
        {
            if (!Application.isPlaying) return SessionLaunchOperation.Failed(SessionLaunchError.NotPlaying, "请在 Play 模式启动游戏会话。");
            if (IsSwitching || SceneTransitionState.IsLoading || SceneManager.sceneCount != 1 || SaveManager.Instance?.IsSaving == true)
                return SessionLaunchOperation.Failed(SessionLaunchError.Busy, "场景切换尚未完成。");
            if (WorkshopPracticeMode.IsSandbox || VillageSpottedGrove.IsSneaking || WorkshopOrder.Current?.HasUnconfirmedRhythm == true || RhythmOpen())
                return SessionLaunchOperation.Failed(SessionLaunchError.UnsafePoint, "请先退出工位试玩、节奏小游戏或限时交互，再切换会话。");

            GameStateSnapshots.Prepared prepared;
            string path;
            SaveRecord record = null;
            try
            {
                rules = rules != null ? rules : Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
                if (rules == null) throw new InvalidOperationException("缺少订单配置。");
                if (source == null) { prepared = GameStateSnapshots.PrepareNew(rules); path = SceneTransitionState.WorldScenePath; }
                else
                {
                    // Revalidate and deep-copy the mutable file-layer result before any active-state change.
                    record = SaveFileCodec.Decode(SaveFileCodec.Encode(source, rules), rules);
                    if (record.Snapshot.Location == null) throw new InvalidOperationException("存档缺少正式场景和玩家位置，未改变当前游戏。");
                    path = record.Snapshot.Location.ScenePath;
                    prepared = GameStateSnapshots.Prepare(record.Snapshot, rules);
                }
                if (!SceneTransitionManager.CanLoadSessionScene(path))
                    return SessionLaunchOperation.Failed(SessionLaunchError.InvalidScene, "存档目标场景未加入构建列表或不是正式游戏场景。");
            }
            catch (Exception error)
            {
                return SessionLaunchOperation.Failed(SessionLaunchError.InvalidSave, error.Message,
                    error is SaveDataException data ? data.Error : SaveError.InvalidSnapshot);
            }
            if (instance == null)
            {
                var root = new GameObject("GameSessionBootstrap");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<GameSessionBootstrap>();
            }
            var operation = new SessionLaunchOperation();
            IsSwitching = true; IsRestoring = record != null;
            instance.StartCoroutine(instance.Switch(prepared, record, scenes ?? new SessionSceneAccess(), operation, backup, openingAlreadyShown));
            return operation;
        }

        static bool RhythmOpen()
        {
            foreach (var game in FindObjectsByType<WeavingMinigameController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (game.IsOpen) return true;
            foreach (var game in FindObjectsByType<LacquerMinigameController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (game.IsOpen) return true;
            return false;
        }

        IEnumerator Switch(GameStateSnapshots.Prepared prepared, SaveRecord record, SessionSceneAccess scenes,
            SessionLaunchOperation result, bool usedBackup, bool openingAlreadyShown)
        {
            Scene oldScene = SceneManager.GetActiveScene();
            var oldData = GameStateSnapshots.RetainCurrent();
            SaveContext oldContext = current;
            var roots = new List<GameObject>();
            float oldScale = Time.timeScale;
            bool oldCursor = Cursor.visible;
            CursorLockMode oldLock = Cursor.lockState;
            string path = record?.Snapshot.Location.ScenePath ?? SceneTransitionState.WorldScenePath;
            AsyncOperation loading = null;
            Scene candidate = default;
            Exception failure = null;
            bool fallback = false;
            try
            {
                SceneTransitionState.BeginLoad(null);
                Time.timeScale = 0;
                // Retain the old scene until the target has initialized and passed validation.
                foreach (var root in oldScene.GetRootGameObjects())
                    if (root.activeSelf) { roots.Add(root); root.SetActive(false); }
                AilinLessonTalk.CancelForSessionSwitch();
                AilinDanmaku.Stop();
                GameFlowModalState.ResetForSessionSwitch();
                GameStateSnapshots.InstallPrepared(prepared, false);
                loading = scenes.Load(path);
                if (loading == null) throw new InvalidOperationException("目标场景未能开始加载。");
            }
            catch (Exception error) { failure = error; }
            if (failure == null)
            {
                while (!loading.isDone) yield return null;
                try
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene scene = SceneManager.GetSceneAt(i);
                        if (scene.handle != oldScene.handle && scene.path == path && scene.isLoaded) candidate = scene;
                    }
                    string error = null;
                    if (!candidate.IsValid() || !scenes.Validate(candidate, out error))
                        throw new InvalidOperationException(candidate.IsValid() ? error : "目标场景加载失败。");
                    SceneManager.SetActiveScene(candidate);
                    var player = SessionSceneAccess.Player(candidate);
                    if (record != null) fallback = SessionSceneAccess.RestorePosition(candidate, player, record.Snapshot.Location);
                    WorkshopOrderGuide.AttachSessionScene(candidate, openingAlreadyShown);
                    Physics.SyncTransforms();
                }
                catch (Exception error) { failure = error; }
            }
            if (failure == null)
            {
                AsyncOperation unloading = null;
                try
                {
                    unloading = scenes.Unload(oldScene);
                    if (unloading == null) throw new InvalidOperationException("旧场景无法释放。");
                }
                catch (Exception error) { failure = error; }
                if (unloading != null) while (!unloading.isDone) yield return null;
            }
            if (failure != null)
            {
                yield return Rollback(oldScene, candidate, roots, oldData, oldContext, oldScale, oldCursor, oldLock, result, failure);
                yield break;
            }

            try
            {
                current = record == null ? new SaveContext { PlaythroughId = SaveContext.NewPlaythroughId() }
                    : new SaveContext { PlaythroughId = record.PlaythroughId, ActivePlaySeconds = record.ActivePlaySeconds,
                        AutoSaveElapsedSeconds = record.AutoSaveElapsedSeconds };
                GreenBambooBag.ReleaseLegacyViewForSession();
                GameStateSnapshots.RefreshInstalled();
                Time.timeScale = 1;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                var activePlayer = SessionSceneAccess.Player(candidate);
                if (!GameFlowModalState.IsModalOpen && activePlayer != null) activePlayer.enabled = true;
                SceneTransitionState.PendingSpawnId = null;
                SceneTransitionState.MustLeaveTrigger = activePlayer != null && SceneTransitionManager.IsInsideAnyDoor(activePlayer.transform);
                SceneTransitionState.WaitForInteractRelease = true;
                SceneTransitionState.FinishLoad();
                if (Camera.main != null) Camera.main.GetComponent<CameraFollow>()?.SnapToTarget();
                IsSwitching = IsRestoring = false;
                SessionCommitted();
                result.Complete(new SessionLaunchResult { PlaythroughId = current.PlaythroughId, UsedSafeSpawn = fallback, UsedBackup = usedBackup,
                    Message = fallback ? "已恢复游戏；原位置不可用，已使用安全出生位置。" : "游戏会话已就绪。" });
            }
            catch (Exception error)
            {
                SceneTransitionState.IsLoading = true;
                Time.timeScale = 0;
                IsSwitching = IsRestoring = false;
                result.Complete(new SessionLaunchResult { Error = SessionLaunchError.RollbackFailed,
                    Message = "目标场景已加载，但界面初始化失败；已暂停交互：" + error.Message });
            }
        }

        IEnumerator Rollback(Scene oldScene, Scene candidate, List<GameObject> roots, GameStateSnapshots.Prepared oldData,
            SaveContext oldContext, float scale, bool cursor, CursorLockMode cursorLock, SessionLaunchOperation result, Exception reason)
        {
            Exception rollbackError = null;
            AsyncOperation unload = null;
            try
            {
                if (candidate.IsValid() && candidate.isLoaded)
                {
                    if (oldScene.IsValid() && oldScene.isLoaded) SceneManager.SetActiveScene(oldScene);
                    foreach (var root in candidate.GetRootGameObjects()) root.SetActive(false);
                    unload = SceneManager.UnloadSceneAsync(candidate);
                }
            }
            catch (Exception error) { rollbackError = error; }
            if (unload != null) while (!unload.isDone) yield return null;
            try
            {
                if (!oldScene.IsValid() || !oldScene.isLoaded || rollbackError != null)
                    throw new InvalidOperationException("旧场景未能保留，已锁定交互以防部分恢复状态继续运行。", rollbackError);
                GameFlowModalState.ResetForSessionSwitch();
                GameStateSnapshots.InstallPrepared(oldData, false);
                current = oldContext;
                SceneManager.SetActiveScene(oldScene);
                foreach (var root in roots) if (root != null) root.SetActive(true);
                GameStateSnapshots.RefreshInstalled();
                Time.timeScale = scale;
                Cursor.visible = cursor; Cursor.lockState = cursorLock;
                SceneTransitionState.FailLoad();
                SceneTransitionState.WaitForInteractRelease = true;
                var player = SessionSceneAccess.Player(oldScene);
                if (player != null && !GameFlowModalState.IsModalOpen) player.enabled = true;
            }
            catch (Exception error) { rollbackError = error; SceneTransitionState.IsLoading = true; Time.timeScale = 0; }
            IsSwitching = IsRestoring = false;
            result.Complete(new SessionLaunchResult { Error = rollbackError == null ? SessionLaunchError.LoadFailed : SessionLaunchError.RollbackFailed,
                RolledBack = rollbackError == null, PlaythroughId = current?.PlaythroughId,
                Message = rollbackError == null ? "会话加载失败，已回到原游戏：" + reason.Message : rollbackError.Message });
        }

        // Existing scene startup keeps its original narrative order, while using the same complete business reset.
        internal static WorkshopOrder InitializeLegacyNewGame(WorkshopOrderSettings rules)
        {
            var prepared = GameStateSnapshots.PrepareNew(rules);
            GameStateSnapshots.InstallPrepared(prepared, true);
            current = new SaveContext { PlaythroughId = SaveContext.NewPlaythroughId() };
            SessionCommitted();
            return prepared.Order;
        }

        internal static void AdoptLegacyRecording()
        {
            current = new SaveContext { PlaythroughId = SaveContext.NewPlaythroughId() };
            SessionCommitted();
        }
    }
}
