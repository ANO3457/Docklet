using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;

namespace DockApp
{
    public class RgbPickerDialog : Window
    {
        public string SelectedHex { get; private set; }

        private const int MapW = 300;
        private const int MapH = 148;

        private WriteableBitmap _spectrumBmp;
        private Canvas _spectrumOverlay;
        private Border _crosshair;

        private double _hue = 190.0;
        private double _sat = 1.0;
        private double _val = 1.0;
        private bool _updating = false;
        private bool _draggingMap = false;

        private Slider _valSlider;
        private Slider _rSlider, _gSlider, _bSlider;
        private TextBox _rBox, _gBox, _bBox, _hexBox;
        private Border _previewOrb;
        private DropShadowEffect _previewGlow;

        private static readonly SolidColorBrush BgDeep = Freeze(20, 21, 24);
        private static readonly SolidColorBrush BgCard = Freeze(30, 32, 37);
        private static readonly SolidColorBrush BdLine = Freeze(46, 50, 58);
        private static readonly SolidColorBrush Accent = Freeze(245, 158, 11);
        private static readonly SolidColorBrush FgMain = Freeze(244, 244, 246);
        private static readonly SolidColorBrush FgSub  = Freeze(161, 161, 170);

        private static SolidColorBrush Freeze(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        public RgbPickerDialog(Window owner, string titleLabel, WpfColor initialColor)
        {
            Owner = (owner != null && owner.IsLoaded) ? owner : null;
            Title = Localization.Text("Özel RGB Renk Stüdyosu");
            Width = 420;
            Height = 490;
            Topmost = true;
            WindowStartupLocation = (Owner != null && !(Owner is DockWindow))
                ? WindowStartupLocation.CenterOwner
                : WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = WpfBrushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;

            Loaded += (s, e) =>
            {
                Rect wa = SystemParameters.WorkArea;
                if (Left + Width > wa.Right - 8) Left = wa.Right - Width - 8;
                if (Top + Height > wa.Bottom - 8) Top = wa.Bottom - Height - 8;
                if (Left < wa.Left + 8) Left = wa.Left + 8;
                if (Top < wa.Top + 8) Top = wa.Top + 8;
            };

            RgbToHsv(initialColor, out _hue, out _sat, out _val);
            SelectedHex = NeonPreset.ToHex(initialColor);

            BuildUi(titleLabel);
            RenderSpectrumBitmap();
            SyncControlsFromColor(initialColor, true);
        }

        public static string PickColor(Window owner, string titleLabel, WpfColor initialColor)
        {
            var dlg = new RgbPickerDialog(owner, titleLabel, initialColor);
            return dlg.ShowDialog() == true ? dlg.SelectedHex : null;
        }

        private void BuildUi(string titleLabel)
        {
            var shell = new Border
            {
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(16),
                Background = BgDeep,
                BorderBrush = BdLine,
                BorderThickness = new Thickness(1.3),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 4, Opacity = 0.72 }
            };

            var root = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };

