using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BattlePets
{
    internal sealed class ArenaPainter : IDisposable
    {
        public const int Width = 512, Height = 244;
        public static readonly Rectangle Gear = new Rectangle(239, 68, 34, 30);
        public static readonly Color Ink = RGB(0x17172d), Paper = RGB(0xfffbeb);
        public static readonly Color[] Accent = { RGB(0x65f7df), RGB(0xffba60) };
        private static readonly Color[] Shadow = { RGB(0x19bfb9), RGB(0xfa6b54) };
        private readonly DesktopHost host;
        private readonly Duel duel;
        private readonly Font label = new Font("Microsoft YaHei UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font small = new Font("Microsoft YaHei UI", 13, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font caption = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font vs = new Font("Segoe UI", 21, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
        private readonly double[] progress = { -1, -1 };
        private readonly HpMode?[] lastMode = new HpMode?[2];
        private readonly Rectangle[] hitboxes = new Rectangle[2];

        public ArenaPainter(DesktopHost owner, Duel state)
        {
            host = owner;
            duel = state;
        }

        public void Dispose()
        {
            label.Dispose();
            small.Dispose();
            caption.Dispose();
            vs.Dispose();
        }

        public int PetAt(Point point)
        {
            for (int i = 0; i < 2; i++) if (hitboxes[i].Contains(point)) return i;
            return -1;
        }

        public static Point Head(int side) { return new Point(side == 0 ? 125 : 387, 106); }
        private static Color RGB(int hex) { return Color.FromArgb(hex | unchecked((int)0xff000000)); }

        private static void Polygon(Graphics g, Color color, params int[] xy)
        {
            var points = new Point[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Point(xy[i * 2], xy[i * 2 + 1]);
            using (var brush = new SolidBrush(color)) g.FillPolygon(brush, points);
        }

        private static void Block(Graphics g, Color color, int x, int y, int width, int height)
        {
            using (var brush = new SolidBrush(color)) g.FillRectangle(brush, x, y, width, height);
        }

        private static void Type(Graphics g, string text, Font font, Color color, Rectangle bounds, StringAlignment align)
        {
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat {
                Alignment = align, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(text, font, brush, bounds, format);
        }

        private void Meter(Graphics g, int side)
        {
            bool right = side == 1;
            int? level = host.HpPercent(side);
            double value = level ?? -1;
            var pet = host.Config.Pets[side];
            double current = lastMode[side] == pet.Mode ? progress[side] : value;
            lastMode[side] = pet.Mode;
            if (current < 0 || value < 0 || Math.Abs(current - value) < .1) current = value;
            else current += (value - current) * .20;
            progress[side] = current;

            GraphicsState state = g.Save();
            if (right) { g.TranslateTransform(Width, 0); g.ScaleTransform(-1, 1); }
            Color light = Accent[side], shade = Shadow[side];
            string activity = host.Activity(side, true);
            if (activity.Length > 0)
            {
                Polygon(g, Ink, 22,62, 229,62, 216,89, 39,89, 22,73);
                Polygon(g, shade, 26,65, 225,65, 214,86, 40,86, 26,72);
                Polygon(g, RGB(0x24243d), 27,65, 223,65, 213,84, 41,84, 27,71);
            }
            Polygon(g, Color.FromArgb(95, Ink), 2,17, 13,5, 255,5, 254,72, 21,72, 2,52);
            Polygon(g, Ink, 2,13, 13,1, 255,1, 254,68, 21,68, 2,48);
            Polygon(g, light, 5,14, 14,4, 254,4, 254,65, 22,65, 5,47);
            Polygon(g, RGB(0x2d2c47), 7,15, 15,6, 254,6, 254,63, 23,63, 7,46);
            Polygon(g, light, 12, 16, 17, 10, 24, 10, 12, 23);
            Polygon(g, shade, 14, 24, 27, 10, 30, 10, 18, 24);
            g.TranslateTransform(0, 8);
            Polygon(g, Ink, 10, 37, 252, 37, 252, 55, 23, 55);
            for (int i = 0; i < 10; i++)
            {
                int x = 213 - 20 * i;
                Polygon(g, RGB(0x494963), x, 40, x+18, 40, x+10, 52, x-8, 52);
                if (value < 0)
                {
                    Polygon(g, RGB(0x68677c), x+6, 40, x+10, 40, x+2, 52, x-2, 52);
                    continue;
                }
                double amount = Math.Min(1, current / 10 - i);
                if (amount <= 0) continue;
                int fill = (int)Math.Ceiling(18 * amount);
                Polygon(g, shade, x+18-fill, 40, x+18, 40, x+10, 52, x+10-fill, 52);
                Polygon(g, light, x+18-fill, 40, x+18, 40, x+13, 48, x+13-fill, 48);
                Polygon(g, Color.FromArgb(135, Color.White), x+18-fill, 40, x+18, 40, x+17, 42, x+17-fill, 42);
            }
            g.Restore(state);
            if (activity.Length > 0)
                Type(g, activity, caption, light, new Rectangle(right ? 299 : 39, 64, 174, 20), StringAlignment.Center);
            Type(g, pet.Model, caption, RGB(0xd0d5ed), new Rectangle(right ? 294 : 31, 25, 187, 18),
                right ? StringAlignment.Far : StringAlignment.Near);
            Type(g, pet.Name, label, Paper, new Rectangle(right ? 377 : 31, 5, 104, 22),
                right ? StringAlignment.Far : StringAlignment.Near);
            Type(g, host.HpText(side), small, light, new Rectangle(right ? 294 : 135, 5, 83, 22),
                right ? StringAlignment.Near : StringAlignment.Far);
        }

        private void Controls(Graphics g, bool hoverGear)
        {
            Polygon(g, Ink, 222,23, 246,1, 267,1, 291,23, 281,49, 256,68, 232,49);
            Polygon(g, Paper, 225,24, 247,4, 266,4, 288,24, 278,48, 256,64, 235,48);
            Polygon(g, RGB(0x392849), 228,25, 248,7, 265,7, 285,25, 276,46, 256,60, 237,46);
            Polygon(g, RGB(0xec4b63), 257,7, 270,7, 254,28, 268,28, 243,60, 253,35, 243,35);
            Type(g, "VS", vs, Ink, new Rectangle(228, 12, 56, 42), StringAlignment.Center);
            Type(g, "VS", vs, Paper, new Rectangle(228, 10, 56, 42), StringAlignment.Center);
            using (var dark = new SolidBrush(Ink))
            using (var face = new SolidBrush(hoverGear ? Accent[0] : Paper))
            {
                g.FillEllipse(dark, 240, 68, 32, 30);
                g.FillEllipse(face, 243, 70, 26, 25);
                var rotation = g.Save();
                g.TranslateTransform(256, 82);
                for (int i = 0; i < 4; i++)
                {
                    g.FillRectangle(dark, -2, -9, 4, 18);
                    g.RotateTransform(45);
                }
                g.FillEllipse(dark, -7, -7, 14, 14);
                g.FillEllipse(face, -3, -3, 6, 6);
                g.Restore(rotation);
            }
        }

        private static void Spark(Graphics g, Color color, int x, int y, int size)
        {
            int q = Math.Max(1, size / 4);
            Polygon(g, color, x,y-size, x+q,y-q, x+size,y, x+q,y+q, x,y+size, x-q,y+q, x-size,y, x-q,y-q);
        }

        private void Pet(Graphics g, int side)
        {
            int sign = side == 0 ? 1 : -1;
            int home = Head(side).X;
            int x = home, foot = 221;
            double age = duel.Age, phase = duel.Time + side * .35;
            string action = "idle";
            foot -= (int)Math.Round(2 * Math.Sin(phase * 3.5));

            if (duel.State == Duel.Phase.Greeting)
            {
                double hop = Math.Max(0, Math.Min(1, Math.Min(age, 3.6 - age)));
                x += sign * (int)(68 * (1 - Math.Cos(hop * Math.PI)) / 2);
                foot -= (int)(17 * Math.Abs(Math.Sin(5 * age)) * hop);
            }
            else if (duel.State == Duel.Phase.Volley)
            {
                if (side == duel.Attacker && age < 1)
                {
                    action = "attack";
                    phase = age;
                    x += sign * (int)(21 * Math.Sin(Math.PI * age) * (age < .5 ? 2 * age - .25 : .75));
                }
                else if (side != duel.Attacker && age >= Duel.ImpactTime && age < Duel.ImpactTime + .37)
                {
                    phase = age - Duel.ImpactTime;
                    double t = phase / .37;
                    action = "hurt";
                    x -= sign * (int)(23 * Math.Sin(Math.PI * t));
                    foot -= (int)(54 * t * (1 - t));
                }
            }
            else if (duel.State == Duel.Phase.Knockout)
            {
                if (side == duel.Attacker) foot -= (int)(Math.Abs(Math.Sin(age * 5)) * 19);
                else { action = "down"; phase = age; }
            }
            int radius = 46 - (221 - foot) / 3;
            using (var shadow = new SolidBrush(Color.FromArgb(90, Ink)))
                g.FillEllipse(shadow, x-radius, 212, radius*2, 14);
            hitboxes[side] = new Rectangle(x - 56, foot - 112, 112, 112);
            var tform = g.Save();
            g.TranslateTransform(x, foot);
            g.ScaleTransform(sign, 1);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(host.Art[side].Frame(action, phase), -56, -112, 112, 112);
            g.Restore(tform);
        }

        private void Effects(Graphics g)
        {
            double age = duel.Age;
            int side = duel.Attacker;
            int x = Head(side).X, sign = side == 0 ? 1 : -1;
            int target = Head(1 - side).X;
            Color glow = Accent[side];
            if (duel.State == Duel.Phase.Greeting)
            {
                int size = (int)(13 * Math.Min(1, Math.Min(age, 3.6 - age)));
                Spark(g, Ink, 256, 141, size + 3);
                Spark(g, Paper, 256, 141, size);
                return;
            }
            if (duel.State == Duel.Phase.Knockout)
            {
                for (int i = 0; i < 5; i++)
                {
                    double angle = age * 4 + i * 1.257;
                    Spark(g, i%2 == 0 ? Accent[1] : Paper, target + (int)(39 * Math.Cos(angle)),
                        141 + (int)(7 * Math.Sin(angle)), 7);
                }
                return;
            }
            if (duel.State != Duel.Phase.Volley) return;
            if (age < Duel.ImpactTime)
            {
                double t = Math.Max(0, (age - Duel.ReleaseTime) / (Duel.ImpactTime - Duel.ReleaseTime));
                int start = x + sign * 65;
                int px = start + (int)((target - start) * t);
                int py = 168 - (int)(22 * 4 * t * (1 - t));
                int r = Math.Min(14, (int)(age * 30));
                if (t > 0)
                {
                    for (int i = 1; i < 6; i++)
                    {
                        int tail = Math.Min(15 * i, Math.Abs(px - start));
                        int cy = py + (int)(5 * Math.Sin(24 * age + i));
                        Spark(g, Shadow[side], px - sign * tail, cy, 12 - i * 2);
                    }
                }
                Spark(g, Ink, px, py, r + 4);
                Spark(g, glow, px, py, r + 1);
                Spark(g, Paper, px, py, r / 2);
            }
            else if (age < Duel.ImpactTime + .35)
            {
                double t = (age - Duel.ImpactTime) / .35;
                int r = (int)(26 + 42 * t);
                for (int i = 0; i < 10; i++)
                {
                    double a = i * .628 + .15;
                    Spark(g, i % 2 == 0 ? glow : Paper, target + (int)(Math.Cos(a) * r),
                        166 + (int)(Math.Sin(a) * r * .77 + 15 * t * t), (int)(12 * (1 - t)));
                }
                Spark(g, glow, target, 166, (int)(51 * (1 - t)));
                Spark(g, Paper, target, 166, (int)(32 * (1 - t)));
            }
        }

        private void Badge(Graphics g, int x, int y, string text, Color fill)
        {
            int w = Math.Max(25, (int)g.MeasureString(text, small).Width / 2 + 8);
            Polygon(g, Ink, x-w-2,y-8, x-w+3,y-14, x+w+2,y-14, x+w+2,y+8, x+w-3,y+14, x-w-2,y+14);
            Polygon(g, fill, x-w,y-7, x-w+4,y-12, x+w,y-12, x+w,y+7, x+w-4,y+12, x-w,y+12);
            Type(g, text, small, Ink, new Rectangle(x-w, y-12, 2*w, 24), StringAlignment.Center);
        }

        public void Draw(Graphics g, int hovered, bool gear)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Meter(g, 0);
            Meter(g, 1);
            Controls(g, gear);
            Pet(g, 0);
            Pet(g, 1);
            Effects(g);
            if (gear) Badge(g, 308, 83, L.T("设置", "Settings"), Paper);
            if (hovered >= 0) Badge(g, Head(hovered).X, 102, L.T("单击提问", "Click to ask"), Accent[hovered]);
            string status = null;
            if (duel.Paused) status = L.T("已暂停", "Paused");
            else if (duel.State == Duel.Phase.Knockout) status = "K.O.";
            else if (duel.State == Duel.Phase.Draw) status = L.T("平手", "Draw");
            else if (duel.Boost > 1) status = duel.Boost.ToString("0.#") + L.T("× 加速", "× Boost");
            if (status != null) Badge(g, Width / 2, 217, status, Accent[1]);
        }
    }
}
