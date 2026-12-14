using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("AI Battle Pets")]
[assembly: AssemblyProduct("AI Battle Pets")]
[assembly: AssemblyVersion("0.3.4.0")]
[assembly: AssemblyFileVersion("0.3.4.0")]

namespace BattlePets
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 1 && (args[0] == "--weekly-claude" || args[0] == "--weekly-agy"))
                return WeeklyFiles.Capture(args[0] == "--weekly-claude");
            bool check = args.Contains("--check");
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets");
                if (check)
                {
                    var test = Path.Combine(Path.GetTempPath(), "abp-" + Guid.NewGuid().ToString("N"));
                    using (var host = new DesktopHost(test, assets, new WindowsVault(), true))
                    using (var form = new ArenaForm(host))
                    {
                        form.Show();
                        Application.DoEvents();
                        form.HidePets();
                        form.RestorePets();
                        if (!form.Visible || host.Warning.Length > 0) return 2;
                        form.Close();
                    }
                    Directory.Delete(Path.Combine(test, "packs"));
                    Directory.Delete(test);
                    return 0;
                }

                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AI-Battle-Pets");
                bool first;
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AI-Battle-Pets.Restore.v1", out first))
                {
                    if (!first) { signal.Set(); return 0; }
                    L.English = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
                    try
                    {
                        var saved = LocalFile.Read<AppConfig>(Path.Combine(data, "settings.json"));
                        L.English = saved.English ?? false;
                    }
                    catch (Exception) { }
                    for (;;)
                    {
                    using (var host = new DesktopHost(data, assets, new WindowsVault()))
                    using (var form = new ArenaForm(host))
                    using (var watch = new System.Windows.Forms.Timer { Interval = 250 })
                    {
                        if (host.Warning.Length != 0)
                            MessageBox.Show(host.Warning.Trim(), "AI Battle Pets", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        bool changed = false;
                        watch.Tick += delegate {
                            if (form.IsDisposed) return;
                            if ((host.Config.English ?? L.English) != L.English)
                            {
                                changed = true;
                                form.Close();
                            }
                            else if (signal.WaitOne(0)) form.RestorePets();
                        };
                        watch.Start();
                        Application.Run(form);
                        if (!changed) break;
                        L.English = !L.English;
                    }
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!check) MessageBox.Show(L.T("启动或运行失败。请检查是否已完整解压，以及素材和配置目录是否可用。\n", "Could not run the app. Check the extracted assets and settings folder.\n") +
                    UserError.Safe(ex), "AI Battle Pets", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
