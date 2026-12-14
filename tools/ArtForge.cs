// Original keyframes and synthesized one-shot sounds for AI Battle Pets.
// Build separately from the app with the .NET Framework compiler, see docs/ART.md.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

internal static class ArtForge
{
    const int N = 56;
    const int Ink = 0x17203A, White = 0xFFFDEC;
    static int[,] canvas, layer;
    static int originX, originY, sign;

    // A component gets its own one-pixel keyline before compositing.
    static void Begin(int x, int y, bool mirror = false)
    {
        layer = new int[N, N];
        originX = x;
        originY = y;
        sign = mirror ? -1 : 1;
    }

    static void End(int outline = Ink)
    {
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            if (layer[x,y] != 0) canvas[x,y] = layer[x,y];
            else if (outline != 0 &&
                ((x > 0 && layer[x - 1,y] != 0) || (x + 1 < N && layer[x + 1,y] != 0)
                || (y > 0 && layer[x,y - 1] != 0) || (y + 1 < N && layer[x,y + 1] != 0)))
                canvas[x,y] = outline;
        }
    }

    static void Dot(int c, int x, int y)
    {
        x = originX + sign * x;
        y += originY;
        if (x >= 0 && x < N && y >= 0 && y < N) layer[x,y] = c;
    }

    static void Box(int c, int x, int y, int w, int h)
    {
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++) Dot(c, x + i, y + j);
    }

    static void Oval(int c, int x, int y, int w, int h)
    {
        for (int j = 0; j < h; j++)
        for (int i = 0; i < w; i++)
        {
            double u = (2.0 * i + 1 - w) / w, v = (2.0 * j + 1 - h) / h;
            if (u * u + v * v <= 1) Dot(c, x + i, y + j);
        }
    }

    static void Stroke(int c, params int[] p)
    {
        for (int k = 0; k + 3 < p.Length; k += 2)
        {
            int x = p[k], y = p[k + 1];
            int dx = p[k + 2] - x, dy = p[k + 3] - y;
            int steps = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
            for (int i = 0; i <= steps; i++)
                Dot(c, x + (int)Math.Round((double)i * dx / steps), y + (int)Math.Round((double)i * dy / steps));
        }
    }

    static void Shape(int c, params int[] p)
    {
        int minX = N, minY = N, maxX = -N, maxY = -N;
        for (int k = 0; k < p.Length; k += 2)
        {
            minX = Math.Min(minX, p[k]);
            minY = Math.Min(minY, p[k + 1]);
            maxX = Math.Max(maxX, p[k]);
            maxY = Math.Max(maxY, p[k + 1]);
        }
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                if ((p[i + 1] > y) != (p[j + 1] > y) &&
                    x < (p[j] - p[i]) * (double)(y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
                    inside = !inside;
            if (inside) Dot(c, x, y);
        }
        Stroke(c, p);
        Stroke(c, p[p.Length - 2], p[p.Length - 1], p[0], p[1]);
    }

    static void Glint(int x, int y, int color, int r)
    {
        Box(color, x - r, y, 2 * r + 1, 1);
        Box(color, x, y - r - 1, 1, 2 * r + 3);
        if (r > 1) Box(color, x - 1, y - 1, 3, 3);
        Dot(White, x, y);
    }

    const int Deep = 0x204370, Blue = 0x277399, Lake = 0x159DAF;
    const int Mint = 0x28D7C1, Sky = 0x8EF9DC, Ice = 0xD4FFF0;
    const int Brass = 0xB26447, Apricot = 0xF39D4D, Gold = 0xFFDA62;

    static void Ribbon(int x, int y, int wave, bool flip, bool casting, bool limp)
    {
        Begin(x, y, flip);
        if (casting)
        {
            Shape(Blue, 0,0, 6,1, 10,-2, 14,-7, 14,-2, 17,-3, 14,3, 10,5, 4,6, 0,4);
            Shape(Mint, 0,0, 6,1, 10,-2, 14,-7, 13,0, 16,-2, 13,2, 10,3, 4,4, 0,3);
            Stroke(Ice, 7,1, 10,-1, 13,-5);
        }
        else if (limp)
        {
            Shape(Blue, 0,0, 8,4, 15,5, 12,7, 4,7, 0,5);
            Shape(Mint, 0,0, 8,4, 15,5, 7,5, 0,3);
        }
        else
        {
            Shape(Blue, 0,0, 5,1, 8,6+wave, 13,7+wave, 16,6+wave, 14,10+wave,
                11,11+wave, 7,10+wave, 2,6, 0,5);
            Shape(Mint, 0,0, 5,1, 8,6+wave, 13,7+wave, 16,6+wave, 13,9+wave,
                9,9+wave, 4,6, 0,3);
            Stroke(Sky, 8,7+wave, 12,8+wave, 15,7+wave);
            Dot(Ice, 12,8+wave);
        }
        End();
    }

    static void Tidebell(string action, int f)
    {
        bool down = action == "down", hurt = action == "hurt", fire = action == "attack";
        bool cast = fire && (f == 4 || f == 5);
        int[] bob = { 0, -1, -2, -2, -1, 0, 1, 1 };
        int[] wave = { -1, -1, 0, 1, 1, 1, 0, -1 };
        int dx = fire ? new[] { 0,-2,-3,-4,2,2,0,0 }[f] : hurt ? new[] { -2,-3,-1 }[f] : 0;
        int dy = down ? 8 : hurt ? -2 + f : fire ? new[] { 0,1,2,2,-2,-2,-1,0 }[f] : bob[f];
        int sway = wave[f];
        int stem = Math.Max(-1-dy, down ? 2 : fire ? -1 : sway);

        Ribbon(Math.Max(hurt ? 19 : 18, dx + 19), dy + 33, sway, true, hurt, down);
        Ribbon(Math.Min(36, dx + 36), dy + 33, -sway, false, cast || hurt, down);

        // Suspended clapper. The pendulum lags behind the crown.
        Begin(dx, dy);
        int px = down ? 30 : cast ? 24 : 28 + wave[(f + 6) % 8] * 2;
        int py = down ? 40 : 44;
        Shape(Deep, 25,34, 31,34, px+1,py, px-1,py);
        Oval(Brass, px-4,py-4,9,9);
        Oval(Apricot, px-4,py-4,8,8);
        Oval(Gold, px-3,py-4,7,7);
        Oval(White, px-2,py-3,3,3);
        Box(White, px+2,py,1,2);
        End();

        // Two streaming fins and a gold binding.
        Begin(dx, dy);
        Shape(Lake, 24,14, 15,12+stem, 11,9+stem, 10,5+stem, 16,5+stem, 22,8+stem, 26,13);
        Shape(Mint, 22,10, 17,10+stem, 12,7+stem, 10,5+stem, 16,5+stem);
        Stroke(Ice, 11,5+stem, 15,5+stem, 19,7+stem);
        Shape(Lake, 24,12, 24,7, 27,4+stem, 32,3+stem, 32,6+stem, 30,10, 27,13);
        Shape(Mint, 25,10, 26,6+stem, 29,4+stem, 32,3+stem, 31,6+stem, 27,9);
        Stroke(Ice, 28,5+stem, 31,4+stem);
        Oval(Brass, 21,10,10,6);
        Oval(Gold, 22,10,8,4);
        Box(White, 24,10,3,1);
        End();

        // Bell dome with sliding highlights and scalloped blue enamel rim.
        Begin(dx, dy);
        Shape(Deep, 10,31, 13,27, 14,21, 17,17, 22,14, 26,13, 32,13, 38,15,
            42,19, 44,25, 44,28, 47,32, 46,35, 39,37, 20,37, 11,35);
        Shape(Lake, 11,31, 14,27, 15,21, 18,17, 23,14, 26,13, 32,13, 38,15,
            42,19, 43,25, 44,28, 46,31, 42,33, 16,33);
        Shape(Mint, 16,25, 16,21, 18,17, 23,14, 26,13, 32,13, 38,15, 42,19,
            43,25, 42,28, 36,21, 25,21, 19,24);
        Shape(Sky, 17,22, 19,17, 24,14, 32,13, 37,15, 27,15, 22,17);
        Box(Ice, 22+sway,16,4,1);
        Box(Ice, 20+sway,17,3,2);
        Box(White, 21+sway,17,2,1);
        Box(Sky, 17,21,2,2);
        Dot(White, 17,21);

        // Midnight glass face with split light reflections.
        Shape(Blue, 19,28, 20,24, 24,20, 29,19, 37,19, 41,21, 43,25, 43,31,
            39,33, 23,33, 19,31);
        Shape(Ink, 20,27, 22,23, 27,20, 37,20, 41,22, 42,26, 42,31,
            37,33, 24,33, 20,31);
        Stroke(Deep, 22,27, 23,24, 27,22, 31,22);
        Box(Deep, 39,23,2,2);
        Box(0xF38A96, 22,29,3,1);
        Box(0xF38A96, 39,29,3,1);
        if (down || (!fire && !hurt && f == 6))
        {
            Stroke(Sky, 25,27, 26,28, 29,28);
            Stroke(Sky, 36,28, 38,28, 39,27);
        }
        else if (hurt)
        {
            Stroke(Ice, 26,24, 29,27, 26,29);
            Stroke(Ice, 38,24, 35,27, 38,29);
        }
        else
        {
            Oval(Sky, 26,24,4,6);
            Oval(Sky, 36,24,3,6);
            Box(White, 27,24,2,4);
            Box(White, 37,24,1,4);
            Box(Mint, 27,29,2,1);
            Dot(Mint,37,29);
            if (fire)
            {
                Shape(Ink, 25,23, 30,23, 30,26);
                Shape(Ink, 35,26, 35,23, 39,23);
            }
        }
        if (cast || hurt) Oval(Apricot, 31,28,3,4);
        else if (!down) Stroke(White, 31,29, 32,30, 33,30, 34,29);
        else Box(Sky, 31,30,3,1);

        // Diamond crest.
        Shape(Deep, 29,18, 32,14, 35,18, 32,22);
        Shape(cast ? White : Gold, 30,18, 32,15, 34,18, 32,21);
        Dot(White, 32,17);
        Box(Apricot, 32,19,1,2);

        Stroke(Blue, 11,31, 15,32, 18,31, 21,32, 25,32, 28,33, 37,33, 43,31, 46,31);
        Stroke(Mint, 11,32, 15,33, 18,32, 21,33, 25,33, 28,34, 37,34, 43,32, 46,32);
        Stroke(Sky, 12,33, 17,34, 20,33, 24,34, 28,35, 36,35, 43,33, 45,33);
        Box(Ice, 16,33,2,1);
        Box(Ice, 25,34,3,1);
        End();

        Begin(0,0);
        if (down) Glint(44 + f, 19 - f, Gold, 1);
        else if (cast) Glint(50,18 + f, Sky, 2);
        else if (hurt) Glint(9 + f,18 - 2*f, Gold, 2);
        else
        {
            Glint(8,23 - f, Sky, f == 3 || f == 4 ? 2 : 1);
            if (f > 2) Dot(Ice, 6,27-f);
        }
        End(Deep);
    }

    const int Plum = 0x542846, Clay = 0x9F3946, Brick = 0xDF5045;
    const int Terra = 0xFF773F, Peach = 0xFFA84C, Sand = 0xFFDB80, Cream = 0xFFF1BD;

    static void Pincer(int x, int y, bool flipped, bool open)
    {
        Begin(x, y, flipped);
        int t = open ? -2 : 0;
        Shape(Clay, 0,4, 2,1+t, 7,t, 6,3, 8,7, 11,4, 13,4, 13,11, 10,14, 5,15, 1,12, 0,9);
        Shape(Brick, 0,4, 2,1+t, 7,t, 6,3, 8,7, 11,4, 13,4, 12,10, 8,13, 4,12, 1,10);
        Shape(Terra, 0,4, 2,1+t, 7,t, 6,3, 8,7, 9,8, 5,10, 1,9);
        Shape(Peach, 1,4, 2,1+t, 7,t, 4,3, 3,6, 1,7);
        Stroke(Cream, 2,4, 3,2+t, 5,1+t);
        Stroke(Plum, 7,8, 9,8, 12,6);
        Stroke(Peach, 9,7, 11,4, 13,4);
        Stroke(Sand, 1,8, 2,9, 4,9);
        Box(Clay, 5,13,4,1);
        End();
    }

    static void Feet(int x, int y, bool raised)
    {
        Begin(x,y);
        int d = raised ? -1 : 0;
        Shape(Plum, 16,35, 22,35, 16,46, 12,48+d, 8,48+d, 10,42+d);
        Shape(Brick, 16,36, 20,36, 14,46+d, 9,47+d, 11,42+d);
        Shape(Terra, 11,42+d, 14,41+d, 10,46+d);
        Shape(Plum, 35,37, 41,37, 46,43-d, 47,48-d, 43,48-d, 38,46-d);
        Shape(Brick, 39,38, 44,42-d, 46,47-d, 42,46-d, 38,41);
        Stroke(Terra, 43,42-d, 45,46-d);
        Shape(Plum, 21,38, 26,41, 23,49, 18,50, 17,47);
        Shape(Brick, 20,43, 23,43, 22,48, 18,49);
        Stroke(Peach, 19,46, 18,48);
        Shape(Plum, 30,41, 34,39, 39,48, 38,50, 33,49);
        Shape(Brick, 33,43, 36,43, 38,49, 34,48);
        Stroke(Peach, 36,45, 37,48);
        End();
    }

    static void Kilnkin(string action, int f)
    {
        bool down = action == "down", hurt = action == "hurt", fire = action == "attack";
        bool cast = fire && (f == 4 || f == 5);
        int[] bob = { 0,-1,-1,0,0,1,1,0 };
        int dx = fire ? new[] { 0,-1,-2,-2,1,1,1,0 }[f] : hurt ? new[] { -1,-2,-1 }[f] : 0;
        int dy = down ? 6 : hurt ? -2 + f : fire ? new[] { 0,1,2,2,-3,-2,-1,0 }[f] : bob[f];
        int hand = down ? 9 : hurt ? -5 : fire ? new[] { 0,-2,-4,-5,2,3,2,0 }[f] : bob[(f + 6) % 8];

        Feet(dx, cast || hurt ? dy : 0, f > 3);
        Begin(dx, dy);
        Shape(Plum, 7,27, 16,30, 18,39, 14,40, 8,36);
        Shape(Brick, 8,31, 11,31, 15,36, 14,38, 9,35);
        Shape(Plum, 36,35, 48,25, 48,36, 41,40);
        Shape(Brick, 42,33, 47,29, 47,35, 44,37);
        End();

        // Offset chimney with a warm enamel lip.
        Begin(dx, dy);
        Shape(Clay, 12,11, 22,10, 26,20, 15,23);
        Shape(Terra, 13,11, 20,11, 21,18, 15,21);
        Stroke(Plum, 14,15, 23,13);
        Stroke(Brick, 14,16, 22,14);
        Stroke(Peach, 16,17, 17,20);
        Shape(Clay, 10,10, 12,9, 21,7, 23,8, 24,12, 12,14);
        Shape(Terra, 10,10, 12,9, 21,7, 23,8, 22,11, 12,13);
        Stroke(Peach, 11,11, 20,9, 22,9);
        Stroke(Plum, 12,10, 20,8, 21,8);
        Stroke(Cream, 13,11, 17,10);
        End();
        Begin(dx, dy);
        if (cast)
        {
            Glint(10,9,Gold,2);
            Glint(30,12,Gold,1);
        }
        else
        {
            int u = f % 4;
            int py = Math.Max(4-dy, down ? 5-u : 6-u);
            int px = 15 - u - (f > 3 ? 2 : 0);
            Oval(Peach,px-2,py-1,5,3);
            Oval(Cream,px-2,py-2,4,3);
            if (u < 3) Oval(Sand,px-6,Math.Max(2-dy,py-3),2,2);
        }
        End(Plum);

        // Firebox shell with an asymmetric arched, warm porcelain face.
        Begin(dx, dy);
        Shape(Plum, 12,29, 15,22, 21,18, 26,16, 35,16, 40,19,
            44,25, 45,31, 43,38, 37,42, 29,44, 22,43, 16,40, 13,36);
        Shape(Clay, 12,29, 15,22, 21,18, 26,16, 35,16, 40,19, 44,25,
            44,33, 40,39, 32,42, 24,42, 17,39, 13,35);
        Shape(Brick, 12,29, 15,22, 21,18, 26,16, 35,16, 40,19,
            44,25, 44,32, 39,38, 31,40, 23,39, 15,35);
        Shape(Terra, 14,25, 18,21, 24,17, 28,16, 35,16, 40,19, 44,25,
            43,32, 36,37, 27,39, 20,35, 17,28);
        Shape(Peach, 16,25, 18,21, 24,17, 28,16, 35,16, 40,19, 34,18,
            28,18, 22,21, 19,25);
        Stroke(Cream, 19,22, 22,19, 27,17, 29,17);
        Dot(White, 23,19);
        Box(Peach, 16,26,2,2);

        // Dotted decorative band on the left side of the shell.
        Stroke(Clay, 14,30, 18,31, 20,35, 23,38);
        Stroke(Peach, 14,31, 17,32, 19,35, 22,38);
        Dot(Sand, 16,33);
        Dot(Plum, 19,37);
        Dot(Peach, 21,37);

        Shape(Clay, 20,26, 24,22, 29,21, 32,22, 37,20, 41,21, 44,25, 44,32,
            41,37, 36,39, 27,39, 22,36, 20,32);
        Shape(Sand, 21,26, 25,22, 29,22, 32,24, 37,21, 41,22, 44,26, 44,32,
            40,36, 35,38, 28,38, 23,35, 21,32);
        Shape(Cream, 21,26, 25,22, 29,22, 32,24, 37,21, 41,22, 44,26, 43,31,
            37,33, 27,33, 22,31);
        originX--;
        Box(Terra, 23,31,3,1);
        Box(Terra, 40,31,3,1);
        if (down || (!hurt && !fire && f == 3))
        {
            Stroke(Plum, 25,28, 26,29, 29,29, 30,28);
            Stroke(Plum, 35,28, 36,29, 38,29, 39,28);
        }
        else if (hurt)
        {
            Stroke(Plum, 26,25, 29,28, 26,30);
            Stroke(Plum, 38,25, 35,28, 38,30);
        }
        else
        {
            Oval(Ink, 26,25,4,6);
            Oval(Ink, 35,25,4,6);
            Box(White, 27,26,2,2);
            Box(White, 36,26,2,2);
            Box(Clay, 27,29,2,1);
            Box(Clay, 36,29,2,1);
            if (fire)
            {
                Stroke(Plum, 25,24, 30,26);
                Stroke(Plum, 35,26, 39,24);
            }
        }
        if (down) Box(Plum, 31,34,4,1);
        else if (hurt) Oval(Plum, 31,32,4,4);
        else
        {
            Shape(Plum, 28,32, 32,33, 37,32, 36,35, 34,36, 31,36, 29,35);
            Box(cast ? White : Apricot, 30,34,5,2);
            Box(Plum, 31,34,1,2);
            Box(Plum, 34,34,1,2);
            Box(cast ? Gold : Terra, 32,35,2,1);
        }
        End();
        Pincer(4+dx,22+hand,false,fire || hurt);
        Pincer(Math.Min(53,53+dx),down ? 32 : cast ? 14 : hurt ? 17 : 22-hand,true,cast || hurt);
        Begin(dx, dy);
        if (down) Glint(38 + f,8 - f, Sand, 1);
        if (hurt) Glint(36 + f,10 - f, Gold, 2);
        if (cast) Glint(48,12,Gold,2);
        End(Plum);
    }

    static readonly string[] Actions = { "idle", "attack", "hurt", "down" };
    static readonly int[] Counts = { 8, 8, 3, 4 };

    static void Render(string id, string action, int f)
    {
        canvas = new int[N,N];
        if (id == "tidebell") Tidebell(action, f);
        else Kilnkin(action, f);
    }

    static Color Pixel(int x, int y)
    {
        int c = canvas[x,y];
        return c == 0 ? Color.FromArgb(0) : Color.FromArgb(255,c >> 16,(c >> 8) & 255,c & 255);
    }

    // Linear frequency sweep, a short attack, and an exponentially damped decay.
    static double Tone(double t, double from, double to, double damping)
    {
        if (t < 0) return 0;
        return Math.Min(1, t * 500) * Math.Exp(-t * damping) *
            Math.Sin(2 * Math.PI * (from * t + (to - from) * t * t * 2));
    }

    static void Chime(string file, bool water)
    {
        const int rate = 22050, samples = rate / 4;
        using (var writer = new BinaryWriter(File.Create(file)))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(samples * 2);
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)rate;
                double s = water
                    ? Tone(t,720,435,23) + 0.62 * Tone(t-0.043,1100,1540,24) + 0.31 * Tone(t,250,195,36)
                    : Tone(t,192,51,27) + 0.69 * Tone(t,383,70,35) + 0.57 * Tone(t-0.035,629,212,41);
                writer.Write((short)Math.Round(s * 8200 * Math.Min(1,(samples - 1 - i) / 190.0)));
            }
        }
    }

    static void Export(string root, string id, string name)
    {
        string folder = Path.Combine(root,id);
        Directory.CreateDirectory(folder);
        var manifest = new StringBuilder();
        manifest.Append("{\n  \"id\": \"" + id + "\",\n  \"name\": \"" + name + "\",\n");
        manifest.Append("  \"author\": \"AI Battle Pets project\",\n");
        manifest.Append("  \"license\": \"Pending rights review\",\n");
        for (int a = 0; a < Actions.Length; a++)
        {
            string action = Actions[a];
            manifest.Append("  \"" + action + "\": [");
            for (int f = 0; f < Counts[a]; f++)
            {
                string filename = action + (f + 1).ToString(CultureInfo.InvariantCulture) + ".png";
                manifest.Append((f == 0 ? "" : ", ") + "\"" + filename + "\"");
                Render(id, action, f);
                using (var bitmap = new Bitmap(N,N,PixelFormat.Format32bppArgb))
                {
                    for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++) bitmap.SetPixel(x,y,Pixel(x,y));
                    bitmap.Save(Path.Combine(folder,filename), ImageFormat.Png);
                }
            }
            manifest.Append("],\n");
        }
        manifest.Append("  \"fps\": 8,\n  \"sound\": \"hit.wav\"\n}\n");
        File.WriteAllText(Path.Combine(folder,"pet.json"),manifest.ToString(),new UTF8Encoding(false));
        Chime(Path.Combine(folder,"hit.wav"),id == "tidebell");
    }

    // Review sheet. Each row shows consecutive poses on a neutral background.
    static void Preview(string file, string id)
    {
        const int k = 3;
        using (var sheet = new Bitmap(N * 8 * k, N * 4 * k, PixelFormat.Format32bppArgb))
        {
            using (var gfx = Graphics.FromImage(sheet)) gfx.Clear(Color.FromArgb(222,227,239));
            for (int a = 0; a < Actions.Length; a++)
            for (int f = 0; f < Counts[a]; f++)
            {
                Render(id,Actions[a],f);
                for (int y = 0; y < N * k; y++)
                for (int x = 0; x < N * k; x++)
                {
                    if (canvas[x/k,y/k] != 0)
                        sheet.SetPixel(N*k*f+x,N*k*a+y,Pixel(x/k,y/k));
                }
            }
            sheet.Save(file, ImageFormat.Png);
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length != 1 && args.Length != 2)
        {
            Console.Error.WriteLine("ArtForge.exe OUTPUT_DIRECTORY [PREVIEW_DIRECTORY]");
            return 2;
        }
        Export(args[0],"tidebell","Tidebell");
        Export(args[0],"kilnkin","Kilnkin");
        if (args.Length == 2)
        {
            Directory.CreateDirectory(args[1]);
            Preview(Path.Combine(args[1],"tidebell.png"),"tidebell");
            Preview(Path.Combine(args[1],"kilnkin.png"),"kilnkin");
        }
        return 0;
    }
}
