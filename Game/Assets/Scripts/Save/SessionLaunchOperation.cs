using System.Collections;

namespace GamePersistence
{
    public enum SessionLaunchError { None, NotPlaying, Busy, UnsafePoint, InvalidSave, InvalidScene, LoadFailed, RollbackFailed }

    public sealed class SessionLaunchResult
    {
        public bool Success => Error == SessionLaunchError.None;
        public SessionLaunchError Error { get; internal set; }
        public SaveError FileError { get; internal set; }
        public string Message { get; internal set; }
        public bool UsedSafeSpawn { get; internal set; }
        public bool UsedBackup { get; internal set; }
        public bool RolledBack { get; internal set; }
        public string PlaythroughId { get; internal set; }
    }

    public sealed class SessionLaunchOperation : IEnumerator
    {
        public bool IsDone { get; private set; }
        public SessionLaunchResult Result { get; private set; }
        public object Current => null;
        public bool MoveNext() => !IsDone;
        public void Reset() => throw new System.NotSupportedException();
        internal void Complete(SessionLaunchResult result) { Result = result; IsDone = true; }
        internal static SessionLaunchOperation Failed(SessionLaunchError error, string message, SaveError fileError = SaveError.None)
        {
            var operation = new SessionLaunchOperation();
            operation.Complete(new SessionLaunchResult { Error = error, Message = message, FileError = fileError });
            return operation;
        }
    }
}
