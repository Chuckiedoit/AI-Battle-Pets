using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BattlePets
{
    internal sealed partial class ProviderRegistry
    {
        const int MaxPlugins = 32;
        readonly string directory;
        readonly List<string> warnings = new List<string>();
        public string[] Warnings { get { return warnings.ToArray(); } }

        static void CheckPath(string path, bool isDirectory)
        {
            string full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\", StringComparison.Ordinal) || full.IndexOf(':', 2) >= 0 ||
                new DriveInfo(Path.GetPathRoot(full)).DriveType == DriveType.Network)
                throw new ProviderException("请从本机磁盘导入插件。");
            var parent = isDirectory ? new DirectoryInfo(full) : new FileInfo(full).Directory;
            var chain = new Stack<DirectoryInfo>();
            for (; parent != null; parent = parent.Parent) chain.Push(parent);
            foreach (var item in chain)
                if (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new ProviderException("插件路径不能使用链接。");
        }

        void LoadPlugins()
        {
            try
            {
                if (String.IsNullOrEmpty(directory)) return;
                CheckPath(directory, true);
                if (!Directory.Exists(directory)) return;
                foreach (string path in Directory.EnumerateFiles(directory, "*.json").Take(MaxPlugins + 1))
                {
                    if (profiles.Count(p => p.Id.StartsWith("plugin-", StringComparison.Ordinal)) >= MaxPlugins)
                    {
                        warnings.Add("已达到 32 个插件的上限。");
                        break;
                    }
                    try
                    {
                        string canonical;
                        var profile = ReadProfile(path, out canonical);
                        if (Path.GetFileName(path) != profile.Id + ".json") throw new InvalidDataException();
                        profiles.Add(profile);
                    }
                    catch (Exception) { warnings.Add("已跳过无效的服务商插件。"); }
                }
            }
            catch (Exception) { warnings.Add("无法访问服务商插件目录。"); }
        }

        public void Import(string jsonFile)
        {
            try
            {
                string canonical;
                var profile = ReadProfile(jsonFile, out canonical);
                if (profiles.Any(p => p.Id == profile.Id)) throw new ProviderException("服务商插件 ID 已存在。");
                if (profiles.Count(p => p.Id.StartsWith("plugin-", StringComparison.Ordinal)) >= MaxPlugins)
                    throw new ProviderException("最多可安装 32 个服务商插件。");
                CheckPath(directory, true);
                Directory.CreateDirectory(directory);
                var target = Path.Combine(directory, profile.Id + ".json");
                // Write only the validated fields from the in-memory snapshot. Never overwrite an existing file.
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(output, new UTF8Encoding(false)))
                    writer.Write(canonical);
                profiles.Add(profile);
            }
            catch (ProviderException) { throw; }
            catch (Exception) { throw new ProviderException("插件文件不符合规范或无法保存，请检查文件和权限。"); }
        }

        // A narrow JSON subset prevents duplicate keys, executable content, parser directives
        // and hidden escapes. The plugin can only select an existing app-owned adapter.
        static Profile ReadProfile(string path, out string canonical)
        {
            CheckPath(path, false);
            if (!String.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ProviderException("仅支持 JSON 服务商插件。");
            var raw = new UTF8Encoding(false, true).GetString(LocalFile.Limited(path, 4096)).TrimStart('\uFEFF').Trim();
            if (!raw.StartsWith("{", StringComparison.Ordinal) || !raw.EndsWith("}", StringComparison.Ordinal))
                throw new InvalidDataException();

            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string member in raw.Substring(1, raw.Length - 2).Split(','))
            {
                var match = Regex.Match(member, @"\A\s*""(id|protocol|endpoint|model)""\s*:\s*""([A-Za-z0-9.:/_~@+\[\]-]+)""\s*\z");
                if (!match.Success) throw new InvalidDataException();
                fields.Add(match.Groups[1].Value, match.Groups[2].Value);
            }
            if (fields.Count != 4 || !Regex.IsMatch(fields["id"], @"\Aplugin-[a-z0-9][a-z0-9-]{0,31}\z"))
                throw new ProviderException("插件 ID 格式不正确，请使用 plugin- 开头的小写标识符。");
            ProviderAdapter adapter;
            switch (fields["protocol"])
            {
                case "chat": adapter = new ChatAdapter(); break;
                case "responses": adapter = new ResponsesAdapter(); break;
                case "anthropic": adapter = new MessagesAdapter(); break;
                case "gemini": adapter = new GeminiAdapter(); break;
                default: throw new ProviderException("插件协议不受支持。");
            }
            CheckEndpoint(fields["endpoint"], false, false);
            CheckModel(fields["model"], adapter);
            canonical = ProviderJson.Serializer().Serialize(fields);
            return new Profile(fields["id"], fields["endpoint"], fields["model"],
                "第三方插件 · " + fields["protocol"] + " · 请核实服务地址与隐私条款", adapter);
        }
    }
}
