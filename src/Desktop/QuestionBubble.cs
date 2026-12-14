using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace BattlePets
{
    internal sealed class QuestionBubble : Form
    {
        private const int Tail = 25, NormalHeight = 87 + Tail, ExpandedHeight = 223 + Tail;
        private readonly DesktopHost host;
        private readonly TextBox input, reply;
        private readonly Button send;
        private readonly Color color;
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font bodyFont = new Font("Microsoft YaHei UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        private Rectangle dismiss;
        private CancellationTokenSource request;
        private Point anchor;
        private int tail = -1, contentTop;
        private GraphicsPath outline;

        public int Side { get; private set; }
        public string Draft { get { return input.Text; } }

        public QuestionBubble(DesktopHost owner, int side, string draft)
        {
            host = owner;
            Side = side;
            color = ArenaPainter.Accent[side];
            Text = L.T("问 ", "Ask ") + host.Config.Pets[side].Name;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = ArenaPainter.Ink;
            ClientSize = new Size(370, NormalHeight);
            input = new TextBox {
                Text = draft, TabIndex = 0, MaxLength = 4096,
                AccessibleName = L.T("输入问题，按 Enter 发送", "Type your question and press Enter"), BorderStyle = BorderStyle.None,
                Left = 23, Width = 253, Font = bodyFont, ForeColor = ArenaPainter.Ink
            };
            send = new Button {
                TabIndex = 1, Text = L.T("发送", "Send"), Width = 65, Height = 34, Left = 289,
                BackColor = color, FlatStyle = FlatStyle.Flat, Font = titleFont,
                ForeColor = ArenaPainter.Ink, Cursor = Cursors.Hand
            };
            send.FlatAppearance.BorderSize = 0;
            send.Click += delegate { Submit(); };
            reply = new TextBox {
                Left = 18, Top = 40, Width = 334, Height = 117, Font = bodyFont,
                BorderStyle = BorderStyle.None, BackColor = ArenaPainter.Paper,
                ForeColor = ArenaPainter.Ink, ScrollBars = ScrollBars.Vertical, TabIndex = 2,
                AccessibleName = L.T("本次回复", "Reply"), Multiline = true, ReadOnly = true, Visible = false
            };
            Controls.AddRange(new Control[] { input, send, reply });
            AcceptButton = send;
            LayoutInput();
        }

        private void LayoutInput()
        {
            dismiss = new Rectangle(333, contentTop + 8, 26, 25);
            reply.Top = contentTop + 40;
            send.Top = contentTop + Height - Tail - 48;
            input.Top = send.Top + (send.Height - input.PreferredHeight) / 2;
        }

        public void BeginTyping()
        {
            Activate();
            input.Focus();
            input.Select(input.TextLength, 0);
        }

        private async void Submit()
        {
            if (request != null || string.IsNullOrWhiteSpace(input.Text)) return;
            var current = new CancellationTokenSource();
            request = current;
            send.Enabled = input.Enabled = false;
            send.Text = "…";
            ShowReply(L.T("正在等待回复…", "Waiting for a reply…"));
            try
            {
                string answer = await host.AskAsync(Side, Draft, current.Token);
                if (current.IsCancellationRequested || IsDisposed) return;
                input.Clear();
                ShowReply(answer);
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed && !current.IsCancellationRequested) ShowReply(L.T("请求已取消或超时。", "Canceled or timed out."));
            }
            catch (Exception)
            {
                // Never put provider exceptions (which can contain request details) into the bubble.
                if (!IsDisposed && !current.IsCancellationRequested) ShowReply(L.T("请求未完成，请检查连接设置。", "Request failed. Check connection settings."));
            }
            finally
            {
                request = null;
                current.Dispose();
                if (!IsDisposed)
                {
                    send.Text = L.T("发送", "Send");
                    send.Enabled = input.Enabled = true;
                    if (Visible && ContainsFocus) input.Focus();
                }
            }
        }

        internal void ShowReply(string text)
        {
            reply.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            reply.SelectionStart = 0;
            reply.Visible = true;
            Height = ExpandedHeight;
            tail = -1;
            AnchorTo(anchor);
        }

        internal static Point Place(Point head, Size size, Rectangle area, out bool below)
        {
            int x = Math.Max(area.Left, Math.Min(head.X - size.Width / 2, area.Right - size.Width));
            int under = Math.Max(area.Top, head.Y + 118);
            below = head.Y - size.Height < area.Top && under + size.Height <= area.Bottom;
            int y = below ? under : Math.Max(area.Top, Math.Min(head.Y - size.Height, area.Bottom - size.Height));
            return new Point(x, y);
        }

        public void AnchorTo(Point head)
        {
            anchor = head;
            bool below;
            Point location = Place(head, Size, Screen.FromPoint(head).WorkingArea, out below);
            int tip = Math.Max(42, Math.Min(Width - 42, head.X - location.X));
            Location = host.TestMode ? new Point(-24000, -24000) : location;
            if (tail == tip && below == (contentTop > 0)) return;
            contentTop = below ? Tail : 0;
            LayoutInput();
            tail = tip;
            if (outline != null) outline.Dispose();
            int bottom = Height - Tail;
            outline = new GraphicsPath();
            outline.AddArc(0, 0, 36, 36, 180, 90);
            outline.AddArc(Width-36, 0, 36, 36, 270, 90);
            outline.AddArc(Width-36, bottom-36, 36, 36, 0, 90);
            outline.AddLine(tail+23, bottom, tail, Height);
            outline.AddLine(tail, Height, tail-10, bottom);
            outline.AddArc(0, bottom-36, 36, 36, 90, 90);
            outline.CloseFigure();
            if (below)
            {
                using (var flip = new Matrix(1, 0, 0, -1, 0, Height)) outline.Transform(flip);
            }
            Region = new Region(outline);
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && dismiss.Contains(e.Location)) Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = dismiss.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (outline == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var paper = new SolidBrush(ArenaPainter.Paper))
            using (var accent = new SolidBrush(color))
            using (var frame = new Pen(ArenaPainter.Ink, 6))
            using (var stroke = new Pen(ArenaPainter.Ink, 2))
            {
                frame.LineJoin = LineJoin.Round;
                g.FillPath(paper, outline);
                g.DrawPath(frame, outline);
                g.FillEllipse(accent, 16, contentTop + 14, 14, 14);
                g.DrawEllipse(stroke, 16, contentTop + 14, 14, 14);
                var format = TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, Text, titleFont, new Rectangle(36, contentTop + 7, 154, 28),
                    ArenaPainter.Ink, format);
                TextRenderer.DrawText(g, host.Config.Pets[Side].Provider, bodyFont,
                    new Rectangle(191, contentTop + 7, 136, 28), Color.FromArgb(86, 87, 115), format | TextFormatFlags.Right);
                g.DrawLine(stroke, 341, contentTop + 15, 351, contentTop + 25);
                g.DrawLine(stroke, 341, contentTop + 25, 351, contentTop + 15);
                g.FillRectangle(Brushes.White, 15, send.Top, 273, send.Height);
                g.DrawRectangle(stroke, 14, send.Top - 1, 341, send.Height + 2);
                g.DrawLine(stroke, 287, send.Top, 287, send.Bottom);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (request != null) request.Cancel();
                if (outline != null) outline.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
