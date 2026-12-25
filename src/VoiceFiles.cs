using System;
using System.IO;
using System.Text;

namespace WtSkin
{
    internal static class VoiceFiles
    {
        private static string Root(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || !Directory.Exists(path))
                throw new DirectoryNotFoundException(path);
            return Path.GetFullPath(path).TrimEnd('\\') + "\\";
        }

        internal static void CheckPath(string path)
        {
            for (string part = path; !string.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
            {
                if ((File.Exists(part) || Directory.Exists(part)) &&
                    (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(Lang.T("语音包路径包含链接，已停止操作。", "Voice pack path contains a link.") + "\n" + part);
            }
        }

        public static string ModDirectory(string game)
        {
            string path = Path.Combine(Root(game), "sound", "mod");
            CheckPath(path);
            return path;
        }

        public static string ConfigPath(string game)
        {
            string path = Path.Combine(Root(game), "config.blk");
            CheckPath(path);
            return path;
        }

        public static string BackupFolder(string game)
        {
            string data = Root(Config.InstallDir);
            if (data.StartsWith(Root(game), StringComparison.OrdinalIgnoreCase))
                throw new IOException(Lang.T("程序数据目录必须位于游戏目录之外。", "App data must be outside the game folder."));
            string folder = Path.Combine(data, "voice-backups",
                DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N"));
            CheckPath(folder);
            Directory.CreateDirectory(folder);
            return folder;
        }

        internal static void Write(Stream target, Stream input)
        {
            target.Position = 0;
            input.CopyTo(target);
            target.SetLength(target.Position);
            target.Flush();
        }

        // Keep the original locked from the backup through verification. No temporary
        // files are placed next to config.blk or alongside game banks.
        public static void Replace(string path, string backup, Stream input, byte[] expected, Action<Stream> verify)
        {
            CheckPath(path);
            using (var target = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (expected != null)
                {
                    if (target.Length != expected.Length) throw Changed();
                    foreach (byte b in expected) if (target.ReadByte() != b) throw Changed();
                    target.Position = 0;
                }
                using (var saved = new FileStream(backup, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    target.CopyTo(saved);
                    saved.Flush(true);
                    if (saved.Length != target.Length) throw new IOException("Backup size mismatch.");
                    try
                    {
                        Write(target, input);
                        target.Flush(true);
                        target.Position = 0;
                        if (verify != null) verify(target);
                    }
                    catch
                    {
                        saved.Position = 0;
                        Write(target, saved);
                        target.Flush(true);
                        throw;
                    }
                }
            }
        }

        private static IOException Changed()
        {
            return new IOException(Lang.T("配置已变化，请重新打开语音包页面。", "Config changed. Reopen the voice page."));
        }

        public static void Create(string path, Stream input, Action<Stream> verify)
        {
            CheckPath(path);
            bool created = false;
            try
            {
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    created = true;
                    Write(output, input);
                    output.Flush(true);
                    output.Position = 0;
                    if (verify != null) verify(output);
                }
            }
            catch
            {
                if (created) File.Delete(path);
                throw;
            }
        }
    }
}
