using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DockApp
{
    /// <summary>
    /// Live thumbnails of a running program's windows, shown after the pointer rests on its dock icon.
    /// Thumbnails are drawn by the desktop compositor (DWM), so they cost nothing while hidden.
    /// </summary>
    internal sealed class WindowPreview
    {
        private const int MaxWindows = 4;
        private const double ThumbWidth = 220, ThumbHeight = 132;

        private readonly DispatcherTimer _openTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        private readonly DispatcherTimer _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        private readonly List<IntPtr> _thumbs = new List<IntPtr>();
        private Window _popup;
        private string _pendingProcess;
        private Rect _pendingAnchor;
        private bool _pendingVertical, _pendingFarSide;
        private string _shownProcess;

        internal event Action Opened;

        internal WindowPreview()
        {
            _openTimer.Tick += (s, e) => { _openTimer.Stop(); Open(); };
            _closeTimer.Tick += (s, e) =>
            {
                _closeTimer.Stop();
                if (_popup != null && _popup.IsMouseOver) return;
                Close();
            };
        }

        internal bool IsOpen { get { return _popup != null; } }
        internal int ThumbnailCountForTest { get { return _thumbs.Count; } }

        internal bool OpenForTest(string processName, Rect anchor)
        {
            _pendingProcess = processName;
            _pendingAnchor = anchor;
            Open();
            return IsOpen;
        }

        /// <summary>
        /// The pointer rests on an icon. <paramref name="anchor"/> is the tooltip area in screen DIPs;
        /// <paramref name="farSide"/> means the dock sits on the right or bottom, so the preview opens toward the screen centre.
        /// </summary>
        internal void Hover(string processName, Rect anchor, bool vertical, bool farSide)
        {
            _closeTimer.Stop();
            if (string.IsNullOrEmpty(processName)) { Leave(); return; }
            _pendingAnchor = anchor;
            _pendingVertical = vertical;
            _pendingFarSide = farSide;
            if (processName == _shownProcess && _popup != null) return;
            if (processName == _pendingProcess && _openTimer.IsEnabled) return;
            if (_popup != null) Close();
            _pendingProcess = processName;
            _openTimer.Stop();
            _openTimer.Start();
        }

        /// <summary>The pointer left the icon; the preview stays while the pointer is on it.</summary>
        internal void Leave()
        {
            _openTimer.Stop();
            _pendingProcess = null;
            if (_popup != null && !_closeTimer.IsEnabled) _closeTimer.Start();
        }

        internal void Close()
        {
            _openTimer.Stop();
            _closeTimer.Stop();
            foreach (var t in _thumbs) DwmUnregisterThumbnail(t);
            _thumbs.Clear();
            _shownProcess = null;
            if (_popup != null)
            {
                var p = _popup;
                _popup = null;
                try { p.Close(); } catch (InvalidOperationException) { }
            }
        }

        private void Open()
        {
            string process = _pendingProcess;
            if (process == null) return;
            var windows = FindWindows(process, MaxWindows);
            if (windows.Count == 0) return;

            var row = new StackPanel { Orientation = _pendingVertical ? Orientation.Vertical : Orientation.Horizontal, Margin = new Thickness(6) };
            var slots = new List<KeyValuePair<IntPtr, Border>>();
            foreach (var hwnd in windows)
            {
                IntPtr target = hwnd;
                var area = new Border { Width = ThumbWidth, Height = ThumbHeight, Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) };
                var title = new TextBlock
                {
                    Text = WindowTitle(hwnd), Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(2, 0, 2, 6),
                    TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = ThumbWidth
                };
                var stack = new StackPanel();
                stack.Children.Add(title);
                stack.Children.Add(area);
                var card = new Border
                {
                    Child = stack, Padding = new Thickness(8), Margin = new Thickness(3), CornerRadius = new CornerRadius(8),
                    Background = Brushes.Transparent, Cursor = Cursors.Hand
                };
                card.MouseEnter += (s, e) => card.Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
                card.MouseLeave += (s, e) => card.Background = Brushes.Transparent;
                card.MouseLeftButtonUp += (s, e) => { Close(); Activate(target); };
                row.Children.Add(card);
                slots.Add(new KeyValuePair<IntPtr, Border>(hwnd, area));
            }

            var popup = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
                ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight,
                Background = new SolidColorBrush(Color.FromRgb(28, 30, 38)), Content = row, Left = -32000, Top = -32000
            };
            popup.MouseLeave += (s, e) => { if (_popup == popup) _closeTimer.Start(); };
            popup.MouseEnter += (s, e) => _closeTimer.Stop();
            popup.SourceInitialized += (s, e) =>
            {
                IntPtr h = new WindowInteropHelper(popup).Handle;
                int round = 2; // DWMWCP_ROUND, Windows 11; ignored elsewhere.
                DwmSetWindowAttribute(h, 33, ref round, sizeof(int));
                int ex = NativeIcons.GetWindowLong(h, NativeIcons.GWL_EXSTYLE);
                NativeIcons.SetWindowLong(h, NativeIcons.GWL_EXSTYLE, ex | NativeIcons.WS_EX_TOOLWINDOW);
            };
            _popup = popup;
            _shownProcess = process;
            popup.Show();
            popup.UpdateLayout();
            Place(popup);

            IntPtr dest = new WindowInteropHelper(popup).Handle;
            var source = PresentationSource.FromVisual(popup);
            Matrix toDevice = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice : Matrix.Identity;
            foreach (var slot in slots)
            {
                IntPtr thumb;
                if (DwmRegisterThumbnail(dest, slot.Key, out thumb) != 0) continue;
                _thumbs.Add(thumb);
                Point topLeft = slot.Value.TransformToAncestor(popup).Transform(new Point(0, 0));
                Point a = toDevice.Transform(topLeft);
                Point b = toDevice.Transform(new Point(topLeft.X + ThumbWidth, topLeft.Y + ThumbHeight));
                SIZE size;
                RECT rect = new RECT { Left = (int)a.X, Top = (int)a.Y, Right = (int)b.X, Bottom = (int)b.Y };
                if (DwmQueryThumbnailSourceSize(thumb, out size) == 0 && size.cx > 0 && size.cy > 0)
                    rect = Fit(rect, size.cx, size.cy);
                var props = new DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = DwmTnpRectDestination | DwmTnpVisible | DwmTnpSourceClientAreaOnly,
                    rcDestination = rect, fVisible = true, fSourceClientAreaOnly = false
                };
                DwmUpdateThumbnailProperties(thumb, ref props);
            }
            if (Opened != null) Opened();
        }

        private void Place(Window popup)
        {
            double w = popup.ActualWidth, h = popup.ActualHeight;
            Rect a = _pendingAnchor;
            double left, top;
            if (_pendingVertical)
            {
                left = _pendingFarSide ? a.Right - w : a.Left;
                top = a.Top + a.Height / 2 - h / 2;
            }
            else
            {
                left = a.Left + a.Width / 2 - w / 2;
                top = _pendingFarSide ? a.Bottom - h : a.Top;
            }
            var wa = SystemParameters.WorkArea;
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)a.X, (int)a.Y));
            var source = PresentationSource.FromVisual(popup);
            if (source != null && source.CompositionTarget != null)
            {
                Matrix m = source.CompositionTarget.TransformFromDevice;
                Point p1 = m.Transform(new Point(screen.WorkingArea.Left, screen.WorkingArea.Top));
                Point p2 = m.Transform(new Point(screen.WorkingArea.Right, screen.WorkingArea.Bottom));
                wa = new Rect(p1, p2);
            }
            popup.Left = Math.Max(wa.Left + 4, Math.Min(wa.Right - w - 4, left));
            popup.Top = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - h - 4, top));
        }

        private static RECT Fit(RECT box, int srcW, int srcH)
        {
            double bw = box.Right - box.Left, bh = box.Bottom - box.Top;
            double scale = Math.Min(bw / srcW, bh / srcH);
            double w = srcW * scale, h = srcH * scale;
            int left = box.Left + (int)((bw - w) / 2), top = box.Top + (int)((bh - h) / 2);
            return new RECT { Left = left, Top = top, Right = left + (int)w, Bottom = top + (int)h };
        }

        /// <summary>Visible top-level app windows of a process (by lower-case name), in Z order.</summary>
        internal static int ProcessIdOf(IntPtr hwnd)
        {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            return (int)pid;
        }

        internal static List<IntPtr> FindWindows(string processName, int max)
        {
            var found = new List<IntPtr>();
            if (string.IsNullOrEmpty(processName) || max <= 0) return found;
            int self = Process.GetCurrentProcess().Id;
            var names = new Dictionary<uint, string>();
            EnumWindowsProc callback = (hwnd, l) =>
            {
                if (found.Count >= max) return false;
                if (!IsWindowVisible(hwnd) || GetWindow(hwnd, GwOwner) != IntPtr.Zero || GetWindowTextLength(hwnd) == 0) return true;
                int ex = NativeIcons.GetWindowLong(hwnd, NativeIcons.GWL_EXSTYLE);
                if ((ex & NativeIcons.WS_EX_TOOLWINDOW) != 0) return true;
                int cloaked;
                if (DwmGetWindowAttribute(hwnd, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == self) return true;
                string name;
                if (!names.TryGetValue(pid, out name))
                {
                    try { using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName.ToLowerInvariant(); }
                    catch (ArgumentException) { name = null; }
                    catch (InvalidOperationException) { name = null; }
                    names[pid] = name;
                }
                if (name == processName) found.Add(hwnd);
                return true;
            };
            EnumWindows(callback, IntPtr.Zero);
            GC.KeepAlive(callback);
            return found;
        }

        private static string WindowTitle(IntPtr hwnd)
        {
            int len = GetWindowTextLength(hwnd);
            var sb = new StringBuilder(Math.Max(1, len + 1));
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        private static void Activate(IntPtr hwnd)
        {
            if (IsIconic(hwnd)) ShowWindow(hwnd, 9); // SW_RESTORE
            SetForegroundWindow(hwnd);
        }

        // ---- Win32 / DWM ----
        private const uint GwOwner = 4;
        private const int DwmTnpRectDestination = 0x1, DwmTnpVisible = 0x8, DwmTnpSourceClientAreaOnly = 0x10;

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_THUMBNAIL_PROPERTIES
        {
            public int dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
        [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);
        [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    }
}
