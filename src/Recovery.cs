using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace WtSkin
{
    // 一次只允许一个正在修改文件的任务。先落盘，再动游戏文件。
    internal static class Recovery
    {
        private static string Journal { get { return Path.Combine(Config.InstallDir, "pending-operation.json"); } }
        internal static bool Pending { get { return File.Exists(Journal); } }

        private static void Write(string fields)
        {
            VoiceFiles.CheckPath(Journal);
            string temp = Journal + "." + Guid.NewGuid().ToString("N");
            byte[] bytes = Encoding.UTF8.GetBytes("{\"game\":" + Json.Quote(Path.GetFullPath(Config.GameDir)) + "," + fields + "}");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                File.Move(temp, Journal);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static void BeginSkin(string target, string backup, bool originalFile)
        {
            VoiceFiles.CheckPath(target);
            if (backup != null) VoiceFiles.CheckPath(backup);
            Write("\"kind\":\"skin\",\"target\":" + Json.Quote(Path.GetFullPath(target)) +
                ",\"backup\":" + Json.Quote(backup == null ? "" : Path.GetFullPath(backup)) +
                ",\"original\":" + Json.Quote(originalFile ? "file" : backup == null ? "new" : "folder"));
        }

        internal static void BeginVoice(VoicePack pack, string source, string index)
        {
            string snapshot = File.Exists(index) ? Convert.ToBase64String(File.ReadAllBytes(index)) : "";
            var entries = new List<string>();
            foreach (string name in pack.Files)
            {
                string file = Util.SafeCombine(source, name);
                string hash = UpdateDownloader.HashFile(file);
                if (hash.Length != 64) throw new IOException(file);
                entries.Add("{\"name\":" + Json.Quote(name) + ",\"length\":" +
                    Json.Quote(new FileInfo(file).Length.ToString()) + ",\"hash\":" + Json.Quote(hash) + "}");
            }
            string files = string.Join(",", entries);
            Write("\"kind\":\"voice\",\"pack\":" + Json.Quote(pack.Id) +
                ",\"enabled\":" + Json.Quote(pack.Enabled ? "yes" : "no") +
                ",\"index\":" + Json.Quote(snapshot) + ",\"files\":[" + files + "]");
        }

        internal static void Complete()
        {
            File.Delete(Journal);
        }

        private static Dictionary<string, object> Read()
        {
            VoiceFiles.CheckPath(Journal);
            var item = Json.Parse(File.ReadAllText(Journal, Encoding.UTF8)) as Dictionary<string, object>;
            if (item == null || !Directory.Exists(Config.UserSkinsDir) ||
                !string.Equals(Json.Str(item, "game"), Path.GetFullPath(Config.GameDir), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Journal);
            return item;
        }

        internal static void CheckTree(string path)
        {
            VoiceFiles.CheckPath(path);
            if (!Directory.Exists(path)) return;
            foreach (string child in Directory.GetFileSystemEntries(path))
            {
                if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException(child);
                if (Directory.Exists(child)) CheckTree(child);
            }
        }

        private static string RestoreSkin(Dictionary<string, object> item)
        {
            string target = Json.Str(item, "target");
            string backup = Json.Str(item, "backup");
            string original = Json.Str(item, "original");
            var skin = new ImportTarget { Folder = Path.GetDirectoryName(target), SkinName = Path.GetFileName(target) };
            string safe;
            if (!Importer.TryTargetDir(skin, out safe) || safe != target ||
                !string.Equals(Path.GetDirectoryName(skin.Folder), Path.GetFullPath(Config.UserSkinsDir),
                    StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(target);
            if (Path.GetFullPath(Config.InstallDir).StartsWith(Path.GetFullPath(Config.GameDir).TrimEnd('\\') + "\\",
                StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Config.InstallDir);
            CheckTree(target);
            if (original == "new")
            {
                if (backup != "" || File.Exists(target)) throw new InvalidDataException(target);
            }
            else
            {
                string group = Path.GetFullPath(Importer.BackupGroup(skin.Folder));
                if ((original != "folder" && original != "file") || !Directory.Exists(backup) ||
                    !string.Equals(Path.GetDirectoryName(backup), group, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(backup).StartsWith(skin.SkinName + "_", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(backup);
                CheckTree(backup);
            }

            // 先把中断现场复制到程序数据目录，避免游戏把残缺文件夹当作涂装。
            // 复制失败时，原目录和恢复记录都保留。
            string saved = "";
            if (Directory.Exists(target) || File.Exists(target))
            {
                saved = Path.Combine(Config.InstallDir, "recovery", Guid.NewGuid().ToString("N"));
                VoiceFiles.CheckPath(saved);
                if (Directory.Exists(target))
                {
                    long copied = 0;
                    Importer.CopyDirectory(target, saved, ref copied, 0, null);
                }
                else
                {
                    Directory.CreateDirectory(saved);
                    File.Copy(target, Path.Combine(saved, skin.SkinName));
                }
            }
            if (original == "folder")
            {
                long done = 0;
                if (!Importer.RestoreBackup(backup, target, ref done, 0, null))
                    throw new IOException(backup);
            }
            else
            {
                if (original == "file" && !File.Exists(Path.Combine(backup, skin.SkinName)))
                    throw new FileNotFoundException(backup);
                if (Directory.Exists(target)) Directory.Delete(target, true);
                if (original == "file") File.Copy(Path.Combine(backup, skin.SkinName), target, true);
            }
            return saved;
        }

        internal static string Restore()
        {
            var item = Read();
            string saved = "";
            switch (Json.Str(item, "kind"))
            {
                case "skin": saved = RestoreSkin(item); break;
                case "voice": new VoiceLibrary(Config.GameDir).RestoreToggle(item); break;
                default: throw new InvalidDataException(Journal);
            }
            Complete();
            return saved;
        }

        internal static bool Prompt()
        {
            if (!Pending) return true;
            string title = Lang.T("发现未完成的操作", "Unfinished operation");
            try
            {
                var item = Read();
                bool skin = Json.Str(item, "kind") == "skin";
                string path = skin ? Json.Str(item, "target") : VoiceFiles.ModDirectory(Config.GameDir);
                string details = skin ? Lang.T("涂装导入中断。恢复时会保留当前文件夹副本。", "Skin import interrupted. Recovery preserves the current files.") :
                    Lang.T("语音包切换中断。恢复时会将文件移回原位置。", "Voice pack switch interrupted. Recovery moves files back.");
                string message = details + "\n\n" + path + "\n" + Json.Str(item, "backup") +
                    Lang.T("\n\n是：恢复操作前的状态\n否：查看文件并退出\n取消：暂不处理并退出",
                        "\n\nYes: restore previous state\nNo: view files and exit\nCancel: exit and decide later");
                var action = MessageBox.Show(message, title, MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
                if (action == DialogResult.No)
                {
                    string folder = skin ? Path.GetDirectoryName(path) : path;
                    if (skin && !folder.StartsWith(Path.GetFullPath(Config.UserSkinsDir) + "\\", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(folder);
                    VoiceFiles.CheckPath(folder);
                    if (Directory.Exists(folder)) Process.Start("explorer.exe", "\"" + folder + "\"");
                }
                if (action != DialogResult.Yes) return false;
                string saved = Restore();
                MessageBox.Show(Lang.T("恢复完成。", "Recovery complete.") +
                    (saved.Length == 0 ? "" : Lang.T("\n中断时的文件保留在：\n", "\nInterrupted files saved at:\n") + saved), title);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Lang.T("恢复未完成，请检查文件并重新启动。", "Recovery incomplete. Check the files and restart.") +
                    "\n" + Journal + "\n" + ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }
    }
}
