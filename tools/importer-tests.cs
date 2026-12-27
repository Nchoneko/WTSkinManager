// Run tools/run-regressions.ps1 from PowerShell.
using System;
using System.IO;
using System.IO.Compression;
using WtSkin;

internal static class ImporterTests
{
    private const long GiB = 1024L * 1024 * 1024;
    private static int passed;

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    private static void CountLimits()
    {
        long done = 2 * GiB; // Previous backup and rollback.
        for (int i = 0; i < 2; i++)
        {
            long zip = 0;
            for (int j = 0; j < 5; j++)
            {
                long file = 0;
                Importer.CountExtracted((int)(GiB / 2), ref file, ref zip, ref done);
            }
            Check(zip == 5 * GiB / 2, "2.5 GiB ZIP " + i);
        }
        Check(done == 7 * GiB, "aggregate progress includes backup and rollback");
        long current = 0, archive = 4 * GiB - 1;
        Importer.CountExtracted(1, ref current, ref archive, ref done);
        Check(archive == 4 * GiB, "exactly 4 GiB");
        bool rejected = false;
        try { Importer.CountExtracted(1, ref current, ref archive, ref done); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "4 GiB plus one byte");
        archive = 0;
        current = GiB / 2;
        rejected = false;
        try { Importer.CountExtracted(1, ref current, ref archive, ref done); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "single file over 512 MiB");
    }