            // Header
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock { Text = Localization.Text("16.7M Özel RGB Renk Seçici"), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = FgMain });
            titleStack.Children.Add(new TextBlock { Text = titleLabel, FontSize = 11.5, Foreground = FgSub, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(titleStack, 0);
            hdr.Children.Add(titleStack);

            var closeBtn = new Border
            {
                Width = 28, Height = 26, CornerRadius = new CornerRadius(7), Background = BgCard, Cursor = Cursors.Hand,
                Child = new TextBlock { Text = "✕", FontSize = 12, Foreground = FgSub, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            closeBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            closeBtn.MouseLeftButtonUp += (s, e) => { DialogResult = false; Close(); };
            Grid.SetColumn(closeBtn, 1);
            hdr.Children.Add(closeBtn);
            root.Children.Add(hdr);

            // 2D Hue x Saturation Spectrum Canvas
            _spectrumBmp = new WriteableBitmap(MapW, MapH, 96, 96, PixelFormats.Bgra32, null);
            var mapHost = new Grid { Width = MapW, Height = MapH, Cursor = Cursors.Cross, ClipToBounds = true };
            var img = new Image { Width = MapW, Height = MapH, Source = _spectrumBmp, Stretch = Stretch.Fill };
            _spectrumOverlay = new Canvas { Width = MapW, Height = MapH, IsHitTestVisible = false };
            _crosshair = new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                BorderBrush = WpfBrushes.White, BorderThickness = new Thickness(2.2),
                Background = WpfBrushes.Transparent,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 0, Opacity = 0.9 }
            };
            _spectrumOverlay.Children.Add(_crosshair);
            mapHost.Children.Add(img);
            mapHost.Children.Add(_spectrumOverlay);

            var mapFrame = new Border
            {
                CornerRadius = new CornerRadius(10), BorderBrush = BdLine, BorderThickness = new Thickness(1.2),
                HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(2), Background = BgCard,
                Child = mapHost
            };

            mapHost.MouseLeftButtonDown += (s, e) => { _draggingMap = true; mapHost.CaptureMouse(); PickFromMapPoint(e.GetPosition(mapHost)); };
            mapHost.MouseMove += (s, e) => { if (_draggingMap) PickFromMapPoint(e.GetPosition(mapHost)); };
            mapHost.MouseLeftButtonUp += (s, e) => { if (_draggingMap) { _draggingMap = false; mapHost.ReleaseMouseCapture(); } };
            root.Children.Add(mapFrame);

            // Brightness (Value) Row
            var valRow = new Grid { Margin = new Thickness(0, 10, 0, 10) };
            valRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            valRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            valRow.Children.Add(new TextBlock { Text = Localization.Text("Parlaklık"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = FgSub, VerticalAlignment = VerticalAlignment.Center });
            _valSlider = new Slider { Minimum = 8, Maximum = 100, Value = 100, VerticalAlignment = VerticalAlignment.Center };
            _valSlider.ValueChanged += (s, e) =>
            {
                if (_updating) return;
                _val = _valSlider.Value / 100.0;
                RenderSpectrumBitmap();
                SyncControlsFromColor(AuraColorMath.FromHsv(_hue, _sat, _val), false);
            };
            Grid.SetColumn(_valSlider, 1);
            valRow.Children.Add(_valSlider);
            root.Children.Add(valRow);

            // RGB Sliders + Boxes
            root.Children.Add(MakeChannelRow(Localization.Text("R (Kırmızı)"), WpfColor.FromRgb(248, 113, 113), out _rSlider, out _rBox));
            root.Children.Add(MakeChannelRow(Localization.Text("G (Yeşil)"),   WpfColor.FromRgb(74, 222, 128),  out _gSlider, out _gBox));
            root.Children.Add(MakeChannelRow(Localization.Text("B (Mavi)"),    WpfColor.FromRgb(56, 189, 248),  out _bSlider, out _bBox));

            // Preview + #HEX + Apply Button Row
            var bottomRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _previewGlow = new DropShadowEffect { Color = Colors.Cyan, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
            _previewOrb = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(12),
                BorderBrush = WpfBrushes.White, BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 0, 12, 0), Effect = _previewGlow
            };
            Grid.SetColumn(_previewOrb, 0);
            bottomRow.Children.Add(_previewOrb);

            var hexWrap = new Border
            {
                Background = BgCard, BorderBrush = BdLine, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _hexBox = new TextBox
            {
                Background = WpfBrushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = FgMain, CaretBrush = FgMain, FontSize = 13, FontWeight = FontWeights.Bold,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            _hexBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) ApplyHexText(); };
            _hexBox.LostFocus += (s, e) => ApplyHexText();
            hexWrap.Child = _hexBox;
            Grid.SetColumn(hexWrap, 1);
            bottomRow.Children.Add(hexWrap);

            var okBtn = new Border
            {
                Background = Freeze(14, 165, 233), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18, 9, 18, 9), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = Localization.Text("Rengi Uygula"), FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = WpfBrushes.White }
            };
            okBtn.MouseLeftButtonUp += (s, e) => { ApplyHexText(); DialogResult = true; Close(); };
            Grid.SetColumn(okBtn, 2);
            bottomRow.Children.Add(okBtn);

