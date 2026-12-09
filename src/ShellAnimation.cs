using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;

namespace DockApp
{
    /// <summary>How a case animation is drawn, apart from its mode and colors.</summary>
    internal struct ShellAnimOptions
    {
        /// <summary>0.25 very soft .. 1.0 vivid.</summary>
        public double Intensity;
        /// <summary>How many pieces (drops, stars, bars, bubbles…): 0.3 few .. 2.0 many.</summary>
        public double Amount;
        /// <summary>Runs the other way along the dock.</summary>
        public bool Reverse;
        /// <summary>Leaves out the dark band under the icons (for previews without icons).</summary>
        public bool NoIconLane;

        public static ShellAnimOptions Default { get { return new ShellAnimOptions { Intensity = 1.0, Amount = 1.0 }; } }
    }

    /// <summary>
    /// Moving case background ("Kasa animasyonu"). One mutable DrawingBrush is built per case size and
    /// its pieces are moved in place each step, so a frame costs a few property writes and few new objects.
    /// "Along" is the dock's long side, "across" its short side, so every mode fits horizontal and vertical docks.
    /// </summary>
    internal sealed class ShellAnimator
    {
        /// <summary>Animation keys in menu order. "Off" is not listed.</summary>
        internal static readonly string[] Modes =
        {
            "Aurora", "Plasma", "Waves", "RgbFlow", "Marquee", "Breathe", "Sweep", "Visor", "Comet",
            "Equalizer", "Fire", "Rain", "Bubbles", "Ripple", "Fireflies", "Stars", "Mosaic", "Lava", "GlassRain", "Sea", "Leaves"
        };

