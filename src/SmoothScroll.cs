using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DockApp
{
    /// <summary>
    /// Smooth mouse-wheel scrolling for the Studio window. A wheel notch moves a target by the usual distance, and
    /// the page glides there on a critically damped spring: quick notches blend into one motion, nothing
    /// overshoots, and the pace is the same at any screen refresh rate. A list that scrolls item by item, or a
    /// scroll area inside another one that can still move, keeps its normal behavior.
    /// </summary>
    internal static class SmoothScroll
    {
        private sealed class Glide
        {
            public double Pos, Vel, Target, LastSet;
        }

        private static readonly Dictionary<ScrollViewer, Glide> Active = new Dictionary<ScrollViewer, Glide>();
        private static bool _registered, _hooked;
        private static TimeSpan _lastFrame;
        private const double Omega = 16.0;

        /// <summary>True while any Studio page is still gliding; live previews pause their own updates meanwhile.</summary>
        internal static bool IsScrolling { get { return Active.Count > 0; } }

        internal static void Register()
        {
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnPreviewWheel));
        }

        private static void OnPreviewWheel(object sender, MouseWheelEventArgs e)
        {
            var sv = sender as ScrollViewer;
            if (e.Handled || sv == null || e.Delta == 0 || sv.CanContentScroll) return;
            if (!(Window.GetWindow(sv) is SettingsWindow)) return;
            // The innermost scroll area under the pointer that can still move this way gets the wheel.
            if (Innermost(e.OriginalSource as DependencyObject, sv, e.Delta) != sv) return;
            int lines = SystemParameters.WheelScrollLines;
            double perNotch = lines > 0 ? lines * 16.0 : sv.ViewportHeight;
            ScrollBy(sv, -e.Delta / 120.0 * perNotch);
            e.Handled = true;
        }

        private static ScrollViewer Innermost(DependencyObject from, ScrollViewer outer, int delta)
        {
            for (var d = from; d != null && d != outer; d = Parent(d))
            {
                var inner = d as ScrollViewer;
                if (inner != null && CanMove(inner, delta)) return inner;
            }
            return CanMove(outer, delta) ? outer : null;
        }

        private static DependencyObject Parent(DependencyObject d)
        {
            if (d is Visual || d is System.Windows.Media.Media3D.Visual3D) return VisualTreeHelper.GetParent(d);
            var fe = d as FrameworkContentElement;
            return fe != null ? fe.Parent : null;
        }

        private static bool CanMove(ScrollViewer sv, int delta)
        {
            if (sv.ScrollableHeight <= 0.5 || sv.CanContentScroll) return false;
            Glide g;
            double at = Active.TryGetValue(sv, out g) ? g.Target : sv.VerticalOffset;
            return delta > 0 ? at > 0.5 : at < sv.ScrollableHeight - 0.5;
        }

        /// <summary>Moves the page's target by <paramref name="dy"/> pixels and lets it glide there.</summary>
        internal static void ScrollBy(ScrollViewer sv, double dy)
        {
            Glide g;
            if (!Active.TryGetValue(sv, out g))
            {
                g = new Glide { Pos = sv.VerticalOffset, Target = sv.VerticalOffset, LastSet = sv.VerticalOffset };
                Active[sv] = g;
            }
            g.Target = Math.Max(0.0, Math.Min(sv.ScrollableHeight, g.Target + dy));
            if (!_hooked)
            {
                _hooked = true;
                _lastFrame = TimeSpan.Zero;
                CompositionTarget.Rendering += OnRendering;
            }
        }

        private static readonly List<ScrollViewer> Done = new List<ScrollViewer>();

        private static void OnRendering(object sender, EventArgs e)
        {
            var re = e as RenderingEventArgs;
            TimeSpan now = re != null ? re.RenderingTime : TimeSpan.FromTicks(DateTime.UtcNow.Ticks);
            if (now == _lastFrame) return;
            double dt = _lastFrame == TimeSpan.Zero ? 1.0 / 60.0 : (now - _lastFrame).TotalSeconds;
            _lastFrame = now;
            if (dt <= 0) dt = 1.0 / 60.0;
            if (dt > 0.1) dt = 0.1;

            Done.Clear();
            foreach (var pair in Active)
            {
                var sv = pair.Key;
                var g = pair.Value;
                // The user dragged the scroll bar or the page changed under us: stop gliding and leave it there.
                if (!sv.IsVisible || Math.Abs(sv.VerticalOffset - g.LastSet) > 1.5) { Done.Add(sv); continue; }
                if (g.Target > sv.ScrollableHeight) g.Target = sv.ScrollableHeight;
                double x = g.Pos - g.Target;
                double ex = Math.Exp(-Omega * dt);
                double c = g.Vel + Omega * x;
                double nx = (x + c * dt) * ex;
                g.Vel = (g.Vel - c * Omega * dt) * ex;
                g.Pos = g.Target + nx;
                if (Math.Abs(nx) < 0.3 && Math.Abs(g.Vel) < 4.0) { g.Pos = g.Target; g.Vel = 0; Done.Add(sv); }
                // Land on whole device pixels so text stays crisp while it moves.
                var src = PresentationSource.FromVisual(sv);
                double scale = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
                double whole = Math.Round(g.Pos * scale) / scale;
                if (Math.Abs(whole - sv.VerticalOffset) >= 0.25 / scale)
                {
                    sv.ScrollToVerticalOffset(whole);
                    g.LastSet = whole;
                }
                else g.LastSet = sv.VerticalOffset;
            }
            foreach (var sv in Done) Active.Remove(sv);
            if (Active.Count == 0)
            {
                CompositionTarget.Rendering -= OnRendering;
                _hooked = false;
            }
        }

        /// <summary>Benchmark/selftest: where the page is heading.</summary>
        internal static double TargetFor(ScrollViewer sv)
        {
            Glide g;
            return Active.TryGetValue(sv, out g) ? g.Target : sv.VerticalOffset;
        }
    }
}
