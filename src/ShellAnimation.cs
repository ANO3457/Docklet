using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;

namespace DockApp
{
    /// <summary>
    /// Moving case background ("Kasa animasyonu"). One mutable DrawingBrush is built per case size and
    /// its pieces are moved in place each step, so a frame costs a few property writes and no new objects.
    /// Motion runs along the dock's long side, so it fits horizontal and vertical docks alike.
    /// </summary>
    internal sealed class ShellAnimator
    {
        /// <summary>Animation keys in menu order. "Off" is not listed.</summary>
        internal static readonly string[] Modes = { "Aurora", "RgbFlow", "Plasma", "Rain", "Breathe", "Stars", "Fireflies", "Waves", "Sweep" };

        internal static bool IsOn(string mode)
        {
            if (string.IsNullOrWhiteSpace(mode)) return false;
            foreach (var m in Modes) if (string.Equals(m, mode, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal readonly DrawingBrush Brush;
        private readonly string _mode;
        private readonly WpfColor[] _cols;
        private readonly bool _vertical;
        private readonly double _w, _h;
        private readonly DrawingGroup _group = new DrawingGroup();
        private double _t;

        // Pieces moved each step; which ones are used depends on the mode.
        private readonly List<StreamGeometry> _ribbons = new List<StreamGeometry>();
        private readonly List<GeometryDrawing> _ribbonDrawings = new List<GeometryDrawing>();
        private readonly List<EllipseGeometry> _blobs = new List<EllipseGeometry>();
        private readonly List<RectangleGeometry> _streaks = new List<RectangleGeometry>();
        private readonly List<double[]> _streakInfo = new List<double[]>(); // x, speed, length, phase
        private readonly List<GeometryDrawing> _stars = new List<GeometryDrawing>();
        private readonly List<double[]> _starInfo = new List<double[]>();   // phase, rate
        private LinearGradientBrush _flow;
        private readonly List<SolidColorBrush> _starBrushes = new List<SolidColorBrush>();
        private readonly List<EllipseGeometry> _flies = new List<EllipseGeometry>();
        private readonly List<GeometryDrawing> _flyDrawings = new List<GeometryDrawing>();
        private readonly List<double[]> _flyInfo = new List<double[]>();    // u, v, speed, bob phase, bob rate, pulse rate
        private readonly List<StreamGeometry> _waves = new List<StreamGeometry>();
        private GeometryDrawing _sweepDrawing;

        internal ShellAnimator(string mode, IList<WpfColor> colors, bool vertical, double w, double h, double startTime)
            : this(mode, colors, vertical, w, h, startTime, 1.0)
        {
        }

        /// <param name="intensity">0.25 very soft .. 1.0 vivid. Lower values mute and darken the colors and
        /// shade the lane under the icons, so the animation stays a background.</param>
        internal ShellAnimator(string mode, IList<WpfColor> colors, bool vertical, double w, double h, double startTime, double intensity)
        {
            Intensity = Math.Max(0.25, Math.Min(1.0, intensity));
            _mode = mode;
            _vertical = vertical;
            _w = Math.Max(8.0, w);
            _h = Math.Max(8.0, h);
            var list = new List<WpfColor>();
            if (colors != null) list.AddRange(colors);
            if (list.Count == 0) { list.Add(WpfColor.FromRgb(34, 211, 238)); list.Add(WpfColor.FromRgb(217, 70, 239)); }
            if (list.Count == 1) list.Add(AuraColorMath.MixVibrant(list[0], Colors.White, 0.35));
            for (int i = 0; i < list.Count; i++) list[i] = Soften(list[i], Intensity);
            _cols = list.ToArray();
            _t = startTime;

            _group.ClipGeometry = new RectangleGeometry(new Rect(0, 0, _w, _h));
            Build();
            AddIconLaneShade();
            Brush = new DrawingBrush(_group)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, _w, _h)
            };
            Step(0.0);
        }

        internal double Time { get { return _t; } }
        internal readonly double Intensity;

        /// <summary>Mutes a color toward its own gray and darkens it as the intensity goes down.</summary>
        internal static WpfColor Soften(WpfColor c, double intensity)
        {
            double k = Math.Max(0.25, Math.Min(1.0, intensity));
            double gray = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
            double sat = 0.35 + 0.65 * k;     // keeps a hint of the color even at the softest level
            double light = 0.50 + 0.50 * k;
            Func<byte, byte> f = v => (byte)Math.Max(0, Math.Min(255, (gray + (v - gray) * sat) * light));
            return WpfColor.FromArgb(c.A, f(c.R), f(c.G), f(c.B));
        }

        /// <summary>
        /// A dark veil over the whole case plus a deeper band along the middle, where the icons sit.
        /// Strong at low intensity and light at full intensity, so icons always read clearly.
        /// </summary>
        private void AddIconLaneShade()
        {
            double soft = 1.0 - Intensity;
            byte all = (byte)(soft * 120);
            byte lane = (byte)(40 + soft * 90);
            var veil = new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(0, 0.5) : new WpfPoint(0.5, 0), EndPoint = _vertical ? new WpfPoint(1, 0.5) : new WpfPoint(0.5, 1) };
            WpfColor night = WpfColor.FromRgb(8, 10, 16);
            veil.GradientStops.Add(new GradientStop(A(night, all), 0));
            veil.GradientStops.Add(new GradientStop(A(night, (byte)Math.Min(255, all + lane)), 0.5));
            veil.GradientStops.Add(new GradientStop(A(night, all), 1));
            veil.Freeze();
            _group.Children.Add(new GeometryDrawing(veil, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
        }

        private double Long { get { return _vertical ? _h : _w; } }
        private double Short { get { return _vertical ? _w : _h; } }

        /// <summary>Point from (along the dock, across the dock), both in 0..1.</summary>
        private WpfPoint P(double u, double v)
        {
            return _vertical ? new WpfPoint(v * _w, u * _h) : new WpfPoint(u * _w, v * _h);
        }

        private WpfColor Pal(double t)
        {
            return AuraColorMath.SampleGradientClamped(_cols, _cols.Length, Math.Max(0.0, Math.Min(1.0, t)));
        }

        private WpfColor Cyc(double t)
        {
            t = t - Math.Floor(t);
            double scaled = t * _cols.Length;
            int i0 = (int)Math.Floor(scaled) % _cols.Length;
            int i1 = (i0 + 1) % _cols.Length;
            double f = scaled - Math.Floor(scaled);
            f = f * f * (3.0 - 2.0 * f);
            return AuraColorMath.MixVibrant(_cols[i0], _cols[i1], f);
        }

        private static WpfColor A(WpfColor c, byte a) { return WpfColor.FromArgb(a, c.R, c.G, c.B); }

        private static WpfColor Dim(WpfColor c, double k)
        {
            return WpfColor.FromRgb((byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k));
        }

        private void AddBase(byte alpha)
        {
            // Deep night tinted by the first color, so light pieces read well on top and icons stay clear.
            WpfColor top = A(AuraColorMath.MixVibrant(WpfColor.FromRgb(10, 12, 22), _cols[0], 0.10), alpha);
            WpfColor bottom = A(AuraColorMath.MixVibrant(WpfColor.FromRgb(6, 8, 14), _cols[_cols.Length - 1], 0.08), alpha);
            var g = new LinearGradientBrush(top, bottom, 90);
            _group.Children.Add(new GeometryDrawing(g, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
        }

        private void Build()
        {
            var rnd = new Random(7);
            switch (_mode)
            {
                case "Aurora":
                    AddBase(235);
                    for (int i = 0; i < 3; i++)
                    {
                        var geo = new StreamGeometry();
                        WpfColor c = Pal(i / 2.0);
                        var brush = MakeAcross(c, 150);
                        var d = new GeometryDrawing(brush, null, geo);
                        _ribbons.Add(geo);
                        _ribbonDrawings.Add(d);
                        _group.Children.Add(d);
                    }
                    break;
                case "RgbFlow":
                    _flow = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat };
                    for (int i = 0; i <= _cols.Length; i++)
                        _flow.GradientStops.Add(new GradientStop(Dim(_cols[i % _cols.Length], 0.78), i / (double)_cols.Length));
                    _group.Children.Add(new GeometryDrawing(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    // A soft dark veil across the middle keeps icons readable over bright colors.
                    var veil = new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(0, 0.5) : new WpfPoint(0.5, 0), EndPoint = _vertical ? new WpfPoint(1, 0.5) : new WpfPoint(0.5, 1) };
                    veil.GradientStops.Add(new GradientStop(WpfColor.FromArgb(20, 0, 0, 0), 0));
                    veil.GradientStops.Add(new GradientStop(WpfColor.FromArgb(90, 0, 0, 0), 0.5));
                    veil.GradientStops.Add(new GradientStop(WpfColor.FromArgb(20, 0, 0, 0), 1));
                    _group.Children.Add(new GeometryDrawing(veil, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    break;
                case "Plasma":
                    AddBase(235);
                    for (int i = 0; i < 4; i++)
                    {
                        var rg = new RadialGradientBrush();
                        WpfColor c = Cyc(i / 4.0);
                        rg.GradientStops.Add(new GradientStop(A(c, 175), 0));
                        rg.GradientStops.Add(new GradientStop(A(c, 60), 0.55));
                        rg.GradientStops.Add(new GradientStop(A(c, 0), 1));
                        double r = Math.Max(Short * 0.95, Long * 0.24);
                        var e = new EllipseGeometry(new WpfPoint(0, 0), r, r);
                        _blobs.Add(e);
                        _group.Children.Add(new GeometryDrawing(rg, null, e));
                    }
                    break;
                case "Rain":
                    AddBase(240);
                    int n = (int)Math.Max(10, Math.Min(34, (_w * _h) / 900.0));
                    for (int i = 0; i < n; i++)
                    {
                        double len = Math.Min(_h * 0.55, 14 + rnd.NextDouble() * 30);
                        double x = (i + 0.2 + rnd.NextDouble() * 0.6) / n * _w;
                        double speed = 55 + rnd.NextDouble() * 85;
                        WpfColor c = Cyc(rnd.NextDouble());
                        var lg = new LinearGradientBrush { StartPoint = new WpfPoint(0.5, 0), EndPoint = new WpfPoint(0.5, 1) };
                        lg.GradientStops.Add(new GradientStop(A(c, 0), 0));
                        lg.GradientStops.Add(new GradientStop(A(c, 150), 0.75));
                        lg.GradientStops.Add(new GradientStop(A(AuraColorMath.MixVibrant(c, Colors.White, 0.45), 240), 1));
                        var rect = new RectangleGeometry(new Rect(x, 0, 1.8, len), 0.9, 0.9);
                        _streaks.Add(rect);
                        _streakInfo.Add(new[] { x, speed, len, rnd.NextDouble() * (_h + len) });
                        _group.Children.Add(new GeometryDrawing(lg, null, rect));
                    }
                    break;
                case "Breathe":
                    _flow = new LinearGradientBrush { StartPoint = P(0, 0.5), EndPoint = P(1, 0.5), MappingMode = BrushMappingMode.Absolute };
                    for (int i = 0; i < 5; i++) _flow.GradientStops.Add(new GradientStop(_cols[0], i / 4.0));
                    _group.Children.Add(new GeometryDrawing(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    break;
                case "Stars":
                    AddBase(245);
                    var neb = new RadialGradientBrush();
                    neb.GradientStops.Add(new GradientStop(A(_cols[0], 70), 0));
                    neb.GradientStops.Add(new GradientStop(A(_cols[_cols.Length - 1], 30), 0.6));
                    neb.GradientStops.Add(new GradientStop(A(_cols[0], 0), 1));
                    _group.Children.Add(new GeometryDrawing(neb, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    int stars = (int)Math.Max(14, Math.Min(60, (_w * _h) / 520.0));
                    for (int i = 0; i < stars; i++)
                    {
                        double r = 0.6 + rnd.NextDouble() * 1.1;
                        var pt = new WpfPoint(rnd.NextDouble() * _w, rnd.NextDouble() * _h);
                        var sb = new SolidColorBrush(AuraColorMath.MixVibrant(Colors.White, Cyc(rnd.NextDouble()), 0.35));
                        var d = new GeometryDrawing(sb, null, new EllipseGeometry(pt, r, r));
                        _starBrushes.Add(sb);
                        _starInfo.Add(new[] { rnd.NextDouble() * Math.PI * 2, 0.6 + rnd.NextDouble() * 1.8 });
                        _stars.Add(d);
                        _group.Children.Add(d);
                    }
                    break;
                case "Fireflies":
                    AddBase(245);
                    int flies = (int)Math.Max(8, Math.Min(26, Long / 22.0));
                    for (int i = 0; i < flies; i++)
                    {
                        WpfColor c = Cyc(i / (double)flies + rnd.NextDouble() * 0.2);
                        var rg = new RadialGradientBrush();
                        rg.GradientStops.Add(new GradientStop(A(AuraColorMath.MixVibrant(c, Colors.White, 0.35), 230), 0));
                        rg.GradientStops.Add(new GradientStop(A(c, 110), 0.35));
                        rg.GradientStops.Add(new GradientStop(A(c, 0), 1));
                        double r = Math.Max(3.0, Short * (0.07 + rnd.NextDouble() * 0.07));
                        var e = new EllipseGeometry(new WpfPoint(0, 0), r, r);
                        var d = new GeometryDrawing(rg, null, e);
                        _flies.Add(e);
                        _flyDrawings.Add(d);
                        _flyInfo.Add(new[] { rnd.NextDouble(), 0.15 + rnd.NextDouble() * 0.7, (6 + rnd.NextDouble() * 14) * (rnd.Next(2) == 0 ? 1 : -1),
                            rnd.NextDouble() * Math.PI * 2, 0.4 + rnd.NextDouble() * 0.8, 0.5 + rnd.NextDouble() * 1.2 });
                        _group.Children.Add(d);
                    }
                    break;
                case "Waves":
                    AddBase(240);
                    for (int i = 0; i < 3; i++)
                    {
                        var geo = new StreamGeometry();
                        WpfColor c = Pal(i / 2.0);
                        var lg = new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(1, 0.5) : new WpfPoint(0.5, 0), EndPoint = _vertical ? new WpfPoint(0, 0.5) : new WpfPoint(0.5, 1) };
                        lg.GradientStops.Add(new GradientStop(A(c, (byte)(70 + 25 * i)), 0));
                        lg.GradientStops.Add(new GradientStop(A(Dim(c, 0.55), (byte)(120 + 30 * i)), 1));
                        _waves.Add(geo);
                        _group.Children.Add(new GeometryDrawing(lg, null, geo));
                    }
                    break;
                case "Sweep":
                    _flow = new LinearGradientBrush { StartPoint = P(0, 0.5), EndPoint = P(1, 0.5), MappingMode = BrushMappingMode.Absolute };
                    for (int i = 0; i < _cols.Length; i++)
                        _flow.GradientStops.Add(new GradientStop(Dim(_cols[i], 0.42), _cols.Length == 1 ? 0 : i / (double)(_cols.Length - 1)));
                    _group.Children.Add(new GeometryDrawing(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    var shine = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute };
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, 255, 255, 255), 0));
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(70, 255, 255, 255), 0.5));
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, 255, 255, 255), 1));
                    _sweepDrawing = new GeometryDrawing(shine, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    _group.Children.Add(_sweepDrawing);
                    break;
                default:
                    AddBase(235);
                    break;
            }
        }

        /// <summary>A brush that is clear at both long edges and bright in the middle of the case's short side.</summary>
        private LinearGradientBrush MakeAcross(WpfColor c, byte peak)
        {
            var b = new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(0, 0.5) : new WpfPoint(0.5, 0), EndPoint = _vertical ? new WpfPoint(1, 0.5) : new WpfPoint(0.5, 1) };
            b.GradientStops.Add(new GradientStop(A(c, 0), 0));
            b.GradientStops.Add(new GradientStop(A(c, peak), 0.5));
            b.GradientStops.Add(new GradientStop(A(c, 0), 1));
            return b;
        }

        /// <summary>Moves the picture forward by <paramref name="dt"/> seconds (already scaled by the speed setting).</summary>
        internal void Step(double dt)
        {
            _t += dt;
            double t = _t;
            switch (_mode)
            {
                case "Aurora":
                    for (int i = 0; i < _ribbons.Count; i++)
                    {
                        double ph = t * (0.35 + 0.12 * i) + i * 2.1;
                        double center = 0.5 + 0.16 * Math.Sin(t * 0.21 + i * 1.7);
                        using (var ctx = _ribbons[i].Open())
                        {
                            const int N = 30;
                            var top = new WpfPoint[N + 1];
                            var bot = new WpfPoint[N + 1];
                            for (int k = 0; k <= N; k++)
                            {
                                double u = -0.04 + 1.08 * k / N;
                                double wave = 0.20 * Math.Sin(u * (5.0 + i * 1.4) + ph) + 0.07 * Math.Sin(u * 13.0 - ph * 1.6);
                                double thick = 0.22 + 0.12 * Math.Sin(u * 7.0 + ph * 0.7 + i);
                                top[k] = P(u, center + wave - thick);
                                bot[k] = P(u, center + wave + thick);
                            }
                            ctx.BeginFigure(top[0], true, true);
                            for (int k = 1; k <= N; k++) ctx.LineTo(top[k], false, false);
                            for (int k = N; k >= 0; k--) ctx.LineTo(bot[k], false, false);
                        }
                        // Each curtain slowly drifts through the colors and breathes.
                        var br = (LinearGradientBrush)_ribbonDrawings[i].Brush;
                        WpfColor c = Cyc(i / 3.0 + t * 0.03);
                        byte peak = (byte)(95 + 80 * (0.5 + 0.5 * Math.Sin(t * 0.8 + i * 2.0)));
                        br.GradientStops[0].Color = A(c, 0);
                        br.GradientStops[1].Color = A(AuraColorMath.MixVibrant(c, Colors.White, 0.12), peak);
                        br.GradientStops[2].Color = A(c, 0);
                    }
                    break;
                case "RgbFlow":
                {
                    double period = Math.Max(120.0, Long * 0.9);
                    double off = (t * 60.0) % period;
                    if (_vertical) { _flow.StartPoint = new WpfPoint(0, off); _flow.EndPoint = new WpfPoint(0, off + period); }
                    else { _flow.StartPoint = new WpfPoint(off, 0); _flow.EndPoint = new WpfPoint(off + period, 0); }
                    break;
                }
                case "Plasma":
                    for (int i = 0; i < _blobs.Count; i++)
                    {
                        double u = 0.5 + 0.48 * Math.Sin(t * (0.23 + 0.07 * i) + i * 1.9);
                        double v = 0.5 + 0.45 * Math.Sin(t * (0.37 + 0.05 * i) + i * 0.8);
                        _blobs[i].Center = P(u, v);
                    }
                    break;
                case "Rain":
                    for (int i = 0; i < _streaks.Count; i++)
                    {
                        var info = _streakInfo[i];
                        double span = _h + info[2];
                        double y = ((info[3] + t * info[1]) % span) - info[2];
                        _streaks[i].Rect = new Rect(info[0], y, 1.8, info[2]);
                    }
                    break;
                case "Breathe":
                {
                    double level = 0.40 + 0.42 * (0.5 - 0.5 * Math.Cos(t * 1.1));
                    for (int i = 0; i < _flow.GradientStops.Count; i++)
                        _flow.GradientStops[i].Color = Dim(Cyc(i / 4.0 * 0.6 + t * 0.04), level);
                    break;
                }
                case "Stars":
                    for (int i = 0; i < _starBrushes.Count; i++)
                    {
                        var info = _starInfo[i];
                        double s = Math.Sin(info[0] + t * info[1]);
                        _starBrushes[i].Opacity = 0.18 + 0.82 * s * s;
                    }
                    break;
                case "Fireflies":
                    for (int i = 0; i < _flies.Count; i++)
                    {
                        var info = _flyInfo[i];
                        double u = info[0] + t * info[2] / Long;
                        u = u - Math.Floor(u);
                        double v = info[1] + 0.12 * Math.Sin(info[3] + t * info[4]);
                        _flies[i].Center = P(-0.05 + 1.1 * u, v);
                        double pulse = 0.5 + 0.5 * Math.Sin(info[3] * 1.7 + t * info[5]);
                        _flyDrawings[i].Brush.Opacity = 0.25 + 0.75 * pulse * pulse;
                    }
                    break;
                case "Waves":
                    for (int i = 0; i < _waves.Count; i++)
                    {
                        double baseLine = 0.40 + 0.17 * i;
                        double ph = t * (0.55 + 0.25 * i) * (i % 2 == 0 ? 1 : -1) + i * 1.3;
                        using (var ctx = _waves[i].Open())
                        {
                            const int N = 28;
                            ctx.BeginFigure(P(-0.02, 1.02), true, true);
                            for (int k = 0; k <= N; k++)
                            {
                                double u = -0.02 + 1.04 * k / N;
                                double y = baseLine + 0.08 * Math.Sin(u * (6.0 + i * 2.0) + ph) + 0.04 * Math.Sin(u * 15.0 - ph * 1.3);
                                ctx.LineTo(P(u, y), false, false);
                            }
                            ctx.LineTo(P(1.02, 1.02), false, false);
                        }
                    }
                    break;
                case "Sweep":
                {
                    // A soft shine crosses the case about every five seconds, then rests.
                    const double cycle = 5.0;
                    double phase = (t % cycle) / cycle;
                    double band = Math.Max(60.0, Long * 0.35);
                    double pos = -band + (Long + band * 2) * Math.Min(1.0, phase / 0.6);
                    var shine = (LinearGradientBrush)_sweepDrawing.Brush;
                    if (_vertical) { shine.StartPoint = new WpfPoint(0, pos - band / 2); shine.EndPoint = new WpfPoint(0, pos + band / 2); }
                    else { shine.StartPoint = new WpfPoint(pos - band / 2, 0); shine.EndPoint = new WpfPoint(pos + band / 2, 0); }
                    break;
                }
            }
        }
    }
}