        internal static bool IsOn(string mode)
        {
            if (string.IsNullOrWhiteSpace(mode)) return false;
            foreach (var m in Modes) if (string.Equals(m, mode, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal readonly DrawingBrush Brush;
        internal readonly double Intensity;
        private readonly string _mode;
        private readonly WpfColor[] _cols;
        private readonly bool _vertical;
        private readonly double _w, _h, _amount;
        private readonly DrawingGroup _group = new DrawingGroup();
        private double _t;

        // Pieces moved each step; which ones are used depends on the mode.
        private readonly List<StreamGeometry> _paths = new List<StreamGeometry>();
        private readonly List<GeometryDrawing> _drawings = new List<GeometryDrawing>();
        private readonly List<EllipseGeometry> _ellipses = new List<EllipseGeometry>();
        private readonly List<RectangleGeometry> _rects = new List<RectangleGeometry>();
        private readonly List<double[]> _info = new List<double[]>();
        private readonly List<SolidColorBrush> _solids = new List<SolidColorBrush>();
        private readonly List<Pen> _pens = new List<Pen>();
        private LinearGradientBrush _flow;
        private double[] _peaks;
        private double[] _follow;
        private double? _pointer;
        private double _realDt;
        private readonly bool _reverse;

        /// <summary>True for modes that react to the pointer, so the dock keeps feeding it.</summary>
        internal bool FollowsPointer { get { return _mode == "Visor"; } }

        /// <summary>Where the bright core is along the case (0..1, in the dock's own direction), or -1.</summary>
        internal double CoreForTest { get { return _follow == null ? -1 : (_reverse ? 1.0 - _follow[0] : _follow[0]); } }

        /// <summary>
        /// Where the pointer is along the case (0..1), or null when it is away. Modes that react to the pointer chase it.
        /// </summary>
        internal void SetPointer(double? along)
        {
            if (along.HasValue && _reverse) along = 1.0 - along.Value;
            _pointer = along.HasValue ? Math.Max(0.0, Math.Min(1.0, along.Value)) : (double?)null;
        }

        internal ShellAnimator(string mode, IList<WpfColor> colors, bool vertical, double w, double h, double startTime)
            : this(mode, colors, vertical, w, h, startTime, ShellAnimOptions.Default)
        {
        }

        internal ShellAnimator(string mode, IList<WpfColor> colors, bool vertical, double w, double h, double startTime, double intensity)
            : this(mode, colors, vertical, w, h, startTime, new ShellAnimOptions { Intensity = intensity, Amount = 1.0 })
        {
        }

        /// <param name="options">Lower intensity mutes and darkens the colors and shades the lane under the icons,
        /// so the animation stays a background.</param>
        internal ShellAnimator(string mode, IList<WpfColor> colors, bool vertical, double w, double h, double startTime, ShellAnimOptions options)
        {
            Intensity = Math.Max(0.25, Math.Min(1.0, options.Intensity <= 0 ? 1.0 : options.Intensity));
            _amount = Math.Max(0.3, Math.Min(2.0, options.Amount <= 0 ? 1.0 : options.Amount));
            _reverse = options.Reverse;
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
            if (!options.NoIconLane) AddIconLaneShade();
            Brush = new DrawingBrush(_group)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, _w, _h)
            };
            if (options.Reverse)
                Brush.RelativeTransform = _vertical ? new ScaleTransform(1, -1, 0.5, 0.5) : new ScaleTransform(-1, 1, 0.5, 0.5);
            Step(0.0);
        }

        internal double Time { get { return _t; } }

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
            var veil = Across();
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

        /// <summary>Rectangle from along/across ranges in 0..1.</summary>
        private Rect R(double u0, double u1, double v0, double v1)
        {
            return new Rect(P(Math.Min(u0, u1), Math.Min(v0, v1)), P(Math.Max(u0, u1), Math.Max(v0, v1)));
        }

        private int Count(double baseCount, int min, int max)
        {
            return (int)Math.Max(min, Math.Min(max, Math.Round(baseCount * _amount)));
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
        private static WpfColor A(WpfColor c, double a) { return WpfColor.FromArgb((byte)Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        private static WpfColor Dim(WpfColor c, double k)
        {
            return WpfColor.FromRgb((byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k));
        }

        private static WpfColor Lighter(WpfColor c, double k) { return AuraColorMath.MixVibrant(c, Colors.White, k); }

        /// <summary>Small stable pseudo-random number in 0..1 for piece <paramref name="i"/> and round <paramref name="k"/>.</summary>
        private static double Hash(int i, long k, int salt)
        {
            unchecked
            {
                long x = i * 73856093L ^ k * 19349663L ^ salt * 83492791L;
                x = (x ^ (x >> 13)) * 1274126177L;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / (double)0xFFFFFF;
            }
        }

        /// <summary>A gradient brush that runs across the short side of the case.</summary>
        private LinearGradientBrush Across()
        {
            return new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(0, 0.5) : new WpfPoint(0.5, 0), EndPoint = _vertical ? new WpfPoint(1, 0.5) : new WpfPoint(0.5, 1) };
        }

        /// <summary>A gradient brush that runs from the top of the screen to the bottom.</summary>
        private static LinearGradientBrush Down()
        {
            return new LinearGradientBrush { StartPoint = new WpfPoint(0.5, 0), EndPoint = new WpfPoint(0.5, 1) };
        }

        /// <summary>A gradient brush that runs along the long side of the case.</summary>
        private LinearGradientBrush Along()
        {
            return new LinearGradientBrush { StartPoint = _vertical ? new WpfPoint(0.5, 0) : new WpfPoint(0, 0.5), EndPoint = _vertical ? new WpfPoint(0.5, 1) : new WpfPoint(1, 0.5) };
        }

        private void AddBase(byte alpha)
        {
            // Deep night tinted by the first color, so light pieces read well on top and icons stay clear.
            WpfColor top = A(AuraColorMath.MixVibrant(WpfColor.FromRgb(10, 12, 22), _cols[0], 0.10), alpha);
            WpfColor bottom = A(AuraColorMath.MixVibrant(WpfColor.FromRgb(6, 8, 14), _cols[_cols.Length - 1], 0.08), alpha);
            var g = new LinearGradientBrush(top, bottom, 90);
            _group.Children.Add(new GeometryDrawing(g, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
        }

        private GeometryDrawing Add(Brush fill, Pen pen, Geometry geo)
        {
            var d = new GeometryDrawing(fill, pen, geo);
            _group.Children.Add(d);
            return d;
        }

        private static RadialGradientBrush Glow(WpfColor core, WpfColor mid, byte coreA, byte midA)
        {
            var rg = new RadialGradientBrush();
            rg.GradientStops.Add(new GradientStop(A(core, coreA), 0));
            rg.GradientStops.Add(new GradientStop(A(mid, midA), 0.4));
            rg.GradientStops.Add(new GradientStop(A(mid, (byte)0), 1));
            return rg;
        }

        private void Build()
        {
            var rnd = new Random(7);
            switch (_mode)
            {
                case "Aurora":
                    AddBase(235);
                    for (int i = 0, n = Count(3, 2, 5); i < n; i++)
                    {
                        var geo = new StreamGeometry();
                        var brush = Across();
                        WpfColor c = Pal(i / Math.Max(1.0, n - 1.0));
                        brush.GradientStops.Add(new GradientStop(A(c, (byte)0), 0));
                        brush.GradientStops.Add(new GradientStop(A(c, (byte)150), 0.5));
                        brush.GradientStops.Add(new GradientStop(A(c, (byte)0), 1));
                        _paths.Add(geo);
                        _drawings.Add(Add(brush, null, geo));
                    }
                    break;
                case "RgbFlow":
                    _flow = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat };
                    for (int i = 0; i <= _cols.Length; i++)
                        _flow.GradientStops.Add(new GradientStop(Dim(_cols[i % _cols.Length], 0.78), i / (double)_cols.Length));
                    Add(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    break;
                case "Plasma":
                    AddBase(235);
                    for (int i = 0, n = Count(4, 2, 8); i < n; i++)
                    {
                        WpfColor c = Cyc(i / (double)n);
                        double r = Math.Max(Short * 0.95, Long * 0.24 / Math.Sqrt(_amount));
                        var e = new EllipseGeometry(new WpfPoint(0, 0), r, r);
                        _ellipses.Add(e);
                        Add(Glow(c, c, 175, 60), null, e);
                    }
                    break;
                case "Rain":
                    AddBase(240);
                    for (int i = 0, n = Count(Math.Max(10, Math.Min(34, (_w * _h) / 900.0)), 4, 70); i < n; i++)
                    {
                        // Drops always fall down the screen: across a horizontal dock, along a vertical one.
                        double len = _vertical ? 16 + rnd.NextDouble() * 40 : Math.Min(Short * 0.55, 14 + rnd.NextDouble() * 30);
                        double u = (i + 0.2 + rnd.NextDouble() * 0.6) / n;
                        double speed = (55 + rnd.NextDouble() * 85) * (_vertical ? 1.8 : 1.0);
                        WpfColor c = Cyc(rnd.NextDouble());
                        var lg = Down();
                        lg.GradientStops.Add(new GradientStop(A(c, (byte)0), 0));
                        lg.GradientStops.Add(new GradientStop(A(c, (byte)150), 0.75));
                        lg.GradientStops.Add(new GradientStop(A(Lighter(c, 0.45), (byte)240), 1));
                        var rect = new RectangleGeometry(new Rect(), 0.9, 0.9);
                        _rects.Add(rect);
                        _info.Add(new[] { u, speed, len, rnd.NextDouble() * (_h + len) });
                        Add(lg, null, rect);
                    }
                    break;
                case "Breathe":
                    _flow = new LinearGradientBrush { StartPoint = P(0, 0.5), EndPoint = P(1, 0.5), MappingMode = BrushMappingMode.Absolute };
                    for (int i = 0; i < 5; i++) _flow.GradientStops.Add(new GradientStop(_cols[0], i / 4.0));
                    Add(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    break;
                case "Stars":
                {
                    AddBase(245);
                    var neb = new RadialGradientBrush();
                    neb.GradientStops.Add(new GradientStop(A(_cols[0], (byte)70), 0));
                    neb.GradientStops.Add(new GradientStop(A(_cols[_cols.Length - 1], (byte)30), 0.6));
                    neb.GradientStops.Add(new GradientStop(A(_cols[0], (byte)0), 1));
                    Add(neb, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    for (int i = 0, n = Count(Math.Max(14, Math.Min(60, (_w * _h) / 520.0)), 6, 120); i < n; i++)
                    {
                        double r = 0.6 + rnd.NextDouble() * 1.1;
                        var pt = new WpfPoint(rnd.NextDouble() * _w, rnd.NextDouble() * _h);
                        var sb = new SolidColorBrush(AuraColorMath.MixVibrant(Colors.White, Cyc(rnd.NextDouble()), 0.35));
                        _solids.Add(sb);
                        _info.Add(new[] { rnd.NextDouble() * Math.PI * 2, 0.6 + rnd.NextDouble() * 1.8 });
                        Add(sb, null, new EllipseGeometry(pt, r, r));
                    }
                    break;
                }
                case "Fireflies":
                    AddBase(245);
                    for (int i = 0, n = Count(Math.Max(8, Math.Min(26, Long / 22.0)), 4, 52); i < n; i++)
                    {
                        WpfColor c = Cyc(i / (double)n + rnd.NextDouble() * 0.2);
                        double r = Math.Max(3.0, Short * (0.07 + rnd.NextDouble() * 0.07));
                        var e = new EllipseGeometry(new WpfPoint(0, 0), r, r);
                        _ellipses.Add(e);
                        _drawings.Add(Add(Glow(Lighter(c, 0.35), c, 230, 110), null, e));
                        _info.Add(new[] { rnd.NextDouble(), 0.15 + rnd.NextDouble() * 0.7, (6 + rnd.NextDouble() * 14) * (rnd.Next(2) == 0 ? 1 : -1),
                            rnd.NextDouble() * Math.PI * 2, 0.4 + rnd.NextDouble() * 0.8, 0.5 + rnd.NextDouble() * 1.2 });
                    }
                    break;
                case "Waves":
                    AddBase(240);
                    for (int i = 0, n = Count(3, 2, 5); i < n; i++)
                    {
                        var geo = new StreamGeometry();
                        WpfColor c = Pal(i / Math.Max(1.0, n - 1.0));
                        var lg = Down();
                        lg.GradientStops.Add(new GradientStop(A(c, (byte)(70 + 25 * Math.Min(i, 4))), 0));
                        lg.GradientStops.Add(new GradientStop(A(Dim(c, 0.55), (byte)(120 + 25 * Math.Min(i, 4))), 1));
                        _paths.Add(geo);
                        _info.Add(new[] { 0.40 + 0.5 * i / Math.Max(1.0, n) });
                        Add(lg, null, geo);
                    }
                    break;
                case "Sweep":
                {
                    _flow = new LinearGradientBrush { StartPoint = P(0, 0.5), EndPoint = P(1, 0.5), MappingMode = BrushMappingMode.Absolute };
                    for (int i = 0; i < _cols.Length; i++)
                        _flow.GradientStops.Add(new GradientStop(Dim(_cols[i], 0.42), i / (double)(_cols.Length - 1)));
                    Add(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    var shine = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute };
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, 255, 255, 255), 0));
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(70, 255, 255, 255), 0.5));
                    shine.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, 255, 255, 255), 1));
                    _drawings.Add(Add(shine, null, new RectangleGeometry(new Rect(0, 0, _w, _h))));
                    break;
                }
                case "Marquee":
                {
                    // Neon stripes slanted across the case, gliding along it like a barber pole.
                    AddBase(250);
                    _flow = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, SpreadMethod = GradientSpreadMethod.Repeat };
                    int n = _cols.Length;
                    for (int i = 0; i < n; i++)
                    {
                        double a = i / (double)n, b = (i + 1) / (double)n, span = b - a;
                        WpfColor c = _cols[i];
                        _flow.GradientStops.Add(new GradientStop(A(c, (byte)0), a));
                        _flow.GradientStops.Add(new GradientStop(A(c, (byte)200), a + span * 0.18));
                        _flow.GradientStops.Add(new GradientStop(A(Lighter(c, 0.15), (byte)220), a + span * 0.32));
                        _flow.GradientStops.Add(new GradientStop(A(c, (byte)0), a + span * 0.5));
                    }
                    Add(_flow, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    break;
                }
                case "Visor":
                    // A bright core with a fading trail that follows the pointer along the case.
                    AddBase(245);
                    _follow = new double[6];
                    for (int i = 0; i < _follow.Length; i++) _follow[i] = 0.5;
                    for (int i = 0; i < 6; i++)
                    {
                        var lg = Along();
                        lg.GradientStops.Add(new GradientStop(A(_cols[0], (byte)0), 0));
                        lg.GradientStops.Add(new GradientStop(A(_cols[0], (byte)230), 0.5));
                        lg.GradientStops.Add(new GradientStop(A(_cols[0], (byte)0), 1));
                        var rect = new RectangleGeometry(new Rect());
                        _rects.Add(rect);
                        _drawings.Add(Add(lg, null, rect));
                    }
                    break;
                case "Comet":
                    AddBase(245);
                    for (int c = 0, n = Count(2, 1, 4); c < n; c++)
                        for (int k = 0; k < 16; k++)
                        {
                            var e = new EllipseGeometry(new WpfPoint(), 1, 1);
                            var sb = new SolidColorBrush(k == 0 ? Lighter(_cols[c % _cols.Length], 0.55) : _cols[c % _cols.Length]);
                            _ellipses.Add(e);
                            _solids.Add(sb);
                            _info.Add(new double[] { c, k, n });
                            Add(sb, null, e);
                        }
                    break;
                case "Equalizer":
                {
                    AddBase(245);
                    int n = Count(Math.Max(10, Math.Min(36, Long / 14.0)), 5, 72);
                    _peaks = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        WpfColor c = Pal(i / Math.Max(1.0, n - 1.0));
                        var lg = Across();
                        // Horizontal docks grow bars up from the bottom; vertical ones grow them out from the middle both ways.
                        lg.GradientStops.Add(new GradientStop(A(Lighter(c, 0.35), (byte)235), 0));
                        if (_vertical) lg.GradientStops.Add(new GradientStop(A(Dim(c, 0.6), (byte)200), 0.5));
                        lg.GradientStops.Add(new GradientStop(_vertical ? A(Lighter(c, 0.35), (byte)235) : A(Dim(c, 0.6), (byte)200), 1));
                        var bar = new RectangleGeometry(new Rect(), 1.5, 1.5);
                        var cap = new RectangleGeometry(new Rect(), 1, 1);
                        var cap2 = new RectangleGeometry(new Rect(), 1, 1);
                        _rects.Add(bar);
                        _rects.Add(cap);
                        _rects.Add(cap2);
                        _info.Add(new[] { rnd.NextDouble() * 10, 1.3 + rnd.NextDouble() * 1.6, 2.1 + rnd.NextDouble() * 2.3 });
                        Add(lg, null, bar);
                        var capBrush = new SolidColorBrush(A(Lighter(c, 0.6), (byte)230));
                        Add(capBrush, null, cap);
                        Add(capBrush, null, cap2);
                    }
                    break;
                }
                case "Fire":
                {
                    AddBase(250);
                    // Horizontal docks burn from the bottom; vertical ones from both long edges, leaning upward.
                    var ember = Across();
                    if (_vertical) ember.GradientStops.Add(new GradientStop(A(Dim(_cols[0], 0.8), (byte)170), 0));
                    ember.GradientStops.Add(new GradientStop(A(_cols[0], (byte)0), _vertical ? 0.3 : 0.35));
                    if (_vertical) ember.GradientStops.Add(new GradientStop(A(_cols[0], (byte)0), 0.7));
                    ember.GradientStops.Add(new GradientStop(A(Dim(_cols[0], 0.8), (byte)(_vertical ? 170 : 190)), 1));
                    Add(ember, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    for (int i = 0, n = Count(_vertical ? Math.Max(6, Math.Min(30, Long / (Short * 0.3))) : Math.Max(6, Math.Min(24, Long / 26.0)), 3, 60); i < n; i++)
                    {
                        WpfColor c = Cyc(i / (double)n * 0.999);
                        bool left = _vertical && i % 2 == 1;  // vertical: odd flames burn from the left edge
                        var lg = Across();
                        lg.GradientStops.Add(new GradientStop(A(Lighter(c, left ? 0.55 : 0.25), (byte)(left ? 235 : 0)), 0));
                        lg.GradientStops.Add(new GradientStop(A(c, (byte)170), left ? 0.45 : 0.55));
                        lg.GradientStops.Add(new GradientStop(A(Lighter(c, left ? 0.25 : 0.55), (byte)(left ? 0 : 235)), 1));
                        var geo = new StreamGeometry();
                        _paths.Add(geo);
                        double half = _vertical ? Short * 0.3 * (1.0 + rnd.NextDouble() * 0.6) / Long : 0.5 / n * (1.2 + rnd.NextDouble() * 0.8);
                        _info.Add(new[] { (i + 0.5 + (rnd.NextDouble() - 0.5) * 0.6) / n, half, rnd.NextDouble() * 20, 2.0 + rnd.NextDouble() * 2.5, left ? 1 : 0 });
                        Add(lg, null, geo);
                    }
                    break;
                }
                case "Bubbles":
                    AddBase(245);
                    for (int i = 0, n = Count(Math.Max(8, Math.Min(30, Long / 18.0)), 4, 60); i < n; i++)
                    {
                        WpfColor c = Cyc(rnd.NextDouble());
                        double r = Math.Max(2.5, Short * (0.06 + rnd.NextDouble() * 0.1));
                        var e = new EllipseGeometry(new WpfPoint(), r, r);
                        var fill = new RadialGradientBrush { GradientOrigin = new WpfPoint(0.35, 0.3) };
                        fill.GradientStops.Add(new GradientStop(A(Colors.White, (byte)120), 0));
                        fill.GradientStops.Add(new GradientStop(A(c, (byte)40), 0.55));
                        fill.GradientStops.Add(new GradientStop(A(c, (byte)90), 1));
                        _ellipses.Add(e);
                        _info.Add(new[] { rnd.NextDouble(), 8 + rnd.NextDouble() * 16, rnd.NextDouble() * 100, r, rnd.NextDouble() * 6 });
                        Add(fill, new Pen(new SolidColorBrush(A(Lighter(c, 0.4), (byte)200)), 0.9), e);
                    }
                    break;
                case "Ripple":
                    AddBase(245);
                    for (int i = 0, n = Count(Math.Max(2, Math.Min(6, Long / 120.0)), 1, 12); i < n; i++)
                        for (int ring = 0; ring < 2; ring++)
                        {
                            var e = new EllipseGeometry(new WpfPoint(), 1, 1);
                            var pen = new Pen(new SolidColorBrush(_cols[0]), 1.6);
                            _ellipses.Add(e);
                            _pens.Add(pen);
                            _info.Add(new[] { i, ring, 2.6 + Hash(i, 0, 3) * 1.6 });
                            Add(null, pen, e);
                        }
                    break;
                case "Mosaic":
                {
                    AddBase(250);
                    int rows = Math.Max(2, Math.Min(6, (int)Math.Round(3 * Math.Sqrt(_amount))));
                    double cell = Short / rows;
                    int cols = Math.Max(3, (int)Math.Ceiling(Long / cell));
                    double gap = Math.Max(1.0, cell * 0.12);
                    for (int r = 0; r < rows; r++)
                        for (int c = 0; c < cols; c++)
                        {
                            var sb = new SolidColorBrush(Colors.Transparent);
                            _solids.Add(sb);
                            _info.Add(new[] { c, r, Hash(c, r, 1) * 10, 0.35 + Hash(c, r, 2) * 0.5 });
                            Add(sb, null, new RectangleGeometry(R((c * cell + gap / 2) / Long, ((c + 1) * cell - gap / 2) / Long,
                                (r * cell + gap / 2) / Short, ((r + 1) * cell - gap / 2) / Short), cell * 0.18, cell * 0.18));
                        }
                    break;
                }
                case "Lava":
                {
                    // A lava lamp: big soft blobs rise and sink slowly in warm glowing liquid.
                    var liquid = Down();
                    liquid.GradientStops.Add(new GradientStop(Dim(_cols[0], 0.55), 0));
                    liquid.GradientStops.Add(new GradientStop(Dim(_cols[_cols.Length - 1], 0.35), 1));
                    Add(liquid, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    for (int i = 0, n = Count(_vertical ? 4 : Math.Max(4, Math.Min(10, Long / 70.0)), 2, 20); i < n; i++)
                    {
                        WpfColor c = Lighter(Cyc(i / (double)n + 0.5), 0.2);
                        double r = _vertical ? _w * (0.28 + rnd.NextDouble() * 0.12) : Math.Max(6.0, _h * (0.24 + rnd.NextDouble() * 0.12));
                        var e = new EllipseGeometry(new WpfPoint(), r, r);
                        var fill = new RadialGradientBrush();
                        fill.GradientStops.Add(new GradientStop(A(Lighter(c, 0.35), (byte)245), 0));
                        fill.GradientStops.Add(new GradientStop(A(c, (byte)235), 0.72));
                        fill.GradientStops.Add(new GradientStop(A(c, (byte)0), 1));
                        _ellipses.Add(e);
                        _info.Add(new[] { (i + 0.5) / n + (rnd.NextDouble() - 0.5) * 0.4 / n, r, 0.10 + rnd.NextDouble() * 0.10, rnd.NextDouble() * 6.3 });
                        Add(fill, null, e);
                    }
                    break;
                }
                case "GlassRain":
                {
                    // Rain on a window: soft blurred lights behind the glass, drops that cling and now and then slide down.
                    var behind = Down();
                    behind.GradientStops.Add(new GradientStop(Dim(_cols[0], 0.45), 0));
                    behind.GradientStops.Add(new GradientStop(Dim(_cols[_cols.Length - 1], 0.30), 1));
                    Add(behind, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    for (int i = 0, n = Count(Math.Max(4, Math.Min(10, Long / 60.0)), 2, 20); i < n; i++)
                    {
                        WpfColor c = Lighter(Cyc(rnd.NextDouble()), 0.25);
                        double r = Short * (0.35 + rnd.NextDouble() * 0.35);
                        Add(Glow(c, c, 90, 45), null, new EllipseGeometry(new WpfPoint(rnd.NextDouble() * _w, rnd.NextDouble() * _h), r, r));
                    }
                    for (int i = 0, n = Count(Math.Max(14, Math.Min(50, (_w * _h) / 450.0)), 6, 100); i < n; i++)
                    {
                        double r = 1.2 + Math.Pow(rnd.NextDouble(), 2) * 3.2;
                        var e = new EllipseGeometry(new WpfPoint(), r * 0.85, r);
                        var fill = new RadialGradientBrush { GradientOrigin = new WpfPoint(0.35, 0.3) };
                        fill.GradientStops.Add(new GradientStop(WpfColor.FromArgb(200, 255, 255, 255), 0));
                        fill.GradientStops.Add(new GradientStop(WpfColor.FromArgb(60, 255, 255, 255), 0.6));
                        fill.GradientStops.Add(new GradientStop(WpfColor.FromArgb(120, 255, 255, 255), 1));
                        _ellipses.Add(e);
                        _info.Add(new[] { rnd.NextDouble() * _w, rnd.NextDouble() * _h, r, 0.05 + rnd.NextDouble() * 0.12, rnd.NextDouble() * 10 });
                        Add(fill, null, e);
                    }
                    break;
                }
                case "Sea":
                {
                    // A calm sea: light sky, a low sun and slow layered waves with soft foam.
                    var sky = Down();
                    sky.GradientStops.Add(new GradientStop(Lighter(Dim(_cols[0], 0.8), 0.25), 0));
                    sky.GradientStops.Add(new GradientStop(Dim(_cols[0], 0.55), 1));
                    Add(sky, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    Add(Glow(Lighter(_cols[_cols.Length - 1], 0.7), Lighter(_cols[_cols.Length - 1], 0.3), 230, 90), null,
                        new EllipseGeometry(_vertical ? new WpfPoint(_w * 0.5, _h * 0.12) : new WpfPoint(_w * 0.82, _h * 0.3), Short * 0.45, Short * 0.45));
                    for (int i = 0, n = 3; i < n; i++)
                    {
                        var geo = new StreamGeometry();
                        WpfColor c = Pal(1.0 - i / (n - 1.0));
                        var lg = Down();
                        lg.GradientStops.Add(new GradientStop(A(Dim(c, 0.75 - 0.12 * i), (byte)235), 0));
                        lg.GradientStops.Add(new GradientStop(A(Dim(c, 0.40 - 0.06 * i), (byte)250), 1));
                        _paths.Add(geo);
                        _info.Add(new[] { 0.50 + 0.15 * i });
                        Add(lg, new Pen(new SolidColorBrush(WpfColor.FromArgb(110, 255, 255, 255)), 1.2), geo);
                    }
                    break;
                }
                case "Leaves":
                {
                    // Leaves drifting down the screen, turning as they fall.
                    var air = Down();
                    air.GradientStops.Add(new GradientStop(Lighter(Dim(_cols[0], 0.55), 0.12), 0));
                    air.GradientStops.Add(new GradientStop(Dim(_cols[_cols.Length - 1], 0.35), 1));
                    Add(air, null, new RectangleGeometry(new Rect(0, 0, _w, _h)));
                    for (int i = 0, n = Count(Math.Max(6, Math.Min(18, Long / 40.0)), 3, 36); i < n; i++)
                    {
                        WpfColor c = Lighter(Cyc(rnd.NextDouble()), 0.15);
                        double r = Math.Max(3.0, Math.Min(9.0, Short * (0.10 + rnd.NextDouble() * 0.07)));
                        var e = new EllipseGeometry(new WpfPoint(), r, r * 0.42) { Transform = new RotateTransform() };
                        _ellipses.Add(e);
                        _info.Add(new[] { rnd.NextDouble(), 7 + rnd.NextDouble() * 9, rnd.NextDouble() * 500, r, rnd.NextDouble() * 6.3, 0.6 + rnd.NextDouble() * 0.8 });
                        var lg = new LinearGradientBrush(Lighter(c, 0.3), Dim(c, 0.7), 0);
                        Add(lg, new Pen(new SolidColorBrush(A(Dim(c, 0.5), (byte)200)), 0.6), e);
                    }
                    break;
                }
                default:
                    AddBase(235);
                    break;
            }
        }

        /// <summary>Moves the picture forward by <paramref name="dt"/> seconds (already scaled by the speed setting).</summary>
        internal void Step(double dt)
        {
            Step(dt, dt);
        }

        /// <param name="realDt">Wall-clock seconds, so chasing the pointer feels the same at every speed setting.</param>
        internal void Step(double dt, double realDt)
        {
            _realDt = realDt;
            _t += dt;
            double t = _t;
            switch (_mode)
            {
                case "Aurora":
                    for (int i = 0; i < _paths.Count; i++)
                    {
                        double ph = t * (0.35 + 0.12 * i) + i * 2.1;
                        double center = 0.5 + 0.16 * Math.Sin(t * 0.21 + i * 1.7);
                        using (var ctx = _paths[i].Open())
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
                        var br = (LinearGradientBrush)_drawings[i].Brush;
                        WpfColor c = Cyc(i / (double)_paths.Count + t * 0.03);
                        double peak = 95 + 80 * (0.5 + 0.5 * Math.Sin(t * 0.8 + i * 2.0));
                        br.GradientStops[0].Color = A(c, (byte)0);
                        br.GradientStops[1].Color = A(Lighter(c, 0.12), peak);
                        br.GradientStops[2].Color = A(c, (byte)0);
                    }
                    break;
                case "RgbFlow":
                case "Marquee":
                {
                    bool stripes = _mode == "Marquee";
                    double period = stripes ? Math.Max(40.0, Short * 1.4 * _cols.Length / Math.Sqrt(_amount)) : Math.Max(120.0, Long * 0.9);
                    double off = (t * (stripes ? 34.0 : 60.0)) % period;
                    // Marquee stripes lean by tilting the gradient direction across the case.
                    double tilt = stripes ? Short * 0.9 : 0.0;
                    if (_vertical) { _flow.StartPoint = new WpfPoint(0, off); _flow.EndPoint = new WpfPoint(tilt, off + period); }
                    else { _flow.StartPoint = new WpfPoint(off, 0); _flow.EndPoint = new WpfPoint(off + period, tilt); }
                    break;
                }
                case "Plasma":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        double u = 0.5 + 0.48 * Math.Sin(t * (0.23 + 0.07 * i) + i * 1.9);
                        double v = 0.5 + 0.45 * Math.Sin(t * (0.37 + 0.05 * i) + i * 0.8);
                        _ellipses[i].Center = P(u, v);
                    }
                    break;
                case "Rain":
                    for (int i = 0; i < _rects.Count; i++)
                    {
                        var info = _info[i];
                        double span = _h + info[2];
                        double y = ((info[3] + t * info[1]) % span) - info[2];
                        _rects[i].Rect = new Rect(info[0] * _w, y, 1.8, info[2]);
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
                    for (int i = 0; i < _solids.Count; i++)
                    {
                        var info = _info[i];
                        double s = Math.Sin(info[0] + t * info[1]);
                        _solids[i].Opacity = 0.18 + 0.82 * s * s;
                    }
                    break;
                case "Fireflies":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        var info = _info[i];
                        double u = info[0] + t * info[2] / Long;
                        u = u - Math.Floor(u);
                        double v = info[1] + 0.12 * Math.Sin(info[3] + t * info[4]);
                        _ellipses[i].Center = P(-0.05 + 1.1 * u, v);
                        double pulse = 0.5 + 0.5 * Math.Sin(info[3] * 1.7 + t * info[5]);
                        _drawings[i].Brush.Opacity = 0.25 + 0.75 * pulse * pulse;
                    }
                    break;
                case "Waves":
                case "Sea":
                    for (int i = 0; i < _paths.Count; i++)
                    {
                        double baseLine = _info[i][0];
                        double ph = t * (_mode == "Sea" ? 0.45 : 1.0) * (0.55 + 0.25 * i) * (i % 2 == 0 ? 1 : -1) + i * 1.3;
                        if (_vertical)
                        {
                            // A vertical dock fills like a glass of liquid: wavy surfaces stacked from the bottom.
                            double level = (baseLine + 0.03 * Math.Sin(t * 0.35 + i * 2.0)) * _h;
                            double amp = _w * 0.14;
                            using (var ctx = _paths[i].Open())
                            {
                                const int N = 14;
                                ctx.BeginFigure(new WpfPoint(-2, _h + 2), true, true);
                                for (int k = 0; k <= N; k++)
                                {
                                    double x = -2 + (_w + 4) * k / N;
                                    double y = level + amp * Math.Sin(x / _w * Math.PI * 2.0 + ph * 1.6) + amp * 0.5 * Math.Sin(x / _w * Math.PI * 5.0 - ph);
                                    ctx.LineTo(new WpfPoint(x, y), false, false);
                                }
                                ctx.LineTo(new WpfPoint(_w + 2, _h + 2), false, false);
                            }
                            continue;
                        }
                        using (var ctx = _paths[i].Open())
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
                    var shine = (LinearGradientBrush)_drawings[0].Brush;
                    if (_vertical) { shine.StartPoint = new WpfPoint(0, pos - band / 2); shine.EndPoint = new WpfPoint(0, pos + band / 2); }
                    else { shine.StartPoint = new WpfPoint(pos - band / 2, 0); shine.EndPoint = new WpfPoint(pos + band / 2, 0); }
                    break;
                }
                case "Visor":
                {
                    // The core chases the pointer; with the pointer away it drifts gently around the middle.
                    // Each trail piece chases the one ahead of it, so the trail stretches out when the core moves fast.
                    double bar = Math.Max(0.06, 0.14 / Math.Sqrt(_amount));
                    bool live = _pointer.HasValue;
                    double target = live ? _pointer.Value : 0.5 + 0.3 * Math.Sin(t * 0.55);
                    double fdt = live ? _realDt : dt;
                    _follow[0] += (target - _follow[0]) * (1.0 - Math.Exp(-fdt * (live ? 9.0 : 2.0)));
                    for (int i = 1; i < _follow.Length; i++)
                        _follow[i] += (_follow[i - 1] - _follow[i]) * (1.0 - Math.Exp(-fdt * 12.0));
                    for (int i = 0; i < _rects.Count; i++)
                    {
                        double center = _follow[i];
                        double size = bar * (i == 0 ? 1.0 : 1.0 + 0.15 * i);
                        _rects[i].Rect = R(center - size / 2, center + size / 2, 0, 1);
                        // The color follows the core's place along the case through the chosen colors.
                        WpfColor c = Pal(center);
                        var lg = (LinearGradientBrush)_drawings[i].Brush;
                        double a = (live ? 245 : 200) * Math.Pow(0.55, i);
                        lg.GradientStops[0].Color = A(c, (byte)0);
                        lg.GradientStops[1].Color = A(i == 0 ? Lighter(c, 0.3) : c, a);
                        lg.GradientStops[2].Color = A(c, (byte)0);
                    }
                    break;
                }                case "Comet":
                    for (int j = 0; j < _ellipses.Count; j++)
                    {
                        var info = _info[j];
                        int c = (int)info[0], k = (int)info[1], n = (int)info[2];
                        double speed = 0.16 + 0.05 * c;
                        double tt = t - k * 0.035;
                        double u = tt * speed + c / (double)n;
                        long lap = (long)Math.Floor(u);
                        u -= lap;
                        double v = 0.5 + 0.28 * Math.Sin(u * Math.PI * 2 * (1 + c % 2) + c * 1.7);
                        double r = Short * (0.11 - 0.0055 * k) * (k == 0 ? 1.0 : 0.9);
                        _ellipses[j].Center = P(-0.06 + 1.12 * u, v);
                        _ellipses[j].RadiusX = _ellipses[j].RadiusY = Math.Max(0.6, r);
                        // A new lap takes the next color.
                        WpfColor col = _cols[(int)(((lap + c) % _cols.Length + _cols.Length) % _cols.Length)];
                        _solids[j].Color = A(k == 0 ? Lighter(col, 0.55) : col, 235 * (1.0 - k / 16.0));
                    }
                    break;
                case "Equalizer":
                {
                    int n = _peaks.Length;
                    double slot = 1.0 / n;
                    for (int i = 0; i < n; i++)
                    {
                        var info = _info[i];
                        double level = 0.18 + 0.5 * Math.Pow(0.5 + 0.5 * Math.Sin(t * info[1] * 2.1 + info[0]), 2)
                            + 0.3 * Math.Pow(0.5 + 0.5 * Math.Sin(t * info[2] * 1.7 + info[0] * 2.3), 3);
                        level = Math.Min(0.96, level);
                        _peaks[i] = Math.Max(level, _peaks[i] - dt * 0.35);
                        double u0 = i * slot + slot * 0.18, u1 = (i + 1) * slot - slot * 0.18;
                        if (_vertical)
                        {
                            double half = level * 0.5, peak = Math.Min(0.49, _peaks[i] * 0.5);
                            _rects[3 * i].Rect = R(u0, u1, 0.5 - half, 0.5 + half);
                            _rects[3 * i + 1].Rect = R(u0, u1, 0.5 + peak + 0.01, 0.5 + peak + 0.05);
                            _rects[3 * i + 2].Rect = R(u0, u1, 0.5 - peak - 0.05, 0.5 - peak - 0.01);
                            continue;
                        }
                        _rects[3 * i].Rect = R(u0, u1, 1.0 - level, 1.0);
                        double cap = Math.Min(0.995, 1.0 - _peaks[i]);
                        _rects[3 * i + 1].Rect = R(u0, u1, Math.Max(0.0, cap - 0.045), cap - 0.01);
                    }
                    break;
                }
                case "Fire":
                    for (int i = 0; i < _paths.Count; i++)
                    {
                        var info = _info[i];
                        double flick = 0.55 + 0.25 * Math.Sin(t * info[3] + info[2]) + 0.2 * Math.Sin(t * info[3] * 2.3 + info[2] * 1.7);
                        double height = Math.Max(0.2, Math.Min(0.98, 0.78 * flick));
                        double half = info[1];
                        double sway = 0.25 * half * Math.Sin(t * 2.7 + info[2]);
                        double u = info[0];
                        if (_vertical)
                        {
                            // From the edge toward the middle, with the tip drifting up like a real flame.
                            bool left = info[4] > 0.5;
                            double reach = height * 0.62;
                            Func<double, double> V = d => left ? d : 1.0 - d;
                            double tipU = u - half * 1.4 + sway;
                            using (var ctx = _paths[i].Open())
                            {
                                ctx.BeginFigure(P(u - half, V(-0.02)), true, true);
                                ctx.QuadraticBezierTo(P(u - half * 1.2, V(reach * 0.55)), P(tipU, V(reach)), true, true);
                                ctx.QuadraticBezierTo(P(u + half * 0.6, V(reach * 0.5)), P(u + half, V(-0.02)), true, true);
                            }
                            continue;
                        }
                        using (var ctx = _paths[i].Open())
                        {
                            ctx.BeginFigure(P(u - half, 1.02), true, true);
                            ctx.QuadraticBezierTo(P(u - half * 0.9, 1.0 - height * 0.55), P(u + sway, 1.0 - height), true, true);
                            ctx.QuadraticBezierTo(P(u + half * 0.9, 1.0 - height * 0.55), P(u + half, 1.02), true, true);
                        }
                    }
                    break;
                case "Bubbles":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        var info = _info[i];
                        double r = info[3];
                        // Bubbles rise toward the top of the screen in both directions of the dock.
                        double travel = _h + 2 * r;
                        double y = _h + r - ((info[2] + t * info[1]) % travel);
                        double x = info[0] * _w + Math.Sin(t * 1.3 + info[4]) * r * 0.8;
                        _ellipses[i].Center = new WpfPoint(x, y);
                    }
                    break;
                case "Ripple":
                    for (int j = 0; j < _ellipses.Count; j++)
                    {
                        var info = _info[j];
                        int src = (int)info[0];
                        double period = info[2];
                        double phase = t / period + info[1] * 0.5 + src * 0.37;
                        long round = (long)Math.Floor(phase);
                        double f = phase - round;
                        // Each round the drop lands somewhere new and takes a new color.
                        double u = 0.08 + 0.84 * Hash(src, round, 5);
                        double v = 0.2 + 0.6 * Hash(src, round, 6);
                        double maxR = Math.Max(Short * 1.1, Long * 0.12);
                        double rr = 1 + f * maxR;
                        _ellipses[j].Center = P(u, v);
                        _ellipses[j].RadiusX = _ellipses[j].RadiusY = rr;
                        WpfColor c = _cols[(int)(Hash(src, round, 7) * _cols.Length) % _cols.Length];
                        ((SolidColorBrush)_pens[j].Brush).Color = A(Lighter(c, 0.2), 230 * (1 - f) * Math.Min(1.0, f * 8));
                        _pens[j].Thickness = 1.0 + 1.6 * (1 - f);
                    }
                    break;
                case "Mosaic":
                    for (int i = 0; i < _solids.Count; i++)
                    {
                        var info = _info[i];
                        double rate = info[3];
                        double phase = t * rate + info[2];
                        long round = (long)Math.Floor(phase);
                        double f = phase - round;
                        double lit = Math.Pow(Math.Max(0.0, Math.Sin(f * Math.PI)), 2.5);
                        // Only some tiles light in a round, so the grid flickers instead of pulsing together.
                        if (Hash((int)info[0] * 31 + (int)info[1], round, 8) > 0.55) lit *= 0.12;
                        WpfColor c = _cols[(int)(Hash((int)info[0], round * 7 + (int)info[1], 9) * _cols.Length) % _cols.Length];
                        _solids[i].Color = A(c, 26 + 190 * lit);
                    }
                    break;
                case "Lava":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        var info = _info[i];
                        // Rise and sink between the bottom and the top of the screen, stretching a little while moving.
                        double s = Math.Sin(t * info[2] + info[3]);
                        double r = info[1];
                        double up = 0.5 - 0.5 * s;
                        double stretch = 1.0 + 0.18 * Math.Abs(Math.Cos(t * info[2] + info[3]));
                        if (_vertical)
                            _ellipses[i].Center = new WpfPoint(_w * (0.3 + 0.4 * (0.5 + 0.5 * Math.Sin(t * 0.07 + info[3]))), r + (_h - 2 * r) * (0.5 + 0.5 * Math.Sin(t * info[2] * 0.6 + info[3] + i * 1.3)));
                        else
                            _ellipses[i].Center = new WpfPoint(info[0] * _w + Math.Sin(t * 0.09 + info[3]) * r * 0.6, r * 0.6 + (_h - r * 1.2) * up);
                        _ellipses[i].RadiusX = r / Math.Sqrt(stretch);
                        _ellipses[i].RadiusY = r * stretch;
                    }
                    break;
                case "GlassRain":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        var info = _info[i];
                        // A drop holds still, then slides a stretch down the glass, then holds again.
                        double phase = t * info[3] + info[4];
                        double round = Math.Floor(phase), f = phase - round;
                        double slide = f < 0.8 ? 0.0 : Math.Pow((f - 0.8) / 0.2, 2);
                        double travel = _h + 2 * info[2];
                        double y = (info[1] + (round + slide) * Math.Max(10.0, _h * 0.3)) % travel - info[2];
                        _ellipses[i].Center = new WpfPoint(info[0], y);
                    }
                    break;
                case "Leaves":
                    for (int i = 0; i < _ellipses.Count; i++)
                    {
                        var info = _info[i];
                        double r = info[3];
                        double travel = _h + 2 * r;
                        double y = (info[2] + t * info[1]) % travel - r;
                        double sway = _vertical ? Math.Min(12.0, _w * 0.15) : r * 2.2;
                        double x = info[0] * _w + Math.Sin(t * info[5] + info[4]) * sway;
                        var pt = new WpfPoint(x, y);
                        _ellipses[i].Center = pt;
                        var rot = (RotateTransform)_ellipses[i].Transform;
                        rot.CenterX = pt.X;
                        rot.CenterY = pt.Y;
                        rot.Angle = 35 * Math.Sin(t * info[5] * 1.3 + info[4]) + info[4] * 57;
                    }
                    break;
            }
        }
    }
}
