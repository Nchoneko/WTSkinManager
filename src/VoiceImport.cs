using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace WtSkin
{
    internal enum VoiceConflict { Skip, Overwrite, Cancel }

    internal sealed class VoiceImport : IDisposable
    {
        private sealed class Bank
        {
            public string Name;
            public string Path;
            public ZipArchiveEntry Entry;
            public long Size;
            public bool Exists;
            public VoicePack Pack;

            public void Stage(Stream output)
            {
                Stream input;
                try { input = Entry != null ? Entry.Open() : File.OpenRead(Path); }
                catch (InvalidDataException)
                {
                    if (Entry == null) throw;
                    VoiceDeflate64.Extract(Path, Entry, output);
                    return;
                }
                using (input)
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + read > Size) throw Invalid(Name);
                        output.Write(buffer, 0, read);
                    }
                }
            }
        }

        private readonly string game;
        private readonly Dictionary<string, VoicePack> installed;
        private readonly VoiceLibrary library;
        private readonly List<Bank> banks = new List<Bank>();
        private readonly List<ZipArchive> archives = new List<ZipArchive>();
        private readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private const long MaxBytes = 8L * 1024 * 1024 * 1024;
        private long bytes;
        public int Imported { get; private set; }
        public int Skipped { get; private set; }
        public int Notes { get; private set; }
        public int Conflicts { get; private set; }
        public string BackupFolder { get; private set; }
        public int Count { get { return banks.Count; } }
        public bool HasDisabled { get { return banks.Any(b => !b.Pack.Enabled); } }

        public VoiceImport(string game, string[] paths)
        {
            this.game = game;

            library = new VoiceLibrary(game);
            installed = library.Scan().ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string path in paths)
                {
                    var pack = VoicePack.Imported(path);
                    VoicePack existing;
                    if (installed.TryGetValue(pack.Id, out existing))
                    {
                        pack.Enabled = existing.Enabled;
                        pack.DisabledAt = existing.DisabledAt;
                    }
                    string ext = Path.GetExtension(path);
                    if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        var archive = ZipFile.OpenRead(path);
                        archives.Add(archive);
                        foreach (var entry in archive.Entries)
                        {
                            if (!entry.FullName.EndsWith(".bank", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!Util.IsSafeRel(entry.FullName)) throw Invalid(entry.FullName);
                            Add(Path.GetFileName(entry.FullName), path, entry, pack);
                        }
                    }
                    else if (ext.Equals(".bank", StringComparison.OrdinalIgnoreCase))
                        Add(Path.GetFileName(path), path, null, pack);
                    else throw Invalid(path);
                }
            }
            catch { Dispose(); throw; }
        }

        public static bool IsNote(string name)
        {
            return name.StartsWith("#", StringComparison.Ordinal) ||
                name.IndexOf("READ_ME", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static InvalidDataException Invalid(string name)
        {
            return new InvalidDataException(Lang.T("无法导入此文件", "Cannot import this file") + "\n" + name);
        }

        private void Add(string name, string path, ZipArchiveEntry entry, VoicePack pack)
        {
            if (IsNote(name)) { Notes++; Skipped++; return; }
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Length > 255 ||
                Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\s*\.", RegexOptions.IgnoreCase) ||
                name.Length <= 5 || !names.Add(name)) throw Invalid(name);
            string dest = Util.SafeCombine(library.Folder(pack), name);
            VoiceFiles.CheckPath(dest);
            bool exists = File.Exists(dest);
            if (Directory.Exists(dest)) throw Invalid(name);
            if (entry == null && string.Equals(Path.GetFullPath(path), dest, StringComparison.OrdinalIgnoreCase))
            {
                Skipped++;
                return;
            }
            long size = entry == null ? new FileInfo(path).Length : entry.Length;
            if (size <= 0 || size > MaxBytes - bytes || banks.Count >= 4096) throw Invalid(name);
            bytes += size;
            if (exists) Conflicts++;
            banks.Add(new Bank { Name = name, Path = path, Entry = entry, Size = size, Exists = exists, Pack = pack });
        }

        private static bool Matches(Stream staged, string path)
        {
            using (var current = File.OpenRead(path))
            {
                if (current.Length != staged.Length) return false;
                var left = new byte[81920];
                var right = new byte[left.Length];
                int count;
                while ((count = staged.Read(left, 0, left.Length)) != 0)
                {
                    if (current.Read(right, 0, count) != count) return false;
                    for (int i = 0; i < count; i++) if (left[i] != right[i]) return false;
                }
                return true;
            }
        }

        public void Install(VoiceConflict conflict)
        {
            if (conflict == VoiceConflict.Cancel) return;
            var unknown = new HashSet<string>(installed.Values.Where(p => p.Enabled && p.Unknown).SelectMany(p => p.Files),
                StringComparer.OrdinalIgnoreCase);
            var recorded = new List<VoicePack>();
            try
            {
                foreach (Bank bank in banks)
                {
                    string folder = library.Folder(bank.Pack);
                    bool skip = bank.Exists && conflict != VoiceConflict.Overwrite;
                    if (skip)
                    {
                        Skipped++;
                        // A skipped file can only acquire a ZIP owner when its bytes match.
                        if (!bank.Pack.Enabled || bank.Entry == null) continue;
                        bool shared = installed.Values.Any(p => p.Enabled && p.ZipName.Length > 0 &&
                            p.Id != bank.Pack.Id && p.Files.Contains(bank.Name, StringComparer.OrdinalIgnoreCase));
                        if (!shared && !unknown.Contains(bank.Name)) continue;
                    }
                    if (BackupFolder == null) BackupFolder = VoiceFiles.BackupFolder(game);
                    string temp = Path.Combine(BackupFolder, Guid.NewGuid().ToString("N") + ".tmp");
                    using (var stage = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite,
                        FileShare.None, 81920, FileOptions.DeleteOnClose))
                    {
                        bank.Stage(stage);
                        if (stage.Length != bank.Size) throw Invalid(bank.Name);
                        stage.Position = 0;
                        string path = Util.SafeCombine(folder, bank.Name);
                        if (skip)
                        {
                            if (!Matches(stage, path)) continue;
                        }
                        else
                        {
                            VoiceFiles.CheckPath(folder);
                            Directory.CreateDirectory(folder);
                            if (bank.Exists)
                                VoiceFiles.Replace(path, Path.Combine(BackupFolder, bank.Name), stage, null, null);
                            else VoiceFiles.Create(path, stage, null);
                            Imported++;
                        }
                        if (bank.Pack.Files.Count == 0) recorded.Add(bank.Pack);
                        bank.Pack.Files.Add(bank.Name);
                    }
                }
            }
            finally
            {
                if (recorded.Count > 0) library.Record(recorded);
            }
        }

        public void Dispose()
        {
            foreach (var archive in archives) archive.Dispose();
            archives.Clear();
        }
    }
}
