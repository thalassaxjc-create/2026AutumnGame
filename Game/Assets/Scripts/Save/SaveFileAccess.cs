using System;
using System.IO;

namespace GamePersistence
{
    /// <summary>Small filesystem boundary for deterministic disk/permission/commit failure tests.</summary>
    public class SaveFileAccess
    {
        public virtual bool Exists(string path) => File.Exists(path);
        public virtual string[] Files(string directory)
        {
            if (File.Exists(directory)) throw new IOException("存档目录被同名文件占用。");
            return Directory.Exists(directory) ? Directory.GetFiles(directory) : Array.Empty<string>();
        }
        public virtual void CreateDirectory(string directory) => Directory.CreateDirectory(directory);
        public virtual void Delete(string path) => File.Delete(path);
        public virtual void MoveNew(string source, string target) => File.Move(source, target);
        public virtual void Replace(string source, string target, string backup)
        {
            try { File.Replace(source, target, backup); }
            catch (NotSupportedException) { throw new SaveDataException(SaveError.AtomicReplaceUnavailable, "文件系统不支持安全替换，已保留旧存档。"); }
        }

        public virtual string LargeFileStamp(string path)
        {
            var info = new FileInfo(path);
            return info.Length + ":" + info.CreationTimeUtc.Ticks + ":" + info.LastWriteTimeUtc.Ticks;
        }

        public virtual void WriteNewDurably(string path, byte[] data)
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(data, 0, data.Length);
            stream.Flush(true);
        }

        public virtual byte[] ReadBounded(string path, int limit)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > limit) throw new SaveDataException(SaveError.FileTooLarge, "存档超过文件大小上限。");
            using var output = new MemoryStream();
            byte[] buffer = new byte[16384];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) != 0)
            {
                if (output.Length + read > limit) throw new SaveDataException(SaveError.FileTooLarge, "存档超过文件大小上限。");
                output.Write(buffer, 0, read);
            }
            return output.ToArray();
        }

        public virtual IDisposable AcquireLock(string path)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException e) when ((e.HResult & 0xffff) == 32 || (e.HResult & 0xffff) == 33)
            { throw new SaveDataException(SaveError.Busy, "另一个存档操作正在进行。"); }
        }

        // Refuse junctions/symlinks instead of following a managed filename out of the save root.
        public virtual void CheckPath(string path)
        {
            for (string part = Path.GetFullPath(path); !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
            {
                try
                {
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new SaveDataException(SaveError.UnsafePath, "存档路径不能经过链接或目录联接。");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
        }
    }
}
