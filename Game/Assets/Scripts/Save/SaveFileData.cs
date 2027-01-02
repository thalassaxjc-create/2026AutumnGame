using System;
using System.Collections.Generic;

namespace GamePersistence
{
    public enum SaveKind { Manual, Automatic }

    public enum SaveError
    {
        None, InvalidArgument, NotFound, NoValidSave, InvalidJson, ChecksumMismatch,
        OlderVersion, FutureVersion, UnsupportedSnapshotVersion, InvalidMetadata, InvalidSnapshot,
        AccessDenied, StorageFull, IoFailure, Busy, UnsafePath, NoWritableAutoSlot, FileTooLarge, AtomicReplaceUnavailable
    }

    /// <summary>Supplied by the future session/clock layer. No timer is implemented here.</summary>
    public sealed class SaveContext
    {
        public string PlaythroughId;
        public double ActivePlaySeconds;
        public double AutoSaveElapsedSeconds;
        public static string NewPlaythroughId() => Guid.NewGuid().ToString("N");
    }

    [Serializable]
    public sealed class SaveRecord
    {
        public string SaveId, PlaythroughId;
        public SaveKind Kind;
        public int? AutoSlot;
        public long AutoSequence;
        public DateTimeOffset SavedAtUtc;
        public int GameDay, GameMinute;
        public double ActivePlaySeconds, AutoSaveElapsedSeconds;
        public GameStateSnapshot Snapshot;
    }

    public sealed class SaveListEntry
    {
        // Valid record: SaveId. Unreadable record: an opaque generation-bound identifier.
        // Passing an old auto-save ID to Delete never deletes its newer replacement.
        public string EntryId, SaveId, PlaythroughId, FileName;
        public SaveKind Kind;
        public int? AutoSlot;
        public int? GameDay, GameMinute;
        public DateTimeOffset? SavedAtUtc;
        public bool IsValid, UsedBackup;
        public SaveError Error, PrimaryError;
        public string Message;
        // Display-only summary of the already validated save, never written to disk.
        public string Place, Checkpoint;
        public string GameTime => !IsValid ? "无法读取的存档" :
            $"第{GameDay}天  {GameMinute / 60:00}:{GameMinute % 60:00}";

        internal void Describe(GameStateSnapshot state)
        {
            Place = state.Location?.ScenePath switch
            {
                SceneTransitionState.HomeScenePath => "舅舅家",
                SceneTransitionState.WorkshopScenePath => "工坊",
                SceneTransitionState.WorldScenePath => "村里",
                _ => ""
            };
            Checkpoint = WorkshopOrder.ResumePoint(state);
        }
    }

    public sealed class SaveResult<T>
    {
        public bool Success => Error == SaveError.None;
        public T Value { get; private set; }
        public SaveError Error { get; private set; }
        public string Message { get; private set; }
        public bool UsedBackup { get; internal set; }
        public SaveError PrimaryError { get; internal set; }

        internal static SaveResult<T> Ok(T value, string message = "") => new() { Value = value, Message = message };
        internal static SaveResult<T> Fail(SaveError error, string message) => new() { Error = error, Message = message };
    }

    internal sealed class SaveEnvelope
    {
        public string Magic;
        public int FormatVersion;
        public string ChecksumAlgorithm, Payload, Sha256;
    }

    internal sealed class SaveDataException : Exception
    {
        internal readonly SaveError Error;
        internal SaveDataException(SaveError error, string message) : base(message) { Error = error; }
    }
}
