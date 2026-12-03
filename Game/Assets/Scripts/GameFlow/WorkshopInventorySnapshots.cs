using System;

public static partial class GreenBambooBag
{
    internal static void ReleaseLegacyViewForSession()
    {
        if (label == null) return;
        var canvas = label.GetComponentInParent<UnityEngine.Canvas>();
        if (canvas != null && canvas.gameObject.name == "GreenBambooBagHud") UnityEngine.Object.Destroy(canvas.gameObject);
        label = null;
    }

    public static int CaptureSnapshot() => Count;

    public static void RestoreSnapshot(int count, bool notify = true)
    {
        SnapshotGuard.Range(count, 0, int.MaxValue, "green bamboo");
        Count = count;
        if (notify) { RefreshRestoredState(); WorkshopInventory.NotifyChanged(); }
    }

    internal static void RefreshRestoredState()
    {
        if (label != null) label.text = ItemName + " 脳" + Count;
        Changed?.Invoke();
    }
}

public static partial class WorkshopInventory
{
    [Serializable]
    public sealed class Snapshot
    {
        // The inventory projection is NOT a second pile of materials.
        public bool HasTrackedCraft;
        public bool TracksSessionCraft;
        public BambooCraftProgress.Snapshot OtherTrackedCraft;
    }

    public static Snapshot CaptureSnapshot() => new()
    {
        HasTrackedCraft = TrackedCraft != null,
        TracksSessionCraft = TrackedCraft != null && ReferenceEquals(TrackedCraft, BambooCraftSession.Current),
        OtherTrackedCraft = TrackedCraft != null && !ReferenceEquals(TrackedCraft, BambooCraftSession.Current)
            ? TrackedCraft.CaptureSnapshot() : null
    };

    internal static BambooCraftProgress PrepareRestore(Snapshot data, BambooCraftProgress session)
    {
        SnapshotGuard.Require(data != null, "inventory");
        SnapshotGuard.Require(!data.TracksSessionCraft || data.HasTrackedCraft, "tracked session");
        SnapshotGuard.Require(data.OtherTrackedCraft == null || (data.HasTrackedCraft && !data.TracksSessionCraft), "duplicate tracked craft");
        return !data.HasTrackedCraft ? null : data.TracksSessionCraft ? session : BambooCraftProgress.RestoreSnapshot(data.OtherTrackedCraft);
    }

    public static void RestoreSnapshot(Snapshot data, bool notify = true) =>
        InstallRestored(PrepareRestore(data, BambooCraftSession.Current), notify);

    internal static void InstallRestored(BambooCraftProgress craft, bool notify)
    {
        TrackedCraft = craft;
        RoughPieces = craft?.RoughCount ?? 0; FinePieces = craft?.FineCount ?? 0;
        DefectivePieces = craft?.DefectiveCount ?? 0; BambooRods = craft?.RodCount ?? 0;
        DefectiveRods = craft?.DefectiveRodCount ?? 0; BambooThreads = craft?.ThreadCount ?? 0;
        DefectiveThreads = craft?.DefectiveThreadCount ?? 0;
        if (notify) NotifyChanged();
    }
}
