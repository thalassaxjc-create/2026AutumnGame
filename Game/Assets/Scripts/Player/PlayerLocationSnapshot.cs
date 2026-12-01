using System;
using UnityEngine;

public partial class PlayerController
{
    [Serializable]
    public sealed class LocationSnapshot
    {
        public string ScenePath, SafeSpawnId;
        public Vector3 Position;
        public Quaternion Rotation;
    }

    public LocationSnapshot CaptureLocationSnapshot(string safeSpawnId = null)
    {
        var data = new LocationSnapshot { ScenePath = gameObject.scene.path, SafeSpawnId = safeSpawnId,
            Position = transform.position, Rotation = transform.rotation };
        ValidateLocationSnapshot(data);
        return data;
    }

    public static void ValidateLocationSnapshot(LocationSnapshot data)
    {
        SnapshotGuard.Require(data != null && (data.ScenePath == SceneTransitionState.WorldScenePath ||
            data.ScenePath == SceneTransitionState.HomeScenePath || data.ScenePath == SceneTransitionState.WorkshopScenePath), "player scene");
        SnapshotGuard.Finite(data.Position.x, "player x"); SnapshotGuard.Finite(data.Position.y, "player y");
        SnapshotGuard.Finite(data.Position.z, "player z");
        SnapshotGuard.Finite(data.Rotation.x, "player rotation"); SnapshotGuard.Finite(data.Rotation.y, "player rotation");
        SnapshotGuard.Finite(data.Rotation.z, "player rotation"); SnapshotGuard.Finite(data.Rotation.w, "player rotation");
        float norm = data.Rotation.x * data.Rotation.x + data.Rotation.y * data.Rotation.y +
            data.Rotation.z * data.Rotation.z + data.Rotation.w * data.Rotation.w;
        SnapshotGuard.Require(norm > .99f && norm < 1.01f, "player rotation norm");
    }

    /// <summary>Future loader calls AFTER spawn placement and safe-position checking. No scene/camera loading here.</summary>
    public void RestoreLocationSnapshot(LocationSnapshot data)
    {
        ValidateLocationSnapshot(data);
        SnapshotGuard.Require(gameObject.scene.path == data.ScenePath, "load target scene before restoring player");
        var controller = GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;
        try
        {
            transform.SetPositionAndRotation(data.Position, data.Rotation);
            verticalVelocity = 0;
            Physics.SyncTransforms();
        }
        finally { if (controller != null) controller.enabled = wasEnabled; }
    }
}
