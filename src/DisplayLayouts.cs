using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Threading;

namespace DockApp
{
    public sealed class DockPosition
    {
        public double X { get; set; }
        public double Y { get; set; }

        internal static void Remember(DockProfile p, string key)
        {
            if (string.IsNullOrEmpty(key) || !Valid(p.Left, p.Top)) return;
            if (p.Layouts == null) p.Layouts = new Dictionary<string, DockPosition>();
            p.Layouts[key] = new DockPosition { X = p.Left, Y = p.Top };
        }

        private static bool Valid(double x, double y)
        {
            return x > -50000 && y > -50000 && x < 100000 && y < 100000 && !(x == -1 && y == -1);
        }

        internal static bool Restore(DockProfile p, string key)
        {
            DockPosition saved;
            if (p.Layouts == null || !p.Layouts.TryGetValue(key, out saved) ||
                saved == null || !Valid(saved.X, saved.Y)) return false;
            p.Left = saved.X;
            p.Top = saved.Y;
            return true;
        }
    }

    public partial class DockManager
    {
        private string _layoutKey;
        private DispatcherTimer _displayTimer;

        // Match the actual desktop geometry even if Windows renumbers the outputs.
        internal static string LayoutKey(IEnumerable<Screen> screens)
        {
            return string.Join(";", screens.Select(s => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4}", s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.Primary ? 1 : 0))
                .OrderBy(s => s, StringComparer.Ordinal));
        }

        private void LoadLayout()
        {
            if (_displayTimer != null) _displayTimer.Stop();
            _layoutKey = LayoutKey(Screen.AllScreens);
            foreach (var p in Config.Docks) DockPosition.Restore(p, _layoutKey);
        }

        private void RememberLayout()
        {
            // A save triggered by another event during a display switch must not
            // overwrite the last stable arrangement with temporary coordinates.
            if ((_displayTimer != null && _displayTimer.IsEnabled) || _layoutKey != LayoutKey(Screen.AllScreens)) return;
            foreach (var p in Config.Docks) DockPosition.Remember(p, _layoutKey);
        }

        private void ScheduleLayoutChange()
        {
            if (_exiting) return;
            if (_displayTimer == null)
            {
                _displayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                _displayTimer.Tick += (s,e) =>
                {
                    _displayTimer.Stop();
                    if (!_exiting) ApplyLayout(LayoutKey(Screen.AllScreens));
                };
            }
            _displayTimer.Stop();
            _displayTimer.Start();
        }

        private void ApplyLayout(string key)
        {
            _layoutKey = key;
            foreach (var w in _windows.Values)
            {
                w.CloseGroup();
                if (DockPosition.Restore(w.Profile, key))
                {
                    w.Left = w.Profile.Left;
                    w.Top = w.Profile.Top;
                }
                w.EnsureMinimumOnScreenVisibility();
                w.UpdateIndicatorSidesPublic();
            }
            SaveAll();
        }
    }
}
