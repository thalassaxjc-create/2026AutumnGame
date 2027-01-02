using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace GamePersistence
{
    /// <summary>
    /// Synchronous file-only repository. Call on Unity's main thread for snapshot validation.
    /// No game state installation, scene loading, autosave timer or UI callbacks.
    /// Context clocks are stored as supplied, never ticked/reset here; the future scheduler owns that policy.
    /// Backups are recovery generations, not additional list slots. Temporary files are never listed/loaded.
    /// </summary>
    public sealed class SaveFileStore
    {
        readonly WorkshopOrderSettings rules;
        readonly SaveFileAccess disk;
        readonly Func<DateTimeOffset> utcNow;
        public string RootDirectory { get; }
        public static string DefaultRootDirectory => Path.Combine(Application.persistentDataPath, "Saves");

        public SaveFileStore(WorkshopOrderSettings rules, string rootDirectory = null,
            SaveFileAccess fileAccess = null, Func<DateTimeOffset> utcNow = null)
        {
            this.rules = rules != null ? rules : throw new ArgumentNullException(nameof(rules));
            RootDirectory = Path.GetFullPath(rootDirectory ?? DefaultRootDirectory);
            disk = fileAccess ?? new SaveFileAccess();
            this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        }

        public SaveResult<SaveRecord> SaveManual(GameStateSnapshot snapshot, SaveContext context) => Attempt(() =>
        {
            var record = MakeRecord(snapshot, context, SaveKind.Manual, null, 0);
            // Validate before creating directories/lock files for invalid requests.
            byte[] bytes = SaveFileCodec.Encode(record, rules);
            using var gate = Lock();
            return Commit(record, bytes, record.SaveId + ".sav", false);
        });

        public SaveResult<SaveRecord> SaveAutomatic(GameStateSnapshot snapshot, SaveContext context) => Attempt(() =>
        {
            // Preflight before filesystem mutation; final sequence is assigned while holding the shared lock.
            var pending = MakeRecord(snapshot, context, SaveKind.Automatic, 1, 1);
            SaveFileCodec.Validate(pending, rules);
            using var gate = Lock();
            long latest = 0;
            var slots = new Dictionary<int, SaveResult<SaveRecord>>();
            var protectedBackups = new HashSet<int>();
            for (int i = 1; i <= 3; i++)
            {
                var read = ReadManaged(SaveKind.Automatic, AutoName(i));
                slots[i] = read;
                if (read.Success) latest = Math.Max(latest, read.Value.AutoSequence);
                // A valid backup also contributes to the durable sequence when a newer primary exists.
                var backup = ReadSingle(SaveKind.Automatic, AutoName(i), true);
                if (backup.Success) latest = Math.Max(latest, backup.Value.AutoSequence);
                if (Protected(backup.Error)) protectedBackups.Add(i);
            }
            for (int offset = 1; offset <= 3; offset++)
            {
                long sequence = checked(latest + offset);
                int slot = (int)((sequence - 1) % 3 + 1);
                if (Protected(slots[slot].Error) || Protected(slots[slot].PrimaryError) || protectedBackups.Contains(slot)) continue;
                pending.AutoSlot = slot; pending.AutoSequence = sequence;
                return Commit(pending, SaveFileCodec.Encode(pending, rules), AutoName(slot), true);
            }
            return SaveResult<SaveRecord>.Fail(SaveError.NoWritableAutoSlot, "三个自动槽均受版本或访问限制保护，未覆盖任何存档。");
        });

        SaveRecord MakeRecord(GameStateSnapshot snapshot, SaveContext context, SaveKind kind, int? slot, long sequence)
        {
            SaveFileCodec.Check(context != null && snapshot?.Order != null, SaveError.InvalidArgument, "缺少快照或存档上下文。");
            return new SaveRecord { SaveId = Guid.NewGuid().ToString("N"), PlaythroughId = context.PlaythroughId,
                Kind = kind, AutoSlot = slot, AutoSequence = sequence, SavedAtUtc = utcNow().ToUniversalTime(),
                GameDay = snapshot.Order.Days, GameMinute = snapshot.Order.minuteOfDay,
                ActivePlaySeconds = context.ActivePlaySeconds, AutoSaveElapsedSeconds = context.AutoSaveElapsedSeconds, Snapshot = snapshot };
        }

        SaveResult<SaveRecord> Commit(SaveRecord record, byte[] bytes, string name, bool automatic)
        {
            string target = ManagedPath(record.Kind, name);
            string backup = target + ".bak";
            string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                disk.CheckPath(target); disk.CheckPath(backup); disk.CheckPath(temporary);
                var prior = ReadSingle(record.Kind, name, false);
                if (!automatic && disk.Exists(target))
                    return SaveResult<SaveRecord>.Fail(SaveError.InvalidArgument, "手动存档 ID 冲突，未覆盖原文件。");
                if (Protected(prior.Error)) return SaveResult<SaveRecord>.Fail(prior.Error, prior.Message);
                var oldBackup = ReadSingle(record.Kind, name, true);
                if (Protected(oldBackup.Error)) return SaveResult<SaveRecord>.Fail(oldBackup.Error, oldBackup.Message);
                disk.CreateDirectory(Path.GetDirectoryName(target));
                disk.WriteNewDurably(temporary, bytes);
                // Verify actual bytes on disk before replacing the only valid primary.
                SaveRecord verified = SaveFileCodec.Decode(disk.ReadBounded(temporary, SaveFileCodec.MaxFileBytes), rules);
                SaveFileCodec.Check(verified.SaveId == record.SaveId, SaveError.ChecksumMismatch, "临时文件身份校验失败。");
                if (disk.Exists(target))
                {
                    // A corrupt primary must NEVER replace a valid backup.
                    disk.Replace(temporary, target, prior.Success ? backup : null);
                }
                else disk.MoveNew(temporary, target);
                return SaveResult<SaveRecord>.Ok(verified, "存档保存成功。");
            }
            finally
            {
                // Only remove this call's uniquely named temp file. Abandoned files are ignored by scans.
                try { if (disk.Exists(temporary)) disk.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        public SaveResult<SaveRecord> ReadFile(SaveKind kind, string fileName) => Attempt(() => ReadManaged(kind, fileName));

        public SaveResult<SaveRecord> ReadById(string saveId) => Attempt(() =>
        {
            SaveFileCodec.Check(SaveFileCodec.IsId(saveId), SaveError.InvalidArgument, "存档 ID 无效。");
            var list = ListCore();
            SaveListEntry entry = list.FirstOrDefault(e => e.IsValid && e.SaveId == saveId);
            if (entry == null)
            {
                var invalid = list.FirstOrDefault(e => e.SaveId == saveId || (e.Kind == SaveKind.Manual && e.FileName == saveId + ".sav"));
                if (invalid != null) return SaveResult<SaveRecord>.Fail(invalid.Error, invalid.Message);
            }
            return entry == null ? SaveResult<SaveRecord>.Fail(SaveError.NotFound, "找不到该存档，自动槽可能已更新。")
                : ReadExpected(entry);
        });

        SaveResult<SaveRecord> ReadExpected(SaveListEntry entry)
        {
            var read = ReadManaged(entry.Kind, entry.FileName);
            if (read.Success && read.Value.SaveId != entry.SaveId)
                return SaveResult<SaveRecord>.Fail(SaveError.NotFound, "该存档已被新一代自动存档替换。");
            return read;
        }

        public SaveResult<List<SaveListEntry>> List() => Attempt(() => SaveResult<List<SaveListEntry>>.Ok(ListCore()));

        public SaveResult<SaveRecord> LatestValid() => Attempt(() =>
        {
            foreach (SaveListEntry entry in ListCore())
            {
                if (!entry.IsValid) continue;
                var read = ReadExpected(entry);
                if (read.Success) return read;
            }
            return SaveResult<SaveRecord>.Fail(SaveError.NoValidSave, "没有可读取的有效存档。");
        });

        List<SaveListEntry> ListCore()
        {
            disk.CheckPath(RootDirectory);
            var entries = new List<SaveListEntry>();
            foreach (SaveKind kind in new[] { SaveKind.Manual, SaveKind.Automatic })
            {
                string directory = DirectoryFor(kind);
                disk.CheckPath(directory);
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (string file in disk.Files(directory))
                {
                    string name = Path.GetFileName(file);
                    if (name.EndsWith(".bak", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 4);
                    if (ValidName(kind, name)) names.Add(name);
                }
                foreach (string name in names)
                {
                    var read = ReadManaged(kind, name);
                    if (read.Error == SaveError.NotFound) continue;
                    SaveRecord data = read.Value;
                    entries.Add(new SaveListEntry { EntryId = read.Success ? data.SaveId : InvalidId(kind, name),
                        SaveId = read.Success ? data.SaveId : null, PlaythroughId = data?.PlaythroughId,
                        FileName = name, Kind = kind, AutoSlot = kind == SaveKind.Automatic ? (int?)(name[5] - '0') : null,
                        IsValid = read.Success, UsedBackup = read.UsedBackup, Error = read.Error, PrimaryError = read.PrimaryError,
                        Message = read.Message, GameDay = data?.GameDay, GameMinute = data?.GameMinute, SavedAtUtc = data?.SavedAtUtc });
                    if (read.Success) entries[entries.Count - 1].Describe(data.Snapshot);
                }
            }
            foreach (var group in entries.Where(e => e.IsValid).GroupBy(e => e.SaveId).Where(g => g.Count() > 1))
                foreach (var entry in group)
                {
                    entry.IsValid = false; entry.Error = SaveError.InvalidMetadata;
                    entry.Message = "多个文件使用相同存档 ID，已拒绝按此 ID 读取。";
                    entry.EntryId = InvalidId(entry.Kind, entry.FileName);
                }
            return entries.OrderByDescending(e => e.SavedAtUtc.HasValue).ThenByDescending(e => e.SavedAtUtc)
                .ThenBy(e => e.EntryId, StringComparer.Ordinal).ToList();
        }

        SaveResult<SaveRecord> ReadManaged(SaveKind kind, string name) => Attempt(() =>
        {
            string path = ManagedPath(kind, name);
            disk.CheckPath(path); disk.CheckPath(path + ".bak");
            var primary = ReadSingle(kind, name, false);
            if (primary.Success || Protected(primary.Error)) return primary;
            var backup = ReadSingle(kind, name, true);
            if (backup.Success)
            {
                var recovered = SaveResult<SaveRecord>.Ok(backup.Value, "主存档不可用，已从备份读取；原文件未改写。");
                recovered.UsedBackup = true; recovered.PrimaryError = primary.Error;
                return recovered;
            }
            if (Protected(backup.Error)) { backup.PrimaryError = primary.Error; return backup; }
            if (primary.Error == SaveError.NotFound && backup.Error != SaveError.NotFound) return backup;
            return primary;
        });

        SaveResult<SaveRecord> ReadSingle(SaveKind kind, string name, bool backup) => Attempt(() =>
        {
            string path = ManagedPath(kind, name) + (backup ? ".bak" : "");
            disk.CheckPath(path);
            SaveRecord data = SaveFileCodec.Decode(disk.ReadBounded(path, SaveFileCodec.MaxFileBytes), rules);
            SaveFileCodec.Check(data.Kind == kind && (kind == SaveKind.Manual ? name == data.SaveId + ".sav" : name == AutoName(data.AutoSlot ?? 0)),
                SaveError.InvalidMetadata, "存档身份与文件位置不一致。");
            return SaveResult<SaveRecord>.Ok(data);
        });

        /// <summary>Accepts list EntryId; corrupt rows use an opaque content-bound ID, never a caller-supplied path.</summary>
        public SaveResult<bool> Delete(string entryId) => Attempt(() =>
        {
            SaveFileCodec.Check(!string.IsNullOrWhiteSpace(entryId), SaveError.InvalidArgument, "缺少存档 ID。");
            using var gate = Lock();
            SaveListEntry entry = ListCore().FirstOrDefault(e => e.EntryId == entryId);
            if (entry == null) return SaveResult<bool>.Fail(SaveError.NotFound, "找不到该条存档，未删除任何文件。");
            if (entry.EntryId.StartsWith("unreadable:", StringComparison.Ordinal))
                return SaveResult<bool>.Fail(entry.Error, "无法安全确认该文件身份，未删除文件。");
            string path = ManagedPath(entry.Kind, entry.FileName);
            disk.CheckPath(path); disk.CheckPath(path + ".bak");
            // Backup first: an interrupted deletion cannot resurrect a successfully deleted primary.
            disk.Delete(path + ".bak");
            disk.Delete(path);
            return SaveResult<bool>.Ok(true, "存档已删除。");
        });

        string InvalidId(SaveKind kind, string name)
        {
            string path = ManagedPath(kind, name);
            using var data = new MemoryStream();
            int side = 0;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                data.WriteByte((byte)side++);
                if (!disk.Exists(candidate)) { data.WriteByte(0); continue; }
                data.WriteByte(1);
                byte[] bytes;
                try
                {
                    disk.CheckPath(candidate);
                    try { bytes = disk.ReadBounded(candidate, SaveFileCodec.MaxFileBytes); }
                    catch (SaveDataException e) when (e.Error == SaveError.FileTooLarge)
                    { bytes = System.Text.Encoding.UTF8.GetBytes("oversize:" + disk.LargeFileStamp(candidate)); }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SaveDataException)
                { return "unreadable:" + kind + ":" + name; }
                data.Write(bytes, 0, bytes.Length);
            }
            return "invalid:" + kind + ":" + name + ":" + SaveFileCodec.Hash(data.ToArray());
        }

        IDisposable Lock()
        {
            disk.CheckPath(RootDirectory);
            disk.CreateDirectory(RootDirectory);
            string path = Path.Combine(RootDirectory, ".store.lock");
            disk.CheckPath(path);
            return disk.AcquireLock(path);
        }

        string DirectoryFor(SaveKind kind)
        {
            SaveFileCodec.Check(kind == SaveKind.Manual || kind == SaveKind.Automatic, SaveError.InvalidArgument, "存档类型无效。");
            return Path.Combine(RootDirectory, kind == SaveKind.Manual ? "manual" : "auto");
        }

        string ManagedPath(SaveKind kind, string name)
        {
            SaveFileCodec.Check(ValidName(kind, name), SaveError.InvalidArgument, "不是允许的存档文件名。");
            return Path.Combine(DirectoryFor(kind), name);
        }

        static bool ValidName(SaveKind kind, string name) => kind == SaveKind.Manual
            ? name != null && name.Length == 36 && name.EndsWith(".sav", StringComparison.Ordinal) && SaveFileCodec.IsId(name.Substring(0, 32))
            : kind == SaveKind.Automatic && (name == AutoName(1) || name == AutoName(2) || name == AutoName(3));
        static string AutoName(int slot) => "auto-" + slot + ".sav";
        static bool Protected(SaveError error) => error == SaveError.FutureVersion || error == SaveError.OlderVersion ||
            error == SaveError.UnsupportedSnapshotVersion || error == SaveError.AccessDenied || error == SaveError.UnsafePath;

        static SaveResult<T> Attempt<T>(Func<SaveResult<T>> action)
        {
            try { return action(); }
            catch (SaveDataException e) { return SaveResult<T>.Fail(e.Error, e.Message); }
            catch (JsonException e) { return SaveResult<T>.Fail(SaveError.InvalidJson, "存档序列化失败：" + e.Message); }
            catch (PlatformNotSupportedException e) { return SaveResult<T>.Fail(SaveError.AtomicReplaceUnavailable, "此平台不支持安全替换，未删除旧存档：" + e.Message); }
            catch (UnauthorizedAccessException e) { return SaveResult<T>.Fail(SaveError.AccessDenied, "没有存档文件访问权限：" + e.Message); }
            catch (FileNotFoundException) { return SaveResult<T>.Fail(SaveError.NotFound, "存档文件不存在。"); }
            catch (DirectoryNotFoundException) { return SaveResult<T>.Fail(SaveError.NotFound, "存档目录不存在。"); }
            catch (IOException e)
            {
                int code = e.HResult & 0xffff;
                SaveError error = code == 112 || code == 39 || code == 28 ? SaveError.StorageFull
                    : code == 5 || code == 13 ? SaveError.AccessDenied : SaveError.IoFailure;
                return SaveResult<T>.Fail(error, "存档文件操作失败：" + e.Message);
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is OverflowException || e is NotSupportedException)
            { return SaveResult<T>.Fail(SaveError.InvalidArgument, "存档请求失败：" + e.Message); }
        }
    }
}
