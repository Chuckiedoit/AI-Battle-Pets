using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace BattlePets
{
    internal static class L
    {
        internal static bool English;
        internal static string T(string zh, string en) { return English ? en : zh; }
    }
    internal enum HpMode { Simulation, Quota, Tokens, Requests, Budget, Manual, Weekly }

    internal sealed class PetConfig
    {
        internal const string Tidebell = "汐铃 Tidebell", Kilnkin = "陶栗 Kilnkin";
        internal void UpgradeDefaultName()
        {
            if (ArtId == "tidebell" && (Name == "汐铃" || Name == "Tidebell")) Name = Tidebell;
            if (ArtId == "kilnkin" && (Name == "陶栗" || Name == "Kilnkin")) Name = Kilnkin;
        }
        public string Name { get; set; }
        public string ArtId { get; set; }
        public string Provider { get; set; }
        public string Endpoint { get; set; }
        public string Model { get; set; }
        public string Prompt { get; set; }
        public string CredentialId { get; set; }
        public HpMode Mode { get; set; }
        public int Manual { get; set; }
        public bool CodexWeekly { get; set; }
        public WeeklySource? Source { get; set; }
        public string WeeklyFile { get; set; }
        public string WeeklyBucket { get; set; }
        internal WeeklySource WeeklyKind
        {
            get { return Source ?? (CodexWeekly ? WeeklySource.Codex : WeeklySource.Manual); }
        }
        public int? WeekUsed { get; set; }
        public long ResetUnix { get; set; }
        public int TokenLimit { get; set; }
        public int RequestLimit { get; set; }
        public decimal Budget { get; set; }
        public decimal InputRate { get; set; }
        public decimal OutputRate { get; set; }
        public decimal QuotaScale { get; set; }
        public string Currency { get; set; }
        public PetConfig Copy() { return (PetConfig)MemberwiseClone(); }

        public bool SameService(PetConfig other)
        {
            return Provider == other.Provider && Endpoint == other.Endpoint;
        }

        internal void Validate(ProviderRegistry providers)
        {
            if (String.IsNullOrWhiteSpace(Name) || Name.Length > 20 || Name.Any(Char.IsControl)
                || !PetLibrary.IsId(ArtId) || !Enum.IsDefined(typeof(HpMode), Mode))
                throw new UserError(L.T("请检查角色名、素材和血量模式。", "Check name, pack and health mode."));
            Guid guid;
            if (CredentialId != null && !Guid.TryParseExact(CredentialId, "N", out guid))
                throw new UserError(L.T("凭证引用无效。", "Invalid credential reference."));
            if (Manual < 0 || Manual > 100 || TokenLimit < 1 || RequestLimit < 1
                || Budget < 0.0001m || Budget > 100000000 || QuotaScale < 0.0001m || QuotaScale > 100000000
                || InputRate < 0 || InputRate > 1000000 || OutputRate < 0 || OutputRate > 1000000
                || (Mode == HpMode.Budget && InputRate + OutputRate == 0)
                || (Currency != "USD" && Currency != "CNY"))
                throw new UserError(L.T("请检查血量参数与单价。预算模式至少需要一项有效单价。", "Check limits and rates. A budget needs at least one positive price."));
            if (WeekUsed < 0 || WeekUsed > 100 || ResetUnix < 0 || ResetUnix > 4102444800L)
                throw new UserError(L.T("周用量或时间无效。", "Invalid weekly usage or reset time."));
            if (!Enum.IsDefined(typeof(WeeklySource), WeeklyKind))
                throw new UserError(L.T("未知周用量来源。", "Unknown weekly source."));
            if (WeeklyKind == WeeklySource.Antigravity && !WeeklyFiles.Bucket(WeeklyBucket))
                throw new UserError(L.T("请选择以 -weekly 结尾的模型组。", "Choose a bucket ending in -weekly."));
            providers.Validate(this);
        }
    }

    internal sealed class AppConfig
    {
        public int Version { get; set; }
        public bool? English { get; set; }
        public PetConfig[] Pets { get; set; }
        public double Speed { get; set; }
        public bool AutoBattle { get; set; }
        public bool Sound { get; set; }

        public static AppConfig Defaults(ProviderRegistry providers)
        {
            var pets = new PetConfig[2];
            for (int i = 0; i < 2; ++i)
            {
                string id = i == 0 ? "openai" : "deepseek";
                pets[i] = new PetConfig {
                    Name = i == 0 ? PetConfig.Tidebell : PetConfig.Kilnkin, ArtId = i == 0 ? "tidebell" : "kilnkin",
                    Provider = id, Endpoint = providers.DefaultEndpoint(id), Model = providers.DefaultModel(id),
                    Prompt = L.T("请用简短、友好的语言回答问题。", "Give brief, friendly answers."), Mode = HpMode.Simulation, Manual = 100,
                    TokenLimit = 100000, RequestLimit = 100, Budget = 10, InputRate = 0, OutputRate = 0,
                    QuotaScale = 10, Currency = "USD"
                };
            }
            return new AppConfig { Version = 1, Speed = 1, AutoBattle = true, Sound = false, Pets = pets };
        }

        public void Validate(ProviderRegistry providers)
        {
            if (Version != 1 || Pets == null || Pets.Length != 2 || Pets.Any(x => x == null)
                || Double.IsNaN(Speed) || Speed < .5 || Speed > 3)
                throw new UserError(L.T("配置版本、角色数量或速度参数无效。", "Invalid version, profile count or speed."));
            foreach (var pet in Pets) pet.Validate(providers);
        }
    }

    internal sealed class UserError : Exception
    {
        public UserError(string message) : base(message) { }
        public static string Safe(Exception ex)
        {
            if (ex is UserError || ex is ProviderException) return ex.Message;
            if (ex is OperationCanceledException) return L.T("操作已取消或超时。", "Canceled or timed out.");
            return L.T("操作失败，请检查文件权限、配置和网络。", "Check file permissions, configuration and connection.");
        }
    }

    internal static class LocalFile
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string from, string to, uint flags);

        public static byte[] Limited(string path, int limit)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new UserError(L.T("不接受链接文件。", "Linked files are blocked."));
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length < 1 || file.Length > limit) throw new UserError(L.T("文件大小不符合限制。", "Invalid file size."));
                using (var input = new BinaryReader(file)) return input.ReadBytes((int)file.Length);
            }
        }

        public static T Read<T>(string path)
        {
            var data = new UTF8Encoding(false, true).GetString(Limited(path, 65536)).TrimStart('\uFEFF');
            return new JavaScriptSerializer { RecursionLimit = 12, MaxJsonLength = 65536 }.Deserialize<T>(data);
        }

        public static void Save(string path, object value)
        {
            string tmp = Path.Combine(Path.GetDirectoryName(path), "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(value), new UTF8Encoding(false));
                // Same-directory rename avoids requiring WRITE_DAC to merge ACLs.
                const uint ReplaceExisting = 1, WriteThrough = 8;
                if (!MoveFileEx(tmp, path, ReplaceExisting | WriteThrough))
                    throw new IOException("Local settings could not be saved.", Marshal.GetHRForLastWin32Error());
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
