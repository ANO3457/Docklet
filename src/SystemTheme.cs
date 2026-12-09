using System;
using System.Windows.Media;
using Microsoft.Win32;

namespace DockApp
{
    /// <summary>Reads the Windows app mode and accent color for the automatic theme.</summary>
    internal static class SystemTheme
    {
        private static readonly Color FallbackAccent = Color.FromRgb(0, 120, 212);

        internal static bool AppsUseLightTheme()
        {
            object value = Read(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme");
            return value is int && (int)value != 0;
        }

        internal static Color AccentColor()
        {
            // DWM stores the accent as 0xAABBGGRR.
            object value = Read(@"Software\Microsoft\Windows\DWM", "AccentColor");
            if (!(value is int)) return FallbackAccent;
            uint abgr = unchecked((uint)(int)value);
            return Color.FromRgb((byte)(abgr & 0xFF), (byte)((abgr >> 8) & 0xFF), (byte)((abgr >> 16) & 0xFF));
        }

        /// <summary>The current desktop wallpaper file, or null for a solid color, slideshow gap or missing file.</summary>
        internal static string WallpaperPath()
        {
            string path = Read(@"Control Panel\Desktop", "WallPaper") as string;
            if (string.IsNullOrWhiteSpace(path)) return null;
            try { return System.IO.File.Exists(path) ? path : null; }
            catch (ArgumentException) { return null; }
        }

        private static string _tintPath;
        private static DateTime _tintStamp;
        private static Color _tint;

        /// <summary>
        /// A dark glass tint taken from the wallpaper's average color, or null when there is no wallpaper image.
        /// Cached until the wallpaper file changes.
        /// </summary>
        internal static Color? WallpaperTint()
        {
            string path = WallpaperPath();
            if (path == null) return null;
            try
            {
                DateTime stamp = System.IO.File.GetLastWriteTimeUtc(path);
                if (path == _tintPath && stamp == _tintStamp) return _tint;
                var image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 48;
                image.UriSource = new Uri(path, UriKind.Absolute);
                image.EndInit();
                var bgra = new System.Windows.Media.Imaging.FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
                int w = bgra.PixelWidth, h = bgra.PixelHeight;
                var px = new byte[w * h * 4];
                bgra.CopyPixels(px, w * 4, 0);
                long r = 0, g = 0, b = 0;
                int n = w * h;
                for (int i = 0; i < px.Length; i += 4) { b += px[i]; g += px[i + 1]; r += px[i + 2]; }
                if (n == 0) return null;
                _tint = Tint((byte)(r / n), (byte)(g / n), (byte)(b / n));
                _tintPath = path;
                _tintStamp = stamp;
                return _tint;
            }
            catch (System.IO.IOException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        /// <summary>Darkens an average color into readable glass while keeping its hue.</summary>
        internal static Color Tint(byte r, byte g, byte b)
        {
            return Color.FromArgb(185, (byte)(r * 0.42 + 8), (byte)(g * 0.42 + 8), (byte)(b * 0.42 + 10));
        }

        private static object Read(string keyPath, string name)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(keyPath, false))
                    return key == null ? null : key.GetValue(name);
            }
            catch (System.Security.SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.IO.IOException) { return null; }
        }
    }
}
