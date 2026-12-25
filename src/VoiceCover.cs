using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace WtSkin
{
    internal static class VoiceCover
    {
        private const int MaxBytes = 5 * 1024 * 1024;
        private const int MaxPixels = 24000000;

        public static Bitmap Read(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            using (var stream = File.OpenRead(path))
            using (var image = Image.FromStream(stream, false, true))
                return new Bitmap(image);
        }

        public static Bitmap Select(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".webp")
                throw new InvalidDataException(Lang.T("请选择 PNG、JPG、JPEG 或 WebP 图片。", "Choose a PNG, JPG, JPEG or WebP image."));
            using (var input = File.OpenRead(path))
            {
                if (input.Length > MaxBytes)
                    throw new InvalidDataException(Lang.T("图片不能超过 5 MB。", "The image must be 5 MB or smaller."));
                if (input.Length < 12) throw Invalid();
                byte[] bytes = new BinaryReader(input).ReadBytes((int)input.Length);
                bool webp = ext == ".webp";
                if (webp && (System.Text.Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
                    System.Text.Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")) throw Invalid();
                try
                {
                    using (var data = new MemoryStream(bytes))
                    using (var image = webp ? DecodeWebP(data) : Image.FromStream(data, false, true))
                    {
                        if (!webp && image.RawFormat.Guid != (ext == ".png" ? ImageFormat.Png.Guid : ImageFormat.Jpeg.Guid))
                            throw Invalid();
                        if ((long)image.Width * image.Height > MaxPixels) throw Invalid();
                        double scale = Math.Min(1, 1280.0 / Math.Max(image.Width, image.Height));
                        return new Bitmap(image, Math.Max(1, (int)(image.Width * scale)),
                            Math.Max(1, (int)(image.Height * scale)));
                    }
                }
                catch (Exception)
                {
                    if (webp) throw new InvalidDataException(Lang.T("无法解码 WebP，请检查文件和 Windows WebP 图像扩展。",
                        "Cannot decode WebP. Check the file and Windows WebP Image Extensions."));
                    throw Invalid();
                }
            }
        }

        private static InvalidDataException Invalid()
        {
            return new InvalidDataException(Lang.T("图片无效、格式不匹配或尺寸过大。", "Invalid, mismatched or oversized image."));
        }

        // WIC uses the Windows WebP codec when installed. No external executable or new DLL is shipped.
        private static Bitmap DecodeWebP(Stream input)
        {
            try { return DecodeWic(input); }
            catch (Exception)
            {
                input.Position = 0;
                return DecodeWithWindowsEdge(input);
            }
        }

        private static Bitmap DecodeWic(Stream input)
        {
            var core = Assembly.Load("PresentationCore, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
            const string prefix = "System.Windows.Media.Imaging.";
            var decoder = core.GetType(prefix + "BitmapDecoder", true);
            var create = core.GetType(prefix + "BitmapCreateOptions", true);
            var cache = core.GetType(prefix + "BitmapCacheOption", true);
            var result = decoder.GetMethod("Create", new[] { typeof(Stream), create, cache }).Invoke(null,
                new[] { input, Enum.Parse(create, "PreservePixelFormat"), Enum.Parse(cache, "OnLoad") });
            var frames = (System.Collections.IList)decoder.GetProperty("Frames").GetValue(result, null);
            var frame = frames[0];
            var type = frame.GetType();
            int width = (int)type.GetProperty("PixelWidth").GetValue(frame, null);
            int height = (int)type.GetProperty("PixelHeight").GetValue(frame, null);
            if ((long)width * height > MaxPixels) throw Invalid();
            var encoder = Activator.CreateInstance(core.GetType(prefix + "PngBitmapEncoder", true));
            ((System.Collections.IList)encoder.GetType().GetProperty("Frames").GetValue(encoder, null)).Add(frame);
            using (var buffer = new MemoryStream())
            {
                encoder.GetType().GetMethod("Save").Invoke(encoder, new object[] { buffer });
                buffer.Position = 0;
                using (var image = Image.FromStream(buffer)) return new Bitmap(image);
            }
        }

        // An isolated, offline document contains only a fixed script and base64 image data.
        // No user profile, external URLs, or file names from the selected image are used.
        private static Bitmap DecodeWithWindowsEdge(Stream input)
        {
            string edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Microsoft", "Edge", "Application", "msedge.exe");
            if (!File.Exists(edge)) throw Invalid();
            string temp = Path.Combine(Path.GetTempPath(), "wtsm-webp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string html = Path.Combine(temp, "decode.html");
                byte[] bytes = new BinaryReader(input).ReadBytes((int)input.Length);
                File.WriteAllText(html,
                    "<!doctype html><meta http-equiv='Content-Security-Policy' content=\"default-src 'none'; img-src data:; script-src 'unsafe-inline'\">" +
                    "<body><img src='data:image/webp;base64," + Convert.ToBase64String(bytes) + "'>" +
                    "<script>const i=document.querySelector('img');i.onload=()=>{" +
                    "if(!i.width||i.width*i.height>24000000)return;" +
                    "const c=document.createElement('canvas'),s=Math.min(1,1280/Math.max(i.width,i.height));" +
                    "c.width=Math.max(1,Math.floor(i.width*s));c.height=Math.max(1,Math.floor(i.height*s));" +
                    "c.getContext('2d').drawImage(i,0,0,c.width,c.height);document.body.textContent=c.toDataURL('image/png')}</script>",
                    Encoding.ASCII);
                var info = new ProcessStartInfo(edge)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    Arguments = "--headless --disable-gpu --no-first-run --disable-background-networking " +
                        "--disable-sync --disable-extensions --disable-component-update --user-data-dir=\"" +
                        Path.Combine(temp, "profile") + "\" --dump-dom \"" + new Uri(html).AbsoluteUri + "\""
                };
                using (var process = Process.Start(info))
                {
                    process.BeginErrorReadLine();
                    var output = process.StandardOutput.ReadToEndAsync();
                    if (!process.WaitForExit(12000))
                    {
                        process.Kill();
                        throw Invalid();
                    }
                    if (process.ExitCode != 0 || !output.Wait(2000)) throw Invalid();
                    string text = output.Result;
                    const string prefix = "data:image/png;base64,";
                    int start = text.IndexOf(prefix, StringComparison.Ordinal);
                    if (start < 0) throw Invalid();
                    start += prefix.Length;
                    int end = text.IndexOf('<', start);
                    if (end <= start || end - start > 12 * 1024 * 1024) throw Invalid();
                    using (var png = new MemoryStream(Convert.FromBase64String(text.Substring(start, end - start))))
                    using (var bitmap = Image.FromStream(png, false, true))
                        return new Bitmap(bitmap);
                }
            }
            finally
            {
                try { Directory.Delete(temp, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static string Store(Bitmap image, string cache)
        {
            using (var buffer = new MemoryStream())
            using (var sha = SHA256.Create())
            {
                image.Save(buffer, ImageFormat.Png);
                byte[] bytes = buffer.ToArray();
                string name = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() + ".png";
                string path = Path.Combine(cache, name);
                VoiceFiles.CheckPath(path);
                Directory.CreateDirectory(cache);
                if (!File.Exists(path))
                {
                    string temp = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".tmp");
                    try
                    {
                        File.WriteAllBytes(temp, bytes);
                        File.Move(temp, path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                return "covers/" + name;
            }
        }
    }
}