    private static void Space(bool same, long game, long backup, string failure)
    {
        ImportSpace space = new ImportSpace(path =>
        {
            bool first = path.StartsWith(@"D:\", StringComparison.OrdinalIgnoreCase);
            return new ImportSpace.Volume {
                Id = first || same ? "game" : "backup",
                Root = first ? @"D:\" : @"C:\",
                Available = first ? game : backup
            };
        });
        space.Add(@"D:\game\..\skins", GiB);
        space.Add(@"C:\app\backups", 2 * GiB);
        string error = "";
        try { space.Check(); }
        catch (IOException ex) { error = ex.Message; }
        Check(failure == null ? error.Length == 0 :
            error.StartsWith(failure) && error.Contains("GB") &&
            error.Contains(Lang.T("需约", "Required")) && error.Contains(Lang.T("可用", "available")),
            (same ? "same volume " : "separate volumes ") + (failure ?? "enough"));
    }

    private static void DiskLimits()
    {
        Config.Language = "en";
        long minimum = 3 * GiB + 3 * GiB / 5;
        Space(true, minimum, minimum, null);
        Space(true, minimum - 1, minimum - 1, @"D:\");
        Space(false, 2 * GiB, 3 * GiB, null);
        Space(false, GiB, 3 * GiB, @"D:\");
        Config.Language = "zh";
        Space(false, 2 * GiB, 2 * GiB, @"C:\");
        ImportSpace unavailable = new ImportSpace(path => { throw new IOException("offline"); });
        bool rejected = false;
        try { unavailable.Add(@"D:\game", 1); }
        catch (IOException ex) { rejected = ex.Message.Contains(@"D:\game"); }
        Check(rejected, "query failure stops import");
    }

    private static ImportTarget Target(string folder, string name)
    {
        SkinPackage package = new SkinPackage { IsZip = true, SourcePath = Path.Combine(Config.InstallDir, name + ".zip") };
        using (ZipArchive zip = ZipFile.Open(package.SourcePath, ZipArchiveMode.Create))
        {
            foreach (string file in new[] { "unit.blk", "texture.dds", "readme.txt" })
            {
                using (Stream output = zip.CreateEntry(file).Open()) output.WriteByte(42);
                package.Files.Add(new PackageEntry { Rel = file, Length = 1, ZipIndex = package.Files.Count });
                package.TotalBytes++;
            }
        }
        return new ImportTarget {
            Folder = folder, SkinName = name, Package = package, Policy = SkinConflictPolicy.Overwrite,
            Unit = new DetectedUnit { UnitId = "unit", BlkRel = "unit.blk" }
        };
    }

    private static void SelectedVehicles()
    {
        string folder = Path.Combine(Config.UserSkinsDir, "template_unit");
        string other = Path.Combine(Config.UserSkinsDir, "template_other");
        Directory.CreateDirectory(other);
        ImportTarget selected = Target(folder, "selected");
        selected.Package.TopFolderName = "selected";
        selected.Package.Units.Add(selected.Unit);
        selected.Package.Units.Add(new DetectedUnit { UnitId = "other", Selected = false });
        selected.Package.Units.Add(new DetectedUnit { UnitId = "missing", Selected = false });
        ImportTarget ignored = Target(folder, "ignored");
        ignored.Package.TopFolderName = "ignored";
        ignored.Unit.Selected = false;
        ignored.Package.Units.Add(ignored.Unit);
        var packages = new System.Collections.Generic.List<SkinPackage> { selected.Package, ignored.Package };
        ImportPlan plan = Importer.Build(packages);
        Check(plan.Targets.Count == 1 && plan.Targets[0].Unit == selected.Unit && plan.Missing.Count == 0,
            "only checked vehicles enter the plan");
        ImportResult result = Importer.Execute(plan, null, null);
        Check(result.DoneTargets.Count == 1 && File.Exists(Path.Combine(folder, "selected", "unit.blk")) &&
            !Directory.Exists(Path.Combine(folder, "ignored")) && Directory.GetFileSystemEntries(other).Length == 0,
            "unchecked packages and vehicles are untouched");
        selected.Package.Units[2].Selected = true;
        plan = Importer.Build(packages);
        Check(plan.Missing.Count == 1 && plan.Missing[0].UnitId == "missing" && plan.Targets.Count == 1,
            "checked missing folders do not block valid targets");
        selected.Unit.Selected = false;
        selected.Package.Units[2].Selected = false;
        Check(Importer.Build(packages).Targets.Count == 0, "empty selection produces no targets");
    }

    private static void Import(string root)
    {
        Config.GameDir = Path.Combine(root, "game");
        ImportSpace.Volume game = ImportSpace.Resolve(Config.GameDir);
        ImportSpace.Volume app = ImportSpace.Resolve(Config.InstallDir);
        Console.WriteLine("Game volume " + game.Root + ", backup volume " + app.Root);
        Directory.CreateDirectory(Config.InstallDir);
        string folder = Path.Combine(Config.UserSkinsDir, "template_unit");
        ImportPlan plan = new ImportPlan();
        plan.Targets.Add(Target(folder, "first"));
        plan.Targets.Add(Target(folder, "second"));
        long progress = 0;
        ImportResult result = Importer.Execute(plan, (done, total, name) => {
            if (done < progress || total != 4) throw new Exception("progress");
            progress = done;
        }, null);
        Check(result.Done.Count == 2 && result.Bytes == 4 && progress == 4, "two real ZIPs and progress");
        string dir = plan.Targets[0].TargetDir;
        Check(!File.Exists(Path.Combine(dir, "readme.txt")), "ignored files excluded");
        plan.Targets.RemoveAt(1);
        string old = Path.Combine(dir, "old.dds");
        File.WriteAllText(old, "original");
        Check(Importer.EstimateBytes(plan) == 12, "overwrite includes backup once");
        // The game needs 2 bytes, the backup needs 10 plus its 20% margin.
        foreach (bool gameShort in new[] { true, false })
        {
            ImportSpace space = new ImportSpace(path =>
            {
                bool skin = path.StartsWith(Config.GameDir, StringComparison.OrdinalIgnoreCase);
                return new ImportSpace.Volume {
                    Id = skin ? "game" : "backup", Root = skin ? @"D:\" : @"C:\",
                    Available = skin ? (gameShort ? 1 : 2) : (gameShort ? 12 : 11)
                };
            });
            result = Importer.Execute(plan, null, null, space);
            Check(result.Failed.Count == 1 && result.Failed[0].Contains(gameShort ? "D:" : "C:") &&
                File.ReadAllText(old) == "original" && result.Bytes == 0, "preflight preserves old files " + gameShort);
        }
        bool stop = false;
        result = Importer.Execute(plan, (done, total, name) => { if (done == 11) stop = true; }, () => stop);
        Check(result.Failed.Count == 1 && File.ReadAllText(old) == "original" &&
            result.Bytes == 21, "cancel after first entry restores previous files");
        plan.Targets[0].Package.Files[1].ZipIndex = 100;
        result = Importer.Execute(plan, null, null);
        Check(result.Failed.Count == 1 && File.ReadAllText(old) == "original", "invalid entry rolls back");
        plan.Targets[0].Policy = SkinConflictPolicy.Skip;
        Check(Importer.EstimateBytes(plan) == 0, "skipped target costs zero");
        plan.Targets[0].Policy = SkinConflictPolicy.Overwrite;
        plan.Targets[0].Package.Files[1].ZipIndex = 1;
        result = Importer.Execute(plan, null, null);
        Check(result.Done.Count == 1 && result.Bytes == 12 && !File.Exists(old), "single ZIP overwrite");
    }

    private static void InterruptedSkin(string root)
    {
        string name = "interrupted";
        string folder = Path.Combine(Config.UserSkinsDir, "template_unit");
        string skin = Path.Combine(folder, name);
        Directory.CreateDirectory(skin);
        File.WriteAllText(Path.Combine(skin, "old.dds"), "original");
        var child = new System.Diagnostics.ProcessStartInfo(
            typeof(ImporterTests).Assembly.Location, "--interrupt \"" + root + "\" \"" + Config.InstallDir + "\"");
        child.UseShellExecute = false;
        using (var process = System.Diagnostics.Process.Start(child))
        {
            process.WaitForExit();
            Check(process.ExitCode == 73 && Recovery.Pending && File.Exists(Path.Combine(skin, "unit.blk")),
                "abrupt exit leaves recoverable operation");
        }
        string saved = Recovery.Restore();
        Check(!Recovery.Pending && File.ReadAllText(Path.Combine(skin, "old.dds")) == "original" &&
            File.Exists(Path.Combine(saved, "unit.blk")), "restart restores skin and preserves interrupted files");

        string fresh = Path.Combine(folder, "fresh");
        Recovery.BeginSkin(fresh, null, false);
        Directory.CreateDirectory(fresh);
        File.WriteAllText(Path.Combine(fresh, "new.dds"), "partial");
        saved = Recovery.Restore();
        Check(!Directory.Exists(fresh) && File.Exists(Path.Combine(saved, "new.dds")), "new skin recovery");
        string outside = Path.Combine(root, "outside");
        Directory.CreateDirectory(outside);
        Recovery.BeginSkin(outside, null, false);
        bool blocked = false;
        try { Recovery.Restore(); }
        catch (InvalidDataException) { blocked = true; }
        Check(blocked && Directory.Exists(outside) && Recovery.Pending, "out-of-scope recovery refused");
        Recovery.Complete();
    }

    private static void InterruptedVoice()
    {
        var library = new VoiceLibrary(Config.GameDir);
        string source = VoiceFiles.ModDirectory(Config.GameDir);
        Directory.CreateDirectory(source);
        var pack = VoicePack.Imported("sample.zip");
        pack.Files.Add("sample.bank");
        pack.Files.Add("sample.assets.bank");
        foreach (string name in pack.Files) File.WriteAllText(Path.Combine(source, name), name);
        library.Record(new[] { pack });
        pack = library.Scan()[0];
        string index = Directory.GetFiles(Config.InstallDir, "packs.json", SearchOption.AllDirectories)[0];
        string target = library.DisabledFolder(pack);
        Directory.CreateDirectory(target);
        Recovery.BeginVoice(pack, source, index);
        File.Move(Path.Combine(source, pack.Files[0]), Path.Combine(target, pack.Files[0]));
        File.WriteAllText(Path.Combine(source, pack.Files[0]), "conflict");
        bool blocked = false;
        try { Recovery.Restore(); }
        catch (IOException) { blocked = true; }
        Check(blocked && Recovery.Pending && File.Exists(Path.Combine(target, pack.Files[0])),
            "voice collision blocks recovery without overwriting");
        File.Delete(Path.Combine(source, pack.Files[0]));
        Recovery.Restore();
        Check(!Recovery.Pending && library.Scan()[0].Enabled &&
            File.ReadAllText(Path.Combine(source, pack.Files[0])) == pack.Files[0], "partial voice switch restored");
        library.Toggle(library.Scan()[0]);
        Check(!Recovery.Pending && !library.Scan()[0].Enabled, "disable clears journal");
        library.Toggle(library.Scan()[0]);
        Check(!Recovery.Pending && library.Scan()[0].Enabled, "enable clears journal");
    }

    private static void ChunkCancel(string folder, bool zip)
    {
        string name = zip ? "large-zip" : "large-folder";
        string path = Path.Combine(Config.InstallDir, name + (zip ? ".zip" : ".dds"));
        byte[] bytes = new byte[768 * 1024];
        new Random(42).NextBytes(bytes);
        if (zip)
        {
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            using (var output = archive.CreateEntry("texture.dds").Open()) output.Write(bytes, 0, bytes.Length);
        }
        else File.WriteAllBytes(path, bytes);
        var package = new SkinPackage { IsZip = zip, SourcePath = path, TotalBytes = bytes.Length };
        package.Files.Add(new PackageEntry { Rel = "texture.dds", FullPath = path, Length = bytes.Length, ZipIndex = 0 });
        var target = new ImportTarget { Folder = folder, SkinName = name, Package = package,
            Policy = SkinConflictPolicy.Overwrite, Unit = new DetectedUnit { UnitId = "unit" } };
        Directory.CreateDirectory(target.TargetDir);
        string old = Path.Combine(target.TargetDir, "old.dds");
        File.WriteAllText(old, "original");
        var plan = new ImportPlan();
        plan.Targets.Add(target);
        bool cancel = false, restoring = false;
        var result = Importer.Execute(plan, (done, total, current) => {
            if (done >= 256 * 1024) cancel = true;
            if (current.Contains("恢复")) restoring = true;
        }, () => cancel);
        Check(result.Failed.Count == 1 && result.Bytes == 256 * 1024 + 16 && restoring &&
            File.ReadAllText(old) == "original" && !File.Exists(Path.Combine(target.TargetDir, "texture.dds")) &&
            !Recovery.Pending, "cancel inside " + name);
    }

    public static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--interrupt")
        {
            Config.GameDir = Path.Combine(args[1], "game");
            Config.InstallDir = args[2];
            var plan = new ImportPlan();
            plan.Targets.Add(Target(Path.Combine(Config.UserSkinsDir, "template_unit"), "interrupted"));
            Importer.Execute(plan, (done, total, name) => { if (done == 9) Environment.Exit(73); }, null);
            return 1;
        }
        string root = Path.Combine(Path.GetTempPath(), "wtsm-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Config.InstallDir = Path.Combine(Path.GetDirectoryName(typeof(ImporterTests).Assembly.Location), Path.GetFileName(root));
        try
        {
            CountLimits();
            DiskLimits();
            Import(root);
            SelectedVehicles();
            string folder = Path.Combine(Config.UserSkinsDir, "template_unit");
            ChunkCancel(folder, true);
            ChunkCancel(folder, false);
            InterruptedSkin(root);
            InterruptedVoice();
            Console.WriteLine("PASS " + passed + " checks");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL " + ex.Message);
            return 1;
        }
        finally
        {
            if (Directory.Exists(Config.InstallDir)) Directory.Delete(Config.InstallDir, true);
            Directory.Delete(root, true);
        }
    }
}
