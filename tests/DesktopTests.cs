using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BattlePets
{
    internal static class DesktopTests
    {
        static void Check(bool ok, string scenario)
        {
            if (!ok) throw new Exception("Desktop: " + scenario);
        }

        static void TestClock()
        {
            int next = -1, sounds = 0, rounds = 0;
            var game = new Duel(new Random(17), (side, damage) => {
                Check(damage >= 18 && damage <= 35, "one bounded simulated hit");
                next = side;
            }, () => rounds++, side => null, side => sounds++);
            for (int n = 0; n < 4000; n++) game.Advance(.06, 1, false);
            Check(rounds == 0, "manual battle mode");
            game.Tap(1);
            for (int i = 0; i < 10; i++) game.Tap(0);
            Check(game.Attacker == 1 && game.Boost == 3, "selected starter and capped boost");
            game.Paused = true;
            game.Advance(5, 3, true);
            Check(next == -1 && game.Age == 0, "pause");
            game.Paused = false;
            game.Advance(.06, 3, true);
            Check(next == -1, "release before impact");
            game.Advance(.06, 3, true);
            Check(next == 0 && sounds == 1, "single impact");
            for (int i = 0; i < 500 && game.State != Duel.Phase.Draw; i++) game.Advance(.04, 3, true);
            Check(game.State == Duel.Phase.Draw && sounds == 5, "unknown HP cannot trigger knockout");
            for (int i = 0; i < 4000; i++) game.Advance(.06, 1, true);
            Check(rounds > 1, "automatic battle");

            var defeat = new Duel(new Random(31), (side, damage) => { }, () => { }, side => 0, side => { });
            defeat.Tap(0);
            for (int n = 0; n < 10; n++) defeat.Advance(.05, 2, false);
            Check(defeat.State == Duel.Phase.Knockout, "zero HP");
            for (int n = 0; n < 70; n++) defeat.Advance(.05, 1, false);
            Check(defeat.State == Duel.Phase.Ready, "knockout recovery");
        }

        static void Save(Bitmap image, string name)
        {
            string path = Environment.GetEnvironmentVariable("ABP_PROOFS");
            if (String.IsNullOrWhiteSpace(path)) return;
            Directory.CreateDirectory(path);
            image.Save(Path.Combine(path, name + ".png"), ImageFormat.Png);
        }

        static void Paint(ArenaForm form, string name)
        {
            using (var frame = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(frame))
            {
                form.DrawPreview(g);
                Check(frame.GetPixel(0, 0).A == 0, "transparent desktop");
                Check(frame.GetPixel(56, 30).A != 0 && frame.GetPixel(455, 30).A != 0, "paired HUD");
                if (name != null) Save(frame, name);
            }
        }

        static void TestEdges(DesktopHost host)
        {
            var work = new Rectangle(-1366, -137, 1366, 728);
            var size = new Size(370, 248);
            foreach (int x in new[] { work.Left, work.Right })
            foreach (int y in new[] { work.Top, work.Bottom })
            {
                bool below;
                Point at = QuestionBubble.Place(new Point(x, y), size, work, out below);
                Check(work.Contains(new Rectangle(at, size)), "entire speech editor remains on screen");
                Check(below == (y == work.Top), "speech tail orientation");
            }
            var pet = host.Config.Pets[0];
            string name = pet.Name;
            try
            {
                pet.Name = new string('潮', 20);
                var game = new Duel(new Random(8), (side, damage) => { }, () => { }, side => null, side => { });
                using (var scene = new ArenaPainter(host, game))
                using (var image = new Bitmap(ArenaPainter.Width, ArenaPainter.Height))
                using (var g = Graphics.FromImage(image))
                {
                    scene.Draw(g, 0, false);
                    Check(scene.PetAt(new Point(125, 160)) == 0 && scene.PetAt(new Point(387, 160)) == 1,
                        "paired hover targets");
                    Check(image.GetPixel(125, 95).A != 0, "hover badge");
                    Save(image, "hover");
                }
            }
            finally { pet.Name = name; }
        }

        public static void Run(DesktopHost host)
        {
            Check(host.TestMode, "test host must disable shell integration");
            TestClock();
            TestEdges(host);
            var leftPet = host.Config.Pets[0];
            var rightPet = host.Config.Pets[1];
            var savedMode = leftPet.Mode;
            var savedName = leftPet.Name;
            var savedModel = leftPet.Model;
            try
            {
                leftPet.Name = "汐铃";
                leftPet.UpgradeDefaultName();
                Check(leftPet.Name == "汐铃 Tidebell" && rightPet.Name == "陶栗 Kilnkin", "bilingual upgrade");
                leftPet.Name = "Personal";
                leftPet.UpgradeDefaultName();
                Check(leftPet.Name == "Personal", "preserve custom name");
                leftPet.Model = "vendor/" + new string('m', 150);
                foreach (HpMode mode in Enum.GetValues(typeof(HpMode)))
                {
                    leftPet.Mode = mode;
                    Check(host.MeterTitle(0).Contains(leftPet.Model) && host.MeterTitle(0).Contains(host.HpText(0))
                        && !host.MeterTitle(1).Contains(leftPet.Model), "full per-side model across modes");
                }
            }
            finally { leftPet.Mode = savedMode; leftPet.Name = savedName; leftPet.Model = savedModel; }
            using (var form = new ArenaForm(host))
            {
                form.Show();
                Application.DoEvents();
                Paint(form, "arena");
                using (var bitmap = new Bitmap(form.Width, form.Height))
                using (var g = Graphics.FromImage(bitmap))
                {
                    foreach (HpMode mode in Enum.GetValues(typeof(HpMode)))
                    {
                        leftPet.Mode = mode;
                        form.DrawPreview(g);
                        Check((bitmap.GetPixel(125, 75).A == 0) == (mode == HpMode.Weekly), "per-mode footer visibility");
                        Check(bitmap.GetPixel(387, 75).A > 0, "right footer independent");
                    }
                    rightPet.Mode = HpMode.Weekly;
                    leftPet.WeekUsed = 28;
                    rightPet.WeekUsed = 36;
                    leftPet.ResetUnix = rightPet.ResetUnix = DateTimeOffset.UtcNow.AddDays(2).ToUnixTimeSeconds();
                    form.DrawPreview(g);
                    Check(bitmap.GetPixel(387, 75).A == 0, "both weekly footers hidden");
                    Save(bitmap, "both-weekly");
                    leftPet.WeekUsed = rightPet.WeekUsed = null;
                    leftPet.ResetUnix = rightPet.ResetUnix = 0;
                    leftPet.Mode = savedMode;
                    rightPet.Mode = HpMode.Simulation;
                }
                Check(!form.ShowInTaskbar && form.ContextMenuStrip != null, "desktop shell");
                var leftSource = leftPet.Source;
                var rightSource = rightPet.Source;
                leftPet.Mode = rightPet.Mode = HpMode.Weekly;
                leftPet.Source = WeeklySource.Muse;
                rightPet.Source = WeeklySource.Codex;
                form.ClickTarget(0, 1, 1);
                form.ResolveClick(1.6);
                Check(form.TestActivation == "https://muse.ai/" && !form.OwnedForms.Any(), "Muse from left meter");
                form.ClickTarget(1, 1, 2);
                form.ResolveClick(2.6);
                Check(form.TestActivation.StartsWith(@"shell:AppsFolder\OpenAI.Codex_"), "Codex from right meter");
                rightPet.Source = WeeklySource.Muse;
                form.ClickTarget(1, 1, 3);
                form.ResolveClick(3.6);
                Check(form.TestActivation == "https://muse.ai/", "changed weekly source");
                leftPet.Source = WeeklySource.Export;
                Check(PetActivation.Target(leftPet) == null, "no shell target from local export");
                leftPet.Source = leftSource;
                rightPet.Source = rightSource;
                leftPet.Mode = savedMode;
                rightPet.Mode = HpMode.Simulation;
                form.ClickTarget(0, 1, 1);
                form.ResolveClick(1.6);
                var first = form.OwnedForms.OfType<QuestionBubble>().Single();
                TextBox field = first.Controls.OfType<TextBox>().Single(b => !b.ReadOnly);
                field.Text = "今天有什么新发现？";
                for (int i = 0; i < 2; i++)
                {
                    form.HidePets();
                    Check(!form.Visible && !first.Visible, "hide bubble and pets");
                    form.RestorePets();
                    Check(first.Visible && form.Visible && first.Draft == field.Text, "restore draft");
                }
                form.Ask(1);
                Check(form.OwnedForms.OfType<QuestionBubble>().Single().Draft == "", "draft isolation");
                form.Ask(0);
                var again = form.OwnedForms.OfType<QuestionBubble>().Single();
                Check(again.Draft == "今天有什么新发现？", "restore individual draft");
                again.AnchorTo(new Point(Screen.PrimaryScreen.WorkingArea.Right - 360, Screen.PrimaryScreen.WorkingArea.Bottom - 185));
                using (var proof = new Bitmap(again.Width, again.Height))
                using (var raw = new Bitmap(again.Width, again.Height))
                using (var g = Graphics.FromImage(proof))
                {
                    field = again.Controls.OfType<TextBox>().Single(b => !b.ReadOnly);
                    field.SelectionLength = 0;
                    again.DrawToBitmap(raw, again.ClientRectangle);
                    g.SetClip(again.Region, System.Drawing.Drawing2D.CombineMode.Replace);
                    g.DrawImageUnscaled(raw, Point.Empty);
                    Save(proof, "bubble");
                }
                again.ShowReply("一起来看看吧！");
                Check(again.Controls.OfType<TextBox>().Single(b => b.ReadOnly).Visible, "expanded response");
                again.Close();
                leftPet.Mode = HpMode.Weekly;
                leftPet.Source = WeeklySource.Claude;
                form.ClickTarget(0, 1, 1);
                form.ClickTarget(0, 2, 1.05);
                form.ResolveClick(2);
                Check(form.TestActivation == "https://muse.ai/", "double click suppresses service launch");
                leftPet.Mode = savedMode;
                leftPet.Source = leftSource;
                Check(form.State.State == Duel.Phase.Volley && form.State.Attacker == 0, "double tap");
                for (int n = 0; n < 10; n++) form.State.Advance(.05, 1, false);
                Paint(form, "battle");
                for (int n = 0; n < 3; n++) form.State.Advance(.05, 1, false);
                Paint(form, null);
                form.ClickTarget(-1, 1, 2);
                Check(form.State.Boost == 2, "bar click accelerates");
                form.HidePets();
                var menu = form.ContextMenuStrip.Items;
                menu[menu.Count - 1].PerformClick();
                Check(form.IsDisposed, "exit from tray while hidden");
            }
        }
    }
}
