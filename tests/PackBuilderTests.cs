using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BattlePets
{
    internal static class PackBuilderTests
    {
        static void Check(bool result, string message)
        {
            if (!result) throw new Exception("Pack builder: " + message);
        }

        static void Reject(Action operation, string scenario)
        {
            try { operation(); }
            catch (UserError) { return; }
            throw new Exception("Pack builder accepted " + scenario);
        }

        static bool SamePixels(Image first, Image second)
        {
            if (first.Size != second.Size) return false;
            for (int y = 0; y < first.Height; y++)
            for (int x = 0; x < first.Width; x++)
                if (((Bitmap)first).GetPixel(x,y) != ((Bitmap)second).GetPixel(x,y)) return false;
            return true;
        }

        public static void Run(PetLibrary library, string assets)
        {
            string folder = Path.Combine(Path.GetFullPath(assets), "tidebell");
            string png = Path.Combine(folder, "idle1.png"), wav = Path.Combine(folder, "hit.wav");
            string id = "local_" + Guid.NewGuid().ToString("N").Substring(0,10);
            string[][] frames = {
                new[] { Path.Combine(folder, "idle2.png"), png },
                new[] { Path.Combine(folder, "attack1.png") },
                new[] { Path.Combine(folder, "hurt1.png") },
                new[] { Path.Combine(folder, "down1.png") }
            };
            using (var wizard = new PackBuilder(library))
            {
                wizard.Opacity = 0;
                wizard.TopMost = false;
                wizard.Show();
                wizard.SetFrames(0,frames[0]);
                Reject(() => wizard.SetFrames(0, new[] { png, wav }), "WAV in preview");
                Check(wizard.ImportedId == null, "opening the wizard must not install anything");
                Reject(() => wizard.InstallPack(), "missing metadata");
                var fields = wizard.Controls.OfType<TextBox>().ToDictionary(t => t.AccessibleName);
                fields["素材名称"].Text = "示例角色";
                fields["作者"].Text = "AI Battle Pets project";
                fields["授权说明"].Text = "仅用于本机测试";
                Reject(() => wizard.InstallPack(), "missing rights confirmation");
                wizard.Controls.OfType<CheckBox>().Single().Checked = true;
                using (var picture = new Bitmap(wizard.Width,wizard.Height))
                {
                    wizard.DrawToBitmap(picture, new Rectangle(Point.Empty, wizard.Size));
                    var proof = Environment.GetEnvironmentVariable("ABP_PROOFS");
                    if (!String.IsNullOrEmpty(proof))
                    {
                        Directory.CreateDirectory(proof);
                        picture.Save(Path.Combine(proof,"pack-builder.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                using (var installed = library.Load(wizard.InstallPack()))
                using (var original = library.Load("tidebell"))
                    Check(SamePixels(original.Frame("idle",0), installed.Frame("idle",0)),
                        "preview rejection lost a valid selection");
                wizard.Close();
            }
            Check(library.Create(id, "自制角色", "Test", "Local test", 8, frames, wav) == id, "create");
            using (var built = library.Load(id))
            using (var source = library.Load("tidebell"))
            {
                foreach (var action in new[] { "idle", "attack", "hurt", "down" })
                    Check(SamePixels(source.Frame(action,0),built.Frame(action,0)), action + " first frame");
                Check(SamePixels(source.Frame("idle",.125),built.Frame("idle",.125)), "filename order");
            }
            string minimal = id + "_idle";
            library.Create(minimal,"One","Test","Local test",12,new[] { new[] { png }, null,null,null },null);
            using (var one = library.Load(minimal))
                Check(SamePixels(one.Frame("idle",0),one.Frame("down",1)), "missing actions reuse idle");

            var before = library.Ids;
            Reject(() => library.Create(id,"One","Test","Local test",8,frames,wav), "duplicate ID");
            Reject(() => library.Create("../outside","One","Test","Local test",8,frames,wav), "path in ID");
            Reject(() => library.Create("new_pack","One","Test","",8,frames,wav), "empty license");
            Reject(() => library.Create("new_pack","One","Test","Local test",25,frames,wav), "excess FPS");
            Reject(() => library.Create("new_pack","One","Test","Local test",8,frames,png), "PNG as sound");
            Reject(() => library.Create("new_pack","One","Test","Local test",8,new string[4][],null), "missing idle");
            Reject(() => PetLibrary.OrderedFrames(Enumerable.Repeat(png,13).ToArray()), "too many frames");
            Reject(() => PetLibrary.PickedMedia(@"\\invalid.example\share\art.png",".png"), "remote source");
            Reject(() => PetLibrary.PickedMedia(png + ":extra.png",".png"), "alternate data stream");
            Reject(() => PetLibrary.PickedMedia(wav,".png"), "incorrect extension");
            string bad = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".png");
            try
            {
                File.WriteAllText(bad,"invalid image");
                var forged = new[] { new[] { png }, null, new[] { bad }, null };
                Reject(() => library.Create("new_pack","One","Test","Local test",8,forged,wav), "fake PNG");
            }
            finally { if (File.Exists(bad)) File.Delete(bad); }
            Check(before.SequenceEqual(library.Ids), "invalid selections left a partial pack");
        }
    }
}
