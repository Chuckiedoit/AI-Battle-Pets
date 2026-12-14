using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class ArenaForm : Form
    {
        private const int AskKey = 0x4a7;
        private const int WmHotKey = 0x312;
        private const int WsExLayered = 0x80000;
        private const int WsExToolWindow = 0x80;
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr handle, int id, uint mods, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr handle, int id);

        private readonly DesktopHost host;
        private readonly ArenaPainter scene;
        private readonly OverlaySurface surface;
        private readonly Duel duel;
        private readonly Timer timer = new Timer { Interval = 33 };
        // Separate from animation ticks so tray mode keeps the weekly reading current.
        private readonly Timer codexTimer = new Timer { Interval = 180000 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly string[] drafts = { "", "" };
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Icon trayArt;
        private readonly ToolStripMenuItem[] ask = new ToolStripMenuItem[2];
        private readonly ToolStripItem pause, toggle;
        private bool hidden, shortcut, dialog, held, dragging;
        private int lastTapSide = -1, pending = -1, hover = -1, pressed = -1;
        private Point holdPoint, originalLocation;
        private double previous, singleAt, overSince, lastTap = -1, nextLocal = 30;
        private QuestionBubble bubble;

        public ArenaForm(DesktopHost owner)
        {
            host = owner;
            Text = "AI Battle Pets";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(ArenaPainter.Width, ArenaPainter.Height);
            ShowInTaskbar = false;
            TopMost = true;
            SetStyle(ControlStyles.Opaque, true);
            MoveHome();

            duel = new Duel(new Random(), host.Hit, host.NewRound, host.HpPercent, delegate(int side) {
                if (host.Config.Sound && !host.TestMode) host.Art[side].Play();
            });
            scene = new ArenaPainter(host, duel);
            surface = new OverlaySurface(Width, Height);

            menu.Items.Add(L.T("设置…", "Settings…"), null, delegate { Edit(); });
            menu.Items.Add(L.T("开打 / 加速", "Battle / Speed up"), null, delegate { Burst(-1); });
            pause = menu.Items.Add(L.T("暂停", "Pause"), null, delegate { duel.Paused = !duel.Paused; });
            menu.Items.Add(new ToolStripSeparator());
            for (int i = 0; i < 2; i++)
            {
                int side = i;
                ask[i] = new ToolStripMenuItem();
                ask[i].Click += delegate { Ask(side); };
                menu.Items.Add(ask[i]);
            }
            menu.Items.Add(L.T("查看血量详情…", "Health details…"), null, delegate { Details(); });
            menu.Items.Add(L.T("刷新用量", "Refresh usage"), null, delegate { host.RefreshQuota(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("移回屏幕右下角", "Move to bottom right"), null, delegate { MoveHome(); RestorePets(); });
            toggle = menu.Items.Add(L.T("隐藏到托盘", "Hide to tray"), null, delegate {
                if (hidden) RestorePets(); else HidePets();
            });
            menu.Items.Add(L.T("退出", "Exit"), null, delegate { Close(); });
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (dialog) { e.Cancel = true; return; }
                pending = -1;
                pause.Text = duel.Paused ? L.T("继续", "Resume") : L.T("暂停", "Pause");
                toggle.Text = hidden ? L.T("显示桌宠", "Show pets") : L.T("隐藏到托盘", "Hide to tray");
                for (int i = 0; i < 2; i++)
                    ask[i].Text = L.T("问 ", "Ask ") + host.Config.Pets[i].Name.Replace("&", "&&") + "…";
                ask[0].ShortcutKeyDisplayString = shortcut ? "Alt+Space" : "";
            };
            ContextMenuStrip = menu;
            tray.ContextMenuStrip = menu;
            tray.Text = L.T("AI Battle Pets · 双击显示桌宠", "AI Battle Pets · Double-click to show");
            trayArt = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Icon = trayArt ?? SystemIcons.Application;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) RestorePets();
            };

            timer.Tick += delegate { Step(); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) HidePets(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= WsExLayered | WsExToolWindow;
                return parameters;
            }
        }

        private void MoveHome()
        {
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            Location = host.TestMode ? new Point(-23000, -23000) :
                new Point(work.Right - Width - 22, work.Bottom - Height - 22);
            Follow();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!host.TestMode)
            {
                // Alt+Space with repeat suppression. If occupied, the menu and click stay available.
                shortcut = RegisterHotKey(Handle, AskKey, 0x4001, (uint)Keys.Space);
                tray.Visible = true;
                codexTimer.Tick += delegate { host.RefreshWeekly(); };
                codexTimer.Start();
                host.RefreshWeekly();
            }
            Step();
            if (!host.TestMode) timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (shortcut) UnregisterHotKey(Handle, AskKey);
            shortcut = false;
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotKey && m.WParam.ToInt32() == AskKey)
            {
                if (!dialog) Ask(0);
                return;
            }
            base.WndProc(ref m);
        }

        internal void HidePets()
        {
            if (dialog || hidden || IsDisposed) return;
            hidden = true;
            timer.Stop();
            pending = -1;
            if (bubble != null) bubble.Hide();
            Hide();
        }

        public void RestorePets()
        {
            if (dialog || IsDisposed) return;
            bool visibleBar = false;
            foreach (var screen in Screen.AllScreens)
            {
                var part = Rectangle.Intersect(screen.WorkingArea, new Rectangle(Left, Top, Width, 60));
                if (part.Width >= 90 && part.Height >= 22) visibleBar = true;
            }
            if (!visibleBar) MoveHome();
            hidden = false;
            WindowState = FormWindowState.Normal;
            if (!Visible) Show();
            BringToFront();
            previous = Now;
            Step();
            if (!host.TestMode) timer.Start();
            if (bubble != null)
            {
                Follow();
                if (!bubble.Visible) bubble.Show();
                if (!host.TestMode) bubble.BeginTyping();
            }
        }

        private void Edit()
        {
            if (dialog) return;
            if (hidden) RestorePets();
            pending = -1;
            if (bubble != null) bubble.Close();
            dialog = true;
            var old = host.Config.Pets;
            try
            {
                host.Settings(this);
                for (int i = 0; i < 2; i++)
                {
                    var next = host.Config.Pets[i];
                    if (!old[i].SameService(next) || old[i].CredentialId != next.CredentialId || old[i].Model != next.Model)
                        drafts[i] = "";
                }
            }
            finally { dialog = false; }
        }

        private void Details()
        {
            if (dialog) return;
            if (hidden) RestorePets();
            dialog = true;
            try
            {
                string left = (host.MeterTitle(0) + "\n" + host.HpDetail(0) + "\n" + host.Activity(0,false)).TrimEnd();
                string right = (host.MeterTitle(1) + "\n" + host.HpDetail(1) + "\n" + host.Activity(1,false)).TrimEnd();
                MessageBox.Show(this, left + "\n\n" + right, L.T("血量详情", "Health details"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally { dialog = false; }
        }

        private void Follow()
        {
            if (bubble != null) bubble.AnchorTo(PointToScreen(ArenaPainter.Head(bubble.Side)));
        }

        internal void Ask(int side)
        {
            pending = -1;
            if (dialog) return;
            if (hidden) RestorePets();
            if (bubble != null && bubble.Side != side) bubble.Close();
            if (bubble == null)
            {
                var question = new QuestionBubble(host, side, drafts[side]);
                bubble = question;
                question.FormClosed += delegate {
                    drafts[side] = question.Draft;
                    bubble = null;
                };
                Follow();
                question.Show(this);
            }
            if (!host.TestMode) bubble.BeginTyping();
        }

        internal void Burst(int side)
        {
            pending = -1;
            if (dialog || duel.Paused) return;
            if (hidden) RestorePets();
            if (bubble != null) bubble.Close();
            duel.Tap(side);
            lastTapSide = side;
            lastTap = Now;
        }

        private double Now { get { return clock.Elapsed.TotalSeconds; } }

        private void Step()
        {
            double now = Now;
            double delta = Math.Max(0, Math.Min(.075, now - previous));
            previous = now;
            if (dialog || hidden || IsDisposed) return;
            if (now >= nextLocal) { nextLocal = now + 30; host.RefreshLocal(); }
            ResolveClick(now);
            if (bubble == null && !menu.Visible)
                duel.Advance(delta, host.Config.Speed, host.Config.AutoBattle);
            Point point = PointToClient(Cursor.Position);
            int side = scene.PetAt(point);
            if (side != hover) { hover = side; overSince = now; }
            bool hint = !menu.Visible && bubble == null && !held;
            scene.Draw(surface.Canvas, hint && now-overSince > .18 ? hover : -1,
                hint && ArenaPainter.Gear.Contains(point));
            surface.Present(Handle, Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            held = true;
            Capture = true;
            dragging = false;
            originalLocation = Location;
            holdPoint = PointToScreen(e.Location);
            pressed = scene.PetAt(e.Location);
            if (ArenaPainter.Gear.Contains(e.Location)) pressed = 2;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (held)
            {
                Point at = PointToScreen(e.Location);
                int dx = at.X - holdPoint.X, dy = at.Y - holdPoint.Y;
                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4) dragging = true;
                if (dragging)
                {
                    pending = -1;
                    Rectangle work = Screen.FromPoint(at).WorkingArea;
                    Location = new Point(Math.Max(work.Left - Width + 90, Math.Min(work.Right - 90, originalLocation.X + dx)),
                                         Math.Max(work.Top, Math.Min(work.Bottom - 65, originalLocation.Y + dy)));
                    Follow();
                }
            }
            bool clickable = scene.PetAt(e.Location) >= 0 || ArenaPainter.Gear.Contains(e.Location);
            Cursor = dragging || !clickable ? Cursors.SizeAll : Cursors.Hand;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) held = dragging = false;
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool click = held && !dragging && e.Button == MouseButtons.Left;
            held = dragging = Capture = false;
            base.OnMouseUp(e);
            if (click) ClickTarget(pressed, e.Clicks, Now);
        }

        internal void ClickTarget(int target, int clicks, double now)
        {
            if (target == 2) Edit();
            else if (target < 0) Burst(-1);
            else if (!duel.Paused && (clicks > 1 || (pending == target && now <= singleAt) ||
                (lastTapSide == target && now - lastTap < .45)))
                Burst(target);
            else
            {
                pending = target;
                singleAt = now + Math.Min(.38, SystemInformation.DoubleClickTime / 1000.0);
            }
        }

        internal void ResolveClick(double now)
        {
            if (pending < 0 || held || now < singleAt) return;
            int side = pending;
            pending = -1;
            var pet = host.Config.Pets[side];
            string target = PetActivation.Target(pet);
            if (target == null) { Ask(side); return; }
            if (bubble != null) bubble.Close();
            if (host.TestMode) { TestActivation = target; return; }
            try
            {
                using (Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })) { }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                tray.ShowBalloonTip(3500, Text, L.T("无法打开 ", "Could not open ") + pet.WeeklyKind,
                    ToolTipIcon.Warning);
            }
        }

        internal string TestActivation { get; private set; }
        internal Duel State { get { return duel; } }
        internal void DrawPreview(Graphics graphics) { scene.Draw(graphics, -1, false); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                codexTimer.Dispose();
                timer.Dispose();
                if (bubble != null) bubble.Dispose();
                tray.Dispose();
                if (trayArt != null) trayArt.Dispose();
                menu.Dispose();
                scene.Dispose();
                surface.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
