using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class DesktopHost : IDisposable
    {
        readonly string root, configFile;
        readonly Credentials keys;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        Health[] meters;
        public readonly ProviderRegistry Providers;
        public readonly PetLibrary Library;
        public readonly bool TestMode;
        public AppConfig Config { get; private set; }
        public PetArt[] Art { get; private set; }
        public string Warning { get; private set; }

        public DesktopHost(string local, string assets, IVault vault, bool test = false, ProviderRegistry mocks = null)
        {
            TestMode = test;
            root = local;
            Directory.CreateDirectory(local);
            configFile = Path.Combine(local, "settings.json");
            keys = new Credentials(vault);
            Providers = mocks ?? new ProviderRegistry(Path.Combine(local, "plugins"));
            Library = new PetLibrary(assets, Path.Combine(local, "packs"));
            Warning = String.Join("\n", Providers.Warnings.Distinct());
            try
            {
                Config = File.Exists(configFile) ? LocalFile.Read<AppConfig>(configFile) : AppConfig.Defaults(Providers);
                Config.Validate(Providers);
                foreach (var pet in Config.Pets) pet.UpgradeDefaultName();
                Art = LoadArt(Config);
            }
            catch (Exception)
            {
                Config = AppConfig.Defaults(Providers);
                Art = LoadArt(Config);
                Warning += L.T("\n配置、插件或角色包无法加载，临时使用默认值。保存新设置会替换旧配置。", "\nCould not load profiles or media. Using defaults. Saving will replace the old settings.");
            }
            ReloadMeters();
            RefreshLocal();
        }

        PetArt[] LoadArt(AppConfig config)
        {
            var first = Library.Load(config.Pets[0].ArtId);
            try { return new[] { first, Library.Load(config.Pets[1].ArtId) }; }
            catch { first.Dispose(); throw; }
        }

        string UsageFile(int side)
        {
            var p = Config.Pets[side];
            return Path.Combine(root, "usage-" + side + "-" + Credentials.Hash(
                Credentials.Target(side, p) + "\n" + p.Model) + ".json");
        }

        void ReloadMeters()
        {
            meters = new Health[2];
            for (int i = 0; i < 2; ++i)
            {
                var p = Config.Pets[i];
                Usage usage;
                try
                {
                    var file = UsageFile(i);
                    usage = File.Exists(file) ? LocalFile.Read<Usage>(file) : new Usage();
                    if (usage.Input < 0 || usage.Output < 0 || usage.Requests < 0) throw new InvalidDataException();
                }
                catch
                {
                    usage = new Usage { Missing = true, Unreadable = true };
                    Warning += L.T("\n本地计数无法读取，需手动重置。", "\nCannot read local counters. Reset them in Settings.");
                }
                meters[i] = new Health(p, usage);
                if (!Providers.HasQuota(p)) meters[i].Status = L.T("此服务或地址没有支持的官方额度接口。", "No supported balance API for this endpoint.");
            }
        }

        public bool Save(AppConfig next, string[] secrets, bool[] clear, bool[] reset)
        {
            next.Validate(Providers);
            PetArt[] fresh = LoadArt(next);
            bool clean;
            try
            {
                clean = keys.Commit(Config, next, secrets, clear, () => LocalFile.Save(configFile, next));
            }
            catch
            {
                foreach (var item in fresh) item.Dispose();
                throw;
            }
            foreach (var item in Art) item.Dispose();
            var previous = meters;
            Art = fresh;
            Config = next;
            ReloadMeters();
            for (int i = 0; i < 2; i++)
            {
                if (meters[i].UsesCodex && previous[i].UsesCodex)
                {
                    meters[i].Weekly = previous[i].Weekly;
                    meters[i].Fetched = previous[i].Fetched;
                    meters[i].WeeklyError = previous[i].WeeklyError;
                }
                if (reset[i]) { meters[i].Counters = new Usage(); Persist(i); }
                else if (previous[i].Pet.ArtId == next.Pets[i].ArtId) meters[i].Simulation = previous[i].Simulation;
            }
            RefreshLocal();
            RefreshWeekly();
            return clean;
        }

        void Persist(int side)
        {
            try { LocalFile.Save(UsageFile(side), meters[side].Counters); meters[side].WriteFailed = false; }
            catch { if (TestMode) throw; meters[side].WriteFailed = true; }
        }

        public string HpText(int side) { return meters[side].Label; }
        public string Activity(int side, bool compact) { return meters[side].Activity(compact); }
        public string MeterTitle(int side)
        {
            var p = Config.Pets[side];
            return p.Name + "  ·  " + p.Model + "  ·  " + HpText(side);
        }
        public int? DisplayPercent(int side) { return meters[side].DisplayPercent; }
        public int? HpPercent(int side) { return meters[side].Percent; }
        public string HpDetail(int side) { return meters[side].Detail; }
        public void Hit(int target, int damage)
        {
            var meter = meters[target];
            if (meter.Pet.Mode == HpMode.Simulation)
                meter.Simulation = Math.Max(0, meter.Simulation - Math.Max(0, damage));
        }
        public void NewRound()
        {
            if (meters.Any(m => m.Pet.Mode == HpMode.Simulation && m.Simulation == 0))
                foreach (var m in meters) m.Simulation = 100;
        }

        public string KeyFor(int side, PetConfig p, string input, bool clear)
        {
            if (clear || p.Provider == "ollama") return "";
            Credentials.Check(input);
            if (!String.IsNullOrEmpty(input)) return input;
            var saved = Config.Pets[side];
            return p.SameService(saved) ? keys.Get(side, saved) : "";
        }

        public async Task<string> AskAsync(int side, string text, CancellationToken token)
        {
            var meter = meters[side];
            var p = meter.Pet;
            try
            {
                token.ThrowIfCancellationRequested();
                var key = KeyFor(side, p, "", false);
                if (Providers.NeedsKey(p) && key.Length == 0) return L.T("请在设置中为此角色填写 API Key。", "Enter an API key for this pet in Settings.");
                if (String.IsNullOrWhiteSpace(text) || text.Length > 4096) return L.T("请输入 1 至 4096 个字符。", "Enter 1–4,096 characters.");
                meter.Counters.Requests++;
                Persist(side);
                var reply = await Providers.AskAsync(p, key, text, token);
                if (meter != meters[side]) return L.T("设置已变更，请重新提问。", "Settings changed. Ask again.");
                meter.Counters.Add(reply);
                Persist(side);
                if (p.Mode == HpMode.Quota) StartRefresh(side);
                return reply.Text;
            }
            catch (Exception ex) { if (TestMode) throw; return UserError.Safe(ex); }
        }

        public void RefreshQuota()
        {
            StartRefresh(0);
            StartRefresh(1);
            RefreshLocal();
            RefreshCap(0);
            RefreshCap(1);
            RefreshWeekly();
        }

        internal void RefreshLocal()
        {
            foreach (var m in meters)
            {
                if (m.Pet.Mode != HpMode.Weekly || !WeeklyFiles.Local(m.Pet.WeeklyKind)) continue;
                try
                {
                    m.Weekly = WeeklyFiles.Read(m.Pet);
                    m.WeeklyError = m.Weekly == null ? L.T("文件中没有可信的周读数。", "No valid weekly reading in this file.") : null;
                    m.Fetched = DateTime.UtcNow;
                }
                catch (Exception ex) { m.Weekly = null; m.WeeklyError = UserError.Safe(ex); }
            }
        }

        async void RefreshCap(int side)
        {
            var m = meters[side];
            if (m.Pet.Mode != HpMode.Weekly || m.Pet.WeeklyKind != WeeklySource.OpenRouter || m.Querying) return;
            m.Weekly = null;
            m.Querying = true;
            try
            {
                m.Weekly = await Providers.WeeklyCap(m.Pet, keys.Get(side, m.Pet), lifetime.Token);
                m.Fetched = DateTime.UtcNow;
                m.WeeklyError = m.Weekly == null ? L.T("当前密钥没有有效的周上限。", "No valid weekly cap on this key.") : null;
            }
            catch (Exception ex) { m.WeeklyError = UserError.Safe(ex); }
            finally { m.Querying = false; }
        }

        bool codexBusy;

        internal async void RefreshWeekly()
        {
            if (!TestMode) await ReadCodexAsync(CodexUsage.Fetch);
        }

        internal async Task ReadCodexAsync(Func<CancellationToken, Task<WeeklyReading>> fetch)
        {
            if (codexBusy || !meters.Any(m => m.UsesCodex)) return;
            codexBusy = true;
            foreach (var m in meters.Where(m => m.UsesCodex)) m.Querying = true;
            WeeklyReading reading = null;
            try { reading = await fetch(lifetime.Token); }
            catch (Exception) { /* No raw client errors or account data in the UI. */ }
            finally { codexBusy = false; }
            if (lifetime.IsCancellationRequested) return;
            // Settings can replace both meters during a query. Only update current Codex slots.
            foreach (var m in meters.Where(m => m.UsesCodex))
                m.FinishCodex(reading, DateTime.UtcNow);
        }
        async void StartRefresh(int side) { await RefreshAsync(side); }
        internal async Task RefreshAsync(int side)
        {
            var m = meters[side];
            if (m.Querying || m.Pet.Mode != HpMode.Quota || !Providers.HasQuota(m.Pet)) return;
            m.Querying = true;
            m.Live = null;
            m.Status = L.T("正在查询官方接口…", "Checking official API…");
            try
            {
                m.Live = await Providers.QuotaAsync(m.Pet, keys.Get(side, m.Pet), lifetime.Token);
                m.Fetched = DateTime.UtcNow;
            }
            catch (Exception ex) { m.Status = UserError.Safe(ex); }
            finally { m.Querying = false; }
        }

        public void Settings(Form owner)
        {
            using (var window = new SettingsForm(this)) window.ShowDialog(owner);
        }
        public void Dispose()
        {
            lifetime.Cancel();
            lifetime.Dispose();
            foreach (var item in Art) item.Dispose();
        }
    }
}
