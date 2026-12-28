using System;
using System.Collections.Generic;
using System.IO;
using WtSkin;

internal static class UpdateDateTests
{
    private const string Current = "3.9.36";
    private const string Before = "2026-12-24T00:00:00Z";
    private const string Base = "2026-12-25T00:00:00Z";
    private const string After = "2026-12-26T00:00:00Z";
    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + (++passed) + " " + name);
    }

    private static Dictionary<string, object> Release(string tag, string published, bool draft = false, bool prerelease = false)
    {
        var row = new Dictionary<string, object>
        {
            { "tag_name", tag }, { "draft", draft }, { "prerelease", prerelease }, { "assets", new List<object>() }
        };
        if (published != null) row.Add("published_at", published);
        return row;
    }

    public static int Main()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wtsm-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Config.InstallDir = folder;
        try
        {
            DateTime baseline;
            if (!ReleaseDates.TryUtc(Base, out baseline)) throw new Exception("Invalid baseline");
            Check(ReleaseDates.IsNew(Current, baseline, "v0.0.0.0", "", After), "new date, smaller tag");
            Check(ReleaseDates.IsNew(Current, baseline, "v1.0.0.1", "", After), "WinUI upgrade from 3.9.36");
            Check(SemVer.ParseOrUnknown("v1.0.0.1").ToDisplay() == "1.0.0.1", "WinUI four-part version");
            Check(!ReleaseDates.IsNew("0.0.0.0", baseline, "v0.0.0.0", "", After), "same zero tag");
            Check(SemVer.ParseOrUnknown("v0.0.0.0").ToDisplay() == "0.0.0.0", "four zero groups");
            Check(!ReleaseDates.IsNew(Current, baseline, "v9.9.9", "", Before), "older date");
            Check(!ReleaseDates.IsNew(Current, baseline, "v0.3.0.1", "", "2026-12-25T08:00:00+08:00"), "equal UTC instant");
            Check(!ReleaseDates.IsNew(Current, baseline, "v3.9.36", "", After), "same tag");
            Check(!ReleaseDates.IsNew(Current, baseline, "v0.3.0.1", "WTSkinManager v3.9.36", After), "same title");
            Check(UpdateService.Parse(Release("v0.3.0.1", null), null).State == UpdateState.UpToDate, "missing date");
            Check(UpdateService.Parse(Release("v0.3.0.1", "2026-02-30T12:00:00Z"), null).State == UpdateState.UpToDate, "invalid date");
            var failure = UpdateService.Failure(UpdateFailure.Network, "offline", null);
            var cached = UpdateService.CachedResult();
            Check(failure.State == UpdateState.UpToDate && cached.State == UpdateState.UpToDate &&
                cached.FromCache && UpdateService.ReadCache().IsFresh, "silent failure and cache");
            Check(failure.Failure == UpdateFailure.Network && cached.Failure == UpdateFailure.Network,
                "manual checks can distinguish live and cached failures");
            Check(ReleaseDates.IsNew("1.0.0.2", baseline, "v1.0.0.3", "WTSkinManager v1.0.0.3", After),
                "WinUI 1.0.0.2 detects later 1.0.0.3");
            var selected = ReleaseDates.Latest(new List<object>
            {
                Release("v1.0.0", After, true), Release("v1.1.0", After, false, true),
                Release("v0.3.0.1", Base), Release("v9.9.9", Before)
            }, null);
            Check(Json.Str(selected, "tag_name") == "v0.3.0.1", "latest stable release");
            UpdateService.MarkNotified(Base);
            Check(!UpdateService.ShouldNotify(Before) && !UpdateService.ShouldNotify(Base) &&
                UpdateService.ShouldNotify(After), "notification deduplication");
            var cache = UpdateService.ReadCache();
            DateTime checkedAt = cache.LastCheck;
            Check(cache.IsFreshAt(checkedAt.AddSeconds(59)), "cached before one minute");
            Check(!cache.IsFreshAt(checkedAt.AddMinutes(1)), "expires at exactly one minute");
            Check(!cache.IsFreshAt(checkedAt.AddSeconds(61)), "expired after one minute");
            Check(!cache.IsFreshAt(checkedAt.AddSeconds(-1)), "clock rollback invalidates cache");
            string hash = UpdateDownloader.HashFile(Config.CurrentExe);
            ReleaseDates.Record(folder, AppInfo.VersionText, Base, hash);
            if (ReleaseDates.Baseline() != baseline) throw new Exception("Installed date not restored");
            var update = UpdateService.Parse(Release("v0.3.0.1", After), UpdateService.ReadCache());
            if (update.State != UpdateState.NewVersion || UpdateService.CachedResult().State != UpdateState.NewVersion)
                throw new Exception("Date decision failed in the live or cached path");
            ReleaseDates.Record(folder, AppInfo.VersionText, Base, "different");
            if (ReleaseDates.Baseline() != BuildInfo.BuildUtc) throw new Exception("Stale date was used");
            Console.WriteLine("PASS installed baseline, stale marker and cached decision");
            return 0;
        }
        finally
        {
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.Delete(file);
            if (Directory.Exists(Config.CacheDir)) Directory.Delete(Config.CacheDir);
            if (Directory.Exists(Config.LogDir)) Directory.Delete(Config.LogDir);
            if (Directory.Exists(Config.BackupDir)) Directory.Delete(Config.BackupDir);
            Directory.Delete(folder);
        }
    }
}
