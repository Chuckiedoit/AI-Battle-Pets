using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class MemoryVault : IVault
    {
        internal readonly Dictionary<string, string> Data = new Dictionary<string, string>();
        public string Read(string id) { return Data.ContainsKey(id) ? Data[id] : ""; }
        public void Write(string id, string value) { Data.Add(id, value); }
        public void Remove(string id) { Data.Remove(id); }
    }

    internal sealed class TestTransport : HttpMessageHandler
    {
        public int Calls;
        public string Body;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken cancellation)
        {
            Calls++;
            Body = req.Content == null ? "" : req.Content.ReadAsStringAsync().Result;
            const string balance = @"{""is_available"":true,""balance_infos"":[{""currency"":""USD"",""total_balance"":""6.25""}]}";
            const string chat = @"{""choices"":[{""message"":{""content"":""sample reply""}}],""usage"":{""prompt_tokens"":200,""completion_tokens"":100}}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(req.Method == HttpMethod.Get ? balance : chat) });
        }
    }

    internal static class TestRunner
    {
        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception("Assertion failed: " + label);
        }

        static void Hp(PetConfig original)
        {
            var p = original.Copy();
            var m = new Health(p, new Usage());
            Check(m.Percent == 100, "simulated start");
            p.Mode = HpMode.Manual;
            p.Manual = 17;
            Check(m.Percent == 17, "manual");
            p.Mode = HpMode.Quota;
            Check(m.Percent == null && m.Label.Contains("不可用"), "missing quota");
            m.Live = new Balance { Currency = "CNY", Remaining = 6m };
            m.Fetched = DateTime.UtcNow;
            Check(m.Percent == null, "no cross-currency conversion");
            p.Currency = "CNY";
            Check(m.Percent == 60, "balance scale");
            m.Live.Remaining = 0;
            Check(m.Percent == 0, "verified zero");
            m.Fetched = DateTime.UtcNow.AddMinutes(-6);
            Check(m.Percent == null, "expired snapshot");
            p.Mode = HpMode.Requests;
            m.Counters.Requests = 27;
            Check(m.Percent == 73, "request cap");
            m.Counters.Requests = 115;
            Check(m.Percent == 0, "over cap");
            m.Counters.Unreadable = true;
            Check(m.Percent == null, "damaged usage file");
            m.Counters = new Usage();
            p.Mode = HpMode.Tokens;
            m.Counters.Add(new Reply { InputTokens = 20000, OutputTokens = 30000 });
            Check(m.Percent == 50, "combined token meter");
            m.Counters.Requests = 12;
            Check(m.Activity(true) == "Token 50000   ·   API 12", "both counter totals");
            p.Mode = HpMode.Budget;
            p.InputRate = 20; p.OutputRate = 70;
            Check(m.Cost == 2.5m && m.Percent == 75, "custom local budget");
            m.Counters.Add(new Reply { OutputTokens = 1 });
            Check(!m.Percent.HasValue, "unknown price when usage missing");
            p.Mode = HpMode.Tokens;
            Check(!m.Percent.HasValue, "missing tokens");
            Check(m.Activity(true) == "Token N/A   ·   API 12", "missing token data keeps API attempts");
            p.Mode = HpMode.Weekly;
            Check(m.Activity(true) == "" && m.Activity(false) == "", "no weekly footer");
            Console.WriteLine("PASS  Six base health modes, unknown and zero states, expiry and currencies");
        }

        static void CredentialsAndChat(string data, string assets)
        {
            var transport = new TestTransport();
            var store = new MemoryVault();
            var keyA = Guid.NewGuid().ToString("N");
            var keyB = Guid.NewGuid().ToString("N");
            var none = new bool[2];
            using (var client = ProviderRegistry.CreateClient(transport))
            {
                var providers = new ProviderRegistry(Path.Combine(data, "plugins"), client);
                using (var h = new DesktopHost(data, assets, store, true, providers))
                {
                    Check(transport.Calls == 0, "offline defaults");
                    var next = AppConfig.Defaults(providers);
                    next.Pets[0].Mode = HpMode.Manual;
                    next.Pets[1].Mode = HpMode.Tokens;
                    next.Pets[1].TokenLimit = 1000;
                    h.Save(next, new[] { keyA, keyB }, none, none);
                    Check(store.Data.Count == 2 && h.KeyFor(0,next.Pets[0],"",false) == keyA, "dual secrets");
                    var swapped = next.Pets[1].Copy();
                    swapped.Endpoint = "https://example.invalid/api";
                    Check(h.KeyFor(1,swapped,"",false) == "", "no credential reuse for custom URL");
                    Check(store.Read(Credentials.Target(1, next.Pets[0])) == "", "no credential reuse across pets");
                    var keys = new Credentials(store);
                    bool failed = false;
                    try
                    {
                        keys.Commit(next, AppConfig.Defaults(providers), new[] { Guid.NewGuid().ToString("N"), "" },
                            none, delegate { throw new IOException(); });
                    }
                    catch (IOException) { failed = true; }
                    Check(failed && store.Data.Count == 2 && store.Data.ContainsValue(keyA), "rollback on config failure");
                    string question = "sample question";
                    var got = h.AskAsync(1, question, CancellationToken.None).GetAwaiter().GetResult();
                    Check(got == "sample reply" && h.HpPercent(1) == 70 && transport.Calls == 1, "ask and token count");
                    Check(!transport.Body.Contains(keyB) && !transport.Body.Contains(keyA), "no secrets in payload");
                    h.Hit(0, 70); h.Hit(1, 70);
                    Check(h.HpPercent(0) == 100 && h.HpPercent(1) == 70, "animation cannot consume quotas");
                    foreach (string path in Directory.GetFiles(data,"*.json"))
                    {
                        string plain = File.ReadAllText(path);
                        Check(!plain.Contains(keyA) && !plain.Contains(keyB) && !plain.Contains(question) &&
                            !plain.Contains(got), "no secrets or conversation on disk");
                    }
                }
                using (var h = new DesktopHost(data, assets, store, true, providers))
                {
                    Check(h.HpPercent(1) == 70 && h.KeyFor(1,h.Config.Pets[1],"",false) == keyB, "restart");
                    var next = AppConfig.Defaults(providers);
                    next.Pets[1].Mode = HpMode.Quota;
                    next.Pets[0].Endpoint = "https://example.invalid/api";
                    h.Save(next, new string[2], none, none);
                    Check(!store.Data.ContainsValue(keyA) && h.HpPercent(1) == null, "retire old target");
                    Check(transport.Calls == 1, "save offline");
                    h.RefreshAsync(1).GetAwaiter().GetResult();
                    Check(h.HpPercent(1) == 63 && transport.Calls == 2, "official balance lookup");
                    Check(!File.ReadAllText(Path.Combine(data, "settings.json")).Contains("6.25"), "no balance persistence");
                    h.Save(AppConfig.Defaults(providers), new string[2], new[] { true, true }, none);
                    Check(store.Data.Count == 0, "credential deletion");
                }
                var example = LocalFile.Read<AppConfig>(Path.GetFullPath(@"examples\config.example.json"));
                example.Validate(providers);
                Check(example.Pets.All(p => p.CredentialId == null), "safe example");
            }
            Console.WriteLine("PASS  Per-pet keys, replacement, rollback, chat, local counters, quota and restart");
        }

        static void TestVault()
        {
            var vault = new WindowsVault();
            string id = "AI-Battle-Pets/Test/" + Guid.NewGuid().ToString("N");
            string secret = Guid.NewGuid().ToString("N");
            vault.Write(id, secret);
            try { Check(vault.Read(id) == secret, "Credential Manager round-trip"); }
            finally { vault.Remove(id); }
            Check(vault.Read(id) == "", "Credential Manager cleanup");
            Console.WriteLine("PASS  Windows Credential Manager transient round-trip and removal");
        }

        static void Proof(Form form, string name)
        {
            string dir = Environment.GetEnvironmentVariable("ABP_PROOFS");
            if (String.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            using (var shot = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(shot, new Rectangle(Point.Empty, form.Size));
                shot.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        static T Find<T>(Control parent, string name) where T : Control
        {
            return parent.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>())
                .OfType<T>().Single(c => c.AccessibleName == name);
        }

        static void Settings(DesktopHost h)
        {
            using (var f = new SettingsForm(h) { Opacity = 0, TopMost = false })
            {
                f.Show();
                Application.DoEvents();
                Proof(f, "settings");
                var left = f.Editors[0];
                Check(left.Draft().Provider == "openai" && left.Draft().ArtId == "tidebell", "left defaults");
                Find<TextBox>(left, "角色名称").Text = "测试甲";
                var secret = Find<TextBox>(left, "API Key");
                secret.Text = Guid.NewGuid().ToString("N");
                Find<ComboBox>(left, "服务商").SelectedItem = "anthropic";
                Check(secret.Text.Length == 0 && secret.UseSystemPasswordChar, "editor key isolation");
                Find<TextBox>(left,"模型 ID").Text = "test-model";
                f.Switch(1);
                var right = f.Editors[1];
                Check(right.Draft().Provider == "deepseek", "independent right defaults");
                foreach (HpMode mode in Enum.GetValues(typeof(HpMode)))
                {
                    right.Mode.SelectedIndex = (int)mode;
                    Check(right.Draft().Mode == mode, "mode selector");
                    if (mode == HpMode.Budget) Proof(f, "budget");
                }
                right.Mode.SelectedIndex = (int)HpMode.Manual;
                Find<NumericUpDown>(right, "手动血量").Value = 23;
                f.Switch(0);
                f.ApplySettings();
                Check(h.Config.Pets[0].Name == "测试甲" && h.Config.Pets[0].Model == "test-model" &&
                    h.Config.Pets[1].Model == h.Providers.DefaultModel("deepseek") && h.HpPercent(1) == 23, "save both");
            }
            Console.WriteLine("PASS  Settings panel, all mode selections, profile editing and save");
        }

        static void CheckPack(PetLibrary library, string scratch, string assets)
        {
            string input = Path.Combine(scratch, "source");
            Directory.CreateDirectory(input);
            string manifest = Path.Combine(input, "pet.json");
            var pack = new Pack { id="local_test", name="Tester", author="Test", license="Test", fps=10, idle = new[]{"../frame.png"} };
            LocalFile.Save(manifest, pack);
            bool rejected = false;
            try { library.Import(manifest); } catch (UserError) { rejected = true; }
            Check(rejected, "traversal rejected");
            File.WriteAllText(Path.Combine(input, "extra.cmd"), "This inert test file must never be copied.");
            File.Copy(Path.Combine(assets,"tidebell","idle1.png"), Path.Combine(input,"frame.png"));
            pack.idle[0] = "frame.png";
            LocalFile.Save(manifest, pack);
            Check(library.Import(manifest) == "local_test", "import manifest");
            Check(!File.Exists(Path.Combine(scratch, "packs", "local_test", "extra.cmd")), "extra files ignored");
            PackBuilderTests.Run(library,assets);
            Console.WriteLine("PASS  Import boundaries, PNG and WAV validation, pack creation and playback frames");
        }

        static void Weekly(string data, string assets)
        {
            var time = DateTimeOffset.UtcNow.AddDays(2).ToUnixTimeSeconds();
            var json = @"{""rateLimitsByLimitId"":{""codex"":{""limitId"":""codex"",""primary"":{""windowDurationMins"":300,""usedPercent"":90},""secondary"":{""windowDurationMins"":10080,""usedPercent"":31,""resetsAt"":" + time + "}}}}";
            Func<string,WeeklyReading> parse = s => WeeklyReading.Parse(ProviderJson.Serializer().DeserializeObject(s) as Dictionary<string,object>);
            Check(parse(json).Used == 31 && parse(json.Replace("10080","300")) == null &&
                parse(json.Replace(":31,",":101,")) == null && parse(json.Replace(time.ToString(),"0")) == null &&
                parse(json.Replace("codex","other")) == null, "weekly bucket selection");
            L.English = true;
            using (var h = new DesktopHost(data, assets, new MemoryVault(), true))
            using (var f = new SettingsForm(h) { Opacity=0, TopMost=false })
            {
                f.Show();
                Application.DoEvents();
                var left = f.Editors[0];
                Check(f.Text.Contains("Settings") && left.PetName == "汐铃 Tidebell", "bilingual defaults");
                left.Mode.SelectedIndex = (int)HpMode.Weekly;
                Check(left.Draft().WeekUsed == null, "no invented reading");
                left.WeekReset.Value = DateTime.Now.AddDays(2);
                left.WeekReset.Checked = true;
                left.WeekUsed.Value = 31;
                Proof(f, "english-weekly");
                f.Switch(1);
                var right = f.Editors[1];
                right.Mode.SelectedIndex = (int)HpMode.Weekly;
                right.WeekSource.SelectedIndex = 1;
                Proof(f, "english-codex");
                f.ApplySettings();
                h.Hit(0,20);
                Check(h.HpPercent(0) == 69 && h.HpPercent(1) == null, "independent weekly sources");
            }
            using (var h = new DesktopHost(data, assets, new MemoryVault(), true))
            {
                Check(h.Config.English == true && h.HpText(0) == "Week 69%" && h.HpDetail(0).Contains("Used 31%"), "weekly persistence");
                h.Config.Pets[0].ResetUnix = 1;
                Check(h.HpPercent(0) == null, "weekly expiration");
                var m = new Health(h.Config.Pets[1], new Usage()) { Weekly = parse(json), Fetched = DateTime.UtcNow };
                Check(m.Percent == 69, "Codex remaining");
                m.Fetched = DateTime.UtcNow.AddMinutes(-6);
                Check(m.Percent == null && m.DisplayPercent == 69 && m.Label.Contains("Stale"), "aged Codex display only");
                var before = m.Fetched;
                m.FinishCodex(null, DateTime.UtcNow);
                Check(m.Fetched == before && m.Detail.Contains("Last sync"), "failure preserves original timestamp");
                m.Weekly.Reset = 1;
                Check(m.DisplayPercent == null && !m.Historical, "discard at weekly reset");
                int calls = 0;
                Func<CancellationToken,Task<WeeklyReading>> read = token => {
                    calls++;
                    return Task.FromResult(parse(json));
                };
                h.Config.Pets[0].Source = WeeklySource.Codex;
                h.ReadCodexAsync(read).GetAwaiter().GetResult();
                Check(calls == 1 && h.HpPercent(0) == 69 && h.HpPercent(1) == 69, "one shared Codex query");
                var pending = new TaskCompletionSource<WeeklyReading>();
                var request = h.ReadCodexAsync(token => pending.Task);
                h.ReadCodexAsync(read).GetAwaiter().GetResult();
                Check(calls == 1 && h.DisplayPercent(1) == 69, "no overlapping query or blank bar");
                pending.SetResult(null);
                var limit = DateTime.UtcNow.AddSeconds(3);
                while (!request.IsCompleted && DateTime.UtcNow < limit) Application.DoEvents();
                Check(request.IsCompleted, "weekly request completed");
                request.GetAwaiter().GetResult();
                Check(h.HpPercent(1) == null && h.DisplayPercent(1) == 69 && h.HpText(1).Contains("Stale"), "failed sync");
                h.ReadCodexAsync(read).GetAwaiter().GetResult();
                Check(h.HpPercent(1) == 69 && !h.HpText(1).Contains("Stale"), "recovery clears stale mark");
                h.Config.Pets[0].Source = h.Config.Pets[1].Source = WeeklySource.Manual;
                h.ReadCodexAsync(read).GetAwaiter().GetResult();
                Check(calls == 2, "no requests without a Codex meter");
            }
            L.English = false;
            Console.WriteLine("PASS  English interface, weekly usage, official window, manual expiry and restart");
        }

        [STAThread]
        static int Main(string[] args)
        {
            string assets = Path.Combine(args[0], "assets");
            string data = Path.Combine(Path.GetDirectoryName(args[0]), "test-data");
            try
            {
                ProviderTests.Run();
                Console.WriteLine("PASS  Eight built-in providers, quotas, error handling and declarative plugins");
                CredentialsAndChat(Path.Combine(data, "requests"), assets);
                if (Boolean.Parse(args[1])) TestVault();
                if (Boolean.Parse(args[2]))
                {
                    LoopbackTests.Run();
                    Console.WriteLine("PASS  Real HTTP loopback for Ollama, compatible API and redirects");
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var h = new DesktopHost(data, assets, new MemoryVault(), true))
                {
                    Hp(h.Config.Pets[0]);
                    DesktopTests.Run(h);
                    Console.WriteLine("PASS  Battle, HUD, bubble drafts, hide, restore and exit");
                    CheckPack(h.Library, data, assets);
                    Settings(h);
                }
                Weekly(Path.Combine(data, "weekly"), assets);
                WeeklySourceTests.Run(Path.Combine(data, "sources"), assets);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.GetType().Name + " " + (e.GetType() == typeof(Exception) ? e.Message : UserError.Safe(e)));
                Console.Error.WriteLine(e.HResult);
                Console.Error.WriteLine(e.StackTrace);
                return 1;
            }
        }
    }
}
