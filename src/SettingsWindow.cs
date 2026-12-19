using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfPoint = System.Windows.Point;
using WpfPath = System.Windows.Shapes.Path;

namespace DockApp
{
    public class SettingsWindow : Window
    {
        private readonly DockManager _manager;
        private string _selectedId;
        private int _activeTab = 0;
        private bool _loading = false;

        // Top & Sidebar controls
        private TextBlock _headerActiveDockBadge;
        private WrapPanel _dockCardsPanel;
        private TextBlock _pageTitle;
        private readonly string[] PageTitles = { Localization.Text("Görünüm"), Localization.Text("Kasa ışığı"), Localization.Text("Simge kenarı"), Localization.Text("Boyut ve çark"), Localization.Text("Kısayollar"), Localization.Text("Sistem") };
        internal string SelectedDockId { get { return _selectedId; } }
        internal int ActiveTab { get { return _activeTab; } }

        // Tab buttons & tab content panels
        private readonly List<Border> _tabButtons = new List<Border>();
        private readonly List<TextBlock> _tabLabels = new List<TextBlock>();
        private readonly List<UIElement> _tabPages = new List<UIElement>();

        private Border _preview;
        private TextBlock _previewStatus;
        private TextBlock _previewTitle;
        private Button _showDockAction;
        private CheckBox _gameModeToggle;
        private TextBlock _gameModeStatus;
        private Button _saveRetry;
        private DockWindow _previewDock;

        // Tab 0: Frame Shapes, Icon Shape/Surface & Themes
        private ChoiceField _frameChoice;
        private ChoiceField _themeChoice;
        private ChoiceField _shapeChoice;
        private ChoiceField _labelChoice;
        private ChoiceField _backdropChoice;
        private ChoiceField _shellFillChoice;
        private TextBlock _shellAnimSectionValue, _shellAnimHeaderDetail;
        private Button _shellAnimHeader;
        private Border _shellAnimHeaderThumb, _shellAnimGalleryHost, _shellAnimOptionsCard, _shellAnimSwatchHost;
        private System.Windows.Shapes.Path _shellAnimChevron;
        private string _shellAnimThumbSig;
        private System.Windows.Controls.Primitives.UniformGrid _shellAnimGallery;
        private readonly Dictionary<string, Border> _shellAnimCards = new Dictionary<string, Border>();
        private string _shellAnimGallerySig;
        private StackPanel _shellAnimSettings;
        private Slider _shellAnimSpeedSlider, _shellAnimBrightSlider, _shellAnimAmountSlider;
        private TextBox _shellAnimSpeedVal, _shellAnimBrightVal, _shellAnimAmountVal;
        private PillSwitch _shellAnimReverseSwitch;
        private Border _shellAnimColorPanel;
        private WrapPanel _shellAnimColorChips;
        private TextBlock _shellAnimColorCount;
        private Button _shellAnimAddColor, _shellAnimRemoveColor;
        private int _shellAnimColorIndex;
        private bool _applyFullThemeHarmony = true;
        private PillSwitch _themeHarmonySwitch;

        // Tab 1: Effects, Reactive Lighting, Neon, Dimensions
        private ChoiceField _effectChoice;
        private ChoiceField _auraChoice;
        private StackPanel _auraActiveControlsPanel;
        private Border _auraColorSequencerPanel;
        private TextBlock _auraStopCountBadgeTxt;
        private Button _addAuraStopBtn;
        private Button _removeAuraStopBtn;
        private Border _auraGradientPreviewBar;
        private WrapPanel _auraStopChipsPanel;
        private TextBlock _auraEditingSlotLabel;
        private int _activeAuraSlotIndex = 0;
        private readonly List<Border> _auraSlotPaletteSwatches = new List<Border>();
        private Border _customRgbChipAura;
        private TextBlock _customRgbTxtAura;
        private Border _customRgbChipNeon;
        private TextBlock _customRgbTxtNeon;
        private Border _neonCard;
        private ChoiceField _rimChoice;
        private Border _iconRimColorSequencerPanel;
        private TextBlock _iconRimStopCountBadgeTxt;
        private Button _addIconRimStopBtn;
        private Button _removeIconRimStopBtn;
        private Border _iconRimGradientPreviewBar;
        private WrapPanel _iconRimStopChipsPanel;
        private TextBlock _iconRimEditingSlotLabel;
        private int _activeIconRimSlotIndex = 0;
        private Border _customRgbChipInd;
        private TextBlock _customRgbTxtInd;
        private WrapPanel _indSwatchWrap;
        private PillSwitch _auraFrameSwitch;
        private PillSwitch _auraIconsSwitch;
        private Slider _auraSpeedSlider;
        private TextBox _auraSpeedVal;
        private Slider _auraGlowSlider;
        private TextBox _auraGlowVal;
        private Slider _rimGlowSlider;
        private TextBox _rimGlowVal;
        private readonly List<Border> _neonSwatches = new List<Border>();
        private PillSwitch _indColorSwitch;
        private readonly List<Border> _indSwatches = new List<Border>();
        private Slider _lengthSlider;
        private TextBox _lengthVal;
        private Slider _iconSlider;
        private TextBox _iconVal;
        private Slider _opacitySlider;
        private TextBox _opacityVal;

        // Tab 2: Shortcuts Manager
        private StackPanel _shortcutRowsPanel;
        private int _selectedShortcutIndex = -1;

        // Tab 3: Layout & System
        private TextBox _titleBox;
        private Border _vertCard;
        private Border _horizCard;
        private PillSwitch _visibleSwitch;
        private PillSwitch _topmostSwitch;
        private PillSwitch _edgeSnapSwitch;
        private PillSwitch _lockedSwitch;
        private PillSwitch _showTitleSwitch;
        private PillSwitch _showIndicatorSwitch;
        private PillSwitch _runningDotsSwitch;
        private PillSwitch _nightDimSwitch;
        private PillSwitch _autoHideSwitch;
        private PillSwitch _windowPreviewSwitch;
        private PillSwitch _launchSoundSwitch;
        private PillSwitch _startupSwitch;
        private PillSwitch _listenerStartupSwitch;

        private static readonly SolidColorBrush BgDeep = FrozenBrush(27, 31, 36);
        private static readonly SolidColorBrush BgSidebar = FrozenBrush(22, 25, 30);
        private static readonly SolidColorBrush BgSurface = FrozenBrush(33, 38, 45);
        private static readonly SolidColorBrush BgCard = FrozenBrush(36, 42, 49);
        private static readonly SolidColorBrush BgCardHov = FrozenBrush(45, 52, 61);
        private static readonly SolidColorBrush BgCardSel = FrozenBrush(53, 43, 69);
        private static readonly SolidColorBrush BdSubtle = FrozenBrush(57, 65, 75);
        private static readonly SolidColorBrush BdActive = FrozenBrush(167, 137, 208);
        private static readonly SolidColorBrush Accent = FrozenBrush(210, 179, 255);
        private static readonly SolidColorBrush AccentBtn = Accent;
        private static readonly SolidColorBrush DangerBtn = FrozenBrush(168, 49, 49);
        private static readonly SolidColorBrush FgPrimary = FrozenBrush(240, 243, 247);
        private static readonly SolidColorBrush FgSecondary = FrozenBrush(181, 190, 200);
        private static readonly SolidColorBrush FgDim = FrozenBrush(153, 165, 179);
        private static readonly SolidColorBrush FgOnAccent = FrozenBrush(25, 19, 36);

        private static string CleanUiText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (char.IsSurrogate(ch)) continue;
                if ((ch >= 0x2600 && ch <= 0x27BF) || ch == 0xFE0F || ch == 0x20E3 || ch == 0x23FB) continue;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(WpfColor.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        public SettingsWindow(DockManager manager, string initialDockId)
        {
            _manager = manager;
            _selectedId = initialDockId;
            SmoothScroll.Register();

            Title = Localization.Text("Docklet Stüdyo");
            Width = 1220;
            Height = 770;
            SourceInitialized += (sender, args) =>
            {
                var source = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(this);
                var area = System.Windows.Forms.Screen.FromHandle(source.Handle).WorkingArea;
                var toDips = source.CompositionTarget.TransformFromDevice;
                FitToWorkArea(area.Width * toDips.M11, area.Height * toDips.M22);
            };
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = WpfBrushes.Transparent;
            // Resize from any edge instead of a visible corner grip. The window has a 12 px transparent margin
            // that does not take mouse input, so the resize band reaches 6 px into the visible frame.
            ResizeMode = ResizeMode.CanResize;
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 0, GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0),
                ResizeBorderThickness = new Thickness(18), UseAeroCaptionButtons = false
            });
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            var winIco = NativeIcons.LoadAppWindowIcon();
            if (winIco != null) Icon = winIco;

