using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;
using IOPath = System.IO.Path;
using WpfPath = System.Windows.Shapes.Path;

namespace DockApp
{
    public partial class DockWindow : Window
    {
        private const double OuterMargin = 30.0;
        private const double EndCapPad = 14.0;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        public DockProfile Profile { get; private set; }
        private readonly DockManager _manager;

        private Grid _outerRoot;
        private Grid _shellContainer;
        private Border _shellBorder;
        private Canvas _decorCanvas;
        private Border _glossBorder;
        private const int AuraZoneCount = 20;
        private struct ShockWave
        {
            public double OriginU;
            public double Radius;
            public double Strength;
        }

        private LinearGradientBrush _auraFrameBrush;
        private readonly GradientStop[] _auraFrameStops = new GradientStop[AuraZoneCount];
        private readonly double[] _trailHeat = new double[AuraZoneCount];
        private readonly double[] _trailScratch = new double[AuraZoneCount];
        private readonly ShockWave[] _ripples = new ShockWave[4];
        private int _nextRippleSlot = 0;
        private readonly WpfColor[] _cachedAuraPalette = new WpfColor[7];
        private int _cachedAuraPaletteCount = 2;
        private DropShadowEffect _auraFrameShadow;
        // Keep the existing profile key when upgrading the former breathing effect.
        private bool CursorSleepEnabled { get { return Profile.ReactiveMode == "DockBreathe"; } }
        private bool _wasCursorSleepEnabled;
        private const double WakeDistance = 270.0;

        private double _auraPhase = 0.0;
        private double _smoothedProximity = 0.0;
        private double _smoothedCursorU = 0.5;
        private double _prevRawCursorU = 0.5;
        private int _prevHoveredForRipple = -1;
        private Canvas _wheelCanvas;
        private RectangleGeometry _wheelClip;
        private Border _floatingTitleBadge;
        private TextBlock _floatingTitleText;
        private TextBlock _emptyHint;

        private Border _startResizeGrip;
        /// <summary>Small handle on the case edge that moves the dock. Clear cases let clicks fall through their
        /// empty parts, so this gives a spot that always catches the pointer.</summary>
        private Border _moveGrip;
        private Border _movePill;
        private const double MoveGripDepth = 14.0;
        /// <summary>True when the move handle sits fully outside the case, so it can never cover an icon.</summary>
        internal bool MoveGripOutsideCaseForTest
        {
            get
            {
                UpdateLayout();
                var r = _moveGrip.TransformToAncestor(_shellContainer).TransformBounds(new Rect(0, 0, _moveGrip.ActualWidth, _moveGrip.ActualHeight));
                var shell = new Rect(0, 0, _shellContainer.ActualWidth, _shellContainer.ActualHeight);
                return _moveGrip.ActualWidth > 0 && !r.IntersectsWith(new Rect(shell.X + 0.5, shell.Y + 0.5, shell.Width - 1, shell.Height - 1));
            }
        }
        internal bool MoveGripShownForTest { get { return _moveGrip != null && _moveGrip.Visibility == Visibility.Visible; } }
        private Border _startResizePill;
        private Border _endResizeGrip;
        private Border _endResizePill;

        private Window _tooltipWindow;
        private Border _tooltipBorder;
        private TextBlock _tooltipText;
        private StudioContextMenu _activeContextMenu;

        // Smooth wheel physics
        private double _scrollPos = 0.0;
        private double _scrollVelocity = 0.0;
        private double _snapTarget = 0.0;
        private bool _snapping = false;
        private double _neonAngle = 0.0;
        private double _iconRimPhase = 0.0;
        private double _colorTwinkleClock;
        private readonly WpfColor[] _rimTwinkleColors = new WpfColor[7];
        private int _rimTwinkleCount;

        /// <summary>
        /// "Renk Renk Işıltı": each icon's rim brightens and dims in its own slow rhythm, and each glow fades into the
        /// next of the chosen colors. The color change happens while the rim is dim, so it never jumps while bright.
        /// Returns the rim opacity and gives the color for icon <paramref name="index"/> at time <paramref name="t"/>.
        /// </summary>
        internal static double ColorTwinkleAt(int index, double t, WpfColor[] cols, int count, out WpfColor color)
        {
            if (count <= 0) { color = WpfColor.FromRgb(0, 240, 255); return 1.0; }
            long cycle; double blend;
            double op = ColorTwinkleGlow(index, t, out cycle, out blend);
            int c0 = (int)((cycle + index) % count);
            if (c0 < 0) c0 += count;
            int c1 = (c0 + 1) % count;
            color = count == 1 ? cols[0] : AuraColorMath.MixVibrant(cols[c0], cols[c1], blend);
            return op;
        }

        /// <summary>
        /// The glow rhythm of "Renk Renk Işıltı" for icon <paramref name="index"/>: returns the rim opacity, the
        /// number of the current glow, and how far the color has moved toward the next glow's color (0..1).
        /// </summary>
        internal static double ColorTwinkleGlow(int index, double t, out long cycleNumber, out double blendOut)
        {
            // About one glow every 3–4 s per icon; neighbours run at slightly different tempos and start apart.
            double rate = 0.27 + 0.035 * (index % 3);
            double cyc = t * rate + index * 0.37;
            double k = Math.Floor(cyc);
            double f = cyc - k;
            // Glow: smooth rise and fall over the cycle, darkest at the cycle edges.
            double glow = 0.5 - 0.5 * Math.Cos(f * Math.PI * 2.0);
            glow = glow * glow * (3.0 - 2.0 * glow);
            // Blend into the next color during the dim last fifth of the cycle (and hold it as the next glow starts).
            double blend = f < 0.8 ? 0.0 : (f - 0.8) / 0.2;
            blendOut = blend * blend * (3.0 - 2.0 * blend);
            cycleNumber = (long)k;
            return 0.16 + 0.84 * glow;
        }

        private readonly TwinkleColorPicker _twinklePicker = new TwinkleColorPicker();
        private double _ghostShellBlend = 0.16;
        private double _indicatorPreviewTimer = 0.0;
        private long _lastTick = 0;

        // Continuous pixel resize state
        private bool _resizing = false;
        private bool _resizeFromStart = false;
        private POINT _resizeStartCursor;
        private double _resizeStartTrackLen;
        private double _resizeStartLeft;
        private double _resizeStartTop;

        // Click vs drag vs live icon-reorder state
        private bool _pointerDown = false;
        private bool _draggingWindow = false;
        private bool _reorderingIcon = false;
        private int _reorderingIndex = -1;
        private int _pressedItemIndex = -1;
        private POINT _dragStartCursor;
        private double _dragStartWinLeft;
        private double _dragStartWinTop;

        // Oscillation-free cursor tracking
        private bool _isMouseInsideDock = false;
        private bool _hasCanvasMouse = false;
        private WpfPoint _canvasMousePos;
        private int _hoveredIndex = -1;

        private double _cachedDpiX = 1.0;
        private double _cachedDpiY = 1.0;
        private bool _cachedRightOrBottom = true;
        private double _lastTipLeft = -99999.0;
        private double _lastTipTop = -99999.0;
        private int _lastTipItemIndex = -1;

        private Brush _cardIdleBgBrush;
        private Brush _cardHoverBgBrush;
        private Brush _cardIdleBorderBrush;
        private Brush _cardHoverBorderBrush;
        private Effect _cardIdleEffect;
        private Effect _cardHoverEffect;
        private System.Windows.Media.Imaging.WriteableBitmap _sharedConicRimBmp;
        private WpfColor _conicDominantGlowColor = WpfColor.FromRgb(0, 240, 255);

        // Cached active presets & adaptive render-loop hibernation state (zero idle CPU!)
        private ThemePalette _cachedTheme;
        private AuraModePreset _cachedAuraPreset;
        private IconRimPreset _cachedRimPreset;
        private string _cachedEffectKey = "Hybrid3DWave";
        private bool _renderAttached = false;
        private bool _slotsSettled = false;
        private long _lastFrameTime = 0;      // RenderingTime ticks of the last frame seen
        private double _vsyncInterval = 1.0 / 60.0; // measured screen refresh interval (s)
        private long _vsyncCount = 0;
        private double _motionClock = 0.0; // smooth seconds for idle sways and hops (TickCount steps in 15.6 ms)
        private readonly System.Windows.Threading.DispatcherTimer _proximityWakeTimer;

        private readonly List<SlotVisual> _slotVisuals = new List<SlotVisual>();

        private class SlotVisual
        {
            public Grid SlotHost;
            public Grid VisualRoot;
            public Border NameLabel;
            public ScaleTransform Scale;
            public TranslateTransform Translate;
            public Border NeonRing;
            public FrameworkElement RimHost;
            public WpfPath CometTailPath;
            public WpfPath CometMidPath;
            public WpfPath CometHeadPath;
            public double PerimeterDashLen;
            public RotateTransform NeonRotate;
            public SolidColorBrush RimSolid; // ColorTwinkle: this icon's own rim color, changed each frame
            public TranslateTransform RimSweepTranslate;
            public GradientStop AuraStop0;
            public GradientStop AuraStop1;
            public SolidColorBrush AuraRingBg;
            public DropShadowEffect AuraRingGlow;
            public SolidColorBrush AuraIndBrush;
            public Border CardBg;
            public Border GlassSheen;
            public Image Img;
            public Border ActiveIndicator;
            public double RingHalf;
            public double Reveal = 1.0; // "icons appear on approach": 0 hidden .. 1 shown
            public double LastIndShift = double.NaN;
            public System.Windows.Shapes.Ellipse RunningDot;
            public TranslateTransform IndicatorTranslate;
            public double CurrentPush;
            public double CurrentLift;
            public double CurrentDim;
            public double CurrentRimOpacity;
            public double ClickPulse;
            public double Bounce; // 1 → 0 over a launch bounce (two hops).
            public double LastCenterAxis;
            public int ItemIndex;
            public double LastLeft;
            public double LastTop;
            public double LastHostOp;
            public double LastRootOp;
            public double LastScale;
            public double LastTrX;
            public double LastTrY;
            public double LastIndOp;
            public int LastZ;
        }

        private double SlotStep { get { return Profile.IconSize + Math.Max(10.0, Math.Min(15.0, Profile.IconSize * 0.42)) + (Profile.IsVertical ? NameLabelSpace : 0.0); } }
        private bool NamesAlways { get { return string.Equals(Profile.NameLabels, "Always", StringComparison.OrdinalIgnoreCase); } }
        private bool NamesOff { get { return string.Equals(Profile.NameLabels, "Off", StringComparison.OrdinalIgnoreCase); } }
        private double NameLabelFont { get { return Math.Max(9.5, Math.Min(12.0, Profile.IconSize * 0.2)); } }
        /// <summary>Room under each icon for its name when names are always shown.</summary>
        private double NameLabelSpace { get { return NamesAlways ? Math.Ceiling(NameLabelFont * 1.45) + (Profile.IsVertical ? 0.0 : 6.0) : 0.0; } }
        internal int NameLabelCountForTest { get { return _slotVisuals.Count(s => s.NameLabel != null); } }
        /// <summary>Tile-less look: icons without boxes or rounded clipping, with a soft shadow.</summary>
        private bool IsShelfBackdrop { get { return string.Equals(Profile.CardBackdropMode, "None", StringComparison.OrdinalIgnoreCase); } }

        private const double MagnifyAmount = 0.5; // Peak extra size of the Magnify effect (1.5×).

        private static readonly DropShadowEffect IconShadow = CreateIconShadow();
        private static DropShadowEffect CreateIconShadow()
        {
            var shadow = new DropShadowEffect { Color = Colors.Black, BlurRadius = 9, ShadowDepth = 2.5, Direction = 270, Opacity = 0.38, RenderingBias = RenderingBias.Performance };
            shadow.Freeze();
            return shadow;
        }

        /// <summary>Room around a baked icon for its shadow, in device-independent pixels.</summary>
        private const double ShadowPad = 13.0;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ImageSource, Dictionary<int, System.Windows.Media.Imaging.BitmapSource>> ShadowCache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ImageSource, Dictionary<int, System.Windows.Media.Imaging.BitmapSource>>();

        /// <summary>
        /// The icon with its shelf shadow drawn in, at twice the screen's resolution so it stays sharp when magnified.
        /// Returns null if the picture cannot be made; the caller then falls back to the live shadow.
        /// </summary>
        internal System.Windows.Media.Imaging.BitmapSource ShadowedIcon(ImageSource src, double size)
        {
            if (src == null || size <= 0) return null;
            // A picture still loading would be baked empty; draw it live instead.
            var bmp = src as System.Windows.Media.Imaging.BitmapSource;
            if (bmp != null && bmp.IsDownloading) return null;
            double dpi = 1.0;
            var ps = PresentationSource.FromVisual(this);
            if (ps != null && ps.CompositionTarget != null) dpi = ps.CompositionTarget.TransformToDevice.M11;
            double scale = Math.Max(1.0, dpi) * 2.0;
            int key = (int)Math.Round(size * 4) * 1000 + (int)Math.Round(scale * 10);
            var bySize = ShadowCache.GetOrCreateValue(src);
            System.Windows.Media.Imaging.BitmapSource baked;
            lock (bySize) { if (bySize.TryGetValue(key, out baked)) return baked; }
            try
            {
                double full = size + 2 * ShadowPad;
                var image = new Image { Source = src, Width = size, Height = size, Stretch = Stretch.Uniform, Effect = IconShadow, Margin = new Thickness(ShadowPad) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var host = new Grid { Width = full, Height = full };
                host.Children.Add(image);
                host.Measure(new Size(full, full));
                host.Arrange(new Rect(0, 0, full, full));
                host.UpdateLayout();
                int px = (int)Math.Ceiling(full * scale);
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(px, px, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
                rtb.Render(host);
                // Some machines hand back an empty picture; then the icon would vanish, so keep the live icon.
                if (!HasVisiblePixels(rtb)) return null;
                rtb.Freeze();
                lock (bySize) bySize[key] = rtb;
                return rtb;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Names of shortcuts whose picture does not show on screen: the dock is drawn with and without the icon
        /// pictures, and an icon whose area barely changes is hidden by something or drawn empty. Only icons fully
        /// inside the dock count (a turning wheel can hold some out of view).
        /// </summary>
        internal List<string> HiddenIconsForTest()
        {
            UpdateLayout();
            Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.Render);
            int w = (int)Math.Ceiling(ActualWidth), h = (int)Math.Ceiling(ActualHeight);
            var hidden = new List<string>();
            if (w <= 0 || h <= 0 || _slotVisuals.Count == 0) return hidden;
            Func<byte[]> shot = () =>
            {
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(this);
                var px = new byte[w * h * 4];
                rtb.CopyPixels(px, w * 4, 0);
                return px;
            };
            var on = shot();
            var old = _slotVisuals.Select(s => s.Img.Opacity).ToList();
            foreach (var s in _slotVisuals) s.Img.Opacity = 0;
            var off = shot();
            for (int i = 0; i < _slotVisuals.Count; i++) _slotVisuals[i].Img.Opacity = old[i];
            for (int i = 0; i < _slotVisuals.Count; i++)
            {
                var img = _slotVisuals[i].Img;
                if (!img.IsVisible || img.ActualWidth <= 0) continue;
                double pad = Math.Max(0.0, -img.Margin.Left);
                Rect r;
                try { r = img.TransformToAncestor(this).TransformBounds(new Rect(pad, pad, img.ActualWidth - 2 * pad, img.ActualHeight - 2 * pad)); }
                catch (InvalidOperationException) { continue; }
                if (r.Left < 0 || r.Top < 0 || r.Right > w || r.Bottom > h) continue;
                int x0 = (int)r.Left, y0 = (int)r.Top, x1 = (int)r.Right, y1 = (int)r.Bottom, changed = 0, area = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int k = (y * w + x) * 4;
                        area++;
                        if (Math.Abs(on[k] - off[k]) + Math.Abs(on[k + 1] - off[k + 1]) + Math.Abs(on[k + 2] - off[k + 2]) > 40) changed++;
                    }
                if (area > 0 && changed < area * 0.08) hidden.Add(Profile.Items[i].Name);
            }
            return hidden;
        }

        /// <summary>True when the middle of a baked icon has any visible pixel.</summary>
        internal static bool HasVisiblePixels(System.Windows.Media.Imaging.BitmapSource b)
        {
            int w = b.PixelWidth, h = b.PixelHeight;
            if (w <= 0 || h <= 0) return false;
            int x0 = w / 4, y0 = h / 4, cw = Math.Max(1, w / 2), ch = Math.Max(1, h / 2);
            var px = new byte[cw * ch * 4];
            b.CopyPixels(new Int32Rect(x0, y0, cw, ch), px, cw * 4, 0);
            for (int i = 3; i < px.Length; i += 4) if (px[i] > 8) return true;
            return false;
        }

        private double ShelfCross { get { return Math.Ceiling((Profile.IconSize + 8.0) * 1.21 + 11.0) + (Profile.IsVertical ? 0.0 : NameLabelSpace); } }

        public DockWindow(DockProfile profile, DockManager manager)
        {
            Profile = profile;
            _manager = manager;

            Title = AppIdentity.Name + " - " + profile.Title;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = WpfBrushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            AllowDrop = true;
            Topmost = profile.AlwaysOnTop;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            _proximityWakeTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
            _proximityWakeTimer.Tick += OnProximityWakeTick;

            if (Profile.TrackLengthPx < SlotStep * 2.0)
                Profile.TrackLengthPx = Math.Max(2, Profile.VisibleSlots) * SlotStep;

            BuildTooltipWindow();
            BuildPersistentShell();
            ApplyProfileAndRebuild(false);
            if (CanRotateWheel() && Profile.WheelPosition != 0)
            {
                _scrollPos = _snapTarget = (Profile.WheelPosition % Profile.Items.Count) * SlotStep;
                LayoutWheel(true, 0.016);
            }

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = NativeIcons.GetWindowLong(hwnd, NativeIcons.GWL_EXSTYLE);
                NativeIcons.SetWindowLong(hwnd, NativeIcons.GWL_EXSTYLE, ex | NativeIcons.WS_EX_TOOLWINDOW);
                GetDpiScale(out _cachedDpiX, out _cachedDpiY);
                PositionWindow();
                _cachedRightOrBottom = IsDockedOnRightOrBottom();
                UpdateDimensionsAndDecorOnly();
                UpdateIndicatorSides();
            };

            PreviewMouseWheel += OnDockMouseWheel;
            DragEnter += OnDockDragEnter;
            DragOver += OnDockDragEnter;
            DragLeave += OnDockDragLeave;
            Drop += OnDockDrop;

            _shellContainer.MouseEnter += (s, e) => { _isMouseInsideDock = true; ApplyWindowOpacity(true); WakeRenderLoop(); };
            _shellContainer.MouseLeave += (s, e) =>
            {
                _isMouseInsideDock = false;
                ApplyWindowOpacity(true);
                _hasCanvasMouse = false;
                _hoveredIndex = -1;
                HideTooltip();
                WakeRenderLoop();
            };

            Closed += (s, e) => CleanupResources();
            _windowPreview.Opened += () =>
            {
                if (_tooltipWindow != null && _tooltipWindow.IsVisible) _tooltipWindow.Hide();
                _lastTipItemIndex = -1;
            };

            _lastTick = 0;
            IsVisibleChanged += (s, e) => UpdateRendering();
        }

        internal Visual StudioVisual { get { return _shellContainer; } }

        /// <summary>Maps a pointer on the studio preview to the dock. <paramref name="shown"/> is the part of the
        /// dock the preview shows, relative to its size (the preview crops long docks to keep icons readable).</summary>
        internal void SetStudioPointer(WpfPoint position, Size viewport, Rect shown)
        {
            Size full = _shellContainer.RenderSize;
            var source = new Rect(shown.X * full.Width, shown.Y * full.Height, shown.Width * full.Width, shown.Height * full.Height);
            if (_manager.PauseRendering || source.Width <= 0 || source.Height <= 0 ||
                viewport.Width <= 0 || viewport.Height <= 0 || _draggingWindow || _resizing || _reorderingIcon) return;
            double scale = Math.Min(viewport.Width / source.Width, viewport.Height / source.Height);
            var point = new WpfPoint(
                source.X + (position.X - (viewport.Width - source.Width * scale) / 2.0) / scale,
                source.Y + (position.Y - (viewport.Height - source.Height * scale) / 2.0) / scale);
            _canvasMousePos = _shellContainer.TranslatePoint(point, _wheelCanvas);
            _hasCanvasMouse = _canvasMousePos.X >= 0 && _canvasMousePos.Y >= 0 &&
                _canvasMousePos.X <= _wheelCanvas.ActualWidth && _canvasMousePos.Y <= _wheelCanvas.ActualHeight;
            _studioPointer = true;
            WakeRenderLoop();
        }

        private bool _studioPointer;
        internal void ClearStudioPointer()
        {
            if (!_studioPointer) return;
            _studioPointer = false;
            _hasCanvasMouse = false;
            _hoveredIndex = -1;
            HideTooltip();
            WakeRenderLoop();
        }

        internal bool IsRenderLoopSleepingForTest { get { return !_renderAttached && !_ambient; } }
        internal bool IsAmbientForTest { get { return _ambient; } }

        // ---- Resting docks: slow shared clock, and no drawing at all while covered --------------------------------
        private bool _ambient;   // stepped by AmbientClock instead of at the screen rate
        private bool _covered;   // completely behind another program's window
        private POINT _lastCursor;
        private WpfPoint _lastCanvasPointer;
        private long _pointerMovedAt;
        private const double PointerRestSeconds = 0.7;

        /// <summary>True while the pointer is moving on or near the dock, when motion has to be as smooth as it can be.</summary>
        private bool PointerBusy()
        {
            POINT pt;
            if (!GetCursorPos(out pt)) return false;
            long now = Stopwatch.GetTimestamp();
            if (pt.X != _lastCursor.X || pt.Y != _lastCursor.Y || _canvasMousePos != _lastCanvasPointer)
            {
                _lastCursor = pt;
                _lastCanvasPointer = _canvasMousePos;
                _pointerMovedAt = now;
            }
            if ((now - _pointerMovedAt) / (double)Stopwatch.Frequency > PointerRestSeconds) return false;
            if (_isMouseInsideDock || _hasCanvasMouse) return true;
            return PresentationSource.FromVisual(_shellContainer) != null
                && PointerCloseness(_shellContainer.PointFromScreen(new WpfPoint(pt.X, pt.Y)), _shellContainer.RenderSize) > 0;
        }

        private bool CanRunAmbient()
        {
            if (_draggingWindow || _resizing || _reorderingIcon || _studioPointer || _indicatorPreviewTimer > 0.0) return false;
            if (Math.Abs(_scrollVelocity) > 0.5 || (_snapping && Math.Abs(_snapTarget - _scrollPos) > 0.15)) return false;
            // Breeze never settles: its slow sway is the resting state.
            bool swaying = _hoveredIndex < 0 && string.Equals(_cachedEffectKey, "Breeze", StringComparison.OrdinalIgnoreCase);
            return (_slotsSettled || swaying) && !PointerBusy();
        }

        internal void AmbientStep(double dt)
        {
            if (!_ambient) return;
            if (!IsVisible || _manager.PauseRendering) { LeaveAmbient(); return; }
            if (!CanRunAmbient()) { WakeRenderLoop(); return; }
            // Slid away at the edge there is only a thin sliver to see; revealing it wakes the dock.
            if (_autoHidden) { SleepRenderLoop(); return; }
            WpfPoint pointer;
            if (TryGetLocalPointer(out pointer) && PauseDistantAnimation(pointer)) return;
            long t0 = Stopwatch.GetTimestamp();
            StepFrame(dt);
            BenchWorkMs += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            BenchWorkFrames++;
        }

        // Keep the last rendered frame while the pointer is away. Let fades and click ripples finish first.
        private bool PauseDistantAnimation(WpfPoint pointer)
        {
            if (_isMouseInsideDock || _hasCanvasMouse || IsNearDock(pointer)) return false;
            if (CursorSleepEnabled && _shellContainer.Opacity > 0) return false;
            if (IconRevealOn && _slotVisuals.Any(slot => slot.Reveal > 0.0)) return false;
            if ((_cachedTheme ?? ThemePalette.Get(Profile.Theme)).Kind == ThemeVisualKind.GhostFloat &&
                Math.Abs(0.16 - _ghostShellBlend) > 0.004) return false;
            if (IsAuraActive() && (_smoothedProximity > 0.004 ||
                _trailHeat.Any(heat => heat > 0.004) || _ripples.Any(ripple => ripple.Strength > 0.005))) return false;
            SleepRenderLoop();
            return true;
        }

        private bool IsNearDock(WpfPoint pointer)
        {
            return PointerCloseness(pointer, _shellContainer.RenderSize) > 0;
        }

        private bool TryGetLocalPointer(out WpfPoint pointer)
        {
            pointer = new WpfPoint();
            POINT pt;
            if (PresentationSource.FromVisual(_shellContainer) == null || !GetCursorPos(out pt)) return false;
            pointer = _shellContainer.PointFromScreen(new WpfPoint(pt.X, pt.Y));
            return true;
        }

        private void LeaveAmbient()
        {
            if (!_ambient) return;
            _ambient = false;
            AmbientClock.Remove(this);
        }

        /// <summary>False for a dock that sleeps anyway, so nobody has to look what is in front of it.</summary>
        internal bool WantsCoverCheck
        {
            get { return IsVisible && (_covered || _renderAttached || _ambient || _proximityWakeTimer.IsEnabled); }
        }

        internal bool IsBehind(IList<WindowCover.Entry> frontToBack)
        {
            if (_draggingWindow || _resizing || _reorderingIcon || _autoHidden || PresentationSource.FromVisual(_shellContainer) == null) return false;
            WpfPoint a = _shellContainer.PointToScreen(new WpfPoint(0, 0));
            WpfPoint b = _shellContainer.PointToScreen(new WpfPoint(_shellContainer.ActualWidth, _shellContainer.ActualHeight));
            var area = System.Drawing.Rectangle.FromLTRB((int)a.X, (int)a.Y, (int)Math.Ceiling(b.X), (int)Math.Ceiling(b.Y));
            area.Intersect(System.Windows.Forms.Screen.FromRectangle(area).Bounds);
            if (area.Width <= 0 || area.Height <= 0) return false;
            return WindowCover.IsCovered(frontToBack, new WindowInteropHelper(this).Handle,
                new WindowCover.Box { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom });
        }

        internal void SetCovered(bool covered)
        {
            if (covered == _covered) return;
            if (!covered) { WakeRenderLoop(); return; }
            _covered = true;
            SleepRenderLoop();
        }

        private bool NeedsProximityWakePolling()
        {
            if (!IsVisible || _manager.PauseRendering || _covered || _autoHidden) return false;
            if (IconRevealOn || _shellAnim != null || HasAnimatedRim()) return true;
            if (IsAuraActive())
            {
                var preset = _cachedAuraPreset ?? AuraModePreset.Get(Profile.ReactiveMode);
                return !string.Equals(preset.Key, "StaticLight", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private void OnProximityWakeTick(object sender, EventArgs e)
        {
            if (!IsVisible || _manager.PauseRendering || _renderAttached || !NeedsProximityWakePolling())
            {
                _proximityWakeTimer.Stop();
                return;
            }
            WpfPoint pointer;
            if (TryGetLocalPointer(out pointer)) WakeForNearbyPointer(pointer);
        }

        private void WakeForNearbyPointer(WpfPoint pointer)
        {
            if (IsNearDock(pointer)) WakeRenderLoop();
        }

        private static double PointerCloseness(WpfPoint point, Size size)
        {
            double dx = Math.Max(0, Math.Max(-point.X, point.X - size.Width));
            double dy = Math.Max(0, Math.Max(-point.Y, point.Y - size.Height));
            double t = Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy) / WakeDistance);
            return t * t * (3 - 2 * t);
        }

        internal void WakeRenderLoop()
        {
            _slotsSettled = false;
            _covered = false;
            LeaveAmbient();
            if (!IsVisible || _manager.PauseRendering) return;
            if (_proximityWakeTimer != null && _proximityWakeTimer.IsEnabled)
                _proximityWakeTimer.Stop();
            if (!_renderAttached)
            {
                _lastTick = 0;
                CompositionTarget.Rendering += OnFrameRender;
                _renderAttached = true;
            }
        }

        private void SleepRenderLoop()
        {
            LeaveAmbient();
            if (_renderAttached)
            {
                CompositionTarget.Rendering -= OnFrameRender;
                _renderAttached = false;
            }
            if (_proximityWakeTimer != null)
            {
                if (NeedsProximityWakePolling())
                {
                    if (!_proximityWakeTimer.IsEnabled) _proximityWakeTimer.Start();
                }
                else if (_proximityWakeTimer.IsEnabled)
                {
                    _proximityWakeTimer.Stop();
                }
            }
        }

        // Runs one light step and returns the color of the middle frame zone.
        internal WpfColor FrameZoneColorForTest()
        {
            UpdateAuraEngine(_cachedTheme ?? ThemePalette.Get(Profile.Theme), 0.016, 1.0);
            return _auraFrameStops[AuraZoneCount / 2].Color;
        }

        // Runs one light step and returns the hover mark's main color for the first slot.
        internal WpfColor IndicatorColorForTest()
        {
            UpdateAuraEngine(_cachedTheme ?? ThemePalette.Get(Profile.Theme), 0.016, 1.0);
            var bg = _slotVisuals.Count > 0 ? _slotVisuals[0].ActiveIndicator.Background : null;
            var sc = bg as SolidColorBrush;
            if (sc != null) return sc.Color;
            var lg = bg as LinearGradientBrush;
            return lg != null && lg.GradientStops.Count > 0 ? lg.GradientStops[lg.GradientStops.Count - 1].Color : Colors.Transparent;
        }

        internal void ForceSettleAndCheckSleepForTest()
        {
            _isMouseInsideDock = false;
            _hasCanvasMouse = false;
            _hoveredIndex = -1;
            _indicatorPreviewTimer = 0.0;
            _scrollVelocity = 0.0;
            _scrollPos = _snapTarget;
            _smoothedProximity = 0.0;
            for (int z = 0; z < AuraZoneCount; z++) _trailHeat[z] = 0.0;
            for (int r = 0; r < _ripples.Length; r++) _ripples[r].Strength = 0.0;
            LayoutWheel(true, 0.016);
            if (CanHibernateNow(false))
                SleepRenderLoop();
        }

        internal void VerifyDistantAnimationSleepForTest()
        {
            ForceSettleAndCheckSleepForTest();
            var far = new WpfPoint(-WakeDistance * 2, 0);
            var near = new WpfPoint(-WakeDistance / 2, 0);
            if (PauseDistantAnimation(near) || !PauseDistantAnimation(far) ||
                !IsRenderLoopSleepingForTest || !_proximityWakeTimer.IsEnabled)
                throw new InvalidOperationException("An animated dock must pause only away from the pointer.");
            WakeForNearbyPointer(far);
            if (!IsRenderLoopSleepingForTest)
                throw new InvalidOperationException("A distant pointer woke a sleeping dock.");
            WakeForNearbyPointer(near);
            if (IsRenderLoopSleepingForTest || _proximityWakeTimer.IsEnabled)
                throw new InvalidOperationException("Pointer approach failed to resume animation.");
        }

        internal void UpdateRendering()
        {
            UpdateAutoHideTimer();
            if (_manager.PauseRendering && CursorSleepEnabled) _shellContainer.Opacity = 0;
            if (IsVisible && !_manager.PauseRendering)
            {
                WakeRenderLoop();
            }
            else
            {
                LeaveAmbient();
                if (_renderAttached)
                {
                    CompositionTarget.Rendering -= OnFrameRender;
                    _renderAttached = false;
                }
                if (_proximityWakeTimer != null && _proximityWakeTimer.IsEnabled)
                    _proximityWakeTimer.Stop();
            }
        }

        public void CleanupResources()
        {
            CloseGroup();
            _windowPreview.Close();
            LeaveAmbient();
            if (_renderAttached)
            {
                CompositionTarget.Rendering -= OnFrameRender;
                _renderAttached = false;
            }
            if (_proximityWakeTimer != null && _proximityWakeTimer.IsEnabled)
                _proximityWakeTimer.Stop();
            if (_activeContextMenu != null)
            {
                try { _activeContextMenu.CloseAll(); } catch { }
                _activeContextMenu = null;
            }
            if (_tooltipWindow != null)
            {
                try { _tooltipWindow.Close(); } catch { }
                _tooltipWindow = null;
            }
        }

        private void BuildPersistentShell()
        {
            _outerRoot = new Grid { Margin = new Thickness(OuterMargin), Background = WpfBrushes.Transparent };
            _shellContainer = new Grid { Background = WpfBrushes.Transparent };

            _shellBorder = new Border();
            _decorCanvas = new Canvas { IsHitTestVisible = false, ClipToBounds = false };
            _glossBorder = new Border { IsHitTestVisible = false };

            // True 20-Zone High-Density Addressable ARGB Frame Brush & Dynamic Underglow!
            _auraFrameBrush = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(0, 1) };
            for (int z = 0; z < AuraZoneCount; z++)
            {
                var gs = new GradientStop(WpfColor.FromRgb(34, 211, 238), z / (double)(AuraZoneCount - 1));
                _auraFrameStops[z] = gs;
                _auraFrameBrush.GradientStops.Add(gs);
            }
            _auraFrameShadow = new DropShadowEffect
            {
                Color = WpfColor.FromRgb(34, 211, 238),
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.75
            };

            _wheelClip = new RectangleGeometry();
            _wheelCanvas = new Canvas
            {
                Background = WpfBrushes.Transparent,
                Clip = _wheelClip
            };

            _floatingTitleText = new TextBlock
            {
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(9, 2, 9, 2),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 140
            };
            _floatingTitleBadge = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Child = _floatingTitleText,
                IsHitTestVisible = false
            };

            _startResizePill = new Border { CornerRadius = new CornerRadius(1.5), Opacity = 0.0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _startResizeGrip = new Border
            {
                Background = WpfBrushes.Transparent,
                Child = _startResizePill,
                ToolTip = Localization.Text("Kenardan tutup çekerek Dock boyunu akıcı uzat / kısalt")
            };
            AttachResizeEvents(_startResizeGrip, _startResizePill, true);

            _endResizePill = new Border { CornerRadius = new CornerRadius(1.5), Opacity = 0.0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _endResizeGrip = new Border
            {
                Background = WpfBrushes.Transparent,
                Child = _endResizePill,
                ToolTip = Localization.Text("Kenardan tutup çekerek Dock boyunu akıcı uzat / kısalt")
            };
            AttachResizeEvents(_endResizeGrip, _endResizePill, false);

            _shellContainer.MouseLeftButtonDown += OnShellMouseLeftButtonDown;
            _shellContainer.MouseMove += OnShellMouseMove;
            _shellContainer.MouseLeftButtonUp += OnShellMouseLeftButtonUp;
            _shellContainer.LostMouseCapture += (s, e) => { if (_removeArmed) SetRemoveArmed(false, 0, 0); _pointerDown = false; _draggingWindow = false; _reorderingIcon = false; _reorderingIndex = -1; };
            _shellContainer.MouseRightButtonUp += OnShellMouseRightButtonUp;

            _shellContainer.Children.Add(_shellBorder);
            _shellContainer.Children.Add(_decorCanvas);
            _shellContainer.Children.Add(_glossBorder);
            _shellContainer.Children.Add(_wheelCanvas);
            _shellContainer.Children.Add(_floatingTitleBadge);
            _shellContainer.Children.Add(_startResizeGrip);
            _shellContainer.Children.Add(_endResizeGrip);
            _movePill = new Border { CornerRadius = new CornerRadius(2), Opacity = 0.0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(WpfColor.FromArgb(235, 255, 255, 255)), IsHitTestVisible = false };
            _moveGrip = new Border
            {
                // Nearly invisible but not fully clear, so Windows hands the click to the dock.
                Background = new SolidColorBrush(WpfColor.FromArgb(2, 0, 0, 0)),
                CornerRadius = new CornerRadius(6),
                Child = _movePill,
                Cursor = Cursors.SizeAll,
                ToolTip = Localization.Text("Tutup sürükleyerek Dock'u taşı")
            };
            _moveGrip.MouseEnter += (s, e) => { if (!Profile.Locked) _movePill.Opacity = 0.95; };
            _moveGrip.MouseLeave += (s, e) => { _movePill.Opacity = IsMouseOver && !Profile.Locked ? 0.45 : 0.0; };
            _moveGrip.MouseLeftButtonDown += (s, e) =>
            {
                if (Profile.Locked) return;
                OnShellMouseLeftButtonDown(s, e);
                _pressedItemIndex = -1; // a press here always moves the dock, never an icon
            };
            MouseEnter += (s, e) => { if (!Profile.Locked && _movePill.Opacity < 0.45) _movePill.Opacity = 0.45; };
            MouseLeave += (s, e) => { if (!_draggingWindow) _movePill.Opacity = 0.0; };
            _shellContainer.Children.Add(_moveGrip);

            _outerRoot.Children.Add(_shellContainer);
            Content = _outerRoot;
        }

        private void AttachResizeEvents(Border grip, Border pill, bool isStartEdge)
        {
            grip.MouseEnter += (s, e) =>
            {
                if (Profile.Locked) return;
                var theme = ThemePalette.Get(Profile.Theme);
                pill.Background = new SolidColorBrush(theme.AccentColor);
                pill.Opacity = 0.95;
            };
            grip.MouseLeave += (s, e) =>
            {
                if (_resizing) return;
                pill.Opacity = 0.0;
            };
            grip.MouseLeftButtonDown += (s, e) =>
            {
                if (Profile.Locked) return;
                HideTooltip();
                _resizing = true;
                _resizeFromStart = isStartEdge;
                GetCursorPos(out _resizeStartCursor);
                _resizeStartTrackLen = Profile.TrackLengthPx;
                _resizeStartLeft = Left;
                _resizeStartTop = Top;
                grip.CaptureMouse();
                e.Handled = true;
            };
            grip.MouseMove += (s, e) =>
            {
                if (!_resizing) return;
                POINT cur;
                if (!GetCursorPos(out cur)) return;

                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);

                double deltaDip = Profile.IsVertical
                    ? (cur.Y - _resizeStartCursor.Y) / dpiY
                    : (cur.X - _resizeStartCursor.X) / dpiX;

                double rawLen = _resizeFromStart
                    ? (_resizeStartTrackLen - deltaDip)
                    : (_resizeStartTrackLen + deltaDip);

                double minLen = Math.Max(72.0, SlotStep * 1.8);
                double maxLen = GetMaxScreenTrackLength();
                double clamped = Math.Max(minLen, Math.Min(maxLen, rawLen));

                if (Math.Abs(clamped - Profile.TrackLengthPx) > 0.25)
                {
                    Profile.TrackLengthPx = clamped;
                    if (_resizeFromStart)
                    {
                        double appliedDelta = _resizeStartTrackLen - clamped;
                        if (Profile.IsVertical) Top = _resizeStartTop + appliedDelta;
                        else Left = _resizeStartLeft + appliedDelta;
                        Profile.Left = Left;
                        Profile.Top = Top;
                    }
                    UpdateDimensionsAndDecorOnly();
                    LayoutWheel(true, 0.016);
                }
                e.Handled = true;
            };
            grip.MouseLeftButtonUp += (s, e) =>
            {
                if (!_resizing) return;
                _resizing = false;
                grip.ReleaseMouseCapture();
                pill.Opacity = 0.0;

                Profile.VisibleSlots = Math.Max(2, (int)Math.Round(Profile.TrackLengthPx / SlotStep));
                EnsureMinimumOnScreenVisibility();
                Profile.Left = Left;
                Profile.Top = Top;
                _manager.SaveAll();
                _manager.NotifySettingsRefresh();
                e.Handled = true;
            };
            grip.LostMouseCapture += (s, e) =>
            {
                if (_resizing)
                {
                    _resizing = false;
                    Profile.VisibleSlots = Math.Max(2, (int)Math.Round(Profile.TrackLengthPx / SlotStep));
                    _manager.SaveAll();
                }
            };
        }

        private void GetDpiScale(out double dpiX, out double dpiY)
        {
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                dpiX = source.CompositionTarget.TransformToDevice.M11;
                dpiY = source.CompositionTarget.TransformToDevice.M22;
            }
            else
            {
                dpiX = 1.0;
                dpiY = 1.0;
            }
        }

