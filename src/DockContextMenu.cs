using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;

namespace DockApp
{
    internal class StudioMenuEntry
    {
        public bool IsSeparator;
        public string Text;
        public bool IsBold;
        public bool IsChecked;
        public bool IsCheckable;
        public bool CloseOnClick;
        public Action OnClick;
        public List<StudioMenuEntry> Children;

        public static StudioMenuEntry Separator()
        {
            return new StudioMenuEntry { IsSeparator = true };
        }
    }

    // Custom dark Studio Context Menu with built-in 380ms hover-intent delay so submenus
    // NEVER close prematurely when moving diagonally (even when Windows MenuShowDelay = 0!).
    internal class StudioContextMenu
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private Window _mainWin;
        private Window _subWin;
        private StudioMenuEntry _activeSubEntry;
        private StudioMenuEntry _pendingHoverEntry;
        private Border _pendingHoverRow;
        private readonly DispatcherTimer _hoverIntentTimer;
        private readonly DispatcherTimer _closeCheckTimer;
        private bool _closed = false;
        internal bool IsOpen { get { return !_closed && _mainWin != null; } }
        private double _dpiX = 1.0;
        private double _dpiY = 1.0;
        private Rect _workAreaDip;

        private static readonly SolidColorBrush BgMenu = Freeze(24, 25, 29);
        private static readonly SolidColorBrush BgHover = Freeze(41, 44, 51);
        private static readonly SolidColorBrush BdMenu = Freeze(46, 50, 58);
        private static readonly SolidColorBrush Accent = Freeze(245, 158, 11);
        private static readonly SolidColorBrush FgMain = Freeze(244, 244, 246);
        private static readonly SolidColorBrush FgMuted = Freeze(161, 161, 170);
        private static readonly SolidColorBrush SepBrush = Freeze(42, 45, 52);

