using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>In-memory schema only. No file IO, serializer, scheduling or UI integration.</summary>
[Serializable]
public sealed class GameStateSnapshot
{
    public const int CurrentVersion = 1;
    public int Version = CurrentVersion;
    public WorkshopOrder.Snapshot Order;
    public BambooCraftProgress.Snapshot Craft;
    public WorkshopInventory.Snapshot Inventory;
    public int GreenBamboo;
    public TutorialProgress.Snapshot Tutorial = new();
    public PlayerController.LocationSnapshot Location;
}

/// <summary>
/// Future loader must close old views and release modal owners before installation; then rebuild the guide/views.
/// Install before scene Awake; apply Location after the existing spawn placement. This does not load a scene.
/// </summary>
public static class GameStateSnapshots
{
    public static GameStateSnapshot Capture(PlayerController player = null, string safeSpawnId = null)
    {
        SnapshotGuard.Require(WorkshopOrder.Current != null, "no active game");
        SnapshotGuard.Require(!SceneTransitionState.IsLoading, "scene is loading");
        SnapshotGuard.Require(!GameFlowModalState.IsModalOpen, "close active dialogue/minigame before capture");
        return new GameStateSnapshot
        {
            Order = WorkshopOrder.Current.CaptureSnapshot(), Craft = BambooCraftSession.CaptureSnapshot(),
            Inventory = WorkshopInventory.CaptureSnapshot(), GreenBamboo = GreenBambooBag.CaptureSnapshot(),
            Tutorial = TutorialProgress.CaptureSnapshot(), Location = player == null ? null : player.CaptureLocationSnapshot(safeSpawnId)
        };
    }

    /// <summary>Validates and builds every model before committing any global data. Leaves scene objects alone.</summary>
    public static WorkshopOrder RestoreBusinessState(GameStateSnapshot data, WorkshopOrderSettings settings)
    {
        RequireDetachedViews();
        var prepared = Prepare(data, settings);
        InstallPrepared(prepared, true);
        GameFlowModalState.NotifyInteractReleased();
        return prepared.Order;
    }

    internal sealed class Prepared
    {
        internal WorkshopOrder Order;
        internal BambooCraftProgress Craft, Tracked;
        internal HashSet<string> Tutorial;
        internal int TutorialVersion, GreenBamboo;
    }

    // Session loading prepares all models before touching the active game; install is performed while loading is locked.
    internal static Prepared Prepare(GameStateSnapshot data, WorkshopOrderSettings settings)
    {
        SnapshotGuard.Require(data != null && data.Version == GameStateSnapshot.CurrentVersion, "snapshot version");
        SnapshotGuard.Range(data.GreenBamboo, 0, int.MaxValue, "green bamboo");
        var order = WorkshopOrder.RestoreSnapshot(data.Order, settings);
        var craft = BambooCraftProgress.RestoreSnapshot(data.Craft);
        var tracked = WorkshopInventory.PrepareRestore(data.Inventory, craft);
        var tutorialData = data.Tutorial ?? new TutorialProgress.Snapshot();
        var tutorial = TutorialProgress.PrepareRestore(tutorialData);
        if (data.Location != null) PlayerController.ValidateLocationSnapshot(data.Location);
        return new Prepared { Order = order, Craft = craft, Tracked = tracked, GreenBamboo = data.GreenBamboo,
            Tutorial = tutorial, TutorialVersion = tutorialData.Version };
    }

    internal static Prepared RetainCurrent() => new()
    {
        Order = WorkshopOrder.Current, Craft = BambooCraftSession.Current, Tracked = WorkshopInventory.TrackedCraft,
        GreenBamboo = GreenBambooBag.Count, Tutorial = TutorialProgress.PrepareRestore(TutorialProgress.CaptureSnapshot()),
        TutorialVersion = TutorialProgress.Version
    };

    internal static Prepared PrepareNew(WorkshopOrderSettings settings) => new()
    {
        Order = new WorkshopOrder(settings), Craft = new BambooCraftProgress(), Tracked = null,
        GreenBamboo = 0, Tutorial = new HashSet<string>(StringComparer.Ordinal), TutorialVersion = 1
    };

    internal static void InstallPrepared(Prepared data, bool notify)
    {
        WorkshopOrder.Current = data.Order;
        BambooCraftSession.InstallRestored(data.Craft);
        WorkshopInventory.InstallRestored(data.Tracked, false);
        GreenBambooBag.RestoreSnapshot(data.GreenBamboo, false);
        TutorialProgress.InstallRestored(data.Tutorial, data.TutorialVersion);
        if (notify) RefreshInstalled();
    }

    internal static void RefreshInstalled()
    {
        GreenBambooBag.RefreshRestoredState();
        WorkshopInventory.NotifyChanged();
    }

    /// <summary>Explicit future new-game entry. Caller tears down old scene/views first; never deletes save records.</summary>
    public static WorkshopOrder ResetForNewGame(WorkshopOrderSettings settings)
    {
        RequireDetachedViews();
        var order = new WorkshopOrder(settings);
        WorkshopOrder.Current = order;
        BambooCraftSession.ResetForNewGame();
        WorkshopInventory.InstallRestored(null, false);
        GreenBambooBag.RestoreSnapshot(0, false);
        TutorialProgress.ResetForNewGame();
        SceneTransitionState.FailLoad();
        GameFlowModalState.NotifyInteractReleased();
        GreenBambooBag.RefreshRestoredState();
        WorkshopInventory.NotifyChanged();
        return order;
    }

    static void RequireDetachedViews()
    {
        SnapshotGuard.Require(!SceneTransitionState.IsLoading && !GameFlowModalState.IsModalOpen,
            "detach old scene/views before installing a session");
    }
}

/// <summary>Player tutorial only; deliberately independent of Ailin's story lesson.</summary>
public static class TutorialProgress
{
    static HashSet<string> completed = new(StringComparer.Ordinal);
    public static int Version { get; private set; } = 1;

    [Serializable]
    public sealed class Snapshot { public int Version = 1; public string[] CompletedSteps = Array.Empty<string>(); }

    public static bool IsCompleted(string stepId) => stepId != null && completed.Contains(stepId);
    public static void MarkCompleted(string stepId)
    {
        SnapshotGuard.Require(!string.IsNullOrWhiteSpace(stepId), "tutorial step id");
        completed.Add(stepId);
    }

    public static Snapshot CaptureSnapshot()
    {
        string[] steps = new List<string>(completed).ToArray();
        Array.Sort(steps, StringComparer.Ordinal);
        return new Snapshot { Version = Version, CompletedSteps = steps };
    }

    internal static HashSet<string> PrepareRestore(Snapshot data)
    {
        data ??= new Snapshot();
        SnapshotGuard.Require(data != null && data.Version > 0 && data.CompletedSteps != null, "tutorial");
        var steps = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in data.CompletedSteps)
            SnapshotGuard.Require(!string.IsNullOrWhiteSpace(id) && steps.Add(id), "tutorial step");
        return steps;
    }

    public static void RestoreSnapshot(Snapshot data)
    {
        data ??= new Snapshot();
        InstallRestored(PrepareRestore(data), data.Version);
    }
    internal static void InstallRestored(HashSet<string> steps, int version) { completed = steps; Version = version; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForNewGame() { completed = new HashSet<string>(StringComparer.Ordinal); Version = 1; }
}