        private double GetMaxScreenTrackLength()
        {
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                POINT pt;
                GetCursorPos(out pt);
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
                double avail = Profile.IsVertical
                    ? (screen.WorkingArea.Height / dpiY)
                    : (screen.WorkingArea.Width / dpiX);
                return Math.Max(300.0, avail - EndCapPad * 2 - OuterMargin * 2 - 8.0);
            }
            catch
            {
                return 1600.0;
            }
        }

        private bool HasSavedPosition()
        {
            if (Profile.Left <= -50000 || Profile.Top <= -50000) return false;
            if (Math.Abs(Profile.Left - (-1.0)) < 0.001 && Math.Abs(Profile.Top - (-1.0)) < 0.001) return false;
            return true;
        }

        private bool IsDockedOnRightOrBottom()
        {
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                bool hasPos = HasSavedPosition();
                double winL = !double.IsNaN(Left) ? Left : (hasPos ? Profile.Left : SystemParameters.WorkArea.Right - Width);
                double winT = !double.IsNaN(Top) ? Top : (hasPos ? Profile.Top : SystemParameters.WorkArea.Bottom - Height);
                double winW = !double.IsNaN(Width) && Width > 0 ? Width : 80;
                double winH = !double.IsNaN(Height) && Height > 0 ? Height : 80;

                int cx = (int)((winL + winW / 2.0) * dpiX);
                int cy = (int)((winT + winH / 2.0) * dpiY);
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cx, cy));

                if (Profile.IsVertical)
                {
                    double midX = (screen.WorkingArea.Left + screen.WorkingArea.Width / 2.0) / dpiX;
                    return (winL + winW / 2.0) >= midX;
                }
                else
                {
                    double midY = (screen.WorkingArea.Top + screen.WorkingArea.Height / 2.0) / dpiY;
                    return (winT + winH / 2.0) >= midY;
                }
            }
            catch
            {
                return true;
            }
        }

        public void TriggerIndicatorPreview(double seconds = 2.6)
        {
            _indicatorPreviewTimer = Math.Max(_indicatorPreviewTimer, seconds);
            WakeRenderLoop();
        }

        // Screenshot hook: jump the color twinkle to a moment and draw it.
        internal void SetRimClockForTest(double t)
        {
            _colorTwinkleClock = t;
            LayoutWheel(true, 0.0);
        }

        // Benchmark hook: put the pointer at a fraction of the dock's length (u < 0 takes it away).
        internal void BenchPointer(double u)
        {
            if (u < 0) { _hasCanvasMouse = false; _isMouseInsideDock = false; WakeRenderLoop(); return; }
            double len = Profile.IsVertical ? _wheelCanvas.ActualHeight : _wheelCanvas.ActualWidth;
            double cross = (Profile.IsVertical ? _wheelCanvas.ActualWidth : _wheelCanvas.ActualHeight) / 2.0;
            _canvasMousePos = Profile.IsVertical ? new WpfPoint(cross, u * len) : new WpfPoint(u * len, cross);
            _hasCanvasMouse = true;
            _isMouseInsideDock = true;
            WakeRenderLoop();
        }

        // Screenshot/selftest hook: pretend the pointer rests on one icon (index < 0 clears it).
        internal void SimulateHover(int index)
        {
            LayoutWheel(true, 0.0);
            if (index < 0 || index >= _slotVisuals.Count) { _hasCanvasMouse = false; LayoutWheel(true, 0.0); return; }
            double axis = _slotVisuals[index].LastCenterAxis;
            double cross = (Profile.IsVertical ? _wheelCanvas.ActualWidth : _wheelCanvas.ActualHeight) / 2.0;
            _canvasMousePos = Profile.IsVertical ? new WpfPoint(cross, axis) : new WpfPoint(axis, cross);
            _hasCanvasMouse = true;
            LayoutWheel(true, 0.0);
        }

        public void UpdateIndicatorSidesPublic()
        {
            UpdateIndicatorSides();
        }

        private void UpdateIndicatorSides()
        {
            _cachedRightOrBottom = IsDockedOnRightOrBottom();
            bool rightOrBottom = _cachedRightOrBottom;
            bool isSpine = string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase);
            double edgePad = isSpine ? 7.2 : 2.5;
            for (int i = 0; i < _slotVisuals.Count; i++)
            {
                var dot = _slotVisuals[i].RunningDot;
                if (dot != null)
                {
                    // The dot sits on the same edge as the hover line, which covers it while hovering.
                    dot.HorizontalAlignment = Profile.IsVertical ? (rightOrBottom ? HorizontalAlignment.Right : HorizontalAlignment.Left) : HorizontalAlignment.Center;
                    dot.VerticalAlignment = Profile.IsVertical ? VerticalAlignment.Center : (rightOrBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top);
                    dot.Margin = Profile.IsVertical ? new Thickness(edgePad + 1.0, 0, edgePad + 1.0, 0) : new Thickness(0, edgePad + 1.0, 0, edgePad + 1.0);
                }
                var ind = _slotVisuals[i].ActiveIndicator;
                if (ind == null) continue;
                if (Profile.IsVertical)
                {
                    ind.HorizontalAlignment = rightOrBottom ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                    ind.VerticalAlignment = VerticalAlignment.Center;
                    ind.Margin = new Thickness(edgePad, 0, edgePad, 0);
                }
                else
                {
                    ind.HorizontalAlignment = HorizontalAlignment.Center;
                    ind.VerticalAlignment = rightOrBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                    ind.Margin = new Thickness(0, edgePad, 0, edgePad);
                }
            }
        }

        private bool IsAuraActive()
        {
            return !string.IsNullOrWhiteSpace(Profile.ReactiveMode)
                && !string.Equals(Profile.ReactiveMode, "Off", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsAuraFrameActive()
        {
            return IsAuraActive() && Profile.AuraAffectFrame;
        }

        private bool IsAuraIconsActive()
        {
            string rm = string.IsNullOrWhiteSpace(Profile.IconRimMode) ? "None" : Profile.IconRimMode;
            return IsAuraActive() && Profile.AuraAffectIcons && string.Equals(rm, "AuraSync", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsConicIconRimActive()
        {
            string rm = IconRimPreset.Get(Profile.IconRimMode).DrawKey;
            return string.Equals(rm, "StaticCustom", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "CustomRingSpin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "CometTail", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "RainbowSpin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "LaserBrackets", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "SoftBreathing", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "HeartbeatPulse", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "LiquidNeonFill", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "HoverComet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "TwinComet", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "DashedOrbit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "HoverGlow", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "Twinkle", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rm, "ColorTwinkle", StringComparison.OrdinalIgnoreCase);
        }

        private void TriggerShockwave(double originU, double strength = 1.0)
        {
            _ripples[_nextRippleSlot].OriginU = Math.Max(0.0, Math.Min(1.0, originU));
            _ripples[_nextRippleSlot].Radius = 0.0;
            _ripples[_nextRippleSlot].Strength = Math.Max(0.2, Math.Min(1.2, strength));
            _nextRippleSlot = (_nextRippleSlot + 1) % _ripples.Length;
            WakeRenderLoop();
        }

        private double SampleTrailHeatAt(double u)
        {
            if (u <= 0.0) return _trailHeat[0];
            if (u >= 1.0) return _trailHeat[AuraZoneCount - 1];
            double pos = u * (AuraZoneCount - 1);
            int i0 = (int)pos;
            if (i0 >= AuraZoneCount - 1) return _trailHeat[AuraZoneCount - 1];
            double f = pos - i0;
            return _trailHeat[i0] * (1.0 - f) + _trailHeat[i0 + 1] * f;
        }

        private double SampleRippleEnergyAt(double u)
        {
            double sum = 0.0;
            for (int r = 0; r < _ripples.Length; r++)
            {
                double str = _ripples[r].Strength;
                if (str <= 0.01) continue;
                double orig = _ripples[r].OriginU;
                double rad = _ripples[r].Radius;

                double dDirect = Math.Abs(Math.Abs(u - orig) - rad);
                sum += Math.Exp(-(dDirect * dDirect) / (2.0 * 0.075 * 0.075)) * str;

                if (rad > orig)
                {
                    double dLeftBounce = Math.Abs(u - (rad - orig));
                    sum += 0.52 * Math.Exp(-(dLeftBounce * dLeftBounce) / (2.0 * 0.085 * 0.085)) * str;
                }
                if (orig + rad > 1.0)
                {
                    double dRightBounce = Math.Abs(u - (2.0 - (orig + rad)));
                    sum += 0.52 * Math.Exp(-(dRightBounce * dRightBounce) / (2.0 * 0.085 * 0.085)) * str;
                }
            }
            return Math.Min(1.35, sum);
        }

        private WpfColor ResolveFrameAccentColor(ThemePalette theme)
        {
            if (!string.IsNullOrWhiteSpace(Profile.FrameCustomColor) &&
                !string.Equals(Profile.FrameCustomColor, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                return NeonPreset.Get(Profile.FrameCustomColor).Primary;
            }
            return theme.AccentColor;
        }

        private Brush MakeBorderGradient(ThemePalette theme)
        {
            if (IsAuraFrameActive())
            {
                _auraFrameBrush.EndPoint = Profile.IsVertical ? new WpfPoint(0, 1) : new WpfPoint(1, 0);
                return _auraFrameBrush;
            }
            if (!string.IsNullOrWhiteSpace(Profile.FrameCustomColor) &&
                !string.Equals(Profile.FrameCustomColor, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                var fp = NeonPreset.Get(Profile.FrameCustomColor);
                if (fp.IsRainbow)
                {
                    var rlg = new LinearGradientBrush
                    {
                        StartPoint = new WpfPoint(0, 0),
                        EndPoint = Profile.IsVertical ? new WpfPoint(0, 1) : new WpfPoint(1, 0)
                    };
                    for (int s = 0; s <= 6; s++)
                        rlg.GradientStops.Add(new GradientStop(AuraColorMath.FromHsv(s * 60.0, 0.96, 1.0), s / 6.0));
                    return rlg;
                }
                return new LinearGradientBrush(fp.Primary, fp.Secondary, Profile.IsVertical ? 90.0 : 0.0);
            }
            if (theme.Kind == ThemeVisualKind.HoloPrism)
            {
                var lg = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
                lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(34, 211, 238), 0.0));
                lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(168, 85, 247), 0.35));
                lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(244, 114, 182), 0.70));
                lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(250, 204, 21), 1.0));
                return lg;
            }
            if (theme.Kind == ThemeVisualKind.LiquidGlass)
            {
                var lg = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
                lg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(220, 255, 255, 255), 0.0));
                lg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(185, 125, 211, 252), 0.45));
                lg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(195, 233, 213, 255), 1.0));
                return lg;
            }
            if (theme.Kind == ThemeVisualKind.HyprPill || theme.Kind == ThemeVisualKind.Synthwave
                || theme.Kind == ThemeVisualKind.ObsidianGold || theme.Kind == ThemeVisualKind.CyberHud)
                return new LinearGradientBrush(theme.BorderColor, theme.BorderSecondary, 35);
            return new SolidColorBrush(theme.BorderColor);
        }

        private static DrawingBrush CreateScanlineBrush()
        {
            var g = new GeometryGroup();
            g.Children.Add(new RectangleGeometry(new Rect(0, 0, 8, 1.2)));
            var drawing = new GeometryDrawing(new SolidColorBrush(WpfColor.FromArgb(42, 0, 0, 0)), null, g);
            var db = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 8, 3.5),
                ViewportUnits = BrushMappingMode.Absolute
            };
            db.Freeze();
            return db;
        }

        private static DrawingBrush CreateDotMatrixBrush()
        {
            var dot = new EllipseGeometry(new WpfPoint(2.5, 2.5), 0.75, 0.75);
            var drawing = new GeometryDrawing(new SolidColorBrush(WpfColor.FromArgb(42, 255, 255, 255)), null, dot);
            var db = new DrawingBrush(drawing)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 6, 6),
                ViewportUnits = BrushMappingMode.Absolute
            };
            db.Freeze();
            return db;
        }

        /// <summary>
        /// How far icons may draw past the ends of the track. When the icons scroll as a wheel, the ones rolling
        /// off the ends are cut exactly at the track so they never poke out over the rounded case ends.
        /// </summary>
        private double WheelEndSlack(double trackLen)
        {
            int n = Profile.Items == null ? 0 : Profile.Items.Count;
            return n * SlotStep > trackLen + 2.0 ? 0.0 : 8.0;
        }

        private void UpdateDimensionsAndDecorOnly()
        {
            var theme = ThemePalette.Get(Profile.Theme);
            double maxAllowed = GetMaxScreenTrackLength();
            double trackLen = Math.Min(maxAllowed, Math.Max(SlotStep * 1.8, Profile.TrackLengthPx));
            double cross = ShelfCross;
            double vTopExtra = (Profile.IsVertical && Profile.ShowTitle) ? 20.0 : 0.0;

            double shellW, shellH;
            if (Profile.IsVertical)
            {
                shellW = cross;
                shellH = EndCapPad * 2 + vTopExtra + trackLen;

                _wheelCanvas.Width = cross;
                _wheelCanvas.Height = trackLen;
                _wheelCanvas.Margin = new Thickness(0, EndCapPad + vTopExtra, 0, EndCapPad);
                _wheelClip.Rect = new Rect(-30, -WheelEndSlack(trackLen), cross + 60, trackLen + 2 * WheelEndSlack(trackLen));

                _startResizeGrip.Width = double.NaN;
                _startResizeGrip.Height = 13;
                _startResizeGrip.HorizontalAlignment = HorizontalAlignment.Stretch;
                _startResizeGrip.VerticalAlignment = VerticalAlignment.Top;
                _startResizeGrip.Cursor = Profile.Locked ? Cursors.Arrow : Cursors.SizeNS;
                _startResizePill.Width = 22;
                _startResizePill.Height = 3;

                _endResizeGrip.Width = double.NaN;
                _endResizeGrip.Height = 13;
                _endResizeGrip.HorizontalAlignment = HorizontalAlignment.Stretch;
                _endResizeGrip.VerticalAlignment = VerticalAlignment.Bottom;
                _endResizeGrip.Cursor = Profile.Locked ? Cursors.Arrow : Cursors.SizeNS;
                _endResizePill.Width = 22;
                _endResizePill.Height = 3;

                // Just outside the case, on the side away from the screen edge, in the middle: never over an icon.
                bool atRight = IsDockedOnRightOrBottom();
                _moveGrip.Width = MoveGripDepth;
                _moveGrip.Height = 56;
                _moveGrip.HorizontalAlignment = atRight ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                _moveGrip.VerticalAlignment = VerticalAlignment.Center;
                _moveGrip.Margin = atRight ? new Thickness(-MoveGripDepth - 1, 0, 0, 0) : new Thickness(0, 0, -MoveGripDepth - 1, 0);
                _movePill.Width = 4;
                _movePill.Height = 32;
                _movePill.HorizontalAlignment = atRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                _movePill.VerticalAlignment = VerticalAlignment.Center;
                _movePill.Margin = atRight ? new Thickness(0, 0, 3, 0) : new Thickness(3, 0, 0, 0);
            }
            else
            {
                shellW = EndCapPad * 2 + trackLen;
                shellH = cross;

                _wheelCanvas.Width = trackLen;
                _wheelCanvas.Height = cross;
                _wheelCanvas.Margin = new Thickness(EndCapPad, 0, EndCapPad, 0);
                _wheelClip.Rect = new Rect(-WheelEndSlack(trackLen), -30, trackLen + 2 * WheelEndSlack(trackLen), cross + 60);

                _startResizeGrip.Width = 13;
                _startResizeGrip.Height = double.NaN;
                _startResizeGrip.HorizontalAlignment = HorizontalAlignment.Left;
                _startResizeGrip.VerticalAlignment = VerticalAlignment.Stretch;
                _startResizeGrip.Cursor = Profile.Locked ? Cursors.Arrow : Cursors.SizeWE;
                _startResizePill.Width = 3;
                _startResizePill.Height = 22;

                _endResizeGrip.Width = 13;
                _endResizeGrip.Height = double.NaN;
                _endResizeGrip.HorizontalAlignment = HorizontalAlignment.Right;
                _endResizeGrip.VerticalAlignment = VerticalAlignment.Stretch;
                _endResizeGrip.Cursor = Profile.Locked ? Cursors.Arrow : Cursors.SizeWE;
                _endResizePill.Width = 3;
                _endResizePill.Height = 22;

                // Just outside the case, on the side away from the screen edge, in the middle: never over an icon.
                bool atBottom = IsDockedOnRightOrBottom();
                _moveGrip.Width = 56;
                _moveGrip.Height = MoveGripDepth;
                _moveGrip.HorizontalAlignment = HorizontalAlignment.Center;
                _moveGrip.VerticalAlignment = atBottom ? VerticalAlignment.Top : VerticalAlignment.Bottom;
                _moveGrip.Margin = atBottom ? new Thickness(0, -MoveGripDepth - 1, 0, 0) : new Thickness(0, 0, 0, -MoveGripDepth - 1);
                _movePill.Width = 32;
                _movePill.Height = 4;
                _movePill.HorizontalAlignment = HorizontalAlignment.Center;
                _movePill.VerticalAlignment = atBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                _movePill.Margin = atBottom ? new Thickness(0, 0, 0, 3) : new Thickness(0, 3, 0, 0);
            }
            _moveGrip.Visibility = Profile.Locked ? Visibility.Collapsed : Visibility.Visible;
            // The handle takes the theme's text color, so it reads on light and dark cases alike.
            var gripTheme = ThemePalette.Get(Profile.Theme);
            _movePill.Background = new SolidColorBrush(WpfColor.FromArgb(230, gripTheme.TextColor.R, gripTheme.TextColor.G, gripTheme.TextColor.B));
            _movePill.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 0, 0, 0));
            _movePill.BorderThickness = new Thickness(0.6);

            _shellContainer.Width = shellW;
            _shellContainer.Height = shellH;
            Width = shellW + OuterMargin * 2;
            Height = shellH + OuterMargin * 2;

            if (Profile.ShowTitle)
            {
                _floatingTitleBadge.Visibility = Visibility.Visible;
                _floatingTitleText.Text = Profile.Title;
                if (Profile.IsVertical)
                {
                    _floatingTitleBadge.HorizontalAlignment = HorizontalAlignment.Center;
                    _floatingTitleBadge.VerticalAlignment = VerticalAlignment.Top;
                    _floatingTitleBadge.Margin = new Thickness(0, 8, 0, 0);
                    _floatingTitleBadge.Background = WpfBrushes.Transparent;
                    _floatingTitleBadge.BorderThickness = new Thickness(0);
                    _floatingTitleText.MaxWidth = Math.Max(42, cross - 8);
                }
                else
                {
                    _floatingTitleBadge.HorizontalAlignment = HorizontalAlignment.Center;
                    _floatingTitleBadge.VerticalAlignment = VerticalAlignment.Top;
                    _floatingTitleBadge.Margin = new Thickness(0, -11, 0, 0);
                    _floatingTitleBadge.Background = new SolidColorBrush(theme.BgTop);
                    _floatingTitleBadge.BorderBrush = new SolidColorBrush(theme.BorderColor);
                    _floatingTitleBadge.BorderThickness = new Thickness(1);
                    _floatingTitleText.MaxWidth = 160;
                }
            }
            else
            {
                _floatingTitleBadge.Visibility = Visibility.Collapsed;
            }

            RenderShellAndFrameGeometry(theme, shellW, shellH);
        }

        internal static LinearGradientBrush TwoTone(string start, string end)
        {
            var brush = new LinearGradientBrush(NeonPreset.Get(start).Primary, NeonPreset.Get(end).Primary, 45);
            brush.Freeze();
            return brush;
        }

        private static DrawingBrush MakeDotTexture()
        {
            var tile = new Rect(0, 0, 7, 7);
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                dc.DrawRectangle(new SolidColorBrush(WpfColor.FromArgb(190, 24, 26, 35)), null, tile);
                dc.DrawEllipse(new SolidColorBrush(WpfColor.FromArgb(125, 181, 169, 200)), null, new WpfPoint(3.5, 3.5), 0.8, 0.8);
            }
            var brush = new DrawingBrush(drawing) { ViewportUnits = BrushMappingMode.Absolute, Viewport = tile, TileMode = TileMode.Tile };
            brush.Freeze();
            return brush;
        }

        internal static readonly DrawingBrush DotTexture = MakeDotTexture();
        internal static readonly LinearGradientBrush FrostedSurface = MakeFrostedSurface();
        internal static readonly DrawingBrush CarbonTexture = MakeCarbonTexture();
        internal static readonly LinearGradientBrush AuroraFill = MakeAuroraFill();
        internal static readonly LinearGradientBrush FrostFill = MakeFrostFill();
        internal static readonly DrawingBrush GridTexture = MakeGridTexture();

        /// <summary>Woven carbon fibre: alternating light and dark half-cells, like a twill weave.</summary>
        private static DrawingBrush MakeCarbonTexture()
        {
            var tile = new Rect(0, 0, 8, 8);
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                dc.DrawRectangle(new SolidColorBrush(WpfColor.FromArgb(232, 20, 21, 24)), null, tile);
                var light = new LinearGradientBrush(WpfColor.FromArgb(235, 52, 54, 60), WpfColor.FromArgb(235, 30, 31, 35), 90);
                var dark = new LinearGradientBrush(WpfColor.FromArgb(235, 36, 37, 42), WpfColor.FromArgb(235, 18, 19, 22), 0);
                dc.DrawRectangle(light, null, new Rect(0, 0, 4, 4));
                dc.DrawRectangle(dark, null, new Rect(4, 0, 4, 4));
                dc.DrawRectangle(dark, null, new Rect(0, 4, 4, 4));
                dc.DrawRectangle(light, null, new Rect(4, 4, 4, 4));
            }
            var brush = new DrawingBrush(drawing) { ViewportUnits = BrushMappingMode.Absolute, Viewport = tile, TileMode = TileMode.Tile };
            brush.Freeze();
            return brush;
        }

        /// <summary>Northern-lights glass: teal into violet into rose.</summary>
        private static LinearGradientBrush MakeAuroraFill()
        {
            var brush = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
            brush.GradientStops.Add(new GradientStop(WpfColor.FromArgb(205, 12, 84, 92), 0.0));
            brush.GradientStops.Add(new GradientStop(WpfColor.FromArgb(205, 42, 52, 120), 0.45));
            brush.GradientStops.Add(new GradientStop(WpfColor.FromArgb(205, 102, 36, 104), 0.8));
            brush.GradientStops.Add(new GradientStop(WpfColor.FromArgb(205, 128, 40, 78), 1.0));
            brush.Freeze();
            return brush;
        }

        /// <summary>Pale milky glass for light desktops.</summary>
        private static LinearGradientBrush MakeFrostFill()
        {
            var brush = new LinearGradientBrush(WpfColor.FromArgb(150, 246, 249, 255), WpfColor.FromArgb(110, 214, 224, 238), 90);
            brush.Freeze();
            return brush;
        }

        /// <summary>Fine blueprint grid over dark navy.</summary>
        private static DrawingBrush MakeGridTexture()
        {
            var tile = new Rect(0, 0, 10, 10);
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open())
            {
                dc.DrawRectangle(new SolidColorBrush(WpfColor.FromArgb(215, 14, 28, 52)), null, tile);
                var line = new Pen(new SolidColorBrush(WpfColor.FromArgb(70, 110, 170, 235)), 0.6);
                dc.DrawLine(line, new WpfPoint(0, 0.3), new WpfPoint(10, 0.3));
                dc.DrawLine(line, new WpfPoint(0.3, 0), new WpfPoint(0.3, 10));
            }
            var brush = new DrawingBrush(drawing) { ViewportUnits = BrushMappingMode.Absolute, Viewport = tile, TileMode = TileMode.Tile };
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush MakeFrostedSurface()
        {
            var brush = new LinearGradientBrush(WpfColor.FromArgb(164, 231, 242, 255), WpfColor.FromArgb(80, 164, 187, 213), 90);
            brush.Freeze();
            return brush;
        }

        private List<UIElement> _frameGlowHosts;
        private bool _frameGlowAttached = true;

        /// <summary>
        /// Takes the frame glow off while it is invisible (glow set to 0, or a stealth light at rest). An effect still
        /// costs a full blur on every frame even at zero opacity; nothing on screen changes.
        /// </summary>
        private void SetFrameGlowAttached(bool on)
        {
            if (_frameGlowHosts == null)
            {
                _frameGlowHosts = new List<UIElement>();
                CollectFrameGlowHosts(this);
                _frameGlowAttached = true;
            }
            if (on == _frameGlowAttached) return;
            foreach (var host in _frameGlowHosts) host.Effect = on ? _auraFrameShadow : null;
            _frameGlowAttached = on;
        }

        private void CollectFrameGlowHosts(DependencyObject d)
        {
            var u = d as UIElement;
            if (u != null && u.Effect == _auraFrameShadow) _frameGlowHosts.Add(u);
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++) CollectFrameGlowHosts(VisualTreeHelper.GetChild(d, i));
        }

        internal bool IconShadowBakedForTest(int i)
        {
            if (i < 0 || i >= _slotVisuals.Count || _slotVisuals[i].Img == null) return false;
            var img = _slotVisuals[i].Img;
            return img.Effect == null && img.Margin.Left < 0 && img.Source is System.Windows.Media.Imaging.BitmapSource;
        }

        internal int FrameGlowHostsForTest { get { return _frameGlowHosts == null ? -1 : _frameGlowHosts.Count(h => h.Effect != null); } }

        private void RenderShellAndFrameGeometry(ThemePalette theme, double w, double h)
        {
            _frameGlowHosts = null;
            _decorCanvas.Width = w;
            _decorCanvas.Height = h;
            _decorCanvas.Children.Clear();

            string fStyle = string.IsNullOrWhiteSpace(Profile.FrameStyle) ? "ThemeDefault" : Profile.FrameStyle;
            bool rightOrBottom = IsDockedOnRightOrBottom();

            // Resolve HexTech if ThemeDefault + CyberHud
            if (string.Equals(fStyle, "ThemeDefault", StringComparison.OrdinalIgnoreCase) && theme.Kind == ThemeVisualKind.CyberHud)
                fStyle = "HexTech";

            Brush fillOverride = null;
            if (Profile.ShellFillMode == "Transparent") fillOverride = WpfBrushes.Transparent;
            if (Profile.ShellFillMode == "Smoked") fillOverride = new SolidColorBrush(WpfColor.FromArgb(150, 18, 20, 26));
            if (Profile.ShellFillMode == "Custom") fillOverride = new SolidColorBrush(NeonPreset.Get(Profile.ShellFillColor).Primary);
            if (Profile.ShellFillMode == "TwoTone") fillOverride = TwoTone(Profile.GradientStart, Profile.GradientEnd);
            if (Profile.ShellFillMode == "Dotted") fillOverride = DotTexture;
            if (Profile.ShellFillMode == "Carbon") fillOverride = CarbonTexture;
            if (Profile.ShellFillMode == "Aurora") fillOverride = AuroraFill;
            if (Profile.ShellFillMode == "Frost") fillOverride = FrostFill;
            if (Profile.ShellFillMode == "Blueprint") fillOverride = GridTexture;
            if (Profile.ShellFillMode == "Wallpaper")
            {
                // Glass tinted with the wallpaper's own color; smoked glass when there is no wallpaper image.
                WpfColor? tint = SystemTheme.WallpaperTint();
                fillOverride = new SolidColorBrush(tint ?? WpfColor.FromArgb(150, 18, 20, 26));
            }
            // A moving case background replaces the still fill while it is switched on.
            if (ShellAnimator.IsOn(Profile.ShellAnimation))
            {
                var cols = Profile.EnsureShellAnimColors().Select(k => NeonPreset.Get(k).Primary).ToList();
                _shellAnim = new ShellAnimator(Profile.ShellAnimation, cols, Profile.IsVertical, w, h, _shellAnim != null ? _shellAnim.Time : 0.0,
                    new ShellAnimOptions { Intensity = Profile.ShellAnimIntensity / 100.0, Amount = (Profile.ShellAnimAmount <= 0 ? 100 : Profile.ShellAnimAmount) / 100.0, Reverse = Profile.ShellAnimReverse });
                fillOverride = _shellAnim.Brush;
                WakeRenderLoop();
            }
            else _shellAnim = null;
            double opacity = theme.Kind == ThemeVisualKind.GhostFloat ? _ghostShellBlend : 1.0;
            _shellBorder.Opacity = _glossBorder.Opacity = _decorCanvas.Opacity = opacity;

            // Non-rectangular / Open-sided custom frame geometries!
            if (!string.Equals(fStyle, "ThemeDefault", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(fStyle, "CapsulePill", StringComparison.OrdinalIgnoreCase))
            {
                _shellBorder.Background = WpfBrushes.Transparent;
                _shellBorder.BorderBrush = WpfBrushes.Transparent;
                _shellBorder.BorderThickness = new Thickness(0);
                _shellBorder.Effect = null;
                _glossBorder.BorderThickness = new Thickness(0);

                RenderSculpturalFrame(fStyle, theme, w, h, rightOrBottom, fillOverride);
                return;
            }

            // Standard or CapsulePill rounded shell
            double cr = string.Equals(fStyle, "CapsulePill", StringComparison.OrdinalIgnoreCase)
                ? (Math.Min(w, h) * 0.5)
                : theme.CornerRadius;

            _shellBorder.CornerRadius = new CornerRadius(cr);
            _shellBorder.BorderThickness = new Thickness(IsAuraFrameActive() ? Math.Max(2.0, theme.BorderWidth) : theme.BorderWidth);
            _shellBorder.Background = fillOverride ?? new LinearGradientBrush(theme.BgTop, theme.BgBottom, 90);
            _shellBorder.BorderBrush = MakeBorderGradient(theme);
            _shellBorder.Effect = IsAuraFrameActive()
                ? _auraFrameShadow
                : new DropShadowEffect
                {
                    Color = theme.ShadowColor,
                    BlurRadius = theme.Kind == ThemeVisualKind.MacGlass ? 26 : 20,
                    ShadowDepth = theme.Kind == ThemeVisualKind.MacGlass ? 6 : 4,
                    Opacity = theme.ShadowOpacity
                };

            _glossBorder.CornerRadius = new CornerRadius(Math.Max(3, cr - 1.2));
            _glossBorder.BorderThickness = theme.Kind == ThemeVisualKind.Win11Mica ? new Thickness(0, 1, 0, 0) : new Thickness(1, 1, 1, 0);
            _glossBorder.BorderBrush = new SolidColorBrush(theme.InnerGloss);
            // Add theme signature accents on ThemeDefault
            if (string.Equals(fStyle, "ThemeDefault", StringComparison.OrdinalIgnoreCase))
            {
                if (fillOverride == null) RenderThemeDefaultAccents(theme, w, h);
            }
        }

        private void RenderSculpturalFrame(string fStyle, ThemePalette theme, double w, double h, bool rightOrBottom, Brush fillOverride)
        {
            var strokeBrush = MakeBorderGradient(theme);
            var fillBrush = fillOverride ?? new LinearGradientBrush(theme.BgTop, theme.BgBottom, 90);
            WpfColor fAccent = ResolveFrameAccentColor(theme);
            bool hasCustomFrameCol = !string.IsNullOrWhiteSpace(Profile.FrameCustomColor)
                                  && !string.Equals(Profile.FrameCustomColor, "Auto", StringComparison.OrdinalIgnoreCase);
            Effect frameShadow = IsAuraFrameActive()
                ? (Effect)_auraFrameShadow
                : new DropShadowEffect
                {
                    Color = hasCustomFrameCol ? fAccent : theme.ShadowColor,
                    BlurRadius = 18,
                    ShadowDepth = hasCustomFrameCol ? 0 : 2,
                    Opacity = hasCustomFrameCol ? 0.72 : theme.ShadowOpacity
                };

            if (fillOverride != null && (fStyle == "FloatingIslands" || fStyle == "SpineRail"))
            {
                _shellBorder.CornerRadius = new CornerRadius(theme.CornerRadius);
                _shellBorder.Background = fillOverride;
            }

            if (string.Equals(fStyle, "FloatingIslands", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (string.Equals(fStyle, "OutlineOnly", StringComparison.OrdinalIgnoreCase))
            {
                // Hairline outline with an empty middle: the desktop shows through unless a fill is picked.
                double cr = Math.Min(18.0, Math.Min(w, h) * 0.34);
                _decorCanvas.Children.Add(new Border
                {
                    Width = w, Height = h,
                    CornerRadius = new CornerRadius(cr),
                    Background = fillOverride ?? WpfBrushes.Transparent,
                    BorderBrush = strokeBrush,
                    BorderThickness = new Thickness(1.4),
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 8, ShadowDepth = 0, Opacity = 0.5 }
                });
                return;
            }

            if (string.Equals(fStyle, "DashedNeon", StringComparison.OrdinalIgnoreCase))
            {
                double cr = Math.Min(18.0, Math.Min(w, h) * 0.34);
                _decorCanvas.Children.Add(new Border
                {
                    Width = w, Height = h,
                    CornerRadius = new CornerRadius(cr),
                    Background = fillOverride ?? new SolidColorBrush(WpfColor.FromArgb(150, theme.BgTop.R, theme.BgTop.G, theme.BgTop.B))
                });
                _decorCanvas.Children.Add(new Rectangle
                {
                    Width = Math.Max(4, w - 2), Height = Math.Max(4, h - 2),
                    RadiusX = Math.Max(0, cr - 1), RadiusY = Math.Max(0, cr - 1),
                    Stroke = strokeBrush,
                    StrokeThickness = 2.0,
                    StrokeDashArray = new DoubleCollection { 4, 2.5 },
                    StrokeDashCap = PenLineCap.Round,
                    Margin = new Thickness(1),
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.8 }
                });
                return;
            }

            if (string.Equals(fStyle, "BevelSlab", StringComparison.OrdinalIgnoreCase))
            {
                // Raised slab: lit top edge, shaded bottom edge and a soft drop shadow, like a physical tray.
                double cr = Math.Min(16.0, Math.Min(w, h) * 0.3);
                _decorCanvas.Children.Add(new Border
                {
                    Width = w, Height = h,
                    CornerRadius = new CornerRadius(cr),
                    Background = fillBrush,
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = 0.55 }
                });
                var bevel = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(0, 1) };
                bevel.GradientStops.Add(new GradientStop(WpfColor.FromArgb(150, 255, 255, 255), 0.0));
                bevel.GradientStops.Add(new GradientStop(WpfColor.FromArgb(20, 255, 255, 255), 0.35));
                bevel.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, 0, 0, 0), 0.65));
                bevel.GradientStops.Add(new GradientStop(WpfColor.FromArgb(150, 0, 0, 0), 1.0));
                _decorCanvas.Children.Add(new Border
                {
                    Width = w, Height = h,
                    CornerRadius = new CornerRadius(cr),
                    BorderBrush = IsAuraFrameActive() ? strokeBrush : bevel,
                    BorderThickness = new Thickness(IsAuraFrameActive() ? 2.0 : 1.6)
                });
                if (fillOverride == null)
                {
                    var sheen = new Border
                    {
                        Width = Math.Max(8, w - 6), Height = Math.Max(4, h * 0.4),
                        CornerRadius = new CornerRadius(Math.Max(3, cr - 3), Math.Max(3, cr - 3), 2, 2),
                        Background = new LinearGradientBrush(WpfColor.FromArgb(34, 255, 255, 255), WpfColor.FromArgb(0, 255, 255, 255), 90)
                    };
                    Canvas.SetLeft(sheen, 3); Canvas.SetTop(sheen, 3);
                    _decorCanvas.Children.Add(sheen);
                }
                return;
            }

            if (string.Equals(fStyle, "GlassBar", StringComparison.OrdinalIgnoreCase))
            {
                // BORDERLESS FROSTED GLASS STRIP: Zero outer stroke, pure soft glass + optional Aura underglow!
                double cr = Math.Min(22.0, Math.Min(w, h) * 0.38);
                var glass = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(cr),
                    Background = fillOverride ?? new LinearGradientBrush(
                        WpfColor.FromArgb(175, theme.BgTop.R, theme.BgTop.G, theme.BgTop.B),
                        WpfColor.FromArgb(195, theme.BgBottom.R, theme.BgBottom.G, theme.BgBottom.B), 90),
                    Effect = IsAuraFrameActive()
                        ? (Effect)_auraFrameShadow
                        : new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45 }
                };
                var sheen = new Border
                {
                    Width = Math.Max(8, w - 4),
                    Height = Profile.IsVertical ? Math.Max(8, h - 4) : Math.Max(8, h * 0.45),
                    CornerRadius = new CornerRadius(Math.Max(4, cr - 2)),
                    Background = new LinearGradientBrush(
                        WpfColor.FromArgb(46, 255, 255, 255),
                        WpfColor.FromArgb(0, 255, 255, 255),
                        Profile.IsVertical ? 0 : 90)
                };
                Canvas.SetLeft(sheen, 2);
                Canvas.SetTop(sheen, 2);
                _decorCanvas.Children.Add(glass);
                if (fillOverride == null) _decorCanvas.Children.Add(sheen);
                // Borderless by design; when the light flows on the frame it gets a thin lit edge to flow along.
                if (IsAuraFrameActive())
                    _decorCanvas.Children.Add(new Border { Width = w, Height = h, CornerRadius = new CornerRadius(cr), BorderBrush = strokeBrush, BorderThickness = new Thickness(1.4) });
                return;
            }

            if (string.Equals(fStyle, "DoubleNeonFrame", StringComparison.OrdinalIgnoreCase))
            {
                // DOUBLE CONCENTRIC NEON BEZEL: Outer glowing rim + 3px dark gap + crisp inner metallic rim
                double cr = Math.Min(20.0, Math.Min(w, h) * 0.36);
                var outerRim = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(cr),
                    Background = fillBrush,
                    BorderBrush = strokeBrush,
                    BorderThickness = new Thickness(1.8),
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.68 }
                };
                var innerRim = new Border
                {
                    Width = Math.Max(8, w - 8),
                    Height = Math.Max(8, h - 8),
                    CornerRadius = new CornerRadius(Math.Max(4, cr - 4)),
                    Background = WpfBrushes.Transparent,
                    BorderBrush = (IsAuraFrameActive() || hasCustomFrameCol) ? strokeBrush : (Brush)new SolidColorBrush(WpfColor.FromArgb(115, fAccent.R, fAccent.G, fAccent.B)),
                    BorderThickness = new Thickness(1.0)
                };
                Canvas.SetLeft(innerRim, 4);
                Canvas.SetTop(innerRim, 4);
                _decorCanvas.Children.Add(outerRim);
                _decorCanvas.Children.Add(innerRim);
                return;
            }

            if (string.Equals(fStyle, "SplitSideRails", StringComparison.OrdinalIgnoreCase))
            {
                // OPEN ENDS + DUAL PARALLEL ENERGY RAILS (||)
                var core = new Border
                {
                    Width = Profile.IsVertical ? Math.Max(8, w - 4) : w,
                    Height = Profile.IsVertical ? h : Math.Max(8, h - 4),
                    CornerRadius = new CornerRadius(10),
                    Background = fillOverride ?? new SolidColorBrush(WpfColor.FromArgb(155, theme.BgTop.R, theme.BgTop.G, theme.BgTop.B))
                };
                Canvas.SetLeft(core, Profile.IsVertical ? 2 : 0);
                Canvas.SetTop(core, Profile.IsVertical ? 0 : 2);
                _decorCanvas.Children.Add(core);

                Effect railGlow = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 11, ShadowDepth = 0, Opacity = 0.88 };
                if (Profile.IsVertical)
                {
                    var leftRail = new Border { Width = 2.6, Height = Math.Max(16, h - 18), CornerRadius = new CornerRadius(1.3), Background = strokeBrush, Effect = railGlow };
                    var rightRail = new Border { Width = 2.6, Height = Math.Max(16, h - 18), CornerRadius = new CornerRadius(1.3), Background = strokeBrush, Effect = railGlow };
                    Canvas.SetLeft(leftRail, 0.5); Canvas.SetTop(leftRail, 9);
                    Canvas.SetLeft(rightRail, w - 3.1); Canvas.SetTop(rightRail, 9);
                    _decorCanvas.Children.Add(leftRail);
                    _decorCanvas.Children.Add(rightRail);
                }
                else
                {
                    var topRail = new Border { Width = Math.Max(16, w - 18), Height = 2.6, CornerRadius = new CornerRadius(1.3), Background = strokeBrush, Effect = railGlow };
                    var botRail = new Border { Width = Math.Max(16, w - 18), Height = 2.6, CornerRadius = new CornerRadius(1.3), Background = strokeBrush, Effect = railGlow };
                    Canvas.SetLeft(topRail, 9); Canvas.SetTop(topRail, 0.5);
                    Canvas.SetLeft(botRail, 9); Canvas.SetTop(botRail, h - 3.1);
                    _decorCanvas.Children.Add(topRail);
                    _decorCanvas.Children.Add(botRail);
                }
                return;
            }

            if (string.Equals(fStyle, "CornerBrackets", StringComparison.OrdinalIgnoreCase))
            {
                var mistBg = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(18),
                    Background = fillOverride ?? new SolidColorBrush(WpfColor.FromArgb(115, theme.BgTop.R, theme.BgTop.G, theme.BgTop.B))
                };
                _decorCanvas.Children.Add(mistBg);

                var sg = new StreamGeometry();
                double cap = 22.0;
                double r = 14.0;
                using (var ctx = sg.Open())
                {
                    if (Profile.IsVertical)
                    {
                        ctx.BeginFigure(new WpfPoint(0, cap), false, false);
                        ctx.LineTo(new WpfPoint(0, r), true, false);
                        ctx.ArcTo(new WpfPoint(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                        ctx.LineTo(new WpfPoint(w - r, 0), true, false);
                        ctx.ArcTo(new WpfPoint(w, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                        ctx.LineTo(new WpfPoint(w, cap), true, false);

                        ctx.BeginFigure(new WpfPoint(0, h - cap), false, false);
                        ctx.LineTo(new WpfPoint(0, h - r), true, false);
                        ctx.ArcTo(new WpfPoint(r, h), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
                        ctx.LineTo(new WpfPoint(w - r, h), true, false);
                        ctx.ArcTo(new WpfPoint(w, h - r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
                        ctx.LineTo(new WpfPoint(w, h - cap), true, false);
                    }
                    else
                    {
                        ctx.BeginFigure(new WpfPoint(cap, 0), false, false);
                        ctx.LineTo(new WpfPoint(r, 0), true, false);
                        ctx.ArcTo(new WpfPoint(0, r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
                        ctx.LineTo(new WpfPoint(0, h - r), true, false);
                        ctx.ArcTo(new WpfPoint(r, h), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, false);
                        ctx.LineTo(new WpfPoint(cap, h), true, false);

                        ctx.BeginFigure(new WpfPoint(w - cap, 0), false, false);
                        ctx.LineTo(new WpfPoint(w - r, 0), true, false);
                        ctx.ArcTo(new WpfPoint(w, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                        ctx.LineTo(new WpfPoint(w, h - r), true, false);
                        ctx.ArcTo(new WpfPoint(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                        ctx.LineTo(new WpfPoint(w - cap, h), true, false);
                    }
                }
                sg.Freeze();
                _decorCanvas.Children.Add(new WpfPath
                {
                    Data = sg,
                    Stroke = strokeBrush,
                    StrokeThickness = 2.6,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 11, ShadowDepth = 0, Opacity = 0.88 }
                });
                return;
            }

            if (string.Equals(fStyle, "SpineRail", StringComparison.OrdinalIgnoreCase))
            {
                var rail = new Border
                {
                    CornerRadius = new CornerRadius(2.5),
                    Background = strokeBrush,
                    Effect = IsAuraFrameActive() ? (Effect)_auraFrameShadow : new DropShadowEffect { Color = fAccent, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.95 }
                };
                var aura = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Background = fillOverride == null ? new SolidColorBrush(WpfColor.FromArgb(48, theme.BgTop.R, theme.BgTop.G, theme.BgTop.B)) : WpfBrushes.Transparent
                };
                // On a filled, rounded case the rail stops where the corners start curving, so it never pokes out.
                double railInset = fillOverride == null ? 6.0
                    : Math.Max(6.0, Math.Min(_shellBorder.CornerRadius.TopLeft, (Profile.IsVertical ? w : h) / 2.0));
                if (Profile.IsVertical)
                {
                    rail.Width = 4.5;
                    rail.Height = Math.Max(20, h - 2 * railInset);
                    Canvas.SetLeft(rail, rightOrBottom ? (w - 5.5) : 1.0);
                    Canvas.SetTop(rail, railInset);
                    // The glow band reaches into the rail so the two read as one piece.
                    aura.Width = w * 0.58 - 3; aura.Height = h - 12;
                    Canvas.SetLeft(aura, rightOrBottom ? (w * 0.42) : 3); Canvas.SetTop(aura, 6);
                }
                else
                {
                    rail.Width = Math.Max(20, w - 2 * railInset);
                    rail.Height = 4.5;
                    Canvas.SetLeft(rail, railInset);
                    Canvas.SetTop(rail, rightOrBottom ? (h - 5.5) : 1.0);
                    aura.Width = w - 12; aura.Height = h * 0.58 - 3;
                    Canvas.SetLeft(aura, 6); Canvas.SetTop(aura, rightOrBottom ? (h * 0.42) : 3);
                }
                _decorCanvas.Children.Add(aura);
                _decorCanvas.Children.Add(rail);
                return;
            }

            // HexTech / Cyberpunk 2077 Kiroshi HUD: Asymmetric industrial military chamfered armor + CRT scanlines!
            bool isCyberTheme = (theme.Kind == ThemeVisualKind.CyberHud);
            double bigCut = Math.Min(15.0, Math.Min(w, h) * 0.28);
            double smallCut = isCyberTheme ? Math.Min(5.0, bigCut * 0.35) : bigCut;

            var hexPts = new PointCollection
            {
                new WpfPoint(bigCut, 0),
                new WpfPoint(w - smallCut, 0),
                new WpfPoint(w, smallCut),
                new WpfPoint(w, h - bigCut),
                new WpfPoint(w - bigCut, h),
                new WpfPoint(smallCut, h),
                new WpfPoint(0, h - smallCut),
                new WpfPoint(0, bigCut)
            };
            _decorCanvas.Children.Add(new Polygon
            {
                Points = hexPts,
                Fill = fillBrush,
                Stroke = strokeBrush,
                StrokeThickness = Math.Max(1.9, theme.BorderWidth),
                StrokeLineJoin = PenLineJoin.Bevel,
                Effect = frameShadow
            });

            if (isCyberTheme)
            {
                // Subtle CRT scanline texture across the Night City HUD surface
                _decorCanvas.Children.Add(new Polygon
                {
                    Points = hexPts,
                    Fill = fillOverride == null ? (Brush)CreateScanlineBrush() : WpfBrushes.Transparent,
                    IsHitTestVisible = false
                });

                // Side Kiroshi diagnostic telemetry notches (on left/right flanks — zero overlap with resize grips!)
                var cyanTick = new SolidColorBrush(WpfColor.FromRgb(0, 240, 255));
                var redTick = new SolidColorBrush(WpfColor.FromRgb(255, 0, 60));
                if (Profile.IsVertical && h > 90)
                {
                    var t1 = new Rectangle { Width = 2.5, Height = 14, Fill = cyanTick };
                    Canvas.SetLeft(t1, -1); Canvas.SetTop(t1, bigCut + 10);
                    var t2 = new Rectangle { Width = 2.5, Height = 14, Fill = redTick };
                    Canvas.SetLeft(t2, w - 1.5); Canvas.SetTop(t2, h - bigCut - 24);
                    _decorCanvas.Children.Add(t1);
                    _decorCanvas.Children.Add(t2);
                }
                else if (!Profile.IsVertical && w > 90)
                {
                    var t1 = new Rectangle { Width = 14, Height = 2.5, Fill = cyanTick };
                    Canvas.SetLeft(t1, bigCut + 10); Canvas.SetTop(t1, -1);
                    var t2 = new Rectangle { Width = 14, Height = 2.5, Fill = redTick };
                    Canvas.SetLeft(t2, w - bigCut - 24); Canvas.SetTop(t2, h - 1.5);
                    _decorCanvas.Children.Add(t1);
                    _decorCanvas.Children.Add(t2);
                }
            }

            // Clean inner chamfered tech accent line
            double inPad = 4.0;
            double inBig = Math.Max(4.0, bigCut - 3.0);
            double inSmall = Math.Max(2.0, smallCut - 2.0);
            var innerPts = new PointCollection
            {
                new WpfPoint(inPad + inBig, inPad),
                new WpfPoint(w - inPad - inSmall, inPad),
                new WpfPoint(w - inPad, inPad + inSmall),
                new WpfPoint(w - inPad, h - inPad - inBig),
                new WpfPoint(w - inPad - inBig, h - inPad),
                new WpfPoint(inPad + inSmall, h - inPad),
                new WpfPoint(inPad, h - inPad - inSmall),
                new WpfPoint(inPad, inPad + inBig)
            };
            _decorCanvas.Children.Add(new Polygon
            {
                Points = innerPts,
                Fill = WpfBrushes.Transparent,
                Stroke = new SolidColorBrush(WpfColor.FromArgb(isCyberTheme ? (byte)110 : (byte)60, theme.AccentColor.R, theme.AccentColor.G, theme.AccentColor.B)),
                StrokeThickness = 1.0
            });
        }

        private void RenderThemeDefaultAccents(ThemePalette theme, double w, double h)
        {
            if (theme.Kind == ThemeVisualKind.CarbonRog)
            {
                var slashBrush = new SolidColorBrush(WpfColor.FromArgb(195, theme.AccentColor.R, theme.AccentColor.G, theme.AccentColor.B));
                _decorCanvas.Children.Add(new Polygon
                {
                    Points = new PointCollection { new WpfPoint(14, 0), new WpfPoint(20, 0), new WpfPoint(12, 10), new WpfPoint(6, 10) },
                    Fill = slashBrush
                });
                _decorCanvas.Children.Add(new Polygon
                {
                    Points = new PointCollection { new WpfPoint(w - 12, h - 10), new WpfPoint(w - 6, h - 10), new WpfPoint(w - 14, h), new WpfPoint(w - 20, h) },
                    Fill = slashBrush
                });
            }
            else if (theme.Kind == ThemeVisualKind.Synthwave)
            {
                bool rightOrBottom = IsDockedOnRightOrBottom();
                var horizon = new Border
                {
                    Width = Profile.IsVertical ? 2.5 : Math.Max(20, w - 36),
                    Height = Profile.IsVertical ? Math.Max(20, h - 36) : 2.5,
                    CornerRadius = new CornerRadius(1.2),
                    Background = new LinearGradientBrush(
                        WpfColor.FromArgb(0, theme.BorderSecondary.R, theme.BorderSecondary.G, theme.BorderSecondary.B),
                        WpfColor.FromArgb(235, theme.AccentColor.R, theme.AccentColor.G, theme.AccentColor.B),
                        Profile.IsVertical ? 90 : 0),
                    Effect = new DropShadowEffect { Color = theme.BorderColor, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9 }
                };
                Canvas.SetLeft(horizon, Profile.IsVertical ? (rightOrBottom ? (w - 4) : 1.5) : 18);
                Canvas.SetTop(horizon, Profile.IsVertical ? 18 : (rightOrBottom ? (h - 4) : 1.5));
                _decorCanvas.Children.Add(horizon);
            }
            else if (theme.Kind == ThemeVisualKind.ObsidianGold)
            {
                var goldBrush = new SolidColorBrush(WpfColor.FromArgb(210, theme.AccentColor.R, theme.AccentColor.G, theme.AccentColor.B));
                var d1 = new Polygon { Points = new PointCollection { new WpfPoint(4, 0), new WpfPoint(8, 4), new WpfPoint(4, 8), new WpfPoint(0, 4) }, Fill = goldBrush };
                var d2 = new Polygon { Points = new PointCollection { new WpfPoint(4, 0), new WpfPoint(8, 4), new WpfPoint(4, 8), new WpfPoint(0, 4) }, Fill = goldBrush };
                if (Profile.IsVertical)
                {
                    Canvas.SetLeft(d1, (w - 8) / 2.0); Canvas.SetTop(d1, 5);
                    Canvas.SetLeft(d2, (w - 8) / 2.0); Canvas.SetTop(d2, h - 13);
                }
                else
                {
                    Canvas.SetLeft(d1, 5); Canvas.SetTop(d1, (h - 8) / 2.0);
                    Canvas.SetLeft(d2, w - 13); Canvas.SetTop(d2, (h - 8) / 2.0);
                }
                _decorCanvas.Children.Add(d1);
                _decorCanvas.Children.Add(d2);
            }
            else if (theme.Kind == ThemeVisualKind.MacGlass || theme.Kind == ThemeVisualKind.LiquidGlass)
            {
                var sheen = new Border
                {
                    Width = Math.Max(10, w - 4),
                    Height = Profile.IsVertical ? Math.Max(10, h - 4) : Math.Max(8, h * 0.48),
                    // A vertical sheen runs the full height, so its lower corners must follow the case's round
                    // corners too; with a fixed small radius they poked out below the curve as a pale smudge.
                    CornerRadius = Profile.IsVertical
                        ? new CornerRadius(Math.Max(4, theme.CornerRadius - 2))
                        : new CornerRadius(Math.Max(4, theme.CornerRadius - 2), Math.Max(4, theme.CornerRadius - 2), 8, 8),
                    Background = new LinearGradientBrush(theme.InnerGloss, WpfColor.FromArgb(0, 255, 255, 255), Profile.IsVertical ? 0 : 90),
                    Opacity = theme.Kind == ThemeVisualKind.LiquidGlass ? 0.72 : 0.55
                };
                // Clip to the case's real (clamped) rounded outline so no corner of the sheen can show outside it.
                double shellR = Math.Max(0.0, Math.Min(theme.CornerRadius, Math.Min(w, h) / 2.0) - 2.0);
                sheen.Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(10, w - 4), Math.Max(10, h - 4)), shellR, shellR);
                Canvas.SetLeft(sheen, 2); Canvas.SetTop(sheen, 2);
                _decorCanvas.Children.Add(sheen);
            }
            else if (theme.Kind == ThemeVisualKind.NothingMatrix)
            {
                // Nothing OS Dot-Matrix texture + signature crimson LED dot
                var matrix = new Border
                {
                    Width = Math.Max(8, w - 4),
                    Height = Math.Max(8, h - 4),
                    CornerRadius = new CornerRadius(Math.Max(4, theme.CornerRadius - 2)),
                    Background = CreateDotMatrixBrush()
                };
                Canvas.SetLeft(matrix, 2); Canvas.SetTop(matrix, 2);
                _decorCanvas.Children.Add(matrix);

                var redLed = new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = new SolidColorBrush(WpfColor.FromRgb(215, 25, 33)),
                    Effect = new DropShadowEffect { Color = WpfColor.FromRgb(215, 25, 33), BlurRadius = 6, ShadowDepth = 0, Opacity = 0.9 }
                };
                Canvas.SetLeft(redLed, Profile.IsVertical ? (w - 11) : 9);
                Canvas.SetTop(redLed, 7);
                _decorCanvas.Children.Add(redLed);
            }
        }

        private double ResolveIconRadiusRatio(ThemePalette theme)
        {
            string shp = Profile.IconShape;
            if (string.Equals(shp, "Sharp", StringComparison.OrdinalIgnoreCase)) return 0.11;
            if (string.Equals(shp, "Soft", StringComparison.OrdinalIgnoreCase)) return 0.18;
            if (string.Equals(shp, "Squircle", StringComparison.OrdinalIgnoreCase)) return 0.26;
            if (string.Equals(shp, "Pebble", StringComparison.OrdinalIgnoreCase)) return 0.38;
            if (string.Equals(shp, "Circle", StringComparison.OrdinalIgnoreCase)) return 0.50;
            return theme.IconRadiusRatio;
        }

        private WpfColor ResolveHoverHighlightColor(ThemePalette theme, out WpfColor secCol, out bool isRainbow)
        {
            isRainbow = false;
            bool customInd = !string.IsNullOrWhiteSpace(Profile.IndicatorColor)
                          && !string.Equals(Profile.IndicatorColor, "Auto", StringComparison.OrdinalIgnoreCase);
            if (customInd)
            {
                var np = NeonPreset.Get(Profile.IndicatorColor);
                secCol = np.Secondary;
                isRainbow = np.IsRainbow;
                return np.Primary;
            }
            secCol = theme.BorderColor;
            return theme.AccentColor;
        }

        private void ApplyProfileBrushesAndDecor()
        {
            Profile.EnsureValidAuraColors();
            Profile.EnsureValidIconRimColors();
            _cachedTheme = ThemePalette.Get(Profile.Theme);
            _cachedAuraPreset = AuraModePreset.Get(Profile.ReactiveMode);
            _cachedRimPreset = IconRimPreset.Get(Profile.IconRimMode);
            _cachedEffectKey = ResolveActiveEffect(_cachedTheme);

            _cachedAuraPaletteCount = Math.Min(7, Profile.AuraColors.Count);
            for (int c = 0; c < _cachedAuraPaletteCount; c++)
            {
                _cachedAuraPalette[c] = NeonPreset.Get(Profile.AuraColors[c]).Primary;
            }

            if (IsConicIconRimActive())
            {
                string normRim = IconRimPreset.Get(Profile.IconRimMode).DrawKey;
                int rimCnt = Math.Min(7, Profile.IconRimColors.Count);
                var rimCols = new WpfColor[rimCnt];
                for (int rc = 0; rc < rimCnt; rc++)
                    rimCols[rc] = NeonPreset.Get(Profile.IconRimColors[rc]).Primary;

                _conicDominantGlowColor = string.Equals(normRim, "RainbowSpin", StringComparison.OrdinalIgnoreCase)
                    ? WpfColor.FromRgb(0, 230, 255)
                    : rimCols[rimCnt - 1];
                _rimTwinkleCount = rimCnt;
                for (int rc = 0; rc < rimCnt; rc++) _rimTwinkleColors[rc] = rimCols[rc];
                _sharedConicRimBmp = string.Equals(normRim, "LiquidNeonFill", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : ConicRimRenderer.CreateConicTexture(normRim, rimCols, rimCnt);
            }
            else
            {
                _sharedConicRimBmp = null;
            }

            var theme = ThemePalette.Get(Profile.Theme);
            bool islands = string.Equals(Profile.FrameStyle, "FloatingIslands", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(Profile.FrameStyle, "CornerBrackets", StringComparison.OrdinalIgnoreCase);

            bool allowThemeTintOnIcons = string.Equals(Profile.CardBackdropMode, "TintedGlass", StringComparison.OrdinalIgnoreCase);
            string bdMode = string.IsNullOrWhiteSpace(Profile.CardBackdropMode) ? "Auto" : Profile.CardBackdropMode;

            if (string.Equals(bdMode, "Transparent", StringComparison.OrdinalIgnoreCase) ||
                (string.Equals(bdMode, "Auto", StringComparison.OrdinalIgnoreCase) && theme.Kind == ThemeVisualKind.GhostFloat))
            {
                _cardIdleBgBrush = WpfBrushes.Transparent;
                _cardIdleBorderBrush = WpfBrushes.Transparent;
                _cardIdleEffect = null;
            }
            else if (bdMode == "Frosted")
            {
                _cardIdleBgBrush = FrostedSurface;
                _cardIdleBorderBrush = new SolidColorBrush(WpfColor.FromArgb(142, 239, 247, 255));
                _cardIdleEffect = null;
            }
            else if (bdMode == "AccentFill")
            {
                // A tile in the theme's accent color, dark enough that white glyphs stay readable.
                var a = theme.AccentColor;
                var accentGrad = new LinearGradientBrush(
                    WpfColor.FromArgb(235, (byte)(a.R * 0.62), (byte)(a.G * 0.62), (byte)(a.B * 0.62)),
                    WpfColor.FromArgb(242, (byte)(a.R * 0.34), (byte)(a.G * 0.34), (byte)(a.B * 0.34)), 115);
                accentGrad.Freeze();
                var accentRim = new SolidColorBrush(WpfColor.FromArgb(120, a.R, a.G, a.B));
                accentRim.Freeze();
                _cardIdleBgBrush = accentGrad;
                _cardIdleBorderBrush = accentRim;
                _cardIdleEffect = null;
            }
            else if (bdMode == "Outline")
            {
                var a = theme.AccentColor;
                var line = new SolidColorBrush(WpfColor.FromArgb(150, a.R, a.G, a.B));
                line.Freeze();
                _cardIdleBgBrush = WpfBrushes.Transparent;
                _cardIdleBorderBrush = line;
                _cardIdleEffect = null;
            }
            else if (bdMode == "Pearl")
            {
                var pearl = new LinearGradientBrush(WpfColor.FromArgb(240, 252, 252, 255), WpfColor.FromArgb(236, 226, 230, 240), 115);
                pearl.Freeze();
                var pearlRim = new SolidColorBrush(WpfColor.FromArgb(90, 255, 255, 255));
                pearlRim.Freeze();
                _cardIdleBgBrush = pearl;
                _cardIdleBorderBrush = pearlRim;
                _cardIdleEffect = null;
            }
            else if (!allowThemeTintOnIcons || string.Equals(bdMode, "DarkSolid", StringComparison.OrdinalIgnoreCase))
            {
                // Pure neutral deep obsidian glass (ZERO theme red bleed, ZERO per-icon blur shader lag!)
                var darkGrad = new LinearGradientBrush(WpfColor.FromArgb(230, 17, 20, 28), WpfColor.FromArgb(242, 10, 12, 18), 115);
                darkGrad.Freeze();
                var neutralRim = new SolidColorBrush(WpfColor.FromArgb(28, 255, 255, 255));
                neutralRim.Freeze();
                _cardIdleBgBrush = darkGrad;
                _cardIdleBorderBrush = neutralRim;
                _cardIdleEffect = null;
            }
            else
            {
                bool isLight = (theme.BgTop.R + theme.BgTop.G + theme.BgTop.B) > 540;
                WpfColor tintTop = isLight
                    ? WpfColor.FromArgb(220, 250, 252, 255)
                    : AuraColorMath.MixVibrant(WpfColor.FromRgb(theme.BgTop.R, theme.BgTop.G, theme.BgTop.B), theme.AccentColor, 0.24);
                WpfColor tintBot = isLight
                    ? WpfColor.FromArgb(205, 224, 234, 248)
                    : AuraColorMath.MixVibrant(WpfColor.FromRgb(theme.BgBottom.R, theme.BgBottom.G, theme.BgBottom.B), theme.BorderColor, 0.14);
                var idleGrad = new LinearGradientBrush(
                    WpfColor.FromArgb(228, tintTop.R, tintTop.G, tintTop.B),
                    WpfColor.FromArgb(240, tintBot.R, tintBot.G, tintBot.B), 115);
                idleGrad.Freeze();
                var idleRim = new SolidColorBrush(WpfColor.FromArgb(52, theme.BorderColor.R, theme.BorderColor.G, theme.BorderColor.B));
                idleRim.Freeze();
                _cardIdleBgBrush = idleGrad;
                _cardIdleBorderBrush = idleRim;
                _cardIdleEffect = null;
            }

            WpfColor hovSec;
            bool hovRainbow;
            WpfColor hovPri = ResolveHoverHighlightColor(theme, out hovSec, out hovRainbow);
            bool isTransparentCards = string.Equals(bdMode, "Transparent", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(bdMode, "Outline", StringComparison.OrdinalIgnoreCase);

            if (hovRainbow)
            {
                var rBg = isTransparentCards
                    ? new LinearGradientBrush(WpfColor.FromArgb(42, 0, 240, 255), WpfColor.FromArgb(36, 255, 0, 128), 45)
                    : new LinearGradientBrush(WpfColor.FromArgb(238, 18, 28, 42), WpfColor.FromArgb(244, 28, 16, 36), 115);
                rBg.Freeze();
                var rBd = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
                rBd.GradientStops.Add(new GradientStop(WpfColor.FromRgb(0, 240, 255), 0.0));
                rBd.GradientStops.Add(new GradientStop(WpfColor.FromRgb(168, 85, 247), 0.5));
                rBd.GradientStops.Add(new GradientStop(WpfColor.FromRgb(255, 0, 128), 1.0));
                rBd.Freeze();
                _cardHoverBgBrush = rBg;
                _cardHoverBorderBrush = rBd;
            }
            else
            {
                // Keep hover card OPAQUE dark obsidian (alpha 236..244) so desktop icons NEVER bleed through or wash out the icon!
                WpfColor hTop = isTransparentCards
                    ? WpfColor.FromArgb(44, hovPri.R, hovPri.G, hovPri.B)
                    : WpfColor.FromArgb(238,
                        (byte)Math.Min(255, 22 + hovPri.R / 8),
                        (byte)Math.Min(255, 25 + hovPri.G / 8),
                        (byte)Math.Min(255, 34 + hovPri.B / 8));
                WpfColor hBot = isTransparentCards
                    ? WpfColor.FromArgb(22, hovSec.R, hovSec.G, hovSec.B)
                    : WpfColor.FromArgb(245,
                        (byte)Math.Min(255, 13 + hovSec.R / 11),
                        (byte)Math.Min(255, 16 + hovSec.G / 11),
                        (byte)Math.Min(255, 22 + hovSec.B / 11));
                var hBg = new LinearGradientBrush(hTop, hBot, 115);
                hBg.Freeze();
                var hBd = new LinearGradientBrush(hovPri, AuraColorMath.MixVibrant(hovPri, Colors.White, 0.34), 45);
                hBd.Freeze();
                _cardHoverBgBrush = hBg;
                _cardHoverBorderBrush = hBd;
            }
            _cardHoverEffect = null;
            if (IsShelfBackdrop)
            {
                // Shelf look: icons stand free, so neither idle nor hover draws a tile.
                _cardIdleBgBrush = WpfBrushes.Transparent;
                _cardIdleBorderBrush = WpfBrushes.Transparent;
                _cardHoverBgBrush = WpfBrushes.Transparent;
                _cardHoverBorderBrush = WpfBrushes.Transparent;
            }

            _startResizePill.Background = new SolidColorBrush(theme.GripColor);
            _endResizePill.Background = new SolidColorBrush(theme.GripColor);
            _floatingTitleText.Foreground = new SolidColorBrush(theme.TextColor);

            _tooltipBorder.Background = new SolidColorBrush(theme.Kind == ThemeVisualKind.GhostFloat ? WpfColor.FromArgb(235, 22, 25, 34) : theme.BgTop);
            _tooltipBorder.BorderBrush = new SolidColorBrush(theme.Kind == ThemeVisualKind.GhostFloat ? WpfColor.FromArgb(90, 255, 255, 255) : theme.BorderColor);
            _tooltipText.Foreground = new SolidColorBrush(theme.TextColor);

            UpdateDimensionsAndDecorOnly();
        }

        public void ApplyProfileAndRebuild(bool snapAfter)
        {
            Title = AppIdentity.Name + " - " + Profile.Title;
            Topmost = Profile.AlwaysOnTop;
            if (!CursorSleepEnabled) _shellContainer.Opacity = 1;
            else if (!_wasCursorSleepEnabled || _manager.PauseRendering) _shellContainer.Opacity = 0;
            _wasCursorSleepEnabled = CursorSleepEnabled;
            ApplyWindowOpacity(false);
            if (_autoHidden) SetAutoHidden(false, false); // Size may change; the timer hides it again with fresh offsets.
            UpdateAutoHideTimer();

            if (Profile.TrackLengthPx < SlotStep * 1.8)
                Profile.TrackLengthPx = Math.Max(2, Profile.VisibleSlots) * SlotStep;

            ApplyProfileBrushesAndDecor();
            RebuildVisuals();

            if (snapAfter)
            {
                if (Profile.SnapToEdges)
                    SnapToNearestEdge();
                else
                    EnsureMinimumOnScreenVisibility();
                UpdateDimensionsAndDecorOnly();
                UpdateIndicatorSides();
                _manager.SaveAll();
            }
            WakeRenderLoop();
        }

        private void OnShellMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_resizing) return;
            WakeRenderLoop();
            _pointerDown = true;
            _draggingWindow = false;
            _reorderingIcon = false;
            _reorderingIndex = -1;
            GetCursorPos(out _dragStartCursor);
            _dragStartWinLeft = Left;
            _dragStartWinTop = Top;

            UpdateCanvasHoverFromEvent(e);
            _pressedItemIndex = _hasCanvasMouse ? SlotIndexAt(_canvasMousePos) : -1;

            _shellContainer.CaptureMouse();
            e.Handled = true;
        }

        private void OnShellMouseMove(object sender, MouseEventArgs e)
        {
            if (_resizing) return;
            WakeRenderLoop();

            if (_pointerDown)
            {
                POINT cur;
                if (GetCursorPos(out cur))
                {
                    double dpiX, dpiY;
                    GetDpiScale(out dpiX, out dpiY);
                    double dx = (cur.X - _dragStartCursor.X) / dpiX;
                    double dy = (cur.Y - _dragStartCursor.Y) / dpiY;

                    if (!_draggingWindow && !_reorderingIcon && Math.Sqrt(dx * dx + dy * dy) >= 7.0)
                    {
                        bool shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
                        // Reordering works on a locked dock too; only moving the dock and dragging an icon out to remove it need it unlocked.
                        if (!shiftHeld && _pressedItemIndex >= 0 && _pressedItemIndex < Profile.Items.Count)
                        {
                            // Start live drag-to-reorder on the pressed shortcut!
                            _reorderingIcon = true;
                            _reorderingIndex = _pressedItemIndex;
                            _pressedItemIndex = -1;
                            HideTooltip();
                        }
                        else if (!Profile.Locked)
                        {
                            _draggingWindow = true;
                            _pressedItemIndex = -1;
                            HideTooltip();
                        }
                    }

                    if (_draggingWindow && !Profile.Locked)
                    {
                        Left = _dragStartWinLeft + dx;
                        Top = _dragStartWinTop + dy;
                        return;
                    }

                    if (_reorderingIcon && _reorderingIndex >= 0 && _reorderingIndex < _slotVisuals.Count)
                    {
                        UpdateCanvasHoverFromEvent(e);
                        SetRemoveArmed(!Profile.Locked && DistanceOutsideDock(cur.X / dpiX, cur.Y / dpiY) > RemoveDragDistance, cur.X / dpiX, cur.Y / dpiY);
                        if (_removeArmed) return;
                        double mouseAxis = Profile.IsVertical ? _canvasMousePos.Y : _canvasMousePos.X;
                        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) TrySwapReorderedIcon(mouseAxis);
                        return;
                    }
                }
            }

            UpdateCanvasHoverFromEvent(e);
        }

        /// <summary>How far (in DIPs) an icon must be dragged off the dock before letting go removes it.</summary>
        internal const double RemoveDragDistance = 48.0;
        private bool _removeArmed;

        /// <summary>Distance of a screen point (DIPs) outside the dock window; 0 when inside it.</summary>
        internal double DistanceOutsideDock(double x, double y)
        {
            double dx = Math.Max(0.0, Math.Max(Left - x, x - (Left + ActualWidth)));
            double dy = Math.Max(0.0, Math.Max(Top - y, y - (Top + ActualHeight)));
            return Math.Max(dx, dy);
        }

        /// <summary>While an icon is held off the dock it fades and a hint says letting go removes it.</summary>
        private void SetRemoveArmed(bool armed, double x, double y)
        {
            if (_reorderingIndex >= 0 && _reorderingIndex < _slotVisuals.Count)
                _slotVisuals[_reorderingIndex].SlotHost.Opacity = armed ? 0.35 : 1.0;
            if (armed && _tooltipWindow != null)
            {
                string hint = "✕  " + Localization.Text("Bırak: Dock'tan kaldır");
                if (_tooltipText.Text != hint) _tooltipText.Text = hint;
                if (!_tooltipWindow.IsVisible) _tooltipWindow.Show();
                _tooltipWindow.UpdateLayout();
                _tooltipWindow.Left = x + 14;
                _tooltipWindow.Top = y + 14;
                _lastTipItemIndex = -1;
            }
            else if (_removeArmed && !armed) HideTooltip();
            _removeArmed = armed;
        }

        /// <summary>Drags the icon at <paramref name="index"/> off the dock by <paramref name="distance"/> DIPs and lets go, for the self-test.</summary>
        internal void DragIconOffForTest(int index, double distance)
        {
            _pointerDown = true;
            _pressedItemIndex = -1;
            _reorderingIcon = true;
            _reorderingIndex = index;
            double x = Left + ActualWidth + distance, y = Top + ActualHeight / 2.0;
            SetRemoveArmed(!Profile.Locked && DistanceOutsideDock(x, y) > RemoveDragDistance, x, y);
            OnShellMouseLeftButtonUp(this, null);
        }

        private void TrySwapReorderedIcon(double mouseAxis)
        {
            int n = Profile.Items.Count;
            if (_reorderingIndex < 0 || _reorderingIndex >= n || n != _slotVisuals.Count) return;

            // Find the non-dragged slot whose anchor center we crossed
            int bestTarget = _reorderingIndex;
            double bestDist = Math.Abs(_slotVisuals[_reorderingIndex].LastCenterAxis - mouseAxis);

            for (int i = 0; i < n; i++)
            {
                if (i == _reorderingIndex) continue;
                double d = Math.Abs(_slotVisuals[i].LastCenterAxis - mouseAxis);
                if (d < bestDist && d < SlotStep * 0.62)
                {
                    bestDist = d;
                    bestTarget = i;
                }
            }

            if (bestTarget != _reorderingIndex)
            {
                var movedItem = Profile.Items[_reorderingIndex];
                Profile.Items.RemoveAt(_reorderingIndex);
                Profile.Items.Insert(bestTarget, movedItem);

                var movedVis = _slotVisuals[_reorderingIndex];
                _slotVisuals.RemoveAt(_reorderingIndex);
                _slotVisuals.Insert(bestTarget, movedVis);

                for (int i = 0; i < _slotVisuals.Count; i++)
                    _slotVisuals[i].ItemIndex = i;

                _reorderingIndex = bestTarget;
            }
        }

        private void OnShellMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_pointerDown) return;
            bool wasDragging = _draggingWindow;
            bool wasReordering = _reorderingIcon;
            bool removeIt = _reorderingIcon && _removeArmed;
            int removeIdx = _reorderingIndex;
            int launchIdx = _pressedItemIndex;
            if (_removeArmed) SetRemoveArmed(false, 0, 0);

            _pointerDown = false;
            _draggingWindow = false;
            _reorderingIcon = false;
            _reorderingIndex = -1;
            _pressedItemIndex = -1;
            _shellContainer.ReleaseMouseCapture();

            if (removeIt && removeIdx >= 0 && removeIdx < Profile.Items.Count)
            {
                RemoveItem(removeIdx);
            }
            else if (wasReordering)
            {
                bool grouped = e != null && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)
                    && GroupItems(removeIdx, SlotIndexAt(e.GetPosition(_wheelCanvas)));
                if (!grouped)
                {
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            }
            else if (wasDragging)
            {
                if (Profile.SnapToEdges)
                    SnapToNearestEdge();
                else
                    EnsureMinimumOnScreenVisibility();
                Profile.Left = Left;
                Profile.Top = Top;
                UpdateDimensionsAndDecorOnly();
                UpdateIndicatorSides();
                _manager.SaveAll();
            }
            else if (launchIdx >= 0 && launchIdx < Profile.Items.Count)
            {
                LaunchItem(launchIdx);
            }
            if (e != null) e.Handled = true;
        }

        private void OnShellMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            UpdateCanvasHoverFromEvent(e);
            HideTooltip();
            if (_activeContextMenu != null) _activeContextMenu.CloseAll();
            _activeContextMenu = new StudioContextMenu();
            int itemIndex = _hasCanvasMouse ? SlotIndexAt(_canvasMousePos) : -1;
            _activeContextMenu.ShowAtCursor(this, BuildStudioMenuEntries(itemIndex));
            e.Handled = true;
        }

        public void SmokeTestContextMenu()
        {
            var entries = BuildStudioMenuEntries(-1);
            var menu = new StudioContextMenu();
            menu.ShowAtCursor(this, entries);
            menu.SmokeTestAllSubmenus(entries);
        }

        private void UpdateCanvasHoverFromEvent(MouseEventArgs e)
        {
            WpfPoint p = e.GetPosition(_wheelCanvas);
            if (p.X >= -22 && p.X <= _wheelCanvas.Width + 22 && p.Y >= -22 && p.Y <= _wheelCanvas.Height + 22)
            {
                _hasCanvasMouse = true;
                _canvasMousePos = p;
            }
            else
            {
                _hasCanvasMouse = false;
                _hoveredIndex = -1;
                HideTooltip();
            }
        }

        private void BuildTooltipWindow()
        {
            _tooltipWindow = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = WpfBrushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                SizeToContent = SizeToContent.WidthAndHeight,
                IsHitTestVisible = false,
                Focusable = false,
                ShowActivated = false
            };
            _tooltipText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(12, 5, 12, 5)
            };
            _tooltipBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Child = _tooltipText
            };
            // A layered window is drawn in software, where a blur effect is slow on every redraw. Two soft
            // rounded layers under the bubble give a similar shadow at almost no cost.
            var tipRoot = new Grid { Margin = new Thickness(6, 4, 6, 8) };
            tipRoot.Children.Add(new Border { CornerRadius = new CornerRadius(13), Margin = new Thickness(-4, -2, -4, -6), Background = new SolidColorBrush(WpfColor.FromArgb(28, 0, 0, 0)) });
            tipRoot.Children.Add(new Border { CornerRadius = new CornerRadius(11), Margin = new Thickness(-1.5, 0, -1.5, -3), Background = new SolidColorBrush(WpfColor.FromArgb(70, 0, 0, 0)) });
            tipRoot.Children.Add(_tooltipBorder);
            _tooltipWindow.Content = tipRoot;
        }

        private void ShowTooltipFor(int itemIndex, double axisCenterOnCanvas, double liftPx)
        {
            if (_draggingWindow || _resizing || _tooltipWindow == null || itemIndex < 0 || itemIndex >= Profile.Items.Count)
            {
                HideTooltip();
                return;
            }
            // While the window preview is open it replaces the tooltip.
            if (_windowPreview.IsOpen && UpdateWindowPreview(itemIndex, _lastTipAnchor)) return;

            // ZERO per-frame layout thrashing & ZERO per-frame Screen.FromPoint P/Invokes!
            // While the pointer sweeps across the dock, the bubble waits until it rests on one icon for a moment
            // before it switches name; redrawing the bubble window on every icon passed cost a frame each time.
            if (_tooltipWindow.IsVisible && _lastTipItemIndex >= 0 && itemIndex != _lastTipItemIndex)
            {
                if (_tipCandidate != itemIndex) { _tipCandidate = itemIndex; _tipCandidateSince = _motionClock; }
                if (_motionClock - _tipCandidateSince < TipSwitchDelay) { _tipPending = true; return; }
            }
            _tipPending = false;
            _tipCandidate = -1;
            if (NamesOff) { HideTooltip(); return; }
            string targetName = Profile.Items[itemIndex].Name;
            bool needMeasure = (_lastTipItemIndex != itemIndex) || (_tooltipText.Text != targetName) || !_tooltipWindow.IsVisible;
            bool justShown = false;
            if (needMeasure)
            {
                long tu = Stopwatch.GetTimestamp();
                _lastTipItemIndex = itemIndex;
                if (_tooltipText.Text != targetName) _tooltipText.Text = targetName;
                if (!_tooltipWindow.IsVisible) { _tooltipWindow.Show(); justShown = true; _tooltipWindow.UpdateLayout(); }
                else
                {
                    // Only measure the bubble's content: a full window layout here resized the layered window
                    // synchronously and stalled the frame for ~20 ms each time the pointer moved to another icon.
                    var content = (FrameworkElement)_tooltipWindow.Content;
                    content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                }
                BenchMeasureMs += (Stopwatch.GetTimestamp() - tu) * 1000.0 / Stopwatch.Frequency;
            }

            var tipContent = (FrameworkElement)_tooltipWindow.Content;
            double tipW = tipContent.DesiredSize.Width > 0 ? tipContent.DesiredSize.Width : _tooltipWindow.ActualWidth;
            double tipH = tipContent.DesiredSize.Height > 0 ? tipContent.DesiredSize.Height : _tooltipWindow.ActualHeight;
            double shellLeft = Left + OuterMargin;
            double shellTop = Top + OuterMargin;
            double shellRight = shellLeft + _shellContainer.Width;
            double shellBottom = shellTop + _shellContainer.Height;
            double extraClearance = Math.Abs(liftPx);

            double newLeft, newTop;
            if (Profile.IsVertical)
            {
                newLeft = _cachedRightOrBottom ? (shellLeft - tipW - 4 - extraClearance) : (shellRight + 4 + extraClearance);
                newTop = shellTop + _wheelCanvas.Margin.Top + axisCenterOnCanvas - tipH / 2.0;
            }
            else
            {
                newLeft = shellLeft + _wheelCanvas.Margin.Left + axisCenterOnCanvas - tipW / 2.0;
                newTop = _cachedRightOrBottom ? (shellTop - tipH - 2 - extraClearance) : (shellBottom + 2 + extraClearance);
            }

            long tm = Stopwatch.GetTimestamp();
            MoveTooltip(newLeft, newTop, needMeasure, justShown);
            BenchMoveMs += (Stopwatch.GetTimestamp() - tm) * 1000.0 / Stopwatch.Frequency;
            _lastTipAnchor = new Rect(newLeft, newTop, tipW, tipH);
            if (UpdateWindowPreview(itemIndex, _lastTipAnchor) && _tooltipWindow.IsVisible)
            {
                _tooltipWindow.Hide();
                _lastTipItemIndex = -1;
            }
        }

        private Rect _lastTipAnchor;
        private int _tipCandidate = -1;
        private double _tipCandidateSince;
        private bool _tipPending;
        private const double TipSwitchDelay = 0.09;
        // Largest lift seen while this icon is hovered: the bubble only ever steps outward, never chases the bounce.
        private int _tipLiftIndex = -1;
        private double _tipMaxLift;
        internal static double BenchMoveMs, BenchMeasureMs;
        internal static bool BenchNoTip;
        internal static int BenchForceMoves, BenchAsyncMoves;

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_ASYNCWINDOWPOS = 0x4000;
        private IntPtr _tipHwnd;

        /// <summary>
        /// Moves the name bubble with one asynchronous SetWindowPos. Setting WPF's Left and Top moved the window
        /// twice and waited for each move, which cost 8–10 ms on every frame the hovered icon moved.
        /// Moves under one device pixel are skipped.
        /// </summary>
        private void MoveTooltip(double left, double top, bool force, bool justShown)
        {
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            int px = (int)Math.Round(left * dpiX), py = (int)Math.Round(top * dpiY);
            if (!force && Math.Abs(left - _lastTipLeft) < 2.5 && Math.Abs(top - _lastTipTop) < 2.5) return;
            _lastTipLeft = left;
            _lastTipTop = top;
            if (_tipHwnd == IntPtr.Zero) _tipHwnd = new WindowInteropHelper(_tooltipWindow).Handle;
            if (_tipHwnd == IntPtr.Zero || justShown)
            {
                BenchForceMoves++;
                // First placement (or a fresh window): let WPF know the position too.
                _tooltipWindow.Left = left;
                _tooltipWindow.Top = top;
                return;
            }
            BenchAsyncMoves++;
            SetWindowPos(_tipHwnd, IntPtr.Zero, px, py, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
        }

        private void HideTooltip()
        {
            if (_tooltipWindow != null && _tooltipWindow.IsVisible)
            {
                _tooltipWindow.Hide();
                _lastTipItemIndex = -1;
            }
            _tipCandidate = -1;
            _tipPending = false;
            _tipLiftIndex = -1;
            _windowPreview.Leave();
        }

        private readonly WindowPreview _windowPreview = new WindowPreview();

        /// <summary>Starts or keeps the live window preview for a hovered running program. Returns true while it is open.</summary>
        private bool UpdateWindowPreview(int itemIndex, Rect anchor)
        {
            if (!Profile.ShowWindowPreview || _studioPointer || _reorderingIcon || itemIndex < 0 || itemIndex >= Profile.Items.Count)
            {
                _windowPreview.Leave();
                return false;
            }
            string name = RunningApps.ProcessNameFor(Profile.Items[itemIndex]);
            if (name == null || (_runningNames != null && !_runningNames.Contains(name)))
            {
                _windowPreview.Leave();
                return false;
            }
            _windowPreview.Hover(name, anchor, Profile.IsVertical, _cachedRightOrBottom);
            return _windowPreview.IsOpen;
        }

        private static readonly string[] AdminRunnable = { ".exe", ".lnk", ".bat", ".cmd", ".msc", ".ps1" };

        /// <summary>Programs and shortcuts to them can be started as administrator; folders, web links and Windows places cannot.</summary>
        internal static bool CanRunAsAdmin(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || SystemItems.IsShellPlace(path) || path.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase)) return false;
            if (!File.Exists(path)) return false;
            string ext = IOPath.GetExtension(path).ToLowerInvariant();
            if (!AdminRunnable.Contains(ext)) return false;
            if (ext != ".lnk") return true;
            // A shortcut to a folder or a web page has nothing to elevate.
            string target = RunningApps.ResolveLink(path);
            return string.IsNullOrEmpty(target) || (!Directory.Exists(target) && AdminRunnable.Contains(IOPath.GetExtension(target).ToLowerInvariant()));
        }

        /// <summary>Starts the item with Windows' administrator prompt. Saying no to the prompt is not an error.</summary>
        private void LaunchItemAsAdmin(int index)
        {
            if (index < 0 || index >= Profile.Items.Count) return;
            var item = Profile.Items[index];
            try
            {
                string file = item.Path, args = "";
                if (IOPath.GetExtension(file).Equals(".ps1", StringComparison.OrdinalIgnoreCase))
                {
                    args = "-NoProfile -ExecutionPolicy Bypass -File \"" + file + "\"";
                    file = "powershell.exe";
                }
                if (Profile.LaunchSound) DockSounds.PlayLaunch();
                Process.Start(new ProcessStartInfo { FileName = file, Arguments = args, UseShellExecute = true, Verb = "runas",
                    WorkingDirectory = IOPath.GetDirectoryName(item.Path) ?? "" });
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) return; // The user said no to the administrator prompt.
                MessageBox.Show(Localization.Text("Başlatılamadı: ") + item.Name + "\n" + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.Text("Başlatılamadı: ") + item.Name + "\n" + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        internal static string FileLocationFor(string shortcutPath)
        {
            if (string.IsNullOrWhiteSpace(shortcutPath)) return null;
            string path = shortcutPath.Trim().Trim('"');
            if (Directory.Exists(path)) return IOPath.GetFullPath(path);
            if (!File.Exists(path)) return null;
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string target = RunningApps.ResolveLink(path);
                if (File.Exists(target) || Directory.Exists(target)) path = target;
            }
            // URL shortcuts and broken .lnk files can still be revealed as files in Explorer.
            return IOPath.GetFullPath(path);
        }

        private void OpenFileLocation(string location)
        {
            try
            {
                if (Directory.Exists(location))
                    Process.Start(new ProcessStartInfo { FileName = location, UseShellExecute = true });
                else if (File.Exists(location))
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                        Arguments = "/select,\"" + location + "\"",
                        UseShellExecute = false
                    });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, Localization.Text("Başlatılamadı: ") + location + "\n" + ex.Message,
                    AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        internal List<StudioMenuEntry> BuildStudioMenuEntries(int itemIdx)
        {
            var list = new List<StudioMenuEntry>();

            if (itemIdx >= 0 && itemIdx < Profile.Items.Count)
            {
                DockItem item = Profile.Items[itemIdx];
                list.Add(new StudioMenuEntry { Text = Localization.Text("▶ Başlat: ") + item.Name, IsBold = true, CloseOnClick = true, OnClick = () => LaunchItem(itemIdx) });
                list.Add(new StudioMenuEntry { Text = Localization.Text("Simgeyi adlandır"), CloseOnClick = true,
                    OnClick = () => RenameShortcut(item, this) });
                AddGroupMenu(list, item);
                if (item.Children == null)
                {
                    if (CanRunAsAdmin(item.Path))
                        list.Add(new StudioMenuEntry { Text = Localization.Text("Yönetici olarak çalıştır"), CloseOnClick = true, OnClick = () => LaunchItemAsAdmin(itemIdx) });
                    string location = FileLocationFor(item.Path);
                    if (location != null)
                        list.Add(new StudioMenuEntry { Text = Localization.Text("Dosya konumunu aç"), CloseOnClick = true, OnClick = () => OpenFileLocation(location) });
                    var contents = FolderContents(item.Path, 20);
                    if (contents.Count > 0)
                    {
                        var folderChildren = new List<StudioMenuEntry>();
                        foreach (string entry in contents)
                        {
                            string target = entry;
                            bool isDir = Directory.Exists(target);
                            folderChildren.Add(new StudioMenuEntry { Text = (isDir ? "📁 " : "") + IOPath.GetFileName(target), CloseOnClick = true, OnClick = () => OpenRecentFile(target) });
                        }
                        list.Add(new StudioMenuEntry { Text = Localization.Text("Klasörün içi"), Children = folderChildren });
                    }
                    var recent = RecentFiles.For(Profile.Items[itemIdx], 8);
                    if (recent.Count > 0)
                    {
                        var recentChildren = new List<StudioMenuEntry>();
                        foreach (string file in recent)
                        {
                            string target = file;
                            recentChildren.Add(new StudioMenuEntry { Text = System.IO.Path.GetFileName(target), CloseOnClick = true, OnClick = () => OpenRecentFile(target) });
                        }
                        list.Add(new StudioMenuEntry { Text = Localization.Text("Son dosyalar"), Children = recentChildren });
                    }
                }
                list.Add(new StudioMenuEntry { Text = Profile.IsVertical ? Localization.Text("↑ Yukarı Taşı") : Localization.Text("← Sola Taşı"), CloseOnClick = true, OnClick = () => MoveItem(itemIdx, -1) });
                list.Add(new StudioMenuEntry { Text = Profile.IsVertical ? Localization.Text("↓ Aşağı Taşı") : Localization.Text("→ Sağa Taşı"), CloseOnClick = true, OnClick = () => MoveItem(itemIdx, 1) });
                list.Add(new StudioMenuEntry { Text = Localization.Text("Simgeyi değiştir"), CloseOnClick = true, OnClick = () => PickCustomIcon(itemIdx, this) });
                if (!string.IsNullOrEmpty(Profile.Items[itemIdx].IconPath))
                    list.Add(new StudioMenuEntry { Text = Localization.Text("Varsayılan simgeye dön"), CloseOnClick = true, OnClick = () => SetCustomIcon(itemIdx, null) });
                if (SystemItems.IsRecycleBin(Profile.Items[itemIdx].Path))
                    list.Add(new StudioMenuEntry { Text = Localization.Text("Geri Dönüşüm Kutusunu boşalt"), CloseOnClick = true, OnClick = () => { SystemItems.EmptyRecycleBin(new System.Windows.Interop.WindowInteropHelper(this).Handle); RefreshRecycleBinIcon(true); } });
                list.Add(new StudioMenuEntry { Text = item.Children == null ? Localization.Text("✕ Bu Kısayolu Kaldır") : Localization.Text("Klasörü dağıt"), CloseOnClick = true, OnClick = () => RemoveItem(itemIdx) });
                list.Add(StudioMenuEntry.Separator());
            }

            list.Add(new StudioMenuEntry { Text = Localization.Text("Uygulama ekle"), Children = new List<StudioMenuEntry> {
                new StudioMenuEntry { Text = Localization.Text("Başlat menüsünden seç"), CloseOnClick = true, OnClick = PickAndAddStartApp },
                new StudioMenuEntry { Text = Localization.Text("Dosyadan seç"), CloseOnClick = true, OnClick = PickAndAddFile },
                new StudioMenuEntry { Text = Localization.Text("Masaüstünden aktar"), CloseOnClick = true, OnClick = ImportDesktopShortcuts }
            } });
            var placeChildren = new List<StudioMenuEntry>();
            foreach (var place in SystemItems.Catalog())
            {
                string placePath = place.Value;
                placeChildren.Add(new StudioMenuEntry { Text = place.Key, CloseOnClick = true, OnClick = () => AddSystemPlace(placePath) });
            }
            if (placeChildren.Count > 0)
                list.Add(new StudioMenuEntry { Text = Localization.Text("Windows öğesi ekle"), Children = placeChildren });
            list.Add(new StudioMenuEntry { Text = Localization.Text("Otomatik oyun modu"), IsCheckable = true, IsChecked = _manager.Config.AutoGameMode, CloseOnClick = true, OnClick = _manager.ToggleGameMode });
            list.Add(new StudioMenuEntry { Text = Localization.Text("Dock Ayarları..."), IsBold = true, CloseOnClick = true, OnClick = () => _manager.OpenSettings(Profile.Id) });
            list.Add(new StudioMenuEntry { Text = Localization.Text("+ Yeni Dock Oluştur"), CloseOnClick = true, OnClick = () => _manager.CreateNewDockPrompt() });
            list.Add(StudioMenuEntry.Separator());

            list.Add(new StudioMenuEntry
            {
                Text = Profile.IsVertical ? Localization.Text("↔ Yatay Moda Geç") : Localization.Text("↕ Dikey Moda Geç"),
                CloseOnClick = true,
                OnClick = () =>
                {
                    Profile.IsVertical = !Profile.IsVertical;
                    ApplyProfileAndRebuild(true);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            });

            // 1. Frame Shapes Submenu (9 shapes)
            var frameChildren = new List<StudioMenuEntry>();
            foreach (var fs in FrameStylePreset.All)
            {
                string fk = fs.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = fs.Title,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.FrameStyle ?? "ThemeDefault", fk, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        Profile.FrameStyle = fk;
                        foreach (var o in frameChildren) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                frameChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Kasa ve Çerçeve Şekli (9)"), Children = frameChildren });

            // 2. Themes Submenu (16 themes)
            var themeChildren = new List<StudioMenuEntry>();
            foreach (var t in ThemePalette.All)
            {
                string tk = t.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = t.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.Theme, tk, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        var tpSel = ThemePalette.Get(tk);
                        tpSel.ApplySignatureHarmony(Profile);
                        foreach (var o in themeChildren) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                themeChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Tema ve Renk Stili (16)"), Children = themeChildren });

            // 3. Wheel / Effect Mode Submenu (8 modes)
            var effChildren = new List<StudioMenuEntry>();
            foreach (var ef in EffectPreset.All)
            {
                string ek = ef.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = ef.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.EffectMode ?? "Hybrid3DWave", ek, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        Profile.EffectMode = ek;
                        foreach (var o in effChildren) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                effChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Çark ve Simge Büyüme (8)"), Children = effChildren });

            // 4. True Conic Icon Perimeter RGB & Comet-Tail Submenu (9 modes + 1-7 color stops!)
            var neonChildren = new List<StudioMenuEntry>();

            var activeRimPreset = IconRimPreset.Get(Profile.IconRimMode);
            if (activeRimPreset.UsesCustomColors)
            {
                Profile.EnsureValidIconRimColors();
                var rimColMenu = new List<StudioMenuEntry>();
                if (Profile.IconRimColors.Count < 7)
                {
                    rimColMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("+ Kuyruğa Yeni Renk Ekle (") + Profile.IconRimColors.Count + "/7)",
                        IsBold = true,
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            if (Profile.IconRimColors.Count < 7)
                            {
                                Profile.IconRimColors.Add(Profile.SuggestNextIconRimColor());
                                Profile.EnsureValidIconRimColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                if (Profile.IconRimColors.Count > 1)
                {
                    rimColMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("− Son Rengi Çıkar (") + Profile.IconRimColors.Count + "/7)",
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            if (Profile.IconRimColors.Count > 1)
                            {
                                Profile.IconRimColors.RemoveAt(Profile.IconRimColors.Count - 1);
                                Profile.EnsureValidIconRimColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                rimColMenu.Add(StudioMenuEntry.Separator());
                for (int ri = 0; ri < Profile.IconRimColors.Count; ri++)
                {
                    int capRi = ri;
                    var curNp = NeonPreset.Get(Profile.IconRimColors[capRi]);
                    rimColMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("🎨 Renk ") + (capRi + 1) + ": " + curNp.DisplayName + Localization.Text(" (16.7M RGB Seç...)"),
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            string hex = RgbPickerDialog.PickColor(null, Localization.Text("Simge Kuyruk / Kenar Rengi ") + (capRi + 1), curNp.Primary);
                            if (!string.IsNullOrEmpty(hex) && capRi < Profile.IconRimColors.Count)
                            {
                                Profile.IconRimColors[capRi] = hex;
                                Profile.EnsureValidIconRimColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                neonChildren.Add(new StudioMenuEntry
                {
                    Text = Localization.Text("🎨 Kuyruk / Simge Renkleri (") + Profile.IconRimColors.Count + Localization.Text("/7 Renk)"),
                    IsBold = true,
                    Children = rimColMenu
                });
            }
            neonChildren.Add(StudioMenuEntry.Separator());

            var rimModeEntries = new List<StudioMenuEntry>();
            foreach (var irp in IconRimPreset.All)
            {
                string irk = irp.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = irp.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.IconRimMode ?? "None", irk, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        Profile.IconRimMode = irk;
                        Profile.NeonEnabled = !string.Equals(irk, "None", StringComparison.OrdinalIgnoreCase)
                                           && !string.Equals(irk, "ThemeStatic", StringComparison.OrdinalIgnoreCase);
                        if (string.Equals(irk, "AuraSync", StringComparison.OrdinalIgnoreCase))
                        {
                            Profile.AuraAffectIcons = true;
                            if (string.Equals(Profile.ReactiveMode, "Off", StringComparison.OrdinalIgnoreCase))
                                Profile.ReactiveMode = "SpectrumWave";
                        }
                        foreach (var o in rimModeEntries) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                rimModeEntries.Add(ent);
                neonChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Simge Kenar Işıkları (11 Mod)"), Children = neonChildren });

            // 5. Edge Indicator Color Submenu (Auto + 16.7M RGB + 37 colors)
            var indChildren = new List<StudioMenuEntry>();
            StudioMenuEntry indToggle = null;
            indToggle = new StudioMenuEntry
            {
                Text = Localization.Text("Vurgu Çizgisi Açık"),
                IsCheckable = true,
                IsChecked = Profile.ShowIndicator,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.ShowIndicator = !Profile.ShowIndicator;
                    indToggle.IsChecked = Profile.ShowIndicator;
                    if (Profile.ShowIndicator) TriggerIndicatorPreview();
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            indChildren.Add(indToggle);
            indChildren.Add(new StudioMenuEntry
            {
                Text = Localization.Text("🎨 Özel RGB Seç (16.7M)..."),
                IsBold = true,
                CloseOnClick = true,
                OnClick = () =>
                {
                    var cur = NeonPreset.Get(Profile.IndicatorColor == "Auto" ? "Cyan" : Profile.IndicatorColor).Primary;
                    string hex = RgbPickerDialog.PickColor(null, Localization.Text("Kenar Vurgu Çizgisi Özel Rengi"), cur);
                    if (!string.IsNullOrEmpty(hex))
                    {
                        Profile.ShowIndicator = true;
                        Profile.IndicatorColor = hex;
                        ApplyProfileAndRebuild(false);
                        TriggerIndicatorPreview();
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                }
            });
            indChildren.Add(StudioMenuEntry.Separator());
            var indColorEntries = new List<StudioMenuEntry>();
            StudioMenuEntry autoInd = null;
            autoInd = new StudioMenuEntry
            {
                Text = Localization.Text("Temaya Göre Otomatik"),
                IsCheckable = true,
                IsChecked = string.IsNullOrWhiteSpace(Profile.IndicatorColor) || string.Equals(Profile.IndicatorColor, "Auto", StringComparison.OrdinalIgnoreCase),
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.ShowIndicator = true;
                    indToggle.IsChecked = true;
                    Profile.IndicatorColor = "Auto";
                    foreach (var o in indColorEntries) o.IsChecked = ReferenceEquals(o, autoInd);
                    ApplyProfileAndRebuild(false);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            indColorEntries.Add(autoInd);
            indChildren.Add(autoInd);
            foreach (var n in NeonPreset.All)
            {
                string nk = n.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = n.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.IndicatorColor, nk, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        Profile.ShowIndicator = true;
                        indToggle.IsChecked = true;
                        Profile.IndicatorColor = nk;
                        foreach (var o in indColorEntries) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        TriggerIndicatorPreview();
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                indColorEntries.Add(ent);
                indChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Kenar Vurgu Çizgisi Rengi"), Children = indChildren });

            // 6. Addressable Aura RGB Lighting Submenu (14 modes + zone toggles + dynamic 2-7 color stop editor!)
            var reactChildren = new List<StudioMenuEntry>();
            StudioMenuEntry zFrame = null;
            zFrame = new StudioMenuEntry
            {
                Text = Localization.Text("Kasa Çerçevesinde Akıt"),
                IsCheckable = true,
                IsChecked = Profile.AuraAffectFrame,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.AuraAffectFrame = !Profile.AuraAffectFrame;
                    zFrame.IsChecked = Profile.AuraAffectFrame;
                    ApplyProfileAndRebuild(false);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            StudioMenuEntry zIcons = null;
            zIcons = new StudioMenuEntry
            {
                Text = Localization.Text("Kasa Işığını Simgelere de Yansıt"),
                IsCheckable = true,
                IsChecked = Profile.AuraAffectIcons,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.AuraAffectIcons = !Profile.AuraAffectIcons;
                    if (Profile.AuraAffectIcons)
                        Profile.IconRimMode = "AuraSync";
                    else if (string.Equals(Profile.IconRimMode, "AuraSync", StringComparison.OrdinalIgnoreCase))
                        Profile.IconRimMode = "CometTail";
                    zIcons.IsChecked = Profile.AuraAffectIcons;
                    ApplyProfileAndRebuild(false);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            reactChildren.Add(zFrame);
            reactChildren.Add(zIcons);

            // Context-aware: ONLY show custom color stops submenu when the active mode actually uses custom colors!
            var activeModeMeta = AuraModePreset.Get(Profile.ReactiveMode);
            if (activeModeMeta.UsesCustomColors)
            {
                Profile.EnsureValidAuraColors();
                var stopMenu = new List<StudioMenuEntry>();
                if (!activeModeMeta.IsSingleColor && Profile.AuraColors.Count < 7)
                {
                    stopMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("+ Yeni Renk Durağı Ekle (") + Profile.AuraColors.Count + "/7)",
                        IsBold = true,
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            if (!activeModeMeta.IsSingleColor && Profile.AuraColors.Count < 7)
                            {
                                Profile.AuraColors.Add(Profile.SuggestNextAuraColor());
                                Profile.EnsureValidAuraColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                if (!activeModeMeta.IsSingleColor && Profile.AuraColors.Count > Profile.MinAuraColors)
                {
                    stopMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("− Son Renk Durağını Çıkar (") + Profile.AuraColors.Count + "/7)",
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            if (!activeModeMeta.IsSingleColor && Profile.AuraColors.Count > Profile.MinAuraColors)
                            {
                                Profile.AuraColors.RemoveAt(Profile.AuraColors.Count - 1);
                                Profile.EnsureValidAuraColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                stopMenu.Add(StudioMenuEntry.Separator());
                for (int si = 0; si < (activeModeMeta.IsSingleColor ? 1 : Profile.AuraColors.Count); si++)
                {
                    int capIdx = si;
                    var npCur = NeonPreset.Get(Profile.AuraColors[capIdx]);
                    stopMenu.Add(new StudioMenuEntry
                    {
                        Text = Localization.Text("🎨 Renk ") + (capIdx + 1) + ": " + npCur.DisplayName + Localization.Text(" (Özel RGB Seç...)"),
                        CloseOnClick = true,
                        OnClick = () =>
                        {
                            string hex = RgbPickerDialog.PickColor(null, Localization.Text("Aura RGB — Renk Durağı ") + (capIdx + 1), npCur.Primary);
                            if (!string.IsNullOrEmpty(hex) && capIdx < Profile.AuraColors.Count)
                            {
                                Profile.AuraColors[capIdx] = hex;
                                Profile.EnsureValidAuraColors();
                                ApplyProfileAndRebuild(false);
                                _manager.SaveAll();
                                _manager.NotifySettingsRefresh();
                            }
                        }
                    });
                }
                reactChildren.Add(new StudioMenuEntry
                {
                    Text = activeModeMeta.IsSingleColor ? Localization.Text("Tek renk") : Localization.Text("🎨 Aktif Mod Renk Dizisi (") + Profile.AuraColors.Count + Localization.Text("/7 Renk)"),
                    IsBold = true,
                    Children = stopMenu
                });
            }
            reactChildren.Add(StudioMenuEntry.Separator());

            var modeOnlyEntries = new List<StudioMenuEntry>();
            foreach (var rp in AuraModePreset.All)
            {
                string rk = rp.Key;
                StudioMenuEntry ent = null;
                ent = new StudioMenuEntry
                {
                    Text = rp.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(Profile.ReactiveMode ?? "Off", rk, StringComparison.OrdinalIgnoreCase),
                    CloseOnClick = false,
                    OnClick = () =>
                    {
                        Profile.ReactiveMode = rk;
                        foreach (var o in modeOnlyEntries) o.IsChecked = ReferenceEquals(o, ent);
                        ApplyProfileAndRebuild(false);
                        _manager.SaveAll();
                        _manager.NotifySettingsRefresh();
                    }
                };
                modeOnlyEntries.Add(ent);
                reactChildren.Add(ent);
            }
            list.Add(new StudioMenuEntry { Text = Localization.Text("Kasa Işığı ve Aura RGB"), Children = reactChildren });

            list.Add(StudioMenuEntry.Separator());

            StudioMenuEntry titleEnt = null;
            titleEnt = new StudioMenuEntry
            {
                Text = Localization.Text("Dock Başlık Rozetini Göster"),
                IsCheckable = true,
                IsChecked = Profile.ShowTitle,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.ShowTitle = !Profile.ShowTitle;
                    titleEnt.IsChecked = Profile.ShowTitle;
                    ApplyProfileAndRebuild(false);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            list.Add(titleEnt);

            StudioMenuEntry topEnt = null;
            topEnt = new StudioMenuEntry
            {
                Text = Localization.Text("Her Zaman Üstte"),
                IsCheckable = true,
                IsChecked = Profile.AlwaysOnTop,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.AlwaysOnTop = !Profile.AlwaysOnTop;
                    topEnt.IsChecked = Profile.AlwaysOnTop;
                    Topmost = Profile.AlwaysOnTop;
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            list.Add(topEnt);

            StudioMenuEntry snapEnt = null;
            snapEnt = new StudioMenuEntry
            {
                Text = Localization.Text("Kenara Otomatik Yapış"),
                IsCheckable = true,
                IsChecked = Profile.SnapToEdges,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.SnapToEdges = !Profile.SnapToEdges;
                    snapEnt.IsChecked = Profile.SnapToEdges;
                    if (Profile.SnapToEdges)
                    {
                        SnapToNearestEdge();
                        UpdateDimensionsAndDecorOnly();
                        UpdateIndicatorSides();
                    }
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            list.Add(snapEnt);

            StudioMenuEntry lockEnt = null;
            lockEnt = new StudioMenuEntry
            {
                Text = Localization.Text("Konumu & Boyutu Kilitle"),
                IsCheckable = true,
                IsChecked = Profile.Locked,
                CloseOnClick = false,
                OnClick = () =>
                {
                    Profile.Locked = !Profile.Locked;
                    lockEnt.IsChecked = Profile.Locked;
                    UpdateDimensionsAndDecorOnly();
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            list.Add(lockEnt);

            // Placement helpers: center, snap to an edge, line other docks up symmetrically. Hidden while locked.
            if (!Profile.Locked)
            {
                var align = new List<StudioMenuEntry>();
                foreach (var a in new[] {
                    new KeyValuePair<string, string>("CenterEdge", "Kenarda ortala"), new KeyValuePair<string, string>("CenterScreen", "Ekranın tam ortasına al"),
                    new KeyValuePair<string, string>("Left", "Sol kenara yasla"), new KeyValuePair<string, string>("Right", "Sağ kenara yasla"),
                    new KeyValuePair<string, string>("Top", "Üst kenara yasla"), new KeyValuePair<string, string>("Bottom", "Alt kenara yasla") })
                {
                    string how = a.Key;
                    align.Add(new StudioMenuEntry { Text = Localization.Text(a.Value), CloseOnClick = true, OnClick = () => { AlignTo(how); _manager.SaveAll(); } });
                }
                if (_manager.AllWindows().Count > 1)
                {
                    align.Add(StudioMenuEntry.Separator());
                    align.Add(new StudioMenuEntry { Text = Localization.Text("Diğer Dock'ları buna göre hizala"), CloseOnClick = true, OnClick = () => { AlignOthersToThis(); _manager.SaveAll(); } });
                    align.Add(new StudioMenuEntry { Text = Localization.Text("Diğer Dock'ları bu boyuta getir"), CloseOnClick = true, OnClick = () => { SizeOthersLikeThis(); _manager.SaveAll(); _manager.NotifySettingsRefresh(); } });
                }
                list.Add(new StudioMenuEntry { Text = Localization.Text("Hizala"), Children = align });
            }

            list.Add(new StudioMenuEntry { Text = Localization.Text("Bu Dock'u Gizle"), CloseOnClick = true, OnClick = () => _manager.SetDockVisible(Profile.Id, false) });
            list.Add(StudioMenuEntry.Separator());
            list.Add(new StudioMenuEntry { Text = Localization.Text("Docklet'ten Tamamen Çık"), CloseOnClick = true, OnClick = () => _manager.QuitCompletely() });

            return list;
        }

        private void PositionWindow()
        {
            if (HasSavedPosition())
            {
                Left = Profile.Left;
                Top = Profile.Top;
                EnsureMinimumOnScreenVisibility();
            }
            else
            {
                var wa = SystemParameters.WorkArea;
                if (Profile.IsVertical)
                {
                    Left = wa.Right - Width + (OuterMargin - 8);
                    Top = wa.Top + (wa.Height - Height) / 2.0;
                }
                else
                {
                    Left = wa.Left + (wa.Width - Width) / 2.0;
                    Top = wa.Bottom - Height + (OuterMargin - 8);
                }
                Profile.Left = Left;
                Profile.Top = Top;
            }
        }

        public void EnsureMinimumOnScreenVisibility()
        {
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                if (double.IsNaN(Left) || double.IsInfinity(Left) || double.IsNaN(Top) || double.IsInfinity(Top))
                {
                    var wa0 = SystemParameters.WorkArea;
                    Left = wa0.Left + (wa0.Width - Width) / 2.0;
                    Top = wa0.Top + (wa0.Height - Height) / 2.0;
                }

                int cx = (int)((Left + Width / 2.0) * dpiX);
                int cy = (int)((Top + Height / 2.0) * dpiY);
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cx, cy));
                double waLeft = screen.WorkingArea.Left / dpiX;
                double waRight = screen.WorkingArea.Right / dpiX;
                double waTop = screen.WorkingArea.Top / dpiY;
                double waBottom = screen.WorkingArea.Bottom / dpiY;

                // Keep the entire visible shell cleanly inside WorkingArea (0px boundary: never off-screen or buried under taskbar,
                // while preserving exact free positioning with ZERO magnetic jump!)
                if (Left + Width - OuterMargin > waRight) Left = waRight - Width + OuterMargin;
                if (Left + OuterMargin < waLeft) Left = waLeft - OuterMargin;

                if (Top + Height - OuterMargin > waBottom) Top = waBottom - Height + OuterMargin;
                if (Top + OuterMargin < waTop) Top = waTop - OuterMargin;

                Profile.Left = Left;
                Profile.Top = Top;
            }
            catch { }
        }

        public void CenterOnPrimaryScreen()
        {
            try
            {
                var wa = SystemParameters.WorkArea;
                Left = wa.Left + (wa.Width - Width) / 2.0;
                Top = wa.Top + (wa.Height - Height) / 2.0;
                EnsureMinimumOnScreenVisibility();
                UpdateDimensionsAndDecorOnly();
                UpdateIndicatorSides();
                Profile.IsVisible = true;
                if (!IsVisible) Show();
                Activate();
                _manager.SaveAll();
                _manager.NotifySettingsRefresh();
            }
            catch { }
        }

        /// <summary>Gap between a snapped case and the screen edge, as the magnetic snap uses.</summary>
        internal const double EdgeGap = 6.0;

        /// <summary>Work area (DIPs) of the screen the dock's center is on.</summary>
        internal Rect WorkAreaDip()
        {
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)((Left + Width / 2.0) * dpiX), (int)((Top + Height / 2.0) * dpiY)));
            var wa = screen.WorkingArea;
            return new Rect(wa.Left / dpiX, wa.Top / dpiY, wa.Width / dpiX, wa.Height / dpiY);
        }

        /// <summary>The visible case (without the transparent margin) in screen DIPs.</summary>
        internal Rect ShellRect()
        {
            return new Rect(Left + OuterMargin, Top + OuterMargin, Math.Max(0, Width - 2 * OuterMargin), Math.Max(0, Height - 2 * OuterMargin));
        }

        private void PlaceShell(double shellX, double shellY)
        {
            Left = shellX - OuterMargin;
            Top = shellY - OuterMargin;
            Profile.Left = Left;
            Profile.Top = Top;
            UpdateIndicatorSides();
        }

        /// <summary>Nearest screen edge to the case: "Left", "Right", "Top" or "Bottom".</summary>
        internal string NearestEdge()
        {
            Rect wa = WorkAreaDip(), s = ShellRect();
            var d = new Dictionary<string, double>
            {
                { "Left", s.Left - wa.Left }, { "Right", wa.Right - s.Right }, { "Top", s.Top - wa.Top }, { "Bottom", wa.Bottom - s.Bottom }
            };
            // A vertical dock sits on a side, a horizontal one on top or bottom.
            if (Profile.IsVertical) { d.Remove("Top"); d.Remove("Bottom"); } else { d.Remove("Left"); d.Remove("Right"); }
            return d.OrderBy(kv => kv.Value).First().Key;
        }

        /// <summary>Moves the dock: "CenterEdge" keeps its edge distance and centers along it; "CenterScreen";
        /// or snaps to "Left"/"Right"/"Top"/"Bottom" and centers along that edge.</summary>
        internal void AlignTo(string how)
        {
            if (Profile.Locked) return;
            Rect wa = WorkAreaDip(), s = ShellRect();
            double cx = wa.Left + (wa.Width - s.Width) / 2.0;
            double cy = wa.Top + (wa.Height - s.Height) / 2.0;
            switch (how)
            {
                case "CenterScreen": PlaceShell(cx, cy); break;
                case "Left": PlaceShell(wa.Left + EdgeGap, cy); break;
                case "Right": PlaceShell(wa.Right - s.Width - EdgeGap, cy); break;
                case "Top": PlaceShell(cx, wa.Top + EdgeGap); break;
                case "Bottom": PlaceShell(cx, wa.Bottom - s.Height - EdgeGap); break;
                default:
                    string edge = NearestEdge();
                    if (edge == "Left" || edge == "Right") PlaceShell(Math.Max(wa.Left, Math.Min(wa.Right - s.Width, s.Left)), cy);
                    else PlaceShell(cx, Math.Max(wa.Top, Math.Min(wa.Bottom - s.Height, s.Top)));
                    break;
            }
        }

        /// <summary>
        /// Lines up the other visible docks of the same direction on this screen: a dock on the opposite edge mirrors
        /// this one (same gap, same center line); a dock on the same edge only shares the center line.
        /// </summary>
        internal int AlignOthersToThis()
        {
            Rect wa = WorkAreaDip(), s = ShellRect();
            string edge = NearestEdge();
            int moved = 0;
            foreach (var other in _manager.AllWindows())
            {
                if (other == this || !other.IsVisible || other.Profile.Locked || other.Profile.IsVertical != Profile.IsVertical) continue;
                Rect owa = other.WorkAreaDip();
                if (owa != wa) continue;
                Rect os = other.ShellRect();
                string oedge = other.NearestEdge();
                double x = os.Left, y = os.Top;
                if (Profile.IsVertical)
                {
                    y = s.Top + (s.Height - os.Height) / 2.0;
                    if (oedge != edge) x = edge == "Left" ? wa.Right - (s.Left - wa.Left) - os.Width : wa.Left + (wa.Right - s.Right);
                }
                else
                {
                    x = s.Left + (s.Width - os.Width) / 2.0;
                    if (oedge != edge) y = edge == "Top" ? wa.Bottom - (s.Top - wa.Top) - os.Height : wa.Top + (wa.Bottom - s.Bottom);
                }
                other.PlaceShell(x, y);
                moved++;
            }
            return moved;
        }

        /// <summary>Gives every other dock this one's icon size and length.</summary>
        internal int SizeOthersLikeThis()
        {
            int changed = 0;
            foreach (var other in _manager.AllWindows())
            {
                if (other == this || other.Profile.Locked) continue;
                other.Profile.IconSize = Profile.IconSize;
                other.Profile.VisibleSlots = Profile.VisibleSlots;
                other.Profile.TrackLengthPx = Profile.TrackLengthPx;
                other.ApplyProfileAndRebuild(false);
                changed++;
            }
            return changed;
        }

        public void SnapToNearestEdge()
        {
            if (!Profile.SnapToEdges)
            {
                EnsureMinimumOnScreenVisibility();
                return;
            }
            try
            {
                double dpiX, dpiY;
                GetDpiScale(out dpiX, out dpiY);
                int cx = (int)((Left + Width / 2.0) * dpiX);
                int cy = (int)((Top + Height / 2.0) * dpiY);
                var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cx, cy));
                double waLeft = screen.WorkingArea.Left / dpiX;
                double waRight = screen.WorkingArea.Right / dpiX;
                double waTop = screen.WorkingArea.Top / dpiY;
                double waBottom = screen.WorkingArea.Bottom / dpiY;

                double shellLeft = Left + OuterMargin;
                double shellRight = Left + Width - OuterMargin;
                double shellTop = Top + OuterMargin;
                double shellBottom = Top + Height - OuterMargin;

                if (Math.Abs(shellLeft - waLeft) < 32) Left = waLeft - OuterMargin + 6;
                else if (Math.Abs(shellRight - waRight) < 32) Left = waRight - Width + OuterMargin - 6;

                if (Math.Abs(shellTop - waTop) < 32) Top = waTop - OuterMargin + 6;
                else if (Math.Abs(shellBottom - waBottom) < 32) Top = waBottom - Height + OuterMargin - 6;

                if (Left + OuterMargin < waLeft) Left = waLeft - OuterMargin + 6;
                if (Left + Width - OuterMargin > waRight) Left = waRight - Width + OuterMargin - 6;
                if (Top + OuterMargin < waTop) Top = waTop - OuterMargin + 6;
                if (Top + Height - OuterMargin > waBottom) Top = waBottom - Height + OuterMargin - 6;

                Profile.Left = Left;
                Profile.Top = Top;
            }
            catch { }
        }

        private void OnDockMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                double prevRatio = Profile.TrackLengthPx / SlotStep;
                int delta = e.Delta > 0 ? 2 : -2;
                int next = Math.Max(16, Math.Min(72, Profile.IconSize + delta));
                if (next != Profile.IconSize)
                {
                    Profile.IconSize = next;
                    Profile.TrackLengthPx = Math.Max(SlotStep * 2.0, prevRatio * SlotStep);
                    ApplyProfileAndRebuild(false);
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
                e.Handled = true;
                return;
            }

            if (ScrollByWheel(e.Delta)) e.Handled = true;
        }

        /// <summary>Seconds since the last wheel input; the scroll target snaps to a whole slot once input stops.</summary>
        private double _wheelIdle = 1.0;

        private bool CanRotateWheel()
        {
            int n = Profile.Items.Count;
            if (n <= 1) return false;
            var theme = _cachedTheme ?? ThemePalette.Get(Profile.Theme);
            string eff = _cachedEffectKey ?? ResolveActiveEffect(theme);
            double trackView = Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width;
            bool is3DWheel = string.Equals(eff, "Barrel3D", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(eff, "Hybrid3DWave", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(eff, "Hybrid3DFloat", StringComparison.OrdinalIgnoreCase);

            // 3D wheels can turn even when all shortcuts fit.
            return is3DWheel || n * SlotStep > trackView + 2.0;
        }

        /// <summary>
        /// Moves the scroll target by a wheel delta. A mouse notch (120) is one slot; a touchpad's small deltas move
        /// a matching fraction, and the target settles on a whole slot once the wheel rests. The icons follow the
        /// target with a spring (see <see cref="StepScrollSpring"/>), so fast notches blend into one glide.
        /// </summary>
        internal bool ScrollByWheel(int delta)
        {
            if (delta == 0 || !CanRotateWheel()) return false;
            AdvanceWheelTarget(delta);
            // Save the same whole slot the spring will stop at, even if the app closes during the glide.
            int count = Profile.Items.Count;
            int position = (int)(Math.Round(_snapTarget / SlotStep) % count);
            if (position < 0) position += count;
            if (position != Profile.WheelPosition)
            {
                Profile.WheelPosition = position;
                _manager.SaveWheelSoon();
            }
            WakeRenderLoop();
            if (delta <= -120 || delta >= 120) TriggerShockwave(0.5);
            return true;
        }

        private void AdvanceWheelTarget(int delta)
        {
            if (!_snapping)
            {
                _snapTarget = Math.Round(_scrollPos / SlotStep) * SlotStep;
                _snapping = true;
            }
            // Never run more than three slots ahead of the icons, so a hard flick stays controllable.
            double ahead = _snapTarget - _scrollPos - delta / 120.0 * SlotStep;
            _snapTarget = _scrollPos + Math.Max(-3.0 * SlotStep, Math.Min(3.0 * SlotStep, ahead));
            _wheelIdle = 0.0;
        }

        /// <summary>
        /// Selftest: replays wheel input at a given frame time and reports where the icons end, the largest step
        /// past the target, and the position after 0.1 s. Restores the dock's scroll state afterwards.
        /// </summary>
        internal void ScrollSpringForTest(int[] deltas, double deltaEvery, double frameDt, out double endSlots, out double overshootPx, out double at100msPx)
        {
            double sPos = _scrollPos, sVel = _scrollVelocity, sTarget = _snapTarget, sIdle = _wheelIdle;
            bool sSnap = _snapping;
            _scrollPos = 0; _scrollVelocity = 0; _snapTarget = 0; _snapping = false; _wheelIdle = 1.0;
            overshootPx = 0; at100msPx = double.NaN;
            int next = 0;
            double nextAt = 0, t = 0;
            double dir = 0;
            for (int f = 0; f < 3000 && (next < deltas.Length || _snapping && (Math.Abs(_scrollPos - _snapTarget) > 0 || _scrollVelocity != 0)); f++)
            {
                while (next < deltas.Length && t >= nextAt - 1e-9) { AdvanceWheelTarget(deltas[next]); dir = -Math.Sign(deltas[next]); next++; nextAt += deltaEvery; }
                StepScrollSpring(frameDt);
                t += frameDt;
                if (double.IsNaN(at100msPx) && t >= 0.1 - 1e-9) at100msPx = _scrollPos;
                if (next >= deltas.Length) overshootPx = Math.Max(overshootPx, dir * (_scrollPos - _snapTarget));
            }
            endSlots = _scrollPos / SlotStep;
            _scrollPos = sPos; _scrollVelocity = sVel; _snapTarget = sTarget; _snapping = sSnap; _wheelIdle = sIdle;
        }

        /// <summary>
        /// Critically damped spring from the scroll position toward the target: no jump in speed when a new notch
        /// arrives mid-glide, no overshoot, and the same feel at any frame rate.
        /// </summary>
        private void StepScrollSpring(double dt)
        {
            _wheelIdle += dt;
            if (_wheelIdle > 0.12)
            {
                double snapped = Math.Round(_snapTarget / SlotStep) * SlotStep;
                if (Math.Abs(snapped - _snapTarget) > 0.001) _snapTarget = snapped;
            }
            const double omega = 15.0;
            double x = _scrollPos - _snapTarget;
            double v = _scrollVelocity;
            // Exact solution of x'' = -w²x - 2wv over dt, so large frame gaps stay stable.
            double e = Math.Exp(-omega * dt);
            double c = v + omega * x;
            double nx = (x + c * dt) * e;
            double nv = (v - c * omega * dt) * e;
            _scrollPos = _snapTarget + nx;
            _scrollVelocity = nv;
            if (Math.Abs(nx) < 0.08 && Math.Abs(nv) < 2.0)
            {
                _scrollPos = _snapTarget;
                _scrollVelocity = 0.0;
            }
        }

        private System.Windows.Shapes.Rectangle _dropMarker;

        /// <summary>Files from Explorer, plus desktop places such as the Recycle Bin that come only as shell items.</summary>
        internal static List<string> DroppedPaths(IDataObject data)
        {
            var list = new List<string>();
            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = data.GetData(DataFormats.FileDrop) as string[];
                if (files != null) list.AddRange(files.Where(f => !string.IsNullOrWhiteSpace(f)));
            }
            if (list.Count == 0 && data.GetDataPresent("Shell IDList Array"))
                list.AddRange(SystemItems.FromShellIdList(data));
            return list;
        }

        private static bool CanDrop(IDataObject data)
        {
            return data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent("Shell IDList Array");
        }

        /// <summary>The place a drop at this point lands in the item list: before the nearest icon, or after it.</summary>
        private int DropInsertIndex(WpfPoint canvasPoint)
        {
            int near = SlotIndexAt(canvasPoint);
            if (near < 0)
            {
                // Outside every slot: the nearest end of the row.
                double axis0 = Profile.IsVertical ? canvasPoint.Y : canvasPoint.X;
                double len = Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width;
                return axis0 < len / 2.0 ? 0 : Profile.Items.Count;
            }
            double axis = Profile.IsVertical ? canvasPoint.Y : canvasPoint.X;
            return axis > _slotVisuals[near].LastCenterAxis ? near + 1 : near;
        }

        private void ShowDropMarker(int insertAt)
        {
            if (_slotVisuals.Count == 0 || Profile.Items.Count == 0) { HideDropMarker(); return; }
            double pos;
            if (insertAt <= 0) pos = _slotVisuals[0].LastCenterAxis - SlotStep / 2.0;
            else if (insertAt >= _slotVisuals.Count) pos = _slotVisuals[_slotVisuals.Count - 1].LastCenterAxis + SlotStep / 2.0;
            else pos = (_slotVisuals[insertAt - 1].LastCenterAxis + _slotVisuals[insertAt].LastCenterAxis) / 2.0;
            if (_dropMarker == null)
            {
                _dropMarker = new System.Windows.Shapes.Rectangle
                {
                    RadiusX = 2, RadiusY = 2, IsHitTestVisible = false,
                    Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9 }
                };
            }
            var accent = ThemePalette.Get(Profile.Theme).AccentColor;
            _dropMarker.Fill = new SolidColorBrush(accent);
            ((DropShadowEffect)_dropMarker.Effect).Color = accent;
            double len = Math.Max(20.0, Profile.IconSize * 1.1);
            double cross = Profile.IsVertical ? _wheelCanvas.Width : _wheelCanvas.Height;
            _dropMarker.Width = Profile.IsVertical ? len : 4.0;
            _dropMarker.Height = Profile.IsVertical ? 4.0 : len;
            if (_dropMarker.Parent == null) _wheelCanvas.Children.Add(_dropMarker);
            Panel.SetZIndex(_dropMarker, 200);
            if (Profile.IsVertical) { Canvas.SetLeft(_dropMarker, (cross - len) / 2.0); Canvas.SetTop(_dropMarker, pos - 2.0); }
            else { Canvas.SetLeft(_dropMarker, pos - 2.0); Canvas.SetTop(_dropMarker, (cross - len) / 2.0); }
            _dropMarker.Visibility = Visibility.Visible;
        }

        private void HideDropMarker()
        {
            if (_dropMarker != null) _dropMarker.Visibility = Visibility.Collapsed;
        }

        private void OnDockDragEnter(object sender, DragEventArgs e)
        {
            if (CanDrop(e.Data))
            {
                e.Effects = DragDropEffects.Copy;
                var theme = ThemePalette.Get(Profile.Theme);
                _shellBorder.BorderBrush = new SolidColorBrush(theme.AccentColor);
                // Shift opens the files with the icon under the pointer; otherwise show where they will be added.
                bool shift = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0;
                if (shift && SlotIndexAt(e.GetPosition(_wheelCanvas)) >= 0) HideDropMarker();
                else ShowDropMarker(DropInsertIndex(e.GetPosition(_wheelCanvas)));
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnDockDragLeave(object sender, DragEventArgs e)
        {
            HideDropMarker();
            ApplyProfileBrushesAndDecor();
        }

        private void OnDockDrop(object sender, DragEventArgs e)
        {
            HideDropMarker();
            ApplyProfileBrushesAndDecor();
            HandleDrop(DroppedPaths(e.Data), e.GetPosition(_wheelCanvas), (e.KeyStates & DragDropKeyStates.ShiftKey) != 0);
        }

        /// <summary>Drops files on the canvas point of the first slot, for the self-test.</summary>
        internal void DropOnSlotForTest(IList<string> paths, int slot)
        {
            double c = _slotVisuals[slot].LastCenterAxis + 1.0;
            double cross = (Profile.IsVertical ? _wheelCanvas.Width : _wheelCanvas.Height) / 2.0;
            HandleDrop(paths.ToList(), Profile.IsVertical ? new WpfPoint(cross, c) : new WpfPoint(c, cross), false);
        }

        private void HandleDrop(List<string> paths, WpfPoint at, bool shift)
        {
            if (paths.Count == 0) return;

            // Shift + drop on an icon: one picture sets its icon, other files are opened with that program.
            int target = SlotIndexAt(at);
            if (target >= 0 && shift)
            {
                if (paths.Count == 1 && NativeIcons.IsImageFile(paths[0]))
                {
                    if (!SetCustomIcon(target, paths[0]))
                        MessageBox.Show(this, Localization.Text("Bu dosyadan simge okunamadı."), AppIdentity.Name);
                    return;
                }
                if (OpenWithItem(target, paths.ToArray())) return;
            }
            AddPathsAt(paths, DropInsertIndex(at));
        }

        /// <summary>Adds paths at a place in the list and says which ones could not be added and why.</summary>
        internal void AddPathsAt(IList<string> paths, int insertAt)
        {
            var problems = new List<string>();
            int at = Math.Max(0, Math.Min(Profile.Items.Count, insertAt));
            bool added = false;
            foreach (var p in paths)
            {
                string why;
                if (AddPath(p, at, out why)) { added = true; at++; }
                else if (why != null) problems.Add(why);
            }
            if (added)
            {
                _manager.SaveAll();
                RebuildVisuals();
                _manager.NotifySettingsRefresh();
            }
            if (problems.Count > 0)
                MessageBox.Show(this, string.Join("\n", problems), AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public bool AddPath(string path)
        {
            string why;
            return AddPath(path, Profile.Items.Count, out why);
        }

        /// <summary>
        /// Adds a file, folder, shortcut, web link or Windows place (Recycle Bin, This PC…) at <paramref name="index"/>.
        /// On failure <paramref name="why"/> says why, in the user's language.
        /// </summary>
        public bool AddPath(string path, int index, out string why)
        {
            why = null;
            if (string.IsNullOrWhiteSpace(path)) return false;
            path = path.Trim().Trim('"');
            bool place = SystemItems.IsShellPlace(path) || path.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase);
            if (place ? !SystemItems.Exists(path) : (!File.Exists(path) && !Directory.Exists(path)))
            {
                why = Localization.Text("Bulunamadı: ") + path;
                return false;
            }
            var existing = Profile.Items.FirstOrDefault(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                why = existing.Name + Localization.Text(" zaten bu Dock'ta.");
                return false;
            }

            string name;
            if (place) name = SystemItems.DisplayName(path) ?? path;
            else if (Directory.Exists(path)) name = SystemItems.DisplayName(path) ?? new DirectoryInfo(path).Name;
            else name = IOPath.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(name)) name = path;
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && name.Length > 4)
                name = name.Substring(0, name.Length - 4);

            Profile.Items.Insert(Math.Max(0, Math.Min(Profile.Items.Count, index)), new DockItem { Name = name, Path = path });
            return true;
        }

        public void AddSystemPlace(string path)
        {
            AddPathsAt(new[] { path }, Profile.Items.Count);
        }

        public void ImportDesktopShortcuts()
        {
            bool added = false;
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };
            foreach (var d in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(d)) continue;
                foreach (var f in Directory.GetFiles(d))
                {
                    string ext = IOPath.GetExtension(f).ToLowerInvariant();
                    if (ext == ".lnk" || ext == ".url" || ext == ".exe")
                    {
                        string bn = IOPath.GetFileNameWithoutExtension(f);
                        if (bn.Equals("Dock", StringComparison.OrdinalIgnoreCase) || bn.Equals("Docklet", StringComparison.OrdinalIgnoreCase) || bn.Equals("DikeyDock", StringComparison.OrdinalIgnoreCase)) continue;
                        if (AddPath(f)) added = true;
                    }
                }
                // Folders on the desktop come too, but not hidden or system ones.
                foreach (var folder in Directory.GetDirectories(d))
                {
                    try
                    {
                        var attr = new DirectoryInfo(folder).Attributes;
                        if ((attr & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if (AddPath(folder)) added = true;
                }
            }
            if (added)
            {
                _manager.SaveAll();
                RebuildVisuals();
                _manager.NotifySettingsRefresh();
            }
        }

        public void PickAndAddStartApp()
        {
            var item = StartApps.Pick(this, StartApps.Load);
            if (item == null) return;
            if (Profile.Shortcuts().Any(i => string.Equals(i.Path, item.Path, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, item.Name + Localization.Text(" zaten bu Dock'ta."), AppIdentity.Name);
                return;
            }
            Profile.Items.Add(item);
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
        }

        public void PickAndAddFile()
        {
            var dlg = new OpenFileDialog
            {
                Title = Profile.Title + Localization.Text(" — Kısayol veya Uygulama Ekle"),
                Filter = Localization.Text("Uygulamalar ve Kısayollar|*.lnk;*.url;*.exe;*.bat|Tüm Dosyalar|*.*"),
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Multiselect = true,
                DereferenceLinks = false
            };
            if (dlg.ShowDialog() == true)
            {
                AddPathsAt(dlg.FileNames, Profile.Items.Count);
            }
        }

        public void MoveItem(int index, int delta)
        {
            int n = Profile.Items.Count;
            if (n <= 1 || index < 0 || index >= n) return;
            int target = (index + delta + n) % n;
            var item = Profile.Items[index];
            Profile.Items.RemoveAt(index);
            Profile.Items.Insert(target, item);
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
        }

        public void RemoveItem(int index)
        {
            if (index < 0 || index >= Profile.Items.Count) return;
            var children = Profile.Items[index].Children;
            Profile.Items.RemoveAt(index);
            if (children != null) Profile.Items.InsertRange(index, children);
            _hoveredIndex = -1;
            HideTooltip();
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
        }

        internal void RenameShortcut(DockItem item, Window owner)
        {
            if (Profile.Items.Contains(item))
                SetShortcutName(item, SettingsWindow.PromptShortcutName(owner, item.Name));
        }

        internal bool SetShortcutName(DockItem item, string name)
        {
            if (!Profile.Items.Contains(item) || string.IsNullOrWhiteSpace(name)) return false;
            name = name.Trim();
            if (item.Name == name) return false;
            item.Name = name;
            HideTooltip();
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
            return true;
        }

        internal bool ReplaceTarget(DockItem item, string path)
        {
            if (item.Children != null || !Profile.Shortcuts().Contains(item) || (!File.Exists(path) && !Directory.Exists(path)) || MissingTarget(path) != null) return false;
            if (Profile.Shortcuts().Any(other => other != item && string.Equals(other.Path, path, StringComparison.OrdinalIgnoreCase))) return false;
            item.Path = path;
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
            return true;
        }

        internal void PickNewTarget(int index, Window owner)
        {
            if (index < 0 || index >= Profile.Items.Count) return;
            PickNewTarget(Profile.Items[index], owner);
        }

        private void PickNewTarget(DockItem item, Window owner)
        {
            if (item.Children != null) return;
            // A folder (no extension) is picked as a folder: the dialog takes the folder it is showing.
            bool folder = string.IsNullOrEmpty(IOPath.GetExtension(item.Path ?? ""));
            const string folderPick = "-";
            var dlg = folder
                ? new OpenFileDialog { Title = Localization.Text("Klasörün yeni yerini aç ve Aç'a bas"), CheckFileExists = false, ValidateNames = false, DereferenceLinks = false, FileName = folderPick }
                : new OpenFileDialog { Title = Localization.Text("Yeni hedef dosyayı seç"), DereferenceLinks = false };
            if (dlg.ShowDialog(owner) != true) return;
            string chosen = folder && IOPath.GetFileName(dlg.FileName) == folderPick ? IOPath.GetDirectoryName(dlg.FileName) : dlg.FileName;
            if (!ReplaceTarget(item, chosen))
                MessageBox.Show(owner, Localization.Text("Bu hedef eklenemedi veya zaten Dock’ta."), AppIdentity.Name);
        }

        /// <summary>Sets or clears (null) an item's custom icon. Returns false for an unreadable picture.</summary>
        internal bool SetCustomIcon(int index, string iconPath)
        {
            if (index < 0 || index >= Profile.Items.Count) return false;
            if (iconPath != null)
            {
                bool readable = File.Exists(iconPath) &&
                    (NativeIcons.IsImageFile(iconPath) ? NativeIcons.LoadImage(iconPath) != null : NativeIcons.GetCachedIcon(iconPath) != null);
                if (!readable) return false;
            }
            Profile.Items[index].IconPath = iconPath;
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
            return true;
        }

        internal void PickCustomIcon(int index, Window owner)
        {
            if (index < 0 || index >= Profile.Items.Count) return;
            var dlg = new OpenFileDialog
            {
                Title = Localization.Text("Yeni simge seç"),
                Filter = Localization.Text("Resimler ve simgeler|*.png;*.jpg;*.jpeg;*.bmp;*.ico;*.exe;*.dll|Tüm Dosyalar|*.*")
            };
            if (dlg.ShowDialog(owner) == true && !SetCustomIcon(index, dlg.FileName))
                MessageBox.Show(owner, Localization.Text("Bu dosyadan simge okunamadı."), AppIdentity.Name);
        }

        /// <summary>Slot whose center is nearest to a point on the wheel canvas, or -1 outside every icon.</summary>
        private int SlotIndexAt(WpfPoint canvasPoint)
        {
            double axis = Profile.IsVertical ? canvasPoint.Y : canvasPoint.X;
            int best = -1;
            double bestDist = SlotStep / 2.0;
            for (int i = 0; i < _slotVisuals.Count && i < Profile.Items.Count; i++)
            {
                var sv = _slotVisuals[i];
                if (sv.SlotHost.Opacity < 0.25) continue;
                double d = Math.Abs(sv.LastCenterAxis - axis);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        /// <summary>Opens dropped files with a program item. Returns false when the item cannot take files.</summary>
        private bool OpenWithItem(int index, string[] files)
        {
            var item = Profile.Items[index];
            string ext = IOPath.GetExtension(item.Path).ToLowerInvariant();
            if ((ext != ".exe" && ext != ".lnk" && ext != ".bat" && ext != ".cmd") || !File.Exists(item.Path)) return false;
            if (index < _slotVisuals.Count) _slotVisuals[index].ClickPulse = 1.0;
            WakeRenderLoop();
            try
            {
                string args = string.Join(" ", files.Select(f => "\"" + f + "\""));
                Process.Start(new ProcessStartInfo { FileName = item.Path, Arguments = args, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.Text("Başlatılamadı: ") + item.Name + "\n" + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return true;
        }

        private void LaunchItem(int index)
        {
            if (index < 0 || index >= Profile.Items.Count) return;
            if (index < _slotVisuals.Count)
            {
                _slotVisuals[index].ClickPulse = 1.0;
                if (IsShelfBackdrop || string.Equals(Profile.EffectMode, "Magnify", StringComparison.OrdinalIgnoreCase))
                    _slotVisuals[index].Bounce = 1.0;
                double tv = Math.Max(1.0, Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width);
                TriggerShockwave(_slotVisuals[index].LastCenterAxis / tv);
            }
            var item = Profile.Items[index];
            if (item.Children != null) { ShowGroup(item); return; }
            LaunchTarget(item);
        }

        private void LaunchTarget(DockItem item)
        {
            // Moved or renamed since it was added: follow it to the new place first.
            if (MissingPath(item.Path) && FollowMovedItems()) RebuildVisuals();
            string missing = MissingTarget(item.Path);
            if (missing != null)
            {
                var prompt = new MissingShortcutDialog(this, item.Name, missing);
                prompt.ShowDialog();
                if (prompt.Choice == MissingChoice.Relink) PickNewTarget(item, this);
                else if (prompt.Choice == MissingChoice.Remove) RemoveShortcut(item);
                return;
            }
            if (Profile.LaunchSound) DockSounds.PlayLaunch();
            try
            {
                // Windows places (Recycle Bin, This PC, Show desktop…) open through Explorer.
                if (SystemItems.IsShellPlace(item.Path))
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = item.Path, UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo { FileName = item.Path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.Text("Başlatılamadı: ") + item.Name + "\n" + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>Folders first, then files, each by name; hidden and system entries are left out. Empty for non-folders.</summary>
        internal static List<string> FolderContents(string path, int max)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(path) || max <= 0) return result;
            try
            {
                var dir = new DirectoryInfo(path.Trim().Trim('"'));
                if (!dir.Exists) return result;
                var entries = dir.GetFileSystemInfos()
                    .Where(e => (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                    .OrderBy(e => (e.Attributes & FileAttributes.Directory) == 0)
                    .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Take(max);
                foreach (var e in entries) result.Add(e.FullName);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            return result;
        }

        private static void OpenRecentFile(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.Text("Başlatılamadı: ") + IOPath.GetFileName(path) + "\n" + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private Brush CreateNeonBrush(NeonPreset neon, out RotateTransform rot, out GradientStop dynamicStop0, out GradientStop dynamicStop1, bool auraIconsActive)
        {
            rot = new RotateTransform(0, 0.5, 0.5);
            var lg = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1), RelativeTransform = rot };
            if (auraIconsActive)
            {
                dynamicStop0 = new GradientStop(neon.Primary, 0.0);
                dynamicStop1 = new GradientStop(neon.Secondary, 1.0);
                lg.GradientStops.Add(dynamicStop0);
                lg.GradientStops.Add(dynamicStop1);
                return lg;
            }

            dynamicStop0 = null;
            dynamicStop1 = null;
            if (neon.IsRainbow)
            {
                // Full 7-stop 360-degree vivid HSV spectrum!
                for (int s = 0; s <= 6; s++)
                    lg.GradientStops.Add(new GradientStop(AuraColorMath.FromHsv(s * 60.0, 0.95, 1.0), s / 6.0));
            }
            else
            {
                // High-contrast dual-comet laser rotor so single-color rotation is dramatically visible!
                WpfColor hotTip = AuraColorMath.MixVibrant(neon.Primary, Colors.White, 0.55);
                WpfColor dimGap = WpfColor.FromArgb(18, neon.Primary.R, neon.Primary.G, neon.Primary.B);
                lg.GradientStops.Add(new GradientStop(hotTip, 0.00));
                lg.GradientStops.Add(new GradientStop(neon.Primary, 0.16));
                lg.GradientStops.Add(new GradientStop(dimGap, 0.36));
                lg.GradientStops.Add(new GradientStop(neon.Secondary, 0.52));
                lg.GradientStops.Add(new GradientStop(neon.Primary, 0.68));
                lg.GradientStops.Add(new GradientStop(dimGap, 0.86));
                lg.GradientStops.Add(new GradientStop(hotTip, 1.00));
            }
            return lg;
        }

        // On a spine rail the mark sits on the rail itself, so it is thicker and brighter there to stand out of it.
        private double IndicatorThickness { get { return string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase) ? 7.0 : 5.0; } }

        private Border CreateThemeIndicator(ThemePalette theme)
        {
            WpfColor secCol;
            bool isRainbow;
            WpfColor glowColor = ResolveHoverHighlightColor(theme, out secCol, out isRainbow);
            Brush indBrush;
            if (isRainbow)
            {
                var rlg = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = Profile.IsVertical ? new WpfPoint(0, 1) : new WpfPoint(1, 0) };
                rlg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(0, 240, 255), 0.0));
                rlg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(168, 85, 247), 0.5));
                rlg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(255, 0, 128), 1.0));
                indBrush = rlg;
            }
            else
            {
                WpfColor brightCore = AuraColorMath.MixVibrant(glowColor, Colors.White, string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase) ? 0.62 : 0.30);
                indBrush = new LinearGradientBrush(brightCore, glowColor, Profile.IsVertical ? 90 : 0);
            }

            // A clear glowing pill: longer and thicker than before, with a thin dark edge so it still reads on a
            // rail or case of the same color, and a soft halo in its own color.
            double barSpan = Math.Max(22.0, Math.Min(40.0, Profile.IconSize * 0.72));
            double barThick = IndicatorThickness;
            var ind = new Border
            {
                Background = indBrush,
                BorderBrush = new SolidColorBrush(WpfColor.FromArgb(110, 0, 0, 0)),
                BorderThickness = new Thickness(0.8),
                Width = Profile.IsVertical ? barThick : barSpan,
                Height = Profile.IsVertical ? barSpan : barThick,
                CornerRadius = new CornerRadius(barThick / 2.0),
                Opacity = 0.0,
                IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = isRainbow ? WpfColor.FromRgb(168, 85, 247) : glowColor,
                    BlurRadius = 11,
                    ShadowDepth = 0,
                    Opacity = 0.95
                }
            };

            bool rightOrBottom = IsDockedOnRightOrBottom();
            bool isSpine = string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase);
            double edgePad = isSpine ? 7.2 : 2.5;
            if (Profile.IsVertical)
            {
                ind.HorizontalAlignment = rightOrBottom ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                ind.VerticalAlignment = VerticalAlignment.Center;
                ind.Margin = new Thickness(edgePad, 0, edgePad, 0);
            }
            else
            {
                ind.HorizontalAlignment = HorizontalAlignment.Center;
                ind.VerticalAlignment = rightOrBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                ind.Margin = new Thickness(0, edgePad, 0, edgePad);
            }
            return ind;
        }

        /// <summary>
        /// Points items whose folder or file was moved or renamed to the new place, and starts following the others.
        /// Returns true when an item changed.
        /// </summary>
        internal bool FollowMovedItems()
        {
            return FollowMovedItems(true);
        }

        private readonly HashSet<string> _lookingFor = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// With <paramref name="wait"/> false (building the dock, also at sign-in) a missing item is looked for in the
        /// background: asking Windows where it went can take a second or more, and the dock must not wait for it.
        /// </summary>
        internal bool FollowMovedItems(bool wait)
        {
            bool changed = false;
            foreach (var item in Profile.Shortcuts())
            {
                string p = item.Path;
                if (string.IsNullOrWhiteSpace(p) || SystemItems.IsShellPlace(p) || p.StartsWith(StartApps.Prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.Exists(p) || File.Exists(p)) { PathTracker.Remember(p); continue; }
                if (!wait)
                {
                    if (!_lookingFor.Add(p)) continue;
                    string missing = p;
                    System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                    {
                        string found = PathTracker.Find(missing);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _lookingFor.Remove(missing);
                            if (found == null) return;
                            bool any = false;
                            foreach (var moving in Profile.Shortcuts().Where(i => string.Equals(i.Path, missing, StringComparison.OrdinalIgnoreCase)))
                            {
                                PointToNewPlace(moving, found);
                                any = true;
                            }
                            if (!any) return;
                            _manager.SaveAll();
                            RebuildVisuals();
                        }));
                    });
                    continue;
                }
                string moved = PathTracker.Find(p);
                if (moved == null) continue;
                PointToNewPlace(item, moved);
                changed = true;
            }
            if (changed) _manager.SaveAll();
            return changed;
        }

        /// <summary>Repoints an item to where its folder or file went; a name the user chose is kept.</summary>
        private static void PointToNewPlace(DockItem item, string moved)
        {
            string oldName = IOPath.GetFileNameWithoutExtension(item.Path.TrimEnd('\\'));
            if (string.Equals(item.Name, oldName, StringComparison.OrdinalIgnoreCase))
                item.Name = IOPath.GetFileNameWithoutExtension(moved.TrimEnd('\\'));
            item.Path = moved;
        }

        public void RebuildVisuals()
        {
            FollowMovedItems(false);
            _wheelCanvas.Children.Clear();
            _slotVisuals.Clear();

            var theme = ThemePalette.Get(Profile.Theme);
            var neon = NeonPreset.Get(Profile.NeonColor);
            int count = Profile.Items.Count;

            if (count == 0)
            {
                _emptyHint = new TextBlock
                {
                    Text = Profile.IsVertical ? Localization.Text("+\nKısayol\nBırak") : Localization.Text("+ Kısayol sürükle veya Sağ Tık → Ekle"),
                    Foreground = new SolidColorBrush(theme.MutedTextColor),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Medium,
                    TextAlignment = TextAlignment.Center,
                    Width = _wheelCanvas.Width,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(_emptyHint, 0);
                Canvas.SetTop(_emptyHint, Math.Max(4, (_wheelCanvas.Height - (Profile.IsVertical ? 46 : 18)) / 2.0));
                _wheelCanvas.Children.Add(_emptyHint);
                _scrollPos = 0;
                _scrollVelocity = 0;
                return;
            }

            double cellW = Profile.IsVertical ? ShelfCross : SlotStep;
            double cellH = Profile.IsVertical ? SlotStep : ShelfCross;
            double iconSz = Profile.IconSize;
            double radius = iconSz * ResolveIconRadiusRatio(theme);
            double ringSz = iconSz + 9.0;
            double ringRad = radius + 4.0;
            bool isIslandStyle = string.Equals(Profile.FrameStyle, "FloatingIslands", StringComparison.OrdinalIgnoreCase)
                              || string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase)
                              || theme.Kind == ThemeVisualKind.GhostFloat;

            for (int i = 0; i < count; i++)
            {
                var slotHost = new Grid
                {
                    Width = cellW,
                    Height = cellH,
                    IsHitTestVisible = false
                };

                var scale = new ScaleTransform(1.0, 1.0);
                var translate = new TranslateTransform(0.0, 0.0);
                var tg = new TransformGroup();
                tg.Children.Add(scale);
                tg.Children.Add(translate);

                var visualRoot = new Grid
                {
                    Width = cellW,
                    Height = cellH,
                    RenderTransformOrigin = new WpfPoint(0.5, 0.5),
                    RenderTransform = tg,
                    IsHitTestVisible = false
                };

                RotateTransform neonRot = null;
                TranslateTransform rimSweepTr = null;
                Border neonRing = null;
                FrameworkElement rimHost = null;
                WpfPath cometTailPath = null;
                WpfPath cometMidPath = null;
                WpfPath cometHeadPath = null;
                double perimDashLen = 0.0;
                GradientStop auraS0 = null;
                GradientStop auraS1 = null;
                SolidColorBrush auraRingBg = null;
                DropShadowEffect auraRingGlow = null;
                bool auraIcons = IsAuraIconsActive();
                bool conicRim = IsConicIconRimActive();
                SolidColorBrush rimSolid = null;
                string normRimKey = IconRimPreset.Get(Profile.IconRimMode).DrawKey;
                bool hoverComet = string.Equals(normRimKey, "HoverComet", StringComparison.OrdinalIgnoreCase);
                bool liquidFill = string.Equals(normRimKey, "LiquidNeonFill", StringComparison.OrdinalIgnoreCase);
                bool isVectorComet = string.Equals(normRimKey, "CometTail", StringComparison.OrdinalIgnoreCase) || hoverComet;
                bool isVectorBrackets = string.Equals(normRimKey, "LaserBrackets", StringComparison.OrdinalIgnoreCase);

                double cardExtra = isIslandStyle ? 8.0 : 5.0;
                double cardRad = radius + (isIslandStyle ? 3.0 : 2.0);
                var cardBg = new Border
                {
                    Width = iconSz + cardExtra,
                    Height = iconSz + cardExtra,
                    CornerRadius = new CornerRadius(cardRad),
                    Background = _cardIdleBgBrush,
                    BorderBrush = _cardIdleBorderBrush,
                    BorderThickness = new Thickness(isIslandStyle ? 1.3 : 1.0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Effect = _cardIdleEffect
                };
                visualRoot.Children.Add(cardBg);

                // With an icon rim the picture is inset, so it sits inside the ring instead of running under its stroke.
                double imgSz = (conicRim || auraIcons) ? Math.Round(iconSz * 0.80) : iconSz;
                double imgRad = radius * imgSz / iconSz;
                var iconClipBox = new Border
                {
                    Width = imgSz,
                    Height = imgSz,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    // Shelf icons keep their own silhouette; clipping cuts folders and round icons.
                    Clip = IsShelfBackdrop ? null : new RectangleGeometry(new Rect(0, 0, imgSz, imgSz), imgRad, imgRad)
                };
                var iconSource = NativeIcons.GetItemIcon(Profile.Items[i]);
                // The shelf look gives each icon a soft drop shadow. It is drawn once into a picture instead of being a
                // live effect: a live blur is redone on every frame the dock moves or glows, which costs far more.
                var shadowed = IsShelfBackdrop ? ShadowedIcon(iconSource, imgSz) : null;
                double shadowPad = shadowed != null ? ShadowPad : 0.0;
                var img = new Image
                {
                    Width = imgSz + 2 * shadowPad,
                    Height = imgSz + 2 * shadowPad,
                    Margin = new Thickness(-shadowPad),
                    Stretch = Stretch.Fill,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Source = shadowed ?? iconSource,
                    Effect = IsShelfBackdrop && shadowed == null ? IconShadow : null
                };
                if (shadowed == null) img.Stretch = Stretch.Uniform;
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                iconClipBox.Child = img;
                visualRoot.Children.Add(iconClipBox);

                Border glassSheen = null;
                if (!IsShelfBackdrop && (theme.Kind == ThemeVisualKind.MacGlass || theme.Kind == ThemeVisualKind.ObsidianGold || theme.Kind == ThemeVisualKind.Synthwave))
                {
                    glassSheen = new Border
                    {
                        Width = iconSz,
                        Height = iconSz * 0.45,
                        CornerRadius = new CornerRadius(radius, radius, 4, 4),
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, iconSz * 0.55),
                        Background = new LinearGradientBrush(WpfColor.FromArgb(36, 255, 255, 255), WpfColor.FromArgb(0, 255, 255, 255), 90),
                        IsHitTestVisible = false
                    };
                    visualRoot.Children.Add(glassSheen);
                }

                // Render razor-sharp PURE VECTOR perimeter animations ON TOP OF cardBg's outer contour!
                if (conicRim || auraIcons)
                {
                    double rimS = iconSz + cardExtra + 1.4;
                    double glowFactor = Math.Max(0.25, Profile.AuraGlowPercent / 100.0);
                    Profile.EnsureValidIconRimColors();
                    int rcCnt = Math.Min(7, Profile.IconRimColors.Count);
                    WpfColor cFirst = NeonPreset.Get(Profile.IconRimColors[0]).Primary;
                    WpfColor cMid   = NeonPreset.Get(Profile.IconRimColors[rcCnt / 2]).Primary;
                    WpfColor cLast  = NeonPreset.Get(Profile.IconRimColors[rcCnt - 1]).Primary;

                    if (isVectorComet)
                    {
                        // ZERO-BLUR-LAG SILKY LOADING-SPINNER VECTOR ARC (0% = matte, 100% = vivid neon halo!)
                        double inset = 2.6;
                        double geoS = rimS - 5.2;
                        double geoR = Math.Min(geoS * 0.5, cardRad + 0.5);
                        var rectGeo = new RectangleGeometry(new Rect(inset, inset, geoS, geoS), geoR, geoR);
                        rectGeo.Freeze();

                        neonRot = new RotateTransform(0, 0.5, 0.5);
                        var tgComet = new TransformGroup();
                        tgComet.Children.Add(new ScaleTransform(1.48, 1.48, 0.5, 0.5));
                        tgComet.Children.Add(neonRot);
                        var smoothConicBrush = new ImageBrush(_sharedConicRimBmp)
                        {
                            RelativeTransform = tgComet,
                            Stretch = Stretch.Fill
                        };

                        var haloPath = new WpfPath
                        {
                            Data = rectGeo,
                            Width = rimS,
                            Height = rimS,
                            Stroke = smoothConicBrush,
                            StrokeThickness = 4.0 + 3.2 * glowFactor,
                            Opacity = 0.65 * glowFactor,
                            IsHitTestVisible = false
                        };
                        var corePath = new WpfPath
                        {
                            Data = rectGeo,
                            Width = rimS,
                            Height = rimS,
                            Stroke = smoothConicBrush,
                            StrokeThickness = 2.0 + 0.8 * glowFactor,
                            IsHitTestVisible = false
                        };
                        var cometHost = new Grid
                        {
                            Width = rimS,
                            Height = rimS,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            Opacity = hoverComet ? 0.0 : 1.0,
                            IsHitTestVisible = false
                        };
                        cometHost.Children.Add(haloPath);
                        cometHost.Children.Add(corePath);
                        rimHost = cometHost;
                        visualRoot.Children.Add(cometHost);
                    }
                    else if (isVectorBrackets)
                    {
                        // ZERO-BLUR-LAG PURE VECTOR 4-CORNER TACTICAL HUD BRACKETS (soft halo + vivid core!)
                        const double strokeT = 2.6;
                        double pad = 2.6;
                        double wB = rimS - pad;
                        double hB = rimS - pad;
                        double crB = Math.Min((rimS - 5.2) * 0.42, Math.Max(4.0, cardRad + 0.5));
                        double leg = Math.Max(crB + 3.5, rimS * 0.28);

                        var sg = new StreamGeometry();
                        using (var ctx = sg.Open())
                        {
                            ctx.BeginFigure(new WpfPoint(pad, leg), false, false);
                            ctx.LineTo(new WpfPoint(pad, pad + crB), true, false);
                            ctx.ArcTo(new WpfPoint(pad + crB, pad), new Size(crB, crB), 0, false, SweepDirection.Clockwise, true, false);
                            ctx.LineTo(new WpfPoint(leg, pad), true, false);

                            ctx.BeginFigure(new WpfPoint(rimS - leg, pad), false, false);
                            ctx.LineTo(new WpfPoint(wB - crB, pad), true, false);
                            ctx.ArcTo(new WpfPoint(wB, pad + crB), new Size(crB, crB), 0, false, SweepDirection.Clockwise, true, false);
                            ctx.LineTo(new WpfPoint(wB, leg), true, false);

                            ctx.BeginFigure(new WpfPoint(wB, rimS - leg), false, false);
                            ctx.LineTo(new WpfPoint(wB, hB - crB), true, false);
                            ctx.ArcTo(new WpfPoint(wB - crB, hB), new Size(crB, crB), 0, false, SweepDirection.Clockwise, true, false);
                            ctx.LineTo(new WpfPoint(rimS - leg, hB), true, false);

                            ctx.BeginFigure(new WpfPoint(leg, hB), false, false);
                            ctx.LineTo(new WpfPoint(pad + crB, hB), true, false);
                            ctx.ArcTo(new WpfPoint(pad, hB - crB), new Size(crB, crB), 0, false, SweepDirection.Clockwise, true, false);
                            ctx.LineTo(new WpfPoint(pad, rimS - leg), true, false);
                        }
                        sg.Freeze();

                        var brkBrush = new LinearGradientBrush(cFirst, cLast, 45);
                        brkBrush.Freeze();
                        var brkHalo = new WpfPath { Data = sg, Width = rimS, Height = rimS, Stroke = brkBrush, StrokeThickness = 5.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = 0.34 * glowFactor, IsHitTestVisible = false };
                        var brkCore = new WpfPath { Data = sg, Width = rimS, Height = rimS, Stroke = brkBrush, StrokeThickness = strokeT, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
                        var brkHost = new Grid { Width = rimS, Height = rimS, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
                        brkHost.Children.Add(brkHalo);
                        brkHost.Children.Add(brkCore);
                        rimHost = brkHost;
                        visualRoot.Children.Add(brkHost);
                    }
                    else
                    {
                        Brush rimBrush;
                        if (auraIcons)
                        {
                            rimBrush = CreateNeonBrush(neon, out neonRot, out auraS0, out auraS1, true);
                        }
                        else if (string.Equals(normRimKey, "ColorTwinkle", StringComparison.OrdinalIgnoreCase))
                        {
                            rimSolid = new SolidColorBrush(cFirst);
                            rimBrush = rimSolid;
                        }
                        else if (liquidFill)
                        {
                            rimSweepTr = new TranslateTransform(0, 0);
                            var vlg = new LinearGradientBrush
                            {
                                StartPoint = new WpfPoint(0.5, 1.0),
                                EndPoint = new WpfPoint(0.5, 0.0),
                                RelativeTransform = rimSweepTr
                            };
                            vlg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, cFirst.R, cFirst.G, cFirst.B), 0.00));
                            vlg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(165, cFirst.R, cFirst.G, cFirst.B), 0.25));
                            vlg.GradientStops.Add(new GradientStop(cMid, 0.50));
                            vlg.GradientStops.Add(new GradientStop(AuraColorMath.MixVibrant(cLast, Colors.White, 0.38), 0.72));
                            vlg.GradientStops.Add(new GradientStop(WpfColor.FromArgb(0, cLast.R, cLast.G, cLast.B), 0.88));
                            rimBrush = vlg;
                        }
                        else
                        {
                            neonRot = new RotateTransform(0, 0.5, 0.5);
                            var tgRim = new TransformGroup();
                            tgRim.Children.Add(new ScaleTransform(1.48, 1.48, 0.5, 0.5));
                            tgRim.Children.Add(neonRot);
                            rimBrush = new ImageBrush(_sharedConicRimBmp)
                            {
                                RelativeTransform = tgRim,
                                Stretch = Stretch.Fill
                            };
                        }

                        // ZERO-BLUR-LAG GPU Double-Ring Neon (0% = crisp flat matte border, 100% = vivid neon halo!)
                        var outerHalo = new Border
                        {
                            Width = rimS + 3.6,
                            Height = rimS + 3.6,
                            CornerRadius = new CornerRadius(cardRad + 2.4),
                            BorderBrush = rimBrush,
                            BorderThickness = new Thickness(3.6 + 3.2 * glowFactor),
                            Background = WpfBrushes.Transparent,
                            Opacity = 0.62 * glowFactor,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            IsHitTestVisible = false
                        };
                        neonRing = new Border
                        {
                            Width = rimS,
                            Height = rimS,
                            CornerRadius = new CornerRadius(cardRad + 0.8),
                            BorderBrush = rimBrush,
                            BorderThickness = new Thickness(2.0 + 0.8 * glowFactor),
                            Background = WpfBrushes.Transparent,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                            IsHitTestVisible = false
                        };
                        var ringHost = new Grid { Width = rimS + 3.6, Height = rimS + 3.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
                        ringHost.Children.Add(outerHalo);
                        ringHost.Children.Add(neonRing);
                        if (string.Equals(normRimKey, "HoverGlow", StringComparison.OrdinalIgnoreCase)) ringHost.Opacity = 0.0;
                        rimHost = ringHost;
                        visualRoot.Children.Add(ringHost);
                    }
                }

                var indicator = CreateThemeIndicator(theme);
                SolidColorBrush auraIndBrush = null;
                if (IsAuraIconsActive() && (string.IsNullOrWhiteSpace(Profile.IndicatorColor) || string.Equals(Profile.IndicatorColor, "Auto", StringComparison.OrdinalIgnoreCase)))
                {
                    auraIndBrush = new SolidColorBrush(theme.AccentColor);
                    indicator.Background = auraIndBrush;
                }
                var indTranslate = new TranslateTransform(0.0, 0.0);
                indicator.RenderTransform = indTranslate;
                var runningDot = new System.Windows.Shapes.Ellipse
                {
                    Width = 4.5, Height = 4.5,
                    Fill = new SolidColorBrush(WpfColor.FromArgb(215, theme.TextColor.R, theme.TextColor.G, theme.TextColor.B)),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                    RenderTransform = indTranslate
                };
                slotHost.Children.Add(visualRoot);
                slotHost.Children.Add(runningDot);
                slotHost.Children.Add(indicator);
                Border nameLabel = null;
                if (NamesAlways)
                {
                    // The icon keeps the upper part of the cell and its name sits in the room left under it.
                    double room = NameLabelSpace;
                    visualRoot.Height = cellH - room;
                    visualRoot.VerticalAlignment = VerticalAlignment.Top;
                    // A soft dark pill instead of a text shadow keeps the name readable on any case without a live effect.
                    nameLabel = new Border
                    {
                        Background = new SolidColorBrush(WpfColor.FromArgb(105, 0, 0, 0)),
                        CornerRadius = new CornerRadius(NameLabelFont),
                        Padding = new Thickness(5, 0, 5, 1),
                        MaxWidth = Math.Max(20.0, cellW - 4.0),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 0, Profile.IsVertical ? 2.0 : 8.0), // clear of the running-app dot at the edge
                        IsHitTestVisible = false,
                        Child = new TextBlock
                        {
                            Text = Profile.Items[i].Name,
                            FontSize = NameLabelFont,
                            Foreground = new SolidColorBrush(WpfColor.FromRgb(245, 245, 248)),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            TextAlignment = TextAlignment.Center
                        }
                    };
                    slotHost.Children.Add(nameLabel);
                }

                _wheelCanvas.Children.Add(slotHost);
                _slotVisuals.Add(new SlotVisual
                {
                    SlotHost = slotHost,
                    VisualRoot = visualRoot,
                    NameLabel = nameLabel,
                    Scale = scale,
                    Translate = translate,
                    NeonRing = neonRing,
                    RimHost = rimHost,
                    CometTailPath = cometTailPath,
                    CometMidPath = cometMidPath,
                    CometHeadPath = cometHeadPath,
                    PerimeterDashLen = perimDashLen,
                    NeonRotate = neonRot,
                    RimSolid = auraIcons ? null : rimSolid,
                    RimSweepTranslate = rimSweepTr,
                    AuraStop0 = auraS0,
                    AuraStop1 = auraS1,
                    AuraRingBg = auraRingBg,
                    AuraRingGlow = auraRingGlow,
                    AuraIndBrush = auraIndBrush,
                    CardBg = cardBg,
                    GlassSheen = glassSheen,
                    Img = img,
                    ActiveIndicator = indicator,
                    RunningDot = runningDot,
                    IndicatorTranslate = indTranslate,
                    // Half the width of what is drawn around the icon: the rim if there is one, else the tile.
                    RingHalf = rimHost != null ? (iconSz + cardExtra + 1.4) / 2.0 + 1.0
                        : IsShelfBackdrop ? iconSz / 2.0 : (iconSz + cardExtra) / 2.0,
                    CurrentPush = 0.0,
                    CurrentLift = 0.0,
                    CurrentDim = 1.0,
                    CurrentRimOpacity = hoverComet ? 0.05 : string.Equals(normRimKey, "HoverGlow", StringComparison.OrdinalIgnoreCase) ? 0.0 : 1.0,
                    ClickPulse = 0.0,
                    LastCenterAxis = 0.0,
                    ItemIndex = i,
                    LastLeft = double.NaN,
                    LastTop = double.NaN,
                    LastHostOp = double.NaN,
                    LastRootOp = double.NaN,
                    LastScale = double.NaN,
                    LastTrX = double.NaN,
                    LastTrY = double.NaN,
                    LastIndOp = double.NaN,
                    LastZ = int.MinValue
                });
            }

            UpdateIndicatorSides();
            ApplyRunningDots();
            LayoutWheel(true, 0.016);
            WakeRenderLoop();
        }

        private HashSet<string> _runningNames;

        /// <summary>Shows a dot under shortcuts whose program is in the given set of running process names.</summary>
        // ---- Edge auto-hide ----------------------------------------------------------------------------------------
        // The window itself never moves (so saved positions stay exact); only the shell slides toward the screen edge
        // and is clipped at the work area, leaving a thin sliver to find it again.
        internal enum HideEdge { None, Left, Right, Top, Bottom }
        private const double HideSliver = 4.0;
        private const double EdgeReach = 48.0;
        private readonly TranslateTransform _hideShift = new TranslateTransform();
        private System.Windows.Threading.DispatcherTimer _autoHideTimer;
        private bool _autoHidden;
        private DateTime _pointerAwaySince = DateTime.MaxValue;

        internal bool IsAutoHidden { get { return _autoHidden; } }

        /// <summary>The work-area edge the shell rests against, or None when it floats away from every edge.</summary>
        internal HideEdge FindHideEdge(out Rect workArea)
        {
            workArea = Rect.Empty;
            if (double.IsNaN(Left) || double.IsNaN(Top) || Width <= 0 || Height <= 0) return HideEdge.None;
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            var shell = ShellRect();
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(
                (int)((shell.Left + shell.Width / 2.0) * dpiX), (int)((shell.Top + shell.Height / 2.0) * dpiY)));
            var wa = screen.WorkingArea;
            workArea = new Rect(wa.Left / dpiX, wa.Top / dpiY, wa.Width / dpiX, wa.Height / dpiY);
            if (Profile.IsVertical)
            {
                double toLeft = shell.Left - workArea.Left, toRight = workArea.Right - shell.Right;
                if (toLeft <= toRight && toLeft < EdgeReach) return HideEdge.Left;
                if (toRight < EdgeReach) return HideEdge.Right;
            }
            else
            {
                double toTop = shell.Top - workArea.Top, toBottom = workArea.Bottom - shell.Bottom;
                if (toBottom <= toTop && toBottom < EdgeReach) return HideEdge.Bottom;
                if (toTop < EdgeReach) return HideEdge.Top;
            }
            return HideEdge.None;
        }

        /// <summary>How far the shell slides so only <see cref="HideSliver"/> pixels stay inside the work area.</summary>
        private Vector HideOffset(HideEdge edge, Rect wa)
        {
            var s = ShellRect();
            switch (edge)
            {
                case HideEdge.Left: return new Vector(-(s.Right - wa.Left - HideSliver), 0);
                case HideEdge.Right: return new Vector(wa.Right - s.Left - HideSliver, 0);
                case HideEdge.Top: return new Vector(0, -(s.Bottom - wa.Top - HideSliver));
                case HideEdge.Bottom: return new Vector(0, wa.Bottom - s.Top - HideSliver);
                default: return new Vector(0, 0);
            }
        }

        internal void UpdateAutoHideTimer()
        {
            if (_shellContainer.RenderTransform != _hideShift) _shellContainer.RenderTransform = _hideShift;
            bool wanted = Profile.AutoHide && IsVisible && !_manager.PauseRendering;
            if (wanted)
            {
                if (_autoHideTimer == null)
                {
                    _autoHideTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                    _autoHideTimer.Tick += (s, e) => AutoHideTick();
                }
                if (!_autoHideTimer.IsEnabled) _autoHideTimer.Start();
            }
            else
            {
                if (_autoHideTimer != null) _autoHideTimer.Stop();
                SetAutoHidden(false, false);
            }
        }

        private bool KeepShown()
        {
            return (_groupPopup != null && _groupPopup.IsOpen) || _draggingWindow || _resizing || _reorderingIcon || _studioPointer
                || (_activeContextMenu != null && _activeContextMenu.IsOpen);
        }

        private void AutoHideTick()
        {
            Rect wa;
            HideEdge edge = FindHideEdge(out wa);
            if (edge == HideEdge.None || KeepShown()) { _pointerAwaySince = DateTime.MaxValue; SetAutoHidden(false, true); return; }
            POINT pt;
            if (!GetCursorPos(out pt)) return;
            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);
            var p = new WpfPoint(pt.X / dpiX, pt.Y / dpiY);
            var shell = ShellRect();
            bool near;
            if (_autoHidden)
            {
                // Reveal when the pointer pushes into the edge along the dock's span.
                const double band = 6, slack = 24;
                switch (edge)
                {
                    case HideEdge.Left: near = p.X <= wa.Left + band && p.Y >= shell.Top - slack && p.Y <= shell.Bottom + slack; break;
                    case HideEdge.Right: near = p.X >= wa.Right - band && p.Y >= shell.Top - slack && p.Y <= shell.Bottom + slack; break;
                    case HideEdge.Top: near = p.Y <= wa.Top + band && p.X >= shell.Left - slack && p.X <= shell.Right + slack; break;
                    default: near = p.Y >= wa.Bottom - band && p.X >= shell.Left - slack && p.X <= shell.Right + slack; break;
                }
            }
            else
            {
                var keep = shell;
                keep.Inflate(16, 16);
                near = keep.Contains(p);
            }
            if (near)
            {
                _pointerAwaySince = DateTime.MaxValue;
                SetAutoHidden(false, true);
            }
            else if (!_autoHidden)
            {
                if (_pointerAwaySince == DateTime.MaxValue) _pointerAwaySince = DateTime.UtcNow;
                else if ((DateTime.UtcNow - _pointerAwaySince).TotalMilliseconds > 900) SetAutoHidden(true, true);
            }
        }

        /// <summary>Slides the shell in or out. Without animation the change is immediate (used by tests).</summary>
        internal void SetAutoHidden(bool hidden, bool animate)
        {
            Rect wa = Rect.Empty;
            HideEdge edge = hidden ? FindHideEdge(out wa) : HideEdge.None;
            if (hidden && edge == HideEdge.None) hidden = false;
            if (hidden == _autoHidden && (hidden || (_hideShift.X == 0 && _hideShift.Y == 0))) return;
            _autoHidden = hidden;
            if (_shellContainer.RenderTransform != _hideShift) _shellContainer.RenderTransform = _hideShift;
            Vector target = hidden ? HideOffset(edge, wa) : new Vector(0, 0);
            if (hidden)
            {
                // Clip at the work area (in _outerRoot coordinates) so the slid-out part never shows on a neighbour screen.
                var origin = new WpfPoint(Left + OuterMargin, Top + OuterMargin);
                _outerRoot.Clip = new RectangleGeometry(new Rect(wa.Left - origin.X, wa.Top - origin.Y, wa.Width, wa.Height));
                HideTooltip();
                _hoveredIndex = -1;
                _hasCanvasMouse = false;
            }
            if (!animate)
            {
                _hideShift.BeginAnimation(TranslateTransform.XProperty, null);
                _hideShift.BeginAnimation(TranslateTransform.YProperty, null);
                _hideShift.X = target.X;
                _hideShift.Y = target.Y;
                if (!hidden) _outerRoot.Clip = null;
                return;
            }
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(hidden ? 260 : 170);
            var ax = new System.Windows.Media.Animation.DoubleAnimation(target.X, duration) { EasingFunction = ease };
            var ay = new System.Windows.Media.Animation.DoubleAnimation(target.Y, duration) { EasingFunction = ease };
            if (!hidden) ay.Completed += (s, e) => { if (!_autoHidden) _outerRoot.Clip = null; };
            _hideShift.BeginAnimation(TranslateTransform.XProperty, ax);
            _hideShift.BeginAnimation(TranslateTransform.YProperty, ay);
            WakeRenderLoop();
        }

        internal Vector HideShiftForTest { get { return new Vector(_hideShift.X, _hideShift.Y); } }

        private bool _nightTime;
        // How far the dock fades at night while the pointer is elsewhere.
        internal const double NightDimFactor = 0.45;

        /// <summary>True between 22:00 and 07:00 local time.</summary>
        internal static bool IsNightHour(DateTime local)
        {
            return local.Hour >= 22 || local.Hour < 7;
        }

        internal bool IsNightDimmed { get { return _nightTime && Profile.NightDim && !_isMouseInsideDock; } }

        internal void UpdateNightDim(bool nightTime)
        {
            if (_nightTime == nightTime) return;
            _nightTime = nightTime;
            ApplyWindowOpacity(true);
        }

        /// <summary>The profile's opacity, faded further at night until the pointer comes over the dock.</summary>
        private void ApplyWindowOpacity(bool animate)
        {
            double target = Math.Max(0.35, Math.Min(1.0, Profile.OpacityPercent / 100.0));
            if (IsNightDimmed) target *= NightDimFactor;
            if (!animate || _manager.PauseRendering)
            {
                BeginAnimation(OpacityProperty, null);
                Opacity = target;
                return;
            }
            var fade = new System.Windows.Media.Animation.DoubleAnimation(target, TimeSpan.FromMilliseconds(_isMouseInsideDock ? 160 : 700));
            BeginAnimation(OpacityProperty, fade);
        }

        private bool? _binWasEmpty;

        /// <summary>Swaps the Recycle Bin item between its empty and full picture when its contents change.</summary>
        internal void RefreshRecycleBinIcon(bool force)
        {
            int idx = -1;
            for (int i = 0; i < Profile.Items.Count; i++)
                if (SystemItems.IsRecycleBin(Profile.Items[i].Path)) { idx = i; break; }
            if (idx < 0) return;
            bool empty = SystemItems.RecycleBinIsEmpty();
            if (!force && _binWasEmpty.HasValue && _binWasEmpty.Value == empty) return;
            _binWasEmpty = empty;
            if (idx < _slotVisuals.Count && _slotVisuals[idx].Img != null)
            {
                var img = _slotVisuals[idx].Img;
                var src = NativeIcons.GetItemIcon(Profile.Items[idx]);
                // A baked-shadow icon is drawn with room around it; keep the same look for the new picture.
                if (img.Margin.Left < 0)
                {
                    var baked = ShadowedIcon(src, img.Width + 2 * img.Margin.Left);
                    if (baked != null) { img.Source = baked; return; }
                    RebuildVisuals();
                    return;
                }
                img.Source = src;
            }
        }

        internal int UpdateRunning(HashSet<string> runningNames)
        {
            _runningNames = runningNames;
            return ApplyRunningDots();
        }

        private int ApplyRunningDots()
        {
            int shown = 0;
            bool enabled = Profile.ShowRunningDots && _runningNames != null;
            foreach (var sv in _slotVisuals)
            {
                if (sv.RunningDot == null) continue;
                bool on = false;
                if (enabled && sv.ItemIndex >= 0 && sv.ItemIndex < Profile.Items.Count)
                {
                    string name = RunningApps.ProcessNameFor(Profile.Items[sv.ItemIndex]);
                    on = name != null && _runningNames.Contains(name);
                }
                var vis = on ? Visibility.Visible : Visibility.Collapsed;
                if (sv.RunningDot.Visibility != vis) sv.RunningDot.Visibility = vis;
                if (on) shown++;
            }
            return shown;
        }

        private string ResolveActiveEffect(ThemePalette theme)
        {
            string em = Profile.EffectMode;
            if (string.IsNullOrWhiteSpace(em) || string.Equals(em, "Auto", StringComparison.OrdinalIgnoreCase))
                return theme.DefaultEffect ?? "Hybrid3DWave";
            return em;
        }

        private ShellAnimator _shellAnim;
        private double _shellAnimPending;

        /// <summary>Moves the case animation on; steps at most 30 times a second to keep CPU use low.</summary>
        private void StepShellAnimation(double dt)
        {
            if (_shellAnim == null) return;
            _shellAnimPending += dt;
            // Background motion is drawn at up to 30 steps a second to save work; a mode that chases the pointer
            // steps every frame, so it moves as smoothly as the pointer does.
            bool follows = _shellAnim.FollowsPointer;
            if (!follows && _shellAnimPending < 1.0 / 36.0) return; // a little under one AmbientClock tick
            double speed = Math.Max(0.2, Math.Min(3.0, Profile.ShellAnimSpeedPercent / 100.0));
            if (follows) _shellAnim.SetPointer(ShellPointerAlong());
            double step = Math.Min(0.25, _shellAnimPending);
            _shellAnim.Step(step * speed, step);
            _shellAnimPending = 0.0;
        }

        internal double? ShellPointerForTest;
        internal double ShellAnimCoreForTest { get { return _shellAnim == null ? -1 : _shellAnim.CoreForTest; } }

        /// <summary>
        /// Where the pointer is along the case (0..1), or null when it is off the case's length or far from it across.
        /// </summary>
        private double? ShellPointerAlong()
        {
            if (ShellPointerForTest.HasValue) return ShellPointerForTest.Value < 0 ? (double?)null : ShellPointerForTest.Value;
            if (_shellBorder == null || PresentationSource.FromVisual(_shellBorder) == null) return null;
            double w = _shellBorder.ActualWidth, h = _shellBorder.ActualHeight;
            if (w <= 0 || h <= 0) return null;
            WpfPoint p;
            if (_hasCanvasMouse) p = _wheelCanvas.TranslatePoint(_canvasMousePos, _shellBorder);
            else
            {
                POINT pt;
                if (!GetCursorPos(out pt)) return null;
                p = _shellBorder.PointFromScreen(new WpfPoint(pt.X, pt.Y));
            }
            bool vertical = Profile.IsVertical;
            double along = vertical ? p.Y / h : p.X / w;
            double across = vertical ? p.X : p.Y, thick = vertical ? w : h;
            // Follow while the pointer is over the case or within one case thickness of it.
            if (along < -0.05 || along > 1.05 || across < -thick || across > thick * 2) return null;
            return along;
        }

        /// <summary>Time of the running case animation, or -1 when none runs; for the self-test.</summary>
        internal double ShellAnimationTimeForTest(double advance)
        {
            if (_shellAnim == null) return -1.0;
            _shellAnimPending = 0.0;
            StepShellAnimation(advance);
            return _shellAnim.Time;
        }

        internal bool ShellAnimationShownForTest()
        {
            return _shellAnim != null && (_shellBorder.Background == _shellAnim.Brush || ContainsBrush(_decorCanvas, _shellAnim.Brush));
        }

        private static bool ContainsBrush(Panel panel, Brush b)
        {
            foreach (var child in panel.Children)
            {
                var sh = child as Shape;
                if (sh != null && sh.Fill == b) return true;
                var bd = child as Border;
                if (bd != null && bd.Background == b) return true;
            }
            return false;
        }

        internal bool IconRevealIgnoresScreenCursorForTest;

        private bool IconRevealOn { get { return (_cachedRimPreset ?? IconRimPreset.Get(Profile.IconRimMode)).RevealsOnApproach; } }

        /// <summary>
        /// "Icons appear on approach": each icon fades in as the pointer comes within about two icons of it
        /// and fades out again when the pointer leaves. The case and its lights are left as they are.
        /// </summary>
        private void StepIconReveal(double dt)
        {
            if (!IconRevealOn)
            {
                foreach (var s in _slotVisuals)
                    if (s.Reveal != 1.0) { s.Reveal = 1.0; _slotsSettled = false; }
                return;
            }
            bool showAll = _draggingWindow || _resizing || _reorderingIcon;
            WpfPoint? pointer = null;
            if (_hasCanvasMouse) pointer = _canvasMousePos;
            else if (!IconRevealIgnoresScreenCursorForTest && PresentationSource.FromVisual(_wheelCanvas) != null)
            {
                POINT pt;
                if (GetCursorPos(out pt)) pointer = _wheelCanvas.PointFromScreen(new WpfPoint(pt.X, pt.Y));
            }
            bool vertical = Profile.IsVertical;
            double crossMid = (vertical ? _wheelCanvas.ActualWidth : _wheelCanvas.ActualHeight) / 2.0;
            double reach = SlotStep * 2.2;
            foreach (var s in _slotVisuals)
            {
                double target = 0.0;
                if (showAll) target = 1.0;
                else if (pointer.HasValue)
                {
                    double along = (vertical ? pointer.Value.Y : pointer.Value.X) - s.LastCenterAxis;
                    double across = Math.Max(0.0, Math.Abs((vertical ? pointer.Value.X : pointer.Value.Y) - crossMid) - SlotStep * 0.5);
                    double d = Math.Max(0.0, Math.Sqrt(along * along + across * across) - SlotStep * 0.45);
                    double t = Math.Max(0.0, Math.Min(1.0, 1.0 - d / reach));
                    target = t * t * (3.0 - 2.0 * t);
                }
                double rate = target > s.Reveal ? 12.0 : 3.5; // quick to appear, slow to fade
                double next = s.Reveal + (target - s.Reveal) * (1.0 - Math.Exp(-rate * dt));
                if (Math.Abs(next - target) < 0.004) next = target;
                if (next != s.Reveal) { s.Reveal = next; _slotsSettled = false; }
            }
        }

        internal bool SlotHiddenForTest(int index) { return index >= 0 && index < _slotVisuals.Count && _slotVisuals[index].SlotHost.Opacity < 0.05; }

        internal string WheelOrderForTest()
        {
            return string.Join(",", Enumerable.Range(0, _slotVisuals.Count)
                .OrderBy(i => _slotVisuals[i].LastCenterAxis).Select(i => Profile.Items[i].Name));
        }

        internal double IconRevealForTest(int index) { return index >= 0 && index < _slotVisuals.Count ? _slotVisuals[index].Reveal : -1.0; }

        private bool CanHibernateNow(bool canCarousel)
        {
            if (_isMouseInsideDock || _hasCanvasMouse || _draggingWindow || _resizing || _reorderingIcon)
                return false;
            if (IconRevealOn && _slotVisuals.Any(s => s.Reveal > 0.0)) return false;
            if (CursorSleepEnabled) return _shellContainer.Opacity == 0;
            if (_shellAnim != null) return false;
            if (_indicatorPreviewTimer > 0.0 || !_slotsSettled)
                return false;
            if (canCarousel && _snapping && Math.Abs(_snapTarget - _scrollPos) > 0.12)
                return false;
            if (!canCarousel && Math.Abs(_scrollPos) > 0.15)
                return false;

            var theme = _cachedTheme ?? ThemePalette.Get(Profile.Theme);
            if (theme.Kind == ThemeVisualKind.GhostFloat &&
                Math.Abs(0.16 - _ghostShellBlend) > 0.004)
                return false;

            if (HasAnimatedRim()) return false;

            if (IsAuraActive())
            {
                var ap = _cachedAuraPreset ?? AuraModePreset.Get(Profile.ReactiveMode);
                // A still light needs no frames once painted.
                bool cursorOnlyMode = ap.IsStealthReactive
                    || string.Equals(ap.Key, "CursorRadar", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ap.Key, "StaticLight", StringComparison.OrdinalIgnoreCase);
                if (!cursorOnlyMode)
                    return false;
                if (_smoothedProximity > 0.004)
                    return false;
                for (int z = 0; z < AuraZoneCount; z++)
                    if (_trailHeat[z] > 0.004) return false;
                for (int r = 0; r < _ripples.Length; r++)
                    if (_ripples[r].Strength > 0.005) return false;
            }

            return true;
        }

        private bool HasAnimatedRim()
        {
            if (!IsConicIconRimActive()) return false;
            string rk = (_cachedRimPreset ?? IconRimPreset.Get(Profile.IconRimMode)).DrawKey;
            return string.Equals(rk, "CometTail", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "CustomRingSpin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "RainbowSpin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "SoftBreathing", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "HeartbeatPulse", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "LiquidNeonFill", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "TwinComet", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "DashedOrbit", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "Twinkle", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(rk, "ColorTwinkle", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>UI-thread time spent on dock frames, for the frame-rate benchmark.</summary>
        internal static double BenchWorkMs, BenchWorkMaxMs;
        internal static int BenchWorkFrames;
        internal static double BenchTipMs, BenchLayoutMs, BenchAuraMs;

        private void OnFrameRender(object sender, EventArgs e)
        {
            long t0 = Stopwatch.GetTimestamp();
            OnFrameRenderCore(sender, e);
            double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            BenchWorkMs += ms;
            if (ms > BenchWorkMaxMs) BenchWorkMaxMs = ms;
            BenchWorkFrames++;
        }

        private void OnFrameRenderCore(object sender, EventArgs e)
        {
            // Time each step by the frame's own presentation time, not by when this callback happened to run:
            // that keeps motion even when the UI thread is a little late. WPF may raise Rendering more than once
            // per frame; repeats of the same frame are skipped.
            var re = e as RenderingEventArgs;
            long now = re != null ? re.RenderingTime.Ticks : Stopwatch.GetTimestamp() * TimeSpan.TicksPerSecond / Stopwatch.Frequency;
            if (now == _lastFrameTime) return;
            double gap = _lastFrameTime == 0 ? 0.0 : (now - _lastFrameTime) / (double)TimeSpan.TicksPerSecond;
            _lastFrameTime = now;
            if (gap > 0.002 && gap < 0.05) _vsyncInterval += (gap - _vsyncInterval) * 0.05;
            _vsyncCount++;

            bool highPriorityInteractive = _isMouseInsideDock || _hasCanvasMouse || _draggingWindow || _resizing || _reorderingIcon
                || Math.Abs(_scrollVelocity) > 0.5 || (_snapping && Math.Abs(_snapTarget - _scrollPos) > 0.15);
            if (!highPriorityInteractive && _lastTick != 0)
            {
                // At rest only colors and the case animation move: use every 2nd/3rd screen refresh so the cadence
                // stays even on 120/144 Hz screens (about 60 steps a second, 30 for the case animation alone).
                bool animOnly = _shellAnim != null && _slotsSettled && !IsAuraActive() && !IsConicIconRimActive();
                int every = Math.Max(1, (int)Math.Round((animOnly ? 1.0 / 30.0 : 1.0 / 60.0) / Math.Max(0.004, _vsyncInterval)));
                if (_vsyncCount % every != 0) return;
            }

            double dt = _lastTick == 0 ? _vsyncInterval : (now - _lastTick) / (double)TimeSpan.TicksPerSecond;
            _lastTick = now;
            if (dt <= 0) dt = _vsyncInterval;
            if (dt > 0.1) dt = 0.1;
            StepFrame(dt);

            if (_renderAttached && CanRunAmbient())
            {
                CompositionTarget.Rendering -= OnFrameRender;
                _renderAttached = false;
                _ambient = true;
                AmbientClock.Add(this);
            }
        }

        /// <summary>One animation step of <paramref name="dt"/> seconds. Also used to record the README animations.</summary>
        internal void StepFrame(double dt)
        {
            _motionClock += dt;
            StepShellAnimation(dt);

            var theme = _cachedTheme ?? ThemePalette.Get(Profile.Theme);

            if (theme.Kind == ThemeVisualKind.GhostFloat)
            {
                double targetGhost = _isMouseInsideDock ? 1.0 : 0.16;
                double gLerp = 1.0 - Math.Exp(-10.0 * dt);
                _ghostShellBlend += (targetGhost - _ghostShellBlend) * gLerp;
                _shellBorder.Opacity = _ghostShellBlend;
                _glossBorder.Opacity = _decorCanvas.Opacity = _ghostShellBlend;
            }

            double speedMul = Math.Max(0.2, Math.Min(3.0, Profile.AuraSpeedPercent / 100.0));
            if (_slotVisuals.Count == 0)
            {
                _slotsSettled = true;
                UpdateAuraEngine(theme, dt, speedMul);
                if (CanHibernateNow(false)) SleepRenderLoop();
                return;
            }

            StepIconReveal(dt);

            string eff = _cachedEffectKey ?? ResolveActiveEffect(theme);
            bool is3DWheel = string.Equals(eff, "Barrel3D", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(eff, "Hybrid3DWave", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(eff, "Hybrid3DFloat", StringComparison.OrdinalIgnoreCase);

            double trackView = Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width;
            bool canCarousel = (_slotVisuals.Count * SlotStep) > (trackView + 2.0) || (is3DWheel && _slotVisuals.Count > 1);

            if (!canCarousel)
            {
                _scrollVelocity = 0.0;
                _snapping = false;
                if (Math.Abs(_scrollPos) > 0.15)
                    _scrollPos += (0.0 - _scrollPos) * (1.0 - Math.Exp(-14.0 * dt));
                else
                    _scrollPos = 0.0;
            }
            else
            {
                if (_snapping)
                {
                    StepScrollSpring(dt);
                }
                else
                {
                    _scrollVelocity = 0.0;
                    _snapTarget = Math.Round(_scrollPos / SlotStep) * SlotStep;
                    _snapping = true;
                }
            }

            if (_indicatorPreviewTimer > 0.0)
            {
                _indicatorPreviewTimer = Math.Max(0.0, _indicatorPreviewTimer - dt);
            }

            if (IsConicIconRimActive() || IsAuraIconsActive())
            {
                string normRim = (_cachedRimPreset ?? IconRimPreset.Get(Profile.IconRimMode)).DrawKey;
                _iconRimPhase = (_iconRimPhase + dt * 2.1 * speedMul) % (Math.PI * 400.0);
                _colorTwinkleClock += dt * speedMul;
                bool spins = string.Equals(normRim, "CometTail", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(normRim, "CustomRingSpin", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(normRim, "RainbowSpin", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(normRim, "HoverComet", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(normRim, "TwinComet", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(normRim, "DashedOrbit", StringComparison.OrdinalIgnoreCase)
                          || IsAuraIconsActive();
                if (spins)
                {
                    double spinDeg = IsAuraIconsActive() ? 58.0
                        : string.Equals(normRim, "HoverComet", StringComparison.OrdinalIgnoreCase) ? 165.0
                        : string.Equals(normRim, "DashedOrbit", StringComparison.OrdinalIgnoreCase) ? 42.0 : 128.0;
                    _neonAngle = (_neonAngle + dt * spinDeg * speedMul) % 360.0;
                }
            }

            long lt = Stopwatch.GetTimestamp();
            LayoutWheel(false, dt);
            long at = Stopwatch.GetTimestamp();
            BenchLayoutMs += (at - lt) * 1000.0 / Stopwatch.Frequency;
            UpdateAuraEngine(theme, dt, speedMul);
            BenchAuraMs += (Stopwatch.GetTimestamp() - at) * 1000.0 / Stopwatch.Frequency;

            if (CanHibernateNow(canCarousel))
                SleepRenderLoop();
        }

        private void UpdateAuraEngine(ThemePalette theme, double dt, double speedMul)
        {
            if (!IsAuraActive()) return;

            string mode = Profile.ReactiveMode;
            var preset = _cachedAuraPreset ?? AuraModePreset.Get(mode);
            bool isStealth = preset.IsStealthReactive;
            double glowScale = Math.Max(0.0, Math.Min(1.0, Profile.AuraGlowPercent / 100.0));

            // Kinetic boost when wheel is spinning!
            double wheelBoost = Math.Min(2.2, Math.Abs(_scrollVelocity) / Math.Max(1.0, SlotStep * 8.0));
            _auraPhase = (_auraPhase + dt * (1.45 * speedMul + wheelBoost * 2.5)) % (Math.PI * 400.0);

            // Advance all 4 simultaneous bouncing shockwave rings!
            for (int r = 0; r < _ripples.Length; r++)
            {
                if (_ripples[r].Strength > 0.005)
                {
                    _ripples[r].Radius += dt * 1.45 * (0.65 + 0.55 * speedMul);
                    _ripples[r].Strength = Math.Max(0.0, _ripples[r].Strength - dt * 1.10 * (0.70 + 0.40 * speedMul));
                }
            }

            if (_hoveredIndex != _prevHoveredForRipple)
            {
                if (_hoveredIndex >= 0 && _hoveredIndex < _slotVisuals.Count)
                {
                    double tv = Math.Max(1.0, Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width);
                    TriggerShockwave(_slotVisuals[_hoveredIndex].LastCenterAxis / tv, 0.68);
                }
                _prevHoveredForRipple = _hoveredIndex;
            }

            // Live cursor radar coordinates + velocity-reactive 20-cell physical liquid trail!
            double targetProx = 0.0;
            double rawU = _smoothedCursorU;
            POINT pt;
            if (PresentationSource.FromVisual(_shellContainer) != null && GetCursorPos(out pt))
            {
                var point = _shellContainer.PointFromScreen(new WpfPoint(pt.X, pt.Y));
                Size size = _shellContainer.RenderSize;
                targetProx = PointerCloseness(point, size);
                rawU = Math.Max(0, Math.Min(1, Profile.IsVertical
                    ? point.Y / Math.Max(1, size.Height) : point.X / Math.Max(1, size.Width)));
            }
            if (CursorSleepEnabled)
            {
                if (_isMouseInsideDock || _hasCanvasMouse || _draggingWindow || _resizing || _reorderingIcon)
                    targetProx = 1;
                double current = _shellContainer.Opacity;
                double response = targetProx > current ? 13 : 5;
                double next = current + (targetProx - current) * (1 - Math.Exp(-response * dt * speedMul));
                _shellContainer.Opacity = Math.Abs(next - targetProx) < 0.002 ? targetProx : next;
            }

            double cursorSpeed = Math.Min(6.0, Math.Abs(rawU - _prevRawCursorU) / Math.Max(0.002, dt));
            _prevRawCursorU = rawU;

            double cLerp = 1.0 - Math.Exp(-20.0 * dt);
            _smoothedProximity += (targetProx - _smoothedProximity) * cLerp;
            _smoothedCursorU += (rawU - _smoothedCursorU) * cLerp;

            // Update 20-cell physical liquid trail (exponential cooling + neighbor diffusion + velocity-boosted cursor heat injection)
            double decay = Math.Exp(-2.65 * dt);
            double diffAmt = Math.Min(0.28, 5.5 * dt);
            for (int z = 0; z < AuraZoneCount; z++)
            {
                double cur = _trailHeat[z];
                double leftN = (z > 0) ? _trailHeat[z - 1] : cur;
                double rightN = (z < AuraZoneCount - 1) ? _trailHeat[z + 1] : cur;
                double diffused = cur * (1.0 - diffAmt) + 0.5 * (leftN + rightN) * diffAmt;
                _trailScratch[z] = diffused * decay;
            }
            double injectRise = 1.0 - Math.Exp(-28.0 * dt);
            double sigmaTrail = 0.088 + Math.Min(0.045, cursorSpeed * 0.012);
            for (int z = 0; z < AuraZoneCount; z++)
            {
                double uz = z / (double)(AuraZoneCount - 1);
                double d = Math.Abs(uz - _smoothedCursorU);
                double inj = _smoothedProximity * Math.Exp(-(d * d) / (2.0 * sigmaTrail * sigmaTrail)) * (1.0 + cursorSpeed * 0.14);
                if (inj > 1.0) inj = 1.0;
                double cooled = _trailScratch[z];
                _trailHeat[z] = (inj > cooled) ? (cooled + (inj - cooled) * injectRise) : cooled;
            }

            // 1. Drive all 20 high-density addressable frame zones directly along the frame geometry!
            if (Profile.AuraAffectFrame)
            {
                double peakAlpha = 0.0;
                int peakZone = AuraZoneCount / 2;
                NeonPreset frameOverride = (!string.IsNullOrWhiteSpace(Profile.FrameCustomColor)
                    && !string.Equals(Profile.FrameCustomColor, "Auto", StringComparison.OrdinalIgnoreCase))
                    ? NeonPreset.Get(Profile.FrameCustomColor) : null;
                for (int z = 0; z < AuraZoneCount; z++)
                {
                    double uz = z / (double)(AuraZoneCount - 1);
                    double aBoost;
                    WpfColor zCol = AuraColorMath.SampleZone(
                        mode, uz, _auraPhase, _cachedAuraPalette, _cachedAuraPaletteCount,
                        _smoothedCursorU, _smoothedProximity,
                        _trailHeat[z], SampleRippleEnergyAt(uz), out aBoost);

                    if (aBoost > peakAlpha) { peakAlpha = aBoost; peakZone = z; }
                    if (frameOverride != null)
                    {
                        // A frame color picked by the user keeps the light's motion and brightness, only in that color.
                        WpfColor want = frameOverride.IsRainbow
                            ? AuraColorMath.FromHsv((uz * 360.0 + _auraPhase * 60.0) % 360.0, 0.96, 1.0)
                            : frameOverride.Primary;
                        double lvl = isStealth ? 1.0 : Math.Max(zCol.R, Math.Max(zCol.G, zCol.B)) / 255.0;
                        zCol = WpfColor.FromRgb((byte)Math.Round(want.R * lvl), (byte)Math.Round(want.G * lvl), (byte)Math.Round(want.B * lvl));
                    }
                    if (isStealth)
                    {
                        byte aByte = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255.0 * Math.Min(1.0, aBoost))));
                        _auraFrameStops[z].Color = WpfColor.FromArgb(aByte, zCol.R, zCol.G, zCol.B);
                    }
                    else
                    {
                        _auraFrameStops[z].Color = zCol;
                    }
                }
                WpfColor domCol = _auraFrameStops[peakZone].Color;
                _auraFrameShadow.Color = WpfColor.FromRgb(domCol.R, domCol.G, domCol.B);
                double shadowFactor = isStealth ? Math.Min(1.15, peakAlpha) : Math.Min(1.25, Math.Max(0.75, peakAlpha));
                _auraFrameShadow.BlurRadius = (10.0 + 15.0 * glowScale) * Math.Max(0.4, shadowFactor);
                _auraFrameShadow.Opacity = Math.Min(1.0, 0.88 * glowScale * shadowFactor);
                SetFrameGlowAttached(_auraFrameShadow.Opacity >= 0.01);
            }

            // 2. Drive each individual shortcut icon's addressable ring & indicator at its exact track coordinate u_i!
            if (Profile.AuraAffectIcons && _slotVisuals.Count > 0)
            {
                double trackView = Math.Max(1.0, Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width);
                for (int i = 0; i < _slotVisuals.Count; i++)
                {
                    var sv = _slotVisuals[i];
                    double ui = Math.Max(0.0, Math.Min(1.0, sv.LastCenterAxis / trackView));
                    double u0 = Math.Max(0.0, ui - 0.035);
                    double u1 = Math.Min(1.0, ui + 0.035);
                    double a0, a1;
                    WpfColor c0 = AuraColorMath.SampleZone(
                        mode, u0, _auraPhase, _cachedAuraPalette, _cachedAuraPaletteCount,
                        _smoothedCursorU, _smoothedProximity,
                        SampleTrailHeatAt(u0), SampleRippleEnergyAt(u0), out a0);
                    WpfColor c1 = AuraColorMath.SampleZone(
                        mode, u1, _auraPhase, _cachedAuraPalette, _cachedAuraPaletteCount,
                        _smoothedCursorU, _smoothedProximity,
                        SampleTrailHeatAt(u1), SampleRippleEnergyAt(u1), out a1);

                    double iconBoost = 0.5 * (a0 + a1);
                    if (isStealth)
                    {
                        byte b0 = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255.0 * Math.Min(1.0, a0))));
                        byte b1 = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255.0 * Math.Min(1.0, a1))));
                        if (sv.AuraStop0 != null) sv.AuraStop0.Color = WpfColor.FromArgb(b0, c0.R, c0.G, c0.B);
                        if (sv.AuraStop1 != null) sv.AuraStop1.Color = WpfColor.FromArgb(b1, c1.R, c1.G, c1.B);
                        if (sv.AuraRingBg != null) sv.AuraRingBg.Color = WpfColor.FromArgb((byte)(b0 / 11), c0.R, c0.G, c0.B);
                    }
                    else
                    {
                        if (sv.AuraStop0 != null) sv.AuraStop0.Color = c0;
                        if (sv.AuraStop1 != null) sv.AuraStop1.Color = c1;
                        if (sv.AuraRingBg != null) sv.AuraRingBg.Color = WpfColor.FromArgb((byte)Math.Min(42, (int)(18 * iconBoost)), c0.R, c0.G, c0.B);
                    }

                    if (sv.AuraRingGlow != null)
                    {
                        sv.AuraRingGlow.Color = c0;
                        double gMul = isStealth ? Math.Min(1.25, iconBoost) : Math.Min(1.30, Math.Max(0.75, iconBoost));
                        sv.AuraRingGlow.BlurRadius = (6.0 + 10.0 * glowScale) * Math.Max(0.35, gMul);
                        sv.AuraRingGlow.Opacity = Math.Min(1.0, 0.90 * glowScale * gMul);
                    }
                    if (sv.AuraIndBrush != null)
                    {
                        sv.AuraIndBrush.Color = c0;
                        var indFx = sv.ActiveIndicator != null ? sv.ActiveIndicator.Effect as System.Windows.Media.Effects.DropShadowEffect : null;
                        if (indFx != null && !indFx.IsFrozen) indFx.Color = c0;
                    }
                }
            }
        }

        private void LayoutWheel(bool instant, double dt)
        {
            int n = _slotVisuals.Count;
            if (n == 0) { _slotsSettled = true; return; }

            var theme = _cachedTheme ?? ThemePalette.Get(Profile.Theme);
            string effect = _cachedEffectKey ?? ResolveActiveEffect(theme);
            string curRimKey = (_cachedRimPreset ?? IconRimPreset.Get(Profile.IconRimMode)).DrawKey;
            bool allSettled = true;

            double trackView = Profile.IsVertical ? _wheelCanvas.Height : _wheelCanvas.Width;
            double totalTrack = n * SlotStep;
            bool circular = totalTrack > (trackView + 2.0);
            bool is3DRotatable = (string.Equals(effect, "Barrel3D", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(effect, "Hybrid3DWave", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(effect, "Hybrid3DFloat", StringComparison.OrdinalIgnoreCase)) && n > 1;
            double centerView = trackView / 2.0;
            // An even, fully visible wheel centers the gap between its middle icons.
            // Keep the phase separate from scroll position so snapping still uses whole slots.
            double wheelPhase = !circular && is3DRotatable && n % 2 == 0 ? SlotStep / 2.0 : 0.0;

            int bestHover = -1;
            double bestHoverDist = SlotStep * 0.56;
            double mouseAxis = _hasCanvasMouse ? (Profile.IsVertical ? _canvasMousePos.Y : _canvasMousePos.X) : -99999.0;

            for (int i = 0; i < n; i++)
            {
                var sv = _slotVisuals[i];
                double pos;
                double distFromViewCenter;

                if (!circular && !is3DRotatable)
                {
                    double start = (trackView - totalTrack) / 2.0;
                    pos = start + i * SlotStep - _scrollPos;
                    distFromViewCenter = Math.Abs((pos + SlotStep / 2.0) - centerView);
                }
                else
                {
                    double raw = (i * SlotStep + wheelPhase - _scrollPos) % totalTrack;
                    if (raw < 0) raw += totalTrack;
                    if (raw > totalTrack / 2.0) raw -= totalTrack;
                    pos = centerView + raw - SlotStep / 2.0;
                    distFromViewCenter = Math.Abs(raw);
                }

                double axisCenter = pos + SlotStep / 2.0;
                sv.LastCenterAxis = axisCenter;

                double drawPos = pos;
                if (_reorderingIcon && i == _reorderingIndex && _hasCanvasMouse)
                {
                    drawPos = Math.Max(-4.0, Math.Min(trackView - SlotStep + 4.0, mouseAxis - SlotStep / 2.0));
                }

                double wantLeft = Profile.IsVertical ? 0.0 : drawPos;
                double wantTop  = Profile.IsVertical ? drawPos : 0.0;
                if (double.IsNaN(sv.LastLeft) || Math.Abs(wantLeft - sv.LastLeft) > 0.05)
                {
                    Canvas.SetLeft(sv.SlotHost, wantLeft);
                    sv.LastLeft = wantLeft;
                }
                if (double.IsNaN(sv.LastTop) || Math.Abs(wantTop - sv.LastTop) > 0.05)
                {
                    Canvas.SetTop(sv.SlotHost, wantTop);
                    sv.LastTop = wantTop;
                }

                double edgeOpacity = 1.0;
                if (circular)
                {
                    double halfTrack = trackView / 2.0;
                    double fadeStart = halfTrack - SlotStep * 0.48;
                    if (distFromViewCenter > fadeStart)
                    {
                        edgeOpacity = Math.Max(0.0, 1.0 - (distFromViewCenter - fadeStart) / (SlotStep * 0.62));
                    }
                }
                // "Icons appear on approach" hides the whole slot: icon, rim, card and running dot.
                double hostOp = edgeOpacity * sv.Reveal;
                if (double.IsNaN(sv.LastHostOp) || Math.Abs(hostOp - sv.LastHostOp) > 0.002 || (hostOp == 0.0) != (sv.LastHostOp == 0.0))
                {
                    sv.SlotHost.Opacity = hostOp;
                    sv.LastHostOp = hostOp;
                }

                if (_hasCanvasMouse && !_draggingWindow && !_resizing && edgeOpacity > 0.25)
                {
                    double d = Math.Abs(axisCenter - mouseAxis);
                    if (d < bestHoverDist)
                    {
                        bestHoverDist = d;
                        bestHover = i;
                    }
                }
            }

            _hoveredIndex = bestHover;
            _shellContainer.Cursor = Profile.Locked
                ? (_hoveredIndex >= 0 ? Cursors.Hand : Cursors.Arrow)
                : (_hoveredIndex >= 0 ? Cursors.Hand : Cursors.SizeAll);

            double smoothLerp = instant ? 1.0 : (1.0 - Math.Exp(-19.0 * dt));
            double maxAccordionAmp = (Profile.IconSize + 8.0) * 0.165;
            double liftDir = _cachedRightOrBottom ? -1.0 : 1.0;

            int previewHoverIdx = -1;
            if (_hoveredIndex < 0 && _indicatorPreviewTimer > 0.01 && _slotVisuals.Count > 0)
            {
                double bestPrevDist = double.MaxValue;
                for (int pi = 0; pi < n; pi++)
                {
                    if (_slotVisuals[pi].SlotHost.Opacity < 0.4) continue;
                    double pd = Math.Abs(_slotVisuals[pi].LastCenterAxis - centerView);
                    if (pd < bestPrevDist) { bestPrevDist = pd; previewHoverIdx = pi; }
                }
            }

            for (int i = 0; i < n; i++)
            {
                var sv = _slotVisuals[i];
                double targetScale = 1.0;
                double targetPush = 0.0;
                double targetLift = 0.0;
                double targetDim = 1.0;

                double signedFromCenter = sv.LastCenterAxis - centerView;
                double distCenter = Math.Abs(signedFromCenter);
                double normSpan = Math.Max(SlotStep * 1.5, Math.Min(trackView, totalTrack) * 0.48);
                double norm = Math.Min(1.0, distCenter / normSpan);
                double cos = Math.Cos(norm * Math.PI * 0.5);

                if (string.Equals(effect, "Magnify", StringComparison.OrdinalIgnoreCase))
                {
                    // Smooth magnification: the icon under the pointer grows most, neighbors grow less and step aside
                    // by about half of the extra size so magnified icons never overlap.
                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 1.05;
                        double g = dist < sigma * 3.0 ? Math.Exp(-(dist * dist) / (2.0 * sigma * sigma)) : 0.0;
                        targetScale = 1.0 + MagnifyAmount * g;
                        targetLift = liftDir * Profile.IconSize * 0.20 * g;
                        double falloffSigma = SlotStep * 2.4;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush = Profile.IconSize * MagnifyAmount * 0.62 * Math.Tanh(signedDelta / (SlotStep * 0.85)) * falloff;
                    }
                }
                else if (string.Equals(effect, "MacClassicLift", StringComparison.OrdinalIgnoreCase))
                {
                    // ORIGINAL CLASSIC MACBOOK FLOAT-LIFT WAVE: 1.28x Gaussian wave + outward/upward -9.5px float lift!
                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 1.15;
                        if (dist < sigma * 2.7)
                        {
                            double g = Math.Exp(-(dist * dist) / (2.0 * sigma * sigma));
                            targetScale = 1.0 + 0.28 * g;
                            targetLift = liftDir * 9.5 * g;
                        }

                        double falloffSigma = SlotStep * 2.5;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush = maxAccordionAmp * 1.15 * Math.Tanh(signedDelta / (SlotStep * 0.82)) * falloff;
                    }
                }
                else if (string.Equals(effect, "Hybrid3DFloat", StringComparison.OrdinalIgnoreCase))
                {
                    // 3D WHEEL + CLASSIC MACBOOK FLOAT-LIFT WAVE (Zero edge overlap!)
                    double barrelBase = 0.62 + 0.53 * Math.Pow(cos, 0.90);
                    double centerSpread = Math.Sin(norm * Math.PI) * Math.Sign(signedFromCenter) * (Profile.IconSize + 8.0) * 0.14;
                    double edgePull = -signedFromCenter * 0.03 * norm * norm;
                    targetScale = barrelBase;
                    targetPush = edgePull + centerSpread;
                    targetDim = 0.76 + 0.24 * cos;

                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 1.12;
                        double g = dist < sigma * 2.8 ? Math.Exp(-(dist * dist) / (2.0 * sigma * sigma)) : 0.0;
                        if (g > 0.001)
                        {
                            double waveScale = barrelBase + (1.26 - barrelBase) * g;
                            targetScale = Math.Max(barrelBase, waveScale);
                            targetLift = liftDir * 9.0 * g;
                            targetDim = Math.Min(1.0, targetDim + 0.30 * g);
                            // Release edge inward pull smoothly as this edge icon magnifies!
                            targetPush = edgePull * (1.0 - g) + centerSpread;
                        }

                        double falloffSigma = SlotStep * 2.6;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush += maxAccordionAmp * 1.45 * Math.Tanh(signedDelta / (SlotStep * 0.78)) * falloff;
                    }
                }
                else if (string.Equals(effect, "Hybrid3DWave", StringComparison.OrdinalIgnoreCase))
                {
                    // HYBRID: Strong 3D Wheel base + Contained Accordion Wave (Zero edge overlap!)
                    double barrelBase = 0.62 + 0.53 * Math.Pow(cos, 0.90);
                    double centerSpread = Math.Sin(norm * Math.PI) * Math.Sign(signedFromCenter) * (Profile.IconSize + 8.0) * 0.14;
                    double edgePull = -signedFromCenter * 0.03 * norm * norm;
                    targetScale = barrelBase;
                    targetPush = edgePull + centerSpread;
                    targetDim = 0.76 + 0.24 * cos;

                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 1.10;
                        double g = dist < sigma * 2.8 ? Math.Exp(-(dist * dist) / (2.0 * sigma * sigma)) : 0.0;
                        if (g > 0.001)
                        {
                            double waveScale = barrelBase + (1.20 - barrelBase) * g;
                            targetScale = Math.Min(1.21, Math.Max(barrelBase, waveScale));
                            targetDim = Math.Min(1.0, targetDim + 0.30 * g);
                            targetPush = edgePull * (1.0 - g) + centerSpread;
                        }

                        double falloffSigma = SlotStep * 2.6;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush += maxAccordionAmp * 1.35 * Math.Tanh(signedDelta / (SlotStep * 0.78)) * falloff;
                    }
                }
                else if (string.Equals(effect, "Barrel3D", StringComparison.OrdinalIgnoreCase))
                {
                    // STRONG 3D WHEEL: 1.18x bold center -> 0.60x smaller edges + clean neighbor clearance on hover!
                    double barrelBase = 0.60 + 0.58 * Math.Pow(cos, 0.92);
                    double centerSpread = Math.Sin(norm * Math.PI) * Math.Sign(signedFromCenter) * (Profile.IconSize + 8.0) * 0.15;
                    double edgePull = -signedFromCenter * 0.03 * norm * norm;
                    targetScale = barrelBase;
                    targetPush = edgePull + centerSpread;
                    targetDim = 0.74 + 0.26 * cos;

                    if (_hoveredIndex == i)
                    {
                        targetScale = Math.Min(1.21, targetScale + 0.14);
                        targetPush = centerSpread;
                        targetDim = 1.0;
                    }
                    else if (_hoveredIndex >= 0 && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - _slotVisuals[_hoveredIndex].LastCenterAxis;
                        double dist = Math.Abs(signedDelta);
                        double falloffSigma = SlotStep * 2.2;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush += maxAccordionAmp * 1.10 * Math.Tanh(signedDelta / (SlotStep * 0.80)) * falloff;
                    }
                }
                else if (string.Equals(effect, "MacWave", StringComparison.OrdinalIgnoreCase))
                {
                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 1.08;
                        if (dist < sigma * 2.8)
                        {
                            double g = Math.Exp(-(dist * dist) / (2.0 * sigma * sigma));
                            targetScale = 1.0 + 0.20 * g;
                        }

                        double falloffSigma = SlotStep * 2.5;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush = maxAccordionAmp * Math.Tanh(signedDelta / (SlotStep * 0.82)) * falloff;
                    }
                }
                else if (string.Equals(effect, "SpotlightZoom", StringComparison.OrdinalIgnoreCase))
                {
                    if (_hoveredIndex >= 0 && !_draggingWindow && !_resizing)
                    {
                        if (_hoveredIndex == i)
                        {
                            targetScale = 1.24;
                            targetLift = liftDir * Profile.IconSize * 0.10;
                        }
                        else
                        {
                            targetScale = 0.9;
                            targetDim = 0.55;
                            double signedDelta = sv.LastCenterAxis - _slotVisuals[_hoveredIndex].LastCenterAxis;
                            if (Math.Abs(signedDelta) < SlotStep * 1.6)
                                targetPush = Math.Sign(signedDelta) * (Profile.IconSize + 8.0) * 0.08;
                        }
                    }
                }
                else if (string.Equals(effect, "FishEye", StringComparison.OrdinalIgnoreCase))
                {
                    if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - mouseAxis;
                        double dist = Math.Abs(signedDelta);
                        double sigma = SlotStep * 0.62;
                        double g = dist < sigma * 3.0 ? Math.Exp(-(dist * dist) / (2.0 * sigma * sigma)) : 0.0;
                        targetScale = 1.0 + 0.6 * g;
                        targetLift = liftDir * Profile.IconSize * 0.22 * g;
                        double falloffSigma = SlotStep * 1.5;
                        double falloff = Math.Exp(-(dist * dist) / (2.0 * falloffSigma * falloffSigma));
                        targetPush = Profile.IconSize * 0.42 * Math.Tanh(signedDelta / (SlotStep * 0.6)) * falloff;
                    }
                }
                else if (string.Equals(effect, "HopHover", StringComparison.OrdinalIgnoreCase))
                {
                    if (_hoveredIndex == i && !_draggingWindow && !_resizing)
                    {
                        // A small bounce about twice a second while the pointer rests on the icon.
                        double t = (_motionClock % 0.6) / 0.6;
                        targetScale = 1.1;
                        targetLift = liftDir * Profile.IconSize * 0.16 * Math.Abs(Math.Sin(t * Math.PI));
                        allSettled = false;
                    }
                }
                else if (string.Equals(effect, "Breeze", StringComparison.OrdinalIgnoreCase))
                {
                    if (_hoveredIndex == i && !_draggingWindow && !_resizing)
                        targetScale = 1.16;
                    else if (!_studioPointer)
                    {
                        // Each icon sways on its own slow rhythm, a few pixels at most.
                        double sec = _motionClock;
                        targetLift = liftDir * 2.2 * Math.Sin(sec * (1.1 + 0.17 * (i % 3)) + i * 1.3);
                        targetPush = 1.2 * Math.Sin(sec * 0.8 + i * 0.9);
                        allSettled = false;
                    }
                }
                else if (string.Equals(effect, "GlowFocus", StringComparison.OrdinalIgnoreCase))
                {
                    targetScale = 1.0;
                    if (_hoveredIndex >= 0 && !_draggingWindow && !_resizing)
                    {
                        targetDim = (_hoveredIndex == i) ? 1.0 : 0.70;
                    }
                }
                else
                {
                    if (_hoveredIndex == i)
                    {
                        targetScale = 1.14;
                    }
                    else if (_hoveredIndex >= 0 && !_draggingWindow && !_resizing)
                    {
                        double signedDelta = sv.LastCenterAxis - _slotVisuals[_hoveredIndex].LastCenterAxis;
                        if (Math.Abs(signedDelta) < SlotStep * 1.6)
                        {
                            targetPush = Math.Sign(signedDelta) * (Profile.IconSize + 8.0) * 0.075;
                        }
                    }
                }

                if (sv.ClickPulse > 0.01)
                {
                    sv.ClickPulse = Math.Max(0.0, sv.ClickPulse - dt * 5.5);
                    targetScale -= 0.14 * Math.Sin(sv.ClickPulse * Math.PI);
                }
                if (sv.Bounce > 0.0)
                {
                    // Two shrinking hops away from the screen edge after a launch.
                    sv.Bounce = Math.Max(0.0, sv.Bounce - dt * 1.25);
                    double t = 1.0 - sv.Bounce;
                    targetLift += liftDir * Profile.IconSize * 0.42 * Math.Abs(Math.Sin(t * 2.0 * Math.PI)) * sv.Bounce;
                    allSettled = false;
                }

                if (_reorderingIcon && i == _reorderingIndex)
                {
                    targetScale = 1.16;
                    targetPush = 0.0;
                    targetLift = 0.0;
                    targetDim = 1.0;
                }

                bool isFloatingIslands = string.Equals(Profile.FrameStyle, "FloatingIslands", StringComparison.OrdinalIgnoreCase);
                if (isFloatingIslands)
                {
                    // Keep floating islands razor-aligned dead-center with zero sideways shift!
                    targetLift = 0.0;
                }

                // The hover mark sits between the icon and the screen-side edge. Slide it toward the edge as the icon
                // grows, and stop the icon growing before its rim would run into the mark.
                double indRoom = 0.0, indInner = 0.0;
                if (Profile.ShowIndicator && sv.RingHalf > 1.0)
                {
                    double edgePad = string.Equals(Profile.FrameStyle, "SpineRail", StringComparison.OrdinalIgnoreCase) ? 7.2 : 2.5;
                    indRoom = Math.Max(0.0, edgePad - 0.8);
                    indInner = ShelfCross / 2.0 - edgePad - IndicatorThickness;
                    double liftAway = targetLift * liftDir;
                    double maxScale = (indInner + indRoom - 1.5 + Math.Max(0.0, liftAway)) / sv.RingHalf;
                    if (targetScale > maxScale) targetScale = Math.Max(1.0, maxScale);
                }

                double nextScale = sv.Scale.ScaleX + (targetScale - sv.Scale.ScaleX) * smoothLerp;
                if (Math.Abs(targetScale - nextScale) <= 0.0015) nextScale = targetScale;
                else allSettled = false;

                if (double.IsNaN(sv.LastScale) || Math.Abs(nextScale - sv.LastScale) > 0.001)
                {
                    sv.Scale.ScaleX = nextScale;
                    sv.Scale.ScaleY = nextScale;
                    sv.LastScale = nextScale;
                }

                sv.CurrentPush += (targetPush - sv.CurrentPush) * smoothLerp;
                if (Math.Abs(targetPush - sv.CurrentPush) <= 0.04) sv.CurrentPush = targetPush;
                else allSettled = false;

                sv.CurrentLift += (targetLift - sv.CurrentLift) * smoothLerp;
                if (Math.Abs(targetLift - sv.CurrentLift) <= 0.04) sv.CurrentLift = targetLift;
                else allSettled = false;

                sv.CurrentDim += (targetDim - sv.CurrentDim) * smoothLerp;
                if (Math.Abs(targetDim - sv.CurrentDim) <= 0.002) sv.CurrentDim = targetDim;
                else allSettled = false;

                if (double.IsNaN(sv.LastRootOp) || Math.Abs(sv.CurrentDim - sv.LastRootOp) > 0.002)
                {
                    sv.VisualRoot.Opacity = sv.CurrentDim;
                    sv.LastRootOp = sv.CurrentDim;
                }

                double wantTrX = Profile.IsVertical ? sv.CurrentLift : sv.CurrentPush;
                double wantTrY = Profile.IsVertical ? sv.CurrentPush : sv.CurrentLift;
                if (double.IsNaN(sv.LastTrX) || Math.Abs(wantTrX - sv.LastTrX) > 0.04)
                {
                    sv.Translate.X = wantTrX;
                    sv.LastTrX = wantTrX;
                    if (sv.IndicatorTranslate != null && !Profile.IsVertical) sv.IndicatorTranslate.X = sv.CurrentPush;
                }
                if (double.IsNaN(sv.LastTrY) || Math.Abs(wantTrY - sv.LastTrY) > 0.04)
                {
                    sv.Translate.Y = wantTrY;
                    sv.LastTrY = wantTrY;
                    if (sv.IndicatorTranslate != null && Profile.IsVertical) sv.IndicatorTranslate.Y = sv.CurrentPush;
                }
                if (sv.IndicatorTranslate != null)
                {
                    double shift = 0.0;
                    if (indRoom > 0.0)
                    {
                        double overlap = sv.RingHalf * sv.Scale.ScaleX - Math.Max(0.0, sv.CurrentLift * liftDir) + 1.5 - indInner;
                        shift = Math.Max(0.0, Math.Min(indRoom, overlap));
                    }
                    if (double.IsNaN(sv.LastIndShift) || Math.Abs(shift - sv.LastIndShift) > 0.04)
                    {
                        // Toward the screen edge, i.e. opposite to the lift direction.
                        double s = -liftDir * shift;
                        if (Profile.IsVertical) sv.IndicatorTranslate.X = s; else sv.IndicatorTranslate.Y = s;
                        sv.LastIndShift = shift;
                    }
                }

                if (sv.ClickPulse > 0.01) allSettled = false;

                bool realHov = (_reorderingIcon ? (i == _reorderingIndex) : (_hoveredIndex == i));
                bool isHov = realHov || (i == previewHoverIdx);
                var wantBg = isHov ? _cardHoverBgBrush : _cardIdleBgBrush;
                var wantBd = isHov ? _cardHoverBorderBrush : _cardIdleBorderBrush;
                var wantEf = isHov ? _cardHoverEffect : _cardIdleEffect;
                if (!ReferenceEquals(sv.CardBg.Background, wantBg)) sv.CardBg.Background = wantBg;
                if (!ReferenceEquals(sv.CardBg.BorderBrush, wantBd)) sv.CardBg.BorderBrush = wantBd;
                if (!ReferenceEquals(sv.CardBg.Effect, wantEf)) sv.CardBg.Effect = wantEf;

                double targetIndOp = (isHov && Profile.ShowIndicator) ? 1.0 : 0.0;
                double nextIndOp = sv.ActiveIndicator.Opacity + (targetIndOp - sv.ActiveIndicator.Opacity) * smoothLerp;
                if (Math.Abs(targetIndOp - nextIndOp) <= 0.003) nextIndOp = targetIndOp;
                else allSettled = false;
                if (double.IsNaN(sv.LastIndOp) || Math.Abs(nextIndOp - sv.LastIndOp) > 0.002)
                {
                    sv.ActiveIndicator.Opacity = nextIndOp;
                    sv.LastIndOp = nextIndOp;
                }

                int wantZ = (_reorderingIcon && i == _reorderingIndex) ? 60 : (isHov ? 40 : (int)(nextScale * 20));
                if (wantZ != sv.LastZ)
                {
                    Panel.SetZIndex(sv.SlotHost, wantZ);
                    sv.LastZ = wantZ;
                }

                if (sv.CometHeadPath != null && sv.PerimeterDashLen > 1.0)
                {
                    // Rhythmic synchronized comet motion across all icons
                    double headFrac = (_neonAngle / 360.0) % 1.0;
                    double pos = headFrac * sv.PerimeterDashLen;
                    sv.CometHeadPath.StrokeDashOffset = -(pos - 0.08 * sv.PerimeterDashLen);
                    sv.CometMidPath.StrokeDashOffset  = -(pos - 0.22 * sv.PerimeterDashLen);
                    sv.CometTailPath.StrokeDashOffset = -(pos - 0.44 * sv.PerimeterDashLen);
                }

                if (sv.NeonRotate != null)
                {
                    bool stationaryRim = string.Equals(curRimKey, "StaticCustom", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "LaserBrackets", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "SoftBreathing", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "HeartbeatPulse", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "HoverGlow", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "Twinkle", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(curRimKey, "ColorTwinkle", StringComparison.OrdinalIgnoreCase);
                    // Synchronized rhythmic rotation: all icons move in unison instead of conflicting directions!
                    sv.NeonRotate.Angle = stationaryRim ? 0.0 : _neonAngle;
                }

                if (sv.RimSweepTranslate != null && string.Equals(curRimKey, "LiquidNeonFill", StringComparison.OrdinalIgnoreCase))
                {
                    double sweep = Math.Sin(_iconRimPhase * 1.15 - i * 0.14);
                    sv.RimSweepTranslate.Y = sweep * 0.85;
                }

                if (sv.RimHost != null)
                {
                    if (string.Equals(curRimKey, "HoverComet", StringComparison.OrdinalIgnoreCase))
                    {
                        double wantRimOp = 0.0;
                        if (isHov)
                        {
                            wantRimOp = 1.0;
                        }
                        else if (_hasCanvasMouse && !_draggingWindow && !_resizing)
                        {
                            double dHov = Math.Abs(sv.LastCenterAxis - mouseAxis);
                            if (dHov < SlotStep * 2.1)
                                wantRimOp = Math.Max(0.0, Math.Exp(-(dHov * dHov) / (2.0 * SlotStep * SlotStep)));
                        }
                        sv.CurrentRimOpacity += (wantRimOp - sv.CurrentRimOpacity) * smoothLerp;
                        if (Math.Abs(wantRimOp - sv.CurrentRimOpacity) <= 0.003) sv.CurrentRimOpacity = wantRimOp;
                        else allSettled = false;
                        sv.RimHost.Opacity = sv.CurrentRimOpacity;
                    }
                    else if (string.Equals(curRimKey, "HoverGlow", StringComparison.OrdinalIgnoreCase))
                    {
                        double wantGlow = isHov ? 1.0 : 0.0;
                        sv.CurrentRimOpacity += (wantGlow - sv.CurrentRimOpacity) * smoothLerp;
                        if (Math.Abs(wantGlow - sv.CurrentRimOpacity) <= 0.003) sv.CurrentRimOpacity = wantGlow;
                        else allSettled = false;
                        sv.RimHost.Opacity = sv.CurrentRimOpacity;
                    }
                    else if (sv.RimSolid != null)
                    {
                        WpfColor twCol;
                        long twCycle; double twBlend;
                        sv.RimHost.Opacity = ColorTwinkleGlow(i, _colorTwinkleClock, out twCycle, out twBlend);
                        twCol = _twinklePicker.ColorFor(i, _slotVisuals.Count, twCycle, twBlend, _rimTwinkleColors, _rimTwinkleCount);
                        if (sv.RimSolid.Color != twCol) sv.RimSolid.Color = twCol;
                    }
                    else if (string.Equals(curRimKey, "Twinkle", StringComparison.OrdinalIgnoreCase))
                    {
                        // Each icon gets its own rhythm from its index, so the row sparkles instead of pulsing together.
                        double s = Math.Sin(_iconRimPhase * (0.9 + 0.23 * (i % 4)) + i * 2.17);
                        double spark = Math.Pow(0.5 + 0.5 * s, 3.0);
                        sv.RimHost.Opacity = 0.22 + 0.78 * spark;
                    }
                    else if (string.Equals(curRimKey, "SoftBreathing", StringComparison.OrdinalIgnoreCase))
                    {
                        double b = 0.5 - 0.5 * Math.Cos(_iconRimPhase * 0.85);
                        double breath = b * b * (3.0 - 2.0 * b);
                        sv.RimHost.Opacity = 0.06 + 0.94 * breath;
                    }
                    else if (string.Equals(curRimKey, "HeartbeatPulse", StringComparison.OrdinalIgnoreCase))
                    {
                        double cycle = ((_iconRimPhase * 1.10) % (Math.PI * 2.0) + Math.PI * 2.0) % (Math.PI * 2.0);
                        double lub = Math.Exp(-Math.Pow((cycle - 1.10) / 0.34, 2.0)) * 0.72;
                        double dub = Math.Exp(-Math.Pow((cycle - 1.92) / 0.28, 2.0)) * 1.08;
                        double beat = Math.Min(1.0, Math.Max(lub, dub));
                        sv.RimHost.Opacity = 0.24 + 0.76 * beat;
                    }
                    else if (string.Equals(curRimKey, "LaserBrackets", StringComparison.OrdinalIgnoreCase))
                    {
                        double targetBrk = isHov ? 1.0 : 0.78;
                        sv.CurrentRimOpacity += (targetBrk - sv.CurrentRimOpacity) * smoothLerp;
                        if (Math.Abs(targetBrk - sv.CurrentRimOpacity) <= 0.003) sv.CurrentRimOpacity = targetBrk;
                        else allSettled = false;
                        sv.RimHost.Opacity = sv.CurrentRimOpacity;
                        if (sv.AuraRingGlow != null)
                            sv.AuraRingGlow.BlurRadius = isHov ? 15.0 : 7.0;
                    }
                }

                if (!_studioPointer && !_reorderingIcon && realHov && sv.SlotHost.Opacity > 0.25 && !BenchNoTip)
                {
                    long tt = Stopwatch.GetTimestamp();
                    // The bubble sits by the icon's resting place, clear of its largest lift, so it does not chase
                    // every animated pixel (each move of the bubble window redraws it).
                    if (i != _tipLiftIndex) { _tipLiftIndex = i; _tipMaxLift = 0; }
                    _tipMaxLift = Math.Max(_tipMaxLift, Math.Abs(sv.CurrentLift));
                    ShowTooltipFor(i, sv.LastCenterAxis, Math.Max(Profile.IconSize * 0.26, _tipMaxLift));
                    if (_tipPending) allSettled = false; // keep frames coming until the bubble switches
                    BenchTipMs += (Stopwatch.GetTimestamp() - tt) * 1000.0 / Stopwatch.Frequency;
                }
            }

            _slotsSettled = allSettled;
            if (_hoveredIndex < 0) HideTooltip();
        }
    }
}

