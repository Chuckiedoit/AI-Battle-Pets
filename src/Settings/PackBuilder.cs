using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class PackBuilder : Form
    {
        readonly string[] Actions = { L.T("待机", "Idle"), L.T("攻击", "Attack"), L.T("受击", "Hit"), L.T("倒地", "Down") };
        readonly PetLibrary library;
        readonly TextBox name, author, rights, id;
        readonly NumericUpDown fps;
        readonly CheckBox confirmed;
        readonly Button[] clips = new Button[4];
        readonly string[][] paths = new string[4][];
        readonly Bitmap[][] images = new Bitmap[4][];
        readonly Panel preview;
        readonly Label position, audio;
        readonly Timer clock = new Timer();
        string sound;
        int current = -1, index;
        public string ImportedId { get; private set; }

        public PackBuilder(PetLibrary library)
        {
            this.library = library;
            Text = L.T("AI Battle Pets  ·  新建角色包", "AI Battle Pets  ·  Create pack");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            TopMost = AutoScroll = true;
            ClientSize = new Size(646, 554);
            BackColor = Color.White;

            var band = Ui.Put(this, new Panel { BackColor = Ui.Ink }, 0, 0, 646, 64);
            var heading = Ui.Label(band, L.T("新建角色包", "Create pet pack"), 20, 7, 185, 26);
            heading.Font = Ui.Heading;
            heading.ForeColor = Color.White;
            Ui.Label(band, L.T("使用自己的图片和音效。新角色仅保存到本机。", "Use your own images and sounds. Packs stay on this PC."), 21, 31, 490, 23, true)
                .ForeColor = Color.LightSteelBlue;

            Ui.Label(this, L.T("素材名称", "Pack name"), 20, 75, 172);
            Ui.Label(this, L.T("作者", "Author"), 228, 75, 175);
            Ui.Label(this, L.T("素材 ID", "Pack ID"), 434, 75, 92);
            Ui.Label(this, L.T("可使用默认值", "Auto-filled"), 542, 75, 90, 24, true);
            name = Ui.Input(this, L.T("素材名称", "Pack name"), 20, 102, 192, 40);
            author = Ui.Input(this, L.T("作者", "Author"), 228, 102, 190, 200);
            id = Ui.Input(this, L.T("素材 ID", "Pack ID"), 434, 102, 192, 40);
            id.Text = "pet_" + Guid.NewGuid().ToString("N").Substring(0, 8);

            Ui.Label(this, L.T("每组 1–12 张同尺寸正方形 RGBA PNG，最大 128 px。按文件名排序，如 01、02。点击帧数可预览。", "1–12 square RGBA PNGs per action, up to 128 px. Sort by filename. Click a count to preview."),
                20, 137, 610, 24, true);
            for (int i = 0; i < Actions.Length; ++i)
            {
                int slot = i, y = 167 + 41 * i;
                Ui.Label(this, Actions[i] + (i == 0 ? " *" : ""), 20, y, 62, 31);
                var pick = Ui.Button(this, L.T("选图", "Pick"), 78, y, 69, 31);
                pick.AccessibleName = L.T("选择", "Pick ") + Actions[i] + L.T("图片", " images");
                pick.Click += delegate { ChooseFrames(slot); };
                clips[i] = Ui.Button(this, "", 154, y, 178, 31);
                clips[i].AutoEllipsis = true;
                clips[i].Font = Ui.Small;
                clips[i].AccessibleName = L.T("预览", "Preview ") + Actions[i];
                clips[i].Click += delegate { Preview(slot); };
                var clear = Ui.Button(this, L.T("清除", "Clear "), 339, y, 60, 31);
                clear.AccessibleName = L.T("清除", "Clear ") + Actions[i];
                clear.Click += delegate { ReplaceFrames(slot, null, null); };
            }
            preview = Ui.Put(this, new Canvas { BackColor = Ui.Pale }, 418, 167, 208, 126);
            preview.Paint += DrawFrame;
            position = Ui.Label(this, "", 418, 296, 208, 27, true);
            position.TextAlign = ContentAlignment.MiddleCenter;
            clock.Tick += delegate {
                index = (index + 1) % images[current].Length;
                preview.Invalidate();
            };
            Preview(-1);

            Ui.Label(this, L.T("音效", "Sound"), 20, 331, 60, 31);
            Ui.Button(this, L.T("选择", "Pick "), 78, 331, 69, 31).Click += delegate { ChooseSound(); };
            audio = Ui.Label(this, L.T("可选 WAV", "Optional WAV"), 154, 331, 178, 31, true);
            Ui.Button(this, L.T("清除", "Clear "), 339, 331, 60, 31).Click += delegate { sound = null; audio.Text = L.T("可选 WAV", "Optional WAV"); };
            Ui.Label(this, L.T("帧率  FPS", "Speed (FPS)"), 432, 333, 95);
            fps = Ui.Number(this, L.T("帧率", "FPS"), 539, 333, 87, 1, 24, 8);
            clock.Interval = 125;
            fps.ValueChanged += delegate { clock.Interval = Math.Max(1, 1000 / (int)fps.Value); };

            Ui.Label(this, L.T("待机为必选，其他动作可省略。音效限 2 秒内、16 位单声道 PCM WAV。", "Idle is required. Optional audio must be mono 16-bit PCM WAV up to 2 seconds."),
                20, 367, 600, 23, true);
            Ui.Label(this, L.T("授权说明", "Rights"), 20, 394, 90);
            Ui.Label(this, L.T("填写实际授权范围，例如「本人原创，仅限本机使用」。", "Describe the permission, e.g. original art for personal use."), 108, 394, 500, 24, true);
            rights = Ui.Input(this, L.T("授权说明", "Rights"), 20, 422, 606, 250);
            confirmed = Ui.Check(this, L.T("我已确认有权在本机使用所选图片及音效", "I have permission to use these images and sounds on this PC."), 20, 457, 600, false);

            var cancel = Ui.Button(this, L.T("取消", "Cancel"), 404, 497, 86, 36);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            var create = Ui.Button(this, L.T("创建并导入", "Create pack"), 502, 497, 124, 36);
            create.BackColor = Ui.Teal;
            create.ForeColor = Color.White;
            create.Click += delegate { CreatePack(); };
        }

        sealed class Canvas : Panel
        {
            public Canvas() { DoubleBuffered = true; }
        }

        void ChooseFrames(int slot)
        {
            using (var dialog = new OpenFileDialog { Multiselect = true, DereferenceLinks = false,
                RestoreDirectory = true, Title = L.T("选择", "Pick ") + Actions[slot] + L.T("帧", " frames"), Filter = L.T("PNG 图片|*.png", "PNG images|*.png") })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { SetFrames(slot, dialog.FileNames); }
                catch (Exception ex) { Ui.Error(this, ex); }
            }
        }

        internal void SetFrames(int slot, string[] selected)
        {
            var ordered = PetLibrary.OrderedFrames(selected);
            var next = new Bitmap[ordered.Length];
            try
            {
                for (int i = 0; i < next.Length; i++)
                {
                    next[i] = MediaCheck.Png(PetLibrary.PickedMedia(ordered[i], ".png"));
                    if (next[i].Size != next[0].Size) throw new UserError(L.T("所选图片的尺寸需一致。", "All frames must be the same size."));
                }
            }
            catch { Release(next); throw; }
            ReplaceFrames(slot, ordered, next);
        }

        void ChooseSound()
        {
            using (var dialog = new OpenFileDialog { DereferenceLinks = false, RestoreDirectory = true,
                Title = L.T("选择音效", "Choose sound"), Filter = L.T("WAV 音效|*.wav", "WAV audio|*.wav") })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    MediaCheck.Wave(PetLibrary.PickedMedia(dialog.FileName, ".wav"));
                    sound = dialog.FileName;
                    audio.Text = Path.GetFileName(sound);
                }
                catch (Exception ex) { Ui.Error(this, ex); }
            }
        }

        void ReplaceFrames(int slot, string[] files, Bitmap[] frames)
        {
            Release(images[slot]);
            paths[slot] = files;
            images[slot] = frames;
            Preview(frames == null ? Array.FindIndex(images, a => a != null) : slot);
        }

        void Preview(int slot)
        {
            clock.Stop();
            current = slot;
            index = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].Enabled = images[i] != null;
                clips[i].Text = images[i] == null ? (i == 0 ? L.T("请选择待机图片", "Select idle frames") : L.T("可选", "Optional")) :
                    paths[i].Length + L.T(" 帧   ", " frames   ") + Path.GetFileName(paths[i][0]);
                clips[i].BackColor = i == current ? Ui.Teal : Ui.Pale;
                clips[i].ForeColor = i == current ? Color.White : Ui.Ink;
            }
            position.Text = slot < 0 ? L.T("选择图片后预览", "Pick images to preview") :
                Actions[slot] + L.T("预览   /   ", " preview   /   ") + images[slot][0].Width + " px";
            if (slot >= 0 && images[slot].Length > 1) clock.Start();
            preview.Invalidate();
        }

        void DrawFrame(object sender, PaintEventArgs e)
        {
            if (current < 0) return;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.DrawImage(images[current][index], 48, 7, 112, 112);
        }

        void CreatePack()
        {
            try
            {
                ImportedId = InstallPack();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { Ui.Error(this, ex); }
        }

        internal string InstallPack()
        {
            if (!PetLibrary.IsId(id.Text.Trim()))
                throw new UserError(L.T("素材 ID 请用小写字母开头，限 40 个小写字母、数字、连字符或下划线。", "Start the ID with a lowercase letter. Use up to 40 lowercase letters, digits, hyphens or underscores."));
            if (name.Text.Trim() == "" || author.Text.Trim() == "" || rights.Text.Trim() == "")
                throw new UserError(L.T("请填写素材名称、作者及授权说明。", "Enter a name, author and rights statement."));
            if (!confirmed.Checked) throw new UserError(L.T("请先确认你有权使用所选素材。", "Confirm permission to use the media."));
            return library.Create(id.Text.Trim(), name.Text.Trim(), author.Text.Trim(), rights.Text.Trim(),
                (int)fps.Value, paths, sound);
        }

        static void Release(Bitmap[] frames)
        {
            if (frames == null) return;
            foreach (var frame in frames) if (frame != null) frame.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                clock.Dispose();
                foreach (var frames in images) Release(frames);
            }
            base.Dispose(disposing);
        }
    }
}
