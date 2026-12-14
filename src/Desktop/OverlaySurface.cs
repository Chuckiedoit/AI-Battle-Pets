using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BattlePets
{
    // A single reusable premultiplied-alpha surface keeps soft shadows and transparent
    // pixels intact. Windows passes clicks through pixels with zero alpha.
    internal sealed class OverlaySurface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public int size, width, height;
            public short planes, bits;
            public int compression, length, widthPpm, heightPpm, used, important;
        }

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr source);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader info, uint usage,
            out IntPtr pixels, IntPtr map, uint offset);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr target, ref Point location, ref Size size,
            IntPtr source, ref Point origin, uint color, ref uint blend, uint flags);

        private IntPtr dc, buffer, previous;
        private Bitmap bitmap;
        public Graphics Canvas { get; private set; }

        public OverlaySurface(int width, int height)
        {
            try
            {
                dc = CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero) throw new Win32Exception();
                var header = new BitmapHeader
                {
                    size = Marshal.SizeOf(typeof(BitmapHeader)), width = width, height = -height,
                    planes = 1, bits = 32
                };
                IntPtr pixels;
                buffer = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
                if (buffer == IntPtr.Zero || pixels == IntPtr.Zero) throw new Win32Exception();
                previous = SelectObject(dc, buffer);
                if (previous == IntPtr.Zero) throw new Win32Exception();
                bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, pixels);
                Canvas = Graphics.FromImage(bitmap);
            }
            catch { Dispose(); throw; }
        }

        public void Present(IntPtr handle, Point location)
        {
            Canvas.Flush();
            var origin = Point.Empty;
            var size = bitmap.Size;
            // AC_SRC_OVER, no flags, full opacity and per-pixel alpha.
            uint blend = 0x01ff0000;
            if (!UpdateLayeredWindow(handle, IntPtr.Zero, ref location, ref size, dc, ref origin, 0, ref blend, 2))
                throw new Win32Exception();
        }

        public void Dispose()
        {
            if (Canvas != null) Canvas.Dispose();
            if (bitmap != null) bitmap.Dispose();
            Canvas = null;
            bitmap = null;
            if (previous != IntPtr.Zero) SelectObject(dc, previous);
            if (buffer != IntPtr.Zero) DeleteObject(buffer);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            previous = buffer = dc = IntPtr.Zero;
        }
    }
}
