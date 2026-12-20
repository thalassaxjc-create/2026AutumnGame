#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using GamePersistence;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Editor-only scene launches. No SaveContext is created for these in-memory orders.</summary>
public static class SegmentPractice
{
    public const string SessionKey = "GuiLian.Segments.Current";
    internal enum Start { Opening, Village, Morning, Home, Order, Production }
    public sealed class Entry
    {
        public readonly string Group, Title, Hint, ScenePath;
        public readonly int Day;
        public readonly string Key;
        internal readonly Start Phase;
        internal readonly Action<GameStateSnapshots.Prepared> Prepare;
        internal readonly Action<PlayerController> Enter;

        internal Entry(string group, string title, int day, string scene, string hint, Start phase,
            Action<GameStateSnapshots.Prepared> prepare, Action<PlayerController> enter)
        {
            Group = group;
            Title = title;
            Day = day;
            ScenePath = scene;
            Hint = hint;
            Phase = phase;
            Prepare = prepare;
            Enter = enter;
            Key = $"{group}/{day}/{title}";
        }
    }

    static IReadOnlyList<Entry> entries;
    public static IReadOnlyList<Entry> Entries => entries ??= WorkshopOrder.PracticeEntries();
    public static Entry Find(string key)
    {
        foreach (var item in Entries)
            if (item.Key == key) return item;
        return null;
    }

