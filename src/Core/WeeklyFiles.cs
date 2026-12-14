using System;
using System.IO;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Win32;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace BattlePets
{
    internal enum WeeklySource { Manual, Codex, Muse, Claude, Antigravity, OpenRouter, Export }

    internal static class WeeklyFiles
    {
        internal static string[] Names()
        {
            return new[] {
                L.T("手动记录订阅页读数", "Manual subscription reading"),
                L.T("Codex · 本机登录账号", "Codex · local account"),
                L.T("Muse · 本地剩余量", "Muse · local remaining %"),
                L.T("Claude Code · 状态栏", "Claude Code · status line"),
                L.T("Antigravity · 模型组", "Antigravity · model group"),
                L.T("OpenRouter · 密钥周上限", "OpenRouter · weekly key cap"),
                L.T("其他服务 · 周用量 JSON", "Other · weekly JSON")
            };
        }

        internal static bool Local(WeeklySource source)
        {
            return source == WeeklySource.Muse || source == WeeklySource.Claude ||
                   source == WeeklySource.Antigravity || source == WeeklySource.Export;
        }

        internal static bool Fresh(DateTime writeTime)
        {
            var age = DateTime.UtcNow - writeTime;
            return age >= TimeSpan.Zero && age < TimeSpan.FromMinutes(5);
        }

        internal static bool Bucket(string id)
        {
            return id != null && Regex.IsMatch(id, @"\A[a-z0-9][a-z0-9_-]{0,47}-weekly\z");
        }

        internal static string DefaultPath(WeeklySource source)
        {
            if (source == WeeklySource.Muse)
            {
                string downloads = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
                    "{374DE290-123F-4565-9164-39C4925E467B}", null) as string;
                if (String.IsNullOrEmpty(downloads)) downloads = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                return Path.Combine(downloads, "PetDesk", "muse_hp.txt");
            }
            if (source == WeeklySource.Claude || source == WeeklySource.Antigravity)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AI-Battle-Pets", source == WeeklySource.Claude ? "weekly-claude.json" : "weekly-agy.json");
            return "";
        }

        internal static void CheckPath(string file, bool muse)
        {
            if (String.IsNullOrEmpty(file) || !Regex.IsMatch(file, @"\A[A-Za-z]:\\") ||
                file.IndexOf(':',2) >= 0 || new DriveInfo(file.Substring(0,1)).DriveType != DriveType.Fixed ||
                !String.Equals(muse ? Path.GetFileName(file) : Path.GetExtension(file),
                    muse ? "muse_hp.txt" : ".json", StringComparison.OrdinalIgnoreCase))
                throw new UserError(L.T("请选择本机的周用量文件。", "Choose a weekly file on a local drive."));
            var stack = new Stack<DirectoryInfo>();
            for (var d = new FileInfo(file).Directory; d != null; d = d.Parent) stack.Push(d);
            foreach (var dir in stack)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
            if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException();
        }

        internal static WeeklyReading Read(PetConfig pet)
        {
            var source = pet.WeeklyKind;
            if (!Local(source)) return null;
            string path = String.IsNullOrEmpty(pet.WeeklyFile) ? DefaultPath(source) : pet.WeeklyFile;
            bool muse = source == WeeklySource.Muse;
            CheckPath(path, muse);
            if (!File.Exists(path)) throw new UserError(L.T("找不到读数文件，请检查导出或文件路径。", "Reading file missing. Check export or file path."));
            var stamp = File.GetLastWriteTimeUtc(path);
            if (!Fresh(stamp)) throw new UserError(L.T("文件已过期，请让来源更新后重试。", "Stale file. Update the source and retry."));
            var text = new UTF8Encoding(false,true).GetString(LocalFile.Limited(path, muse ? 32 : 65536)).TrimStart('\uFEFF').Trim();
            if (File.GetLastWriteTimeUtc(path) != stamp) return null;
            WeeklyReading w;
            if (muse)
            {
                if (!Regex.IsMatch(text, @"\A(?:100|[0-9]{1,2})%?\z")) return null;
                w = new WeeklyReading { Used = 100 - Int32.Parse(text.TrimEnd('%'), CultureInfo.InvariantCulture), NoReset = true };
            }
            else
            {
                var json = ProviderJson.Serializer().DeserializeObject(text) as Json;
                w = Parse(source, json, pet.WeeklyBucket);
            }
            if (w == null) return null;
            w.FileTime = stamp;
            return w.Valid ? w : null;
        }

        internal static WeeklyReading Parse(WeeklySource source, Json root, string bucket)
        {
            decimal percent;
            long reset;
            if (source == WeeklySource.Antigravity)
            {
                if (!Bucket(bucket)) return null;
                var window = root.Child("quota").Child(bucket);
                DateTimeOffset when;
                string time = window.Str("reset_time");
                if ((window.Field("disabled") != null && !Object.Equals(window.Field("disabled"), false))
                    || !ProviderRegistry.Amount(window.Field("remaining_fraction"), out percent) || percent > 1
                    || time == null || !Regex.IsMatch(time, @"T.*(Z|[+-]\d\d:\d\d)\z") ||
                    !DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) return null;
                percent = (1 - percent) * 100;
                reset = when.ToUnixTimeSeconds();
            }
            else
            {
                bool claude = source == WeeklySource.Claude;
                if (!claude && (source != WeeklySource.Export || root.CountOf("windowDurationMins") != 10080)) return null;
                var window = claude ? root.Child("rate_limits").Child("seven_day") : root;
                var end = window.Field(claude ? "resets_at" : "resetsAt");
                if (!(end is int || end is long) || !ProviderRegistry.Amount(
                    window.Field(claude ? "used_percentage" : "usedPercent"), out percent) || percent > 100) return null;
                reset = Convert.ToInt64(end);
            }
            var reading = new WeeklyReading { Used = (int)Decimal.Floor(percent), Reset = reset };
            return reading.Valid ? reading : null;
        }

        // A status line can include conversation paths and unrelated account data.
        // Forward only the numeric weekly fields; never save the input JSON.
        internal static int Capture(bool claude, string destination = null)
        {
            try
            {
                var input = new char[262145];
                int size = Console.In.ReadBlock(input, 0, input.Length);
                if (size == input.Length) return 1;
                var json = ProviderJson.Serializer().DeserializeObject(new string(input, 0, size)) as Json;
                var source = claude ? WeeklySource.Claude : WeeklySource.Antigravity;
                string path = destination ?? DefaultPath(source);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                CheckPath(path, false);
                if (claude)
                {
                    var w = Parse(source, json, null);
                    object seven = w == null ? null : (object)new { used_percentage = w.Used, resets_at = w.Reset };
                    LocalFile.Save(path, new { rate_limits = new { seven_day = seven } });
                    if (w != null) Console.Write("Week " + (100-w.Used) + "%");
                }
                else
                {
                    var selected = new Json();
                    foreach (var item in json.Child("quota") ?? new Json())
                    {
                        var w = Parse(source, json, item.Key);
                        if (w == null || selected.Count >= 32) continue;
                        selected[item.Key] = new { remaining_fraction = (100-w.Used)/100m,
                            reset_time = DateTimeOffset.FromUnixTimeSeconds(w.Reset).UtcDateTime.ToString("o") };
                        Console.Write(item.Key + " " + (100-w.Used) + "% ");
                    }
                    LocalFile.Save(path, new { quota = selected });
                }
                return 0;
            }
            catch { return 1; }
        }
    }
}
