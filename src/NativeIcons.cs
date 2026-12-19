using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace DockApp
{
    internal static class NativeIcons
    {
        private const uint SHGFI_ICON = 0x100;
        private const uint SHGFI_LARGEICON = 0x0;
        private const uint SHGFI_SYSICONINDEX = 0x4000;
        private const int SHIL_EXTRALARGE = 0x2; // 48x48
        private const int SHIL_JUMBO = 0x4;      // 256x256
        private const int ILD_TRANSPARENT = 0x1;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        private static readonly Dictionary<string, BitmapSource> _cache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")]
        private static extern IntPtr SHGetFileInfoFromPidl(IntPtr pidl, uint attributes, ref SHFILEINFO info, uint size, uint flags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr pidl, uint inputFlags, out uint outputFlags);

        private static IntPtr GetShellIconIndex(string path, ref SHFILEINFO info)
        {
            uint size = (uint)Marshal.SizeOf(info);
            bool place = SystemItems.IsShellPlace(path);
            if (!place && !path.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase))
                return SHGetFileInfo(path, 0, ref info, size, SHGFI_SYSICONINDEX);

            IntPtr pidl;
            uint flags;
            if (SHParseDisplayName(place ? SystemItems.ParsingName(path) : path, IntPtr.Zero, out pidl, 0, out flags) < 0 || pidl == IntPtr.Zero)
                return IntPtr.Zero;
            try { return SHGetFileInfoFromPidl(pidl, 0, ref info, size, SHGFI_SYSICONINDEX | 0x8); }
            finally { Marshal.FreeCoTaskMem(pidl); }
        }

        [DllImport("shell32.dll", EntryPoint = "#727")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[] phiconLarge, IntPtr[] phiconSmall, uint nIcons);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int awareness);

        public static void EnablePerMonitorDpi()
        {
            try { SetProcessDpiAwareness(2); } catch { }
        }

        public static Icon LoadAppTrayIcon()
        {
            try
            {
                string ico = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppIdentity.IconFile);
                if (File.Exists(ico)) return new Icon(ico);
            }
            catch { }
            return SystemIcons.Application;
        }

        public static BitmapSource LoadAppWindowIcon()
        {
            try
            {
                string ico = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppIdentity.IconFile);
                if (File.Exists(ico))
                {
                    using (var fs = File.OpenRead(ico))
                    {
                        var dec = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        var best = dec.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
                        if (best != null) { best.Freeze(); return best; }
                    }
                }
            }
            catch { }
            return null;
        }

        [ComImport]
        [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            int SetOverlayImage(int iImage, int iOverlay);
            int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            int Draw(IntPtr pimldp);
            int Remove(int i);
            int GetIcon(int i, int flags, ref IntPtr picon);
        }

        internal static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".ico" };

        internal static bool IsImageFile(string path)
        {
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            return ImageExtensions.Contains(ext);
        }

        /// <summary>The item's custom icon when it can be read, otherwise the target's shell icon.</summary>
        public static BitmapSource GetItemIcon(DockItem item)
        {
            if (item == null) return null;
            if (!string.IsNullOrWhiteSpace(item.IconPath) && File.Exists(item.IconPath))
            {
                var custom = IsImageFile(item.IconPath) ? GetCachedImage(item.IconPath) : GetCachedIcon(item.IconPath);
                if (custom != null) return custom;
            }
            if (item.Children != null) return DockWindow.GroupIcon(item);
            return GetCachedIcon(item.Path) ?? UnavailableIcon.Value;
        }

        private static readonly Lazy<BitmapSource> UnavailableIcon = new Lazy<BitmapSource>(() =>
        {
            var visual = new System.Windows.Media.DrawingVisual();
            var background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 45, 70));
            var foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 215, 133));
            using (var context = visual.RenderOpen())
            {
                context.DrawRoundedRectangle(background, new System.Windows.Media.Pen(foreground, 3),
                    new Rect(10, 10, 76, 76), 18, 18);
                context.DrawRoundedRectangle(foreground, null, new Rect(44, 26, 8, 29), 4, 4);
                context.DrawEllipse(foreground, null, new System.Windows.Point(48, 65), 4.5, 4.5);
            }
            var bitmap = new RenderTargetBitmap(96, 96, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        });

        private static BitmapSource GetCachedImage(string path)
        {
            // Key on the write time so replacing the picture file shows the new image.
            string key = "img|" + path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            BitmapSource bmp;
            if (_cache.TryGetValue(key, out bmp)) return bmp;
            bmp = LoadImage(path);
            _cache[key] = bmp;
            return bmp;
        }

        internal static BitmapSource LoadImage(string path)
        {
            try
            {
                using (var fs = File.OpenRead(path))
                {
                    var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                    var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth * f.PixelHeight).FirstOrDefault();
                    if (frame == null) return null;
                    frame.Freeze();
                    return FitSquare128(frame);
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (NotSupportedException) { return null; }   // Not a picture WPF can decode.
            catch (FileFormatException) { return null; }
            catch (ArgumentException) { return null; }
        }

        /// <summary>Fits any picture into a transparent 128px square without stretching it.</summary>
        private static BitmapSource FitSquare128(BitmapSource src)
        {
            const int target = 128;
            double scale = (double)target / Math.Max(src.PixelWidth, src.PixelHeight);
            double w = src.PixelWidth * scale, h = src.PixelHeight * scale;
            if (src.PixelWidth == src.PixelHeight && src.PixelWidth <= target) return src;
            var visual = new System.Windows.Media.DrawingVisual();
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(visual, System.Windows.Media.BitmapScalingMode.HighQuality);
            using (var ctx = visual.RenderOpen())
                ctx.DrawImage(src, new Rect((target - w) / 2, (target - h) / 2, w, h));
            var rtb = new RenderTargetBitmap(target, target, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }

        public static BitmapSource GetCachedIcon(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            BitmapSource bmp;
            // The Recycle Bin draws a different picture when it holds files, so it is cached per state.
            string key = SystemItems.IsRecycleBin(path) ? path + (SystemItems.RecycleBinIsEmpty() ? "|empty" : "|full") : path;
            if (_cache.TryGetValue(key, out bmp)) return bmp;
            // "Show desktop" has no shell picture of its own; it borrows the Desktop folder's.
            bmp = ExtractHighResIcon(SystemItems.IsShowDesktop(path) ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : path);
            if (bmp != null && path.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase))
                bmp = AddContrastToDarkGlyph(bmp);
            // A folder the shell could not draw (cloud folder not on this PC yet, odd rights) still gets the folder picture.
            if ((bmp == null || !DockWindow.HasVisiblePixels(bmp)) && Directory.Exists(path)) bmp = ExtractHighResIcon(path, true);
            if (bmp != null) bmp = CenterVisibleContent(bmp);
            _cache[key] = bmp;
            return bmp;
        }

        /// <summary>
        /// Many program icons do not sit in the middle of their own bitmap (empty columns on one side, or a small
        /// legacy icon in a corner). Crops to the visible pixels and centres them in a 128 px square with an even margin,
        /// so every icon looks centred and about the same size inside its frame.
        /// </summary>
        internal static BitmapSource CenterVisibleContent(BitmapSource source)
        {
            const int size = 128;
            const double fill = 0.92;
            try
            {
                var bgra = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Bgra32, null, 0);
                int w = bgra.PixelWidth, h = bgra.PixelHeight;
                if (w < 8 || h < 8) return source;
                int stride = w * 4;
                var px = new byte[stride * h];
                bgra.CopyPixels(px, stride, 0);
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        if (px[row + x * 4 + 3] <= 24) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX < 0) return source; // Fully transparent: nothing to centre.
                int cw = maxX - minX + 1, ch = maxY - minY + 1;
                double side = Math.Max(cw, ch);
                // Already centred and filling the square: keep the original pixels.
                double offX = Math.Abs(minX - (w - 1 - maxX)), offY = Math.Abs(minY - (h - 1 - maxY));
                if (offX <= w * 0.02 + 1 && offY <= h * 0.02 + 1 && side >= Math.Max(w, h) * fill) return source;

                double scale = size * fill / side;
                double dw = cw * scale, dh = ch * scale;
                var visual = new System.Windows.Media.DrawingVisual();
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(visual, System.Windows.Media.BitmapScalingMode.HighQuality);
                using (var ctx = visual.RenderOpen())
                    ctx.DrawImage(new CroppedBitmap(bgra, new Int32Rect(minX, minY, cw, ch)), new Rect((size - dw) / 2, (size - dh) / 2, dw, dh));
                var rtb = new RenderTargetBitmap(size, size, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(visual);
                rtb.Freeze();
                return rtb;
            }
            catch (ArgumentException) { return source; }
            catch (InvalidOperationException) { return source; }
        }

        private static BitmapSource AddContrastToDarkGlyph(BitmapSource source)
        {
            var bgra = new FormatConvertedBitmap(source, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            int stride = bgra.PixelWidth * 4;
            var pixels = new byte[stride * bgra.PixelHeight];
            bgra.CopyPixels(pixels, stride, 0);
            int visible = 0;
            int dark = 0;
            for (int offset = 0; offset < pixels.Length; offset += 4)
            {
                if (pixels[offset + 3] < 64) continue;
                visible++;
                if (Math.Max(pixels[offset], Math.Max(pixels[offset + 1], pixels[offset + 2])) < 80)
                    dark++;
            }
            if (visible == 0 || visible > pixels.Length / 5 || dark < visible * 0.95)
                return source;

            const int size = 128;
            const int inset = 19;
            double scale = (size - inset * 2.0) / Math.Max(source.PixelWidth, source.PixelHeight);
            double width = source.PixelWidth * scale;
            double height = source.PixelHeight * scale;
            var visual = new System.Windows.Media.DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawRoundedRectangle(System.Windows.Media.Brushes.WhiteSmoke, null,
                    new Rect(3, 3, size - 6, size - 6), 22, 22);
                drawing.DrawImage(source, new Rect((size - width) / 2, (size - height) / 2, width, height));
            }
            var result = new RenderTargetBitmap(size, size, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();
            return result;
        }

        private static bool IsGenuineJumboIcon(BitmapSource src)
        {
            if (src == null || src.PixelWidth < 128 || src.PixelHeight < 128) return false;
            try
            {
                int w = src.PixelWidth;
                int h = src.PixelHeight;
                int stride = w * 4;
                byte[] pixels = new byte[h * stride];
                var bgra = new FormatConvertedBitmap(src, System.Windows.Media.PixelFormats.Bgra32, null, 0);
                bgra.CopyPixels(pixels, stride, 0);

                // Legacy 48x48 icons placed in a 256x256 jumbo list only occupy top-left [0..60, 0..60].
                // Check if real visible pixels exist outside [0..68, 0..68].
                for (int y = 0; y < h; y += 4)
                {
                    for (int x = 0; x < w; x += 4)
                    {
                        if (x <= 68 && y <= 68) continue;
                        byte alpha = pixels[y * stride + x * 4 + 3];
                        if (alpha > 18) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static BitmapSource DownscaleTo128Frozen(BitmapSource src)
        {
            if (src == null || (src.PixelWidth <= 128 && src.PixelHeight <= 128))
                return src;
            try
            {
                const int target = 128;
                var visual = new System.Windows.Media.DrawingVisual();
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(visual, System.Windows.Media.BitmapScalingMode.HighQuality);
                using (var ctx = visual.RenderOpen())
                {
                    ctx.DrawImage(src, new Rect(0, 0, target, target));
                }
                var rtb = new RenderTargetBitmap(target, target, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(visual);
                rtb.Freeze();
                return rtb;
            }
            catch
            {
                return src;
            }
        }

        private static BitmapSource ExtractHighResIcon(string path)
        {
            return ExtractHighResIcon(path, false);
        }

        /// <summary>With <paramref name="plainFolder"/>, the standard folder picture is used instead of reading the folder.</summary>
        private static BitmapSource ExtractHighResIcon(string path, bool plainFolder)
        {
            try
            {
                if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                {
                    var urlIcon = TryGetUrlIcon(path);
                    if (urlIcon != null) return urlIcon;
                }

                var shfi = new SHFILEINFO();
                IntPtr res = plainFolder
                    ? SHGetFileInfo(path, 0x10, ref shfi, (uint)Marshal.SizeOf(shfi), SHGFI_SYSICONINDEX | 0x10)
                    : GetShellIconIndex(path, ref shfi);
                if (res != IntPtr.Zero)
                {
                    Guid iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");

                    // 1. Try crystal-clear 256x256 Jumbo icon if genuine full-bleed, then downscale to frozen 128x128
                    IImageList jumboList;
                    if (SHGetImageList(SHIL_JUMBO, ref iid, out jumboList) == 0 && jumboList != null)
                    {
                        try
                        {
                            IntPtr hJumbo = IntPtr.Zero;
                            if (jumboList.GetIcon(shfi.iIcon, ILD_TRANSPARENT, ref hJumbo) == 0 && hJumbo != IntPtr.Zero)
                            {
                                try
                                {
                                    var jSrc = Imaging.CreateBitmapSourceFromHIcon(hJumbo, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                    jSrc.Freeze();
                                    if (IsGenuineJumboIcon(jSrc)) return DownscaleTo128Frozen(jSrc);
                                }
                                finally { DestroyIcon(hJumbo); }
                            }
                        }
                        finally { Marshal.ReleaseComObject(jumboList); }
                    }

                    // 2. Fallback to ExtraLarge 48x48 (clean for legacy apps)
                    IImageList extraList;
                    if (SHGetImageList(SHIL_EXTRALARGE, ref iid, out extraList) == 0 && extraList != null)
                    {
                        try
                        {
                            IntPtr hIcon = IntPtr.Zero;
                            if (extraList.GetIcon(shfi.iIcon, ILD_TRANSPARENT, ref hIcon) == 0 && hIcon != IntPtr.Zero)
                            {
                                try
                                {
                                    var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                    src.Freeze();
                                    return src;
                                }
                                finally { DestroyIcon(hIcon); }
                            }
                        }
                        finally { Marshal.ReleaseComObject(extraList); }
                    }
                }

                shfi = new SHFILEINFO();
                SHGetFileInfo(path, plainFolder ? 0x10u : 0u, ref shfi, (uint)Marshal.SizeOf(shfi), SHGFI_ICON | SHGFI_LARGEICON | (plainFolder ? 0x10u : 0u));
                if (shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var src = Imaging.CreateBitmapSourceFromHIcon(shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        return src;
                    }
                    finally { DestroyIcon(shfi.hIcon); }
                }
            }
            catch { }
            return null;
        }

        private static BitmapSource TryGetUrlIcon(string urlPath)
        {
            try
            {
                string iconFile = null;
                int iconIndex = 0;
                foreach (var raw in File.ReadAllLines(urlPath))
                {
                    var line = raw.Trim();
                    if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                        iconFile = line.Substring(9).Trim().Trim('"');
                    else if (line.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
                        int.TryParse(line.Substring(10).Trim(), out iconIndex);
                }
                if (!string.IsNullOrEmpty(iconFile) && File.Exists(iconFile))
                {
                    if (iconFile.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        using (var fs = File.OpenRead(iconFile))
                        {
                            var decoder = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                            var best = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
                            if (best != null) { best.Freeze(); return best; }
                        }
                    }
                    IntPtr[] large = new IntPtr[1];
                    if (ExtractIconEx(iconFile, iconIndex, large, null, 1) > 0 && large[0] != IntPtr.Zero)
                    {
                        try
                        {
                            var src = Imaging.CreateBitmapSourceFromHIcon(large[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            return src;
                        }
                        finally { DestroyIcon(large[0]); }
                    }
                }
            }
            catch { }
            return null;
        }
    }
}