        private static SolidColorBrush Freeze(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        public StudioContextMenu()
        {
            _hoverIntentTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
            _hoverIntentTimer.Tick += (s, e) =>
            {
                _hoverIntentTimer.Stop();
                if (_closed) return;
                if (_pendingHoverEntry != null && _pendingHoverEntry.Children != null && _pendingHoverRow != null)
                {
                    OpenSubmenu(_pendingHoverEntry, _pendingHoverRow);
                }
                else if (_pendingHoverEntry != null && _pendingHoverEntry.Children == null)
                {
                    CloseSubmenu();
                }
            };

            _closeCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            _closeCheckTimer.Tick += (s, e) =>
            {
                _closeCheckTimer.Stop();
                if (_closed) return;
                bool mainAct = _mainWin != null && _mainWin.IsActive;
                bool subAct = _subWin != null && _subWin.IsActive;
                if (!mainAct && !subAct)
                {
                    CloseAll();
                }
            };
        }

        public void ShowAtCursor(Window owner, List<StudioMenuEntry> entries)
        {
            var source = PresentationSource.FromVisual(owner);
            if (source != null && source.CompositionTarget != null)
            {
                _dpiX = source.CompositionTarget.TransformToDevice.M11;
                _dpiY = source.CompositionTarget.TransformToDevice.M22;
            }

            POINT pt;
            GetCursorPos(out pt);
            var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
            _workAreaDip = new Rect(
                screen.WorkingArea.Left / _dpiX,
                screen.WorkingArea.Top / _dpiY,
                screen.WorkingArea.Width / _dpiX,
                screen.WorkingArea.Height / _dpiY);

            _mainWin = CreatePopupWindow(entries, false);
            _mainWin.Show();
            _mainWin.UpdateLayout();

            double mx = pt.X / _dpiX;
            double my = pt.Y / _dpiY;
            double w = _mainWin.ActualWidth;
            double h = _mainWin.ActualHeight;

            if (mx + w > _workAreaDip.Right - 4) mx = Math.Max(_workAreaDip.Left + 4, mx - w);
            if (my + h > _workAreaDip.Bottom - 4) my = Math.Max(_workAreaDip.Top + 4, _workAreaDip.Bottom - h - 4);
            if (mx < _workAreaDip.Left + 4) mx = _workAreaDip.Left + 4;
            if (my < _workAreaDip.Top + 4) my = _workAreaDip.Top + 4;

            _mainWin.Left = mx;
            _mainWin.Top = my;
            _mainWin.Activate();
        }

        // Used by automated smoke test to verify all submenus open & close cleanly without exceptions
        public void SmokeTestAllSubmenus(List<StudioMenuEntry> entries)
        {
            foreach (var ent in entries)
            {
                if (ent.Children != null && ent.Children.Count > 0)
                {
                    OpenSubmenu(ent, null);
                }
            }
            CloseAll();
        }

        private Window CreatePopupWindow(List<StudioMenuEntry> entries, bool isSubmenu)
        {
            var win = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = WpfBrushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                FontFamily = new FontFamily("Segoe UI"),
                UseLayoutRounding = true
            };

            var stack = new StackPanel { Orientation = Orientation.Vertical };
            var checkIcons = new List<Tuple<StudioMenuEntry, TextBlock>>();

            foreach (var entry in entries)
            {
                if (entry.IsSeparator)
                {
                    stack.Children.Add(new Border
                    {
                        Height = 1,
                        Background = SepBrush,
                        Margin = new Thickness(8, 5, 8, 5)
                    });
                    continue;
                }

                var capEntry = entry;
                bool hasChildren = capEntry.Children != null && capEntry.Children.Count > 0;

                var rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var chkTxt = new TextBlock
                {
                    Text = capEntry.IsChecked ? "✓" : "",
                    FontSize = 12,
                    FontWeight = FontWeights.ExtraBold,
                    Foreground = Accent,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (capEntry.IsCheckable) checkIcons.Add(Tuple.Create(capEntry, chkTxt));
                Grid.SetColumn(chkTxt, 0);
                rowGrid.Children.Add(chkTxt);

                var labelTxt = new TextBlock
                {
                    Text = capEntry.Text,
                    FontSize = 12.5,
                    FontWeight = capEntry.IsBold ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = FgMain,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 14, 0)
                };
                Grid.SetColumn(labelTxt, 1);
                rowGrid.Children.Add(labelTxt);

                if (hasChildren)
                {
                    var arrow = new TextBlock
                    {
                        Text = "▸",
                        FontSize = 11,
                        Foreground = FgMuted,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 2, 0)
                    };
                    Grid.SetColumn(arrow, 2);
                    rowGrid.Children.Add(arrow);
                }

                var rowBd = new Border
                {
                    Background = WpfBrushes.Transparent,
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(6, 6, 8, 6),
                    Cursor = Cursors.Hand,
                    Child = rowGrid
                };

                rowBd.MouseEnter += (s, e) =>
                {
                    rowBd.Background = BgHover;
                    if (isSubmenu)
                    {
                        // Cursor safely arrived inside the submenu — cancel any pending close/switch!
                        _hoverIntentTimer.Stop();
                    }
                    else
                    {
                        _pendingHoverEntry = capEntry;
                        _pendingHoverRow = rowBd;
                        if (_subWin == null && hasChildren)
                        {
                            // No submenu open yet -> open promptly (90ms)
                            _hoverIntentTimer.Interval = TimeSpan.FromMilliseconds(90);
                            _hoverIntentTimer.Stop();
                            _hoverIntentTimer.Start();
                        }
                        else if (_subWin != null && !ReferenceEquals(_activeSubEntry, capEntry))
                        {
                            // A submenu IS open -> generous 420ms safe grace delay so diagonal mouse movement NEVER closes it!
                            _hoverIntentTimer.Interval = TimeSpan.FromMilliseconds(420);
                            _hoverIntentTimer.Stop();
                            _hoverIntentTimer.Start();
                        }
                        else if (ReferenceEquals(_activeSubEntry, capEntry))
                        {
                            _hoverIntentTimer.Stop();
                        }
                    }
                };
                rowBd.MouseLeave += (s, e) =>
                {
                    rowBd.Background = WpfBrushes.Transparent;
                };
                rowBd.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
                rowBd.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    if (hasChildren)
                    {
                        _hoverIntentTimer.Stop();
                        OpenSubmenu(capEntry, rowBd);
                        return;
                    }

                    if (capEntry.CloseOnClick)
                    {
                        var action = capEntry.OnClick;
                        CloseAll();
                        if (action != null)
                        {
                            Application.Current.Dispatcher.BeginInvoke(
                                System.Windows.Threading.DispatcherPriority.Background,
                                new Action(() => { try { action(); } catch { } }));
                        }
                    }
                    else
                    {
                        if (capEntry.OnClick != null) capEntry.OnClick();
                        // Refresh checkmarks live inside the open submenu!
                        foreach (var pair in checkIcons)
                            pair.Item2.Text = pair.Item1.IsChecked ? "✓" : "";
                    }
                };

