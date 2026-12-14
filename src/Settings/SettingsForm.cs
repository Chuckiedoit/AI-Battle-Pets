using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BattlePets
{
    internal static class Ui
    {
        internal static Color Ink = Color.FromArgb(26, 31, 56), Muted = Color.FromArgb(85, 98, 125),
            Pale = Color.FromArgb(239, 243, 249), Teal = Color.FromArgb(15, 116, 112);
        internal static readonly Font Body = new Font("Microsoft YaHei UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        internal static readonly Font Strong = new Font("Microsoft YaHei UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        internal static readonly Font Small = new Font("Microsoft YaHei UI", 12, FontStyle.Regular, GraphicsUnit.Pixel);
        internal static readonly Font Heading = new Font("Microsoft YaHei UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);

        internal static T Put<T>(Control parent, T item, int x, int y, int w, int h) where T : Control
        {
            item.SetBounds(x, y, w, h);
            parent.Controls.Add(item);
            return item;
        }

        internal static Label Label(Control parent, string text, int x, int y, int w, int h = 24, bool hint = false)
        {
            return Put(parent, new Label { Text = text, AutoEllipsis = true, UseMnemonic = false,
                Font = hint ? Small : Strong, ForeColor = hint ? Muted : Ink,
                TextAlign = ContentAlignment.MiddleLeft }, x, y, w, h);
        }

        internal static Button Button(Control parent, string title, int x, int y, int w, int h = 30)
        {
            var b = Put(parent, new Button { Text = title, BackColor = Pale, ForeColor = Ink, Font = Strong,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseMnemonic = false }, x, y, w, h);
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
        internal static TextBox Input(Control parent, string name, int x, int y, int w, int length)
        {
            return Put(parent, new TextBox { AccessibleName = name, Font = Body, MaxLength = length,
                ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle }, x, y, w, 26);
        }
        internal static ComboBox List(Control parent, string name, int x, int y, int w)
        {
            return Put(parent, new ComboBox { AccessibleName = name, Font = Body, ForeColor = Ink,
                DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Standard }, x, y, w, 26);
        }
        internal static NumericUpDown Number(Control parent, string name, int x, int y, int w, decimal min,
            decimal max, decimal initial, int decimals = 0, decimal step = 1)
        {
            return Put(parent, new NumericUpDown { AccessibleName = name, Font = Body, Minimum = min,
                Maximum = max, DecimalPlaces = decimals, Increment = step, Value = initial, ForeColor = Ink,
                BorderStyle = BorderStyle.FixedSingle }, x, y, w, 26);
        }
        internal static CheckBox Check(Control parent, string name, int x, int y, int w, bool value)
        {
            return Put(parent, new CheckBox { Text = name, Checked = value, ForeColor = Ink, Font = Body }, x, y, w, 26);
        }
        internal static void Error(Control parent, Exception ex)
        {
            MessageBox.Show(parent, UserError.Safe(ex), "AI Battle Pets", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    internal sealed class SettingsForm : Form
    {
        readonly DesktopHost host;
        readonly Button[] tabs = new Button[2];
        internal readonly PetEditor[] Editors = new PetEditor[2];
        readonly NumericUpDown speed;
        readonly CheckBox auto, sound;
        readonly Button save;
        internal readonly ComboBox Language;

        public SettingsForm(DesktopHost owner)
        {
            host = owner;
            Text = L.T("AI Battle Pets  ·  桌宠设置", "AI Battle Pets  ·  Settings");
            BackColor = Ui.Pale;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScroll = true;
            var work = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(856, work.Width - 32), Math.Min(630, work.Height - 66));
            var header = Ui.Put(this, new Panel { BackColor = Ui.Ink }, 0, 0, 856, 66);
            Language = Ui.List(header, "Language / 语言", 235, 19, 128);
            Language.Items.AddRange(new[] { "简体中文", "English" });
            Language.SelectedIndex = L.English ? 1 : 0;
            var title = Ui.Label(header, "AI Battle Pets", 22, 9, 202, 26);
            title.Font = Ui.Heading;
            title.ForeColor = Color.White;
            Ui.Label(header, L.T("桌宠设置    /    双角色独立配置", "Settings   /   Pet profiles"), 23, 33, 208, 22, true).ForeColor = Color.LightSteelBlue;
            for (int i = 0; i < 2; i++)
            {
                int side = i;
                tabs[i] = Ui.Button(header, "", 378 + 232*i, 13, 224, 40);
                tabs[i].Click += delegate { Switch(side); };
                Editors[i] = Ui.Put(this, new PetEditor(owner, i), 0, 66, 856, 482);
                Editors[i].NameChangedByUser += delegate { TabLabel(side); };
                TabLabel(i);
            }
            Ui.Label(this, L.T("战斗速度", "Speed"), 20, 558, 70);
            speed = Ui.Number(this, L.T("战斗速度", "Speed"), 94, 558, 74, .5m, 3, (decimal)host.Config.Speed, 1, .1m);
            Ui.Label(this, "×", 173, 558, 17);
            auto = Ui.Check(this, L.T("自动对战", "Auto duel"), 203, 558, 107, host.Config.AutoBattle);
            sound = Ui.Check(this, L.T("音效", "Sound"), 317, 558, 80, host.Config.Sound);
            Ui.Label(this, L.T("对战不调用模型。只有发送问题、测试连接或刷新额度时才会访问所选服务。", "Battles run offline. Only questions, connection tests and usage refreshes contact services."), 20, 592, 585, 25, true);
            var cancel = Ui.Button(this, L.T("取消", "Cancel"), 622, 570, 76, 36);
            cancel.BackColor = Color.White;
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            save = Ui.Button(this, L.T("保存两侧设置", "Save both"), 711, 570, 126, 36);
            save.BackColor = Ui.Ink;
            save.ForeColor = Color.White;
            save.Click += delegate { ApplySettings(); };
            Switch(0);
        }

        void TabLabel(int side)
        {
            string name = Editors[side].PetName;
            tabs[side].Text = (side == 0 ? L.T("01   左侧   ", "01   Left   ") : L.T("02   右侧   ", "02   Right   ")) +
                               (name.Length > 13 ? name.Substring(0, 13) + "…" : name);
        }
        internal void Switch(int selected)
        {
            for (int i = 0; i < 2; i++)
            {
                bool active = selected == i;
                Editors[i].Visible = active;
                tabs[i].ForeColor = active ? Ui.Ink : Color.White;
                tabs[i].BackColor = active ? ArenaPainter.Accent[i] : Color.FromArgb(55, 62, 92);
            }
            Editors[selected].UpdateLists();
        }
        internal void ApplySettings()
        {
            try
            {
                var next = new AppConfig { Version = 1, AutoBattle = auto.Checked, Sound = sound.Checked,
                    English = Language.SelectedIndex == 1, Speed = (double)speed.Value, Pets = new PetConfig[2] };
                for (int i = 0; i < 2; i++)
                {
                    try
                    {
                        next.Pets[i] = Editors[i].Draft();
                        next.Pets[i].Validate(host.Providers);
                        Credentials.Check(Editors[i].Secret);
                    }
                    catch { Switch(i); throw; }
                }
                if (Editors.Any(e => e.Busy)) throw new UserError(L.T("请等连接测试结束或取消测试。", "Finish or cancel the connection test first."));
                for (int i = 0; i < 2; ++i)
                {
                    var p = next.Pets[i];
                    var old = host.Config.Pets[i];
                    if (p.Provider != "ollama" && (p.Provider.StartsWith("plugin-") || p.Provider == "compatible" ||
                        p.Endpoint.TrimEnd('/') != host.Providers.DefaultEndpoint(p.Provider).TrimEnd('/')) &&
                        (!p.SameService(old) || Editors[i].Secret.Length != 0))
                    {
                        if (MessageBox.Show(this, p.Name + L.T(" 使用自定义服务。\n", " uses a custom service.\n") + p.Endpoint +
                            L.T("\n请确认你信任此地址。发送问题时，服务会收到本次问题、提示词和为它配置的认证信息。", "\nTrust this destination? It receives the current question, instructions and authentication for this service."),
                            L.T("确认目的地址", "Confirm destination"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning,
                            MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
                    }
                }
                bool cleaned = host.Save(next, Editors.Select(e => e.Secret).ToArray(),
                    Editors.Select(e => e.RemoveKey).ToArray(), Editors.Select(e => e.Reset).ToArray());
                if (!cleaned) MessageBox.Show(this, L.T("设置已保存。请在 Windows 凭据管理器清理未删除的旧 AI-Battle-Pets 项。", "Saved. Check Windows Credential Manager for obsolete AI-Battle-Pets entries."));
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { if (host.TestMode) throw; Ui.Error(this, ex); }
        }
    }
}
