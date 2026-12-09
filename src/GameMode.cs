using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DockApp
{
    internal static class GameMode
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Bounds, Work; public int Flags; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect area);
        [DllImport("user32.dll")] private static extern int MapWindowPoints(IntPtr from, IntPtr to, ref Rect area, uint count);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

        internal static bool ShouldPause(bool enabled, uint ownPid)
        {
            return ShouldPauseWindow(enabled, ownPid, GetForegroundWindow());
        }

        internal static bool ShouldPauseWindow(bool enabled, uint ownPid, IntPtr foreground)
        {
            if (!enabled) return false;

            if (foreground == IntPtr.Zero || foreground == GetShellWindow() || IsDesktopWindow(foreground)) return false;
            uint pid;
            GetWindowThreadProcessId(foreground, out pid);
            if (pid == 0 || pid == ownPid) return false;

            int state;
            if (SHQueryUserNotificationState(out state) == 0 && (state == 2 || state == 3))
                return true;

            return CoversMonitor(foreground);
        }

        // After Win+D or a desktop click the foreground can be a desktop host window instead of the
        // shell window. Those cover the monitor but are never a game.
        internal static IntPtr ShellWindowForTest { get { return GetShellWindow(); } }

        internal static bool IsDesktopWindow(IntPtr window)
        {
            var name = new StringBuilder(32);
            if (GetClassName(window, name, name.Capacity) == 0) return false;
            string cls = name.ToString();
            return cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";
        }

        internal static bool CoversMonitor(IntPtr window)
        {
            var monitor = MonitorFromWindow(window, 2);
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            Rect client;
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info) || !GetClientRect(window, out client))
                return false;
            if (client.Right <= client.Left || client.Bottom <= client.Top) return false;
            MapWindowPoints(window, IntPtr.Zero, ref client, 2);
            var screen = info.Bounds;
            const int tolerance = 2;
            return client.Left <= screen.Left + tolerance && client.Top <= screen.Top + tolerance &&
                client.Right >= screen.Right - tolerance && client.Bottom >= screen.Bottom - tolerance;
        }
    }
}

