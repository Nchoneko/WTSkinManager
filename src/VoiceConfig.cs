using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;

namespace WtSkin
{
    // Only direct properties of the root sound block count. Keep the original text
    // so a minimal edit preserves comments, unrelated settings, BOM and line endings.
    internal sealed class VoiceConfig
    {
        private static readonly string[] Keys = { "enable_mod", "fmod_sound_enable" };
        private static readonly Regex Tokens = new Regex(
            @"\s+|//[^\r\n]*|/\*[\s\S]*?\*/|""(?:\\.|~.|[^""\\~])*""|[\w.-]+|[^\s]",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        private readonly Match[] fields = new Match[Keys.Length];
        private readonly string source;
        private readonly bool bom;
        private int end = -1;
        private int start;
        private bool existed;

        public VoiceConfig(string text)
        {
            bom = text.StartsWith("\uFEFF", StringComparison.Ordinal);
            source = bom ? text.Substring(1) : text;
            var tokens = new List<Match>();
            foreach (Match token in Tokens.Matches(source))
            {
                string value = token.Value;
                if (char.IsWhiteSpace(value[0]) || value.StartsWith("//") || value.StartsWith("/*")) continue;
                if (value == "\"" || (value == "/" && token.Index + 1 < source.Length && source[token.Index + 1] == '*'))
                    throw Invalid();
                tokens.Add(token);
            }

            int depth = 0;
            bool sound = false;
            for (int i = 0; i < tokens.Count; i++)
            {
                string value = tokens[i].Value;
                if (value == "{")
                {
                    if (depth == 0)
                    {
                        sound = i > 0 && string.Equals(tokens[i - 1].Value, "sound", StringComparison.OrdinalIgnoreCase);
                        if (sound) start = tokens[i].Index + 1;
                    }
                    if (sound && depth == 0 && end >= 0) throw Invalid();
                    depth++;
                }
                else if (value == "}")
                {
                    if (--depth < 0) throw Invalid();
                    if (sound && depth == 0)
                    {
                        end = tokens[i].Index;
                        sound = false;
                    }
                }
                else if (sound && depth == 1)
                {
                    int key = Array.FindIndex(Keys, k => string.Equals(k, value, StringComparison.OrdinalIgnoreCase));
                    if (key < 0) continue;
                    if (fields[key] != null || i + 4 >= tokens.Count || tokens[i + 1].Value != ":" ||
                        !string.Equals(tokens[i + 2].Value, "b", StringComparison.OrdinalIgnoreCase) || tokens[i + 3].Value != "=" ||
                        !Regex.IsMatch(tokens[i + 4].Value, @"^(yes|no)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) throw Invalid();
                    fields[key] = tokens[i + 4];
                    i += 4;
                }
            }
            if (depth != 0) throw Invalid();
        }

        private static Exception Invalid()
        {
            return new InvalidDataException(Lang.T("config.blk 结构不完整或语音设置重复，无法安全修改。",
                "Incomplete config.blk or duplicate voice settings. Cannot safely edit."));
        }

        public static VoiceConfig Read(string game)
        {
            string path = VoiceFiles.ConfigPath(game);
            var file = new FileInfo(path);
            if (!file.Exists) return new VoiceConfig("");
            if (file.Length > 4 * 1024 * 1024) throw Invalid();
            return new VoiceConfig(new UTF8Encoding(false, true).GetString(File.ReadAllBytes(path))) { existed = true };
        }

        public bool HasSound { get { return end >= 0; } }
        public bool Enabled { get { return Missing.Length == 0; } }
        private bool IsEnabled(int i)
        {
            return fields[i] != null && string.Equals(fields[i].Value, "yes", StringComparison.OrdinalIgnoreCase);
        }

        public string[] Missing
        {
            get
            {
                var missing = new List<string>();
                for (int i = 0; i < fields.Length; i++)
                    if (!IsEnabled(i)) missing.Add(Keys[i] + ":b=yes");
                return missing.ToArray();
            }
        }

        private string Indent()
        {
            if (!HasSound) return "  ";
            Match line = Regex.Match(source.Substring(start, end - start), @"\n([ \t]+)\S");
            if (line.Success) return line.Groups[1].Value;
            Match other = Regex.Match(source, @"\n([ \t]+)\S");
            return other.Success ? other.Groups[1].Value : "  ";
        }

        public string EnabledText()
        {
            string nl = source.Contains("\r\n") ? "\r\n" : "\n";
            var result = new StringBuilder(source);
            var missing = new StringBuilder();
            var edits = new List<Match>();
            string indent = Indent();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i] == null) missing.Append(indent).Append(Keys[i]).Append(":b=yes").Append(nl);
                else if (!IsEnabled(i)) edits.Add(fields[i]);
            }
            if (!HasSound)
            {
                if (source.Length > 0 && !source.EndsWith("\n")) result.Append(nl);
                result.Append("sound{").Append(nl).Append(missing).Append('}').Append(nl);
            }
            else if (missing.Length > 0)
            {
                int line = source.LastIndexOf('\n', end) + 1;
                if (source.Substring(line, end - line).Trim().Length == 0) result.Insert(line, missing.ToString());
                else result.Insert(end, nl + missing);
            }
            foreach (Match field in edits.OrderByDescending(m => m.Index))
                result.Remove(field.Index, field.Length).Insert(field.Index, "yes");
            if (bom) result.Insert(0, '\uFEFF');
            return result.ToString();
        }

        public string Enable(string game)
        {
            if (Enabled) return null;
            string path = VoiceFiles.ConfigPath(game);
            string updated = EnabledText();
            var utf8 = new UTF8Encoding(false, true);
            var original = utf8.GetBytes((bom ? "\uFEFF" : "") + source);
            string backup = null;
            Action<Stream> verify = stream =>
            {
                using (var reader = new StreamReader(stream, utf8, false, 4096, true))
                {
                    string text = reader.ReadToEnd();
                    if (text != updated || !new VoiceConfig(text).Enabled) throw Invalid();
                }
            };
            using (var input = new MemoryStream(utf8.GetBytes(updated)))
            {
                if (existed)
                {
                    backup = Path.Combine(VoiceFiles.BackupFolder(game), "config_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".blk");
                    VoiceFiles.Replace(path, backup, input, original, verify);
                }
                else VoiceFiles.Create(path, input, verify);
            }
            return backup;
        }
    }
}
