using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace WtSkin
{
    internal sealed class VoicePreview
    {
        private const string Live = "live.warthunder.com";
        public static string LinkError
        {
            get { return Lang.T("只允许 live.warthunder.com 的 HTTPS 链接。", "Only HTTPS links on live.warthunder.com are allowed."); }
        }
        public string Description = "", Cover = "";
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);
        private static readonly Regex Tags = new Regex(
            @"<(meta|img)\b(?:[^'""<>]|""[^""]*""|'[^']*')*>", RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex Attributes = new Regex(
            @"([\w:-]+)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase, MatchTimeout);

        public static bool TryLink(string text, out string result)
        {
            result = text.Trim();
            if (result.Length == 0) return true;
            if (result.Length > 2048 || result.IndexOfAny(new[] { '\\', '\n', '\r', '\t' }) >= 0) return false;
            if (result.StartsWith(Live + "/", StringComparison.OrdinalIgnoreCase) ||
                result.Equals(Live, StringComparison.OrdinalIgnoreCase)) result = "https://" + result;
            Uri uri;
            if (!Uri.TryCreate(result, UriKind.Absolute, out uri) || !Allowed(uri, false) ||
                !result.StartsWith("https://" + Live, StringComparison.OrdinalIgnoreCase)) return false;
            result = uri.AbsoluteUri;
            return true;
        }

        private static bool Allowed(Uri uri, bool image)
        {
            if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0) return false;
            if (uri.Host == Live) return true;
            return image && (uri.Host.EndsWith(".warthunder.com", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.EndsWith(".gaijinent.com", StringComparison.OrdinalIgnoreCase));
        }

        private static string Value(Dictionary<string, string> attributes, string key)
        {
            string value;
            return attributes.TryGetValue(key, out value) ? value : "";
        }

        internal static List<string> Parse(string html, out string description)
        {
            var images = new List<string>();
            string ogImage = "", ogText = "", metaText = "", firstImage = "";
            foreach (Match tag in Tags.Matches(html))
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match attr in Attributes.Matches(tag.Value))
                {
                    string value = attr.Groups[2].Value + attr.Groups[3].Value + attr.Groups[4].Value;
                    values[attr.Groups[1].Value] = WebUtility.HtmlDecode(value).Trim();
                }
                if (tag.Groups[1].Value.Equals("meta", StringComparison.OrdinalIgnoreCase))
                {
                    string key = Value(values, "property");
                    if (key.Length == 0) key = Value(values, "name");
                    key = key.ToLowerInvariant();
                    string content = Value(values, "content");
                    if (key == "og:image" && ogImage.Length == 0) ogImage = content;
                    if (key == "og:description" && ogText.Length == 0) ogText = content;
                    if (key == "description" && metaText.Length == 0) metaText = content;
                }
                else
                {
                    string src = Value(values, "data-src");
                    if (src.Length == 0) src = Value(values, "src");
                    if (src.Length == 0 || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
                    string hint = (Value(values, "class") + " " + Value(values, "id") + " " + src).ToLowerInvariant();
                    if (hint.Contains("avatar") || hint.Contains("logo") || hint.Contains("icon")) continue;
                    if (hint.Contains("preview") || hint.Contains("thumbnail") || hint.Contains("post-image"))
                    {
                        if (images.Count == 0) images.Add(src);
                    }
                    else if (firstImage.Length == 0) firstImage = src;
                }
            }
            if (ogImage.Length != 0) images.Insert(0, ogImage);
            if (images.Count == 0 && firstImage.Length != 0) images.Add(firstImage);
            description = Regex.Replace(ogText.Length == 0 ? metaText : ogText, @"\s+", " ").Trim();
            if (description.Length > 2048) description = description.Substring(0, 2048);
            return images;
        }

        private static byte[] Download(Uri uri, bool image)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            int max = image ? 8 * 1024 * 1024 : 2 * 1024 * 1024;
            for (int i = 0; i < 4; i++)
            {
                if (!Allowed(uri, image)) throw new InvalidDataException();
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "WTSkinManager/" + AppInfo.VersionText;
                request.AllowAutoRedirect = false;
                request.Timeout = request.ReadWriteTimeout = 8000;
                request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                    {
                        uri = new Uri(uri, response.Headers["Location"]);
                        continue;
                    }
                    if (response.ContentLength > max) throw new InvalidDataException();
                    using (var stream = response.GetResponseStream())
                    using (var result = new MemoryStream())
                    {
                        byte[] buffer = new byte[16384];
                        int count;
                        while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (result.Length + count > max) throw new InvalidDataException();
                            result.Write(buffer, 0, count);
                        }
                        return result.ToArray();
                    }
                }
            }
            throw new InvalidDataException();
        }

        private static void SaveImage(byte[] bytes, string path)
        {
            using (var stream = new MemoryStream(bytes))
            using (var source = Image.FromStream(stream, false, true))
            {
                if ((long)source.Width * source.Height > 24000000) throw new InvalidDataException();
                double scale = Math.Min(1, 1280.0 / Math.Max(source.Width, source.Height));
                using (var image = new Bitmap(source, Math.Max(1, (int)(source.Width * scale)),
                    Math.Max(1, (int)(source.Height * scale))))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
                    try
                    {
                        image.Save(temp, ImageFormat.Png);
                        if (File.Exists(path)) File.Replace(temp, path, null);
                        else File.Move(temp, path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
            }
        }

        public static VoicePreview Fetch(string url, string cache, bool force)
        {
            return Fetch(url, cache, force, Download);
        }

        internal static VoicePreview Fetch(string url, string cache, bool force, Func<Uri, bool, byte[]> download)
        {
            var preview = new VoicePreview();
            string link;
            if (!TryLink(url, out link) || link.Length == 0) return preview;
            var page = new Uri(link);
            List<string> images;
            try
            {
                string html = Encoding.UTF8.GetString(download(page, false));
                images = Parse(html, out preview.Description);
            }
            catch { return preview; }
            foreach (string src in images)
            {
                try
                {
                    var uri = new Uri(page, src);
                    if (!Allowed(uri, true)) continue;
                    string key = VoiceLibrary.Hash(uri.AbsoluteUri);
                    string path = Path.Combine(cache, key + ".png");
                    VoiceFiles.CheckPath(path);
                    if (force || !File.Exists(path)) SaveImage(download(uri, true), path);
                    preview.Cover = "covers/" + key + ".png";
                    break;
                }
                catch { /* Try the next preview, leaving the placeholder on failure. */ }
            }
            return preview;
        }
    }
}
