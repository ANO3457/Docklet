using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DockApp
{
    /// <summary>
    /// "Docklet.exe --fpsbench report.txt": shows a demo dock and, for every motion style in both directions, sweeps a
    /// pretend pointer along it, scrolls it with mouse-wheel notches and with touchpad-size steps, and records the
    /// real frame times WPF presents. Reports frames per second, slow frames and UI-thread work per frame.
    /// </summary>
    internal sealed class FpsBench
    {
        private sealed class Run
        {
            public string Name;
            public Action Setup;
            public Action<double> Drive; // seconds since the run began
        }

        private readonly DockManager _mgr;
        private readonly DockWindow _win;
        private readonly DockProfile _p;
        private readonly string _report;
        private readonly Action _done;
        private readonly List<Run> _runs = new List<Run>();
        private readonly List<double> _gaps = new List<double>();
        private readonly StringBuilder _out = new StringBuilder();
        private int _index = -1;
        private Stopwatch _clock;
        private TimeSpan _lastRender;
        private double _nextWheel;
        private int _wheelCount;
        private const double RunSeconds = 3.0;

        internal FpsBench(DockManager mgr, DockWindow win, DockProfile p, string report, Action done)
        {
            _mgr = mgr; _win = win; _p = p; _report = report; _done = done;
        }

        internal void Start(IEnumerable<string> effects, string[] lightModes)
        {
            foreach (bool vertical in new[] { false, true })
                foreach (string eff in effects)
                {
                    string dir = vertical ? "v" : "h";
                    string e2 = eff;
                    bool v2 = vertical;
                    Action setup = () => { _p.IsVertical = v2; _p.EffectMode = e2; _p.ReactiveMode = "Off"; _p.IconRimMode = "None"; Apply(); };
                    _runs.Add(new Run { Name = dir + " " + eff + " pointer", Setup = setup, Drive = t => _win.BenchPointer(0.5 + 0.47 * Math.Sin(t * Math.PI * 2 / 1.3)) });
                    _runs.Add(new Run { Name = dir + " " + eff + " wheel", Setup = setup, Drive = t => Wheel(t, 120, 0.085) });
                    _runs.Add(new Run { Name = dir + " " + eff + " touchpad", Setup = setup, Drive = t => Wheel(t, 24, 0.016) });
                }
            foreach (bool noTip in new[] { true, false })
            {
                bool nt = noTip;
                _runs.Insert(0, new Run
                {
                    Name = "h Magnify pointer " + (nt ? "NO bubble" : "with bubble"),
                    Setup = () => { DockWindow.BenchNoTip = nt; _p.IsVertical = false; _p.EffectMode = "Magnify"; _p.ReactiveMode = "Off"; Apply(); },
                    Drive = t => _win.BenchPointer(0.5 + 0.47 * Math.Sin(t * Math.PI * 2 / 1.3))
                });
            }
            _runs.Insert(2, new Run { Name = "bubble back on", Setup = () => { DockWindow.BenchNoTip = false; Apply(); }, Drive = t => { } });
            foreach (string mode in lightModes)
            {
                string m = mode;
                _runs.Add(new Run
                {
                    Name = "v Magnify + light " + m + " pointer",
                    Setup = () => { _p.IsVertical = true; _p.EffectMode = "Magnify"; _p.ReactiveMode = m; _p.AuraAffectIcons = true; _p.IconRimMode = "AuraSync"; Apply(); },
                    Drive = t => _win.BenchPointer(0.5 + 0.47 * Math.Sin(t * Math.PI * 2 / 1.3))
                });
            }
            // The Studio window: scroll its longest page up and down, first with the old instant jumps, then gliding.
            _runs.Add(new Run { Name = "Studio opening (warm-up)", Setup = () => { _win.BenchPointer(-1); _mgr.OpenSettings(_p.Id); }, Drive = t => { } });
            foreach (bool glide in new[] { false, true })
            {
                bool g2 = glide;
                _runs.Add(new Run
                {
                    Name = "Studio page " + (g2 ? "smooth wheel" : "old instant wheel"),
                    Setup = () => { _win.BenchPointer(-1); _mgr.OpenSettings(_p.Id); _studioPage = null; _studioDir = 1; },
                    Drive = t => StudioWheel(t, g2)
                });
            }
            _out.AppendLine("run | fps | screen Hz | slow frames (>1.5x refresh) | worst frame ms | UI work avg/max ms");
            CompositionTarget.Rendering += OnRendering;
            Next();
        }

        /// <summary>
        /// "--fpsbench report.txt --case": every case animation in both directions with the pointer sweeping the dock,
        /// heavy settings, the approach and color twinkle rims, and three docks animating at once.
        /// </summary>
        internal void StartCase()
        {
            Action<bool, string, int, int, string> set = (v, anim, amount, speed, rim) =>
            {
                _p.IsVertical = v; _p.EffectMode = "Magnify"; _p.ReactiveMode = "Off"; _p.IconRimMode = rim;
                _p.ShellAnimation = anim; _p.ShellAnimIntensity = 40; _p.ShellAnimAmount = amount; _p.ShellAnimSpeedPercent = speed;
                _p.ShellAnimColors = new List<string> { "#00FFA3", "#03E1FF", "#7C3AED", "#DC1FFF" };
                _p.IconRimColors = new List<string> { "#FF5E62", "#FFD166", "#00B4D8", "#B967FF" };
                Apply();
            };
            Action<double> sweep = t => _win.BenchPointer(0.5 + 0.47 * Math.Sin(t * Math.PI * 2 / 1.3));
            _runs.Add(new Run { Name = "h no animation pointer (baseline)", Setup = () => set(false, "Off", 100, 100, "None"), Drive = sweep });
            foreach (bool vertical in new[] { false, true })
                foreach (string mode in ShellAnimator.Modes)
                {
                    bool v2 = vertical; string m = mode;
                    _runs.Add(new Run { Name = (v2 ? "v " : "h ") + m + " pointer", Setup = () => set(v2, m, 100, 100, "None"), Drive = sweep });
                }
            foreach (string mode in new[] { "Visor", "Stars", "Rain", "Bubbles", "Equalizer", "Fire", "Mosaic", "Comet" })
            {
                string m = mode;
                _runs.Add(new Run { Name = "h " + m + " max amount + 300% speed", Setup = () => set(false, m, 200, 300, "None"), Drive = sweep });
            }
            _runs.Add(new Run { Name = "h Visor pointer still (idle sway)", Setup = () => set(false, "Visor", 100, 100, "None"), Drive = t => { } });
            _runs.Add(new Run { Name = "h rim ApproachReveal pointer", Setup = () => set(false, "Off", 100, 100, "ApproachReveal"), Drive = sweep });
            _runs.Add(new Run { Name = "h rim ColorTwinkle pointer", Setup = () => set(false, "Off", 100, 100, "ColorTwinkle"), Drive = sweep });
            _runs.Add(new Run { Name = "h rim ColorTwinkle idle", Setup = () => set(false, "Off", 100, 100, "ColorTwinkle"), Drive = t => { } });
            _runs.Add(new Run { Name = "h Visor + ColorTwinkle + reveal-free pointer", Setup = () => set(false, "Visor", 100, 100, "ColorTwinkle"), Drive = sweep });
            _runs.Add(new Run
            {
                Name = "3 docks: Visor+ColorTwinkle, Fire, Equalizer, pointer on first",
                Setup = () =>
                {
                    set(false, "Visor", 100, 100, "ColorTwinkle");
                    var w2 = _mgr.AddBenchDock(1); var p2 = w2.Profile; p2.ShellAnimation = "Fire"; p2.ShellAnimColors = new List<string> { "#FF4800", "#FFC300" }; w2.ApplyProfileAndRebuild(false);
                    var w3 = _mgr.AddBenchDock(2); var p3 = w3.Profile; p3.IsVertical = true; p3.ShellAnimation = "Equalizer"; p3.IconRimMode = "ApproachReveal"; w3.ApplyProfileAndRebuild(false);
                },
                Drive = sweep
            });
            _out.AppendLine("run | fps | screen Hz | slow frames (>1.5x refresh) | worst frame ms | UI work avg/max ms");
            CompositionTarget.Rendering += OnRendering;
            Next();
        }

        private ScrollViewer _studioPage;
        private int _studioDir = 1;

        private void StudioWheel(double t, bool glide)
        {
            if (t < 0.4) return; // let the window finish opening
            if (_studioPage == null)
            {
                var w = Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault();
                if (w == null) return;
                _studioPage = FindPages(w).Where(s => s.IsVisible && !s.CanContentScroll).OrderByDescending(s => s.ScrollableHeight).FirstOrDefault();
                if (_studioPage == null) return;
                _out.AppendLine("  (Studio page scroll height " + _studioPage.ScrollableHeight.ToString("0") + " px)");
            }
            if (t < _nextWheel) return;
            _nextWheel = t + 0.085;
            double at = glide ? SmoothScroll.TargetFor(_studioPage) : _studioPage.VerticalOffset;
            if (at >= _studioPage.ScrollableHeight - 1) _studioDir = -1;
            if (at <= 1) _studioDir = 1;
            if (glide) SmoothScroll.ScrollBy(_studioPage, 48 * _studioDir);
            else _studioPage.ScrollToVerticalOffset(at + 48 * _studioDir);
        }

        private static IEnumerable<ScrollViewer> FindPages(DependencyObject root)
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(root, i);
                var sv = c as ScrollViewer;
                if (sv != null) yield return sv;
                foreach (var inner in FindPages(c)) yield return inner;
            }
        }

        private void Apply()
        {
            _win.ApplyProfileAndRebuild(false);
            _win.CenterOnPrimaryScreen();
        }

        private void Wheel(double t, int delta, double every)
        {
            if (t < _nextWheel) return;
            _nextWheel = t + every;
            // Six steps one way, six back, so the dock keeps moving without drifting far.
            int dir = (_wheelCount / 6) % 2 == 0 ? 1 : -1;
            _wheelCount++;
            _win.ScrollByWheel(dir * delta);
        }

        private void Next()
        {
            if (_index >= 0) Finish(_runs[_index]);
            _index++;
            if (_index >= _runs.Count)
            {
                CompositionTarget.Rendering -= OnRendering;
                File.WriteAllText(_report, _out.ToString());
                _done();
                return;
            }
            _win.BenchPointer(-1);
            _runs[_index].Setup();
            _gaps.Clear();
            _lastRender = TimeSpan.Zero;
            _nextWheel = 0;
            _wheelCount = 0;
            DockWindow.BenchWorkMs = 0; DockWindow.BenchWorkMaxMs = 0; DockWindow.BenchWorkFrames = 0; DockWindow.BenchTipMs = 0; DockWindow.BenchLayoutMs = 0; DockWindow.BenchAuraMs = 0; DockWindow.BenchMoveMs = 0; DockWindow.BenchMeasureMs = 0; DockWindow.BenchForceMoves = 0; DockWindow.BenchAsyncMoves = 0;
            _clock = null; // starts on the next frame, after the rebuild has settled
        }

        private void OnRendering(object sender, EventArgs e)
        {
            var re = (RenderingEventArgs)e;
            if (re.RenderingTime == _lastRender) return;
            if (_clock == null)
            {
                _clock = Stopwatch.StartNew();
                _lastRender = re.RenderingTime;
                DockWindow.BenchWorkMs = 0; DockWindow.BenchWorkMaxMs = 0; DockWindow.BenchWorkFrames = 0; DockWindow.BenchTipMs = 0; DockWindow.BenchLayoutMs = 0; DockWindow.BenchAuraMs = 0; DockWindow.BenchMoveMs = 0; DockWindow.BenchMeasureMs = 0; DockWindow.BenchForceMoves = 0; DockWindow.BenchAsyncMoves = 0;
                return;
            }
            _gaps.Add((re.RenderingTime - _lastRender).TotalMilliseconds);
            _lastRender = re.RenderingTime;
            double t = _clock.Elapsed.TotalSeconds;
            _runs[_index].Drive(t);
            if (t >= RunSeconds) Next();
        }

        private void Finish(Run r)
        {
            if (_gaps.Count < 5) { _out.AppendLine(r.Name + " | too few frames"); return; }
            var sorted = _gaps.OrderBy(g => g).ToList();
            double median = sorted[sorted.Count / 2];
            double total = _gaps.Sum();
            int slow = _gaps.Count(g => g > median * 1.5);
            double fps = _gaps.Count / (total / 1000.0);
            int frames = Math.Max(1, DockWindow.BenchWorkFrames);
            _out.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} | {1:0.0} | {2:0} | {3} | {4:0.0} | {5:0.00}/{6:0.0} | layout {7:0.00} tip {8:0.00} light {9:0.00} move {10:0.00} measure {14:0.0}total force {11} async {12} frames {13}",
                r.Name, fps, 1000.0 / median, slow, sorted[sorted.Count - 1], DockWindow.BenchWorkMs / frames, DockWindow.BenchWorkMaxMs, DockWindow.BenchLayoutMs / frames, DockWindow.BenchTipMs / frames, DockWindow.BenchAuraMs / frames, DockWindow.BenchMoveMs / frames, DockWindow.BenchForceMoves, DockWindow.BenchAsyncMoves, frames, DockWindow.BenchMeasureMs));
        }
    }
}
