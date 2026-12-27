using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WtSkin
{
    internal static class ReleaseDates
    {
        private const string FileName = "installed-release.ini";
        private static readonly Regex Iso = new Regex(
            @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})$",
            RegexOptions.CultureInvariant);

        public static bool TryUtc(string value, out DateTime utc)
        {
            utc = DateTime.MinValue;
            DateTimeOffset parsed;
            if (string.IsNullOrEmpty(value) || !Iso.IsMatch(value) ||
                !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return false;
            utc = parsed.UtcDateTime;
            return true;
        }

        public static bool IsNew(string current, DateTime baseline, string tag, string title, string published)
        {
            DateTime date;
            if (!TryUtc(published, out date) || date <= baseline || baseline == DateTime.MinValue) return false;
            SemVer version, remote;
            if (!SemVer.TryParse(current, out version) || !SemVer.TryParse(tag, out remote)) return false;
            if (version.IsSame(remote)) return false;
            var titleVersion = Regex.Match(title ?? "", @"(?<![\d.])v?\d+\.\d+\.\d+(?:\.\d+)?(?![\d.])", RegexOptions.IgnoreCase);
            return !titleVersion.Success || !version.IsSame(SemVer.ParseOrUnknown(titleVersion.Value));
        }

        public static DateTime Baseline()
        {
            DateTime published;
            string path = Path.Combine(Config.InstallDir, FileName);
            if (Path.GetFileName(Config.CurrentExe).Equals("WTSkinManager.WinUI.exe", StringComparison.OrdinalIgnoreCase))
                path = Path.Combine(Config.ExeDir, FileName);
            if (AppInfo.AppVersion.IsSame(SemVer.ParseOrUnknown(Ini.Read(path, "version"))) &&
                TryUtc(Ini.Read(path, "publishedAt"), out published) &&
                string.Equals(Ini.Read(path, "sha256"), UpdateDownloader.HashFile(Config.CurrentExe), StringComparison.OrdinalIgnoreCase))
                return published;
            return BuildInfo.BuildUtc;
        }

        public static void Record(string folder, string version, string published, string sha)
        {
            DateTime date;
            if (!TryUtc(published, out date) || string.IsNullOrEmpty(sha) || SemVer.ParseOrUnknown(version).IsUnknown) return;
            string file = Path.Combine(folder, FileName);
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, new[] { "version=" + version, "publishedAt=" + date.ToString("o", CultureInfo.InvariantCulture),
                    "sha256=" + sha }, new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static Dictionary<string, object> Latest(List<object> releases, Dictionary<string, object> newest)
        {
            DateTime latest = DateTime.MinValue;
            if (newest != null) TryUtc(Json.Str(newest, "published_at"), out latest);
            foreach (var item in releases)
            {
                var row = item as Dictionary<string, object>;
                if (row == null) throw new InvalidDataException();
                if (object.Equals(Json.Get(row, "draft"), true) || object.Equals(Json.Get(row, "prerelease"), true)) continue;
                DateTime published;
                if (!TryUtc(Json.Str(row, "published_at"), out published)) throw new InvalidDataException("published_at");
                if (published > latest) { newest = row; latest = published; }
            }
            return newest;
        }
    }
}
