// Draws the Docklet app icon and writes a multi-size .ico (and a 512 px PNG for the README).
// Build and run with tools\make-icon.ps1. The drawing is in a 256-unit square and scaled per size.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class IconGen
{
    private static Color Hex(string h)
    {
        return (Color)ColorConverter.ConvertFromString(h);
    }

    private static LinearGradientBrush Gradient(Point a, Point b, params object[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = a, EndPoint = b };
        for (int i = 0; i < stops.Length; i += 2)
            brush.GradientStops.Add(new GradientStop(Hex((string)stops[i]), (double)stops[i + 1]));
        brush.Freeze();
        return brush;
    }

    private static void Tile(DrawingContext dc, Rect r, double radius, Brush fill, bool small)
    {
        // Soft shadow under the tile, then the tile and a thin top sheen.
        if (!small)
        {
            for (int i = 3; i >= 1; i--)
            {
                var sr = new Rect(r.X - i * 0.5, r.Y + 3 + i, r.Width + i, r.Height);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(22 + 10 * (3 - i)), 20, 10, 40)), null, sr, radius + i, radius + i);
            }
        }
        dc.DrawRoundedRectangle(fill, null, r, radius, radius);
        if (!small)
        {
            var sheen = Gradient(new Point(0, 0), new Point(0, 1), "#66FFFFFF", 0.0, "#00FFFFFF", 0.55);
            dc.DrawRoundedRectangle(sheen, null, new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height * 0.55), radius - 2, radius - 2);
        }
    }

    private static BitmapSource Render(int size)
    {
        bool small = size <= 32;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            // "Magnify wave": a violet squircle with a row of white tiles growing toward the one under the pointer.
            var bg = Gradient(new Point(0, 0), new Point(1, 1), "#6D5DFC", 0.0, "#C44DF5", 1.0);
            double inset = small ? 6 : 10;
            var outer = new Rect(inset, inset, 256 - inset * 2, 256 - inset * 2);
            dc.DrawRoundedRectangle(bg, null, outer, 56, 56);
            if (!small)
            {
                var glow = new RadialGradientBrush(Hex("#2EFFFFFF"), Hex("#00FFFFFF")) { Center = new Point(0.3, 0.12), GradientOrigin = new Point(0.3, 0.12), RadiusX = 0.8, RadiusY = 0.55 };
                glow.Freeze();
                dc.DrawRoundedRectangle(glow, null, outer, 56, 56);
            }

            Func<byte, Brush> white = a => new SolidColorBrush(Color.FromArgb(a, 255, 255, 255));
            if (small)
            {
                // Tiny sizes keep three bold tiles and the shelf so the shape still reads at 16 px.
                dc.DrawRoundedRectangle(white(110), null, new Rect(26, 182, 204, 26), 13, 13);
                dc.DrawRoundedRectangle(white(200), null, new Rect(28, 122, 52, 52), 13, 13);
                dc.DrawRoundedRectangle(white(255), null, new Rect(90, 80, 82, 94), 20, 20);
                dc.DrawRoundedRectangle(white(215), null, new Rect(182, 122, 48, 52), 13, 13);
            }
            else
            {
                dc.DrawRoundedRectangle(white(90), null, new Rect(28, 184, 200, 18), 9, 9);
                Tile(dc, new Rect(32, 150, 30, 30), 8, white(180), false);
                Tile(dc, new Rect(68, 134, 42, 42), 11, white(215), false);
                Tile(dc, new Rect(116, 104, 66, 72), 17, white(255), false);
                Tile(dc, new Rect(188, 140, 36, 36), 10, white(205), false);
                // Running dot under the magnified icon.
                dc.DrawEllipse(Brushes.White, null, new Point(149, 193), 5, 5);
            }
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private static byte[] Png(BitmapSource src)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
    }

    // Classic 32-bit DIB entry, read by every Windows and .NET icon loader (PNG entries are used only for 256 px).
    private static byte[] Dib(BitmapSource src)
    {
        int w = src.PixelWidth, h = src.PixelHeight;
        var conv = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[w * h * 4];
        conv.CopyPixels(pixels, w * 4, 0);
        int maskStride = ((w + 31) / 32) * 4;
        using (var ms = new MemoryStream())
        using (var bw = new BinaryWriter(ms))
        {
            bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((short)1); bw.Write((short)32);
            bw.Write(0); bw.Write(w * h * 4 + maskStride * h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            for (int y = h - 1; y >= 0; y--) bw.Write(pixels, y * w * 4, w * 4);
            bw.Write(new byte[maskStride * h]);
            return ms.ToArray();
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: IconGen <out.ico> [preview.png]"); return 1; }
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var images = new List<byte[]>();
        foreach (int s in sizes) images.Add(s >= 256 ? Png(Render(s)) : Dib(Render(s)));
        using (var fs = File.Create(args[0]))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((short)0); bw.Write((short)1); bw.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                bw.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                bw.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                bw.Write((byte)0); bw.Write((byte)0); bw.Write((short)1); bw.Write((short)32);
                bw.Write(images[i].Length); bw.Write(offset);
                offset += images[i].Length;
            }
            foreach (var img in images) bw.Write(img);
        }
        if (args.Length > 1) File.WriteAllBytes(args[1], Png(Render(512)));
        return 0;
    }
}
