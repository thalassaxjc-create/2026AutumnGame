using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GamePersistence
{
    public enum SaveRequestStatus { Saved, Unsafe, Busy, FileFailure, CaptureFailure }

    public sealed class SaveRequestResult
    {
        public SaveRequestStatus Status { get; internal set; }
        public bool Success => Status == SaveRequestStatus.Saved;
        public SaveBlockReason BlockReason { get; internal set; }
        public SaveError FileError { get; internal set; }
        public string Message { get; internal set; }
        public SaveRecord Record { get; internal set; }
        public string SaveId => Record?.SaveId;
        public DateTimeOffset? SavedAtUtc => Record?.SavedAtUtc;
    }

    /// <summary>Single main-thread writer. UI integration is deliberately left to the next stage.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class SaveManager : MonoBehaviour
    {
        static SaveManager instance;
        readonly SaveSchedule schedule = new();
        SaveFileStore store;
        WorkshopOrderSettings storeRules;
        bool injectedStore;
        int generation = -1;
        bool writing;
        int sessionChangedFrame = -1;
        public static SaveManager Instance => instance;
        public bool IsSaving => writing;
        public bool HasPendingAutomaticSave => schedule.Pending;
        public SaveRequestResult LastAutomaticResult { get; private set; }

        // Dependency injection for isolated tests; default driver always uses unscaled real frame time/focus.
        public interface IFrameClock { double DeltaSeconds { get; } bool Focused { get; } }
        public IFrameClock FrameClock { private get; set; }

        internal static void EnsureCreated()
        {
            if (instance != null) return;
            instance = FindFirstObjectByType<SaveManager>(FindObjectsInactive.Include);
            if (instance != null) return;
            var root = new GameObject("SaveManager");
            DontDestroyOnLoad(root); instance = root.AddComponent<SaveManager>();
        }
        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject);
        }
        void OnDestroy() { if (instance == this) instance = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        /// <summary>Optional injected repository; never changes gameplay data or creates a second writer.</summary>
        public void ConfigureStore(SaveFileStore repository)
        {
            if (writing) throw new InvalidOperationException("正在保存。");
            store = repository ?? throw new ArgumentNullException(nameof(repository));
            injectedStore = true;
        }
        void SynchronizeSession()
        {
            if (generation == GameSessionBootstrap.Generation) return;
            generation = GameSessionBootstrap.Generation;
            sessionChangedFrame = Time.frameCount;
            schedule.Reset(); LastAutomaticResult = null;
        }
        void LateUpdate()
        {
            SynchronizeSession();
            // Never charge the frame that installed a new/restored session or save during its initialization.
            if (sessionChangedFrame == Time.frameCount) return;
            double delta = FrameClock?.DeltaSeconds ?? Time.unscaledDeltaTime;
            if (double.IsNaN(delta) || double.IsInfinity(delta) || delta < 0) return;
            bool eligible = SaveSafety.CanAccumulate(FrameClock?.Focused ?? Application.isFocused);
            if (eligible) GameSessionBootstrap.AccumulatePlayTime(delta);
            if (GameSessionBootstrap.IsSwitching || string.IsNullOrEmpty(GameSessionBootstrap.PlaythroughId)) return;
            var context = GameSessionBootstrap.GetSaveContext();
            if (!writing && schedule.Step(context.AutoSaveElapsedSeconds, delta, eligible, true) &&
                SaveSafety.Check(out _) == SaveBlockReason.None)
            {
                LastAutomaticResult = Save(true);
                schedule.Completed(LastAutomaticResult.Success);
            }
        }

        public SaveRequestResult SaveManual() => Save(false);

        SaveRequestResult Save(bool automatic)
        {
            if (writing) return new SaveRequestResult { Status = SaveRequestStatus.Busy, Message = "已有存档正在写入。" };
            SynchronizeSession();
            var reason = SaveSafety.Check(out string message);
            if (reason != SaveBlockReason.None)
                return new SaveRequestResult { Status = SaveRequestStatus.Unsafe, BlockReason = reason, Message = message };
            writing = true;
            try
            {
                var player = SessionSceneAccess.Player(SceneManager.GetActiveScene());
                if (player == null) return new SaveRequestResult { Status = SaveRequestStatus.Unsafe,
                    BlockReason = SaveBlockReason.NoPlayer, Message = "当前场景玩家尚未就绪。" };
                var snapshot = GameStateSnapshots.Capture(player);
                var context = GameSessionBootstrap.GetSaveContext();
                // The saved automatic generation starts a new cycle; commit the live reset only after successful IO.
                if (automatic) context.AutoSaveElapsedSeconds = 0;
                if (!injectedStore && (store == null || storeRules != WorkshopOrder.Current.SnapshotSettings))
                {
                    storeRules = WorkshopOrder.Current.SnapshotSettings;
                    store = new SaveFileStore(storeRules);
                }
                var saved = automatic ? store.SaveAutomatic(snapshot, context) : store.SaveManual(snapshot, context);
                if (!saved.Success) return new SaveRequestResult { Status = SaveRequestStatus.FileFailure,
                    FileError = saved.Error, Message = saved.Message };
                if (automatic) GameSessionBootstrap.CompleteAutomaticSave();
                return new SaveRequestResult { Status = SaveRequestStatus.Saved, Record = saved.Value, Message = "保存成功。" };
            }
            catch (Exception error)
            {
                return new SaveRequestResult { Status = SaveRequestStatus.CaptureFailure, Message = error.Message };
            }
            finally { writing = false; }
        }
    }
}
