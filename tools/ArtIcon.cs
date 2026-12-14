// Hand-plotted Tidebell badge. Build separately, see docs/ART.md.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

internal static class ArtIcon
{
    static readonly string[] Badge = {
        "..####....####..",
        "..#WMM#..#WMM#..",
        "..#TMMM##MMMT#..",
        "...##TTTTTT##...",
        "....##OOOO##....",
        "...#WWMMMMMM#...",
        "..#WMMMOGOMMT#..",
        "..#MM###O###T#..",
        ".#TM#WW##WW##T#.",
        ".#TM#WW##WW##T#.",
        "#MT##MM##MM##TT#",
        "#MT##########TT#",
        ".#TMMWWWWMMMTT#.",
        "..####OGG#####..",
        ".....#OGG#......",
        "......###......."
    };

    static int ColorAt(int x, int y, int size)
    {
        char mark = Badge[(2*y+1)*8/size][(2*x+1)*8/size];
        switch (mark)
        {
            case '.': return 0;
            case '#': return 0x17203A;
            case 'W': return 0xECFFF2;
            case 'M': return 0x2DE5CC;
            case 'T': return 0x1094AC;
            case 'O': return 0xFF7953;
            case 'G': return 0xFFDA62;
            default: throw new FormatException();
        }
    }

    // Windows DIB icon: BGRA raster and a padded, one-bit transparency mask.
    static byte[] IconEntry(int size)
    {
        if (size == 256)
        {
            using (var stream = new MemoryStream())
            using (var png = new Bitmap(size,size,PixelFormat.Format32bppArgb))
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int c = ColorAt(x,y,size);
                    if (c != 0) png.SetPixel(x,y,Color.FromArgb(255,c >> 16,(c >> 8) & 255,c & 255));
                }
                png.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }
        int stride = ((size + 31) / 32) * 4;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(0);
            writer.Write(size * (4 * size + stride));
            writer.Write(new byte[16]);
            for (int y = size - 1; y >= 0; y--)
            for (int x = 0; x < size; x++)
            {
                int c = ColorAt(x,y,size);
                writer.Write(c == 0 ? 0 : c | unchecked((int)0xFF000000));
            }
            for (int y = size - 1; y >= 0; y--)
            {
                var row = new byte[stride];
                for (int x = 0; x < size; x++)
                    if (ColorAt(x,y,size) == 0) row[x/8] |= (byte)(128 >> (x%8));
                writer.Write(row);
            }
            return stream.ToArray();
        }
    }

    static void WriteIcon(string path)
    {
        int[] sizes = { 16, 32, 48, 64, 128, 256 };
        byte[][] entries = Array.ConvertAll(sizes, IconEntry);
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i] == 256 ? 0 : sizes[i];
                writer.Write((byte)size);
                writer.Write((byte)size);
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(entries[i].Length);
                writer.Write(offset);
                offset += entries[i].Length;
            }
            foreach (var entry in entries) writer.Write(entry);
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length < 1 || args.Length > 2)
        {
            Console.Error.WriteLine("ArtIcon.exe OUTPUT_ICO [PREVIEW_PNG]");
            return 2;
        }
        foreach (string row in Badge) if (row.Length != 16) throw new FormatException(row);
        WriteIcon(args[0]);
        if (args.Length == 2)
        {
            using (var preview = new Bitmap(410,300,PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(preview))
            {
                g.Clear(Color.FromArgb(236,241,255));
                g.FillRectangle(Brushes.MidnightBlue,300,0,110,300);
                using (var icon = new Icon(args[0],128,128)) g.DrawIcon(icon,new Rectangle(22,22,256,256));
                int top = 20;
                foreach (int size in new[] { 16,32,48,64 })
                {
                    using (var icon = new Icon(args[0],size,size))
                        g.DrawIconUnstretched(icon,new Rectangle(355 - size/2,top,size,size));
                    top += size + 25;
                }
                preview.Save(args[1], ImageFormat.Png);
            }
        }
        return 0;
    }
}