    internal static bool Requested => SessionState.GetString(SessionKey, "").Length > 0;
    static bool active;
    public static bool Active => Application.isPlaying && active;
    public static string Error { get; private set; }
    static Entry pending;
    static IntroCGPlayer intro;
    public static bool Busy => pending != null || SceneTransitionState.IsLoading || GameSessionBootstrap.IsSwitching;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        active = false;
        pending = null;
        Error = null;
        intro = null;
    }

    // BeforeSceneLoad runs before harvest, NPC and scene-spawn Awake callbacks.
    internal static void Initialize()
    {
        active = true;
        try
        {
            var item = Find(SessionState.GetString(SessionKey, ""));
            if (item == null) throw new InvalidOperationException("试玩条目已变更，请停止播放并重新选择。");
            Install(item, Prepare(item));
        }
        catch (Exception e) { Fail(e); }
    }

    static GameStateSnapshots.Prepared Prepare(Entry item)
    {
        if (!Application.CanStreamedLevelBeLoaded(item.ScenePath))
            throw new InvalidOperationException("请检查构建场景列表中的 " + item.ScenePath);
        var settings = Resources.Load<WorkshopOrderSettings>("WorkshopOrderSettings");
        var state = GameStateSnapshots.PrepareNew(settings);
        state.Order.PreparePracticeDay(item);
        item.Prepare?.Invoke(state);
        // Backfilled actions must not interrupt the requested page with old photos or notifications.
        Check(state.Order.Days == item.Day, item.Title + "的日期");
        state.Order.Journal.Unread.Clear();
        state.Order.Journal.Unphotographed.Clear();
        return state;
    }

    static void Install(Entry item, GameStateSnapshots.Prepared state)
    {
        Error = null;
        pending = item;
        SessionState.SetString(SessionKey, item.Key);
        SceneTransitionState.FailLoad();
        GameStateSnapshots.InstallPrepared(state, false);
    }

    // Only the Play session opened by this window may be replaced. Each jump runs a
    // fresh Single load (including same-scene retries) so in-flight views cannot leak.
    public static void SwitchTo(Entry item)
    {
        if (!Application.isPlaying || !Active || Busy || item == null) return;
        try
        {
            var state = Prepare(item);
            var previous = SceneManager.GetActiveScene();
            if (SceneManager.LoadSceneAsync(item.ScenePath, LoadSceneMode.Single) == null)
                throw new InvalidOperationException("无法启动场景 " + item.ScenePath);
            if (intro != null)
            {
                intro.gameObject.SetActive(false);
                Object.Destroy(intro.gameObject);
                intro = null;
            }
            foreach (var root in previous.GetRootGameObjects())
                if (root.activeSelf) root.SetActive(false);
            AilinLessonTalk.CancelForSessionSwitch();
            AilinDanmaku.Stop();
            GameFlowModalState.ResetForSessionSwitch();
            InteractionPromptUI.HideImmediate();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Install(item, state);
        }
        catch (Exception e) { Fail(e); }
    }

    internal static void OnGuideReady(WorkshopOrderGuide guide)
    {
        if (Active && pending != null)
            guide.StartCoroutine(EnterAfterStart(guide, pending));
    }

    static IEnumerator EnterAfterStart(WorkshopOrderGuide guide, Entry item)
    {
        // Let station Start, the first LateUpdate of the settlement and the camera run.
        yield return null;
        try
        {
            if (guide.gameObject.scene.path != item.ScenePath)
                throw new InvalidOperationException("启动场景与选定环节不符，请停止播放后重试。");
            var player = Required<PlayerController>();
            Physics.SyncTransforms();
            GameStateSnapshots.RefreshInstalled();
            item.Enter?.Invoke(player);
            pending = null;
        }
        catch (Exception e) { Fail(e); }
    }

    static void Fail(Exception error)
    {
        pending = null;
        Error = error.Message;
        Debug.LogException(error);
    }

    internal static T Required<T>() where T : Component =>
        Object.FindFirstObjectByType<T>() ?? throw new InvalidOperationException($"当前场景缺少 {typeof(T).Name}。");

    internal static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("没能打开「" + name + "」，请检查对应的工位或剧情条件。");
    }

    internal static void MoveNear(PlayerController player, Vector3 target)
    {
        if (!TryMoveNear(player, target))
            throw new InvalidOperationException("附近没有安全落脚点 " + target);
    }

    static bool TryMoveNear(PlayerController player, Vector3 target)
    {
        if (!SessionSceneAccess.TrySpawnPosition(player, target, out var safe)) return false;
        player.RestoreLocationSnapshot(new PlayerController.LocationSnapshot {
            ScenePath = player.gameObject.scene.path, Position = safe, Rotation = Quaternion.identity
        });
        if (Camera.main) Camera.main.GetComponent<CameraFollow>()?.SnapToTarget();
        return true;
    }

    internal static T Talk<T>(PlayerController player, string name = null, VillageMarketDialogue.Role? role = null)
        where T : MonoBehaviour
    {
        foreach (var speaker in Object.FindObjectsByType<NpcDialogueInteraction>(FindObjectsSortMode.None))
        {
            if (speaker.DialogueEntryPointComponent is not T script) continue;
            if (role.HasValue && (script is not VillageMarketDialogue market || market.MerchantRole != role)) continue;
            if (name != null && speaker.name != name && speaker.GetComponent<NpcCharacter>()?.DisplayName != name) continue;
            // Use the actual interaction, including the camera, journal, movement lock and close callback.
            float distance = Mathf.Min(1.25f, speaker.InteractionRadius * .78f);
            foreach (Vector3 offset in Approaches)
            {
                if (TryMoveNear(player, speaker.transform.position + offset * distance) &&
                    speaker.TryBeginInteraction()) return script;
            }
            throw new InvalidOperationException("无法与 " + speaker.name + " 开始对话。");
        }
        throw new InvalidOperationException("场景中未找到对话角色 " + (name ?? role?.ToString() ?? typeof(T).Name));
    }

    static readonly Vector3[] Approaches = { Vector3.back, Vector3.left, Vector3.right, Vector3.forward };

    internal static void OpenComputer(PlayerController player, bool shop = false)
    {
        var computer = Required<WorkshopComputer>();
        MoveNear(player, computer.transform.position + Vector3.back);
        computer.Open();
        if (shop) computer.Screen.ShowShop();
        else computer.Screen.ShowOrders();
        Check(GameFlowModalState.IsModalOpen, "工坊电脑");
    }

    internal static void OpenPattern(PlayerController player, CurtainPatternKind kind)
    {
        var station = Required<PatternStationTrigger>();
        MoveNear(player, station.transform.position);
        station.Open(WorkshopOrder.Current);
        if (kind != CurtainPatternKind.None)
            station.GetComponentInChildren<CurtainPatternView>().Select(kind);
        Check(station.IsOpen && (kind == CurtainPatternKind.None || WorkshopOrder.Current.PatternDraft?.Kind == kind), "纹样台");
    }

    internal static void OpenTrim(PlayerController player, CurtainEdgeStyle style)
    {
        var station = Required<VermilionTrimStation>();
        MoveNear(player, station.transform.position);
        station.Open(WorkshopOrder.Current);
        if (style != CurtainEdgeStyle.None)
            station.GetComponentInChildren<VermilionTrimView>().Select(style);
        Check(station.IsOpen && (style == CurtainEdgeStyle.None || WorkshopOrder.Current.TrimDraft?.Style == style), "上漆边");
    }

    internal static void OpenRhythm(PlayerController player, bool weave)
    {
        if (weave)
        {
            var station = Required<WeavingStationTrigger>();
            MoveNear(player, station.transform.position);
            if (WorkshopOrder.Current.IsTeachingDay) station.StartTeaching(player, true);
            else station.OpenFor(player, true);
            Check(station.IsMinigameOpen, "编帘");
        }
        else
        {
            var station = Required<LacquerStationTrigger>();
            MoveNear(player, station.transform.position);
            station.OpenFor(player, true);
            Check(station.IsMinigameOpen, "刷大漆");
        }
    }

    internal static void OpenBamboo(PlayerController player)
    {
        var station = Required<BambooWorkbench>();
        MoveNear(player, station.transform.position);
        Check(WorkshopOrder.Current.IsTeachingDay ? station.OpenLesson() :
            station.Open(true, BambooCraftSession.Current.Stage, false), "篾竹");
    }

    internal static void Harvest(PlayerController player, bool pickup)
    {
        ChopableBamboo target = null;
        float best = float.MaxValue;
        foreach (var stalk in Required<BambooHarvest>().GetComponentsInChildren<ChopableBamboo>())
        {
            float distance = (stalk.transform.position - BambooHarvest.PathAnchor).sqrMagnitude;
            if (!stalk.CanChop || distance >= best) continue;
            target = stalk;
            best = distance;
        }
        Check(target != null, "青竹林");
        MoveNear(player, target.transform.position + Vector3.back * 1.3f);
        if (!pickup) return;
        for (int i = 0; i < target.ChopsToFell; i++)
            Check(target.TryChop(player.transform.position), "砍倒青竹");
        target.StartCoroutine(StandByDrop());

        IEnumerator StandByDrop()
        {
            while (target && !target.CanPickup) yield return null;
            if (target && player) MoveNear(player, target.InteractPoint + Vector3.back * .75f);
        }
    }

    internal static void PlayIntro(PlayerController player)
    {
        intro = IntroCGPlayer.Create(Resources.Load<IntroCGSettings>(IntroCGPlayer.SettingsPath));
        player.StartCoroutine(Play());
        IEnumerator Play()
        {
            yield return intro.Play();
            if (intro != null) Object.Destroy(intro.gameObject);
            intro = null;
        }
    }
}
#endif
