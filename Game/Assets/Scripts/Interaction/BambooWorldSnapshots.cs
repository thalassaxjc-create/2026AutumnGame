using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ChopableBamboo
{
    [SerializeField, Tooltip("Optional authored persistence ID. Leave empty to use scene path + unique named hierarchy. Never generated at runtime.")]
    string persistenceId;
    string cachedPersistenceId;
    WorkshopOrder snapshotOwner;
    int snapshotDay;
    Collider[] authoredColliders;
    bool[] authoredColliderEnabled;

    [Serializable]
    public sealed class Snapshot
    {
        public string Id;
        public Stage Stage;
        public int Chops;
        public Vector3 FallDirection, DropPosition;
        public Quaternion DropRotation;
    }

    public string PersistenceId
    {
        get
        {
            if (string.IsNullOrEmpty(cachedPersistenceId)) cachedPersistenceId = BuildPersistenceId();
            return cachedPersistenceId;
        }
    }

    string BuildPersistenceId()
    {
        string scene = gameObject.scene.path;
        SnapshotGuard.Require(!string.IsNullOrEmpty(scene), "bamboo requires a saved scene or an authored id");
        if (!string.IsNullOrWhiteSpace(persistenceId)) return scene + "|authored|" + persistenceId;
        var path = new Stack<string>();
        for (Transform node = transform; node != null; node = node.parent)
            path.Push(node.name.Length + ":" + node.name);
        return scene + "|named|" + string.Join("/", path);
    }

    void InitializeSnapshotBinding()
    {
        cachedPersistenceId = BuildPersistenceId();
        snapshotOwner = WorkshopOrder.Current;
        snapshotDay = snapshotOwner?.Days ?? 0;
        authoredColliders = GetComponentsInChildren<Collider>(true);
        authoredColliderEnabled = new bool[authoredColliders.Length];
        for (int i = 0; i < authoredColliders.Length; i++) authoredColliderEnabled[i] = authoredColliders[i].enabled;
    }

    public Snapshot CaptureSnapshot()
    {
        // A falling stalk resumes as a stable, uncollected drop, never as a second award.
        Vector3 position = drop != null ? drop.transform.position : ExpectedDropPosition();
        Quaternion rotation = drop != null ? drop.transform.rotation :
            Quaternion.LookRotation(fallDirection, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        return new Snapshot { Id = PersistenceId, Stage = stage == Stage.Falling ? Stage.Dropped : stage,
            Chops = chops, FallDirection = fallDirection, DropPosition = position, DropRotation = rotation };
    }

    Vector3 ExpectedDropPosition()
    {
        float height = stalk != null ? stalk.localScale.y * 2f : 4f;
        Vector3 pos = transform.position + fallDirection * Mathf.Clamp(height * .42f, 1.1f, 2.4f);
        pos.y = transform.position.y + .18f;
        return pos;
    }

    internal static void ValidateSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null && !string.IsNullOrWhiteSpace(data.Id), "bamboo id");
        SnapshotGuard.EnumValue(data.Stage);
        SnapshotGuard.Range(data.Chops, 0, int.MaxValue, "bamboo chops");
        Validate(data.FallDirection); Validate(data.DropPosition);
        SnapshotGuard.Finite(data.DropRotation.x, "drop rotation"); SnapshotGuard.Finite(data.DropRotation.y, "drop rotation");
        SnapshotGuard.Finite(data.DropRotation.z, "drop rotation"); SnapshotGuard.Finite(data.DropRotation.w, "drop rotation");
        SnapshotGuard.Require(data.FallDirection.sqrMagnitude > .0001f &&
            data.DropRotation.x * data.DropRotation.x + data.DropRotation.y * data.DropRotation.y +
            data.DropRotation.z * data.DropRotation.z + data.DropRotation.w * data.DropRotation.w > .0001f, "bamboo orientation");
    }

    static void Validate(Vector3 v)
    {
        SnapshotGuard.Finite(v.x, "world x"); SnapshotGuard.Finite(v.y, "world y"); SnapshotGuard.Finite(v.z, "world z");
    }

    internal static Snapshot CloneSnapshot(Snapshot data)
    {
        ValidateSnapshot(data);
        return new Snapshot { Id = data.Id, Stage = data.Stage, Chops = data.Chops, FallDirection = data.FallDirection,
            DropPosition = data.DropPosition, DropRotation = data.DropRotation };
    }

    /// <summary>Visual/state restore only: does not add bamboo, charge time or play chop sounds.</summary>
    public void RestoreSnapshot(Snapshot data)
    {
        ValidateSnapshot(data);
        SnapshotGuard.Require(data.Id == PersistenceId, "bamboo identity mismatch");
        chops = data.Chops; punch = fallT = 0;
        fallDirection = data.FallDirection;
        stage = data.Stage == Stage.Falling ? Stage.Dropped : data.Stage;
        if (visualRoot == null) return; // Scene initialization hook applies again after visuals exist.
        if (stage == Stage.Dropped)
        {
            if (drop == null) SpawnDrop();
            drop.transform.SetPositionAndRotation(data.DropPosition, data.DropRotation);
            if (dropLabel != null) dropLabel.position = data.DropPosition + Vector3.up * .85f;
        }
        else
        {
            if (dropLabel != null) { dropLabel.gameObject.SetActive(false); Destroy(dropLabel.gameObject); }
            if (drop != null) { drop.SetActive(false); Destroy(drop); }
            drop = null; dropLabel = null;
        }
        bool standing = stage == Stage.Standing;
        visualRoot.gameObject.SetActive(standing);
        visualRoot.localRotation = Quaternion.identity;
        if (mark != null)
        {
            if (stage == Stage.Dropped) PlacePickupMark(data.DropPosition);
            else
            {
                mark.transform.localPosition = Vector3.up * RingLift;
                mark.SetActive(standing);
            }
        }
        if (authoredColliders != null)
            for (int i = 0; i < authoredColliders.Length; i++)
                if (authoredColliders[i] != null) authoredColliders[i].enabled = standing && authoredColliderEnabled[i];
    }

    void RestoreBoundSnapshot()
    {
        if (snapshotOwner != null && snapshotOwner.HarvestStates.TryGetValue(PersistenceId, out var data)) RestoreSnapshot(data);
    }

    void RememberSnapshot()
    {
        if (WorkshopOrder.Current == null) return;
        snapshotOwner = WorkshopOrder.Current; snapshotDay = snapshotOwner.Days;
        snapshotOwner.HarvestStates[PersistenceId] = CaptureSnapshot();
    }

    void OnDestroy()
    {
        if (inkRing != null) Destroy(inkRing);
        // Never let an old scene's teardown overwrite a newly restored/new-game session.
        if (snapshotOwner != null && ReferenceEquals(snapshotOwner, WorkshopOrder.Current) && snapshotOwner.Days == snapshotDay)
            snapshotOwner.HarvestStates[PersistenceId] = CaptureSnapshot();
    }
}
