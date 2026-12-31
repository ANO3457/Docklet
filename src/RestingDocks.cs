using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DockApp
{
    /// <summary>
    /// One slow clock shared by every dock whose lights or case animation move while nobody touches it.
    /// A handler on CompositionTarget.Rendering makes WPF run at the full screen rate (144 times a second on many
    /// laptops) even when the handler skips frames, so resting docks leave it and step here together instead.
    /// </summary>
    internal static class AmbientClock
    {
        private static readonly List<DockWindow> _docks = new List<DockWindow>();
        private static DispatcherTimer _timer;
        private static long _last;

        internal static void Add(DockWindow dock)
        {
            if (_docks.Contains(dock)) return;
            _docks.Add(dock);
            // Windows timers move in 15.6 ms steps: 30 lands on two of them (about 32 a second), 33 would take three.
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) };
                _timer.Tick += OnTick;
            }
            if (_timer.IsEnabled) return;
            _last = Stopwatch.GetTimestamp();
            _timer.Start();
        }

        internal static void Remove(DockWindow dock)
        {
            if (_docks.Remove(dock) && _docks.Count == 0) _timer.Stop();
        }

        private static void OnTick(object sender, EventArgs e)
        {
            long now = Stopwatch.GetTimestamp();
            double dt = Math.Min(0.1, (now - _last) / (double)Stopwatch.Frequency);
            _last = now;
            foreach (var dock in _docks.ToArray()) dock.AmbientStep(dt);
        }
    }

    /// <summary>
    /// Finds docks that lie completely behind another program's window, so they need no drawing at all.
    /// See-through (layered) windows never count as covering.
    /// </summary>
    internal static class WindowCover
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Box
        {
            public int Left, Top, Right, Bottom;
            internal bool Contains(Box b) { return Left <= b.Left && Top <= b.Top && Right >= b.Right && Bottom >= b.Bottom; }
        }

        internal struct Entry { public IntPtr Window; public Box Area; public bool Covers; }

        private delegate bool EnumProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Box value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
        private const int ExtendedFrameBounds = 9, Cloaked = 14;
        private const int SeeThrough = 0x20 | 0x80000; // WS_EX_TRANSPARENT | WS_EX_LAYERED

        /// <summary>Visible top-level windows from front to back.</summary>
        internal static List<Entry> Snapshot(uint ownPid)
        {
            var list = new List<Entry>();
            EnumWindows((window, data) =>
            {
                if (!IsWindowVisible(window) || IsIconic(window)) return true;
                var entry = new Entry { Window = window };
                uint pid;
                GetWindowThreadProcessId(window, out pid);
                int cloaked;
                if (pid != ownPid
                    && (NativeIcons.GetWindowLong(window, NativeIcons.GWL_EXSTYLE) & SeeThrough) == 0
                    && !(DwmGetWindowAttribute(window, Cloaked, out cloaked, sizeof(int)) == 0 && cloaked != 0))
                    entry.Covers = DwmGetWindowAttribute(window, ExtendedFrameBounds, out entry.Area, Marshal.SizeOf(typeof(Box))) == 0;
                list.Add(entry);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        /// <summary>True when one window in front of <paramref name="dock"/> hides all of <paramref name="area"/>.</summary>
        internal static bool IsCovered(IList<Entry> frontToBack, IntPtr dock, Box area)
        {
            foreach (var entry in frontToBack)
            {
                if (entry.Window == dock) return false;
                if (entry.Covers && entry.Area.Contains(area)) return true;
            }
            return false;
        }
    }
}
