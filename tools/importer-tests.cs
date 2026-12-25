// PowerShell from the repo root, after building the project:
// $refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll' | ForEach-Object { "/r:$_" }
// & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /target:exe /main:ImporterTests /out:out/ImporterTests.exe $refs (Get-ChildItem src/*.cs).FullName (Resolve-Path tools/importer-tests.cs).Path
// if ($LASTEXITCODE -eq 0) { & out/ImporterTests.exe }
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
        int calls = 0;
        result = Importer.Execute(plan, null, () => ++calls == 3);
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

    public static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "wtsm-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Config.InstallDir = Path.Combine(Path.GetDirectoryName(typeof(ImporterTests).Assembly.Location), Path.GetFileName(root));
        try
        {
            CountLimits();
            DiskLimits();
            Import(root);
            Console.WriteLine("PASS " + passed + " checks");
            return 0;
        }
        finally
        {
            if (Directory.Exists(Config.InstallDir)) Directory.Delete(Config.InstallDir, true);
            Directory.Delete(root, true);
        }
    }
}