            root.Children.Add(bottomRow);
            shell.Child = root;
            Content = shell;
        }

        private Grid MakeChannelRow(string name, WpfColor labelCol, out Slider sl, out TextBox tb)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });

            g.Children.Add(new TextBlock
            {
                Text = name, FontSize = 11.5, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(labelCol), VerticalAlignment = VerticalAlignment.Center
            });

            sl = new Slider { Minimum = 0, Maximum = 255, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(sl, 1);
            g.Children.Add(sl);

            tb = new TextBox
            {
                Background = BgCard, BorderBrush = BdLine, BorderThickness = new Thickness(1),
                Foreground = FgMain, CaretBrush = FgMain, FontSize = 12, FontWeight = FontWeights.Bold,
                Padding = new Thickness(4, 3, 4, 3), HorizontalContentAlignment = HorizontalAlignment.Center
            };
            Grid.SetColumn(tb, 2);
            g.Children.Add(tb);

            Slider capSl = sl;
            TextBox capTb = tb;
            sl.ValueChanged += (s, e) =>
            {
                if (_updating) return;
                capTb.Text = ((int)Math.Round(capSl.Value)).ToString();
                OnRgbSlidersEdited();
            };
            Action commitChannel = () =>
            {
                if (_updating) return;
                int v;
                if (int.TryParse((capTb.Text ?? "").Trim(), out v))
                {
                    v = Math.Max(0, Math.Min(255, v));
                    capSl.Value = v;
                    capTb.Text = v.ToString();
                    OnRgbSlidersEdited();
                }
                else
                {
                    capTb.Text = ((int)Math.Round(capSl.Value)).ToString();
                }
            };
            tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) commitChannel(); };
            tb.LostFocus += (s, e) => commitChannel();
            return g;
        }

        private void OnRgbSlidersEdited()
        {
            var c = WpfColor.FromRgb((byte)Math.Round(_rSlider.Value), (byte)Math.Round(_gSlider.Value), (byte)Math.Round(_bSlider.Value));
            RgbToHsv(c, out _hue, out _sat, out _val);
            RenderSpectrumBitmap();
            SyncControlsFromColor(c, true);
        }

        private void ApplyHexText()
        {
            if (_updating) return;
            WpfColor parsed;
            if (NeonPreset.TryParseHexColor(_hexBox.Text, out parsed))
            {
                RgbToHsv(parsed, out _hue, out _sat, out _val);
                RenderSpectrumBitmap();
                SyncControlsFromColor(parsed, true);
            }
            else
            {
                _hexBox.Text = SelectedHex;
            }
        }

        private void PickFromMapPoint(WpfPoint p)
        {
            double nx = Math.Max(0.0, Math.Min(1.0, p.X / MapW));
            double ny = Math.Max(0.0, Math.Min(1.0, p.Y / MapH));
            _hue = nx * 360.0;
            _sat = 1.0 - ny;
            SyncControlsFromColor(AuraColorMath.FromHsv(_hue, _sat, _val), false);
        }

        private void SyncControlsFromColor(WpfColor c, bool updateValSlider)
        {
            _updating = true;
            SelectedHex = NeonPreset.ToHex(c);

            if (updateValSlider) _valSlider.Value = Math.Max(8, Math.Round(_val * 100.0));
            _rSlider.Value = c.R; _rBox.Text = c.R.ToString();
            _gSlider.Value = c.G; _gBox.Text = c.G.ToString();
            _bSlider.Value = c.B; _bBox.Text = c.B.ToString();
            _hexBox.Text = SelectedHex;

            _previewOrb.Background = new SolidColorBrush(c);
            _previewGlow.Color = c;

            Canvas.SetLeft(_crosshair, (_hue / 360.0) * MapW - 7.0);
            Canvas.SetTop(_crosshair, (1.0 - _sat) * MapH - 7.0);
            _updating = false;
        }

        private void RenderSpectrumBitmap()
        {
            int stride = MapW * 4;
            byte[] pixels = new byte[MapH * stride];
            double v = Math.Max(0.08, _val);

            for (int y = 0; y < MapH; y++)
            {
                double s = 1.0 - (y / (double)(MapH - 1));
                int rowOff = y * stride;
                for (int x = 0; x < MapW; x++)
                {
                    double h = (x / (double)(MapW - 1)) * 359.9;
                    WpfColor c = AuraColorMath.FromHsv(h, s, v);
                    int idx = rowOff + x * 4;
                    pixels[idx + 0] = c.B;
                    pixels[idx + 1] = c.G;
                    pixels[idx + 2] = c.R;
                    pixels[idx + 3] = 255;
                }
            }
            _spectrumBmp.WritePixels(new Int32Rect(0, 0, MapW, MapH), pixels, stride, 0);
        }

        private static void RgbToHsv(WpfColor c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double d = max - min;
            v = max;
            s = max <= 0.0001 ? 0.0 : (d / max);

            if (d <= 0.0001) h = 0.0;
            else if (max == r) h = 60.0 * (((g - b) / d) % 6.0);
            else if (max == g) h = 60.0 * (((b - r) / d) + 2.0);
            else h = 60.0 * (((r - g) / d) + 4.0);

            if (h < 0.0) h += 360.0;
        }
    }
}
