using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Json = System.Collections.Generic.Dictionary<string,object>;

namespace BattlePets
{
    internal static class WeeklySourceTests
    {
        static void Check(bool ok) { if (!ok) throw new Exception("Weekly source contract"); }

        static void Feed(string input, bool claude, string path)
        {
            var original = Console.In;
            var output = Console.Out;
            try
            {
                Console.SetIn(new StringReader(input));
                Console.SetOut(TextWriter.Null);
                Check(WeeklyFiles.Capture(claude, path) == 0);
                Check(!File.ReadAllText(path).Contains("private_marker"));
            }
            finally { Console.SetIn(original); Console.SetOut(output); }
        }

        public static void Run(string dir, string assets)
        {
            var now = DateTimeOffset.UtcNow;
            var end = now.AddDays(1);
            var json = ProviderJson.Serializer();
            var none = new bool[2];
            var muse = Path.Combine(dir, "muse_hp.txt");
            var claude = Path.Combine(dir, "cc.json");
            var agy = Path.Combine(dir, "agy.json");
            var other = Path.Combine(dir, "export.json");
            var keyData = new Json { {"limit_reset", "weekly"}, {"limit", 20}, {"limit_remaining", 5} };
            var key = ProviderRegistry.ParseCap(keyData, now);
            Check(key.Valid && key.Used == 75 && DateTimeOffset.FromUnixTimeSeconds(key.Reset).DayOfWeek == DayOfWeek.Monday);
            keyData["limit_reset"] = "monthly";
            Check(ProviderRegistry.ParseCap(keyData, now) == null);
            Check(new PetConfig { CodexWeekly=true }.WeeklyKind == WeeklySource.Codex);
            Check(new PetConfig().WeeklyKind == WeeklySource.Manual);
            Directory.CreateDirectory(dir);
            File.WriteAllText(muse,"72\r\n");
            Feed(json.Serialize(new { cwd = "private_marker", rate_limits = new {
                five_hour = new { used_percentage=5 }, seven_day = new { used_percentage=44, resets_at=end.ToUnixTimeSeconds() } } }),true,claude);
            Feed(json.Serialize(new { transcript_path = "private_marker", quota = new Json {
                {"gemini-weekly", new {remaining_fraction=.25, reset_time=end.ToString("o")}},
                {"test-weekly", new {disabled=true, remaining_fraction=.5, reset_time=end.ToString("o")}}
            } }),false,agy);
            L.English = true;
            using (var host = new DesktopHost(dir, assets, new MemoryVault(), true))
            {
                var next = AppConfig.Defaults(host.Providers);
                var left = next.Pets[0];
                var right = next.Pets[1];
                left.Mode = right.Mode = HpMode.Weekly;
                left.Source = WeeklySource.Muse;
                left.WeeklyFile = muse;
                right.Source = WeeklySource.Claude;
                right.WeeklyFile = claude;
                host.Save(next,new string[2],none,none);
                Check(host.HpPercent(0)==72 && host.HpPercent(1)==56 && host.HpDetail(0).Contains("Reset unknown"));
                Check(host.HpText(0) == "Muse 72%" && host.HpText(1) == "Claude 56%");
                File.WriteAllText(muse, "0");
                host.RefreshQuota();
                Check(host.HpPercent(0)==0 && host.HpPercent(1)==56);
                File.WriteAllText(muse, "101");
                host.RefreshLocal();
                Check(host.HpPercent(0)==null);
                File.WriteAllText(muse, "80");
                File.SetLastWriteTimeUtc(muse,DateTime.UtcNow.AddMinutes(-6));
                host.RefreshLocal();
                Check(host.HpPercent(0)==null);
                File.WriteAllText(muse, "72");
                host.RefreshLocal();
                using (var f = new SettingsForm(host) { Opacity=0, TopMost=false })
                {
                    f.Show();
                    Application.DoEvents();
                    var edit = f.Editors[0];
                    Check(edit.WeekSource.Items.Count==7 && edit.Draft().WeeklyKind==WeeklySource.Muse);
                    edit.filePath.Text = @"D:\Downloads\PetDesk\muse_hp.txt";
                    string proof = Environment.GetEnvironmentVariable("ABP_PROOFS");
                    if (!String.IsNullOrEmpty(proof))
                    using (var bmp = new Bitmap(f.Width,f.Height))
                    {
                        f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));
                        bmp.Save(Path.Combine(proof,"weekly-muse.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    edit.WeekSource.SelectedIndex=(int)WeeklySource.Antigravity;
                    edit.filePath.Text=agy;
                    Check(WeeklyFiles.Read(edit.Draft()).Used==75);
                    edit.group.Text="test-weekly";
                    Check(WeeklyFiles.Read(edit.Draft())==null);
                    f.Close();
                }
                left.Source=WeeklySource.Export;
                left.WeeklyFile=other;
                LocalFile.Save(other,new {windowDurationMins=10080,usedPercent=67,resetsAt=end.ToUnixTimeSeconds()});
                Check(WeeklyFiles.Read(left).Used==67);
                LocalFile.Save(other,new {windowDurationMins=300,usedPercent=67,resetsAt=end.ToUnixTimeSeconds()});
                Check(WeeklyFiles.Read(left)==null);
                bool blocked=false;
                try { WeeklyFiles.CheckPath(@"\\untrusted.invalid\share\usage.json",false); }
                catch(UserError) { blocked=true; }
                Check(blocked);
            }
            L.English=false;
            Console.WriteLine("PASS  Weekly sources, Muse remaining %, file expiry, signed-in profile migration, CLI filters and weekly key cap");
        }
    }
}