                stack.Children.Add(rowBd);
            }

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(320, _workAreaDip.Height - 28),
                Content = stack
            };

            var shell = new Border
            {
                Margin = new Thickness(8),
                Background = BgMenu,
                BorderBrush = BdMenu,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6),
                MinWidth = isSubmenu ? 215 : 230,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 4, Opacity = 0.62 },
                Child = scroll
            };

            if (isSubmenu)
            {
                shell.MouseEnter += (s, e) => { _hoverIntentTimer.Stop(); };
            }

            win.Content = shell;
            win.KeyDown += (s, e) => { if (e.Key == Key.Escape) CloseAll(); };
            win.Deactivated += (s, e) =>
            {
                if (!_closed)
                {
                    _closeCheckTimer.Stop();
                    _closeCheckTimer.Start();
                }
            };
            return win;
        }

        private void OpenSubmenu(StudioMenuEntry entry, Border anchorRow)
        {
            if (_closed || entry == null || entry.Children == null) return;
            CloseSubmenu();

            _activeSubEntry = entry;
            _subWin = CreatePopupWindow(entry.Children, true);
            _subWin.Show();
            _subWin.UpdateLayout();

            if (_mainWin == null) return;

            double subW = _subWin.ActualWidth;
            double subH = _subWin.ActualHeight;
            double mainLeft = _mainWin.Left;
            double mainRight = _mainWin.Left + _mainWin.ActualWidth;
            double rowTopDip = _mainWin.Top;

            if (anchorRow != null)
            {
                try
                {
                    var pt = anchorRow.PointToScreen(new System.Windows.Point(0, 0));
                    rowTopDip = (pt.Y / _dpiY) - 14.0;
                }
                catch { }
            }

            // Place flush with 12px overlap across transparent shadow margin so there is ZERO dead gap!
            double leftPos;
            if (mainRight + subW - 14 <= _workAreaDip.Right)
                leftPos = mainRight - 14;
            else
                leftPos = Math.Max(_workAreaDip.Left + 2, mainLeft - subW + 14);

            double topPos = rowTopDip;
            if (topPos + subH > _workAreaDip.Bottom - 4)
                topPos = Math.Max(_workAreaDip.Top + 4, _workAreaDip.Bottom - subH - 4);
            if (topPos < _workAreaDip.Top + 4)
                topPos = _workAreaDip.Top + 4;

            _subWin.Left = leftPos;
            _subWin.Top = topPos;
        }

        private void CloseSubmenu()
        {
            _activeSubEntry = null;
            if (_subWin != null)
            {
                try { _subWin.Close(); } catch { }
                _subWin = null;
            }
        }

        public void CloseAll()
        {
            if (_closed) return;
            _closed = true;
            _hoverIntentTimer.Stop();
            _closeCheckTimer.Stop();
            CloseSubmenu();
            if (_mainWin != null)
            {
                try { _mainWin.Close(); } catch { }
                _mainWin = null;
            }
        }
    }
}
