using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WtSkin
{
    internal sealed class VoicePack
    {
        public string Id, Name, ZipName = "", InstalledAt = "";
        public string Link = "", Cover = "", Description = "", FetchedAt = "", Revision = "";
        public readonly List<string> Files = new List<string>();
        public string CustomName, CustomDescription, CustomCover;
        public string DisplayName { get { return CustomName ?? Name; } }
        public string DisplayDescription { get { return CustomDescription ?? Description; } }
        public string DisplayCover { get { return CustomCover ?? Cover; } }
        public bool HasManual { get { return CustomName != null || CustomDescription != null || CustomCover != null; } }
        public long Size;
        public bool Enabled = true;
        public string DisabledAt = "";
        public bool Ambiguous;
        public bool Unknown { get { return Id.StartsWith("unknown:", StringComparison.Ordinal); } }

        public static VoicePack Imported(string path)
        {
            string file = Path.GetFileName(path);
            bool zip = file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            return new VoicePack
            {
                Id = (zip ? "zip:" : "bank:") + file.ToLowerInvariant(),
                Name = zip ? Path.GetFileNameWithoutExtension(file) : file,
                ZipName = zip ? file : ""
            };
        }

        public void CopySource(VoicePack source)
        {
            CustomName = CustomName ?? source.CustomName;
            CustomDescription = CustomDescription ?? source.CustomDescription;
            CustomCover = CustomCover ?? source.CustomCover;
            Link = source.Link;
            Cover = source.Cover;
            Description = source.Description;
            FetchedAt = source.FetchedAt;
            Revision = source.Revision;
        }
    }

    internal sealed class VoiceLibrary
    {
        private static readonly object Gate = new object();
        private static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
        private readonly string game, mod, directory, index, disabledRoot;
        public string Cache { get { return Path.Combine(directory, "covers"); } }

        internal static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }

        public VoiceLibrary(string game)
        {
            this.game = game;
            mod = VoiceFiles.ModDirectory(game);
            string root = Path.GetFullPath(game).TrimEnd('\\') + "\\";
            string data = Path.GetFullPath(Config.InstallDir).TrimEnd('\\') + "\\";
            if (data.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Voice pack records must be outside the game directory.");
            directory = Path.Combine(data, "voice-packs", Hash(root.ToUpperInvariant()));
            index = Path.Combine(directory, "packs.json");
            disabledRoot = Path.Combine(data, "voice-disabled");
            VoiceFiles.CheckPath(index);
        }

        private List<VoicePack> Load()
        {
            var records = new List<VoicePack>();
            if (!File.Exists(index)) return records;
            var rows = Json.Parse(File.ReadAllText(index, Encoding.UTF8)) as List<object>;
            if (rows == null) throw new InvalidDataException(index);
            foreach (object item in rows)
            {
                var row = item as Dictionary<string, object>;
                var pack = new VoicePack
                {
                    Id = Json.Str(row, "key"), Name = Json.Str(row, "name"),
                    Enabled = !object.Equals(Json.Get(row, "enabled"), false),
                    DisabledAt = Json.Str(row, "disabledAt"),
                    ZipName = Json.Str(row, "zipName"), InstalledAt = Json.Str(row, "installedAt"),
                    Link = Json.Str(row, "link"), Cover = Json.Str(row, "coverPath"),
                    Description = Json.Str(row, "description"), FetchedAt = Json.Str(row, "fetchedAt"),
                    Revision = Json.Str(row, "revision"),
                    CustomName = Json.Get(row, "customName") as string,
                    CustomDescription = Json.Get(row, "customDescription") as string,
                    CustomCover = Json.Get(row, "customCover") as string
                };
                if (pack.Id.Length == 0) pack.Id = Json.Str(row, "packId");
                if (pack.Id.Length == 0 || pack.Name.Length == 0) throw new InvalidDataException(index);
                pack.Files.AddRange(Json.Arr(row, "files").OfType<string>());
                records.Add(pack);
            }
            return records;
        }

        // null means automatic, while an empty string is a deliberate manual clear.
        private static string Manual(string value)
        {
            return value == null ? "null" : Json.Quote(value);
        }

        private void Save(List<VoicePack> records)
        {
            var lines = records.Select(p =>
                "{\"packId\":" + Json.Quote(StorageId(p)) + ",\"key\":" + Json.Quote(p.Id) +
                ",\"enabled\":" + (p.Enabled ? "true" : "false") + ",\"disabledAt\":" + Json.Quote(p.DisabledAt) +
                ",\"name\":" + Json.Quote(p.Name) +
                ",\"customName\":" + Manual(p.CustomName) + ",\"customDescription\":" + Manual(p.CustomDescription) +
                ",\"customCover\":" + Manual(p.CustomCover) +
                ",\"zipName\":" + Json.Quote(p.ZipName) + ",\"files\":[" + string.Join(",", p.Files.Select(Json.Quote)) +
                "],\"size\":" + p.Size + ",\"fileCount\":" + p.Files.Count +
                ",\"installedAt\":" + Json.Quote(p.InstalledAt) + ",\"link\":" + Json.Quote(p.Link) +
                ",\"coverPath\":" + Json.Quote(p.Cover) + ",\"description\":" + Json.Quote(p.Description) +
                ",\"fetchedAt\":" + Json.Quote(p.FetchedAt) + ",\"revision\":" + Json.Quote(p.Revision) + "}");
            VoiceFiles.CheckPath(index);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp, "[\n" + string.Join(",\n", lines) + "\n]", new UTF8Encoding(false));
                if (File.Exists(index)) File.Replace(temp, index, null);
                else File.Move(temp, index);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        // Legacy logical keys contain a colon. Use a stable, game-scoped filesystem ID.
        private string StorageId(VoicePack pack)
        {
            return Hash(Path.GetFileName(directory) + ":" + pack.Id);
        }

        public string DisabledFolder(VoicePack pack)
        {
            string path = Path.Combine(disabledRoot, StorageId(pack));
            VoiceFiles.CheckPath(path);
            return path;
        }

        public string Folder(VoicePack pack)
        {
            return pack.Enabled ? mod : DisabledFolder(pack);
        }

        private Dictionary<string, long> Banks(string folder)
        {
            var files = new Dictionary<string, long>(Compare);
            if (!Directory.Exists(folder)) return files;
            foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles())
                if (Compare.Equals(file.Extension, ".bank") && !VoiceImport.IsNote(file.Name) &&
                    (file.Attributes & FileAttributes.ReparsePoint) == 0) files[file.Name] = file.Length;
            return files;
        }

        private static string BaseName(string name)
        {
            const string suffix = ".assets.bank";
            return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - suffix.Length) : Path.GetFileNameWithoutExtension(name);
        }

        private List<VoicePack> Reconcile(Dictionary<string, long> files, bool persistChanges = false)
        {
            var records = Load();
            var visible = new List<VoicePack>();
            bool changed = false;
            var owners = new Dictionary<string, VoicePack>(Compare);
            foreach (var pack in records)
            {
                var parked = Banks(DisabledFolder(pack));
                bool wasEnabled = pack.Enabled;
                if (pack.Unknown && parked.Count == 0 && wasEnabled) continue;
                if (parked.Count == 0 && !pack.Files.Any(files.ContainsKey)) continue;

                bool inGame = pack.Files.Any(files.ContainsKey);
                bool inStorage = pack.Files.Any(parked.ContainsKey);
                if (inStorage && !inGame) pack.Enabled = false;
                if (inGame && !inStorage) pack.Enabled = true;
                if (pack.Enabled != wasEnabled) changed = true;
                if (pack.Enabled) pack.DisabledAt = "";
                else if (pack.DisabledAt.Length == 0) pack.DisabledAt = DateTime.UtcNow.ToString("o");

                var location = pack.Enabled ? files : parked;
                var alternate = pack.Enabled ? parked : files;
                // A split pack must not silently lose its other half when the index is saved.
                pack.Files.RemoveAll(name => !location.ContainsKey(name) && !alternate.ContainsKey(name));
                if (pack.Files.Count == 0) continue;
                if (pack.Files.Any(name => !location.ContainsKey(name))) pack.Ambiguous = true;
                pack.Size = pack.Files.Sum(name => location.ContainsKey(name) ? location[name] : alternate[name]);

                visible.Add(pack);
                if (!pack.Enabled) continue;
                foreach (string name in pack.Files)
                {
                    VoicePack other;
                    if (owners.TryGetValue(name, out other)) other.Ambiguous = pack.Ambiguous = true;
                    else owners.Add(name, pack);
                }
            }
            foreach (var group in files.Keys.Where(n => !owners.ContainsKey(n)).GroupBy(BaseName, Compare))
            {
                if (group.Key.Length == 0) continue;
                string id = "unknown:" + group.Key.ToLowerInvariant();
                var existing = visible.FirstOrDefault(p => p.Id == id);
                if (existing != null && !existing.Enabled) continue;
                var pack = existing ?? records.FirstOrDefault(p => p.Id == id) ?? new VoicePack { Id = id, Name = group.Key };
                pack.Enabled = true;
                pack.DisabledAt = "";
                pack.Files.Clear();
                pack.Files.AddRange(group.OrderBy(n => n, Compare));
                pack.Size = pack.Files.Sum(name => files[name]);
                if (existing == null) visible.Add(pack);
            }
            if (persistChanges && changed) Save(visible);
            return visible.OrderBy(p => p.Name, Compare).ThenBy(p => p.Id, Compare).ToList();
        }

        public List<VoicePack> Scan()
        {
            lock (Gate) return Reconcile(Banks(mod), true);
        }

        public void Record(IEnumerable<VoicePack> imports)
        {
            lock (Gate)
            {
                var files = Banks(mod);
                var records = Reconcile(files);
                foreach (var incoming in imports)
                {
                    var target = records.FirstOrDefault(p => p.Id == incoming.Id);
                    if (target == null) { target = incoming; records.Add(target); }
                    var names = new HashSet<string>(incoming.Files, Compare);
                    foreach (var other in records.Where(p => p != target && p.Enabled && target.Enabled))
                    {
                        // Keep both ZIP claims so a shared bank cannot be moved by either card.
                        if (target.ZipName.Length != 0 && other.ZipName.Length != 0)
                        {
                            other.Size = other.Files.Sum(n => files[n]);
                            continue;
                        }
                        if (other.Files.RemoveAll(names.Contains) == 0) continue;
                        if (other.Unknown && target.Link.Length == 0 && (other.Link.Length != 0 || other.HasManual))
                            target.CopySource(other);
                        other.Size = other.Files.Sum(n => files[n]);
                    }
                    foreach (string name in names)
                        if (!target.Files.Contains(name, Compare)) target.Files.Add(name);
                    var location = target.Enabled ? files : Banks(DisabledFolder(target));
                    target.Size = target.Files.Sum(n => location[n]);
                    target.InstalledAt = DateTime.UtcNow.ToString("o");
                    records.RemoveAll(p => p.Files.Count == 0);
                }
                Save(records);
            }
        }

        private VoicePack Current(List<VoicePack> records, VoicePack selected)
        {
            var current = records.SingleOrDefault(p => p.Id == selected.Id);
            if (current == null || current.Enabled != selected.Enabled || current.Size != selected.Size ||
                !new HashSet<string>(current.Files, Compare).SetEquals(selected.Files))
                throw new IOException(Lang.T("语音包已变化，请刷新后重试。", "Voice pack changed. Refresh and try again."));
            if (current.Ambiguous)
                throw new IOException(Lang.T("多个语音包共用文件，无法确认归属。", "Shared files have ambiguous ownership."));
            return current;
        }

        internal void RestoreToggle(Dictionary<string, object> item)
        {
            string enabled = Json.Str(item, "enabled");
            var pack = new VoicePack { Id = Json.Str(item, "pack"), Enabled = enabled == "yes" };
            var rows = Json.Arr(item, "files");
            if (pack.Id.Length == 0 || (enabled != "yes" && enabled != "no") || rows == null || rows.Count == 0)
                throw new InvalidDataException(index);
            string source = Folder(pack);
            string target = pack.Enabled ? DisabledFolder(pack) : mod;
            var moved = new List<string>();
            foreach (var row in rows)
            {
                var entry = row as Dictionary<string, object>;
                string name = Json.Str(entry, "name");
                long size;
                if (name != Path.GetFileName(name) || !name.EndsWith(".bank", StringComparison.OrdinalIgnoreCase) ||
                    !long.TryParse(Json.Str(entry, "length"), out size) || pack.Files.Contains(name, Compare))
                    throw new InvalidDataException(name);
                pack.Files.Add(name);
                string from = Util.SafeCombine(source, name);
                string to = Util.SafeCombine(target, name);
                VoiceFiles.CheckPath(from);
                VoiceFiles.CheckPath(to);
                bool atSource = File.Exists(from);
                if (atSource == File.Exists(to) || Directory.Exists(from) || Directory.Exists(to) ||
                    new FileInfo(atSource ? from : to).Length != size ||
                    Json.Str(entry, "hash").Length != 64 ||
                    UpdateDownloader.HashFile(atSource ? from : to) != Json.Str(entry, "hash"))
                    throw new IOException(Lang.T("文件缺失、已改变或两处均有同名文件：", "Missing, changed or conflicting file: ") + name);
                if (!atSource) moved.Add(name);
            }

            byte[] snapshot = Convert.FromBase64String(Json.Str(item, "index"));
            if (snapshot.Length > 0 && !(Json.Parse(Encoding.UTF8.GetString(snapshot)) is List<object>))
                throw new InvalidDataException(index);
            Directory.CreateDirectory(source);
            foreach (string name in moved)
                File.Move(Path.Combine(target, name), Path.Combine(source, name));
            if (snapshot.Length > 0)
            {
                Directory.CreateDirectory(directory);
                string temp = index + "." + Guid.NewGuid().ToString("N");
                try
                {
                    File.WriteAllBytes(temp, snapshot);
                    if (File.Exists(index)) File.Replace(temp, index, null);
                    else File.Move(temp, index);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            else if (File.Exists(index)) Reconcile(Banks(mod), true);
        }

        public void Toggle(VoicePack selected)
        {
            lock (Gate)
            {
                var records = Reconcile(Banks(mod));
                var pack = Current(records, selected);
                string source = Folder(pack);
                string target = pack.Enabled ? DisabledFolder(pack) : mod;
                VoiceFiles.CheckPath(source);
                VoiceFiles.CheckPath(target);
                foreach (string name in pack.Files)
                {
                    string from = Util.SafeCombine(source, name);
                    string to = Util.SafeCombine(target, name);
                    VoiceFiles.CheckPath(from);
                    VoiceFiles.CheckPath(to);
                    if (File.Exists(to) || Directory.Exists(to))
                        throw new IOException(Lang.T("目标目录已有同名文件，已取消切换。", "A file already exists at the destination.") + "\n" + to);
                    try { using (File.Open(from, FileMode.Open, FileAccess.Read, FileShare.None)) { } }
                    catch (IOException ex)
                    {
                        throw new IOException(Lang.T("文件无法独占访问，请先关闭游戏后重试。", "Close the game and retry.") +
                            "\n" + name + "\n" + ex.Message, ex);
                    }
                }

                Directory.CreateDirectory(target);
                Recovery.BeginVoice(pack, source, index);
                var moved = new List<string>();
                try
                {
                    foreach (string name in pack.Files)
                    {
                        File.Move(Path.Combine(source, name), Path.Combine(target, name));
                        moved.Add(name);
                    }
                    pack.Enabled = !pack.Enabled;
                    pack.DisabledAt = pack.Enabled ? "" : DateTime.UtcNow.ToString("o");
                    Save(records);
                }
                catch (Exception ex)
                {
                    var errors = new List<string>();
                    for (int i = moved.Count - 1; i >= 0; i--)
                    {
                        string name = moved[i];
                        try { File.Move(Path.Combine(target, name), Path.Combine(source, name)); }
                        catch (Exception restore) { errors.Add(name + ": " + restore.Message); }
                    }
                    if (errors.Count != 0)
                        throw new IOException(Lang.T("部分文件未能移回，请检查两个目录。", "Some files could not be restored.") +
                            "\n" + source + "\n" + target + "\n" + string.Join("\n", errors), ex);
                    Recovery.Complete();
                    throw new IOException(Lang.T("切换失败。如文件被占用，请关闭游戏后重试。", "Switch failed. Close the game if files are in use.") +
                        "\n" + ex.Message, ex);
                }
                Recovery.Complete();
            }
        }

        public string Delete(VoicePack selected)
        {
            lock (Gate)
            {
                var records = Reconcile(Banks(mod));
                var current = Current(records, selected);
                string backup = VoiceFiles.BackupFolder(game);
                var paths = new Dictionary<string, string>(Compare);
                foreach (string name in current.Files)
                {
                    string path = Util.SafeCombine(Folder(current), name);
                    VoiceFiles.CheckPath(path);
                    paths.Add(path, Path.Combine(backup, name));
                }
                if (current.Enabled)
                {
                    string parked = DisabledFolder(current);
                    foreach (string name in Banks(parked).Keys)
                    {
                        string path = Util.SafeCombine(parked, name);
                        VoiceFiles.CheckPath(path);
                        string extra = Path.Combine(backup, "disabled");
                        Directory.CreateDirectory(extra);
                        paths.Add(path, Path.Combine(extra, name));
                    }
                }
                foreach (var pair in paths) File.Copy(pair.Key, pair.Value, false);

                if (File.Exists(index)) File.Copy(index, Path.Combine(backup, "packs.json"), false);

                var removed = new List<string>();
                try
                {
                    foreach (string path in paths.Keys)
                    {
                        VoiceFiles.CheckPath(path);
                        File.Delete(path);
                        removed.Add(path);
                    }
                    records.Remove(current);
                    Save(records);
                }
                catch
                {
                    try
                    {
                        foreach (string path in removed)
                            File.Copy(paths[path], path, false);
                    }
                    catch (Exception ex)
                    {
                        throw new IOException(Lang.T("恢复未完成，请检查备份目录。", "Restore incomplete. Check the backup folder.") +
                            "\n" + backup, ex);
                    }
                    throw;
                }
                string disabled = DisabledFolder(current);
                if (Directory.Exists(disabled))
                {
                    try { Directory.Delete(disabled, false); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                return backup;
            }
        }

        public string SetSource(string id, string link, bool force)
        {
            return SaveInfo(id, link, force, null);
        }

        public string SaveInfo(string id, string link, bool force, VoiceInfoChanges changes)
        {
            string normalized;
            if (!VoicePreview.TryLink(link, out normalized)) throw new ArgumentException(VoicePreview.LinkError);
            lock (Gate)
            {
                var records = Reconcile(Banks(mod));
                var pack = records.Single(p => p.Id == id);
                bool refresh = force || pack.Link != normalized;
                if (!refresh && changes == null) return null;
                if (changes != null)
                {
                    if (changes.Reset)
                        pack.CustomName = pack.CustomDescription = pack.CustomCover = null;
                    if (changes.Name != null) pack.CustomName = changes.Name.Length == 0 ? null : changes.Name;
                    if (changes.Description != null) pack.CustomDescription = changes.Description;
                    if (changes.CoverChanged)
                        pack.CustomCover = changes.Cover == null ? "" : VoiceCover.Store(changes.Cover, Cache);
                }
                if (refresh)
                {
                    pack.Link = normalized;
                    pack.Description = pack.Cover = pack.FetchedAt = "";
                    pack.Revision = Guid.NewGuid().ToString("N");
                }
                Save(records);
                return refresh ? pack.Revision : null;
            }
        }

        public void Finish(string revision, VoicePreview preview)
        {
            lock (Gate)
            {
                var records = Reconcile(Banks(mod));
                var pack = records.FirstOrDefault(p => p.Revision == revision);
                if (pack == null) return;
                pack.Description = preview.Description;
                pack.Cover = preview.Cover;
                pack.FetchedAt = DateTime.UtcNow.ToString("o");
                Save(records);
            }
        }

        public string CoverPath(VoicePack pack)
        {
            return CoverPath(pack.DisplayCover);
        }

        public string CoverPath(string cover)
        {
            if (!cover.StartsWith("covers/", StringComparison.Ordinal) ||
                !cover.EndsWith(".png", StringComparison.Ordinal) || cover.Length != 75 ||
                cover.Substring(7, 64).Any(c => !Uri.IsHexDigit(c))) return "";
            string path = Path.Combine(directory, cover.Replace('/', '\\'));
            VoiceFiles.CheckPath(path);
            return path;
        }
    }
}