            InstallSlimScrollBarResources();
            BuildStudioUi();
            RefreshAll(initialDockId);
        }

        private void FitToWorkArea(double width, double height)
        {
            MinWidth = Math.Min(740, width);
            MinHeight = Math.Min(460, height);
            Width = Math.Min(1220, width);
            Height = Math.Min(770, height);
        }

        // Replaces fat classic grey Win32 scrollbars with a sleek 6px dark studio scrollbar!
        private void InstallSlimScrollBarResources()
        {
            const string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='{x:Type ScrollBar}'>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='{x:Type ScrollBar}'>
          <Border Background='Transparent' Width='6' Margin='2,2,0,2'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='{x:Type Thumb}'>
                      <Border Background='#525252' CornerRadius='3'/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
            var dict = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
            Resources.MergedDictionaries.Add(dict);
        }

        private void BuildStudioUi()
        {
            var outerShadowShell = new Border
            {
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(10),
                Background = BgDeep,
                BorderBrush = FrozenBrush(66, 66, 66),
                BorderThickness = new Thickness(1)
            };

            var mainRows = new Grid();
            mainRows.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            mainRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 1. NATIVE FLUENT TITLEBAR
            var titleBar = BuildCustomTitleBar();
            Grid.SetRow(titleBar, 0);
            mainRows.Children.Add(titleBar);

            mainRows.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var editor = new Grid();
            var railColumn = new ColumnDefinition { Width = new GridLength(212) };
            editor.ColumnDefinitions.Add(railColumn);
            editor.SizeChanged += (sender, args) =>
            {
                railColumn.Width = new GridLength(Math.Max(142, Math.Min(212, args.NewSize.Width - 724)));
            };
            editor.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var rail = new DockPanel { Background = BgSidebar, LastChildFill = true };
            var search = BuildSettingSearch();
            DockPanel.SetDock(search, Dock.Top);
            rail.Children.Add(search);
            var navigation = BuildSectionNavigation();
            DockPanel.SetDock(navigation, Dock.Top);
            rail.Children.Add(navigation);
            DockPanel.SetDock(_searchResults, Dock.Top);
            rail.Children.Add(_searchResults);
            rail.Children.Add(new Border { BorderThickness = new Thickness(0, 0, 1, 0), BorderBrush = BdSubtle });
            editor.Children.Add(rail);
            var workspace = BuildRightWorkspace();
            Grid.SetColumn(workspace, 1);
            editor.Children.Add(workspace);
            Grid.SetRow(editor, 2);
            mainRows.Children.Add(editor);

            var profiles = BuildProfileBar();
            Grid.SetRow(profiles, 1);
            mainRows.Children.Add(profiles);

            mainRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _saveRetry = MakeToolbarBtn(Localization.Text("Kaydedilemedi · Tekrar dene"), false, _manager.SaveAll);
            Grid.SetRow(_saveRetry, 4);
            mainRows.Children.Add(_saveRetry);
            UpdateSaveStatus();

            Closed += (sender, args) =>
            {
                if (_previewDock != null) _previewDock.ClearStudioPointer();
                _preview.Background = null;
            };

            outerShadowShell.Child = mainRows;
            Content = outerShadowShell;
        }

        private Border BuildCustomTitleBar()
        {
            var bar = new Border
            {
                Background = BgSidebar,
                CornerRadius = new CornerRadius(9, 9, 0, 0),
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 0, 6, 0)
            };
            bar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
                }
                else if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = Localization.Text("Docklet Stüdyo"), FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center
            };
            g.Children.Add(title);

            var winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            winBtns.Children.Add(MakeWinControlBtn("—", false, () => WindowState = WindowState.Minimized));
            winBtns.Children.Add(MakeWinControlBtn("▢", false, () => WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized));
            winBtns.Children.Add(MakeWinControlBtn("✕", true, () => Close()));
            Grid.SetColumn(winBtns, 2);
            g.Children.Add(winBtns);

            bar.Child = g;
            return bar;
        }

        private Border BuildProfileBar()
        {
            var bar = new Border
            {
                Background = BgSurface, BorderBrush = BdSubtle, BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(16, 6, 14, 6)
            };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _dockCardsPanel = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(_dockCardsPanel, Localization.Text("Dock profilleri"));
            var scroll = new ScrollViewer
            {
                Content = _dockCardsPanel, MaxHeight = 92, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            row.Children.Add(scroll);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(actions, 1);
            row.Children.Add(actions);
            // Apps are added from the Shortcuts page; the header keeps one clear primary action: a new dock.
            var addDockBtn = MakeToolbarBtn(Localization.Text("+ Yeni Dock"), true, () =>
            {
                string id = _manager.CreateNewDockPrompt();
                if (id != null) RefreshAll(id);
            });
            addDockBtn.Margin = new Thickness(0, 0, 4, 0);
            addDockBtn.Padding = new Thickness(11, 4, 11, 4);
            addDockBtn.Tag = new CornerRadius(12);
            addDockBtn.VerticalAlignment = VerticalAlignment.Center;
            addDockBtn.ToolTip = Localization.Text("Yeni Dock Oluştur");
            // Shown only while a newer release is waiting; opens the same update window.
            var updateBtn = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(60, 74, 222, 128)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(74, 222, 128)), BorderThickness = new Thickness(1.2),
                Child = new TextBlock { Text = "\u2B07", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(134, 239, 172)),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            updateBtn.MouseLeftButtonUp += (s, e) => Updater.ShowAvailable();
            Action syncUpdate = () =>
            {
                var r = Updater.Available;
                updateBtn.Visibility = r != null ? Visibility.Visible : Visibility.Collapsed;
                if (r != null) updateBtn.ToolTip = string.Format(Localization.Text("Güncelleme mevcut: Docklet {0}"), r.Version.ToString(3));
            };
            syncUpdate();
            Updater.AvailableChanged += syncUpdate;
            Closed += (s, e) => Updater.AvailableChanged -= syncUpdate;
            _updateBadge = updateBtn;
            actions.Children.Add(updateBtn);
            actions.Children.Add(addDockBtn);

            var delDockBtn = new Border
            {
                Background = WpfBrushes.Transparent,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(2, 0, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = Localization.Text("Seçili Dock'u Sil"),
                Child = new TextBlock { Text = Localization.Text("Sil"), FontSize = 11.5, Foreground = FgDim }
            };
            delDockBtn.MouseEnter += (s, e) => delDockBtn.Background = BgCardHov;
            delDockBtn.MouseLeave += (s, e) => delDockBtn.Background = WpfBrushes.Transparent;
            delDockBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            delDockBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                var p = SelectedProfile();
                if (p == null) return;
                if (_manager.Config.Docks.Count <= 1)
                {
                    MessageBox.Show(Localization.Text("En az 1 dock kalmalıdır."), AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (MessageBox.Show("\"" + p.Title + Localization.Text("\" silinsin mi?\n(Orijinal kısayol dosyalarına dokunulmaz.)"), Localization.Text("Dock Sil"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    _manager.DeleteDock(p.Id);
                    RefreshAll(null);
                }
            };
            actions.Children.Add(delDockBtn);

            bar.Child = row;
            return bar;
        }

        private Border MakeWinControlBtn(string sym, bool isDanger, Action onClick)
        {
            var txt = new TextBlock { Text = sym, FontSize = 11, Foreground = FgSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var bd = new Border
            {
                Width = 38, Height = 30, CornerRadius = new CornerRadius(5),
                Background = WpfBrushes.Transparent, Margin = new Thickness(1, 0, 0, 0),
                Cursor = Cursors.Hand, Child = txt
            };
            bd.MouseEnter += (s, e) => { bd.Background = isDanger ? DangerBtn : BgCardHov; txt.Foreground = WpfBrushes.White; };
            bd.MouseLeave += (s, e) => { bd.Background = WpfBrushes.Transparent; txt.Foreground = FgSecondary; };
            bd.MouseLeftButtonDown += (s, e) => e.Handled = true;
            bd.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return bd;
        }

        /// <summary>Wide live preview banner: the real dock drawn over the desktop wallpaper.</summary>
        private Border BuildPreviewStage()
        {
            var surface = new Grid { ClipToBounds = true, Background = MakePreviewBackdrop() };
            var label = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(10), Padding = new Thickness(9, 3, 9, 4), CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(150, 12, 14, 18)), IsHitTestVisible = false
            };
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal };
            labelRow.Children.Add(new TextBlock { Text = Localization.Text("Canlı önizleme"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = WpfBrushes.White });
            _previewTitle = new TextBlock { FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), Margin = new Thickness(8, 0, 0, 0), MaxWidth = 180, TextTrimming = TextTrimming.CharacterEllipsis };
            labelRow.Children.Add(_previewTitle);
            label.Child = labelRow;
            _preview = new Border { Margin = new Thickness(28, 18, 28, 18), ToolTip = Localization.Text("Çerçeve ve tema ayarlarını aç") };
            _preview.MouseMove += (sender, args) =>
            {
                if (_previewDock != null)
                    _previewDock.SetStudioPointer(args.GetPosition(_preview), _preview.RenderSize, _previewShown);
            };
            _preview.MouseLeave += (sender, args) => { if (_previewDock != null) _previewDock.ClearStudioPointer(); };
            _preview.MouseLeftButtonUp += (sender, args) => SwitchTab(0);
            surface.Children.Add(_preview);
            var hidden = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _previewStatus = new TextBlock { Foreground = FgSecondary, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8), IsHitTestVisible = false };
            hidden.Children.Add(_previewStatus);
            _showDockAction = MakeToolbarBtn(Localization.Text("Dock’u göster"), false, () =>
            {
                var profile = SelectedProfile();
                if (profile != null) _manager.SetDockVisible(profile.Id, true);
            });
            _showDockAction.HorizontalAlignment = HorizontalAlignment.Center;
            hidden.Children.Add(_showDockAction);
            surface.Children.Add(hidden);
            surface.Children.Add(label);
            // The banner sits flush with the page; rounded corners need an explicit clip on the grid.
            var frame = new Border { Child = surface, Height = 196, ClipToBounds = true, Margin = new Thickness(20, 16, 20, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = BdSubtle };
            surface.SizeChanged += (s, e) => surface.Clip = new RectangleGeometry(new Rect(e.NewSize), 7, 7);
            return frame;
        }

        /// <summary>The user's wallpaper when available; a soft neutral gradient otherwise and in test runs.</summary>
        private static Brush MakePreviewBackdrop()
        {
            string wallpaper = ConfigStore.OverridePath == null ? SystemTheme.WallpaperPath() : null;
            if (wallpaper != null)
            {
                try
                {
                    var image = new System.Windows.Media.Imaging.BitmapImage();
                    image.BeginInit();
                    image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = 1280;
                    image.UriSource = new Uri(wallpaper, UriKind.Absolute);
                    image.EndInit();
                    image.Freeze();
                    var wb = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom };
                    wb.Freeze();
                    return wb;
                }
                catch (IOException) { }
                catch (NotSupportedException) { } // Unknown image format.
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
            }
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(38, 52, 92), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(86, 62, 120), 0.55));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(168, 96, 112), 1.0));
            brush.Freeze();
            return brush;
        }

        private VisualBrush _previewBrush;
        private Rect _previewShown = new Rect(0, 0, 1, 1);
        private Border _previewStage;
        private Grid _workspace;
        // Below this the icons in the preview become too small to judge, so long docks are cropped instead.
        private const double MinPreviewScale = 0.8;

        /// <summary>
        /// A horizontal dock previews in a wide banner above the settings; a vertical one in a tall column beside them,
        /// so it neither shrinks to nothing nor pushes the settings down.
        /// </summary>
        private void PlacePreviewStage(bool vertical)
        {
            if (_previewStage == null || _workspace == null) return;
            if (vertical)
            {
                Grid.SetRow(_previewStage, 1); Grid.SetRowSpan(_previewStage, 2);
                Grid.SetColumn(_previewStage, 1); Grid.SetColumnSpan(_previewStage, 1);
                _previewStage.Height = double.NaN;
                _previewStage.Width = Math.Max(150, Math.Min(240, _workspace.ActualWidth * 0.24));
                _previewStage.Margin = new Thickness(0, 16, 20, 14);
            }
            else
            {
                Grid.SetRow(_previewStage, 0); Grid.SetRowSpan(_previewStage, 1);
                Grid.SetColumn(_previewStage, 0); Grid.SetColumnSpan(_previewStage, 2);
                _previewStage.Width = double.NaN;
                double h = _workspace.ActualHeight;
                _previewStage.Height = h <= 0 ? 196 : Math.Max(118, Math.Min(196, h * 0.30));
                _previewStage.Margin = new Thickness(20, 16, 20, 0);
            }
            _preview.Margin = vertical ? new Thickness(14, 40, 14, 14) : new Thickness(28, 18, 28, 18);
        }

        internal bool PreviewIsColumnForTest { get { return _previewStage != null && Grid.GetColumn(_previewStage) == 1; } }

        private void OnPreviewSourceResized(object sender, SizeChangedEventArgs e) { UpdatePreviewCrop(); }

        /// <summary>Shows the whole dock when it fits at a readable size; otherwise its middle part at that size.</summary>
        private void UpdatePreviewCrop()
        {
            var shown = new Rect(0, 0, 1, 1);
            var shell = _previewDock == null ? null : _previewDock.StudioVisual as FrameworkElement;
            Size view = _preview.RenderSize;
            if (shell != null && shell.ActualWidth > 0 && shell.ActualHeight > 0 && view.Width > 0 && view.Height > 0)
            {
                double w = shell.ActualWidth, h = shell.ActualHeight;
                if (Math.Min(view.Width / w, view.Height / h) < MinPreviewScale)
                {
                    double fw = Math.Min(1.0, view.Width / MinPreviewScale / w);
                    double fh = Math.Min(1.0, view.Height / MinPreviewScale / h);
                    shown = new Rect((1 - fw) / 2.0, (1 - fh) / 2.0, fw, fh);
                }
            }
            _previewShown = shown;
            // Fade the cut ends so a cropped dock reads as continuing past the banner.
            if (shown.Height < 0.999 || shown.Width < 0.999)
            {
                bool vertical = shown.Height < 0.999;
                var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = vertical ? new Point(0, 1) : new Point(1, 0) };
                mask.GradientStops.Add(new GradientStop(Colors.Transparent, 0.0));
                mask.GradientStops.Add(new GradientStop(Colors.Black, 0.12));
                mask.GradientStops.Add(new GradientStop(Colors.Black, 0.88));
                mask.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
                mask.Freeze();
                _preview.OpacityMask = mask;
            }
            else _preview.OpacityMask = null;
            if (_previewBrush != null)
            {
                _previewBrush.ViewboxUnits = BrushMappingMode.RelativeToBoundingBox;
                _previewBrush.Viewbox = shown;
            }
        }

        internal Rect PreviewShownForTest { get { return _previewShown; } }

        private void RefreshStudioPreview(DockProfile profile)
        {
            if (profile == null) return;
            var dock = _manager.GetWindow(profile.Id);
            if (_previewDock != dock)
            {
                if (_previewDock != null)
                {
                    _previewDock.ClearStudioPointer();
                    var oldShell = _previewDock.StudioVisual as FrameworkElement;
                    if (oldShell != null) oldShell.SizeChanged -= OnPreviewSourceResized;
                }
                _previewDock = dock;
                _previewBrush = dock == null ? null : new VisualBrush(dock.StudioVisual) { Stretch = Stretch.Uniform };
                _preview.Background = _previewBrush;
                var shell = dock == null ? null : dock.StudioVisual as FrameworkElement;
                if (shell != null) shell.SizeChanged += OnPreviewSourceResized;
            }
            PlacePreviewStage(profile.IsVertical);
            UpdatePreviewCrop();
            _previewTitle.Text = profile.Title;
            _preview.Opacity = Math.Max(0.35, Math.Min(1.0, profile.OpacityPercent / 100.0));
            _preview.Visibility = profile.IsVisible && dock != null ? Visibility.Visible : Visibility.Hidden;
            _previewStatus.Text = !profile.IsVisible ? Localization.Text("Bu Dock gizli") : "";
            _showDockAction.Visibility = profile.IsVisible ? Visibility.Collapsed : Visibility.Visible;
        }

        private TextBox _searchBox;
        private readonly StackPanel _searchResults = new StackPanel { Margin = new Thickness(12, 0, 12, 8) };

        /// <summary>A box at the top of the side bar: typing shows the settings whose text matches, on any page.</summary>
        private UIElement BuildSettingSearch()
        {
            _searchBox = new TextBox
            {
                Background = BgCard, Foreground = FgPrimary, BorderBrush = BdSubtle, CaretBrush = FgPrimary,
                Padding = new Thickness(28, 6, 8, 6), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetName(_searchBox, Localization.Text("Ayar ara"));
            var hint = new TextBlock
            {
                Text = Localization.Text("Ayar ara"), Foreground = FgSecondary, FontSize = 13, IsHitTestVisible = false,
                Margin = new Thickness(29, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var glass = new TextBlock
            {
                Text = "\uE721", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, Foreground = Accent,
                IsHitTestVisible = false, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += (s, e) =>
            {
                hint.Visibility = _searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                ShowSearchResults(_searchBox.Text);
            };
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { _searchBox.Text = ""; e.Handled = true; }
                else if (e.Key == Key.Enter && _searchResults.Children.Count > 0)
                {
                    var first = _searchResults.Children[0] as Border;
                    if (first != null && first.Tag is Action) { ((Action)first.Tag)(); e.Handled = true; }
                }
            };
            var host = new Grid { Margin = new Thickness(12, 12, 12, 0) };
            host.Children.Add(_searchBox);
            host.Children.Add(glass);
            host.Children.Add(hint);
            return host;
        }

        /// <summary>Settings on every page whose text holds <paramref name="query"/>: (page, element, text).</summary>
        internal List<Tuple<int, FrameworkElement, string>> FindSettings(string query)
        {
            var found = new List<Tuple<int, FrameworkElement, string>>();
            query = (query ?? "").Trim();
            if (query.Length < 2) return found;
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            for (int page = 0; page < _tabPages.Count; page++)
            {
                var stack = new Stack<object>();
                stack.Push(_tabPages[page]);
                while (stack.Count > 0)
                {
                    var node = stack.Pop();
                    var tb = node as TextBlock;
                    if (tb != null && !string.IsNullOrWhiteSpace(tb.Text) && tb.Text.Length <= 80
                        && culture.CompareInfo.IndexOf(tb.Text, query, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0
                        && seen.Add(tb.Text.Trim()))
                        found.Add(Tuple.Create(page, (FrameworkElement)tb, tb.Text.Trim()));
                    var dep = node as DependencyObject;
                    if (dep == null) continue;
                    var children = LogicalTreeHelper.GetChildren(dep).Cast<object>().ToList();
                    for (int i = children.Count - 1; i >= 0; i--) stack.Push(children[i]);
                }
            }
            return found;
        }

        private void ShowSearchResults(string query)
        {
            _searchResults.Children.Clear();
            var found = FindSettings(query);
            if ((query ?? "").Trim().Length >= 2 && found.Count == 0)
                _searchResults.Children.Add(new TextBlock { Text = Localization.Text("Sonuç yok"), Foreground = FgSecondary, FontSize = 12, Margin = new Thickness(4, 8, 0, 0) });
            foreach (var hit in found.Take(12))
            {
                var h = hit;
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = h.Item3, Foreground = FgPrimary, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock { Text = PageTitles[h.Item1], Foreground = FgSecondary, FontSize = 11 });
                Action go = () => GoToSetting(h.Item1, h.Item2);
                var row = new Border { Child = text, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 2, 0, 0), CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand, Background = WpfBrushes.Transparent, Tag = go };
                row.MouseEnter += (s, e) => row.Background = BgCard;
                row.MouseLeave += (s, e) => row.Background = WpfBrushes.Transparent;
                row.MouseLeftButtonUp += (s, e) => go();
                _searchResults.Children.Add(row);
            }
        }

        /// <summary>Opens the page, scrolls the setting into view and makes it glow for a moment.</summary>
        internal void GoToSetting(int page, FrameworkElement target)
        {
            SwitchTab(page);
            UpdateLayout();
            // A choice inside a closed list is not on screen; point at the nearest part that is.
            FrameworkElement shown = target;
            while (shown != null && !shown.IsVisible) shown = (LogicalTreeHelper.GetParent(shown) ?? VisualTreeHelper.GetParent(shown)) as FrameworkElement;
            if (shown == null) return;
            shown.BringIntoView();
            var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = ((SolidColorBrush)Accent).Color, BlurRadius = 18, ShadowDepth = 0, Opacity = 1 };
            var old = shown.Effect;
            shown.Effect = glow;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromSeconds(1.6)) { BeginTime = TimeSpan.FromSeconds(0.4) };
            anim.Completed += (s, e) => { if (shown.Effect == glow) shown.Effect = old; };
            glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, anim);
        }

        internal int SearchResultCountForTest(string query)
        {
            _searchBox.Text = query;
            return _searchResults.Children.OfType<Border>().Count();
        }

        private StackPanel BuildSectionNavigation()
        {
            var tabs = new StackPanel { Margin = new Thickness(12, 12, 12, 4) };
            string[] glyphs = { "\uE790", "\uE706", null, "\uE740", "\uE8A7", "\uE713" };
            for (int i = 0; i < PageTitles.Length; i++)
            {
                int index = i;
                var label = new TextBlock { Text = PageTitles[i], FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                if (i == 2)
                {
                    row.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(4),
                        BorderBrush = Accent, BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 0, 16, 0),
                        VerticalAlignment = VerticalAlignment.Center });
                }
                else
                {
                    row.Children.Add(new TextBlock { Text = glyphs[i], FontFamily = new FontFamily("Segoe MDL2 Assets"),
                        FontSize = 15, Width = 30, Foreground = Accent, VerticalAlignment = VerticalAlignment.Center });
                }
                row.Children.Add(label);
                var tab = new Border { Child = row, Padding = new Thickness(10, 6, 8, 6), Margin = new Thickness(0, 1, 0, 1),
                    BorderThickness = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand };
                tab.MouseLeftButtonUp += (sender, args) => SwitchTab(index);
                tab.Focusable = true;
                tab.KeyDown += (sender, args) =>
                {
                    if (args.Key == Key.Enter || args.Key == Key.Space) { SwitchTab(index); args.Handled = true; }
                };
                System.Windows.Automation.AutomationProperties.SetName(tab, PageTitles[i]);
                tabs.Children.Add(tab);
                _tabButtons.Add(tab);
                _tabLabels.Add(label);
            }
            return tabs;
        }

        private Grid BuildRightWorkspace()
        {
            var ws = new Grid { Background = BgDeep };
            ws.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ws.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            ws.RowDefinitions.Insert(0, new RowDefinition { Height = GridLength.Auto });
            ws.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ws.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var stage = BuildPreviewStage();
            ws.Children.Add(stage);
            _previewStage = stage;
            _workspace = ws;
            PlacePreviewStage(false);
            ws.SizeChanged += (s, e) =>
            {
                var p = SelectedProfile();
                PlacePreviewStage(p != null && p.IsVertical);
            };
            _preview.SizeChanged += (s, e) => UpdatePreviewCrop();

            var heading = new Grid { Margin = new Thickness(20, 14, 20, 10) };
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pageTitle = new TextBlock { FontSize = 23, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary };
            heading.Children.Add(_pageTitle);
            _headerActiveDockBadge = new TextBlock
            {
                FontSize = 12, Foreground = FgSecondary, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 250
            };
            Grid.SetColumn(_headerActiveDockBadge, 1);
            heading.Children.Add(_headerActiveDockBadge);
            Grid.SetRow(heading, 1);
            ws.Children.Add(heading);

            var pagesHost = new Grid { Margin = new Thickness(16, 0, 12, 10) };
            Grid.SetRow(pagesHost, 2);
            _tabPages.Add(BuildTab0_ThemesAndFrames());
            _tabPages.Add(BuildTab1_AuraFrameRgb());
            _tabPages.Add(BuildTab2_IconLights());
            _tabPages.Add(BuildTab3_WheelAndSize());
            _tabPages.Add(BuildTab4_Shortcuts());
            _tabPages.Add(BuildTab5_LayoutAndSystem());

            for (int i = 0; i < _tabPages.Count; i++)
                pagesHost.Children.Add(_tabPages[i]);

            ws.Children.Add(pagesHost);
            SwitchTab(0);
            return ws;
        }

        internal void SwitchTab(int idx)
        {
            _activeTab = idx;
            _pageTitle.Text = PageTitles[idx];
            for (int i = 0; i < _tabPages.Count; i++)
            {
                bool active = (i == idx);
                _tabPages[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                _tabButtons[i].Background = active ? BgCardSel : WpfBrushes.Transparent;
                _tabButtons[i].BorderBrush = active ? BdActive : WpfBrushes.Transparent;
                _tabLabels[i].Foreground = active ? FgPrimary : FgSecondary;
                _tabLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        // ==================== TAB 0: 9 FRAME SHAPES + 16 THEMES ====================
        private UIElement BuildTab0_ThemesAndFrames()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            var stack = new StackPanel { Orientation = Orientation.Vertical };

            _frameChoice = new ChoiceField(Localization.Text("Çerçeve"), BuildMiniFrameIcon, FrameStylePreset.All.Select(f => new Choice(f.Key, f.Title, f.Subtitle)),
                key => ApplyChoice(p => p.FrameStyle = key));
            _themeChoice = new ChoiceField(Localization.Text("Tema"), ThemeSample, ThemePalette.All.Select(t => new Choice(t.Key, CleanUiText(t.DisplayName), t.Tagline)), ApplyThemeKey);
            _shapeChoice = new ChoiceField(Localization.Text("Simge köşesi"), ShapeSample, new[] {
                new Choice("Auto", Localization.Text("Temaya göre")), new Choice("Sharp", Localization.Text("Keskin kare")),
                new Choice("Soft", Localization.Text("Hafif yuvarlak")), new Choice("Squircle", Localization.Text("Yumuşak kare")),
                new Choice("Pebble", Localization.Text("Çakıl taşı")), new Choice("Circle", Localization.Text("Yuvarlak"))
            }, key => ApplyChoice(p => p.IconShape = key));
            _labelChoice = new ChoiceField(Localization.Text("Simge adları"), LabelSample, new[] {
                new Choice("Off", Localization.Text("Kapalı"), Localization.Text("Ad hiç gösterilmez.")),
                new Choice("Hover", Localization.Text("Varsayılan"), Localization.Text("Fareyle üstüne gelince ad yanda çıkar.")),
                new Choice("Always", Localization.Text("Sürekli açık"), Localization.Text("Her simgenin altında adı yazar."))
            }, key => ApplyChoice(p => p.NameLabels = key == "Hover" ? null : key));
            _backdropChoice = new ChoiceField(Localization.Text("Simge arka planı"), SurfaceSample, new[] {
                new Choice("None", Localization.Text("Raf (kutusuz)")), new Choice("Auto", Localization.Text("Koyu")), new Choice("TintedGlass", Localization.Text("Tema renginde cam")), new Choice("Frosted", Localization.Text("Açık buzlu cam")), new Choice("Transparent", Localization.Text("Şeffaf")),
                new Choice("AccentFill", Localization.Text("Vurgu rengi")), new Choice("Outline", Localization.Text("Yalnız çizgi")), new Choice("Pearl", Localization.Text("İnci beyazı"))
            }, key => ApplyChoice(p => p.CardBackdropMode = key));

            _shellFillChoice = new ChoiceField(Localization.Text("Kasa arka planı"), ShellFillSample, new[] {
                new Choice("Theme", Localization.Text("Temaya göre")), new Choice("Transparent", Localization.Text("Tam şeffaf")),
                new Choice("Smoked", Localization.Text("Füme cam")), new Choice("Custom", Localization.Text("Özel renk")),
                new Choice("TwoTone", Localization.Text("İki renkli geçiş")), new Choice("Dotted", Localization.Text("İnce noktalar")),
                new Choice("Carbon", Localization.Text("Karbon fiber")), new Choice("Aurora", Localization.Text("Kuzey ışıkları")),
                new Choice("Frost", Localization.Text("Süt beyazı cam")), new Choice("Blueprint", Localization.Text("Mavi kareli")),
                new Choice("Wallpaper", Localization.Text("Duvar kağıdı tonu"), Localization.Text("Kasanın rengini masaüstü resminden alır; resim değişince kendiliğinden uyar."))
            }, key =>
            {
                var profile = SelectedProfile();
                if (profile == null) return;
                if (key == "TwoTone")
                {
                    string start = RgbPickerDialog.PickColor(this, Localization.Text("Başlangıç rengi"), NeonPreset.Get(profile.GradientStart).Primary);
                    if (string.IsNullOrEmpty(start)) return;
                    string end = RgbPickerDialog.PickColor(this, Localization.Text("Bitiş rengi"), NeonPreset.Get(profile.GradientEnd).Primary);
                    if (string.IsNullOrEmpty(end)) return;
                    ApplyChoice(p => { p.GradientStart = start; p.GradientEnd = end; p.ShellFillMode = key; });
                    return;
                }
                string color = profile.ShellFillColor;
                if (key == "Custom")
                {
                    color = RgbPickerDialog.PickColor(this, Localization.Text("Kasa arka planı"), NeonPreset.Get(color).Primary);
                    if (string.IsNullOrEmpty(color)) return;
                }
                ApplyChoice(p => { p.ShellFillMode = key; p.ShellFillColor = color; });
            });
            // Ready-made looks first: one click changes only the design, never the shortcuts or the dock's place.
            _designHost = new StackPanel();
            stack.Children.Add(_designHost);
            RebuildDesignChoice(false);
            stack.Children.Add(MakeCollapsibleSection(Localization.Text("Tema"), "ThemeGallery", BuildThemeGallery(), out _themeSectionValue));

            var harmony = new DockPanel { Margin = new Thickness(10, 2, 10, 12) };
            _themeHarmonySwitch = new PillSwitch(v => _applyFullThemeHarmony = v);
            _themeHarmonySwitch.SetChecked(true, true);
            DockPanel.SetDock(_themeHarmonySwitch.Root, Dock.Right);
            harmony.Children.Add(_themeHarmonySwitch.Root);
            harmony.Children.Add(new TextBlock { Text = Localization.Text("Temanın ışık renklerini de uygula"), Foreground = FgSecondary, VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(harmony);
            stack.Children.Add(_frameChoice.Root);
            stack.Children.Add(_shellFillChoice.Root);
            stack.Children.Add(BuildShellAnimPicker());
            stack.Children.Add(MakeSectionTitle(Localization.Text("Simge kutusu"), ""));
            stack.Children.Add(_shapeChoice.Root);
            stack.Children.Add(_labelChoice.Root);
            stack.Children.Add(_backdropChoice.Root);

            stack.Children.Add(new Border { Height = 14 });
            stack.Children.Add(MakeSectionTitle(Localization.Text("Tema dosyası"),
                Localization.Text("Bu Dock'un görünümünü paylaşılabilir bir dosyaya kaydet ya da başkasının temasını yükle. Kısayolların ve dosya yolların dosyaya girmez.")));
            var themeButtons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            themeButtons.Children.Add(MakeToolbarBtn(Localization.Text("Temayı dışa aktar"), false, ExportTheme));
            themeButtons.Children.Add(MakeToolbarBtn(Localization.Text("Tema yükle"), false, ImportTheme));
            stack.Children.Add(themeButtons);
            sv.Content = stack;
            return sv;
        }

        private void ApplyThemeKey(string key)
        {
            ApplyChange(p =>
            {
                var theme = ThemePalette.Get(key);
                if (_applyFullThemeHarmony) theme.ApplySignatureHarmony(p);
                else p.Theme = key;
            }, false);
            LoadProfileIntoForm(SelectedProfile());
        }

        private readonly Dictionary<string, Border> _themeCards = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every theme as a small card: a mini dock in the theme's colors over a neutral desk.</summary>
        private UIElement BuildThemeGallery()
        {
            // Columns follow the page width so the cards fill the row instead of leaving a gap on the right.
            var wrap = new UniformGrid { Margin = new Thickness(0, 4, 0, 6), Columns = 4 };
            wrap.SizeChanged += (s, e) =>
            {
                int cols = Math.Max(2, (int)(e.NewSize.Width / 168));
                if (wrap.Columns != cols) wrap.Columns = cols;
            };
            var desk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            desk.GradientStops.Add(new GradientStop(Color.FromRgb(52, 66, 104), 0.0));
            desk.GradientStops.Add(new GradientStop(Color.FromRgb(112, 84, 138), 1.0));
            desk.Freeze();
            Color[] iconColors = { Color.FromRgb(250, 196, 60), Color.FromRgb(64, 156, 255), Color.FromRgb(72, 200, 120), Color.FromRgb(240, 96, 120) };
            foreach (var theme in ThemePalette.All)
            {
                string key = theme.Key;
                var shell = new LinearGradientBrush(theme.BgTop, theme.BgBottom, 90.0);
                shell.Freeze();
                var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                for (int i = 0; i < 5; i++)
                {
                    Color c = i == 2 ? theme.AccentColor : iconColors[i > 2 ? i - 1 : i];
                    icons.Children.Add(new Border { Width = 13, Height = 13, Margin = new Thickness(2.5, 0, 2.5, 0), CornerRadius = new CornerRadius(3.5), Background = new SolidColorBrush(c) });
                }
                var miniDock = new Border
                {
                    Width = 112, Height = 25, CornerRadius = new CornerRadius(8), Background = shell,
                    BorderBrush = new SolidColorBrush(theme.BorderColor), BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 10), Child = icons,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.4 }
                };
                var scene = new Border { Height = 62, CornerRadius = new CornerRadius(6, 6, 0, 0), Background = desk, Child = miniDock };
                var body = new StackPanel();
                body.Children.Add(scene);
                body.Children.Add(new TextBlock
                {
                    Text = CleanUiText(theme.DisplayName), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary,
                    Margin = new Thickness(9, 6, 9, 7), TextTrimming = TextTrimming.CharacterEllipsis
                });
                var card = new Border
                {
                    Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(2), BorderBrush = BdSubtle, Background = BgCard,
                    Cursor = Cursors.Hand, Child = body, ToolTip = theme.Tagline
                };
                System.Windows.Automation.AutomationProperties.SetName(card, CleanUiText(theme.DisplayName));
                card.MouseEnter += (s, e) => { if (card.BorderBrush != Accent) card.BorderBrush = BdActive; };
                card.MouseLeave += (s, e) => { if (card.BorderBrush != Accent) card.BorderBrush = BdSubtle; };
                card.MouseLeftButtonUp += (s, e) => ApplyThemeKey(key);
                _themeCards[key] = card;
                wrap.Children.Add(card);
            }
            return wrap;
        }

        private void MarkThemeCard(string key)
        {
            string resolved = ThemePalette.Get(key).Key;
            foreach (var pair in _themeCards)
                pair.Value.BorderBrush = string.Equals(pair.Key, resolved, StringComparison.OrdinalIgnoreCase) ? Accent : BdSubtle;
            if (_themeSectionValue != null) _themeSectionValue.Text = CleanUiText(ThemePalette.Get(key).DisplayName);
            TextBlock themeDetail;
            if (_sectionDetails.TryGetValue("ThemeGallery", out themeDetail)) themeDetail.Text = ThemePalette.Get(key).Tagline;
        }

        internal int ThemeCardCountForTest { get { return _themeCards.Count; } }

        private void ExportTheme()
        {
            var p = SelectedProfile();
            if (p == null) return;
            var dlg = new SaveFileDialog
            {
                Title = Localization.Text("Temayı dışa aktar"),
                Filter = Localization.Text("Docklet teması|*.docklet-theme;*.dock-theme"),
                FileName = string.Join("_", (p.Title ?? "Dock").Split(System.IO.Path.GetInvalidFileNameChars())) + ThemeFile.Extension
            };
            if (dlg.ShowDialog(this) != true) return;
            try { File.WriteAllText(dlg.FileName, ThemeFile.Export(p, p.Title), System.Text.Encoding.UTF8); }
            catch (IOException ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
            catch (UnauthorizedAccessException ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void ImportTheme()
        {
            var p = SelectedProfile();
            if (p == null) return;
            var dlg = new OpenFileDialog { Title = Localization.Text("Tema yükle"), Filter = Localization.Text("Docklet teması|*.docklet-theme;*.dock-theme") };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                if (new FileInfo(dlg.FileName).Length > 256 * 1024) throw new InvalidDataException(Localization.Text("Tema dosyası geçersiz."));
                string json = File.ReadAllText(dlg.FileName, System.Text.Encoding.UTF8);
                // Validate on a copy first so a broken file never half-changes the dock.
                ThemeFile.Apply(json, new DockProfile());
                ApplyChange(profile => ThemeFile.Apply(json, profile), false);
                LoadProfileIntoForm(SelectedProfile());
            }
            catch (InvalidDataException ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
            catch (IOException ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
            catch (UnauthorizedAccessException ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private UIElement BuildTab1_AuraFrameRgb()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            var stack = new StackPanel { Orientation = Orientation.Vertical };

            // Addressable 20-Zone Aura RGB Studio Card (Context-Aware + 2-7 Multi-Stop Sequencer!)
            var reactCard = MakeGroupCard();
            reactCard.Margin = new Thickness(0, 0, 0, 14);
            var reactStack = new StackPanel();
            reactStack.Children.Add(new TextBlock { Text = Localization.Text("Kasa RGB & Sıvı Fare Işığı Stüdyosu"), FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = FgPrimary });
            reactStack.Children.Add(new TextBlock { Text = Localization.Text("Tek Renk Nefes için bir renk, çok renkli efektler için 2–7 renk seçebilirsin."), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 10), TextWrapping = TextWrapping.Wrap });

            _auraChoice = new ChoiceField(Localization.Text("Kasa ışığı efekti"), AuraSample, AuraModePreset.All.Select(mode =>
                new Choice(mode.Key, CleanUiText(mode.DisplayName), mode.Description)), key =>
            {
                ApplyChoice(p => p.ReactiveMode = key);
                RefreshAuraDynamicControls(SelectedProfile());
            });
            reactStack.Children.Add(_auraChoice.Root);

            // Dynamic Active Controls Container (Collapsed when mode == "Off")
            _auraActiveControlsPanel = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 4, 0, 0) };

            var zoneGrid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 2, 0, 8) };
            zoneGrid.Children.Add(MakeSwitchCard(Localization.Text("Kasa Çerçevesinde Akıt"), Localization.Text("Dock kasa çizgisi ve rayları 20 bölgeli ARGB ile parlasın"), out _auraFrameSwitch, v =>
            {
                ApplyChange(p => p.AuraAffectFrame = v, false);
                RefreshAuraDynamicControls(SelectedProfile());
            }));
            zoneGrid.Children.Add(MakeSwitchCard(Localization.Text("Kasa Işığını Simgelere de Yansıt"), Localization.Text("Açıkken kasa RGB dalgası ve fare ışığı simge kenarlarına da yansır."), out _auraIconsSwitch, v =>
            {
                ApplyChange(p =>
                {
                    p.AuraAffectIcons = v;
                    if (v) p.IconRimMode = "AuraSync";
                    else if (string.Equals(p.IconRimMode, "AuraSync", StringComparison.OrdinalIgnoreCase)) p.IconRimMode = "CometTail";
                }, false);
                var curP = SelectedProfile();
                UpdateSelectionHighlights(curP);
                RefreshAuraDynamicControls(curP);
            }));
            _auraActiveControlsPanel.Children.Add(zoneGrid);
            _auraActiveControlsPanel.Children.Add(BuildCompactIndicatorPicker());

            _auraActiveControlsPanel.Children.Add(MakeModernSliderRow(Localization.Text("RGB Akış Hızı"), 20, 300, "%", true, out _auraSpeedSlider, out _auraSpeedVal, v =>
            {
                ApplyChange(p => p.AuraSpeedPercent = (int)v, false);
            }));
            _auraActiveControlsPanel.Children.Add(MakeModernSliderRow(Localization.Text("Parlama / Matlık (0% Mat — 100% Neon)"), 0, 100, "%", true, out _auraGlowSlider, out _auraGlowVal, v =>
            {
                int iv = (int)Math.Round(v);
                ApplyChange(p => p.AuraGlowPercent = iv, false);
                if (_rimGlowSlider != null && !_loading)
                {
                    _loading = true;
                    _rimGlowSlider.Value = iv;
                    _rimGlowVal.Text = iv.ToString();
                    _loading = false;
                }
            }));

            // Dynamic 2..7 Multi-Stop Color Sequencer (ONLY visible when selected mode UsesCustomColors == true!)
            _auraColorSequencerPanel = new Border
            {
                Background = BgSidebar,
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 10, 0, 2)
            };
            var seqStack = new StackPanel();

            var seqHeader = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            seqHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            seqHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var seqTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            seqTitleRow.Children.Add(new TextBlock { Text = Localization.Text("Renk Dizisi"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center });
            _auraStopCountBadgeTxt = new TextBlock { Text = Localization.Text("2 / 7 Renk"), FontSize = 11, FontWeight = FontWeights.Normal, Foreground = FgDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            seqTitleRow.Children.Add(_auraStopCountBadgeTxt);
            Grid.SetColumn(seqTitleRow, 0);
            seqHeader.Children.Add(seqTitleRow);

            var seqActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _addAuraStopBtn = MakeToolbarBtn(Localization.Text("+ Renk Ekle"), true, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidAuraColors();
                if (p.AuraColors.Count >= 7) return;
                string nextCol = p.SuggestNextAuraColor();
                ApplyChange(pr =>
                {
                    pr.EnsureValidAuraColors();
                    if (pr.AuraColors.Count < 7)
                    {
                        pr.AuraColors.Add(nextCol);
                        pr.EnsureValidAuraColors();
                    }
                }, false);
                _activeAuraSlotIndex = p.AuraColors.Count - 1;
                RefreshAuraDynamicControls(p);
            });
            _addAuraStopBtn.Margin = new Thickness(0, 0, 6, 0);

            _removeAuraStopBtn = MakeToolbarBtn(Localization.Text("− Seçili Rengi Çıkar"), false, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidAuraColors();
                if (p.AuraColors.Count <= p.MinAuraColors) return;
                int remIdx = Math.Max(0, Math.Min(p.AuraColors.Count - 1, _activeAuraSlotIndex));
                ApplyChange(pr =>
                {
                    pr.EnsureValidAuraColors();
                    if (pr.AuraColors.Count > pr.MinAuraColors && remIdx < pr.AuraColors.Count)
                    {
                        pr.AuraColors.RemoveAt(remIdx);
                        pr.EnsureValidAuraColors();
                    }
                }, false);
                if (_activeAuraSlotIndex >= p.AuraColors.Count)
                    _activeAuraSlotIndex = p.AuraColors.Count - 1;
                RefreshAuraDynamicControls(p);
            });
            _removeAuraStopBtn.Margin = new Thickness(0);

            seqActions.Children.Add(_addAuraStopBtn);
            seqActions.Children.Add(_removeAuraStopBtn);
            Grid.SetColumn(seqActions, 1);
            seqHeader.Children.Add(seqActions);
            seqStack.Children.Add(seqHeader);

            // Live 2..7 Color Gradient Preview Strip
            _auraGradientPreviewBar = new Border
            {
                Height = 8,
                CornerRadius = new CornerRadius(4),
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 2, 0, 10)
            };
            seqStack.Children.Add(_auraGradientPreviewBar);

            // Interactive Numbered Stop Pills (1 .. 7)
            _auraStopChipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            seqStack.Children.Add(_auraStopChipsPanel);
            seqStack.Children.Add(BuildColorPalettes(colors =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                ApplyChange(pr => { pr.AuraColors = new List<string>(colors); pr.EnsureValidAuraColors(); }, false);
                _activeAuraSlotIndex = 0;
                RefreshAuraDynamicControls(p);
            }));

            // Single Clean Swatch Selector for the Active Stop
            _auraEditingSlotLabel = new TextBlock
            {
                Text = Localization.Text("Seçili Durak: Renk 1 — Aşağıdan renk seç veya 16.7M Özel RGB aç:"),
                FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = FgSecondary,
                Margin = new Thickness(0, 2, 0, 7)
            };
            seqStack.Children.Add(_auraEditingSlotLabel);

            var auraPaletteWrap = new WrapPanel();
            _customRgbChipAura = MakeCustomRgbButton(out _customRgbTxtAura, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidAuraColors();
                int idx = Math.Max(0, Math.Min(p.AuraColors.Count - 1, _activeAuraSlotIndex));
                var initCol = NeonPreset.Get(p.AuraColors[idx]).Primary;
                string hex = RgbPickerDialog.PickColor(this, Localization.Text("Aura RGB — Renk Durağı ") + (idx + 1), initCol);
                if (!string.IsNullOrEmpty(hex))
                {
                    ApplyChange(pr =>
                    {
                        pr.EnsureValidAuraColors();
                        if (idx < pr.AuraColors.Count) pr.AuraColors[idx] = hex;
                        pr.EnsureValidAuraColors();
                    }, false);
                    RefreshAuraDynamicControls(p);
                }
            });
            auraPaletteWrap.Children.Add(_customRgbChipAura);

            foreach (var np in NeonPreset.All)
            {
                if (np.IsRainbow) continue;
                string nk = np.Key;
                var sw = new Border
                {
                    Width = 25, Height = 25, CornerRadius = new CornerRadius(12.5),
                    Background = new LinearGradientBrush(np.Primary, np.Secondary, 45),
                    BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                    Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                    ToolTip = np.DisplayName, Tag = nk
                };
                sw.MouseLeftButtonUp += (s, e) =>
                {
                    var p = SelectedProfile();
                    if (p == null) return;
                    p.EnsureValidAuraColors();
                    int idx = Math.Max(0, Math.Min(p.AuraColors.Count - 1, _activeAuraSlotIndex));
                    ApplyChange(pr =>
                    {
                        pr.EnsureValidAuraColors();
                        if (idx < pr.AuraColors.Count) pr.AuraColors[idx] = nk;
                        pr.EnsureValidAuraColors();
                    }, false);
                    RefreshAuraDynamicControls(p);
                };
                _auraSlotPaletteSwatches.Add(sw);
                auraPaletteWrap.Children.Add(sw);
            }
            seqStack.Children.Add(auraPaletteWrap);

            _auraColorSequencerPanel.Child = seqStack;
            reactStack.Children.Add(_auraActiveControlsPanel);
            reactStack.Children.Add(_auraColorSequencerPanel);

            reactCard.Child = reactStack;
            stack.Children.Add(reactCard);


            sv.Content = stack;
            return sv;
        }

        // ==================== TAB 2: SİMGE IŞIKLARI (8 ÖZGÜN KENAR MODU + HOVER VURGUSU) ====================
        private UIElement BuildTab2_IconLights()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            var stack = new StackPanel { Orientation = Orientation.Vertical };

            // True 360-Degree Conic Icon Perimeter RGB & Comet-Tail Studio Card (8 Modes + 1..7 Colors + Theme Red Disable!)
            _neonCard = MakeGroupCard();
            var neonStack = new StackPanel();
            var neonTopRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            neonTopRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            neonTopRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var neonTitleStack = new StackPanel();
            neonTitleStack.Children.Add(new TextBlock { Text = Localization.Text("Simge Kenar Işıkları ve Sabit Neon (11 Mod)"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary });
            neonTitleStack.Children.Add(new TextBlock { Text = Localization.Text("Simgelerin dış çerçevesinde sabit neon, yükleme halkası gibi kuyruk takibi, gökkuşağı, 4 köşe kıskacı veya kalp atışı seçebilirsin."), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(neonTitleStack, 0);
            neonTopRow.Children.Add(neonTitleStack);
            neonStack.Children.Add(neonTopRow);

            _rimChoice = new ChoiceField(Localization.Text("Simge kenarı efekti"), RimSample, IconRimPreset.All.Select(mode =>
                new Choice(mode.Key, CleanUiText(mode.DisplayName), mode.Description)), key =>
            {
                ApplyChoice(p =>
                {
                    p.IconRimMode = key;
                    p.NeonEnabled = key != "None" && key != "ThemeStatic";
                    if (key == "AuraSync")
                    {
                        p.AuraAffectIcons = true;
                        if (p.ReactiveMode == "Off") p.ReactiveMode = "SpectrumWave";
                    }
                });
                var profile = SelectedProfile();
                if (profile != null) _auraIconsSwitch.SetChecked(profile.AuraAffectIcons, true);
                RefreshAuraDynamicControls(profile);
            });
            neonStack.Children.Add(_rimChoice.Root);

            // Dynamic 1..7 Color Sequencer for Icon Rim / Comet Tail (ONLY visible when selected IconRimMode UsesCustomColors == true!)
            _iconRimColorSequencerPanel = new Border
            {
                Background = BgSidebar,
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 6, 0, 0)
            };
            var rimSeqStack = new StackPanel();

            var rimSeqHdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            rimSeqHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rimSeqHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var rimTitleLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            rimTitleLeft.Children.Add(new TextBlock { Text = Localization.Text("Simge Kenar Renkleri"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center });
            _iconRimStopCountBadgeTxt = new TextBlock { Text = Localization.Text("1 / 7 Renk"), FontSize = 11, FontWeight = FontWeights.Normal, Foreground = FgDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            rimTitleLeft.Children.Add(_iconRimStopCountBadgeTxt);
            Grid.SetColumn(rimTitleLeft, 0);
            rimSeqHdr.Children.Add(rimTitleLeft);

            var rimBtnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _addIconRimStopBtn = MakeToolbarBtn(Localization.Text("+ Kuyruğa Renk Ekle"), true, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidIconRimColors();
                if (p.IconRimColors.Count >= 7) return;
                string nextC = p.SuggestNextIconRimColor();
                ApplyChange(pr =>
                {
                    pr.EnsureValidIconRimColors();
                    if (pr.IconRimColors.Count < 7)
                    {
                        pr.IconRimColors.Add(nextC);
                        pr.EnsureValidIconRimColors();
                    }
                }, false);
                _activeIconRimSlotIndex = p.IconRimColors.Count - 1;
                RefreshAuraDynamicControls(p);
            });
            _addIconRimStopBtn.Margin = new Thickness(0, 0, 6, 0);

            _removeIconRimStopBtn = MakeToolbarBtn(Localization.Text("− Seçili Rengi Çıkar"), false, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidIconRimColors();
                if (p.IconRimColors.Count <= 1) return;
                int remIdx = Math.Max(0, Math.Min(p.IconRimColors.Count - 1, _activeIconRimSlotIndex));
                ApplyChange(pr =>
                {
                    pr.EnsureValidIconRimColors();
                    if (pr.IconRimColors.Count > 1 && remIdx < pr.IconRimColors.Count)
                    {
                        pr.IconRimColors.RemoveAt(remIdx);
                        pr.EnsureValidIconRimColors();
                    }
                }, false);
                if (_activeIconRimSlotIndex >= p.IconRimColors.Count)
                    _activeIconRimSlotIndex = p.IconRimColors.Count - 1;
                RefreshAuraDynamicControls(p);
            });
            _removeIconRimStopBtn.Margin = new Thickness(0);

            rimBtnRow.Children.Add(_addIconRimStopBtn);
            rimBtnRow.Children.Add(_removeIconRimStopBtn);
            Grid.SetColumn(rimBtnRow, 1);
            rimSeqHdr.Children.Add(rimBtnRow);
            rimSeqStack.Children.Add(rimSeqHdr);

            _iconRimGradientPreviewBar = new Border
            {
                Height = 8,
                CornerRadius = new CornerRadius(4),
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 2, 0, 10)
            };
            rimSeqStack.Children.Add(_iconRimGradientPreviewBar);

            _iconRimStopChipsPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            rimSeqStack.Children.Add(_iconRimStopChipsPanel);
            rimSeqStack.Children.Add(BuildColorPalettes(colors =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                ApplyChange(pr => { pr.IconRimColors = new List<string>(colors); pr.EnsureValidIconRimColors(); }, false);
                _activeIconRimSlotIndex = 0;
                RefreshAuraDynamicControls(p);
            }));

            _iconRimEditingSlotLabel = new TextBlock
            {
                Text = Localization.Text("Seçili Kuyruk Rengi: Renk 1 — Tek renk bırakabilir veya 7 renge kadar kuyruk dizisi kurabilirsin:"),
                FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = FgSecondary,
                Margin = new Thickness(0, 2, 0, 7), TextWrapping = TextWrapping.Wrap
            };
            rimSeqStack.Children.Add(_iconRimEditingSlotLabel);

            var swatchWrap = new WrapPanel();
            _customRgbChipNeon = MakeCustomRgbButton(out _customRgbTxtNeon, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                p.EnsureValidIconRimColors();
                int idx = Math.Max(0, Math.Min(p.IconRimColors.Count - 1, _activeIconRimSlotIndex));
                string hex = RgbPickerDialog.PickColor(this, Localization.Text("Simge Kuyruk / Kenar Rengi ") + (idx + 1), NeonPreset.Get(p.IconRimColors[idx]).Primary);
                if (!string.IsNullOrEmpty(hex))
                {
                    ApplyChange(pr =>
                    {
                        pr.EnsureValidIconRimColors();
                        if (idx < pr.IconRimColors.Count) pr.IconRimColors[idx] = hex;
                        pr.EnsureValidIconRimColors();
                    }, false);
                    RefreshAuraDynamicControls(p);
                }
            });
            swatchWrap.Children.Add(_customRgbChipNeon);

            foreach (var np in NeonPreset.All)
            {
                if (np.IsRainbow) continue;
                string nk = np.Key;
                var sw = new Border
                {
                    Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                    Background = new LinearGradientBrush(np.Primary, np.Secondary, 45),
                    BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                    Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = np.DisplayName, Tag = nk
                };
                sw.MouseLeftButtonUp += (s, e) =>
                {
                    var p = SelectedProfile();
                    if (p == null) return;
                    p.EnsureValidIconRimColors();
                    int idx = Math.Max(0, Math.Min(p.IconRimColors.Count - 1, _activeIconRimSlotIndex));
                    ApplyChange(pr =>
                    {
                        pr.EnsureValidIconRimColors();
                        if (idx < pr.IconRimColors.Count) pr.IconRimColors[idx] = nk;
                        pr.EnsureValidIconRimColors();
                    }, false);
                    RefreshAuraDynamicControls(p);
                };
                _neonSwatches.Add(sw);
                swatchWrap.Children.Add(sw);
            }
            rimSeqStack.Children.Add(swatchWrap);
            _iconRimColorSequencerPanel.Child = rimSeqStack;
            neonStack.Children.Add(_iconRimColorSequencerPanel);

            var rimGlowRow = MakeModernSliderRow(Localization.Text("Parlama / Matlık (0% Mat — 100% Neon)"), 0, 100, "%", true, out _rimGlowSlider, out _rimGlowVal, v =>
            {
                int iv = (int)Math.Round(v);
                ApplyChange(p => p.AuraGlowPercent = iv, false);
                if (_auraGlowSlider != null && !_loading)
                {
                    _loading = true;
                    _auraGlowSlider.Value = iv;
                    _auraGlowVal.Text = iv.ToString();
                    _loading = false;
                }
            });
            rimGlowRow.Margin = new Thickness(0, 10, 0, 2);
            neonStack.Children.Add(rimGlowRow);

            _neonCard.Child = neonStack;
            stack.Children.Add(_neonCard);

            // Hover Spotlight & Edge Laser Card (with immediate 2.6s live preview on Dock!)
            var indCard = MakeGroupCard();
            indCard.Margin = new Thickness(0, 14, 0, 0);
            var indStack = new StackPanel();
            var indTopRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            indTopRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            indTopRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var indTitleStack = new StackPanel();
            indTitleStack.Children.Add(new TextBlock { Text = Localization.Text("Fare Seçim Vurgusu ve Kenar Çizgisi"), FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary });
            indTitleStack.Children.Add(new TextBlock { Text = Localization.Text("Fareyle üzerine geldiğin simgenin parlak seçim çerçevesini ve kenar lazer çizgisini boyar — renk seçtiğinde Dock üzerinde anında canlı önizlenir."), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(indTitleStack, 0);
            indTopRow.Children.Add(indTitleStack);

            _indColorSwitch = new PillSwitch(v =>
            {
                ApplyChange(p => p.ShowIndicator = v, false);
                RefreshAuraDynamicControls(SelectedProfile());
                if (v) TriggerSelectedDockIndicatorPreview();
            });
            Grid.SetColumn(_indColorSwitch.Root, 1);
            indTopRow.Children.Add(_indColorSwitch.Root);
            indStack.Children.Add(indTopRow);

            _indSwatchWrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var autoChip = new Border
            {
                Height = 28, CornerRadius = new CornerRadius(14), Background = BgCard,
                BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                Padding = new Thickness(11, 0, 11, 0), Margin = new Thickness(0, 0, 7, 7),
                Cursor = Cursors.Hand, ToolTip = Localization.Text("Temanın kendi vurgu rengini kullan"), Tag = "Auto",
                Child = new TextBlock { Text = Localization.Text("Tema Rengi"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center }
            };
            autoChip.MouseLeftButtonUp += (s, e) =>
            {
                _indColorSwitch.SetChecked(true, true);
                ApplyChange(p => { p.ShowIndicator = true; p.IndicatorColor = "Auto"; }, false);
                HighlightIndicatorSwatch("Auto");
                RefreshAuraDynamicControls(SelectedProfile());
                TriggerSelectedDockIndicatorPreview();
            };
            _indSwatches.Add(autoChip);
            _indSwatchWrap.Children.Add(autoChip);

            _customRgbChipInd = MakeCustomRgbButton(out _customRgbTxtInd, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                var initC = NeonPreset.Get(p.IndicatorColor == "Auto" ? "Cyan" : p.IndicatorColor).Primary;
                string hex = RgbPickerDialog.PickColor(this, Localization.Text("Fare Seçim Vurgusu & Kenar Lazeri Özel RGB"), initC);
                if (!string.IsNullOrEmpty(hex))
                {
                    _indColorSwitch.SetChecked(true, true);
                    ApplyChange(pr => { pr.ShowIndicator = true; pr.IndicatorColor = hex; }, false);
                    HighlightIndicatorSwatch(hex);
                    RefreshAuraDynamicControls(p);
                    TriggerSelectedDockIndicatorPreview();
                }
            });
            _indSwatchWrap.Children.Add(_customRgbChipInd);

            foreach (var np in NeonPreset.All)
            {
                string nk = np.Key;
                Brush fill = np.IsRainbow
                    ? (Brush)MakeRainbowSwatchBrush()
                    : new LinearGradientBrush(np.Primary, np.Secondary, 45);

                var sw = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                    Background = fill, BorderThickness = new Thickness(2.2), BorderBrush = WpfBrushes.Transparent,
                    Margin = new Thickness(0, 0, 7, 7), Cursor = Cursors.Hand, ToolTip = np.DisplayName, Tag = nk,
                    Effect = new DropShadowEffect { Color = np.Primary, BlurRadius = 7, ShadowDepth = 0, Opacity = 0.60 }
                };
                sw.MouseLeftButtonUp += (s, e) =>
                {
                    _indColorSwitch.SetChecked(true, true);
                    ApplyChange(p => { p.ShowIndicator = true; p.IndicatorColor = nk; }, false);
                    HighlightIndicatorSwatch(nk);
                    RefreshAuraDynamicControls(SelectedProfile());
                    TriggerSelectedDockIndicatorPreview();
                };
                _indSwatches.Add(sw);
                _indSwatchWrap.Children.Add(sw);
            }
            indStack.Children.Add(_indSwatchWrap);
            indCard.Child = indStack;
            stack.Children.Add(indCard);

            sv.Content = stack;
            return sv;
        }

        // ==================== TAB 3: ÇARK & BOYUT (8 ÇARK MODU + BOYUT & ŞEFFAFLIK) ====================
        private UIElement BuildTab3_WheelAndSize()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            var stack = new StackPanel { Orientation = Orientation.Vertical };

            _effectChoice = new ChoiceField(Localization.Text("Çark ve simge hareketi"), MotionSample, EffectPreset.All.Select(effect =>
                new Choice(effect.Key, effect.DisplayName, effect.Description)), key => ApplyChoice(p => p.EffectMode = key));
            stack.Children.Add(_effectChoice.Root);

            // Dimensions Card
            var dimCard = MakeGroupCard();
            dimCard.Margin = new Thickness(0, 14, 0, 8);
            var dimStack = new StackPanel();
            dimStack.Children.Add(new TextBlock { Text = Localization.Text("Boyutlar & Şeffaflık"), FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = FgPrimary, Margin = new Thickness(0, 0, 0, 4) });
            dimStack.Children.Add(new TextBlock { Text = Localization.Text("Uzunluk için uçları sürükle. Simge boyutu için Ctrl + tekerlek kullan."), FontSize = 11, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 12) });

            dimStack.Children.Add(MakeModernSliderRow(Localization.Text("Dock Uzunluğu"), 80, 2400, "px", false, out _lengthSlider, out _lengthVal, v =>
            {
                ApplyChange(p =>
                {
                    p.TrackLengthPx = v;
                    p.VisibleSlots = Math.Max(2, (int)Math.Round(v / (p.IconSize + 14.0)));
                }, false);
            }));
            dimStack.Children.Add(MakeModernSliderRow(Localization.Text("İkon Boyutu"), 16, 72, "px", false, out _iconSlider, out _iconVal, v =>
            {
                ApplyChange(p =>
                {
                    double oldStep = p.IconSize + Math.Max(10.0, Math.Min(15.0, p.IconSize * 0.42));
                    double ratio = p.TrackLengthPx > 0 ? (p.TrackLengthPx / oldStep) : p.VisibleSlots;
                    p.IconSize = (int)v;
                    double newStep = p.IconSize + Math.Max(10.0, Math.Min(15.0, p.IconSize * 0.42));
                    p.TrackLengthPx = Math.Max(newStep * 2.0, ratio * newStep);
                }, false);
            }));
            dimStack.Children.Add(MakeModernSliderRow(Localization.Text("Şeffaflık / Opaklık"), 40, 100, "%", true, out _opacitySlider, out _opacityVal, v =>
            {
                ApplyChange(p => p.OpacityPercent = (int)v, false);
            }));
            dimCard.Child = dimStack;
            stack.Children.Add(dimCard);

            sv.Content = stack;
            return sv;
        }

        // ==================== TAB 4: FULL SHORTCUTS MANAGER WITH ICONS ====================
        private UIElement BuildTab4_Shortcuts()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var hdr = MakeSectionTitle(Localization.Text("Kısayol & Oyun Yöneticisi"), Localization.Text("Dosyaları doğrudan Dock üzerine sürükleyip bırakabilir veya aşağıdaki araç çubuğuyla düzenleyebilirsin."));
            Grid.SetRow(hdr, 0);
            grid.Children.Add(hdr);

            var toolbar = new WrapPanel { Margin = new Thickness(0, 10, 0, 12) };
            var addBtn = MakeToolbarBtn(Localization.Text("+ Dosya / Oyun Ekle"), true, () => { var w = _manager.GetWindow(_selectedId); if (w != null) w.PickAndAddFile(); });
            var impBtn = MakeToolbarBtn(Localization.Text("Masaüstünden Aktar"), false, () => { var w = _manager.GetWindow(_selectedId); if (w != null) w.ImportDesktopShortcuts(); });
            var renBtn = MakeToolbarBtn(Localization.Text("Simgeyi adlandır"), false, RenameSelectedShortcut);
            var upBtn  = MakeToolbarBtn(Localization.Text("↑ Yukarı"), false, () => MoveSelectedShortcut(-1));
            var dnBtn  = MakeToolbarBtn(Localization.Text("↓ Aşağı"), false, () => MoveSelectedShortcut(1));
            var delBtn = MakeToolbarBtn(Localization.Text("✕ Kaldır"), false, RemoveSelectedShortcut);
            toolbar.Children.Add(addBtn);
            toolbar.Children.Add(MakeToolbarBtn(Localization.Text("Başlat menüsünden seç"), false, () => { var w = _manager.GetWindow(_selectedId); if (w != null) w.PickAndAddStartApp(); }));
            toolbar.Children.Add(impBtn);
            Button placesBtn = null;
            placesBtn = MakeToolbarBtn(Localization.Text("Windows öğesi ekle"), false, () =>
            {
                // Desktop, Documents, Downloads, This PC, Recycle Bin… one click each.
                var menu = new ContextMenu { PlacementTarget = placesBtn, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var place in SystemItems.Catalog())
                {
                    string placePath = place.Value;
                    var mi = new MenuItem { Header = place.Key };
                    mi.Click += (s2, e2) => { var w = _manager.GetWindow(_selectedId); if (w != null) w.AddSystemPlace(placePath); };
                    menu.Items.Add(mi);
                }
                menu.IsOpen = true;
            });
            toolbar.Children.Add(placesBtn);
            toolbar.Children.Add(renBtn);
            toolbar.Children.Add(MakeToolbarBtn(Localization.Text("Hedefi değiştir"), false, () =>
            {
                var dock = _manager.GetWindow(_selectedId);
                if (dock != null) dock.PickNewTarget(_selectedShortcutIndex, this);
            }));
            toolbar.Children.Add(MakeToolbarBtn(Localization.Text("Simgeyi değiştir"), false, () =>
            {
                var dock = _manager.GetWindow(_selectedId);
                if (dock != null) dock.PickCustomIcon(_selectedShortcutIndex, this);
            }));
            toolbar.Children.Add(upBtn);
            toolbar.Children.Add(dnBtn);
            toolbar.Children.Add(delBtn);
            Grid.SetRow(toolbar, 1);
            grid.Children.Add(toolbar);

            var listCard = new Border
            {
                Background = BgSidebar,
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(10)
            };
            var listScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            _shortcutRowsPanel = new StackPanel { Orientation = Orientation.Vertical };
            listScroll.Content = _shortcutRowsPanel;
            listCard.Child = listScroll;
            Grid.SetRow(listCard, 2);
            grid.Children.Add(listCard);

            return grid;
        }

        private void MoveSelectedShortcut(int delta)
        {
            var p = SelectedProfile();
            var w = _manager.GetWindow(_selectedId);
            if (p == null || w == null || _selectedShortcutIndex < 0 || _selectedShortcutIndex >= p.Items.Count) return;
            int n = p.Items.Count;
            int nextIdx = (_selectedShortcutIndex + delta + n) % n;
            w.MoveItem(_selectedShortcutIndex, delta);
            _selectedShortcutIndex = nextIdx;
            RebuildShortcutRows(p);
        }

        private void RemoveSelectedShortcut()
        {
            var p = SelectedProfile();
            var w = _manager.GetWindow(_selectedId);
            if (p == null || w == null || _selectedShortcutIndex < 0 || _selectedShortcutIndex >= p.Items.Count) return;
            w.RemoveItem(_selectedShortcutIndex);
            if (_selectedShortcutIndex >= p.Items.Count) _selectedShortcutIndex = p.Items.Count - 1;
            RebuildShortcutRows(p);
        }

        private void RenameSelectedShortcut()
        {
            var p = SelectedProfile();
            if (p == null || _selectedShortcutIndex < 0 || _selectedShortcutIndex >= p.Items.Count) return;
            var dock = _manager.GetWindow(p.Id);
            if (dock != null) dock.RenameShortcut(p.Items[_selectedShortcutIndex], this);
        }

        internal static string PromptShortcutName(Window owner, string currentName)
        {
            var dlg = new Window
            {
                Title = Localization.Text("Simgeyi adlandır"),
                Width = 360, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = owner,
                ResizeMode = ResizeMode.NoResize,
                Background = BgSurface, Foreground = FgPrimary
            };
            var st = new StackPanel { Margin = new Thickness(16) };
            st.Children.Add(new TextBlock { Text = Localization.Text("Görünecek Kısayol Adı:"), FontSize = 12.5, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 8) });
            var tb = new TextBox { Text = currentName, Background = BgCard, Foreground = FgPrimary, CaretBrush = FgPrimary, BorderBrush = BdSubtle, Padding = new Thickness(8, 6, 8, 6), FontSize = 13 };
            st.Children.Add(tb);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = Localization.Text("Kaydet"), Width = 86, Height = 28, IsDefault = true, Background = AccentBtn, Foreground = WpfBrushes.White, BorderThickness = new Thickness(0) };
            ok.Click += (s, e) => dlg.DialogResult = true;
            ok.IsEnabled = !string.IsNullOrWhiteSpace(tb.Text);
            tb.TextChanged += (s, e) => ok.IsEnabled = !string.IsNullOrWhiteSpace(tb.Text);
            row.Children.Add(new Button { Content = Localization.Text("İptal"), MinWidth = 75, Height = 28,
                Margin = new Thickness(0, 0, 8, 0), IsCancel = true });
            row.Children.Add(ok);
            st.Children.Add(row);
            dlg.Content = st;
            dlg.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };

            return dlg.ShowDialog() == true ? tb.Text : null;
        }

        // ==================== TAB 5: LAYOUT, PILL SWITCHES & BACKUP ====================
        private UIElement BuildLanguageSettings()
        {
            var field = new ChoiceField(Localization.Text("Dil"), null, new[] {
                new Choice("tr", "Türkçe"), new Choice("en", "English"),
                new Choice("de", "Deutsch"), new Choice("es", "Español")
            }, code => Dispatcher.BeginInvoke(new Action(() => _manager.SetLanguage(code))));
            field.Select(Localization.Current, "en");
            field.Root.Margin = new Thickness(0, 0, 0, 16);
            return field.Root;
        }

        private UIElement BuildTab5_LayoutAndSystem()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            var stack = new StackPanel { Orientation = Orientation.Vertical };

            stack.Children.Add(BuildLanguageSettings());
            stack.Children.Add(MakeSectionTitle(Localization.Text("Dock Kimliği & Yönü"), Localization.Text("Her bir Dock profilini bağımsız olarak dikey veya yatay konumlandırabilirsin.")));

            var idCard = MakeGroupCard();
            idCard.Margin = new Thickness(0, 8, 0, 16);
            var idGrid = new Grid();
            idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            idGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });

            var nameCol = new StackPanel();
            nameCol.Children.Add(new TextBlock { Text = Localization.Text("Dock Profil Adı"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 6) });
            _titleBox = new TextBox
            {
                Background = BgDeep, Foreground = FgPrimary, CaretBrush = FgPrimary,
                BorderBrush = BdSubtle, BorderThickness = new Thickness(1.2),
                Padding = new Thickness(11, 8, 11, 8), FontSize = 13.5, FontWeight = FontWeights.SemiBold
            };
            _titleBox.TextChanged += (s, e) => ApplyChange(p => p.Title = string.IsNullOrWhiteSpace(_titleBox.Text) ? "Dock" : _titleBox.Text.Trim(), false);
            nameCol.Children.Add(_titleBox);
            Grid.SetColumn(nameCol, 0);
            idGrid.Children.Add(nameCol);

            var orientCol = new StackPanel();
            orientCol.Children.Add(new TextBlock { Text = Localization.Text("Yerleşim Yönü"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 6) });
            var orientPair = new UniformGrid { Columns = 2 };
            _vertCard = MakeOrientCard(Localization.Text("↕  Dikey"), () => { ApplyChange(p => p.IsVertical = true, true); UpdateSelectionHighlights(SelectedProfile()); });
            _horizCard = MakeOrientCard(Localization.Text("↔  Yatay"), () => { ApplyChange(p => p.IsVertical = false, true); UpdateSelectionHighlights(SelectedProfile()); });
            _horizCard.Margin = new Thickness(8, 0, 0, 0);
            orientPair.Children.Add(_vertCard);
            orientPair.Children.Add(_horizCard);
            orientCol.Children.Add(orientPair);
            Grid.SetColumn(orientCol, 2);
            idGrid.Children.Add(orientCol);

            idCard.Child = idGrid;
            stack.Children.Add(idCard);

            // Modern Pill Switches Grid
            stack.Children.Add(MakeSectionTitle(Localization.Text("Davranış & Sistem Seçenekleri"), Localization.Text("Tüm anahtarlar anında kaydedilir ve uygulanır.")));
            var swGrid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 16) };

            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Ekranda Göster"), Localization.Text("Bu Dock penceresini masaüstünde görünür tut"), out _visibleSwitch, v =>
            {
                var p = SelectedProfile();
                if (p != null) _manager.SetDockVisible(p.Id, v);
                RebuildDockSidebarCards();
            }));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Her Zaman Üstte"), Localization.Text("Oyun ve pencerelerin üzerinde sabit kalsın"), out _topmostSwitch, v => ApplyChange(p => p.AlwaysOnTop = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Kenara Otomatik Yapış"), Localization.Text("Açıkken kenara yaklaşınca hizalar; kapalıyken bıraktığın tam yerde kalır"), out _edgeSnapSwitch, v => ApplyChange(p => p.SnapToEdges = v, v)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Konumu & Boyutu Kilitle"), Localization.Text("Yanlışlıkla sürüklemeyi ve boy uzatmayı engelle"), out _lockedSwitch, v => ApplyChange(p => p.Locked = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Dock Başlık Rozetini Göster"), Localization.Text("Dock üzerinde profil ismini küçük etiket olarak göster"), out _showTitleSwitch, v => ApplyChange(p => p.ShowTitle = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Kenar Aktiflik Çizgisini Göster"), Localization.Text("Seçili simgenin yanındaki/altındaki küçük vurgu çizgisini aç/kapat"), out _showIndicatorSwitch, v => ApplyChange(p => p.ShowIndicator = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Açık uygulamaları işaretle"), Localization.Text("Programı çalışan kısayolun altına küçük bir nokta koy"), out _runningDotsSwitch, v => { ApplyChange(p => p.ShowRunningDots = v, false); _manager.RefreshRunningDots(); }));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Pencere önizlemesi"), Localization.Text("Açık bir programın simgesinde biraz bekleyince pencerelerini canlı gösterir; tıklayınca o pencereye geçer"), out _windowPreviewSwitch, v => ApplyChange(p => p.ShowWindowPreview = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Başlatma sesi"), Localization.Text("Bir kısayolu açınca hafif bir ses çalar"), out _launchSoundSwitch, v => { ApplyChange(p => p.LaunchSound = v, false); if (v) DockSounds.PlayLaunch(); }));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Kenarda gizlen"), Localization.Text("Ekran kenarındaki Dock, fare uzaklaşınca kenara çekilir; fareyi kenara götürünce geri gelir"), out _autoHideSwitch, v => ApplyChange(p => p.AutoHide = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Geceleri soluk dur"), Localization.Text("22:00–07:00 arası Dock soluk durur, fareyi götürünce parlar"), out _nightDimSwitch, v => ApplyChange(p => p.NightDim = v, false)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Oturum açınca Dock’u göster"), Localization.Text("Bilgisayar açıldığında kayıtlı tüm Dock'ların hazır gelsin"), out _startupSwitch, v => ChangeStartup(false, v)));
            swGrid.Children.Add(MakeSwitchCard(Localization.Text("Oturum açınca kısayolu hazır tut"), Localization.Text("Dock kapalıyken de klavye kısayoluyla açabilirsin."), out _listenerStartupSwitch, v => ChangeStartup(true, v)));
            stack.Children.Add(swGrid);
            _gameModeToggle = new CheckBox { Content = Localization.Text("Otomatik oyun modu"), Foreground = FgPrimary };
            _gameModeStatus = new TextBlock { Foreground = FgSecondary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 4, 0, 14) };
            _gameModeToggle.Click += (sender, args) => _manager.ToggleGameMode();
            stack.Children.Add(_gameModeToggle);
            stack.Children.Add(_gameModeStatus);
            stack.Children.Add(BuildGameListSettings());
            RefreshGameModeStatus();
            var shortcutRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,0,0,14) };
            var shortcutLabel = new TextBlock { Text = Localization.Text("Docklet aç/kapat   ") + ToggleShortcut.Read(), Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,12,0) };
            shortcutRow.Children.Add(shortcutLabel);
            shortcutRow.Children.Add(MakeToolbarBtn(Localization.Text("Tuş ata"), false, () => {
                ToggleShortcut.Edit(this);
                shortcutLabel.Text = Localization.Text("Docklet aç/kapat   ") + ToggleShortcut.Read();
            }));
            stack.Children.Add(shortcutRow);

            // Screen Rescue / Position Recovery Card
            var rescueCard = MakeGroupCard();
            rescueCard.Margin = new Thickness(0, 0, 0, 14);
            var rcRow = new Grid();
            rcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var rcTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            rcTxt.Children.Add(new TextBlock { Text = Localization.Text("📍 Konum Kurtarma & Ekrana Getirme"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = FgPrimary });
            rcTxt.Children.Add(new TextBlock { Text = Localization.Text("Bir Dock ekran dışında veya görev çubuğunun arkasında kalırsa tek tıkla ana ekranın ortasına geri getir."), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(rcTxt, 0);
            rcRow.Children.Add(rcTxt);

            var rcBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            rcBtns.Children.Add(MakeToolbarBtn(Localization.Text("📍 Seçili Dock'u Ortala"), true, () =>
            {
                var w = _manager.GetWindow(_selectedId);
                if (w != null) w.CenterOnPrimaryScreen();
            }));
            rcBtns.Children.Add(MakeToolbarBtn(Localization.Text("Tümünü Kurtar"), false, () => _manager.RescueAllDocksToVisibleScreen()));
            Grid.SetColumn(rcBtns, 1);
            rcRow.Children.Add(rcBtns);
            rescueCard.Child = rcRow;
            stack.Children.Add(rescueCard);

            // Backup Section
            var bkCard = MakeGroupCard();
            var bkRow = new Grid();
            bkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var bkTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bkTxt.Children.Add(new TextBlock { Text = Localization.Text("Profil & Kısayol Yedekleme"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = FgPrimary });
            bkTxt.Children.Add(new TextBlock { Text = Localization.Text("Tüm Dock profillerini, temalarını ve kısayol listelerini tek JSON dosyası olarak yedekle."), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(bkTxt, 0);
            bkRow.Children.Add(bkTxt);

            var bkBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bkBtns.Children.Add(MakeToolbarBtn(Localization.Text("⬇ Yedek Al"), false, ExportBackup));
            bkBtns.Children.Add(MakeToolbarBtn(Localization.Text("⬆ Yedek Yükle"), false, ImportBackup));
            Grid.SetColumn(bkBtns, 1);
            bkRow.Children.Add(bkBtns);
            bkCard.Child = bkRow;
            stack.Children.Add(bkCard);

            sv.Content = stack;
            return sv;
        }

        private StackPanel _gameListRows;
        private ChoiceField _gameActionField;

        private UIElement BuildGameListSettings()
        {
            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            root.Children.Add(MakeSectionTitle(Localization.Text("Oyun listesi"),
                Localization.Text("Listedeki bir oyun başlayınca Dock seçtiğin şekilde çekilir. Oyun kapanınca geri gelir.")));

            _gameActionField = new ChoiceField(Localization.Text("Oyun başlayınca"), null, new[]
            {
                new Choice("Hide", Localization.Text("Dock'u gizle"), Localization.Text("Dock arka planda bekler, oyun kapanınca hemen görünür.")),
                new Choice("Close", Localization.Text("Dock'u tamamen kapat"), Localization.Text("Belleği boşaltır. Kısayol yardımcısı oyun kapanınca Dock'u yeniden açar."))
            }, key => { _manager.SetGameApps(_manager.Config.GameApps, key); _gameActionField.Select(_manager.Config.GameAction, "Hide"); });
            _gameActionField.Root.Margin = new Thickness(0, 8, 0, 8);
            root.Children.Add(_gameActionField.Root);

            var card = MakeGroupCard();
            var inner = new StackPanel();
            _gameListRows = new StackPanel();
            inner.Children.Add(_gameListRows);
            var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            buttons.Children.Add(MakeToolbarBtn(Localization.Text("+ Çalışan programdan"), true, () =>
            {
                string name = GamePicker.PickRunning(this);
                if (name != null) AddGameApp(name);
            }));
            buttons.Children.Add(MakeToolbarBtn(Localization.Text("+ Exe dosyası seç"), false, () =>
            {
                var dlg = new OpenFileDialog { Title = Localization.Text("Oyunun exe dosyasını seç"), Filter = Localization.Text("Programlar|*.exe"), DereferenceLinks = true };
                if (dlg.ShowDialog(this) == true) AddGameApp(dlg.FileName);
            }));
            inner.Children.Add(buttons);
            card.Child = inner;
            root.Children.Add(card);
            RefreshGameList();
            return root;
        }

        private void AddGameApp(string exeOrName)
        {
            string name = GameWatch.NormalizeName(exeOrName);
            if (name == null) return;
            if (string.Equals(name, "dock", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "dockhotkey", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "docklet", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "docklethotkey", StringComparison.OrdinalIgnoreCase)) return;
            _manager.SetGameApps(_manager.Config.GameApps.Concat(new[] { name }), _manager.Config.GameAction);
            RefreshGameList();
        }

        internal void RefreshGameList()
        {
            if (_gameListRows == null) return;
            _gameActionField.Select(_manager.Config.GameAction, "Hide");
            _gameListRows.Children.Clear();
            if (_manager.Config.GameApps.Count == 0)
            {
                _gameListRows.Children.Add(new TextBlock { Text = Localization.Text("Henüz oyun eklenmedi."), Foreground = FgSecondary, FontSize = 12 });
                return;
            }
            foreach (string game in _manager.Config.GameApps)
            {
                string name = game;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = name + ".exe", Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 });
                var remove = MakeToolbarBtn(Localization.Text("Kaldır"), false, () =>
                {
                    _manager.SetGameApps(_manager.Config.GameApps.Where(g => !string.Equals(g, name, StringComparison.OrdinalIgnoreCase)), _manager.Config.GameAction);
                    RefreshGameList();
                });
                remove.Margin = new Thickness(8, 0, 0, 0);
                System.Windows.Automation.AutomationProperties.SetName(remove, Localization.Text("Kaldır") + " " + name);
                Grid.SetColumn(remove, 1);
                row.Children.Add(remove);
                _gameListRows.Children.Add(row);
            }
        }

        internal int GameListCountForTest
        {
            get { return _gameListRows == null || _manager.Config.GameApps.Count == 0 ? 0 : _gameListRows.Children.Count; }
        }

        // ==================== UI HELPER BUILDERS ====================
        private void ChangeStartup(bool listener, bool enabled)
        {
            try
            {
                if (listener) ConfigStore.SetListenerStartup(enabled);
                else ConfigStore.SetStartup(enabled);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
            _startupSwitch.SetChecked(ConfigStore.IsStartupEnabled(), true);
            _listenerStartupSwitch.SetChecked(ConfigStore.IsListenerStartupEnabled(), true);
        }

        internal void UpdateSaveStatus()
        {
            if (_saveRetry != null) _saveRetry.Visibility = _manager.SaveFailed ? Visibility.Visible : Visibility.Collapsed;
        }

        internal void RefreshGameModeStatus()
        {
            _gameModeToggle.IsChecked = _manager.Config.AutoGameMode;
            _gameModeStatus.Text = Localization.Text(_manager.HiddenForGame ? "Listedeki bir oyun açık, Dock gizlendi." :
                !_manager.Config.AutoGameMode ? "Oyun modu kapalı." :
                _manager.PauseRendering ? "Tam ekran uygulama nedeniyle animasyonlar duraklatıldı." :
                "Tam ekran uygulama bekleniyor.");
        }

        private class PillSwitch
        {
            public Border Root { get; private set; }
            private readonly Border _knob;
            private bool _isChecked;
            private readonly Action<bool> _onToggle;

            public PillSwitch(Action<bool> onToggle)
            {
                _onToggle = onToggle;
                _knob = new Border
                {
                    Width = 12, Height = 12, CornerRadius = new CornerRadius(6),
                    Background = FgSecondary, HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(3, 0, 3, 0)
                };
                Root = new Border
                {
                    Width = 40, Height = 20, CornerRadius = new CornerRadius(10),
                    Background = WpfBrushes.Transparent, BorderBrush = FrozenBrush(142, 142, 146), BorderThickness = new Thickness(1.2),
                    Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                    Child = _knob
                };
                Root.MouseLeftButtonUp += (s, e) =>
                {
                    SetChecked(!_isChecked, false);
                    if (_onToggle != null) _onToggle(_isChecked);
                    e.Handled = true;
                };
            }

            public void SetChecked(bool val, bool silent)
            {
                _isChecked = val;
                Root.Background = val ? AccentBtn : WpfBrushes.Transparent;
                Root.BorderBrush = val ? AccentBtn : FrozenBrush(142, 142, 146);
                _knob.Background = val ? FgOnAccent : FgSecondary;
                _knob.HorizontalAlignment = val ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }
        }

        private TextBlock _themeSectionValue;

        /// <summary>
        /// A section whose body folds away under its header; the open/closed state is remembered per <paramref name="key"/>.
        /// <paramref name="value"/> shows the current choice next to the title, so a folded section still says what is picked.
        /// </summary>
        private StackPanel MakeCollapsibleSection(string title, string key, UIElement body, out TextBlock value)
        {
            // A little room below, so a folded section's header never touches the card that follows it.
            var section = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            // Drawn like the other setting cards: icon, small title, the current choice in bold, its one-line note, arrow.
            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.Children.Add(new TextBlock
            {
                Text = "\uE790", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 20, Foreground = Accent,
                Width = 34, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center
            });
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = title, FontSize = 12, Foreground = FgSecondary });
            value = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 1) };
            texts.Children.Add(value);
            var detail = new TextBlock { FontSize = 12, Foreground = FgSecondary, TextTrimming = TextTrimming.CharacterEllipsis };
            texts.Children.Add(detail);
            _sectionDetails[key] = detail;
            Grid.SetColumn(texts, 1);
            layout.Children.Add(texts);
            var chevronTurn = new RotateTransform(0);
            var chevron = new TextBlock
            {
                Text = "\uE70D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 12, Foreground = FgSecondary,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 2, 0),
                RenderTransformOrigin = new WpfPoint(0.5, 0.5), RenderTransform = chevronTurn
            };
            Grid.SetColumn(chevron, 2);
            layout.Children.Add(chevron);
            var header = new Button { Content = layout, Template = ChoiceField.CardTemplate, Background = BgCard, BorderBrush = BdSubtle, BorderThickness = new Thickness(1), Padding = new Thickness(14, 11, 14, 11) };
            header.Margin = new Thickness(0, 2, 0, 8);
            header.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            header.Cursor = Cursors.Hand;
            section.Children.Add(header);
            section.Children.Add(body);

            Action<bool> apply = open =>
            {
                body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                chevronTurn.Angle = open ? 180 : 0;
                header.ToolTip = open ? Localization.Text("Bölümü gizle") : Localization.Text("Bölümü göster");
            };
            var collapsed = _manager.Config.CollapsedSections;
            apply(collapsed == null || !collapsed.Contains(key));
            Action toggle = () =>
            {
                var list = _manager.Config.CollapsedSections ?? (_manager.Config.CollapsedSections = new List<string>());
                bool open = list.Contains(key);
                if (open) list.Remove(key); else list.Add(key);
                apply(open);
                _manager.SaveAll();
            };
            _sectionToggles[key] = toggle;
            _sectionBodies[key] = body;
            header.Click += (s, e) => toggle();
            header.MouseEnter += (s, e) => header.BorderBrush = BdActive;
            header.MouseLeave += (s, e) => header.BorderBrush = BdSubtle;
            return section;
        }

        private readonly Dictionary<string, Action> _sectionToggles = new Dictionary<string, Action>();
        private readonly Dictionary<string, TextBlock> _sectionDetails = new Dictionary<string, TextBlock>();
        private readonly Dictionary<string, UIElement> _sectionBodies = new Dictionary<string, UIElement>();

        internal bool SectionOpenForTest(string key) { return _sectionBodies[key].Visibility == Visibility.Visible; }
        internal void ToggleSectionForTest(string key) { _sectionToggles[key](); }

        private StackPanel MakeSectionTitle(string title, string subtitle)
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            s.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary });
            if (!string.IsNullOrWhiteSpace(subtitle))
                s.Children.Add(new TextBlock { Text = subtitle, FontSize = 12, Foreground = FgSecondary, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
            return s;
        }

        private Border MakeGroupCard()
        {
            return new Border
            {
                Background = BgSurface,
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(16, 14, 16, 14)
            };
        }

        private Border MakeActionBtn(string text, Brush bg, Brush fg, bool bold)
        {
            var lbl = new TextBlock { Text = text, Foreground = fg, FontSize = 12, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Center };
            var bd = new Border
            {
                Background = bg, BorderBrush = BdSubtle, BorderThickness = new Thickness(bold ? 0 : 1),
                CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 8, 12, 8), Cursor = Cursors.Hand, Child = lbl
            };
            return bd;
        }

        private ChoiceField _designChoice;
        private StackPanel _designHost;
        private Button _deleteDesignBtn;
        private readonly Random _designRandom = new Random();

        private List<DesignPreset> SavedDesigns()
        {
            var cfg = _manager.Config;
            if (cfg.SavedDesigns == null) cfg.SavedDesigns = new List<DesignPreset>();
            cfg.SavedDesigns.RemoveAll(d => d == null || !d.IsUsable);
            return cfg.SavedDesigns;
        }

        private DesignPreset FindDesign(string key)
        {
            return DesignPreset.All.FirstOrDefault(d => d.Key == key) ?? SavedDesigns().FirstOrDefault(d => d.Key == key);
        }

        /// <summary>
        /// Builds the ready-made look picker: built-in looks, the user's saved looks, and a last card that rolls a
        /// completely random look on every click. Below it, buttons to save the current look or delete a saved one.
        /// </summary>
        private void RebuildDesignChoice(bool open)
        {
            var choices = new List<Choice> { new Choice("Custom", Localization.Text("Kendi tasarımın"), Localization.Text("Hazır tasarımlardan birini seç; kısayolların, konumun ve Dock adı değişmez.")) };
            choices.AddRange(DesignPreset.All.Select(d => new Choice(d.Key, Localization.Text(d.Name), Localization.Text(d.Description))));
            choices.AddRange(SavedDesigns().Select(d => new Choice(d.Key, d.Name, Localization.Text("Kaydettiğin tasarım"))));
            choices.Add(new Choice(DesignPreset.RandomKey, Localization.Text("Rastgele"), Localization.Text("Her tıklamada tema, çerçeve, animasyon, ışık ve bütün renkler baştan rastgele seçilir.")));
            _designChoice = new ChoiceField(Localization.Text("Hazır tasarım"), DesignSample, choices, key =>
            {
                if (key == DesignPreset.RandomKey)
                {
                    ApplyChange(p => DesignPreset.Randomize(p, _designRandom), false);
                    LoadProfileIntoForm(SelectedProfile());
                    return;
                }
                var preset = FindDesign(key);
                if (preset == null) return;
                ApplyChange(p => preset.ApplyTo(p), false);
                LoadProfileIntoForm(SelectedProfile());
            });
            _designHost.Children.Clear();
            _designHost.Children.Add(_designChoice.Root);
            _designChoice.Root.Margin = new Thickness(0);

            var actions = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
            var save = MakeToolbarBtn(Localization.Text("+ Bu tasarımı kaydet"), false, SaveCurrentDesign);
            save.Margin = new Thickness(0, 0, 6, 0);
            actions.Children.Add(save);
            _deleteDesignBtn = MakeToolbarBtn(Localization.Text("Kaydedilen tasarımı sil"), false, DeleteCurrentDesign);
            _deleteDesignBtn.Visibility = Visibility.Collapsed;
            actions.Children.Add(_deleteDesignBtn);
            _designHost.Children.Add(actions);
            if (open) _designChoice.ExpandForTest(true);
            var p0 = SelectedProfile();
            if (p0 != null) SelectDesignFor(p0);
        }

        private void SelectDesignFor(DockProfile p)
        {
            var look = DesignPreset.All.FirstOrDefault(d => d.Matches(p)) ?? SavedDesigns().FirstOrDefault(d => d.Matches(p));
            _designChoice.Select(look == null ? "Custom" : look.Key, "Custom");
            if (_deleteDesignBtn != null)
                _deleteDesignBtn.Visibility = look != null && look.Key.StartsWith(DesignPreset.SavedPrefix) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SaveCurrentDesign()
        {
            var p = SelectedProfile();
            if (p == null) return;
            string name = AskDesignName(p.Title);
            if (name == null) return;
            SaveDesignAs(p, name);
        }

        internal void SaveDesignAs(DockProfile p, string name)
        {
            var saved = SavedDesigns();
            // Saving under an existing name replaces that look instead of adding a twin.
            saved.RemoveAll(d => string.Equals(d.Name, name, StringComparison.CurrentCultureIgnoreCase));
            saved.Add(DesignPreset.FromProfile(name, p));
            _manager.SaveAll();
            RebuildDesignChoice(true);
        }

        private void DeleteCurrentDesign()
        {
            var p = SelectedProfile();
            if (p == null) return;
            var look = SavedDesigns().FirstOrDefault(d => d.Matches(p));
            if (look == null) return;
            if (MessageBox.Show(this, string.Format(Localization.Text("\"{0}\" tasarımı silinsin mi? Dock'ların görünümü değişmez."), look.Name),
                Localization.Text("Kaydedilen tasarımı sil"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            SavedDesigns().Remove(look);
            _manager.SaveAll();
            RebuildDesignChoice(true);
        }

        private string AskDesignName(string suggestion)
        {
            var dlg = new Window
            {
                Title = Localization.Text("Tasarımı kaydet"), Width = 360, Height = 165,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, ResizeMode = ResizeMode.NoResize,
                Background = BgSurface, Foreground = FgPrimary
            };
            var st = new StackPanel { Margin = new Thickness(16) };
            st.Children.Add(new TextBlock { Text = Localization.Text("Tasarımın adı:"), FontSize = 12.5, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 8) });
            var tb = new TextBox { Text = suggestion ?? "", MaxLength = 40, Background = BgCard, Foreground = FgPrimary, CaretBrush = FgPrimary, BorderBrush = BdSubtle, Padding = new Thickness(8, 6, 8, 6), FontSize = 13 };
            tb.SelectAll();
            st.Children.Add(tb);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = Localization.Text("Kaydet"), Width = 86, Height = 28, IsDefault = true, Background = AccentBtn, Foreground = WpfBrushes.White, BorderThickness = new Thickness(0) };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            row.Children.Add(ok);
            st.Children.Add(row);
            dlg.Content = st;
            dlg.Loaded += (s, e) => tb.Focus();
            if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(tb.Text)) return null;
            return tb.Text.Trim();
        }

        /// <summary>Small preview of a ready-made look: its colors as a soft gradient in the frame's shape.</summary>
        private FrameworkElement DesignSample(string key)
        {
            if (key == DesignPreset.RandomKey)
            {
                var rainbow = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
                string[] hues = { "#FF5E62", "#FFC300", "#3DDC97", "#00B4D8", "#7C3AED", "#FF2BD6" };
                for (int i = 0; i < hues.Length; i++) rainbow.GradientStops.Add(new GradientStop((WpfColor)ColorConverter.ConvertFromString(hues[i]), i / 5.0));
                return new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(9), Background = rainbow,
                    BorderBrush = new SolidColorBrush(WpfColor.FromArgb(70, 255, 255, 255)), BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = "?", Foreground = WpfBrushes.White, FontSize = 17, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            }
            var preset = FindDesign(key);
            if (preset == null)
                return new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(9), BorderBrush = BdSubtle, BorderThickness = new Thickness(1.5), Background = BgSidebar,
                    Child = new TextBlock { Text = "✎", Foreground = FgSecondary, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var cols = preset.PreviewColors.Select(c => NeonPreset.Get(c).Primary).ToList();
            var grad = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
            for (int i = 0; i < cols.Count; i++) grad.GradientStops.Add(new GradientStop(cols[i], cols.Count == 1 ? 0 : i / (double)(cols.Count - 1)));
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 3; i++)
                dots.Children.Add(new Border { Width = 7, Height = 7, Margin = new Thickness(1.5, 0, 1.5, 0), CornerRadius = new CornerRadius(preset.IconShape == "Circle" ? 3.5 : 2),
                    Background = new SolidColorBrush(WpfColor.FromArgb(225, 245, 245, 250)) });
            return new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(9), Background = grad, Child = dots,
                BorderBrush = new SolidColorBrush(WpfColor.FromArgb(70, 255, 255, 255)), BorderThickness = new Thickness(1) };
        }

        private void ApplyChoice(Action<DockProfile> mutate)
        {
            ApplyChange(mutate, false);
            UpdateSelectionHighlights(SelectedProfile());
        }

        private static Canvas BuildMiniFrameIcon(string fk)
        {
            var c = new Canvas { Width = 30, Height = 34, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            var stroke = Accent;
            var dimFill = new SolidColorBrush(WpfColor.FromArgb(45, 56, 189, 248));

            if (fk == "DoubleNeonFrame")
            {
                var b1 = new Border { Width = 22, Height = 28, CornerRadius = new CornerRadius(6), Background = dimFill, BorderBrush = stroke, BorderThickness = new Thickness(1.8) };
                var b2 = new Border { Width = 14, Height = 20, CornerRadius = new CornerRadius(3), Background = WpfBrushes.Transparent, BorderBrush = stroke, BorderThickness = new Thickness(1.0), Opacity = 0.7 };
                Canvas.SetLeft(b1, 4); Canvas.SetTop(b1, 3);
                Canvas.SetLeft(b2, 8); Canvas.SetTop(b2, 7);
                c.Children.Add(b1); c.Children.Add(b2);
            }
            else if (fk == "SplitSideRails")
            {
                var r1 = new Border { Width = 2.8, Height = 26, CornerRadius = new CornerRadius(1.4), Background = stroke };
                var r2 = new Border { Width = 2.8, Height = 26, CornerRadius = new CornerRadius(1.4), Background = stroke };
                var mid = new Border { Width = 14, Height = 26, Background = dimFill };
                Canvas.SetLeft(mid, 8); Canvas.SetTop(mid, 4);
                Canvas.SetLeft(r1, 5); Canvas.SetTop(r1, 4);
                Canvas.SetLeft(r2, 22); Canvas.SetTop(r2, 4);
                c.Children.Add(mid); c.Children.Add(r1); c.Children.Add(r2);
            }
            else if (fk == "OutlineOnly")
            {
                var o = new Border { Width = 20, Height = 28, CornerRadius = new CornerRadius(6), BorderBrush = stroke, BorderThickness = new Thickness(1.1) };
                Canvas.SetLeft(o, 5); Canvas.SetTop(o, 3);
                c.Children.Add(o);
            }
            else if (fk == "DashedNeon")
            {
                var d = new Rectangle { Width = 20, Height = 28, RadiusX = 6, RadiusY = 6, Fill = dimFill, Stroke = stroke, StrokeThickness = 1.8, StrokeDashArray = new DoubleCollection { 2.2, 1.6 } };
                Canvas.SetLeft(d, 5); Canvas.SetTop(d, 3);
                c.Children.Add(d);
            }
            else if (fk == "BevelSlab")
            {
                var bevel = new LinearGradientBrush(WpfColor.FromArgb(200, 255, 255, 255), WpfColor.FromArgb(200, 0, 0, 0), 90);
                var s = new Border { Width = 20, Height = 28, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(WpfColor.FromArgb(120, 90, 96, 120)), BorderBrush = bevel, BorderThickness = new Thickness(1.6),
                    Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 2, Direction = 270, Opacity = 0.6 } };
                Canvas.SetLeft(s, 5); Canvas.SetTop(s, 3);
                c.Children.Add(s);
            }
            else if (fk == "GlassBar")
            {
                var g = new Border { Width = 20, Height = 28, CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(WpfColor.FromArgb(85, 148, 163, 184)) };
                Canvas.SetLeft(g, 5); Canvas.SetTop(g, 3);
                c.Children.Add(g);
            }
            else if (fk == "CornerBrackets")
            {
                var sg = new StreamGeometry();
                using (var ctx = sg.Open())
                {
                    ctx.BeginFigure(new WpfPoint(5, 10), false, false);
                    ctx.LineTo(new WpfPoint(5, 3), true, false);
                    ctx.LineTo(new WpfPoint(25, 3), true, false);
                    ctx.LineTo(new WpfPoint(25, 10), true, false);
                    ctx.BeginFigure(new WpfPoint(5, 24), false, false);
                    ctx.LineTo(new WpfPoint(5, 31), true, false);
                    ctx.LineTo(new WpfPoint(25, 31), true, false);
                    ctx.LineTo(new WpfPoint(25, 24), true, false);
                }
                c.Children.Add(new WpfPath { Data = sg, Stroke = stroke, StrokeThickness = 2.2 });
            }
            else if (fk == "SpineRail")
            {
                var rail = new Border { Width = 3.5, Height = 28, CornerRadius = new CornerRadius(2), Background = stroke };
                Canvas.SetLeft(rail, 22); Canvas.SetTop(rail, 3);
                c.Children.Add(rail);
                for (int y = 7; y <= 23; y += 8)
                {
                    var dot = new Border { Width = 9, Height = 5, CornerRadius = new CornerRadius(2), Background = dimFill, BorderBrush = stroke, BorderThickness = new Thickness(1) };
                    Canvas.SetLeft(dot, 9); Canvas.SetTop(dot, y);
                    c.Children.Add(dot);
                }
            }
            else if (fk == "FloatingIslands")
            {
                for (int y = 3; y <= 23; y += 10)
                {
                    var isl = new Border { Width = 18, Height = 8, CornerRadius = new CornerRadius(3), Background = dimFill, BorderBrush = stroke, BorderThickness = new Thickness(1.4) };
                    Canvas.SetLeft(isl, 6); Canvas.SetTop(isl, y);
                    c.Children.Add(isl);
                }
            }
            else if (fk == "HexTech")
            {
                var pts = new PointCollection { new WpfPoint(10, 3), new WpfPoint(20, 3), new WpfPoint(26, 9), new WpfPoint(26, 25), new WpfPoint(20, 31), new WpfPoint(10, 31), new WpfPoint(4, 25), new WpfPoint(4, 9) };
                c.Children.Add(new Polygon { Points = pts, Fill = dimFill, Stroke = stroke, StrokeThickness = 1.7 });
            }
            else
            {
                double rad = (fk == "CapsulePill") ? 10 : 6;
                var b = new Border { Width = 20, Height = 28, CornerRadius = new CornerRadius(rad), Background = dimFill, BorderBrush = stroke, BorderThickness = new Thickness(1.8) };
                Canvas.SetLeft(b, 5); Canvas.SetTop(b, 3);
                c.Children.Add(b);
            }
            return c;
        }

        private static Border SampleTile(double width, double height, double radius, Brush fill, Brush edge)
        {
            return new Border { Width = width, Height = height, CornerRadius = new CornerRadius(radius),
                Background = fill, BorderBrush = edge, BorderThickness = new Thickness(1.5),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        private static FrameworkElement ThemeSample(string key)
        {
            var t = ThemePalette.Get(key);
            var tile = SampleTile(29, 22, Math.Min(9, t.CornerRadius / 3),
                new LinearGradientBrush(t.BgTop, t.BgBottom, 90), new SolidColorBrush(t.BorderColor));
            tile.Child = SampleTile(12, 12, 3, new SolidColorBrush(t.CardIdleBg), new SolidColorBrush(t.AccentColor));
            return tile;
        }

        private static FrameworkElement LabelSample(string key)
        {
            var g = new Grid { Width = 25, Height = 25 };
            g.Children.Add(SampleTile(key == "Always" ? 15 : 17, key == "Always" ? 15 : 17, 4, BgCardSel, Accent));
            if (key == "Always")
            {
                ((FrameworkElement)g.Children[0]).VerticalAlignment = VerticalAlignment.Top;
                g.Children.Add(new Border { Height = 4, Width = 17, CornerRadius = new CornerRadius(2), Background = Accent, VerticalAlignment = VerticalAlignment.Bottom });
            }
            else if (key == "Hover")
            {
                ((FrameworkElement)g.Children[0]).HorizontalAlignment = HorizontalAlignment.Left;
                g.Children.Add(new Border { Height = 7, Width = 9, CornerRadius = new CornerRadius(2), Background = Accent, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });
            }
            else g.Opacity = 0.55;
            return g;
        }

        private static FrameworkElement ShapeSample(string key)
        {
            double radius = key == "Circle" ? 13 : key == "Sharp" ? 0 : key == "Squircle" ? 7 : key == "Soft" ? 4.5 : key == "Pebble" ? 10 : 4;
            return SampleTile(25, 25, radius, BgCardSel, Accent);
        }

        private static FrameworkElement ShellFillSample(string key)
        {
            Brush fill = BgCardSel;
            if (key == "Transparent") fill = WpfBrushes.Transparent;
            if (key == "Smoked") fill = new SolidColorBrush(WpfColor.FromArgb(150, 18, 20, 26));
            if (key == "Dotted") fill = DockWindow.DotTexture;
            if (key == "TwoTone") fill = DockWindow.TwoTone("#544568", "#204B66");
            if (key == "Custom") fill = MakeRainbowSwatchBrush();
            if (key == "Carbon") fill = DockWindow.CarbonTexture;
            if (key == "Aurora") fill = DockWindow.AuroraFill;
            if (key == "Frost") fill = DockWindow.FrostFill;
            if (key == "Blueprint") fill = DockWindow.GridTexture;
            if (key == "Wallpaper")
            {
                WpfColor? tint = ConfigStore.OverridePath == null ? SystemTheme.WallpaperTint() : null;
                fill = new SolidColorBrush(tint ?? SystemTheme.Tint(70, 120, 90));
            }
            return SampleTile(30, 18, 6, fill, BdActive);
        }

        // Moving thumbnails of the case animations; one shared slow timer runs only while one is on screen.
        private static readonly List<KeyValuePair<FrameworkElement, ShellAnimator>> _animSamples = new List<KeyValuePair<FrameworkElement, ShellAnimator>>();
        private static System.Windows.Threading.DispatcherTimer _animSampleTimer;

        /// <summary>Keeps <paramref name="anim"/> moving while <paramref name="el"/> is on screen (one shared timer for all previews).</summary>
        private static void RegisterAnimSample(FrameworkElement el, ShellAnimator anim)
        {
            var entry = new KeyValuePair<FrameworkElement, ShellAnimator>(el, anim);
            _animSamples.Add(entry);
            el.Unloaded += (s, e) => _animSamples.Remove(entry);
            el.Loaded += (s, e) => { if (!_animSamples.Contains(entry)) _animSamples.Add(entry); StartAnimSampleTimer(); };
            el.IsVisibleChanged += (s, e) => { if (el.IsVisible) StartAnimSampleTimer(); };
            if (el.IsVisible) StartAnimSampleTimer();
        }

        private static void StartAnimSampleTimer()
        {
            if (_animSampleTimer == null)
            {
                _animSampleTimer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
                _animSampleTimer.Tick += (s2, e2) =>
                {
                    bool any = false;
                    for (int i = _animSamples.Count - 1; i >= 0; i--)
                    {
                        if (SmoothScroll.IsScrolling) { any = true; break; } // previews wait while the page glides
                        var pair = _animSamples[i];
                        if (!pair.Key.IsVisible) continue;
                        any = true;
                        pair.Value.Step(0.04 * _animSampleSpeed);
                    }
                    if (!any) _animSampleTimer.Stop();
                };
            }
            if (!_animSampleTimer.IsEnabled) _animSampleTimer.Start();
        }

        private static double _animSampleSpeed = 1.0;

        /// <summary>Case animation modes in gallery order: key, name, what it looks like.</summary>
        private static readonly string[][] ShellAnimInfo =
        {
            new[] { "Aurora", "Kuzey ışıkları akışı", "Dalgalanan renkli perdeler kasa boyunca süzülür." },
            new[] { "Plasma", "Plazma", "Yumuşak renk lekeleri yavaşça yüzer ve karışır." },
            new[] { "Waves", "Renk dalgaları", "Seçtiğin renkler katman katman dalgalanır." },
            new[] { "RgbFlow", "RGB akış", "Renkler kasa boyunca kesintisiz akar." },
            new[] { "Marquee", "Neon şeritler", "Eğik renkli şeritler kasa boyunca kayar." },
            new[] { "Breathe", "Nefes alan geçiş", "Renk geçişi yavaşça parlayıp söner." },
            new[] { "Sweep", "Işık süzülmesi", "Renk geçişinin üstünden ara ara yumuşak bir parıltı geçer." },
            new[] { "Visor", "Tarayıcı", "Parlak ışık çekirdeği izini bırakarak fareyi takip eder; fare uzaktayken ortada salınır." },
            new[] { "Comet", "Kuyruklu yıldız", "Uzun kuyruklu ışıklar kasada kıvrılarak tur atar." },
            new[] { "Equalizer", "Ekolayzır", "Müzik çubukları gibi inip kalkan renkli sütunlar." },
            new[] { "Fire", "Alev", "Alttan seçtiğin renklerde alev dilleri titreşir." },
            new[] { "Rain", "Işık yağmuru", "İnce ışık çizgileri aşağı doğru akar." },
            new[] { "Bubbles", "Baloncuklar", "Parlak kabarcıklar salınarak yukarı yükselir." },
            new[] { "Ripple", "Su halkaları", "Rastgele yerlere düşen damlalar genişleyen halkalar açar." },
            new[] { "Fireflies", "Ateş böcekleri", "Seçtiğin renklerde küçük ışıklar yavaşça süzülür." },
            new[] { "Stars", "Yıldızlı gece", "Koyu gökte küçük yıldızlar parıldar." },
            new[] { "Mosaic", "Mozaik", "Karolar rastgele seçtiğin renklerde yanıp söner." },
            new[] { "Lava", "Lav lambası", "Sıcak, parlak damlalar yavaşça yükselip alçalır." },
            new[] { "GlassRain", "Camda yağmur", "Buğulu ışıkların önünde damlalar camdan ağır ağır süzülür." },
            new[] { "Sea", "Sakin deniz", "Açık gökyüzünün altında yavaş dalgalar ve alçak bir güneş." },
            new[] { "Leaves", "Yapraklar", "Renkli yapraklar dönerek yavaşça süzülür." },
        };

        private Border _updateBadge;
        internal bool UpdateBadgeShownForTest { get { return _updateBadge != null && _updateBadge.Visibility == Visibility.Visible; } }

        private static string ShellAnimName(string key)
        {
            foreach (var m in ShellAnimInfo) if (string.Equals(m[0], key, StringComparison.OrdinalIgnoreCase)) return Localization.Text(m[1]);
            return Localization.Text("Kapalı");
        }

        private FrameworkElement BuildShellAnimGallery()
        {
            _shellAnimGallery = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-4, 0, -4, 8) };
            return _shellAnimGallery;
        }

        /// <summary>
        /// Rebuilds the gallery cards so every preview moves with the dock's own colors, amount and direction.
        /// Skipped when nothing that changes the previews has changed.
        /// </summary>
        private void RefreshShellAnimGallery(DockProfile p)
        {
            if (_shellAnimGallery == null || p == null) return;
            var keys = p.EnsureShellAnimColors();
            double amount = (p.ShellAnimAmount <= 0 ? 100 : p.ShellAnimAmount) / 100.0;
            // Previews stay a little brighter than very soft docks, so each mode's character still shows.
            double bright = Math.Max(0.6, p.ShellAnimIntensity / 100.0);
            _animSampleSpeed = Math.Max(0.2, Math.Min(3.0, p.ShellAnimSpeedPercent / 100.0));
            bool vert = p.IsVertical;
            string sig = string.Join(",", keys) + "|" + amount + "|" + p.ShellAnimReverse + "|" + bright + "|" + vert;
            if (sig != _shellAnimGallerySig)
            {
                _shellAnimGallerySig = sig;
                var cols = keys.Select(k => NeonPreset.Get(k).Primary).ToList();
                _shellAnimGallery.Children.Clear();
                _shellAnimCards.Clear();
                // A vertical dock gets tall previews, so each mode shows as it will on that dock.
                _shellAnimGallery.Columns = vert ? 6 : 2;
                _shellAnimGallery.Children.Add(MakeShellAnimCard("Off", Localization.Text("Kapalı"), Localization.Text("Kasa sabit dolgusuyla kalır."), null, vert));
                foreach (var m in ShellAnimInfo)
                {
                    var anim = vert
                        ? new ShellAnimator(m[0], cols, true, 46, 200, 1.5, new ShellAnimOptions { Intensity = bright, Amount = amount, Reverse = p.ShellAnimReverse, NoIconLane = true })
                        : new ShellAnimator(m[0], cols, false, 236, 46, 1.5, new ShellAnimOptions { Intensity = bright, Amount = amount, Reverse = p.ShellAnimReverse, NoIconLane = true });
                    _shellAnimGallery.Children.Add(MakeShellAnimCard(m[0], Localization.Text(m[1]), Localization.Text(m[2]), anim, vert));
                }
            }
            string cur = ShellAnimator.IsOn(p.ShellAnimation) ? p.ShellAnimation : "Off";
            foreach (var kv in _shellAnimCards)
            {
                bool sel = string.Equals(kv.Key, cur, StringComparison.OrdinalIgnoreCase);
                kv.Value.BorderBrush = sel ? Accent : BdSubtle;
                kv.Value.Background = sel ? BgCardSel : BgCard;
            }
            if (_shellAnimSectionValue != null)
            {
                _shellAnimSectionValue.Text = ShellAnimName(cur);
                string detail = Localization.Text("Kasa sabit dolgusuyla kalır.");
                foreach (var m in ShellAnimInfo) if (string.Equals(m[0], cur, StringComparison.OrdinalIgnoreCase)) detail = Localization.Text(m[2]);
                _shellAnimHeaderDetail.Text = detail;
                string tsig = sig + "|" + cur;
                if (tsig != _shellAnimThumbSig)
                {
                    _shellAnimThumbSig = tsig;
                    if (cur == "Off") { _shellAnimHeaderThumb.Background = BgSidebar; }
                    else
                    {
                        var thumbAnim = new ShellAnimator(cur, keys.Select(k => NeonPreset.Get(k).Primary).ToList(), false, 96, 60, 1.5,
                            new ShellAnimOptions { Intensity = bright, Amount = amount, Reverse = p.ShellAnimReverse, NoIconLane = true });
                        _shellAnimHeaderThumb.Background = thumbAnim.Brush;
                        RegisterAnimSample(_shellAnimHeaderThumb, thumbAnim);
                    }
                }
            }
        }

        private Border MakeShellAnimCard(string key, string name, string desc, ShellAnimator anim, bool vertical)
        {
            var preview = new Border
            {
                Height = vertical ? 200 : 46, Width = vertical ? 46 : double.NaN, CornerRadius = new CornerRadius(vertical ? 14 : 8), ClipToBounds = true,
                Background = anim != null ? (Brush)anim.Brush : BgSidebar,
                BorderBrush = BdSubtle, BorderThickness = new Thickness(1)
            };
            if (anim == null)
                preview.Child = new TextBlock { Text = "—", Foreground = FgDim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            else RegisterAnimSample(preview, anim);
            var body = new StackPanel();
            body.Children.Add(preview);
            body.Children.Add(new TextBlock { Text = name, FontSize = vertical ? 11.5 : 12.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary, Margin = new Thickness(2, 7, 2, 1),
                TextWrapping = vertical ? TextWrapping.Wrap : TextWrapping.NoWrap, TextAlignment = vertical ? TextAlignment.Center : TextAlignment.Left,
                Height = vertical ? 32 : double.NaN, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!vertical)
                body.Children.Add(new TextBlock { Text = desc, FontSize = 11, Foreground = FgSecondary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 0), Height = 30 });
            var card = new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(8), Margin = new Thickness(4),
                Background = BgCard, BorderBrush = BdSubtle, BorderThickness = new Thickness(1.5), Cursor = Cursors.Hand, Child = body
            };
            if (vertical) card.ToolTip = desc;
            card.MouseLeftButtonUp += (s, e) =>
            {
                ApplyChoice(p => p.ShellAnimation = key);
                RefreshAuraDynamicControls(SelectedProfile());
                RefreshShellAnimColors(SelectedProfile());
            };
            _shellAnimCards[key] = card;
            return card;
        }

        private System.Windows.Threading.DispatcherTimer _shellAnimGalleryTimer;

        /// <summary>Rebuilds the previews shortly after a slider stops moving, so dragging stays smooth.</summary>
        private void QueueShellAnimGalleryRefresh()
        {
            if (_shellAnimGalleryTimer == null)
            {
                _shellAnimGalleryTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
                _shellAnimGalleryTimer.Tick += (s, e) => { _shellAnimGalleryTimer.Stop(); RefreshShellAnimGallery(SelectedProfile()); };
            }
            _shellAnimGalleryTimer.Stop();
            _shellAnimGalleryTimer.Start();
        }

        /// <summary>Speed, brightness, amount and direction of the case animation; shown while one is on.</summary>
        /// <summary>
        /// The case animation block, laid out like the other picker cards: a header card with a live preview of the
        /// chosen mode, the mode gallery that folds open under it, and right below the header the chosen mode's own
        /// colors and motion settings in one calm card.
        /// </summary>
        private FrameworkElement BuildShellAnimPicker()
        {
            var root = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            _shellAnimHeaderThumb = new Border { Width = 64, Height = 40, CornerRadius = new CornerRadius(8), ClipToBounds = true, Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center, BorderBrush = BdSubtle, BorderThickness = new Thickness(1), IsHitTestVisible = false };
            _shellAnimSectionValue = new TextBlock { Foreground = FgPrimary, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            _shellAnimHeaderDetail = new TextBlock { Foreground = FgSecondary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock { Text = Localization.Text("Kasa animasyonu"), Foreground = FgSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
            text.Children.Add(_shellAnimSectionValue);
            text.Children.Add(_shellAnimHeaderDetail);
            _shellAnimChevron = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3,5 L 7,9 L 11,5"), Stroke = FgSecondary, StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new WpfPoint(0.5, 0.5), Margin = new Thickness(12, 0, 2, 0)
            };
            var layout = new DockPanel();
            DockPanel.SetDock(_shellAnimChevron, Dock.Right);
            layout.Children.Add(_shellAnimChevron);
            DockPanel.SetDock(_shellAnimHeaderThumb, Dock.Left);
            layout.Children.Add(_shellAnimHeaderThumb);
            layout.Children.Add(text);
            _shellAnimHeader = new Button { Content = layout, Template = ChoiceField.CardTemplate, Background = BgCard, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                BorderBrush = BdSubtle, BorderThickness = new Thickness(1), Padding = new Thickness(14, 11, 14, 11), Cursor = Cursors.Hand };
            System.Windows.Automation.AutomationProperties.SetName(_shellAnimHeader, Localization.Text("Kasa animasyonu"));
            _shellAnimHeader.Click += (s, e) => ExpandShellAnimGallery(_shellAnimGalleryHost.Visibility != Visibility.Visible);
            root.Children.Add(_shellAnimHeader);

            _shellAnimGalleryHost = new Border { Child = BuildShellAnimGallery(), Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            root.Children.Add(_shellAnimGalleryHost);

            // The chosen mode's settings sit right under it: colors first, then motion.
            _shellAnimOptionsCard = new Border
            {
                Background = BgSidebar, BorderBrush = BdSubtle, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 14, 16, 10), Margin = new Thickness(0, 6, 0, 0)
            };
            var opts = new StackPanel();
            opts.Children.Add(BuildShellAnimColorPanel());
            opts.Children.Add(new Border { Height = 1, Background = BdSubtle, Margin = new Thickness(0, 12, 0, 8), Opacity = 0.7 });
            opts.Children.Add(BuildShellAnimSettings());
            _shellAnimOptionsCard.Child = opts;
            root.Children.Add(_shellAnimOptionsCard);
            root.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape || _shellAnimGalleryHost.Visibility != Visibility.Visible) return;
                ExpandShellAnimGallery(false);
                _shellAnimHeader.Focus();
                e.Handled = true;
            };
            return root;
        }

        private void ExpandShellAnimGallery(bool open)
        {
            _shellAnimGalleryHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            _shellAnimChevron.RenderTransform = open ? new RotateTransform(180) : null;
            _shellAnimChevron.Stroke = open ? Accent : FgSecondary;
            _shellAnimHeader.BorderBrush = open ? BdActive : BdSubtle;
        }

        /// <summary>Small headings inside the settings card.</summary>
        private static TextBlock MakeMiniHeading(string text)
        {
            return new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = FgDim, Margin = new Thickness(0, 0, 0, 6) };
        }

        private FrameworkElement BuildShellAnimSettings()
        {
            _shellAnimSettings = new StackPanel();
            _shellAnimSettings.Children.Add(MakeMiniHeading(Localization.Text("HAREKET")));
            var card = new Border();
            var stack = new StackPanel();
            stack.Children.Add(MakeModernSliderRow(Localization.Text("Animasyon hızı"), 20, 300, "%", true, out _shellAnimSpeedSlider, out _shellAnimSpeedVal, v =>
            {
                ApplyChange(p => p.ShellAnimSpeedPercent = (int)v, false);
                _animSampleSpeed = Math.Max(0.2, v / 100.0);
            }));
            stack.Children.Add(MakeModernSliderRow(Localization.Text("Parlaklık"), 25, 100, "%", true, out _shellAnimBrightSlider, out _shellAnimBrightVal, v =>
            {
                ApplyChange(p => p.ShellAnimIntensity = (int)v, false);
                QueueShellAnimGalleryRefresh();
            }));
            stack.Children.Add(MakeModernSliderRow(Localization.Text("Parça miktarı"), 30, 200, "%", true, out _shellAnimAmountSlider, out _shellAnimAmountVal, v =>
            {
                ApplyChange(p => p.ShellAnimAmount = (int)v, false);
                QueueShellAnimGalleryRefresh();
            }));
            var dir = new DockPanel { Margin = new Thickness(0, 6, 0, 4) };
            _shellAnimReverseSwitch = new PillSwitch(v =>
            {
                ApplyChange(p => p.ShellAnimReverse = v, false);
                RefreshShellAnimGallery(SelectedProfile());
            });
            DockPanel.SetDock(_shellAnimReverseSwitch.Root, Dock.Right);
            dir.Children.Add(_shellAnimReverseSwitch.Root);
            dir.Children.Add(new TextBlock { Text = Localization.Text("Ters yönde akış"), Foreground = FgPrimary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(dir);
            card.Child = stack;
            _shellAnimSettings.Children.Add(card);
            return _shellAnimSettings;
        }

        /// <summary>Ready-made color sets for the case animation.</summary>
        private static readonly string[][] ShellAnimPalettes =
        {
            new[] { "Neon", "#00F0FF", "#FF2BD6", "#7C3AED" },
            new[] { "Gün batımı", "#FF5E62", "#FF9966", "#FFD166", "#C2185B" },
            new[] { "Okyanus", "#00B4D8", "#0077B6", "#48CAE4", "#90E0EF" },
            new[] { "Orman", "#2D6A4F", "#52B788", "#95D5B2", "#D8F3DC" },
            new[] { "Ateş", "#FF4800", "#FF8A00", "#FFC300", "#D00000" },
            new[] { "Buz", "#E0FBFC", "#9AD1F5", "#5BC0EB", "#3A86FF" },
            new[] { "Pastel", "#FFADAD", "#FFD6A5", "#CAFFBF", "#9BF6FF", "#BDB2FF" },
            new[] { "Synthwave", "#F72585", "#7209B7", "#3A0CA3", "#4CC9F0" },
            new[] { "Altın", "#FFD700", "#FFB300", "#FFF1A8" },
            new[] { "Gökkuşağı", "#FF0000", "#FF8000", "#FFFF00", "#00FF00", "#00C8FF", "#3A3AFF", "#C000FF" },
            new[] { "Tek renk", "#E6E6E6", "#8C8C8C" },
            new[] { "Kuzey ışıkları", "#00FFA3", "#03E1FF", "#7C3AED", "#DC1FFF" },
            new[] { "Galaksi", "#2E1A87", "#7B2CBF", "#C77DFF", "#48BFE3", "#F72585" },
            new[] { "Lav", "#FF2400", "#FF5F00", "#FFB000", "#8B0000" },
            new[] { "Sakura", "#FFB7C5", "#FF8FAB", "#FB6F92", "#FFE5EC" },
            new[] { "Siber", "#00FFF0", "#FF00E5", "#FFE600", "#00FF66" },
            new[] { "Çöl", "#E9C46A", "#F4A261", "#E76F51", "#C08552" },
            new[] { "Derin deniz", "#03045E", "#0077B6", "#00B4D8", "#2EC4B6" },
            new[] { "Vaporwave", "#FF71CE", "#01CDFE", "#05FFA1", "#B967FF", "#FFFB96" },
            new[] { "Matrix", "#00FF41", "#008F11", "#39FF14" },
            new[] { "Sonbahar", "#9B2226", "#BB3E03", "#EE9B00", "#CA6702" },
            new[] { "Lavanta", "#B8A1FF", "#9D8DF1", "#D6CCFF", "#7F6CF0" },
            new[] { "Tropikal", "#FF6B6B", "#FFD93D", "#6BCB77", "#4D96FF" },
            new[] { "Ay ışığı", "#C9D6FF", "#E2E2E2", "#8EA7E9", "#5D6D9B" },
            new[] { "Şeker", "#FF9CEE", "#B28DFF", "#97A2FF", "#AFF8DB" },
        };

        private FrameworkElement BuildShellAnimPalettes()
        {
            return BuildColorPalettes(colors =>
            {
                ApplyChange(pr => pr.ShellAnimColors = new List<string>(colors), false);
                _shellAnimColorIndex = 0;
                RefreshShellAnimColors(SelectedProfile());
            });
        }

        /// <summary>Ready palette buttons; <paramref name="apply"/> gets the palette's colors as hex keys.</summary>
        private FrameworkElement BuildColorPalettes(Action<List<string>> apply)
        {
            var block = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
            block.Children.Add(new TextBlock { Text = Localization.Text("Hazır paletler"), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 0, 0, 7) });
            var wrap = new WrapPanel();
            block.Children.Add(wrap);
            foreach (var pal in ShellAnimPalettes)
            {
                var colors = pal.Skip(1).ToList();
                var grad = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0.5), EndPoint = new WpfPoint(1, 0.5) };
                for (int i = 0; i < colors.Count; i++)
                    grad.GradientStops.Add(new GradientStop((WpfColor)ColorConverter.ConvertFromString(colors[i]), colors.Count == 1 ? 0 : i / (double)(colors.Count - 1)));
                // Compact gradient pills; the name shows on hover, which keeps 25 palettes to a couple of quiet rows.
                var btn = new Border
                {
                    Width = 46, Height = 22, Margin = new Thickness(0, 0, 7, 7),
                    CornerRadius = new CornerRadius(11), Background = grad, BorderBrush = BdSubtle, BorderThickness = new Thickness(1.5), Cursor = Cursors.Hand
                };
                btn.MouseEnter += (s, e) => btn.BorderBrush = Accent;
                btn.MouseLeave += (s, e) => btn.BorderBrush = BdSubtle;
                btn.ToolTip = Localization.Text(pal[0]);
                btn.MouseLeftButtonUp += (s, e) => apply(colors);
                wrap.Children.Add(btn);
            }
            return block;
        }
        private static FrameworkElement SurfaceSample(string key)
        {
            Brush fill = key == "Transparent" || key == "Outline" ? WpfBrushes.Transparent
                : key == "Frosted" ? (Brush)DockWindow.FrostedSurface : key == "TintedGlass" ? BgCardSel
                : key == "AccentFill" ? new SolidColorBrush(WpfColor.FromRgb(88, 60, 130))
                : key == "Pearl" ? new SolidColorBrush(WpfColor.FromRgb(240, 242, 248)) : BgDeep;
            var tile = SampleTile(26, 26, 6, fill, key == "Transparent" ? WpfBrushes.Transparent : key == "Outline" ? Accent : BdActive);
            tile.Child = SampleTile(9, 9, 3, Accent, Accent);
            return tile;
        }

        private static readonly WpfColor[] SampleColors = { Colors.DeepSkyBlue, Colors.Orchid, Colors.Gold };

        private static FrameworkElement AuraSample(string key)
        {
            var brush = new LinearGradientBrush();
            for (int i = 0; i <= 12; i++)
            {
                double u = i / 12.0, alpha;
                // Breathing modes are shown mid-breath so the card reads as lit, not as the dim end of the cycle.
                double phase = key == "SingleBreathe" ? 2.4 : 0.7;
                var color = AuraColorMath.SampleZone(key, u, phase, SampleColors, SampleColors.Length,
                    0.55, 0.85, 0.45, 0.4, out alpha);
                brush.GradientStops.Add(new GradientStop(color, u));
            }
            return SampleTile(28, 19, 5, BgDeep, key == "Off" ? (Brush)BdSubtle : brush);
        }

        private static FrameworkElement RimSample(string key)
        {
            if (key == "LaserBrackets") return BuildMiniFrameIcon("CornerBrackets");
            if (key == "DashedOrbit")
                return new Rectangle { Width = 24, Height = 24, RadiusX = 6, RadiusY = 6, Fill = BgDeep, Stroke = Accent, StrokeThickness = 1.8,
                    StrokeDashArray = new DoubleCollection { 2.4, 1.6 }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Brush edge = Accent;
            if (key == "None") edge = BdSubtle;
            else if (key == "RainbowSpin" || key == "AuraSync") edge = MakeRainbowSwatchBrush();
            else if (key == "CometTail" || key == "HoverComet" || key == "CustomRingSpin")
                edge = new LinearGradientBrush(key == "CustomRingSpin" ? Colors.DeepSkyBlue : Colors.Transparent, Colors.Orchid, 35);
            else if (key == "TwinComet")
            {
                var twin = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
                twin.GradientStops.Add(new GradientStop(Colors.Orchid, 0.0));
                twin.GradientStops.Add(new GradientStop(Colors.Transparent, 0.45));
                twin.GradientStops.Add(new GradientStop(Colors.Transparent, 0.55));
                twin.GradientStops.Add(new GradientStop(Colors.DeepSkyBlue, 1.0));
                edge = twin;
            }
            var tile = SampleTile(24, 24, 6, key == "LiquidNeonFill" ? BgCardSel : BgDeep, edge);
            if (key == "HeartbeatPulse") tile.BorderThickness = new Thickness(3);
            if (key == "SoftBreathing") tile.Opacity = 0.65;
            if (key == "HoverGlow") tile.BorderBrush = new LinearGradientBrush(Colors.Transparent, Colors.Orchid, 90);
            if (key == "ColorTwinkle") tile.Child = new TextBlock { Text = "✦✧", FontSize = 10, Foreground = Accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (key == "Twinkle") tile.Child = new TextBlock { Text = "✦", FontSize = 11, Foreground = Accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            return tile;
        }

        private static FrameworkElement MotionSample(string key)
        {
            var group = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bool lifted = key == "MacClassicLift" || key == "Hybrid3DFloat" || key == "HopHover";
            bool barrel = key == "Barrel3D" || key == "Hybrid3DWave" || key == "Hybrid3DFloat";
            for (int i = 0; i < 3; i++)
            {
                double size = i == 1 && key != "GlowFocus" && key != "Auto" && key != "Breeze" ? 12 : barrel && i != 1 ? 5 : 7;
                if (key == "FishEye") size = i == 1 ? 15 : 6;
                var tile = SampleTile(size, size, 2, i == 1 ? Accent : BgCardSel, BdActive);
                tile.Margin = new Thickness(0, 0, 1, lifted && i == 1 ? 8 : key == "Breeze" ? (i == 0 ? 4 : i == 2 ? 2 : 0) : 0);
                if (key == "SpotlightZoom" && i != 1) tile.Opacity = 0.45;
                group.Children.Add(tile);
            }
            return group;
        }

        private sealed class Choice
        {
            public readonly string Key, Label, Description;
            public Choice(string key, string label, string description = "")
            { Key = key; Label = label; Description = description; }
        }

        /// <summary>
        /// A setting with a few named options. Closed, it is a card showing the current option with its picture and
        /// explanation; open, the options appear as a grid of picture cards to pick from.
        /// </summary>
        private sealed class ChoiceField
        {
            public readonly StackPanel Root = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            private readonly Choice[] _choices;
            private readonly Func<string, FrameworkElement> _preview;
            private readonly Border _optionsHost;
            private readonly UniformGrid _options = new UniformGrid { Columns = 2 };
            private readonly Dictionary<string, Button> _rows = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
            private readonly Button _header;
            private readonly Border _thumb = new Border { Width = 40, Height = 40, Margin = new Thickness(0, 0, 14, 0), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
            private readonly TextBlock _value = new TextBlock { Foreground = FgPrimary, FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            private readonly TextBlock _detail = new TextBlock { Foreground = FgSecondary, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            private static readonly Geometry Chevron = Geometry.Parse("M 3,5 L 7,9 L 11,5");
            private readonly WpfPath _chevron = new WpfPath
            {
                Data = Chevron, Stroke = FgSecondary, StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(0.5, 0.5)
            };
            internal static readonly ControlTemplate CardTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    TargetType='Button'><Border Name='surface' Background='{TemplateBinding Background}' CornerRadius='10'
                    BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'
                    Padding='{TemplateBinding Padding}'><ContentPresenter /></Border><ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Background' Value='#2C2838'/></Trigger>
                    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#D2B3FF'/></Trigger>
                    </ControlTemplate.Triggers></ControlTemplate>");

            public ChoiceField(string label, Func<string, FrameworkElement> preview, IEnumerable<Choice> choices, Action<string> apply)
            {
                _choices = choices.ToArray();
                _preview = preview;

                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = label, Foreground = FgSecondary, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2) });
                text.Children.Add(_value);
                text.Children.Add(_detail);
                var layout = new DockPanel();
                DockPanel.SetDock(_chevron, Dock.Right);
                _chevron.Margin = new Thickness(12, 0, 2, 0);
                layout.Children.Add(_chevron);
                if (preview != null)
                {
                    DockPanel.SetDock(_thumb, Dock.Left);
                    layout.Children.Add(_thumb);
                }
                layout.Children.Add(text);
                _header = MakeCard(layout, BgCard, BdSubtle, new Thickness(14, 11, 14, 11));
                System.Windows.Automation.AutomationProperties.SetName(_header, label);
                _header.Click += (sender, args) => Expand(_optionsHost.Visibility != Visibility.Visible);
                Root.Children.Add(_header);

                _optionsHost = new Border { Child = _options, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
                // Option cards keep a readable width: two columns on a narrow page, more when there is room.
                _optionsHost.SizeChanged += (s, e) =>
                {
                    int cols = Math.Max(1, Math.Min(4, (int)(e.NewSize.Width / 230)));
                    if (_options.Columns != cols) _options.Columns = cols;
                };
                Root.Children.Add(_optionsHost);

                foreach (var choice in _choices)
                {
                    var row = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    row.Children.Add(new TextBlock { Text = choice.Label, Foreground = FgPrimary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                    if (!string.IsNullOrWhiteSpace(choice.Description))
                        row.Children.Add(new TextBlock { Text = choice.Description, Foreground = FgSecondary, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
                    var content = new DockPanel();
                    if (preview != null)
                    {
                        var thumbnail = new Border { Width = 36, Height = 36, Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Top,
                            Child = preview(choice.Key), IsHitTestVisible = false };
                        DockPanel.SetDock(thumbnail, Dock.Left);
                        content.Children.Add(thumbnail);
                    }
                    content.Children.Add(row);
                    var button = MakeCard(content, BgSidebar, BdSubtle, new Thickness(11, 10, 11, 10));
                    button.Margin = new Thickness(0, 0, 6, 6);
                    button.VerticalAlignment = VerticalAlignment.Stretch;
                    System.Windows.Automation.AutomationProperties.SetName(button, choice.Label);
                    // The list stays open after a pick; only the user folds it (header click or Esc).
                    button.Click += (sender, args) => apply(choice.Key);
                    _rows.Add(choice.Key, button);
                    _options.Children.Add(button);
                }
                Root.PreviewKeyDown += (sender, args) =>
                {
                    if (args.Key != Key.Escape || _optionsHost.Visibility != Visibility.Visible) return;
                    Expand(false);
                    _header.Focus();
                    args.Handled = true;
                };
            }

            private static Button MakeCard(UIElement content, Brush background, Brush border, Thickness padding)
            {
                return new Button { Content = content, Template = CardTemplate, Background = background, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    BorderBrush = border, BorderThickness = new Thickness(1), Padding = padding, Cursor = Cursors.Hand };
            }

            internal void ExpandForTest(bool expanded) { Expand(expanded); }

            private void Expand(bool expanded)
            {
                _optionsHost.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
                _chevron.RenderTransform = expanded ? new RotateTransform(180) : null;
                _chevron.Stroke = expanded ? Accent : FgSecondary;
                _header.BorderBrush = expanded ? BdActive : BdSubtle;
            }

            public void Select(string key, string fallback)
            {
                Choice choice = _choices.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)) ??
                    _choices.FirstOrDefault(c => string.Equals(c.Key, fallback, StringComparison.OrdinalIgnoreCase));
                _value.Text = choice == null ? "" : choice.Label;
                _detail.Text = choice == null ? "" : choice.Description;
                _detail.Visibility = string.IsNullOrWhiteSpace(_detail.Text) ? Visibility.Collapsed : Visibility.Visible;
                if (_preview != null) _thumb.Child = choice == null ? null : _preview(choice.Key);
                foreach (var row in _rows)
                {
                    bool active = choice != null && row.Key == choice.Key;
                    row.Value.Background = active ? BgCardSel : BgSidebar;
                    row.Value.BorderBrush = active ? Accent : BdSubtle;
                }
            }
        }

        private void TriggerSelectedDockIndicatorPreview()
        {
            var p = SelectedProfile();
            if (p == null) return;
            var w = _manager.GetWindow(p.Id);
            if (w != null) w.TriggerIndicatorPreview(2.6);
        }

        private static readonly ControlTemplate ToolbarTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
                <Border Name='surface' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                    BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}' CornerRadius='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}'>
                    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#A789D0'/></Trigger>
                    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#9865CF'/></Trigger>
                </ControlTemplate.Triggers></ControlTemplate>");

        private Button MakeToolbarBtn(string text, bool primary, Action onClick)
        {
            var button = new Button
            {
                Content = text, Template = ToolbarTemplate, Tag = new CornerRadius(5),
                FontSize = 11.5, FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = primary ? FgOnAccent : FgPrimary, Background = primary ? AccentBtn : BgCard,
                BorderBrush = primary ? AccentBtn : BdSubtle, BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand
            };
            button.Click += (sender, args) => onClick();
            return button;
        }

        private Border MakeOrientCard(string label, Action onClick)
        {
            var txt = new TextBlock { Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var bd = new Border
            {
                Background = BgCard, BorderBrush = BdSubtle, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5), Height = 36, Cursor = Cursors.Hand, Child = txt
            };
            bd.MouseLeftButtonUp += (s, e) => onClick();
            return bd;
        }

        private Border MakeSwitchCard(string title, string sub, out PillSwitch sw, Action<bool> onChange)
        {
            sw = new PillSwitch(v => { if (!_loading) onChange(v); });
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            st.Children.Add(new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = FgPrimary });
            st.Children.Add(new TextBlock { Text = sub, FontSize = 10.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(st, 0);
            g.Children.Add(st);

            Grid.SetColumn(sw.Root, 1);
            g.Children.Add(sw.Root);

            return new Border
            {
                Background = BgCard, BorderBrush = BdSubtle, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 10, 13, 10),
                Margin = new Thickness(0, 0, 10, 9), Child = g
            };
        }

        /// <summary>The case animation's own colors: a chip per color (click to pick it), add/remove, and a palette.</summary>
        private Border BuildShellAnimColorPanel()
        {
            _shellAnimColorPanel = new Border();
            var panel = new StackPanel();
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = true };
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            _shellAnimAddColor = MakeToolbarBtn(Localization.Text("+ Renk Ekle"), true, () =>
            {
                var p = SelectedProfile();
                if (p == null || p.EnsureShellAnimColors().Count >= 7) return;
                string next = NextShellAnimColor(p.ShellAnimColors);
                ApplyChange(pr => { if (pr.EnsureShellAnimColors().Count < 7) pr.ShellAnimColors.Add(next); }, false);
                _shellAnimColorIndex = p.ShellAnimColors.Count - 1;
                RefreshShellAnimColors(p);
            });
            _shellAnimAddColor.Margin = new Thickness(0, 0, 6, 0);
            _shellAnimRemoveColor = MakeToolbarBtn(Localization.Text("− Seçili Rengi Çıkar"), false, () =>
            {
                var p = SelectedProfile();
                if (p == null || p.EnsureShellAnimColors().Count <= 1) return;
                int idx = Math.Max(0, Math.Min(p.ShellAnimColors.Count - 1, _shellAnimColorIndex));
                ApplyChange(pr => { if (pr.EnsureShellAnimColors().Count > 1 && idx < pr.ShellAnimColors.Count) pr.ShellAnimColors.RemoveAt(idx); }, false);
                _shellAnimColorIndex = Math.Min(idx, p.ShellAnimColors.Count - 1);
                RefreshShellAnimColors(p);
            });
            actions.Children.Add(_shellAnimAddColor);
            actions.Children.Add(_shellAnimRemoveColor);
            DockPanel.SetDock(actions, Dock.Right);
            header.Children.Add(actions);
            var title = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            title.Children.Add(new TextBlock { Text = Localization.Text("RENKLER"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = FgDim, VerticalAlignment = VerticalAlignment.Center });
            _shellAnimColorCount = new TextBlock { FontSize = 11, Foreground = FgDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            title.Children.Add(_shellAnimColorCount);
            header.Children.Add(title);
            panel.Children.Add(header);

            _shellAnimColorChips = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            panel.Children.Add(_shellAnimColorChips);
            panel.Children.Add(BuildShellAnimPalettes());
            // The full swatch list stays folded until a color chip is clicked, so the card stays calm.
            var swatchPanel = new StackPanel();
            _shellAnimSwatchHost = new Border { Child = swatchPanel, Visibility = Visibility.Collapsed };
            panel.Children.Add(_shellAnimSwatchHost);
            swatchPanel.Children.Add(new TextBlock { Text = Localization.Text("Bir rengi seç, sonra aşağıdan yenisini tıkla:"), FontSize = 11.5, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 7) });

            var palette = new WrapPanel();
            Action<string> setColor = key =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                int idx = Math.Max(0, Math.Min(p.EnsureShellAnimColors().Count - 1, _shellAnimColorIndex));
                ApplyChange(pr => { if (idx < pr.EnsureShellAnimColors().Count) pr.ShellAnimColors[idx] = key; }, false);
                RefreshShellAnimColors(p);
            };
            TextBlock customTxt;
            palette.Children.Add(MakeCustomRgbButton(out customTxt, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                int idx = Math.Max(0, Math.Min(p.EnsureShellAnimColors().Count - 1, _shellAnimColorIndex));
                string hex = RgbPickerDialog.PickColor(this, Localization.Text("Animasyon renkleri") + " " + (idx + 1), NeonPreset.Get(p.ShellAnimColors[idx]).Primary);
                if (!string.IsNullOrEmpty(hex)) setColor(hex);
            }));
            foreach (var np in NeonPreset.All)
            {
                if (np.IsRainbow) continue;
                string key = np.Key;
                var sw = new Border
                {
                    Width = 25, Height = 25, CornerRadius = new CornerRadius(12.5),
                    Background = new LinearGradientBrush(np.Primary, np.Secondary, 45),
                    BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                    Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = np.DisplayName
                };
                sw.MouseLeftButtonUp += (s, e) => setColor(key);
                palette.Children.Add(sw);
            }
            swatchPanel.Children.Add(palette);
            _shellAnimColorPanel.Child = panel;
            return _shellAnimColorPanel;
        }

        internal void ShowShellAnimColorsForTest()
        {
            SwitchTab(0);
            UpdateLayout();
            if (_shellAnimColorPanel == null || _shellAnimColorPanel.Visibility != Visibility.Visible)
                throw new InvalidOperationException("Case animation colors are not shown on the Appearance page.");
            _shellAnimColorPanel.BringIntoView();
            UpdateLayout();
        }

        /// <summary>Opens the case animation gallery, lets its previews move a little and scrolls it into view.</summary>
        internal System.Windows.Media.Imaging.BitmapSource GalleryImageForTest;

        /// <summary>Folds or unfolds the case animation gallery and shows its header.</summary>
        internal void ToggleShellAnimGalleryForTest()
        {
            SwitchTab(0);
            ExpandShellAnimGallery(_shellAnimGalleryHost.Visibility != Visibility.Visible);
            UpdateLayout();
            _shellAnimHeader.BringIntoView();
            UpdateLayout();
        }

        internal void ShowDesignPresetsForTest(bool open)
        {
            SwitchTab(0);
            _designChoice.ExpandForTest(open);
            UpdateLayout();
            _designChoice.Root.BringIntoView();
            UpdateLayout();
        }

        internal void ShowShellAnimGalleryForTest()
        {
            SwitchTab(0);
            if (_shellAnimGallery == null || _shellAnimCards.Count != ShellAnimator.Modes.Length + 1)
                throw new InvalidOperationException("Case animation gallery does not list every mode.");
            ExpandShellAnimGallery(true);
            UpdateLayout();
            foreach (var pair in _animSamples) pair.Value.Step(2.0);
            ((FrameworkElement)_shellAnimGallery.Children[1]).BringIntoView();
            UpdateLayout();
            var g = _shellAnimGallery;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)g.ActualWidth, (int)g.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(BgSidebar, null, new Rect(0, 0, g.ActualWidth, g.ActualHeight));
                dc.DrawRectangle(new VisualBrush(g), null, new Rect(0, 0, g.ActualWidth, g.ActualHeight));
            }
            bmp.Render(dv);
            GalleryImageForTest = bmp;
            UpdateLayout();
        }

        private static string NextShellAnimColor(List<string> current)
        {
            string[] picks = { "Cyan", "Magenta", "Gold", "Emerald", "Ultraviolet", "HotPink", "LaserCyan", "CyberYellow" };
            foreach (var k in picks)
                if (!current.Any(c => string.Equals(c, k, StringComparison.OrdinalIgnoreCase)) && NeonPreset.All.Any(n => n.Key == k)) return k;
            return current.Count > 0 ? current[current.Count - 1] : "Cyan";
        }

        private void RefreshShellAnimColors(DockProfile p)
        {
            if (_shellAnimColorPanel == null || p == null) return;
            bool on = ShellAnimator.IsOn(p.ShellAnimation);
            _shellAnimColorPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (_shellAnimOptionsCard != null) _shellAnimOptionsCard.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (_shellAnimSettings != null)
            {
                _shellAnimSettings.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                bool was = _loading;
                _loading = true;
                try
                {
                    _shellAnimSpeedSlider.Value = Math.Max(20, Math.Min(300, p.ShellAnimSpeedPercent));
                    _shellAnimSpeedVal.Text = ((int)_shellAnimSpeedSlider.Value).ToString();
                    _shellAnimBrightSlider.Value = Math.Max(25, Math.Min(100, p.ShellAnimIntensity));
                    _shellAnimBrightVal.Text = ((int)_shellAnimBrightSlider.Value).ToString();
                    _shellAnimAmountSlider.Value = Math.Max(30, Math.Min(200, p.ShellAnimAmount <= 0 ? 100 : p.ShellAnimAmount));
                    _shellAnimAmountVal.Text = ((int)_shellAnimAmountSlider.Value).ToString();
                    _shellAnimReverseSwitch.SetChecked(p.ShellAnimReverse, true);
                }
                finally { _loading = was; }
            }
            RefreshShellAnimGallery(p);
            if (!on) return;
            var cols = p.EnsureShellAnimColors();
            _shellAnimColorIndex = Math.Max(0, Math.Min(cols.Count - 1, _shellAnimColorIndex));
            _shellAnimColorCount.Text = cols.Count + " / 7";
            _shellAnimAddColor.IsEnabled = cols.Count < 7;
            _shellAnimRemoveColor.IsEnabled = cols.Count > 1;
            _shellAnimColorChips.Children.Clear();
            for (int i = 0; i < cols.Count; i++)
            {
                int index = i;
                var c = NeonPreset.Get(cols[i]).Primary;
                bool active = i == _shellAnimColorIndex;
                var chip = new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(c),
                    BorderThickness = new Thickness(active ? 2.5 : 1), BorderBrush = active ? (Brush)WpfBrushes.White : BdSubtle, ToolTip = Localization.Text("Değiştirmek için tıkla"),
                    Margin = new Thickness(0, 0, 8, 4), Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = WpfBrushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 0.9 } }
                };
                chip.MouseLeftButtonUp += (s, e) =>
                {
                    // Clicking the chosen chip again folds the swatches away.
                    bool same = _shellAnimColorIndex == index && _shellAnimSwatchHost.Visibility == Visibility.Visible;
                    _shellAnimColorIndex = index;
                    _shellAnimSwatchHost.Visibility = same ? Visibility.Collapsed : Visibility.Visible;
                    RefreshShellAnimColors(SelectedProfile());
                };
                _shellAnimColorChips.Children.Add(chip);
            }
        }

        private Grid MakeModernSliderRow(string label, double min, double max, string unit, bool unitPrefix, out Slider slider, out TextBox valBox, Action<double> onChange)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });

            // Long labels wrap instead of being cut off; short ones still line up at the same width.
            var lbl = new TextBlock { Text = label, Foreground = FgPrimary, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                Width = 170, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(lbl, 0); g.Children.Add(lbl);

            slider = new Slider { Minimum = min, Maximum = max, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 12, 0) };
            Grid.SetColumn(slider, 1); g.Children.Add(slider);

            valBox = new TextBox
            {
                Background = WpfBrushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Accent,
                CaretBrush = FgPrimary,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                MinWidth = 42,
                Padding = new Thickness(2, 0, 2, 0),
                ToolTip = Localization.Text("Sayı yazıp Enter'a bas (veya ↑ / ↓ tuşlarını kullan)")
            };

            var unitTxt = new TextBlock
            {
                Text = unit,
                Foreground = FgSecondary,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(unitPrefix ? 0 : 2, 0, unitPrefix ? 2 : 0, 0)
            };

            var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (unitPrefix) { badgeRow.Children.Add(unitTxt); badgeRow.Children.Add(valBox); }
            else { badgeRow.Children.Add(valBox); badgeRow.Children.Add(unitTxt); }

            var valBadge = new Border
            {
                Background = BgDeep,
                BorderBrush = BdSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 4, 6, 4),
                Child = badgeRow
            };
            Grid.SetColumn(valBadge, 2); g.Children.Add(valBadge);

            Slider capSlider = slider;
            TextBox capBox = valBox;
            double capMin = min;
            double capMax = max;

            Action commitText = () =>
            {
                if (_loading) return;
                string raw = (capBox.Text ?? "").Trim().Replace("%", "").Replace("px", "").Trim();
                double parsed;
                if (double.TryParse(raw, out parsed))
                {
                    double clamped = Math.Max(capMin, Math.Min(capMax, Math.Round(parsed)));
                    capBox.Text = ((int)clamped).ToString();
                    if (Math.Abs(capSlider.Value - clamped) > 0.01)
                    {
                        capSlider.Value = clamped;
                    }
                    else
                    {
                        onChange(clamped);
                    }
                }
                else
                {
                    capBox.Text = ((int)Math.Round(capSlider.Value)).ToString();
                }
            };

            capBox.GotFocus += (s, e) => { valBadge.BorderBrush = BdActive; capBox.SelectAll(); };
            capBox.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (!capBox.IsKeyboardFocusWithin)
                {
                    capBox.Focus();
                    e.Handled = true;
                }
            };
            capBox.LostFocus += (s, e) => { valBadge.BorderBrush = BdSubtle; commitText(); };
            capBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    commitText();
                    Keyboard.ClearFocus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up || e.Key == Key.Down)
                {
                    int step = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 10 : 1;
                    double next = Math.Max(capMin, Math.Min(capMax, Math.Round(capSlider.Value) + (e.Key == Key.Up ? step : -step)));
                    capSlider.Value = next;
                    capBox.Text = ((int)next).ToString();
                    capBox.SelectAll();
                    e.Handled = true;
                }
            };

            capSlider.ValueChanged += (s, e) =>
            {
                if (!_loading)
                {
                    string numStr = ((int)Math.Round(capSlider.Value)).ToString();
                    if (!capBox.IsKeyboardFocusWithin || capBox.Text != numStr)
                        capBox.Text = numStr;
                    onChange(capSlider.Value);
                }
            };
            return g;
        }

        // ==================== DATA BINDING & REFRESH ====================
        private DockProfile SelectedProfile()
        {
            if (string.IsNullOrEmpty(_selectedId)) return _manager.Config.Docks.FirstOrDefault();
            return _manager.Config.Docks.FirstOrDefault(d => d.Id == _selectedId) ?? _manager.Config.Docks.FirstOrDefault();
        }

        private void ApplyChange(Action<DockProfile> mutate, bool snap)
        {
            if (_loading) return;
            var p = SelectedProfile();
            if (p == null) return;
            mutate(p);
            var w = _manager.GetWindow(p.Id);
            if (w != null) w.ApplyProfileAndRebuild(snap);
            _manager.SaveAll();
            RebuildDockSidebarCards();
            RefreshStudioPreview(p);
            _headerActiveDockBadge.Text = p.Items.Count + Localization.Text(" kısayol");
        }

        public void RefreshAll(string selectId)
        {
            if (!string.IsNullOrEmpty(selectId)) _selectedId = selectId;
            var target = SelectedProfile();
            if (target != null) _selectedId = target.Id;

            RebuildDockSidebarCards();
            LoadProfileIntoForm(target);
        }

        private void RebuildDockSidebarCards()
        {
            _dockCardsPanel.Children.Clear();
            foreach (var d in _manager.Config.Docks)
            {
                string id = d.Id;
                bool sel = (id == _selectedId);
                var tp = ThemePalette.Get(d.Theme);

                var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                pillRow.Children.Add(new Border
                {
                    Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5),
                    Background = d.IsVisible ? new SolidColorBrush(tp.AccentColor) : FgDim,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0)
                });
                pillRow.Children.Add(new TextBlock
                {
                    Text = d.Title,
                    MaxWidth = 144, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = d.Title,
                    FontSize = 12,
                    FontWeight = sel ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = sel ? FgPrimary : FgSecondary,
                    VerticalAlignment = VerticalAlignment.Center
                });
                pillRow.Children.Add(new TextBlock
                {
                    Text = " " + d.Items.Count,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = sel ? Accent : FgDim,
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });

                var card = new Border
                {
                    Background = sel ? BgCardSel : WpfBrushes.Transparent,
                    BorderBrush = sel ? BdSubtle : WpfBrushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 3, 10, 3),
                    Margin = new Thickness(0, 2, 5, 2),
                    Cursor = Cursors.Hand,
                    Child = pillRow
                };
                card.MouseLeftButtonDown += (s, e) => e.Handled = true;
                card.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    _selectedId = id;
                    _selectedShortcutIndex = -1;
                    RebuildDockSidebarCards();
                    LoadProfileIntoForm(SelectedProfile());
                };
                _dockCardsPanel.Children.Add(card);
            }
        }

        private void UpdateSelectionHighlights(DockProfile p)
        {
            if (p == null) return;
            _frameChoice.Select(p.FrameStyle, "ThemeDefault");
            SelectDesignFor(p);
            _themeChoice.Select(p.Theme, ThemePalette.Get(p.Theme).Key);
            MarkThemeCard(p.Theme);
            _shapeChoice.Select(p.IconShape, "Auto");
            _labelChoice.Select(string.IsNullOrEmpty(p.NameLabels) ? "Hover" : p.NameLabels, "Hover");
            _shellFillChoice.Select(p.ShellFillMode, "Theme");
            RefreshShellAnimColors(p);
            _backdropChoice.Select(p.CardBackdropMode, "Auto");
            _effectChoice.Select(p.EffectMode, ThemePalette.Get(p.Theme).DefaultEffect ?? "Hybrid3DWave");
            _auraChoice.Select(p.ReactiveMode, "Off");
            _rimChoice.Select(p.IconRimMode, "None");

            _vertCard.Background = p.IsVertical ? BgCardSel : BgCard;
            _vertCard.BorderBrush = p.IsVertical ? BdActive : BdSubtle;
            _horizCard.Background = !p.IsVertical ? BgCardSel : BgCard;
            _horizCard.BorderBrush = !p.IsVertical ? BdActive : BdSubtle;
        }

        private static LinearGradientBrush MakeRainbowSwatchBrush()
        {
            var lg = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 1) };
            lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(0, 240, 255), 0.0));
            lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(168, 85, 247), 0.35));
            lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(255, 0, 128), 0.70));
            lg.GradientStops.Add(new GradientStop(WpfColor.FromRgb(250, 204, 21), 1.0));
            lg.Freeze();
            return lg;
        }

        private Border _customRgbChipInd2;
        private readonly List<Border> _compactIndSwatches = new List<Border>();
        private TextBlock _customRgbTxtInd2;

        /// <summary>
        /// A second, compact picker for the hover mark next to the case-light switches, so its color can be set
        /// right where the flowing light would otherwise paint it. Shares the setting and the highlight with the
        /// full card on the icon-lights tab.
        /// </summary>
        private UIElement BuildCompactIndicatorPicker()
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            box.Children.Add(new TextBlock { Text = Localization.Text("Seçim Çizgisi Rengi"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = FgPrimary });
            box.Children.Add(new TextBlock { Text = Localization.Text("Fareyle üstüne gelince simgenin yanında çıkan çizgi. Otomatik seçiliyse kasa ışığının rengini alır."), FontSize = 11, Foreground = FgSecondary, Margin = new Thickness(0, 2, 0, 6), TextWrapping = TextWrapping.Wrap });
            var wrap = new WrapPanel();
            Action<string> pick = key =>
            {
                if (_indColorSwitch != null) _indColorSwitch.SetChecked(true, true);
                ApplyChange(p => { p.ShowIndicator = true; p.IndicatorColor = key; }, false);
                HighlightIndicatorSwatch(key);
                RefreshAuraDynamicControls(SelectedProfile());
                TriggerSelectedDockIndicatorPreview();
            };
            var autoChip = new Border
            {
                Height = 24, CornerRadius = new CornerRadius(12), Background = BgCard,
                BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand, ToolTip = Localization.Text("Temanın kendi vurgu rengini kullan"), Tag = "Auto",
                Child = new TextBlock { Text = Localization.Text("Otomatik"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = FgPrimary, VerticalAlignment = VerticalAlignment.Center }
            };
            autoChip.MouseLeftButtonUp += (s, e) => pick("Auto");
            _indSwatches.Add(autoChip);
            _compactIndSwatches.Add(autoChip);
            wrap.Children.Add(autoChip);
            _customRgbChipInd2 = MakeCustomRgbButton(out _customRgbTxtInd2, () =>
            {
                var p = SelectedProfile();
                if (p == null) return;
                var initC = NeonPreset.Get(p.IndicatorColor == "Auto" ? "Cyan" : p.IndicatorColor).Primary;
                string hex = RgbPickerDialog.PickColor(this, Localization.Text("Fare Seçim Vurgusu & Kenar Lazeri Özel RGB"), initC);
                if (!string.IsNullOrEmpty(hex)) pick(hex);
            });
            wrap.Children.Add(_customRgbChipInd2);
            foreach (var np in NeonPreset.All)
            {
                string nk = np.Key;
                var sw = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11),
                    Background = np.IsRainbow ? (Brush)MakeRainbowSwatchBrush() : new LinearGradientBrush(np.Primary, np.Secondary, 45),
                    BorderThickness = new Thickness(2.0), BorderBrush = WpfBrushes.Transparent,
                    Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, ToolTip = np.DisplayName, Tag = nk
                };
                sw.MouseLeftButtonUp += (s, e) => pick(nk);
                _indSwatches.Add(sw);
                _compactIndSwatches.Add(sw);
                wrap.Children.Add(sw);
            }
            box.Children.Add(wrap);
            return box;
        }

        /// <summary>Picks a hover-mark color from the compact picker on the case-light tab, for the self-test.</summary>
        internal void PickCompactIndicatorColorForTest(string key)
        {
            foreach (var sw in _compactIndSwatches)
            {
                if (!string.Equals((string)sw.Tag, key, StringComparison.OrdinalIgnoreCase)) continue;
                sw.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                return;
            }
            throw new InvalidOperationException("No compact hover-mark swatch for " + key);
        }

        private Border MakeCustomRgbButton(out TextBlock labelTxt, Action onPick)
        {
            labelTxt = new TextBlock
            {
                Text = Localization.Text("Özel renk..."),
                FontSize = 11,
                FontWeight = FontWeights.Normal,
                Foreground = FgPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            var bd = new Border
            {
                Height = 26,
                CornerRadius = new CornerRadius(5),
                Background = BgCard,
                BorderThickness = new Thickness(1.2),
                BorderBrush = BdSubtle,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 7, 6),
                Cursor = Cursors.Hand,
                ToolTip = Localization.Text("16.7 Milyon Renkli Özel RGB & #HEX Seçiciyi Aç"),
                Child = labelTxt
            };
            bd.MouseLeftButtonUp += (s, e) => onPick();
            return bd;
        }

        private static void UpdateCustomChipState(Border chip, TextBlock txt, string activeKey)
        {
            if (chip == null || txt == null) return;
            WpfColor customCol;
            if (!string.IsNullOrEmpty(activeKey) && activeKey.StartsWith("#") && NeonPreset.TryParseHexColor(activeKey, out customCol))
            {
                chip.Background = new SolidColorBrush(customCol);
                chip.BorderBrush = WpfBrushes.White;
                double lum = 0.299 * customCol.R + 0.587 * customCol.G + 0.114 * customCol.B;
                txt.Foreground = lum > 155 ? FgOnAccent : WpfBrushes.White;
                txt.Text = NeonPreset.ToHex(customCol);
            }
            else
            {
                chip.Background = BgCard;
                chip.BorderBrush = BdSubtle;
                txt.Foreground = FgPrimary;
                txt.Text = Localization.Text("Özel renk...");
            }
        }

        private void HighlightNeonSwatch(string key)
        {
            foreach (var sw in _neonSwatches)
                sw.BorderBrush = string.Equals((string)sw.Tag, key, StringComparison.OrdinalIgnoreCase) ? WpfBrushes.White : WpfBrushes.Transparent;
            UpdateCustomChipState(_customRgbChipNeon, _customRgbTxtNeon, key);
        }

        private void HighlightIndicatorSwatch(string key)
        {
            string k = string.IsNullOrWhiteSpace(key) ? "Auto" : key;
            foreach (var sw in _indSwatches)
            {
                string option = (string)sw.Tag;
                bool selected = string.Equals(option, k, StringComparison.OrdinalIgnoreCase);
                sw.BorderBrush = selected ? WpfBrushes.White : WpfBrushes.Transparent;
                if (option == "Auto")
                {
                    ((TextBlock)sw.Child).Text = (selected ? "✓  " : "") + Localization.Text("Tema Rengi");
                }
                else if (selected && sw.Child == null)
                {
                    sw.Child = new Border
                    {
                        Width = 16, Height = 16, CornerRadius = new CornerRadius(8),
                        Background = FrozenBrush(28, 30, 40), IsHitTestVisible = false,
                        Child = new WpfPath { Data = Geometry.Parse("M 1,5 L 4,8 L 10,1"),
                            Stroke = WpfBrushes.White, StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round,
                            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    };
                }
                else if (!selected) sw.Child = null;
            }
            if (_customRgbChipInd2 != null) UpdateCustomChipState(_customRgbChipInd2, _customRgbTxtInd2, k);
            UpdateCustomChipState(_customRgbChipInd, _customRgbTxtInd, k);
            if (k.StartsWith("#") && _customRgbTxtInd.Text.StartsWith("#"))
                _customRgbTxtInd.Text = "✓  " + _customRgbTxtInd.Text;
        }

        internal bool IsStudioPreviewVisibleForTest
        {
            get { return _preview.Visibility == Visibility.Visible && _preview.Background is VisualBrush; }
        }

        public bool IsAuraControlsVisibleForTest
        {
            get { return _auraActiveControlsPanel != null && _auraActiveControlsPanel.Visibility == Visibility.Visible; }
        }

        public bool IsAuraColorPickerVisibleForTest
        {
            get { return _auraColorSequencerPanel != null && _auraColorSequencerPanel.Visibility == Visibility.Visible; }
        }

        private int _chipDragFrom = -1;
        private WpfPoint _chipDragStart;
        private bool _chipDragging;
        private int _chipDragTarget = -1;
        private WpfPoint[] _chipCenters = new WpfPoint[0];
        private double _chipRowHeight;
        private double _chipSlotWidth;

        /// <summary>
        /// A color chip is clicked to edit it, or held and dragged: the chip follows the pointer, the others slide
        /// apart to open a gap, and dropping it there puts the color in that place (also between two colors).
        /// </summary>
        private void WireColorChipDrag(Border chip, int slotIdx, Panel panel, Action<int, int> move, Action<int> select,
            Func<int> activeIndex, Action restore)
        {
            chip.MouseLeftButtonDown += (s, e) => { BeginChipPress(chip, slotIdx, panel, e.GetPosition(panel)); e.Handled = true; };
            chip.MouseMove += (s, e) =>
            {
                if (_chipDragFrom != slotIdx || !chip.IsMouseCaptured) return;
                DragChipTo(chip, slotIdx, panel, e.GetPosition(panel));
            };
            chip.MouseLeftButtonUp += (s, e) =>
            {
                if (_chipDragFrom != slotIdx) return;
                e.Handled = true;
                EndChipPress(chip, slotIdx, panel, move, select);
            };
            chip.LostMouseCapture += (s, e) =>
            {
                if (_chipDragFrom != slotIdx || !_chipDragging) return;
                // Capture lost mid-drag (another window took focus): put everything back.
                _chipDragFrom = -1;
                _chipDragging = false;
                ResetChipTransforms(panel);
                restore();
            };
        }

        private void BeginChipPress(Border chip, int slotIdx, Panel panel, WpfPoint pos)
        {
            _chipDragFrom = slotIdx;
            _chipDragStart = pos;
            _chipDragging = false;
            _chipDragTarget = slotIdx;
            // Remember where every chip sits before anything moves; the slide transforms would skew later reads.
            _chipCenters = new WpfPoint[panel.Children.Count];
            _chipRowHeight = 0;
            for (int c = 0; c < panel.Children.Count; c++)
            {
                var fe = (FrameworkElement)panel.Children[c];
                var tl = fe.TranslatePoint(new WpfPoint(0, 0), panel);
                _chipCenters[c] = new WpfPoint(tl.X + fe.ActualWidth / 2.0, tl.Y + fe.ActualHeight / 2.0);
                _chipRowHeight = Math.Max(_chipRowHeight, fe.ActualHeight);
            }
            _chipSlotWidth = chip.ActualWidth + chip.Margin.Left + chip.Margin.Right;
            chip.CaptureMouse();
        }

        private void DragChipTo(Border chip, int slotIdx, Panel panel, WpfPoint pos)
        {
            if (!_chipDragging && (Math.Abs(pos.X - _chipDragStart.X) > 4 || Math.Abs(pos.Y - _chipDragStart.Y) > 4))
            {
                // Lift the chip: it floats above the others with a shadow and sticks to the pointer.
                _chipDragging = true;
                Panel.SetZIndex(chip, 100);
                chip.Cursor = Cursors.SizeAll;
                chip.Opacity = 0.96;
                chip.BorderBrush = Accent;
                chip.BorderThickness = new Thickness(2.0);
                chip.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.55, Color = Colors.Black };
                var group = new TransformGroup();
                group.Children.Add(new ScaleTransform(1.07, 1.07));
                group.Children.Add(new TranslateTransform());
                chip.RenderTransformOrigin = new WpfPoint(0.5, 0.5);
                chip.RenderTransform = group;
            }
            if (!_chipDragging) return;

            var tg = chip.RenderTransform as TransformGroup;
            if (tg != null && tg.Children.Count > 1)
            {
                var tr = (TranslateTransform)tg.Children[1];
                tr.X = pos.X - _chipDragStart.X;
                tr.Y = pos.Y - _chipDragStart.Y;
            }

            int target = ChipInsertIndex(slotIdx, pos);
            if (target == _chipDragTarget) return;
            _chipDragTarget = target;
            // Slide the chips between the old and the new place by one chip width to open a gap where it will land.
            for (int c = 0; c < panel.Children.Count; c++)
            {
                if (c == slotIdx) continue;
                var other = (FrameworkElement)panel.Children[c];
                double shift = 0.0;
                if (slotIdx < target && c > slotIdx && c <= target) shift = -_chipSlotWidth;
                else if (slotIdx > target && c >= target && c < slotIdx) shift = _chipSlotWidth;
                var otr = other.RenderTransform as TranslateTransform;
                if (otr == null) { otr = new TranslateTransform(); other.RenderTransform = otr; }
                otr.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(shift, TimeSpan.FromMilliseconds(140))
                {
                    EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                });
            }
        }

        /// <summary>The place the dragged color would take: the number of other chips before the pointer.</summary>
        private int ChipInsertIndex(int slotIdx, WpfPoint pos)
        {
            int before = 0;
            double halfRow = Math.Max(8.0, _chipRowHeight / 2.0);
            for (int c = 0; c < _chipCenters.Length; c++)
            {
                if (c == slotIdx) continue;
                var cc = _chipCenters[c];
                bool earlierRow = cc.Y < pos.Y - halfRow;
                bool sameRow = Math.Abs(cc.Y - pos.Y) <= halfRow;
                if (earlierRow || (sameRow && cc.X < pos.X)) before++;
            }
            return before;
        }

        private static void ResetChipTransforms(Panel panel)
        {
            foreach (UIElement el in panel.Children)
            {
                var fe = el as FrameworkElement;
                if (fe == null) continue;
                var tr = fe.RenderTransform as TranslateTransform;
                if (tr != null) tr.BeginAnimation(TranslateTransform.XProperty, null);
                fe.RenderTransform = Transform.Identity;
                fe.Effect = null;
                Panel.SetZIndex(fe, 0);
            }
        }

        private void EndChipPress(Border chip, int slotIdx, Panel panel, Action<int, int> move, Action<int> select)
        {
            // Read and clear the drag state before releasing capture: releasing raises LostMouseCapture,
            // which would otherwise cancel the drop.
            bool dragged = _chipDragging;
            int target = _chipDragTarget;
            _chipDragFrom = -1;
            _chipDragging = false;
            chip.ReleaseMouseCapture();
            if (dragged) ResetChipTransforms(panel);
            if (dragged && target >= 0 && target != slotIdx) move(slotIdx, target);
            else select(slotIdx);
        }

        /// <summary>
        /// Drives a chip drag without a real mouse, for the self-test: press, move to the target point, release.
        /// <paramref name="to"/> is a chip index; <paramref name="between"/> drops in the gap after that chip instead.
        /// </summary>
        internal void DragColorChipForTest(bool rim, int from, int to, bool between = false)
        {
            Panel panel = rim ? (Panel)_iconRimStopChipsPanel : _auraStopChipsPanel;
            UpdateLayout();
            var src = (Border)panel.Children[from];
            var dst = (FrameworkElement)panel.Children[to];
            var start = src.TranslatePoint(new WpfPoint(src.ActualWidth / 2, src.ActualHeight / 2), panel);
            var end = dst.TranslatePoint(new WpfPoint(between ? dst.ActualWidth + 3 : dst.ActualWidth / 2, dst.ActualHeight / 2), panel);
            var p = SelectedProfile();
            Action<int, int> move = rim ? (Action<int, int>)MoveIconRimColorChip : MoveAuraColorChip;
            Action<int> select = idx => { if (rim) _activeIconRimSlotIndex = idx; else _activeAuraSlotIndex = idx; RefreshAuraDynamicControls(p); };
            BeginChipPress(src, from, panel, start);
            DragChipTo(src, from, panel, new WpfPoint((start.X + end.X) / 2, (start.Y + end.Y) / 2));
            var tg = src.RenderTransform as TransformGroup;
            if (tg == null || Math.Abs(((TranslateTransform)tg.Children[1]).X - (end.X - start.X) / 2) > 0.5)
                throw new InvalidOperationException("The dragged color chip does not follow the pointer.");
            DragChipTo(src, from, panel, end);
            EndChipPress(src, from, panel, move, select);
        }
        /// <summary>Moves the icon-rim color at <paramref name="from"/> to <paramref name="to"/>; the moved color stays selected.</summary>
        internal void MoveIconRimColorChip(int from, int to)
        {
            var p = SelectedProfile();
            if (p == null) return;
            ApplyChange(pr => pr.MoveIconRimColor(from, to), false);
            _activeIconRimSlotIndex = Math.Max(0, Math.Min(p.IconRimColors.Count - 1, to));
            RefreshAuraDynamicControls(p);
        }

        /// <summary>Moves the case-light color at <paramref name="from"/> to <paramref name="to"/>; the moved color stays selected.</summary>
        internal void MoveAuraColorChip(int from, int to)
        {
            var p = SelectedProfile();
            if (p == null) return;
            ApplyChange(pr => pr.MoveAuraColor(from, to), false);
            _activeAuraSlotIndex = Math.Max(0, Math.Min(p.AuraColors.Count - 1, to));
            RefreshAuraDynamicControls(p);
        }

        private void RefreshAuraDynamicControls(DockProfile p)
        {
            if (p == null) return;
            p.EnsureValidAuraColors();

            string modeKey = string.IsNullOrWhiteSpace(p.ReactiveMode) ? "Off" : p.ReactiveMode;
            bool isOff = string.Equals(modeKey, "Off", StringComparison.OrdinalIgnoreCase);
            var preset = AuraModePreset.Get(modeKey);

            // 1. Hide ALL Aura sliders/zones when mode is Off; show when any Aura mode is active
            _auraActiveControlsPanel.Visibility = isOff ? Visibility.Collapsed : Visibility.Visible;

            // 2. Hide Color Picker completely for fixed/rainbow modes; ONLY show when mode uses custom colors!
            _auraColorSequencerPanel.Visibility = (!isOff && preset.UsesCustomColors) ? Visibility.Visible : Visibility.Collapsed;


            // 4. Context-aware Icon Rim 1..7 Color Sequencer (ONLY visible when selected IconRimMode uses custom colors!)
            p.EnsureValidIconRimColors();
            var rimPreset = IconRimPreset.Get(p.IconRimMode);
            if (_iconRimColorSequencerPanel != null)
                _iconRimColorSequencerPanel.Visibility = rimPreset.UsesCustomColors ? Visibility.Visible : Visibility.Collapsed;

            int rCount = p.IconRimColors.Count;
            if (_activeIconRimSlotIndex >= rCount) _activeIconRimSlotIndex = rCount - 1;
            if (_activeIconRimSlotIndex < 0) _activeIconRimSlotIndex = 0;

            if (_iconRimStopCountBadgeTxt != null)
                _iconRimStopCountBadgeTxt.Text = rCount >= 7 ? Localization.Text("7 / 7 Maks") : (rCount + Localization.Text(" / 7 Renk"));
            if (_addIconRimStopBtn != null)
            {
                _addIconRimStopBtn.Opacity = rCount < 7 ? 1.0 : 0.40;
                _addIconRimStopBtn.IsEnabled = rCount < 7;
            }
            if (_removeIconRimStopBtn != null)
            {
                _removeIconRimStopBtn.Opacity = rCount > 1 ? 1.0 : 0.40;
                _removeIconRimStopBtn.IsEnabled = rCount > 1;
            }
            if (_iconRimGradientPreviewBar != null)
            {
                if (rCount == 1)
                {
                    var onlyNp = NeonPreset.Get(p.IconRimColors[0]);
                    _iconRimGradientPreviewBar.Background = new LinearGradientBrush(
                        WpfColor.FromArgb(40, onlyNp.Primary.R, onlyNp.Primary.G, onlyNp.Primary.B),
                        onlyNp.Primary, 0.0);
                }
                else
                {
                    var rGrad = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 0) };
                    for (int ri = 0; ri < rCount; ri++)
                        rGrad.GradientStops.Add(new GradientStop(NeonPreset.Get(p.IconRimColors[ri]).Primary, ri / (double)(rCount - 1)));
                    _iconRimGradientPreviewBar.Background = rGrad;
                }
            }
            if (_iconRimStopChipsPanel != null)
            {
                _iconRimStopChipsPanel.Children.Clear();
                for (int ri = 0; ri < rCount; ri++)
                {
                    int capRi = ri;
                    var rNp = NeonPreset.Get(p.IconRimColors[ri]);
                    bool rAct = (capRi == _activeIconRimSlotIndex);
                    var rRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                    rRow.Children.Add(new Border
                    {
                        Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                        Background = new SolidColorBrush(rNp.Primary),
                        BorderBrush = WpfBrushes.White, BorderThickness = new Thickness(1.0),
                        Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center
                    });
                    rRow.Children.Add(new TextBlock
                    {
                        Text = (capRi + 1) + ". " + rNp.DisplayName,
                        FontSize = 11.5,
                        FontWeight = rAct ? FontWeights.Bold : FontWeights.SemiBold,
                        Foreground = rAct ? WpfBrushes.White : FgSecondary,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    var rChip = new Border
                    {
                        Background = rAct ? BgCardSel : BgCard,
                        BorderBrush = rAct ? BdActive : BdSubtle,
                        BorderThickness = new Thickness(1.0),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(9, 4, 10, 4),
                        Margin = new Thickness(0, 0, 6, 6),
                        Cursor = Cursors.Hand,
                        ToolTip = Localization.Text("Tıkla: düzenle · Sürükle: sırasını değiştir"),
                        Child = rRow
                    };
                    WireColorChipDrag(rChip, capRi, _iconRimStopChipsPanel,
                        (from, to) => MoveIconRimColorChip(from, to),
                        idx => { _activeIconRimSlotIndex = idx; RefreshAuraDynamicControls(p); },
                        () => _activeIconRimSlotIndex,
                        () => RefreshAuraDynamicControls(p));
                    _iconRimStopChipsPanel.Children.Add(rChip);
                }
            }
            string activeRimColKey = p.IconRimColors[_activeIconRimSlotIndex];
            if (_iconRimEditingSlotLabel != null)
            {
                _iconRimEditingSlotLabel.Text = Localization.Text("Seçili Kuyruk Rengi: Renk ") + (_activeIconRimSlotIndex + 1)
                    + " (" + NeonPreset.Get(activeRimColKey).DisplayName + Localization.Text(") — Aşağıdan renk seç veya 16.7M Özel RGB aç:");
            }
            HighlightNeonSwatch(activeRimColKey);

            // 5. Auto-hide Hover Indicator swatches when ShowIndicator switch is OFF!
            if (_indSwatchWrap != null)
                _indSwatchWrap.Visibility = p.ShowIndicator ? Visibility.Visible : Visibility.Collapsed;

            bool single = AuraModePreset.Get(p.ReactiveMode).IsSingleColor;
            int count = single ? 1 : p.AuraColors.Count;
            _addAuraStopBtn.Visibility = _removeAuraStopBtn.Visibility = single ? Visibility.Collapsed : Visibility.Visible;
            if (_activeAuraSlotIndex >= count) _activeAuraSlotIndex = count - 1;
            if (_activeAuraSlotIndex < 0) _activeAuraSlotIndex = 0;

            _auraStopCountBadgeTxt.Text = single ? Localization.Text("Tek renk") : count >= 7 ? Localization.Text("7 / 7 Maks") : (count + Localization.Text(" / 7 Renk"));
            _addAuraStopBtn.Opacity = count < 7 ? 1.0 : 0.40;
            _addAuraStopBtn.IsEnabled = count < 7;
            _removeAuraStopBtn.Opacity = count > p.MinAuraColors ? 1.0 : 0.40;
            _removeAuraStopBtn.IsEnabled = count > p.MinAuraColors;

            // Update live multi-stop gradient bar
            var grad = new LinearGradientBrush { StartPoint = new WpfPoint(0, 0), EndPoint = new WpfPoint(1, 0) };
            bool mirrored = p.ReactiveMode == "DockBreathe" && count > 1;
            for (int i = 0; i < count; i++)
            {
                double off = (count <= 1) ? 0.0 : (i / (double)(count - 1));
                var col = NeonPreset.Get(p.AuraColors[i]).Primary;
                if (mirrored)
                {
                    // Matches the case: color 1 in the middle, the others mirrored out to both ends.
                    grad.GradientStops.Add(new GradientStop(col, 0.5 + off / 2.0));
                    grad.GradientStops.Add(new GradientStop(col, 0.5 - off / 2.0));
                }
                else grad.GradientStops.Add(new GradientStop(col, off));
            }
            _auraGradientPreviewBar.Background = grad;

            // Rebuild clickable numbered stop chips (1 .. N)
            _auraStopChipsPanel.Children.Clear();
            for (int i = 0; i < count; i++)
            {
                int slotIdx = i;
                var np = NeonPreset.Get(p.AuraColors[i]);
                bool active = (slotIdx == _activeAuraSlotIndex);

                var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                pillRow.Children.Add(new Border
                {
                    Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(np.Primary),
                    BorderBrush = WpfBrushes.White, BorderThickness = new Thickness(1.0),
                    Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center
                });
                pillRow.Children.Add(new TextBlock
                {
                    Text = (slotIdx + 1) + ". " + np.DisplayName,
                    FontSize = 11.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = active ? WpfBrushes.White : FgSecondary,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var chip = new Border
                {
                    Background = active ? BgCardSel : BgCard,
                    BorderBrush = active ? BdActive : BdSubtle,
                    BorderThickness = new Thickness(1.0),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(9, 4, 10, 4),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    ToolTip = Localization.Text("Tıkla: düzenle · Sürükle: sırasını değiştir"),
                    Child = pillRow
                };
                WireColorChipDrag(chip, slotIdx, _auraStopChipsPanel,
                    (from, to) => MoveAuraColorChip(from, to),
                    idx => { _activeAuraSlotIndex = idx; RefreshAuraDynamicControls(p); },
                    () => _activeAuraSlotIndex,
                    () => RefreshAuraDynamicControls(p));
                _auraStopChipsPanel.Children.Add(chip);
            }

            string activeKey = p.AuraColors[_activeAuraSlotIndex];
            var activePreset = NeonPreset.Get(activeKey);
            _auraEditingSlotLabel.Text = Localization.Text("Seçili Durak: Renk ") + (_activeAuraSlotIndex + 1) + " (" + activePreset.DisplayName + Localization.Text(") — Aşağıdan değiştir veya Özel RGB aç:");

            foreach (var sw in _auraSlotPaletteSwatches)
            {
                sw.BorderBrush = string.Equals((string)sw.Tag, activeKey, StringComparison.OrdinalIgnoreCase)
                    ? WpfBrushes.White
                    : WpfBrushes.Transparent;
            }
            UpdateCustomChipState(_customRgbChipAura, _customRgbTxtAura, activeKey);
        }

        private void RebuildShortcutRows(DockProfile p)
        {
            _shortcutRowsPanel.Children.Clear();
            if (p == null || p.Items.Count == 0)
            {
                _shortcutRowsPanel.Children.Add(new TextBlock
                {
                    Text = Localization.Text("Bu Dock'ta henüz kısayol yok. '+ Dosya / Oyun Ekle' veya 'Masaüstünden Aktar' butonunu kullanabilirsin."),
                    Foreground = FgSecondary, FontSize = 12.5, Margin = new Thickness(8, 18, 8, 8), TextWrapping = TextWrapping.Wrap
                });
                return;
            }

            for (int i = 0; i < p.Items.Count; i++)
            {
                int idx = i;
                var it = p.Items[i];
                bool sel = (idx == _selectedShortcutIndex);

                var rowBd = new Border
                {
                    Background = sel ? BgCardSel : BgCard,
                    BorderBrush = sel ? BdActive : BdSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(0, 0, 0, 6),
                    Cursor = Cursors.Hand
                };

                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var ico = new Image
                {
                    Width = 26, Height = 26, Stretch = Stretch.Uniform,
                    Source = NativeIcons.GetItemIcon(it),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
                Grid.SetColumn(ico, 0); g.Children.Add(ico);

                var ts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                ts.Children.Add(new TextBlock { Text = it.Name, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = FgPrimary });
                ts.Children.Add(new TextBlock { Text = it.Path, FontSize = 10.5, Foreground = FgDim, TextTrimming = TextTrimming.CharacterEllipsis });
                Grid.SetColumn(ts, 1); g.Children.Add(ts);

                rowBd.Child = g;
                rowBd.MouseLeftButtonUp += (s, e) =>
                {
                    _selectedShortcutIndex = idx;
                    RebuildShortcutRows(p);
                };
                _shortcutRowsPanel.Children.Add(rowBd);
            }
        }

        private void LoadProfileIntoForm(DockProfile p)
        {
            if (p == null) return;
            _loading = true;

            RefreshStudioPreview(p);
            _headerActiveDockBadge.Text = p.Items.Count + Localization.Text(" kısayol");
            _titleBox.Text = p.Title;
            UpdateSelectionHighlights(p);

            _indColorSwitch.SetChecked(p.ShowIndicator, true);
            HighlightIndicatorSwatch(p.IndicatorColor);
            RefreshAuraDynamicControls(p);

            _auraFrameSwitch.SetChecked(p.AuraAffectFrame, true);
            _auraIconsSwitch.SetChecked(p.AuraAffectIcons, true);

            int spd = Math.Max(20, Math.Min(300, p.AuraSpeedPercent));
            _auraSpeedSlider.Value = spd;
            _auraSpeedVal.Text = spd.ToString();

            int glw = Math.Max(0, Math.Min(100, p.AuraGlowPercent));
            _auraGlowSlider.Value = glw;
            _auraGlowVal.Text = glw.ToString();
            if (_rimGlowSlider != null)
            {
                _rimGlowSlider.Value = glw;
                _rimGlowVal.Text = glw.ToString();
            }

            double len = Math.Max(80, Math.Min(2400, p.TrackLengthPx));
            _lengthSlider.Value = len;
            _lengthVal.Text = ((int)Math.Round(p.TrackLengthPx)).ToString();

            _iconSlider.Value = p.IconSize;
            _iconVal.Text = p.IconSize.ToString();

            _opacitySlider.Value = p.OpacityPercent;
            _opacityVal.Text = ((int)p.OpacityPercent).ToString();

            _visibleSwitch.SetChecked(p.IsVisible, true);
            _topmostSwitch.SetChecked(p.AlwaysOnTop, true);
            _edgeSnapSwitch.SetChecked(p.SnapToEdges, true);
            _lockedSwitch.SetChecked(p.Locked, true);
            _showTitleSwitch.SetChecked(p.ShowTitle, true);
            _showIndicatorSwitch.SetChecked(p.ShowIndicator, true);
            _runningDotsSwitch.SetChecked(p.ShowRunningDots, true);
            _nightDimSwitch.SetChecked(p.NightDim, true);
            _autoHideSwitch.SetChecked(p.AutoHide, true);
            _windowPreviewSwitch.SetChecked(p.ShowWindowPreview, true);
            _launchSoundSwitch.SetChecked(p.LaunchSound, true);
            _startupSwitch.SetChecked(ConfigStore.IsStartupEnabled(), true);
            _listenerStartupSwitch.SetChecked(ConfigStore.IsListenerStartupEnabled(), true);

            RebuildShortcutRows(p);
            _loading = false;
        }

        private void ExportBackup()
        {
            var dlg = new SaveFileDialog { Title = Localization.Text("Dock Profil Yedeğini Kaydet"), Filter = Localization.Text("JSON Yedek|*.json"), FileName = "Docklet_Yedek.json" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    ConfigStore.WriteBackup(_manager.Config, dlg.FileName);
                    MessageBox.Show(Localization.Text("Yedek kaydedildi."), AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Localization.Text("Yedek kaydedilemedi: ") + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ImportBackup()
        {
            var dlg = new OpenFileDialog { Title = Localization.Text("Dock Profil Yedeği Yükle"), Filter = Localization.Text("JSON Yedek|*.json") };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var raw = File.ReadAllText(dlg.FileName);
                    ConfigStore.ParseBackup(raw);
                    string pending = ConfigStore.ConfigPath + ".restore";
                    File.WriteAllText(pending, raw);
                    if (File.Exists(ConfigStore.ConfigPath))
                        File.Replace(pending, ConfigStore.ConfigPath, ConfigStore.ConfigPath + ".before-restore");
                    else File.Move(pending, ConfigStore.ConfigPath);
                    _manager.ReloadFromDisk();
                    MessageBox.Show(Localization.Text("Yedek başarıyla yüklendi!"), AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Localization.Text("Yedek yüklenemedi: ") + ex.Message, AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }
}



