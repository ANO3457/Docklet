using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;

namespace DockApp
{
    public partial class DockManager
    {
        public AppConfig Config { get; private set; }
        private readonly Dictionary<string, DockWindow> _windows = new Dictionary<string, DockWindow>();
        private SettingsWindow _settingsWindow;
        private System.Windows.Forms.NotifyIcon _trayIcon;
        private bool _exiting = false;

        private readonly uint ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        private readonly System.Windows.Threading.DispatcherTimer gameTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        internal bool PauseRendering { get; private set; }
        private bool _sessionLocked;

        private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
        {
            bool locked;
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock || e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect) locked = true;
            else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock || e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleConnect) locked = false;
            else return;
            Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_exiting || _sessionLocked == locked) return;
                _sessionLocked = locked;
                UpdateGameMode();
            }));
        }

        private readonly GameWatch _gameWatch = new GameWatch();
        /// <summary>True while a listed game keeps every dock hidden.</summary>
        internal bool HiddenForGame { get; private set; }

        private void UpdateGameMode()
        {
            bool shouldRun = Config.AutoGameMode || Config.GameApps.Count > 0;
            bool enabledChanged = gameTimer.IsEnabled != shouldRun;
            gameTimer.IsEnabled = shouldRun;
            // Nothing is seen while the session is locked, so the docks stop drawing until it is unlocked.
            bool pause = _sessionLocked || GameMode.ShouldPause(Config.AutoGameMode, ownPid);
            bool pauseChanged = pause != PauseRendering;
            PauseRendering = pause;
            if (pauseChanged)
                foreach (var w in _windows.Values) w.UpdateRendering();
            bool hiddenChanged = UpdateGameList();
            if ((pauseChanged || enabledChanged || hiddenChanged) && _settingsWindow != null)
                _settingsWindow.RefreshGameModeStatus();
        }

        /// <summary>Applies the game list action. Returns true when the hidden state changed.</summary>
        private bool UpdateGameList()
        {
            bool anyRunning;
            ILookup<string, int> running = Config.GameApps.Count == 0 ? null : GameWatch.Snapshot();
            int started = _gameWatch.Poll(Config.GameApps, name => running == null ? new int[0] : running[name].ToArray(), out anyRunning);
            if (started != 0 && Config.GameAction == "Close" && !_exiting)
            {
                // The hotkey helper reopens Dock when the game exits. Without the helper, fall back to hiding.
                if (ToggleShortcut.RelaunchAfter(started))
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(ExitApp));
                    return false;
                }
            }
            if (started != 0 && !HiddenForGame)
            {
                HiddenForGame = true;
                foreach (var w in _windows.Values) w.Hide();
                return true;
            }
            if (!anyRunning && HiddenForGame)
            {
                HiddenForGame = false;
                foreach (var w in _windows.Values)
                    if (w.Profile.IsVisible) w.Show();
                return true;
            }
            return false;
        }

        private readonly System.Windows.Threading.DispatcherTimer runningTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        private readonly System.Windows.Threading.DispatcherTimer coverTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };

        /// <summary>Stops docks that lie completely behind another window and wakes them when they show again.</summary>
        internal void RefreshCovered()
        {
            if (_exiting || PauseRendering || HiddenForGame) return;
            var docks = _windows.Values.Where(w => w.WantsCoverCheck).ToList();
            if (docks.Count == 0) return;
            // The Studio shows a live picture of a dock, wherever the dock itself is.
            var windows = _settingsWindow != null ? null : WindowCover.Snapshot(ownPid);
            foreach (var w in docks) w.SetCovered(windows != null && w.IsBehind(windows));
        }

        /// <summary>One process listing for all docks; skipped while nothing would show it.</summary>
        internal void RefreshRunningDots()
        {
            if (_exiting || PauseRendering || HiddenForGame) return;
            bool wanted = _windows.Values.Any(w => w.IsVisible && w.Profile.ShowRunningDots);
            HashSet<string> running = wanted ? RunningApps.Snapshot() : null;
            bool night = DockWindow.IsNightHour(DateTime.Now);
            foreach (var w in _windows.Values)
            {
                w.UpdateRunning(running);
                w.UpdateNightDim(night);
                if (w.IsVisible) w.RefreshRecycleBinIcon(false);
            }
        }

        internal void SetGameApps(IEnumerable<string> apps, string action)
        {
            Config.GameApps = apps.ToList();
            Config.GameAction = action;
            Config.NormalizeGameList();
            UpdateGameMode();
            SaveAll();
            if (_settingsWindow != null) _settingsWindow.RefreshGameList();
        }

        internal void ToggleGameMode()
        {
            Config.AutoGameMode = !Config.AutoGameMode;
            UpdateGameMode();
            SaveAll();
            RebuildTrayMenu();
        }

        public void Start(string testLanguage = null, bool deferPostRender = false)
        {
            wheelSaveTimer.Tick += (s, e) => SaveAll();
            Application.Current.SessionEnding += OnSessionEnding;
            Config = ConfigStore.Load();
            if (testLanguage != null) Config.Language = testLanguage;
            Localization.Use(Config.Language);
            gameTimer.Tick += (s, e) => UpdateGameMode();
            runningTimer.Tick += (s, e) => RefreshRunningDots();
            coverTimer.Tick += (s, e) => RefreshCovered();
            LoadLayout();
            SpawnAllWindows();
            Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            Action finishStartup = () =>
            {
                if (_exiting) return;
                SetupTray();
                UpdateGameMode();
                SaveAll();
                runningTimer.Start();
                coverTimer.Start();
                RefreshRunningDots();
            };
            if (deferPostRender && Application.Current != null)
                Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, finishStartup);
            else
                finishStartup();
        }

        // Windows raises this on its own thread when the app mode or accent color changes.
        private void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            var app = Application.Current;
            if (app == null) return;
            if (e.Category == Microsoft.Win32.UserPreferenceCategory.Desktop)
            {
                app.Dispatcher.BeginInvoke(new Action(ApplyWallpaperChange));
                return;
            }
            if (e.Category != Microsoft.Win32.UserPreferenceCategory.General && e.Category != Microsoft.Win32.UserPreferenceCategory.Color) return;
            app.Dispatcher.BeginInvoke(new Action(ApplyWindowsThemeChange));
        }

        /// <summary>Docks tinted by the wallpaper pick up a new desktop picture.</summary>
        internal void ApplyWallpaperChange()
        {
            if (_exiting) return;
            foreach (var w in _windows.Values)
                if (string.Equals(w.Profile.ShellFillMode, "Wallpaper", StringComparison.OrdinalIgnoreCase))
                    w.ApplyProfileAndRebuild(false);
        }

        internal void ApplyWindowsThemeChange()
        {
            if (_exiting) return;
            var auto = ThemePalette.Get(ThemePalette.WindowsAutoKey);
            string oldAccent = NeonPreset.ToHex(auto.AccentColor);
            if (!ThemePalette.RefreshWindowsAuto()) return;
            foreach (var w in _windows.Values)
            {
                if (!string.Equals(w.Profile.Theme, ThemePalette.WindowsAutoKey, StringComparison.OrdinalIgnoreCase)) continue;
                // Lighting follows the new accent only while it still uses the old one, so custom colors stay.
                if (string.Equals(w.Profile.NeonColor, oldAccent, StringComparison.OrdinalIgnoreCase))
                    auto.ApplySignatureHarmony(w.Profile);
                w.ApplyProfileAndRebuild(false);
            }
            SaveAll();
            NotifySettingsRefresh();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                if (Application.Current != null)
                {
                    Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ScheduleLayoutChange();
                    }));
                }
            }
            catch { }
        }

        public void RescueAllDocksToVisibleScreen()
        {
            foreach (var w in _windows.Values)
            {
                w.EnsureMinimumOnScreenVisibility();
                if (w.Profile.IsVisible)
                {
                    if (!w.IsVisible) w.Show();
                    w.Activate();
                }
            }
            SaveAll();
            NotifySettingsRefresh();
        }

        private void SpawnAllWindows()
        {
            string timing = Environment.GetEnvironmentVariable("DOCKLET_TIMING");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var log = new List<string>();
            foreach (var p in Config.Docks)
            {
                long t0 = sw.ElapsedMilliseconds;
                CreateWindowFor(p);
                log.Add(p.Title + " " + p.Items.Count + " items: " + (sw.ElapsedMilliseconds - t0) + " ms");
            }
            log.Add("process age at end: " + (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + " ms");
            if (!string.IsNullOrEmpty(timing)) try { File.WriteAllLines(timing, log); } catch (IOException) { }
        }

        private DockWindow CreateWindowFor(DockProfile p)
        {
            var w = new DockWindow(p, this);
            _windows[p.Id] = w;
            if (p.IsVisible) w.Show();
            return w;
        }

        internal List<DockWindow> AllWindows()
        {
            return _windows.Values.ToList();
        }

        public DockWindow GetWindow(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            DockWindow w;
            return _windows.TryGetValue(id, out w) ? w : null;
        }

        private readonly System.Windows.Threading.DispatcherTimer wheelSaveTimer =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

        internal void SaveWheelSoon()
        {
            wheelSaveTimer.Stop();
            wheelSaveTimer.Start();
        }

        private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            if (wheelSaveTimer.IsEnabled) SaveAll();
        }

        internal bool SaveFailed { get; private set; }

        public void SaveAll()
        {
            wheelSaveTimer.Stop();
            RememberLayout();
            SaveFailed = !ConfigStore.Save(Config);
            // Stop following folders and files that left every dock.
            if (!SaveFailed) PathTracker.Prune(Config.Docks.SelectMany(d => d.Shortcuts()).Select(i => i.Path));
            if (_settingsWindow != null) _settingsWindow.UpdateSaveStatus();
        }

        public void NotifySettingsRefresh()
        {
            if (_settingsWindow != null && _settingsWindow.IsVisible)
                _settingsWindow.RefreshAll(null);
        }

        public void OpenSettings(string dockId)
        {
            if (_settingsWindow == null || !_settingsWindow.IsLoaded)
            {
                _settingsWindow = new SettingsWindow(this, dockId);
                _settingsWindow.Closed += (s, e) => _settingsWindow = null;
                _settingsWindow.Show();
                // Opening the Studio also looks for an update (and shows it again if one is waiting).
                Updater.CheckNow(true);
            }
            else
            {
                _settingsWindow.RefreshAll(dockId);
                _settingsWindow.Activate();
            }
        }

        internal void SetLanguage(string language)
        {
            if (Localization.Current == language) return;
            Config.Language = language;
            Localization.Use(language);
            SaveAll();
            RefreshLanguage();
        }

        private void RefreshLanguage()
        {
            var previous = _settingsWindow;
            string dockId = previous == null ? null : previous.SelectedDockId;
            int tab = previous == null ? 3 : previous.ActiveTab;
            Rect bounds = previous == null ? Rect.Empty : previous.RestoreBounds;
            WindowState state = previous == null ? WindowState.Normal : previous.WindowState;

            if (_trayIcon != null)
                _trayIcon.Text = Localization.Text("Docklet — Masaüstü Kısayol Çarkı");
            RebuildTrayMenu();
            foreach (var dock in _windows.Values)
                dock.ApplyProfileAndRebuild(false);

            if (previous == null || !previous.IsVisible) return;
            previous.Close();
            OpenSettings(dockId);
            if (!bounds.IsEmpty)
            {
                _settingsWindow.Left = bounds.Left;
                _settingsWindow.Top = bounds.Top;
                _settingsWindow.Width = bounds.Width;
                _settingsWindow.Height = bounds.Height;
            }
            _settingsWindow.WindowState = state;
            _settingsWindow.SwitchTab(tab);
        }

        private string NextDefaultDockName()
        {
            int n = 1;
            while (Config.Docks.Any(d => string.Equals(d.Title, "Dock " + n, StringComparison.OrdinalIgnoreCase)))
                n++;
            return "Dock " + n;
        }

        public string CreateNewDockPrompt()
        {
            string defaultName = NextDefaultDockName();
            var dlg = new Window
            {
                Title = Localization.Text("Yeni Dock Oluştur"),
                Width = 350,
                Height = 168,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(WpfColor.FromRgb(20, 21, 24)),
                Foreground = new SolidColorBrush(WpfColor.FromRgb(244, 244, 246)),
                Topmost = true
            };
            var winIco = NativeIcons.LoadAppWindowIcon();
            if (winIco != null) dlg.Icon = winIco;

            var stack = new StackPanel { Margin = new Thickness(16) };
            stack.Children.Add(new TextBlock { Text = Localization.Text("Yeni Dock Adı (istersen değiştirebilirsin):"), FontSize = 12.5, Foreground = new SolidColorBrush(WpfColor.FromRgb(161, 161, 170)), Margin = new Thickness(0, 0, 0, 8) });
            var tb = new TextBox
            {
                Text = defaultName,
                Background = new SolidColorBrush(WpfColor.FromRgb(30, 32, 37)),
                Foreground = WpfBrushes.White,
                CaretBrush = new SolidColorBrush(WpfColor.FromRgb(245, 158, 11)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(46, 50, 58)),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13
            };
            tb.SelectAll();
            stack.Children.Add(tb);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = Localization.Text("Oluştur"), Width = 88, Height = 29, IsDefault = true, Background = new SolidColorBrush(WpfColor.FromRgb(245, 158, 11)), Foreground = new SolidColorBrush(WpfColor.FromRgb(17, 18, 21)), FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0) };
            var cancel = new Button { Content = Localization.Text("İptal"), Width = 72, Height = 29, Margin = new Thickness(8, 0, 0, 0), IsCancel = true, Background = new SolidColorBrush(WpfColor.FromRgb(30, 32, 37)), Foreground = WpfBrushes.White, BorderBrush = new SolidColorBrush(WpfColor.FromRgb(46, 50, 58)) };
            ok.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };
            btnRow.Children.Add(ok);
            btnRow.Children.Add(cancel);
            stack.Children.Add(btnRow);
            dlg.Content = stack;
            dlg.Loaded += (s, e) => tb.Focus();

            if (dlg.ShowDialog() != true) return null;
            string name = string.IsNullOrWhiteSpace(tb.Text) ? defaultName : tb.Text.Trim();

            var wa = SystemParameters.WorkArea;
            var first = Config.Docks.FirstOrDefault();
            var prof = new DockProfile
            {
                Title = name,
                IsVertical = first != null ? first.IsVertical : true,
                Theme = first != null ? first.Theme : "MacDark",
                EffectMode = first != null ? first.EffectMode : "Auto",
                NeonEnabled = first != null ? first.NeonEnabled : false,
                NeonColor = first != null ? first.NeonColor : "Cyan",
                SnapToEdges = first != null ? first.SnapToEdges : false,
                VisibleSlots = 6,
                IconSize = 48,
                TrackLengthPx = 6 * (48 + 14.0),
                Left = wa.Left + 44 + (Config.Docks.Count * 38) % 260,
                Top = wa.Top + 120
            };
            Config.Docks.Add(prof);
            CreateWindowFor(prof);
            SaveAll();
            RebuildTrayMenu();
            return prof.Id;
        }

        /// <summary>Opens one more demo dock for the frame-time bench, with a few system programs on it.</summary>
        internal DockWindow AddBenchDock(int n)
        {
            var wa = SystemParameters.WorkArea;
            var prof = new DockProfile { Title = "Bench " + n, Left = wa.Left + 60, Top = wa.Top + 80 + n * 110, VisibleSlots = 6, IconSize = 46, TrackLengthPx = 6 * (46 + 14.0) };
            Config.Docks.Add(prof);
            CreateWindowFor(prof);
            var w = GetWindow(prof.Id);
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            foreach (var exe in new[] { "notepad.exe", "calc.exe", "mspaint.exe", "cmd.exe", "taskmgr.exe", "charmap.exe" })
                if (File.Exists(Path.Combine(sysDir, exe))) w.AddPath(Path.Combine(sysDir, exe));
            return w;
        }

        public void SetDockVisible(string id, bool visible)
        {
            var p = Config.Docks.FirstOrDefault(d => d.Id == id);
            if (p == null) return;
            p.IsVisible = visible;
            var w = GetWindow(id);
            if (w != null)
            {
                if (visible) { w.Show(); w.Activate(); }
                else w.Hide();
            }
            SaveAll();
            RebuildTrayMenu();
            NotifySettingsRefresh();
        }

        public void DeleteDock(string id)
        {
            if (Config.Docks.Count <= 1) return;
            var p = Config.Docks.FirstOrDefault(d => d.Id == id);
            if (p == null) return;
            var w = GetWindow(id);
            if (w != null)
            {
                w.CleanupResources();
                w.Close();
                _windows.Remove(id);
            }
            Config.Docks.Remove(p);
            SaveAll();
            RebuildTrayMenu();
        }

        public void ReloadFromDisk()
        {
            foreach (var w in _windows.Values.ToList()) { w.CleanupResources(); w.Close(); }
            _windows.Clear();
            Config = ConfigStore.Load();
            string previousLanguage = Localization.Current;
            Localization.Use(Config.Language);
            SaveFailed = false;
            HiddenForGame = false; // Freshly spawned windows are visible again.
            UpdateGameMode();
            LoadLayout();
            SpawnAllWindows();
            if (Localization.Current != previousLanguage) RefreshLanguage();
            else RebuildTrayMenu();
            if (_settingsWindow != null) _settingsWindow.UpdateSaveStatus();
            NotifySettingsRefresh();
        }

        private void SetupTray()
        {
            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Text = Localization.Text("Docklet — Masaüstü Kısayol Çarkı"),
                Icon = NativeIcons.LoadAppTrayIcon(),
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => Application.Current.Dispatcher.Invoke(() => OpenSettings(null));
            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            if (_trayIcon == null) return;
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add(Localization.Text("Ayarlar ve Dock Yöneticisi"), null, (s, e) => Application.Current.Dispatcher.Invoke(() => OpenSettings(null)));
            menu.Items.Add(Localization.Text("+ Yeni Dock Oluştur"), null, (s, e) => Application.Current.Dispatcher.Invoke(() => CreateNewDockPrompt()));
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            foreach (var d in Config.Docks)
            {
                string id = d.Id;
                var item = new System.Windows.Forms.ToolStripMenuItem((d.IsVisible ? "✓ " : "○ ") + d.Title);
                item.Click += (s, e) => Application.Current.Dispatcher.Invoke(() => SetDockVisible(id, !d.IsVisible));
                menu.Items.Add(item);
            }

            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            var game = new System.Windows.Forms.ToolStripMenuItem(Localization.Text("Otomatik oyun modu")) { Checked = Config.AutoGameMode };
            game.Click += (s, e) => ToggleGameMode();
            menu.Items.Add(game);
            menu.Items.Add(Localization.Text("Tüm Dock'ları Ekrana Kurtar"), null, (s, e) => Application.Current.Dispatcher.Invoke(RescueAllDocksToVisibleScreen));
            menu.Items.Add(Localization.Text("Docklet'ten Tamamen Çık"), null, (s, e) => Application.Current.Dispatcher.Invoke(QuitCompletely));
            var previous = _trayIcon.ContextMenuStrip;
            _trayIcon.ContextMenuStrip = menu;
            if (previous != null) previous.Dispose();
        }

        public void RunAutomatedSmokeSuite()
        {
            var first = Config.Docks.FirstOrDefault();
            if (first == null) return;
            var win = GetWindow(first.Id);
            if (win == null) return;

            // Populate isolated selftest dock with sample system executables so per-icon ARGB rings,
            // 3D wheel, accordion spacing, and Studio shortcut rows are 100% exercised!
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            win.AddPath(Path.Combine(sysDir, "notepad.exe"));
            win.AddPath(Path.Combine(sysDir, "calc.exe"));
            win.AddPath(Path.Combine(sysDir, "mspaint.exe"));
            win.AddPath(Path.Combine(sysDir, "cmd.exe"));
            win.RebuildVisuals();

            // Exercise all 9 sculptural frame geometries
            foreach (var fs in FrameStylePreset.All)
            {
                first.FrameStyle = fs.Key;
                win.ApplyProfileAndRebuild(false);
            }

            // Exercise all themes (including full signature harmony), icon shapes, and card backdrop materials
            string[] shapes = new string[] { "Auto", "Sharp", "Soft", "Squircle", "Pebble", "Circle" };
            string[] backdrops = new string[] { "Auto", "DarkSolid", "Transparent", "None", "AccentFill", "Outline", "Pearl" };
            // Every case background on every case style.
            foreach (string fill in new[] { "Carbon", "Aurora", "Frost", "Blueprint", "Dotted", "Theme" })
            {
                first.ShellFillMode = fill;
                foreach (var fs in FrameStylePreset.All)
                {
                    first.FrameStyle = fs.Key;
                    win.ApplyProfileAndRebuild(false);
                }
            }
            // Case animations: every mode in both directions shows on the case and moves; every case style takes one.
            foreach (bool vert in new[] { false, true })
                foreach (string anim in ShellAnimator.Modes)
                {
                    first.IsVertical = vert;
                    first.FrameStyle = "ThemeDefault";
                    first.ShellAnimation = anim;
                    win.ApplyProfileAndRebuild(false);
                    double t0 = win.ShellAnimationTimeForTest(0.0);
                    double t1 = win.ShellAnimationTimeForTest(0.5);
                    if (!win.ShellAnimationShownForTest() || t0 < 0 || t1 <= t0)
                        throw new InvalidOperationException("Case animation does not run: " + anim + (vert ? " vertical" : " horizontal"));
                }
            // The scanner core follows the pointer along the case, in both directions and reversed.
            foreach (bool rev in new[] { false, true })
            {
                first.IsVertical = rev;
                first.ShellAnimation = "Visor";
                first.ShellAnimReverse = rev;
                win.ApplyProfileAndRebuild(false);
                foreach (double target in new[] { 0.85, 0.15 })
                {
                    win.ShellPointerForTest = target;
                    for (int s = 0; s < 40; s++) win.ShellAnimationTimeForTest(0.05);
                    double core = win.ShellAnimCoreForTest;
                    if (Math.Abs(core - target) > 0.05) throw new InvalidOperationException("Scanner does not follow the pointer: " + core + " for " + target + (rev ? " reversed" : ""));
                }
                win.ShellPointerForTest = -1; // pointer away: the core drifts back toward the middle
                for (int s = 0; s < 80; s++) win.ShellAnimationTimeForTest(0.05);
                if (Math.Abs(win.ShellAnimCoreForTest - 0.5) > 0.36) throw new InvalidOperationException("Scanner does not drift back when the pointer leaves.");
                win.ShellPointerForTest = null;
            }
            first.ShellAnimReverse = false;
            first.ShellAnimation = "Aurora";
            first.IsVertical = true;
            win.ApplyProfileAndRebuild(false);
            // Every mode also draws with few or many pieces, reversed, at any brightness, and with one or seven colors.
            {
                var one = new List<WpfColor> { WpfColor.FromRgb(255, 80, 0) };
                var seven = new List<WpfColor>();
                for (int i = 0; i < 7; i++) seven.Add(AuraColorMath.FromHsv(i * 51.0, 1.0, 1.0));
                foreach (string anim in ShellAnimator.Modes)
                    foreach (bool vert in new[] { false, true })
                        foreach (double amount in new[] { 0.3, 2.0 })
                        {
                            var a = new ShellAnimator(anim, amount > 1 ? seven : one, vert, vert ? 64 : 520, vert ? 520 : 64, 0.0,
                                new ShellAnimOptions { Intensity = amount > 1 ? 1.0 : 0.25, Amount = amount, Reverse = amount > 1 });
                            for (int s = 0; s < 40; s++) a.Step(0.1);
                            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(vert ? 64 : 520, vert ? 520 : 64, 96, 96, PixelFormats.Pbgra32);
                            var dv = new DrawingVisual();
                            using (var dc = dv.RenderOpen()) dc.DrawRectangle(a.Brush, null, new Rect(0, 0, bmp.PixelWidth, bmp.PixelHeight));
                            bmp.Render(dv);
                            var px = new byte[bmp.PixelWidth * bmp.PixelHeight * 4];
                            bmp.CopyPixels(px, bmp.PixelWidth * 4, 0);
                            int lit = 0;
                            for (int i = 0; i < px.Length; i += 4) if (px[i] + px[i + 1] + px[i + 2] > 60) lit++;
                            if (lit == 0) throw new InvalidOperationException("Case animation draws nothing: " + anim + " amount " + amount + (vert ? " vertical" : ""));
                        }
            }
            foreach (var fs in FrameStylePreset.All)
            {
                first.FrameStyle = fs.Key;
                win.ApplyProfileAndRebuild(false);
                if (!win.ShellAnimationShownForTest()) throw new InvalidOperationException("Case animation missing on case style " + fs.Key);
            }
            first.ShellAnimation = "Off";
            first.FrameStyle = "ThemeDefault";
            first.IsVertical = true;
            win.ApplyProfileAndRebuild(false);
            if (win.ShellAnimationTimeForTest(0.5) >= 0) throw new InvalidOperationException("Case animation kept running after switching it off.");

            // Icons appear on approach: hidden with the pointer away, the icon under the pointer shows while far ones stay hidden.
            {
                string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
                foreach (var exe in new[] { "notepad.exe", "calc.exe", "cmd.exe", "charmap.exe", "mspaint.exe", "taskmgr.exe" })
                    if (first.Items.Count < 6 && File.Exists(Path.Combine(sys, exe))) win.AddPath(Path.Combine(sys, exe));
                first.IsVertical = false;
                first.TrackLengthPx = 0;
                string rimBefore = first.IconRimMode;
                first.IconRimMode = "ApproachReveal";
                win.IconRevealIgnoresScreenCursorForTest = true;
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(-1);
                for (int k = 0; k < 120; k++) win.StepFrame(1.0 / 60.0);
                int last = first.Items.Count - 1;
                if (last < 3) throw new InvalidOperationException("Icon reveal test needs at least four icons.");
                for (int k = 0; k <= last; k++)
                    if (win.IconRevealForTest(k) > 0.01) throw new InvalidOperationException("Icon " + k + " is visible with the pointer away.");
                win.SimulateHover(0);
                for (int k = 0; k < 40; k++) win.StepFrame(1.0 / 60.0);
                if (win.IconRevealForTest(0) < 0.95) throw new InvalidOperationException("The icon under the pointer did not appear.");
                if (win.IconRevealForTest(last) > 0.05) throw new InvalidOperationException("A far icon appeared too early.");
                if (win.IconRevealForTest(1) <= win.IconRevealForTest(last)) throw new InvalidOperationException("Icon reveal does not grow with closeness.");
                if (!win.SlotHiddenForTest(last)) throw new InvalidOperationException("A far icon slot is not hidden.");
                first.IconRimMode = rimBefore;
                win.ApplyProfileAndRebuild(false);
                win.SimulateHover(-1);
                win.StepFrame(1.0 / 60.0);
                for (int k = 0; k <= last; k++)
                    if (win.IconRevealForTest(k) != 1.0) throw new InvalidOperationException("Icons stayed hidden after turning the option off.");
                win.IconRevealIgnoresScreenCursorForTest = false;
                win.ApplyProfileAndRebuild(false);
            }

            // Light work: shelf icon shadows are drawn once into the picture, and an invisible frame glow is taken off.
            {
                string backBefore = first.CardBackdropMode, frameBefore = first.FrameStyle, lightBefore = first.ReactiveMode;
                int glowBefore = first.AuraGlowPercent;
                first.CardBackdropMode = "None";
                win.ApplyProfileAndRebuild(false);
                for (int k = 0; k < first.Items.Count; k++)
                    if (!win.IconShadowBakedForTest(k)) throw new InvalidOperationException("Shelf icon " + k + " still draws its shadow live.");
                first.FrameStyle = "DoubleNeonFrame";
                first.ReactiveMode = "SpectrumWave";
                first.AuraAffectFrame = true;
                first.AuraGlowPercent = 0;
                win.ApplyProfileAndRebuild(false);
                for (int k = 0; k < 5; k++) win.StepFrame(1.0 / 60.0);
                if (win.FrameGlowHostsForTest != 0) throw new InvalidOperationException("Frame glow stays on at zero glow.");
                first.AuraGlowPercent = 80;
                for (int k = 0; k < 5; k++) win.StepFrame(1.0 / 60.0);
                if (win.FrameGlowHostsForTest <= 0) throw new InvalidOperationException("Frame glow did not come back.");
                first.CardBackdropMode = backBefore; first.FrameStyle = frameBefore; first.ReactiveMode = lightBefore; first.AuraGlowPercent = glowBefore;
                win.ApplyProfileAndRebuild(false);
            }

            // Quiet color fade: starts on the first color at calm brightness, moves only a little in a second,
            // and has no jump where the phase wraps.
            {
                var fadeCols = new[] { WpfColor.FromRgb(255, 0, 0), WpfColor.FromRgb(0, 0, 255), WpfColor.FromRgb(0, 255, 0) };
                var c0 = AuraColorMath.CalmFadeColor(fadeCols, 3, 0.0);
                var c1 = AuraColorMath.CalmFadeColor(fadeCols, 3, 1.45);
                var cEnd = AuraColorMath.CalmFadeColor(fadeCols, 3, Math.PI * 400.0 - 0.0001);
                Func<WpfColor, WpfColor, int> diff = (a, b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                if (c0.R != (byte)Math.Round(255 * AuraColorMath.CalmFadeLevel) || c0.B != 0) throw new InvalidOperationException("Quiet fade does not start on the first color.");
                if (diff(c0, c1) > 20) throw new InvalidOperationException("Quiet fade changes too fast: " + diff(c0, c1));
                if (diff(c0, cEnd) > 3) throw new InvalidOperationException("Quiet fade jumps at the phase wrap.");
                var mid = AuraColorMath.CalmFadeColor(fadeCols, 3, Math.PI * 400.0 / 72.0 * 0.5);
                if (mid.R < 60 || mid.B < 60) throw new InvalidOperationException("Quiet fade does not blend between colors.");
            }

            // "Renk Renk Işıltı": every frame step is small (no color or brightness jump), bright moments show
            // each chosen color in turn, and neighbouring icons are not in step.
            {
                var twCols = new[] { WpfColor.FromRgb(255, 0, 0), WpfColor.FromRgb(0, 0, 255), WpfColor.FromRgb(0, 255, 0) };
                for (int icon = 0; icon < 6; icon++)
                {
                    WpfColor prev; double prevOp = DockWindow.ColorTwinkleAt(icon, 0, twCols, 3, out prev);
                    var seenBright = new HashSet<int>();
                    for (int s = 1; s <= 60 * 40; s++)
                    {
                        WpfColor col; double op = DockWindow.ColorTwinkleAt(icon, s / 60.0, twCols, 3, out col);
                        int d = Math.Abs(col.R - prev.R) + Math.Abs(col.G - prev.G) + Math.Abs(col.B - prev.B);
                        if (d > 40) throw new InvalidOperationException("Color twinkle jumps in color: " + d + " on icon " + icon);
                        if (Math.Abs(op - prevOp) > 0.04) throw new InvalidOperationException("Color twinkle jumps in brightness on icon " + icon);
                        if (op > 0.95) seenBright.Add(col.R > 200 ? 0 : col.B > 200 ? 1 : col.G > 200 ? 2 : -1);
                        prev = col; prevOp = op;
                    }
                    if (!seenBright.SetEquals(new[] { 0, 1, 2 })) throw new InvalidOperationException("Color twinkle does not glow in every chosen color on icon " + icon);
                }
                WpfColor ca, cb;
                double oa = DockWindow.ColorTwinkleAt(0, 5.0, twCols, 3, out ca), ob = DockWindow.ColorTwinkleAt(1, 5.0, twCols, 3, out cb);
                if (Math.Abs(oa - ob) < 0.01 && ca == cb) throw new InvalidOperationException("Neighbouring icons twinkle in step.");
            }

            // Updates: versions compare right, only real releases with a Windows ZIP count, and installing swaps just
            // Docklet's own files while anything else in the folder stays.
            {
                if (!Updater.IsNewer(Updater.ParseTag("v0.2.10"), Updater.ParseTag("0.2.9"))) throw new InvalidOperationException("Update: 0.2.10 not newer than 0.2.9.");
                if (Updater.IsNewer(Updater.ParseTag("v0.2.2"), new Version(0, 2, 2, 0))) throw new InvalidOperationException("Update: same version seen as newer.");
                if (Updater.ParseTag("latest") != null || Updater.ParseTag("") != null) throw new InvalidOperationException("Update: bad tag accepted.");
                string json = "{\"tag_name\":\"v9.1.0\",\"draft\":false,\"prerelease\":false,\"body\":\"- One\\n- Two\",\"assets\":[{\"name\":\"Docklet-v9.1.0-windows.zip\",\"browser_download_url\":\"https://github.com/ANO3457/Docklet/releases/download/v9.1.0/Docklet-v9.1.0-windows.zip\"}]}";
                var rel = Updater.ParseRelease(json);
                if (rel == null || rel.Version != new Version(9, 1, 0, 0) || !rel.ZipUrl.EndsWith(".zip")) throw new InvalidOperationException("Update: release not read.");
                if (Updater.ParseRelease(json.Replace("\"prerelease\":false", "\"prerelease\":true")) != null) throw new InvalidOperationException("Update: pre-release offered.");
                if (Updater.ParseRelease(json.Replace("https://github.com", "https://evil.example")) != null) throw new InvalidOperationException("Update: foreign download host accepted.");
                if (Updater.ParseRelease(json.Replace("-windows.zip\",", "-mac.zip\",")) != null) throw new InvalidOperationException("Update: release without Windows ZIP offered.");

                string root = Path.Combine(Path.GetTempPath(), "Docklet-update-test-" + Guid.NewGuid().ToString("N"));
                string src = Path.Combine(root, "new"), dst = Path.Combine(root, "app");
                try
                {
                    Directory.CreateDirectory(root);
                    const string notes = "Kısayola sağ tıklayınca dosya konumunu aç. Çarkı döndürünce sıra korunur.";
                    string response = Path.Combine(root, "release.json");
                    File.WriteAllText(response, json.Replace("- One\\n- Two", notes), new System.Text.UTF8Encoding(false));
                    var localized = Updater.DownloadRelease(new Uri(response));
                    if (localized == null || localized.Notes != notes)
                        throw new InvalidOperationException("Update: Turkish release notes failed UTF-8 round trip.");
                    Directory.CreateDirectory(src);
                    Directory.CreateDirectory(dst);
                    foreach (var f in Updater.ProgramFiles) { File.WriteAllText(Path.Combine(src, f), "new " + f); File.WriteAllText(Path.Combine(dst, f), "old " + f); }
                    File.Delete(Path.Combine(src, "README.md")); // a file a release no longer ships is removed, not kept stale
                    File.WriteAllText(Path.Combine(dst, "my-notes.txt"), "keep");
                    Directory.CreateDirectory(Path.Combine(dst, "yedek-1"));
                    Updater.ReplaceFiles(src, dst);
                    if (File.ReadAllText(Path.Combine(dst, "Docklet.exe")) != "new Docklet.exe") throw new InvalidOperationException("Update: program not replaced.");
                    if (File.Exists(Path.Combine(dst, "README.md"))) throw new InvalidOperationException("Update: stale file left behind.");
                    if (!File.Exists(Path.Combine(dst, "my-notes.txt"))) throw new InvalidOperationException("Update: removed a file that is not Docklet's.");
                    if (!Directory.Exists(Path.Combine(dst, "yedek-1"))) throw new InvalidOperationException("Update: touched folders outside Docklet's own install folder.");
                }
                finally { try { Directory.Delete(root, true); } catch { } }
            }

            // Ready-made looks change only the design and use keys that exist.
            {
                var keys = new HashSet<string>();
                foreach (var d in DesignPreset.All)
                {
                    if (!keys.Add(d.Key)) throw new InvalidOperationException("Duplicate design preset " + d.Key);
                    var prof = new DockProfile { Title = "Keep", IsVertical = true, Left = 12, Top = 34, VisibleSlots = 5, TrackLengthPx = 200, AutoHide = true };
                    prof.Items = new List<DockItem> { new DockItem { Name = "A", Path = "C:\\a.exe" } };
                    d.ApplyTo(prof);
                    if (prof.Title != "Keep" || !prof.IsVertical || prof.Left != 12 || prof.Top != 34 || prof.VisibleSlots != 5 || !prof.AutoHide || prof.Items.Count != 1)
                        throw new InvalidOperationException("Design preset " + d.Key + " touched more than the look.");
                    if (!d.Matches(prof)) throw new InvalidOperationException("Design preset " + d.Key + " does not match itself.");
                    if (ThemePalette.Get(d.Theme).Key != d.Theme) throw new InvalidOperationException("Design preset " + d.Key + " has unknown theme.");
                    if (FrameStylePreset.Get(d.FrameStyle).Key != d.FrameStyle) throw new InvalidOperationException("Design preset " + d.Key + " has unknown frame.");
                    if (!AuraModePreset.All.Any(m => m.Key == d.ReactiveMode)) throw new InvalidOperationException("Design preset " + d.Key + " has unknown light.");
                    if (!IconRimPreset.All.Any(m => m.Key == d.IconRimMode)) throw new InvalidOperationException("Design preset " + d.Key + " has unknown rim.");
                    if (!EffectPreset.All.Any(m => m.Key == d.EffectMode)) throw new InvalidOperationException("Design preset " + d.Key + " has unknown effect.");
                    if (d.ShellAnimation != "Off" && !ShellAnimator.Modes.Contains(d.ShellAnimation)) throw new InvalidOperationException("Design preset " + d.Key + " has unknown animation.");
                    foreach (var c in d.AuraColors.Concat(d.IconRimColors).Concat(d.ShellAnimColors ?? new string[0]).Concat(new[] { d.NeonColor }))
                        if (!c.StartsWith("#") && NeonPreset.Get(c).Key != c) throw new InvalidOperationException("Design preset " + d.Key + " has unknown color " + c);
                }
            }

            // Random looks keep the dock's own things and always use valid keys; saved looks survive the settings file.
            {
                var rnd = new Random(7);
                var themes = new HashSet<string>();
                for (int n = 0; n < 300; n++)
                {
                    var prof = new DockProfile { Title = "Keep", Left = 5, Top = 6, IsVertical = true };
                    prof.Items = new List<DockItem> { new DockItem { Name = "A", Path = "C:\\a.exe" } };
                    DesignPreset.Randomize(prof, rnd);
                    themes.Add(prof.Theme);
                    if (prof.Title != "Keep" || prof.Items.Count != 1 || prof.Left != 5 || !prof.IsVertical) throw new InvalidOperationException("Random look touched more than the look.");
                    if (ThemePalette.Get(prof.Theme).Key != prof.Theme || FrameStylePreset.Get(prof.FrameStyle).Key != prof.FrameStyle ||
                        !AuraModePreset.All.Any(m => m.Key == prof.ReactiveMode) || !IconRimPreset.All.Any(m => m.Key == prof.IconRimMode) ||
                        !EffectPreset.All.Any(m => m.Key == prof.EffectMode) || (prof.ShellAnimation != "Off" && !ShellAnimator.Modes.Contains(prof.ShellAnimation)))
                        throw new InvalidOperationException("Random look picked an unknown option.");
                    foreach (var c in prof.AuraColors.Concat(prof.IconRimColors).Concat(prof.ShellAnimColors))
                        if (c.Length != 7 || NeonPreset.Get(c).Key == null) throw new InvalidOperationException("Random look made a bad color " + c);
                    if (prof.AuraColors.Count < 2 || prof.IconRimColors.Count < 2) throw new InvalidOperationException("Random look has too few colors.");
                }
                if (themes.Count < 10) throw new InvalidOperationException("Random look keeps picking the same themes.");

                var source = new DockProfile { Title = "Src" };
                DesignPreset.Randomize(source, rnd);
                source.IconSize = 56;
                source.TrackLengthPx = 700;
                source.VisibleSlots = 9;
                source.NameLabels = "Always";
                var saved = DesignPreset.FromProfile("Benim", source);
                var json = new System.Web.Script.Serialization.JavaScriptSerializer();
                var cfg = new AppConfig { SavedDesigns = new List<DesignPreset> { saved } };
                var back = json.Deserialize<AppConfig>(json.Serialize(cfg)).SavedDesigns[0];
                if (!back.IsUsable || back.Name != "Benim" || back.Key != saved.Key) throw new InvalidOperationException("Saved look did not survive the settings file.");
                var target = new DockProfile { Title = "Other" };
                target.Items = new List<DockItem>();
                back.ApplyTo(target);
                if (!back.Matches(target) || !DesignPreset.FromProfile("x", target).Matches(source) || target.Title != "Other" || target.ShellAnimReverse != source.ShellAnimReverse)
                    throw new InvalidOperationException("Saved look does not bring back the same design.");
                // A saved look carries its sizes and name setting to the other dock; a ready-made look leaves them.
                if (target.IconSize != 56 || target.TrackLengthPx != 700 || target.VisibleSlots != 9 || target.NameLabels != "Always")
                    throw new InvalidOperationException("Saved look did not carry its sizes.");
                DesignPreset.All[0].ApplyTo(target);
                if (target.IconSize != 56 || target.TrackLengthPx != 700 || target.NameLabels != "Always")
                    throw new InvalidOperationException("A ready-made look changed the dock's size.");
            }

            // Random twinkle colors: no jumps, every color shows up, a glow never repeats the previous one,
            // and with four or more colors neighbouring icons are never bright in the same color.
            {
                var rc = new[] { WpfColor.FromRgb(255, 0, 0), WpfColor.FromRgb(0, 0, 255), WpfColor.FromRgb(0, 255, 0), WpfColor.FromRgb(255, 255, 0) };
                var picker = new TwinkleColorPicker(12345);
                const int icons = 6;
                var prevCol = new WpfColor[icons];
                var lastBright = new int[icons];
                var seen = new HashSet<int>[icons];
                var orderVaries = false;
                for (int i = 0; i < icons; i++) { lastBright[i] = -1; seen[i] = new HashSet<int>(); }
                Func<WpfColor, int> which = c => Array.FindIndex(rc, x => x == c);
                for (int s = 0; s <= 60 * 90; s++)
                {
                    var bright = new int[icons];
                    for (int i = 0; i < icons; i++)
                    {
                        long cyc; double bl;
                        double op = DockWindow.ColorTwinkleGlow(i, s / 60.0, out cyc, out bl);
                        WpfColor col = picker.ColorFor(i, icons, cyc, bl, rc, 4);
                        if (s > 0)
                        {
                            int d = Math.Abs(col.R - prevCol[i].R) + Math.Abs(col.G - prevCol[i].G) + Math.Abs(col.B - prevCol[i].B);
                            if (d > 40) throw new InvalidOperationException("Random twinkle jumps in color on icon " + i);
                        }
                        prevCol[i] = col;
                        bright[i] = op > 0.97 ? which(col) : -1;
                        if (bright[i] >= 0) seen[i].Add(bright[i]);
                    }
                    for (int i = 0; i < icons; i++)
                    {
                        if (bright[i] < 0) continue;
                        if (i > 0 && bright[i - 1] == bright[i]) throw new InvalidOperationException("Neighbouring icons glow in the same color.");
                    }
                    for (int i = 0; i < icons; i++)
                    {
                        // lastBright: >= 0 while glowing; -2 - color after that glow ended; -1 before any glow.
                        if (bright[i] >= 0 && lastBright[i] <= -2)
                        {
                            int before = -2 - lastBright[i];
                            if (before == bright[i]) throw new InvalidOperationException("A glow repeated the previous color on icon " + i);
                            if ((before + 1) % 4 != bright[i]) orderVaries = true;
                        }
                        if (bright[i] >= 0) lastBright[i] = bright[i];
                        else if (lastBright[i] >= 0) lastBright[i] = -2 - lastBright[i];
                    }
                }
                for (int i = 0; i < icons; i++)
                    if (seen[i].Count < 4) throw new InvalidOperationException("Random twinkle never showed every color on icon " + i);
                if (!orderVaries) throw new InvalidOperationException("Random twinkle still walks the colors in order.");
            }

            foreach (var sh in shapes)
            {
                first.IconShape = sh;
                foreach (var bd in backdrops)
                {
                    first.CardBackdropMode = bd;
                    win.ApplyProfileAndRebuild(false);
                }
            }
            first.IconShape = "Auto";
            first.CardBackdropMode = "Auto";

            foreach (var t in ThemePalette.All)
            {
                t.ApplySignatureHarmony(first);
                win.ApplyProfileAndRebuild(false);
            }
            win.TriggerIndicatorPreview(1.5);
            first.IsVertical = false;
            first.TrackLengthPx = 640.0;
            foreach (var fs in FrameStylePreset.All)
            {
                first.FrameStyle = fs.Key;
                win.ApplyProfileAndRebuild(false);
            }

            foreach (var ef in EffectPreset.All)
            {
                first.EffectMode = ef.Key;
                win.ApplyProfileAndRebuild(false);
            }

            foreach (var rp in AuraModePreset.All)
            {
                first.ReactiveMode = rp.Key;
                foreach (var fs in FrameStylePreset.All)
                {
                    first.FrameStyle = fs.Key;
                    win.ApplyProfileAndRebuild(false);
                }
            }

            // Exercise all 37 curated swatches + custom #HEX colors + RgbPickerDialog 2D HSV canvas
            foreach (var np in NeonPreset.All)
            {
                first.FrameCustomColor = np.Key;
                first.NeonColor = np.Key;
                first.IndicatorColor = np.Key;
                first.ReactiveColorA = np.Key;
                first.ReactiveColorB = np.Key;
                win.ApplyProfileAndRebuild(false);
            }
            first.FrameCustomColor = "#00FF9C";
            first.NeonColor = "#FF007F";
            first.IndicatorColor = "#FCEE0A";
            first.ReactiveColorA = "#00F0FF";
            first.ReactiveColorB = "#FF003C";
            first.ReactiveMode = "PrismChase";
            first.FrameStyle = "SpineRail";
            first.AuraAffectFrame = true;
            win.ApplyProfileAndRebuild(false);
            // A chosen rail color wins over the flowing case light; "Auto" lets the case light colors through.
            first.FrameCustomColor = "#0000FF";
            var railCol = win.FrameZoneColorForTest();
            if (railCol.R > 4 || railCol.G > 4 || railCol.B < 40)
                throw new InvalidOperationException("Custom rail color is not used while the case light flows on the frame: " + railCol);
            first.FrameCustomColor = "Auto";
            railCol = win.FrameZoneColorForTest();
            if (railCol.R < 4 && railCol.G < 4)
                throw new InvalidOperationException("Rail on Theme Color does not follow the case light colors: " + railCol);
            first.FrameCustomColor = "#00FF9C";
            // The hover mark keeps its own color while the case light flows on the frame and the icons.
            first.ReactiveMode = "CursorStealthWake";
            first.AuraColors = new List<string> { "Amber", "Gold" };
            first.AuraAffectIcons = true;
            first.IconRimMode = "AuraSync";
            first.ShowIndicator = true;
            first.IndicatorColor = "#0000FF";
            win.ApplyProfileAndRebuild(false);
            var indCol = win.IndicatorColorForTest();
            if (indCol.R > 4 || indCol.G > 4 || indCol.B < 200)
                throw new InvalidOperationException("Hover mark color is not kept while the case light is on: " + indCol);
            first.IndicatorColor = "Auto";
            first.IconRimMode = "None";
            first.AuraAffectIcons = false;
            first.ReactiveMode = "PrismChase";
            win.ApplyProfileAndRebuild(false);

            // The old case/rail custom color becomes the still light mode: light off + color → "Sabit Işık" with that
            // color first; a moving light stays and only drops the old override.
            {
                var mig = new DockProfile { ReactiveMode = "Off", FrameCustomColor = "#0000FF", AuraColors = new List<string> { "Cyan", "#0000FF", "Magenta" } };
                mig.MigrateFrameCustomColor();
                mig.EnsureValidAuraColors();
                if (mig.ReactiveMode != "StaticLight" || mig.FrameCustomColor != "Auto" || mig.AuraColors[0] != "#0000FF" || mig.AuraColors.Count != 3 || !mig.AuraAffectFrame)
                    throw new InvalidOperationException("Custom case color was not moved into the still light mode.");
                var mig2 = new DockProfile { ReactiveMode = "PrismChase", FrameCustomColor = "Ultraviolet" };
                mig2.MigrateFrameCustomColor();
                if (mig2.ReactiveMode != "PrismChase" || mig2.FrameCustomColor != "Auto") throw new InvalidOperationException("A moving light was replaced by the migration.");
                var still = new DockProfile { ReactiveMode = "StaticLight", AuraColors = new List<string> { "#FF0000" } };
                still.EnsureValidAuraColors();
                if (still.AuraColors.Count != 1) throw new InvalidOperationException("The still light did not keep a single color.");
                double sb;
                var sc = AuraColorMath.SampleZone("StaticLight", 0.3, 5.0, new[] { WpfColor.FromRgb(255, 0, 0) }, 1, 0, 0, 0, 0, out sb);
                var sc2 = AuraColorMath.SampleZone("StaticLight", 0.9, 99.0, new[] { WpfColor.FromRgb(255, 0, 0) }, 1, 0.5, 1, 1, 1, out sb);
                if (sc != WpfColor.FromRgb(255, 0, 0) || sc2 != sc) throw new InvalidOperationException("The still light moves or changes color.");
                first.ReactiveMode = "StaticLight";
                first.AuraAffectFrame = true;
                first.AuraColors = new List<string> { "#0000FF" };
                first.EnsureValidAuraColors();
                win.ApplyProfileAndRebuild(false);
                var z = win.FrameZoneColorForTest();
                if (z.B < 150 || z.R > 60) throw new InvalidOperationException("The still light does not paint the frame in its color: " + z);
                first.ReactiveMode = "PrismChase";
                win.ApplyProfileAndRebuild(false);
            }

            var testPicker = new RgbPickerDialog(null, "Selftest Özel RGB", System.Windows.Media.Color.FromRgb(0, 240, 255));
            testPicker.Close();

            // Verify Free Position (SnapToEdges = false) vs Magnetic Edge Snap (SnapToEdges = true)
            var waTest = SystemParameters.WorkArea;
            first.SnapToEdges = false;
            win.Left = waTest.Left - 30.0 + 16.0; // 16px from edge (inside 32px snap zone!)
            win.Top  = waTest.Top  - 30.0 + 18.0; // 18px from top edge
            double settledLeft = win.Left;
            double settledTop  = win.Top;
            win.SnapToNearestEdge();
            if (Math.Abs(win.Left - settledLeft) > 0.5 || Math.Abs(win.Top - settledTop) > 0.5)
                throw new InvalidOperationException("Free position mode moved dock unexpectedly!");

            first.SnapToEdges = true;
            win.SnapToNearestEdge();
            if (Math.Abs((win.Left + 30.0) - (waTest.Left + 6.0)) > 2.0)
                throw new InvalidOperationException("Edge snap mode failed to snap within 32px zone!");
            first.SnapToEdges = false;

            // Verify off-screen & under-taskbar auto-rescue!
            win.Left = 99999.0;
            win.Top  = waTest.Bottom + 45.0;
            win.EnsureMinimumOnScreenVisibility();
            if (win.Top + win.Height - 30.0 > waTest.Bottom + 2.0 || win.Left + win.Width - 30.0 > 10000.0)
                throw new InvalidOperationException("Off-screen / under-taskbar dock failed to auto-rescue!");
            win.CenterOnPrimaryScreen();

            // Exercise 2..7 Multi-Stop Color Sequencer + Clamp (1 -> 2 min, 9 -> 7 max) + Liquid Mouse Trail modes!
            first.AuraColors = new List<string> { "LaserCyan", "HotPink", "CyberYellow", "MatrixGreen", "Violet", "Flame", "#00FF9C", "Extra8", "Extra9" };
            first.EnsureValidAuraColors();
            if (first.AuraColors.Count != 7)
                throw new InvalidOperationException("AuraColors max-7 clamp failed! Count=" + first.AuraColors.Count);

            // Wake-on-approach keeps a single color, and spreads 2–7 colors along the case.
            string previousMode = first.ReactiveMode;
            first.ReactiveMode = "DockBreathe";
            first.AuraColors = new List<string> { "LaserCyan" };
            first.EnsureValidAuraColors();
            if (first.AuraColors.Count != 1) throw new InvalidOperationException("Wake-on-approach did not keep a single color.");
            var wakeCols = new[] { WpfColor.FromRgb(255, 0, 0), WpfColor.FromRgb(0, 0, 255) };
            double wakeBoost;
            var wakeLeft = AuraColorMath.SampleZone("DockBreathe", 0.0, 0, wakeCols, 2, 0.5, 0, 0, 0, out wakeBoost);
            var wakeRight = AuraColorMath.SampleZone("DockBreathe", 1.0, 0, wakeCols, 2, 0.5, 0, 0, 0, out wakeBoost);
            var wakeMiddle = AuraColorMath.SampleZone("DockBreathe", 0.5, 0, wakeCols, 2, 0.5, 0, 0, 0, out wakeBoost);
            // First color in the middle, the second mirrored out to both ends.
            if (wakeMiddle.R <= wakeMiddle.B || wakeLeft.B <= wakeLeft.R || wakeRight.B <= wakeRight.R || wakeLeft != wakeRight)
                throw new InvalidOperationException("Wake-on-approach does not mirror its colors from the middle.");
            // With the pointer near the left end, the first color follows it there.
            var wakeAtPointer = AuraColorMath.SampleZone("DockBreathe", 0.2, 0, wakeCols, 2, 0.2, 1.0, 0, 0, out wakeBoost);
            var wakeMidAway = AuraColorMath.SampleZone("DockBreathe", 0.5, 0, wakeCols, 2, 0.2, 1.0, 0, 0, out wakeBoost);
            if (wakeAtPointer.R <= wakeAtPointer.B || wakeMidAway.R >= wakeMiddle.R)
                throw new InvalidOperationException("Wake-on-approach color center does not follow the pointer.");
            first.ReactiveMode = previousMode;
            // Dragging a color chip: red dragged to the front becomes color 1, the rest keep their order.
            first.AuraColors = new List<string> { "LaserCyan", "HotPink", "#FF0000" };
            first.MoveAuraColor(2, 0);
            if (string.Join(",", first.AuraColors) != "#FF0000,LaserCyan,HotPink") throw new InvalidOperationException("Color reorder to the front failed.");
            first.MoveAuraColor(0, 2);
            first.MoveAuraColor(5, 0);
            first.MoveAuraColor(-1, 1);
            if (string.Join(",", first.AuraColors) != "LaserCyan,HotPink,#FF0000") throw new InvalidOperationException("Color reorder to the end or out-of-range move failed.");
            first.EnsureValidAuraColors();
            if (first.AuraColors.Count < 2) throw new InvalidOperationException("Multi-color modes lost their second color.");

            var breathColors = new[] { WpfColor.FromRgb(0, 200, 0), WpfColor.FromRgb(255, 0, 0) };
            double boost;
            foreach (double phase in new[] { 0.0, Math.PI / 2, Math.PI, 1.5 * Math.PI, 2 * Math.PI })
            {
                var sample = AuraColorMath.SampleZone("SingleBreathe", 0.75, phase, breathColors, 2, 0, 0, 0, 0, out boost);
                // Never fully dark: the dimmest point keeps about a third of the color, the peak is the full color.
                double level = AuraColorMath.SingleBreatheLevel(phase);
                if (sample.R != 0 || sample.B != 0 || Math.Abs(sample.G - 200 * level) > 1.5 || sample.G < 60)
                    throw new InvalidOperationException("Single-color breathing cycle mismatch.");
                if (Math.Abs(phase - Math.PI) < 0.01 && sample.G < 199)
                    throw new InvalidOperationException("Single-color breathing never reaches full color.");
            }
            string[] multiModes = new string[] { "DualColorWave", "SingleBreathe", "DualBreathe", "ScannerComet", "CyberPulse", "CursorRadar", "CursorStealthWake", "CursorPrismRGB", "ShockwaveRipple" };
            for (int mi = 0; mi < multiModes.Length; mi++)
            {
                first.ReactiveMode = multiModes[mi];
                win.ApplyProfileAndRebuild(false);
            }
            // Test all 10 true-conic IconRimPreset modes (1, 3, and 7 colors + theme tint disabled & enabled!)
            string[] tintStates = new string[] { "Off", "On" };
            foreach (var ts in tintStates)
            {
                first.IconThemeTint = ts;
                first.IconRimColors = new List<string> { "LaserCyan" };
                foreach (var irp in IconRimPreset.All)
                {
                    first.IconRimMode = irp.Key;
                    win.ApplyProfileAndRebuild(false);
                }
                first.IconRimColors = new List<string> { "LaserCyan", "HotPink", "CyberYellow", "#00FF9C" };
                foreach (var irp in IconRimPreset.All)
                {
                    first.IconRimMode = irp.Key;
                    win.ApplyProfileAndRebuild(false);
                }
            }
            first.IconThemeTint = "Off";
            first.IconRimMode = "CometTail";
            win.SmokeTestContextMenu();

            // Test context menu when UsesCustomColors == true (7/7 stops submenu active)
            first.ReactiveMode = "DualColorWave";
            win.SmokeTestContextMenu();

            first.FrameCustomColor = "Auto";
            first.ReactiveMode = "Off";

            // Exercise new frameless tabbed SettingsWindow studio UI + dynamic panel hiding assertions!
            win.SmokeTestContextMenu();
            OpenSettings(first.Id);
            string expectedTitle = Localization.Current == "tr" ? "Docklet Stüdyo" : "Docklet Studio";
            if (_settingsWindow.Title != expectedTitle)
                throw new InvalidOperationException("Studio title does not match the active language.");
            if (ConfigStore.Load().Language != Localization.Current)
                throw new InvalidOperationException("The selected language was not persisted.");
            if (Localization.Current == "en" &&
                (EffectPreset.All.First(e => e.Key == "Barrel3D").DisplayName.IndexOf("Strong 3D Wheel", StringComparison.Ordinal) < 0 ||
                 !_trayIcon.ContextMenuStrip.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(e => e.Text == "Automatic game mode")))
                throw new InvalidOperationException("The English preset or tray label did not load.");
            if (Localization.Current == "de" &&
                !_trayIcon.ContextMenuStrip.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(e => e.Text == "Automatischer Spielmodus"))
                throw new InvalidOperationException("German tray labels did not load.");
            if (Localization.Current == "es" &&
                !_trayIcon.ContextMenuStrip.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(e => e.Text == "Modo de juego automático"))
                throw new InvalidOperationException("Spanish tray labels did not load.");


            SetDockVisible(first.Id, false);
            // The update icon in the Studio header shows only while a newer release is waiting.
            if (_settingsWindow.UpdateBadgeShownForTest) throw new InvalidOperationException("Update icon shown without an update.");
            Updater.SetAvailableForTest(new Updater.Release { Version = new Version(99, 0, 0, 0), Tag = "v99.0.0", Notes = "", ZipUrl = "https://github.com/x.zip" });
            if (!_settingsWindow.UpdateBadgeShownForTest) throw new InvalidOperationException("Update icon missing while an update is waiting.");
            Updater.SetAvailableForTest(null);
            if (_settingsWindow.UpdateBadgeShownForTest) throw new InvalidOperationException("Update icon stayed after the update went away.");
            // The Studio search finds a setting on another page and opens that page.
            string namesSetting = Localization.Text("Simge adları");
            if (_settingsWindow.SearchResultCountForTest(namesSetting.Substring(0, 6)) < 1) throw new InvalidOperationException("Search did not find the names setting.");
            if (_settingsWindow.SearchResultCountForTest("qqzzxx") != 0) throw new InvalidOperationException("Search found a setting for nonsense.");
            var namesHit = _settingsWindow.FindSettings(namesSetting).First();
            _settingsWindow.GoToSetting(namesHit.Item1, namesHit.Item2);
            _settingsWindow.SearchResultCountForTest("");
            if (_settingsWindow.IsStudioPreviewVisibleForTest)
                throw new InvalidOperationException("A hidden dock still has a visible studio preview.");
            SetDockVisible(first.Id, true);
            if (!_settingsWindow.IsStudioPreviewVisibleForTest)
                throw new InvalidOperationException("The studio preview did not return when the dock was shown.");
            NotifySettingsRefresh();
            if (_settingsWindow.IsAuraControlsVisibleForTest || _settingsWindow.IsAuraColorPickerVisibleForTest)
                throw new InvalidOperationException("Off mode should hide Aura controls and color picker!");

            first.ReactiveMode = "SpectrumWave";
            NotifySettingsRefresh();
            if (!_settingsWindow.IsAuraControlsVisibleForTest || _settingsWindow.IsAuraColorPickerVisibleForTest)
                throw new InvalidOperationException("Rainbow mode should show speed/glow but HIDE color picker!");

            first.ReactiveMode = "DualColorWave";
            NotifySettingsRefresh();
            if (!_settingsWindow.IsAuraControlsVisibleForTest || !_settingsWindow.IsAuraColorPickerVisibleForTest)
                throw new InvalidOperationException("Customizable 2-7 color mode should SHOW color picker!");

            first.AuraColors = new List<string> { "Cyan", "Magenta" };
            first.EnsureValidAuraColors();
            first.ReactiveMode = "Off";
            NotifySettingsRefresh();

            // Verify 100% 4-language preset & badge completeness
            VerifyLocalizationCatalogCompleteness();

            // Desktop host windows must never count as a fullscreen game; a real dock window is not a desktop host.
            IntPtr shell = GameMode.ShellWindowForTest;
            if (shell != IntPtr.Zero && !GameMode.IsDesktopWindow(shell))
                throw new InvalidOperationException("The shell desktop window was not recognized.");
            if (GameMode.IsDesktopWindow(new System.Windows.Interop.WindowInteropHelper(win).Handle))
                throw new InvalidOperationException("A dock window was classified as the desktop.");

            VerifyGameList(win);
            VerifyCustomIcon(win, first);
            VerifyThemeFile();
            VerifyRunningDots(win, first);
            VerifyGroupsAndLayouts(win);
            if (_settingsWindow != null && _settingsWindow.ThemeCardCountForTest != ThemePalette.All.Count())
                throw new InvalidOperationException("The theme gallery does not show every theme.");
            if (_settingsWindow != null)
            {
                // The theme section folds and unfolds, and the folded state is saved.
                if (!_settingsWindow.SectionOpenForTest("ThemeGallery")) throw new InvalidOperationException("The theme section starts folded.");
                _settingsWindow.ToggleSectionForTest("ThemeGallery");
                if (_settingsWindow.SectionOpenForTest("ThemeGallery") || !ConfigStore.Load().CollapsedSections.Contains("ThemeGallery"))
                    throw new InvalidOperationException("The theme section did not fold or its state was not saved.");
                _settingsWindow.ToggleSectionForTest("ThemeGallery");
                if (!_settingsWindow.SectionOpenForTest("ThemeGallery") || ConfigStore.Load().CollapsedSections.Contains("ThemeGallery"))
                    throw new InvalidOperationException("The theme section did not unfold.");
            }

            // The automatic theme mirrors the Windows mode and accent and is usable like any other theme.
            var windowsAuto = ThemePalette.Get(ThemePalette.WindowsAutoKey);
            var windowsBase = ThemePalette.Get(SystemTheme.AppsUseLightTheme() ? "Win11Light" : "Win11Dark");
            if (windowsAuto.Key != ThemePalette.WindowsAutoKey || windowsAuto.AccentColor != SystemTheme.AccentColor() || windowsAuto.BgTop != windowsBase.BgTop)
                throw new InvalidOperationException("The Windows theme does not follow the system colors.");
            windowsAuto.ApplySignatureHarmony(first);
            if (first.NeonColor != NeonPreset.ToHex(SystemTheme.AccentColor())) throw new InvalidOperationException("The Windows theme lighting ignores the accent color.");
            win.ApplyProfileAndRebuild(false);
            ApplyWindowsThemeChange(); // No change on disk: must be a harmless no-op.

            // The legacy "Dock" Run value is only ours when it launches Dock.exe.
            if (!ConfigStore.IsOwnRunValue("\"C:\\Tools\\Dock Studio\\Dock.exe\"") || !ConfigStore.IsOwnRunValue("\"C:\\Tools\\Docklet\\Docklet.exe\"")
                || ConfigStore.IsOwnRunValue("\"C:\\Other\\NotDock.exe\"") || ConfigStore.IsOwnRunValue("\"C:\\Other\\MyDocklet.exe\"")
                || ConfigStore.IsOwnRunValue(null) || ConfigStore.IsOwnRunValue(""))
                throw new InvalidOperationException("Legacy startup value ownership check failed.");

            // Settings of the old "Dock" folder move to the new one once, completely, and never over existing settings.
            {
                string mig = Path.Combine(Path.GetTempPath(), "docklet-migrate-" + Guid.NewGuid().ToString("N"));
                string oldDir = Path.Combine(mig, "Dock"), newDir = Path.Combine(mig, "Docklet");
                Directory.CreateDirectory(Path.Combine(oldDir, "backups"));
                File.WriteAllText(Path.Combine(oldDir, "docks.json"), "{\"old\":1}");
                File.WriteAllText(Path.Combine(oldDir, "backups", "a.json"), "x");
                try
                {
                    if (!AppIdentity.MigrateLegacy(oldDir, newDir)) throw new InvalidOperationException("Old settings were not moved to the Docklet folder.");
                    if (File.ReadAllText(Path.Combine(newDir, "docks.json")) != "{\"old\":1}" || !File.Exists(Path.Combine(newDir, "backups", "a.json")))
                        throw new InvalidOperationException("The settings move left files behind.");
                    if (!File.Exists(Path.Combine(oldDir, "docks.json"))) throw new InvalidOperationException("The settings move removed the old copy.");
                    File.WriteAllText(Path.Combine(newDir, "docks.json"), "{\"new\":1}");
                    if (AppIdentity.MigrateLegacy(oldDir, newDir) || File.ReadAllText(Path.Combine(newDir, "docks.json")) != "{\"new\":1}")
                        throw new InvalidOperationException("Old settings overwrote existing Docklet settings.");
                    if (Directory.GetDirectories(mig).Any(d => d.Contains(".moving-"))) throw new InvalidOperationException("The settings move left a temporary folder.");
                    if (AppIdentity.MigrateLegacy(Path.Combine(mig, "missing"), Path.Combine(mig, "other"))) throw new InvalidOperationException("A missing old folder was migrated.");
                }
                finally { Directory.Delete(mig, true); }
            }

            // Crash logs of the isolated selftest stay inside its temporary profile.
            if (!CrashLog.LogPath.StartsWith(Path.GetDirectoryName(ConfigStore.ConfigPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Selftest crash log escaped the isolated profile.");

            // Verify NativeIcons frozen downscale (<= 128px)
            var testIcon = NativeIcons.GetCachedIcon(Path.Combine(sysDir, "notepad.exe"));
            if (testIcon == null || !testIcon.IsFrozen || testIcon.PixelWidth > 128 || testIcon.PixelHeight > 128)
                throw new InvalidOperationException("NativeIcons failed frozen/128px optimization check.");

            // Verify Adaptive Hibernation: static idle dock sleeps (0% CPU) and wakes immediately on interaction!
            // This interaction test requires rendering to be allowed regardless of the host foreground window.
            bool restoreAutoGameMode = Config.AutoGameMode;
            Config.AutoGameMode = false;
            UpdateGameMode();
            first.ReactiveMode = "Off";
            first.IconRimMode = "StaticCustom";
            win.ApplyProfileAndRebuild(false);
            win.ForceSettleAndCheckSleepForTest();
            if (!win.IsRenderLoopSleepingForTest)
                throw new InvalidOperationException("Idle static dock failed to enter zero-CPU sleep state!");
            win.TriggerIndicatorPreview(0.5);
            if (win.IsRenderLoopSleepingForTest)
                throw new InvalidOperationException("Sleeping dock failed to wake on interaction!");

            first.ReactiveMode = "DualColorWave";
            win.ApplyProfileAndRebuild(false);
            win.VerifyDistantAnimationSleepForTest();

            VerifyWindowCover();

            Config.AutoGameMode = restoreAutoGameMode;
            UpdateGameMode();

            // Exercise each settings section.
            for (int ti = 0; ti < 6; ti++) _settingsWindow.SwitchTab(ti);

            // Dragging color chips in the Studio: the last chip dropped on the first becomes color 1,
            // for the case-light colors and for the icon-rim colors alike.
            first.ReactiveMode = "DualColorWave";
            first.AuraColors = new List<string> { "LaserCyan", "HotPink", "#FF0000" };
            first.IconRimMode = "StaticCustom";
            first.IconRimColors = new List<string> { "LaserCyan", "HotPink", "#FF0000" };
            win.ApplyProfileAndRebuild(false);
            NotifySettingsRefresh();
            _settingsWindow.SwitchTab(1);
            _settingsWindow.DragColorChipForTest(false, 2, 0);
            if (string.Join(",", first.AuraColors) != "#FF0000,LaserCyan,HotPink")
                throw new InvalidOperationException("Dragging a case-light color chip did not reorder it: " + string.Join(",", first.AuraColors));
            _settingsWindow.SwitchTab(2);
            _settingsWindow.DragColorChipForTest(true, 2, 0);
            if (string.Join(",", first.IconRimColors) != "#FF0000,LaserCyan,HotPink")
                throw new InvalidOperationException("Dragging an icon-rim color chip did not reorder it: " + string.Join(",", first.IconRimColors));
            // Dropping into the gap between two colors squeezes it in there.
            _settingsWindow.DragColorChipForTest(true, 0, 1, true);
            if (string.Join(",", first.IconRimColors) != "LaserCyan,#FF0000,HotPink")
                throw new InvalidOperationException("Dropping an icon-rim color between two colors did not insert it there: " + string.Join(",", first.IconRimColors));
            _settingsWindow.SwitchTab(1);
            _settingsWindow.DragColorChipForTest(false, 0, 1, true);
            if (string.Join(",", first.AuraColors) != "LaserCyan,#FF0000,HotPink")
                throw new InvalidOperationException("Dropping a case-light color between two colors did not insert it there: " + string.Join(",", first.AuraColors));
            // The hover-mark color can be picked right on the case-light tab too.
            _settingsWindow.PickCompactIndicatorColorForTest("HotPink");
            if (first.IndicatorColor != "HotPink" || !first.ShowIndicator)
                throw new InvalidOperationException("The case-light tab's hover-mark picker did not set the color: " + first.IndicatorColor);
            _settingsWindow.PickCompactIndicatorColorForTest("Auto");
            if (first.IndicatorColor != "Auto")
                throw new InvalidOperationException("The case-light tab's hover-mark picker did not go back to Automatic.");
            _settingsWindow.SwitchTab(0);

            first.IsVertical = true;
            first.Theme = "MacDark";
            first.FrameStyle = "ThemeDefault";
            first.EffectMode = "Hybrid3DWave";
            win.ApplyProfileAndRebuild(false);

            // This test pumps the dispatcher for the persistence timer. Keep it after the
            // other assertions so real mouse events cannot change their simulated hover state.
            VerifyWheelRestart();
        }

        /// <summary>
        /// Renders demo docks and the studio to PNG files from an isolated profile that holds only
        /// Windows system apps, so README images never show personal shortcuts.
        /// </summary>
        /// <summary>Frame-rate benchmark on a demo dock; the app exits when it is done.</summary>
        internal void RunFpsBench(string reportFile)
        {
            var first = Config.Docks.First();
            var win = GetWindow(first.Id);
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var exe in new[] { Path.Combine(winDir, "explorer.exe"), Path.Combine(sysDir, "notepad.exe"), Path.Combine(sysDir, "calc.exe"),
                Path.Combine(sysDir, "mspaint.exe"), Path.Combine(sysDir, "cmd.exe"), Path.Combine(sysDir, "taskmgr.exe"), Path.Combine(sysDir, "control.exe"),
                Path.Combine(sysDir, "charmap.exe"), Path.Combine(sysDir, "magnify.exe"), Path.Combine(sysDir, "osk.exe"), Path.Combine(sysDir, "msinfo32.exe"),
                Path.Combine(sysDir, "resmon.exe"), Path.Combine(sysDir, "regedt32.exe"), Path.Combine(winDir, "regedit.exe") })
                if (File.Exists(exe)) win.AddPath(exe);
            ThemePalette.Get("LiquidGlass").ApplySignatureHarmony(first);
            first.Theme = "LiquidGlass";
            first.VisibleSlots = 7;
            first.IconSize = 46;
            // Seven icons show at a time, so every style has to scroll the other seven in.
            first.TrackLengthPx = 7 * (46 + Math.Max(10.0, Math.Min(15.0, 46 * 0.42)));
            var bench = new FpsBench(this, win, first, reportFile, ExitApp);
            if (Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--case", StringComparison.OrdinalIgnoreCase)))
            {
                bench.StartCase();
                return;
            }
            bench.Start(EffectPreset.All.Select(ef => ef.Key), new[] { "DockBreathe", "CursorStealthWake", "PrismChase", "CalmFade" });
        }

        /// <summary>
        /// "--perfbench &lt;docks.json&gt; &lt;report&gt; &lt;seconds&gt; [--hover]": runs a copy of a real layout and writes the CPU
        /// time, dock frames and memory used after a 3 second warm-up. --hover sweeps a pretend pointer over each dock.
        /// </summary>
        internal void RunPerfBench(string report, int seconds, bool hover)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var self = System.Diagnostics.Process.GetCurrentProcess();
            double cpu0 = 0, t0 = 0;
            int frames0 = 0;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(hover ? 15 : 250) };
            timer.Tick += (s, e) =>
            {
                double t = clock.Elapsed.TotalSeconds;
                if (hover)
                {
                    var list = _windows.Values.ToList();
                    int at = (int)(t / 1.5) % list.Count;
                    for (int i = 0; i < list.Count; i++)
                        if (i == at) list[i].BenchPointer(0.5 + 0.47 * Math.Sin(t * Math.PI * 2 / 1.3));
                        else if (i == (at + list.Count - 1) % list.Count && t % 1.5 < 0.05) list[i].BenchPointer(-1);
                }
                if (t0 == 0 && t >= 3)
                {
                    self.Refresh();
                    cpu0 = self.TotalProcessorTime.TotalSeconds; t0 = t; frames0 = DockWindow.BenchWorkFrames;
                }
                if (t0 == 0 || t < t0 + seconds) return;
                timer.Stop();
                self.Refresh();
                double span = t - t0;
                File.WriteAllText(report, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "cpu {0:0.0}% of one core | dock frames/s {1:0} | private {2:0} MB | managed {3:0} MB",
                    (self.TotalProcessorTime.TotalSeconds - cpu0) / span * 100, (DockWindow.BenchWorkFrames - frames0) / span,
                    self.PrivateMemorySize64 / 1048576.0, GC.GetTotalMemory(false) / 1048576.0));
                ExitApp();
            };
            timer.Start();
        }

        /// <summary>
        /// "--gifframes &lt;dir&gt;": numbered PNG frames of a few short demos (magnify sweep, 3D wheel scrolling,
        /// frame lighting, color twinkle, case animation) for the README animations. tools/make-gifs.py joins them.
        /// </summary>
        internal void RenderGifFrames(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var first = Config.Docks.First();
            var win = GetWindow(first.Id);
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var exe in new[] { Path.Combine(winDir, "explorer.exe"), Path.Combine(sysDir, "notepad.exe"), Path.Combine(sysDir, "calc.exe"),
                Path.Combine(sysDir, "mspaint.exe"), Path.Combine(sysDir, "cmd.exe"), Path.Combine(sysDir, "taskmgr.exe"), Path.Combine(sysDir, "control.exe"),
                Path.Combine(sysDir, "charmap.exe"), Path.Combine(sysDir, "magnify.exe"), Path.Combine(sysDir, "osk.exe") })
                if (File.Exists(exe)) win.AddPath(exe);
            first.Title = "Demo";
            win.UpdateRunning(new HashSet<string> { "explorer", "calc" });
            var allItems = first.Items.ToList();
            const double dt = 1.0 / 25.0;
            Action<string, Action<DockProfile>, double, Action<double>> clip = (name, setup, seconds, drive) =>
            {
                ThemePalette.Get("MacDark").ApplySignatureHarmony(first);
                first.Theme = "MacDark";
                first.IsVertical = false;
                first.CardBackdropMode = "None";
                first.EffectMode = "Magnify";
                first.ReactiveMode = "Off";
                first.IconRimMode = "None";
                first.ShellAnimation = "Off";
                win.IconRevealIgnoresScreenCursorForTest = true;
                first.IconSize = 46;
                // Seven icons that all fit; the wheel clip puts the rest back and shows five at a time.
                first.Items = allItems.Take(7).ToList();
                first.TrackLengthPx = 7 * 61;
                setup(first);
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.BenchPointer(-1);
                for (int k = 0; k < 10; k++) win.StepFrame(dt); // settle
                string dir = Path.Combine(outDir, name);
                Directory.CreateDirectory(dir);
                int frames = (int)Math.Round(seconds / dt);
                for (int f = 0; f < frames; f++)
                {
                    drive(f * dt);
                    win.StepFrame(dt);
                    SaveVisual(win, Path.Combine(dir, f.ToString("D3") + ".png"), 1);
                }
                win.BenchPointer(-1);
            };
            clip("magnify", p => { }, 3.2, t => win.BenchPointer(t < 0.3 ? -1 : 0.5 - 0.42 * Math.Cos((t - 0.3) * Math.PI * 2 / 2.9)));
            clip("wheel", p => { p.EffectMode = "Hybrid3DWave"; p.Theme = "LiquidGlass"; ThemePalette.Get("LiquidGlass").ApplySignatureHarmony(p); p.CardBackdropMode = "Auto"; p.Items = allItems.ToList(); p.TrackLengthPx = 5 * 61; },
                3.6, t => { int step = (int)Math.Round(t / dt); if (step % 15 == 5) win.ScrollByWheel(step < 50 ? -120 : 120); });
            clip("lighting", p => { p.ReactiveMode = "PrismChase"; p.AuraAffectFrame = true; p.AuraColors = new List<string> { "LaserCyan", "HotPink", "CyberYellow" }; }, 3.2, t => { });
            clip("twinkle", p => { p.IconRimMode = "ColorTwinkle"; p.CardBackdropMode = "Auto"; p.IconRimColors = new List<string> { "LaserCyan", "HotPink", "CyberYellow" }; }, 4.0, t => { });
            clip("reveal", p => { p.IconRimMode = "ApproachReveal"; p.IconRimColors = new List<string> { "LaserCyan", "HotPink" }; p.CardBackdropMode = "Auto"; }, 4.0, t => win.BenchPointer(t < 0.6 || t > 3.4 ? -1 : 0.08 + 0.84 * (t - 0.6) / 2.8));
            clip("case", p => { p.ShellAnimation = "Aurora"; p.AuraColors = new List<string> { "LaserCyan", "HotPink", "#7C3AED" }; }, 3.2, t => { });
        }

        /// <summary>
        /// Checks that every shortcut picture shows on screen in every look: each icon background with each case fill,
        /// every theme, frame and case animation on a clear case, and every ready-made look, in both directions.
        /// Writes one line per problem to <paramref name="outFile"/>; the run fails when any icon is hidden.
        /// </summary>
        public void RunIconCheck(string outFile)
        {
            var first = Config.Docks.First();
            var win = GetWindow(first.Id);
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var paths = new List<string> { Path.Combine(winDir, "explorer.exe"), Path.Combine(sysDir, "notepad.exe"), Path.Combine(sysDir, "cmd.exe"),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
            // Shortcuts people really add: Start menu links, desktop links and web/game links.
            Func<string, string, IEnumerable<string>> some = (dir, pattern) =>
            {
                try { return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories).Take(2).ToList() : new List<string>(); }
                catch (Exception) { return new List<string>(); }
            };
            paths.AddRange(some(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "*.lnk"));
            paths.AddRange(some(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "*.lnk"));
            paths.AddRange(some(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "*.url"));
            foreach (var path in paths) win.AddPath(path);
            first.TrackLengthPx = 0;
            var problems = new List<string>();
            int runs = 0;
            Action<string> check = label =>
            {
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(-1);
                win.ShellAnimationTimeForTest(1.0);
                runs++;
                var hidden = win.HiddenIconsForTest();
                if (hidden.Count > 0)
                {
                    problems.Add(label + ": " + string.Join(", ", hidden));
                    SaveVisual(win, Path.Combine(Path.GetDirectoryName(outFile), "hidden-" + problems.Count + ".png"));
                }
            };
            string[] backdrops = { "None", "Auto", "TintedGlass", "Frosted", "Transparent", "AccentFill", "Outline", "Pearl" };
            string[] fills = { "Theme", "Transparent", "Smoked", "Custom", "TwoTone", "Dotted", "Carbon", "Aurora", "Frost", "Blueprint", "Wallpaper" };
            foreach (bool vertical in new[] { false, true })
            {
                first.IsVertical = vertical;
                string dir = vertical ? "v " : "h ";
                foreach (var preset in DesignPreset.All) { preset.ApplyTo(first); check(dir + "look " + preset.Key); }
                DesignPreset.All[0].ApplyTo(first);
                first.ShellAnimation = "Off";
                foreach (var b in backdrops)
                    foreach (var f in fills) { first.CardBackdropMode = b; first.ShellFillMode = f; check(dir + "icons " + b + " case " + f); }
                first.ShellFillMode = "Transparent";
                foreach (var b in new[] { "None", "Transparent" })
                {
                    first.CardBackdropMode = b;
                    foreach (var theme in ThemePalette.All) { first.Theme = theme.Key; check(dir + "theme " + theme.Key + " icons " + b); }
                    foreach (var fs in FrameStylePreset.All) { first.FrameStyle = fs.Key; check(dir + "frame " + fs.Key + " icons " + b); }
                    foreach (var anim in ShellAnimator.Modes) { first.ShellAnimation = anim; check(dir + "animation " + anim + " icons " + b); }
                    first.ShellAnimation = "Off";
                    foreach (var rim in IconRimPreset.All) { first.IconRimMode = rim.Key; check(dir + "rim " + rim.Key + " icons " + b); }
                    first.NameLabels = "Always"; check(dir + "names always icons " + b); first.NameLabels = null;
                }
            }
            File.WriteAllLines(outFile, new[] { runs + " looks checked, " + problems.Count + " with hidden icons" }.Concat(problems));
            if (problems.Count > 0) Environment.ExitCode = 4;
        }

        public void RenderScreenshots(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var first = Config.Docks.First();
            var win = GetWindow(first.Id);
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var exe in new[] { Path.Combine(winDir, "explorer.exe"), Path.Combine(sysDir, "notepad.exe"), Path.Combine(sysDir, "calc.exe"),
                Path.Combine(sysDir, "mspaint.exe"), Path.Combine(sysDir, "cmd.exe"), Path.Combine(sysDir, "taskmgr.exe"), Path.Combine(sysDir, "control.exe") })
                win.AddPath(exe);
            first.Title = "Demo";
            first.EffectMode = "Hybrid3DWave";

            foreach (bool vertical in new[] { false, true })
            {
                first.IsVertical = vertical;
                first.TrackLengthPx = 0;
                foreach (var theme in ThemePalette.All)
                {
                    theme.ApplySignatureHarmony(first);
                    first.Theme = theme.Key;
                    win.ApplyProfileAndRebuild(false);
                    win.CenterOnPrimaryScreen();
                    SaveVisual(win, Path.Combine(outDir, (vertical ? "v-" : "h-") + theme.Key + ".png"));
                }
            }
            // New default look: tile-less shelf with magnify, at rest and with the pointer on an icon.
            win.UpdateRunning(new HashSet<string> { "explorer", "calc" });
            foreach (bool vertical in new[] { false, true })
            {
                first.IsVertical = vertical;
                foreach (var key in new[] { "MacDark", "WindowsAuto", "LiquidGlass" })
                {
                    ThemePalette.Get(key).ApplySignatureHarmony(first);
                    first.Theme = key;
                    first.CardBackdropMode = "None";
                    first.EffectMode = "Magnify";
                    win.ApplyProfileAndRebuild(false);
                    win.CenterOnPrimaryScreen();
                    string tag = (vertical ? "shelf-v-" : "shelf-h-") + key;
                    win.SimulateHover(-1);
                    SaveVisual(win, Path.Combine(outDir, tag + ".png"));
                    win.SimulateHover(3);
                    SaveVisual(win, Path.Combine(outDir, tag + "-hover.png"));
                    win.SimulateHover(-1);
                }
            }
            // Icon rims on a shelf and on tiles: pictures must sit centred inside the ring, never under it.
            first.IsVertical = false;
            foreach (var backdrop in new[] { "None", "Auto" })
            {
                ThemePalette.Get("LiquidGlass").ApplySignatureHarmony(first);
                first.Theme = "LiquidGlass";
                first.FrameStyle = "SpineRail";
                first.CardBackdropMode = backdrop;
                first.EffectMode = "Hybrid3DWave";
                first.IconRimMode = "StaticCustom";
                first.IconShape = "Squircle";
                first.IconSize = 32;
                first.AuraGlowPercent = 0;
                first.ShellFillMode = backdrop == "None" ? "Wallpaper" : "Theme";
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(2);
                SaveVisual(win, Path.Combine(outDir, "rim-" + backdrop + ".png"));
                win.SimulateHover(-1);
                // Same dock standing on the right edge: the hover line must stay fully visible beside the ring.
                first.IsVertical = true;
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(2);
                SaveVisual(win, Path.Combine(outDir, "rim-v-" + backdrop + ".png"));
                win.SimulateHover(-1);
                first.IsVertical = false;
            }
            // The newer case styles, backgrounds, tile materials and rims, one combination each.
            var combos = new[]
            {
                new[] { "OutlineOnly", "Aurora", "Outline", "TwinComet", "Pebble" },
                new[] { "DashedNeon", "Blueprint", "AccentFill", "DashedOrbit", "Soft" },
                new[] { "BevelSlab", "Carbon", "Auto", "Twinkle", "Squircle" },
                new[] { "CapsulePill", "Frost", "Pearl", "None", "Circle" }
            };
            first.EffectMode = "Magnify";
            first.IconSize = 40;
            first.AuraGlowPercent = 60;
            foreach (var combo in combos)
            {
                ThemePalette.Get("MacDark").ApplySignatureHarmony(first);
                first.Theme = "MacDark";
                first.FrameStyle = combo[0];
                first.ShellFillMode = combo[1];
                first.CardBackdropMode = combo[2];
                first.IconRimMode = combo[3];
                first.IconShape = combo[4];
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(-1);
                SaveVisual(win, Path.Combine(outDir, "style-" + combo[0] + ".png"));
            }
            // "Renk Renk Işıltı" at a few moments: each icon at its own brightness and color.
            first.IconRimMode = "ColorTwinkle";
            first.IconRimColors = new List<string> { "LaserCyan", "HotPink", "CyberYellow" };
            first.CardBackdropMode = "Auto";
            first.IconShape = "Squircle";
            first.FrameStyle = "ThemeDefault";
            first.ShellFillMode = "Auto";
            win.ApplyProfileAndRebuild(false);
            win.CenterOnPrimaryScreen();
            foreach (double at in new[] { 2.0, 4.5, 7.0 })
            {
                win.SetRimClockForTest(at);
                SaveVisual(win, Path.Combine(outDir, "colortwinkle-" + at.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".png"));
            }
            // Every case style in both directions, with and without the light flowing on the frame, to look for
            // corner spill, shifted glows and cut edges.
            foreach (bool vertical in new[] { false, true })
                foreach (bool flow in new[] { false, true })
                    foreach (var fs in FrameStylePreset.All)
                    {
                        ThemePalette.Get("LiquidGlass").ApplySignatureHarmony(first);
                        first.Theme = "LiquidGlass";
                        first.IsVertical = vertical;
                        first.FrameStyle = fs.Key;
                        first.ShellFillMode = "Theme";
                        first.CardBackdropMode = "None";
                        first.IconRimMode = "None";
                        first.IconShape = "Squircle";
                        first.ReactiveMode = flow ? "PrismChase" : "Off";
                        first.AuraAffectFrame = flow;
                        win.ApplyProfileAndRebuild(false);
                        win.CenterOnPrimaryScreen();
                        win.SimulateHover(-1);
                        SaveVisual(win, Path.Combine(outDir, "frame-" + (vertical ? "v-" : "h-") + (flow ? "flow-" : "") + fs.Key + ".png"));
                    }
            // Case animations, a few seconds in, with a three-color sequence.
            foreach (bool vertical in new[] { false, true })
                foreach (string anim in ShellAnimator.Modes)
                    foreach (int strength in vertical ? new[] { 40 } : new[] { 40, 100 })
                    {
                        first.IsVertical = vertical;
                        first.FrameStyle = "ThemeDefault";
                        first.ReactiveMode = "Off";
                        first.AuraColors = new List<string> { "Cyan", "Ultraviolet", "Emerald" };
                        first.ShellAnimation = anim;
                        first.ShellAnimIntensity = strength;
                        win.ApplyProfileAndRebuild(false);
                        win.CenterOnPrimaryScreen();
                        win.SimulateHover(-1);
                        win.ShellAnimationTimeForTest(3.0);
                        SaveVisual(win, Path.Combine(outDir, "anim-" + (vertical ? "v-" : "h-") + anim + "-" + strength + ".png"));
                    }
            // Names always shown under the icons, on both kinds of dock.
            foreach (bool vertical in new[] { false, true })
            {
                first.IsVertical = vertical;
                first.ShellAnimation = "Sea";
                first.ShellAnimIntensity = 60;
                first.NameLabels = "Always";
                win.ApplyProfileAndRebuild(false);
                win.CenterOnPrimaryScreen();
                win.SimulateHover(-1);
                win.ShellAnimationTimeForTest(3.0);
                SaveVisual(win, Path.Combine(outDir, "names-" + (vertical ? "v" : "h") + ".png"));
            }
            first.NameLabels = null;
            first.ShellAnimation = "Off";
            first.ShellAnimIntensity = 40;
            first.IsVertical = false;
            first.ReactiveMode = "Off";
            first.FrameStyle = "ThemeDefault";
            first.ShellFillMode = "Theme";
            first.CardBackdropMode = "Auto";
            first.IconRimMode = "None";
            first.IconShape = "Auto";
            first.IconSize = 46;
            first.AuraGlowPercent = 80;

            first.IsVertical = false;
            ThemePalette.Get("MacDark").ApplySignatureHarmony(first);
            first.Theme = "MacDark";
            first.CardBackdropMode = "None";
            first.EffectMode = "Magnify";
            win.ApplyProfileAndRebuild(false);
            OpenSettings(first.Id);
            _settingsWindow.Width = 1220; _settingsWindow.Height = 780;
            for (int tab = 0; tab < 6; tab++)
            {
                _settingsWindow.SwitchTab(tab);
                SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-" + tab + ".png"));
            }
            // A vertical dock must stay readable in the preview banner.
            first.IsVertical = true;
            win.ApplyProfileAndRebuild(false);
            _settingsWindow.SwitchTab(0);
            NotifySettingsRefresh();
            _settingsWindow.UpdateLayout();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-vertical.png"));
            // The case animation with its own color editor.
            first.IsVertical = false;
            first.ShellAnimation = "Fireflies";
            first.ShellAnimColors = new List<string> { "Cyan", "Gold", "HotPink" };
            win.ApplyProfileAndRebuild(false);
            NotifySettingsRefresh();
            _settingsWindow.ShowShellAnimColorsForTest();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-case-colors.png"));
            first.ShellAnimColors = new List<string> { "#F72585", "#7209B7", "#3A0CA3", "#4CC9F0" };
            NotifySettingsRefresh();
            _settingsWindow.ShowShellAnimGalleryForTest();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-case-gallery.png"));
            foreach (bool vertGallery in new[] { false, true })
            {
                first.IsVertical = vertGallery;
                NotifySettingsRefresh();
                _settingsWindow.ShowShellAnimGalleryForTest();
                using (var fs = File.Create(Path.Combine(outDir, vertGallery ? "studio-case-gallery-vertical.png" : "studio-case-gallery-all.png")))
                {
                    var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(_settingsWindow.GalleryImageForTest));
                    enc.Save(fs);
                }
            }
            first.IsVertical = false;
            NotifySettingsRefresh();
            _settingsWindow.ToggleShellAnimGalleryForTest();
            SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-case-folded.png"));
            _settingsWindow.ToggleShellAnimGalleryForTest();
            first.ShellAnimation = "Off";
            _settingsWindow.SaveDesignAs(first, "Benim tasarımım");
            _settingsWindow.ShowDesignPresetsForTest(true);
            SaveVisual(_settingsWindow, Path.Combine(outDir, "studio-design-presets.png"));
            _settingsWindow.ShowDesignPresetsForTest(false);
            // Opt-in only: this captures real windows from the screen, which may show personal content.
            if (Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--with-live-preview", StringComparison.OrdinalIgnoreCase)))
                CaptureWindowPreview(Path.Combine(outDir, "window-preview.png"));
        }

        /// <summary>DWM thumbnails are not in the WPF visual tree, so this one is taken from the screen.</summary>
        private static void CaptureWindowPreview(string path)
        {
            foreach (string candidate in new[] { "explorer", "notepad", "msedge", "chrome", "code" })
            {
                if (WindowPreview.FindWindows(candidate, 1).Count == 0) continue;
                var preview = new WindowPreview();
                if (!preview.OpenForTest(candidate, new Rect(120, 120, 100, 30))) continue;
                var until = DateTime.UtcNow.AddMilliseconds(600);
                while (DateTime.UtcNow < until)
                    Application.Current.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.Background);
                var popup = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.Left > -30000 && w.Content is System.Windows.Controls.StackPanel && w.SizeToContent == SizeToContent.WidthAndHeight && w.Topmost);
                if (popup != null)
                {
                    var src = PresentationSource.FromVisual(popup);
                    Matrix m = src.CompositionTarget.TransformToDevice;
                    Point a = m.Transform(new Point(popup.Left, popup.Top));
                    Point b = m.Transform(new Point(popup.Left + popup.ActualWidth, popup.Top + popup.ActualHeight));
                    using (var bmp = new System.Drawing.Bitmap((int)(b.X - a.X), (int)(b.Y - a.Y)))
                    {
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                            g.CopyFromScreen((int)a.X, (int)a.Y, 0, 0, bmp.Size);
                        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                preview.Close();
                return;
            }
        }

        private static void SaveVisual(Window window, string path)
        {
            SaveVisual(window, path, 2);
        }

        private static void SaveVisual(Window window, string path, int scale)
        {
            window.UpdateLayout();
            window.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.Render);
            int w = (int)Math.Ceiling(window.ActualWidth), h = (int)Math.Ceiling(window.ActualHeight);
            if (w <= 0 || h <= 0) return;
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(w * scale, h * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bmp.Render(window);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var stream = File.Create(path)) png.Save(stream);
        }

        private static void VerifyThemeFile()
        {
            var source = new DockProfile { Title = "Mine", Left = 12, Top = 34, IconSize = 60 };
            ThemePalette.Get("Synthwave").ApplySignatureHarmony(source);
            source.FrameStyle = "SpineRail";
            source.AuraColors = new List<string> { "#112233", "HotPink", "Gold" };
            source.Items.Add(new DockItem { Name = "Secret", Path = "C:\\private\\tool.exe" });
            string json = ThemeFile.Export(source, "Night drive");
            if (json.Contains("private") || json.Contains("Secret") || json.Contains("\"Left\""))
                throw new InvalidOperationException("A theme file leaked shortcuts or position.");

            var target = new DockProfile { Title = "Theirs", IconSize = 40 };
            string name = ThemeFile.Apply(json, target);
            if (name != "Night drive" || target.Theme != source.Theme || target.FrameStyle != "SpineRail"
                || !target.AuraColors.SequenceEqual(source.AuraColors) || target.Title != "Theirs" || target.IconSize != 40 || target.Items.Count != 0)
                throw new InvalidOperationException("Theme import did not copy exactly the look.");

            // Hostile or broken files: paths are ignored, wrong types are skipped, junk and newer versions are refused.
            ThemeFile.Apply("{\"format\":\"dock-studio-theme\",\"version\":1,\"settings\":{\"Items\":[{\"Path\":\"x\"}],\"AuraSpeedPercent\":\"fast\",\"OpacityPercent\":5}}", target);
            if (target.Items.Count != 0 || target.AuraSpeedPercent != source.AuraSpeedPercent || target.OpacityPercent < 35)
                throw new InvalidOperationException("A hostile theme changed protected or invalid values.");
            foreach (string bad in new[] { "", "not json", "{\"format\":\"other\",\"settings\":{}}", "{\"format\":\"dock-studio-theme\",\"version\":99,\"settings\":{}}" })
            {
                bool refused = false;
                try { ThemeFile.Apply(bad, new DockProfile()); }
                catch (InvalidDataException) { refused = true; }
                if (!refused) throw new InvalidOperationException("A broken theme file was accepted: " + bad);
            }
        }

        private static void VerifyWindowCover()
        {
            var dock = new IntPtr(1);
            var area = new WindowCover.Box { Left = 100, Top = 100, Right = 200, Bottom = 400 };
            Func<int, int, int, int, bool, WindowCover.Entry> window = (l, t, r, b, covers) =>
                new WindowCover.Entry { Window = new IntPtr(2), Area = new WindowCover.Box { Left = l, Top = t, Right = r, Bottom = b }, Covers = covers };
            var own = new WindowCover.Entry { Window = dock };
            Action<bool, string, WindowCover.Entry[]> check = (want, what, list) =>
            {
                if (WindowCover.IsCovered(list, dock, area) != want) throw new InvalidOperationException("Wrong cover result: " + what);
            };
            check(true, "full window in front", new[] { window(0, 0, 1920, 1040, true), own });
            check(false, "window behind the dock", new[] { own, window(0, 0, 1920, 1040, true) });
            check(false, "partly covering window", new[] { window(0, 0, 150, 1040, true), own });
            check(false, "see-through window", new[] { window(0, 0, 1920, 1040, false), own });
        }

        private void VerifyWheelRestart()
        {
            var profile = new DockProfile { IsVertical = true, EffectMode = "Barrel3D" };
            string dir = Path.GetDirectoryName(ConfigStore.ConfigPath);
            foreach (string name in new[] { "Steam", "Discord", "Epic" })
                profile.Items.Add(new DockItem { Name = name, Path = Path.Combine(dir, name + ".exe") });
            Config.Docks.Add(profile);
            try
            {
                var before = new DockWindow(profile, this);
                try
                {
                    if (before.WheelOrderForTest() != "Epic,Steam,Discord")
                        throw new InvalidOperationException("Unexpected initial wheel order: " + before.WheelOrderForTest());
                    if (!before.ScrollByWheel(-120)) throw new InvalidOperationException("Three visible icons did not rotate.");
                    before.ForceSettleAndCheckSleepForTest();
                    if (before.WheelOrderForTest() != "Steam,Discord,Epic")
                        throw new InvalidOperationException("Unexpected rotated wheel order: " + before.WheelOrderForTest());

                    var frame = new System.Windows.Threading.DispatcherFrame();
                    var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
                    timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
                    timer.Start();
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                }
                finally { before.Close(); }
                var loaded = ConfigStore.Load().Docks.Single(d => d.Id == profile.Id);
                var after = new DockWindow(loaded, this);
                try
                {
                    if (after.WheelOrderForTest() != "Steam,Discord,Epic")
                        throw new InvalidOperationException("Wheel rotation was lost when the dock was recreated.");
                    if (string.Join(",", loaded.Items.Select(item => item.Name)) != "Steam,Discord,Epic")
                        throw new InvalidOperationException("Wheel rotation modified the shortcut list.");
                }
                finally { after.Close(); }
            }
            finally { Config.Docks.Remove(profile); SaveAll(); }
        }

        private static void VerifyRunningDots(DockWindow win, DockProfile profile)
        {
            // Name rules: exe paths and resolved .lnk targets match; folders, blanks and broken links never do.
            if (RunningApps.ProcessNameFor(new DockItem { Path = "\"C:\\Tools\\My App.EXE\"" }) != "my app"
                || RunningApps.ProcessNameFor(new DockItem { Path = "" }) != null
                || RunningApps.ProcessNameFor(new DockItem { Path = Environment.GetFolderPath(Environment.SpecialFolder.Windows) }) != null
                || RunningApps.ProcessNameFor(new DockItem { Path = Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N") + ".lnk") }) != null)
                throw new InvalidOperationException("Running-app name rules are wrong.");
            string dir = Path.GetDirectoryName(ConfigStore.ConfigPath);
            string lnk = Path.Combine(dir, "Notes.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic link = shell.CreateShortcut(lnk);
            string notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
            link.TargetPath = notepad;
            link.Save();
            System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
            System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
            if (RunningApps.ProcessNameFor(new DockItem { Path = lnk }) != "notepad")
                throw new InvalidOperationException("A shortcut file was not resolved to its program.");

            if (!string.Equals(DockWindow.FileLocationFor(lnk), notepad, StringComparison.OrdinalIgnoreCase)
                || DockWindow.FileLocationFor(dir) != Path.GetFullPath(dir)
                || DockWindow.FileLocationFor("shell:AppsFolder\\unknown") != null)
                throw new InvalidOperationException("Explorer location resolution is incorrect.");
            profile.Items.Add(new DockItem { Name = "Location test", Path = lnk });
            try
            {
                var entries = win.BuildStudioMenuEntries(profile.Items.Count - 1);
                if (!entries.Any(entry => entry.Text == Localization.Text("Dosya konumunu aç") && entry.OnClick != null))
                    throw new InvalidOperationException("A file shortcut has no Open file location action.");
            }
            finally { profile.Items.RemoveAt(profile.Items.Count - 1); }

            // Programs offer "Run as administrator"; folders, web links and Windows places do not.
            string notepadExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
            string urlFile = Path.Combine(Path.GetTempPath(), "Docklet admin test " + Guid.NewGuid().ToString("N") + ".url");
            File.WriteAllText(urlFile, "[InternetShortcut]\r\nURL=https://example.com\r\n");
            try
            {
                if (!DockWindow.CanRunAsAdmin(notepadExe)) throw new InvalidOperationException("A program cannot be run as administrator.");
                if (DockWindow.CanRunAsAdmin(Path.GetTempPath()) || DockWindow.CanRunAsAdmin(urlFile) || DockWindow.CanRunAsAdmin("shell:AppsFolder\\unknown") || DockWindow.CanRunAsAdmin(""))
                    throw new InvalidOperationException("Run as administrator offered for a folder, web link or Windows place.");
                profile.Items.Add(new DockItem { Name = "Admin test", Path = notepadExe });
                try
                {
                    if (!win.BuildStudioMenuEntries(profile.Items.Count - 1).Any(entry => entry.Text == Localization.Text("Yönetici olarak çalıştır") && entry.OnClick != null))
                        throw new InvalidOperationException("A program has no Run as administrator action.");
                }
                finally { profile.Items.RemoveAt(profile.Items.Count - 1); }
            }
            finally { File.Delete(urlFile); }

            // Dots follow the running set and the switch.
            var names = new HashSet<string> { "notepad", "cmd" };
            int expected = profile.Items.Count(it => names.Contains(RunningApps.ProcessNameFor(it) ?? ""));
            if (expected == 0) throw new InvalidOperationException("The selftest dock has no notepad or cmd shortcut.");
            if (win.UpdateRunning(names) != expected) throw new InvalidOperationException("Running dots do not match the running programs.");
            profile.ShowRunningDots = false;
            win.ApplyProfileAndRebuild(false);
            if (win.UpdateRunning(names) != 0) throw new InvalidOperationException("Running dots ignore the switch.");
            profile.ShowRunningDots = true;
            win.ApplyProfileAndRebuild(false);
            if (win.UpdateRunning(null) != 0) throw new InvalidOperationException("Running dots stayed without a process list.");
            if (!RunningApps.Snapshot().Contains(System.Diagnostics.Process.GetCurrentProcess().ProcessName.ToLowerInvariant()))
                throw new InvalidOperationException("The process list misses Dock itself.");

            // Recent files: blanks and unknown types give nothing, and never throw.
            if (RecentFiles.For(new DockItem { Path = "" }, 8).Count != 0 || RecentFiles.For(new DockItem { Path = lnk }, 0).Count != 0
                || RecentFiles.HandlerFor("") != null || RecentFiles.HandlerFor(".exe") != null
                || RecentFiles.HandlerFor(".no-such-type-" + Guid.NewGuid().ToString("N").Substring(0, 6)) != null)
                throw new InvalidOperationException("Recent-file rules are wrong.");
            RecentFiles.For(new DockItem { Path = lnk }, 8);
            RecentFiles.For(new DockItem { Path = dir }, 8);

            // Dropping a shortcut on an icon adds it next to that icon instead of opening it with that program.
            int before = profile.Items.Count;
            win.DropOnSlotForTest(new[] { lnk }, 0);
            string folderForIcon = Path.Combine(Path.GetTempPath(), "Docklet icon test folder " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folderForIcon);
            try
            {
                var folderIcon = NativeIcons.GetCachedIcon(folderForIcon);
                if (folderIcon == null || !DockWindow.HasVisiblePixels(folderIcon)) throw new InvalidOperationException("A folder has no visible icon.");
            }
            finally { Directory.Delete(folderForIcon); }
            // A Windows shortcut must not turn into its bare executable when deleted.
            string missingLaunchLink = Path.Combine(dir, "Missing launch shortcut.lnk");
            File.Copy(lnk, missingLaunchLink);
            PathTracker.Remember(missingLaunchLink);
            File.Delete(missingLaunchLink);
            if (PathTracker.Find(missingLaunchLink) != null)
                throw new InvalidOperationException("Path tracking replaced a missing shortcut with its executable.");

            // A folder moved after it was added is found at its new place.
            string movedRoot = Path.Combine(Path.GetTempPath(), "Docklet move test " + Guid.NewGuid().ToString("N"));
            string beforeMove = Path.Combine(movedRoot, "Projeler"), afterMove = Path.Combine(movedRoot, "sub", "Projeler 2");
            Directory.CreateDirectory(beforeMove); Directory.CreateDirectory(Path.Combine(movedRoot, "sub"));
            try
            {
                int countBefore = profile.Items.Count;
                if (!win.AddPath(beforeMove)) throw new InvalidOperationException("Could not add the test folder.");
                win.RebuildVisuals();
                Directory.Move(beforeMove, afterMove);
                win.FollowMovedItems(); // what a click does; building the dock looks in the background
                var movedItem = profile.Items[profile.Items.Count - 1];
                if (!string.Equals(movedItem.Path, afterMove, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("A moved folder was not followed: " + movedItem.Path);
                if (movedItem.Name != "Projeler 2") throw new InvalidOperationException("A moved folder kept its old name: " + movedItem.Name);
                // Building the dock finds a moved folder in the background without waiting for it.
                string thirdPlace = Path.Combine(movedRoot, "Projeler 3");
                Directory.Move(afterMove, thirdPlace);
                var buildClock = System.Diagnostics.Stopwatch.StartNew();
                win.RebuildVisuals();
                if (buildClock.ElapsedMilliseconds > 1000) throw new InvalidOperationException("Building the dock waited for a moved folder.");
                for (int wait = 0; wait < 100 && !string.Equals(profile.Items[profile.Items.Count - 1].Path, thirdPlace, StringComparison.OrdinalIgnoreCase); wait++)
                {
                    System.Threading.Thread.Sleep(50);
                    Application.Current.Dispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.Background);
                }
                if (!string.Equals(profile.Items[profile.Items.Count - 1].Path, thirdPlace, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("A folder moved while Docklet was building the dock was not followed.");
                int followersBefore = Directory.GetFiles(PathTracker.Folder, "*.lnk").Length;
                profile.Items.RemoveAt(profile.Items.Count - 1);
                if (PathTracker.Prune(profile.Items.Select(it => it.Path)) < 1 || Directory.GetFiles(PathTracker.Folder, "*.lnk").Length >= followersBefore)
                    throw new InvalidOperationException("The follower of a removed folder was left behind.");
                win.RebuildVisuals();
            }
            finally { try { Directory.Delete(movedRoot, true); } catch (IOException) { } }
            if (profile.Items.Count != before + 1 || !string.Equals(profile.Items[1].Path, lnk, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A shortcut dropped on an icon was not added next to it.");
            string why;
            if (win.AddPath(lnk, 0, out why) || string.IsNullOrEmpty(why))
                throw new InvalidOperationException("Adding a shortcut twice gave no reason.");
            if (win.AddPath(Path.Combine(dir, "missing.lnk"), 0, out why) || string.IsNullOrEmpty(why))
                throw new InvalidOperationException("Adding a missing file gave no reason.");
            // Windows places: Recycle Bin and This PC get their shell names and pictures; the bin answers empty/full.
            int placesFrom = profile.Items.Count;
            foreach (var place in SystemItems.Catalog().Select(c => c.Value).Where(v => !profile.Items.Any(i => string.Equals(i.Path, v, StringComparison.OrdinalIgnoreCase))).ToList())
            {
                if (!win.AddPath(place, profile.Items.Count, out why)) throw new InvalidOperationException("Could not add " + place + ": " + why);
                var it = profile.Items[profile.Items.Count - 1];
                if (string.IsNullOrWhiteSpace(it.Name) || it.Name.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || NativeIcons.GetItemIcon(it) == null)
                    throw new InvalidOperationException("Windows place has no name or icon: " + place);
            }
            if (SystemItems.Catalog().Count < 12) throw new InvalidOperationException("The Windows places list is short: " + SystemItems.Catalog().Count);
            // Every shortcut, link and program on this PC's desktops can be added and gets a picture.
            int keep = profile.Items.Count;
            foreach (var deskDir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) })
            {
                if (string.IsNullOrEmpty(deskDir) || !Directory.Exists(deskDir)) continue;
                foreach (var f in Directory.GetFiles(deskDir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".lnk" && ext != ".url" && ext != ".exe" && ext != ".bat" && ext != ".cmd") continue;
                    if (profile.Items.Any(i => string.Equals(i.Path, f, StringComparison.OrdinalIgnoreCase))) continue;
                    if (!win.AddPath(f, profile.Items.Count, out why)) throw new InvalidOperationException("Desktop item could not be added: " + f + " — " + why);
                    if (NativeIcons.GetItemIcon(profile.Items[profile.Items.Count - 1]) == null) throw new InvalidOperationException("Desktop item has no icon: " + f);
                }
            }
            profile.Items.RemoveRange(keep, profile.Items.Count - keep);
            SystemItems.RecycleBinIsEmpty();
            win.ApplyProfileAndRebuild(false);
            win.RefreshRecycleBinIcon(true);
            // Wheel scrolling: a notch glides exactly one slot with no overshoot; fast notches add up; touchpad
            // steps settle on the nearest whole slot; and the motion is the same at 60 and 144 frames a second.
            {
                double end, over, at100;
                win.ScrollSpringForTest(new[] { -120 }, 0.1, 1.0 / 144.0, out end, out over, out at100);
                if (Math.Abs(end - 1.0) > 1e-9) throw new InvalidOperationException("One wheel notch did not end on the next slot: " + end);
                if (over > 0.05) throw new InvalidOperationException("Wheel scroll overshoots by " + over + " px.");
                double at100Slow;
                win.ScrollSpringForTest(new[] { -120 }, 0.1, 1.0 / 60.0, out end, out over, out at100Slow);
                if (Math.Abs(end - 1.0) > 1e-9 || over > 0.05) throw new InvalidOperationException("Wheel scroll at 60 fps ends at " + end + ", overshoot " + over);
                double at100Fast;
                win.ScrollSpringForTest(new[] { -120 }, 0.1, 1.0 / 120.0, out end, out over, out at100Fast);
                if (Math.Abs(at100Fast - at100Slow) > 0.05) throw new InvalidOperationException("Wheel scroll moves differently at 60 and 120 fps: " + at100Fast + " vs " + at100Slow);
                win.ScrollSpringForTest(new[] { -120, -120, -120 }, 0.03, 1.0 / 144.0, out end, out over, out at100);
                if (Math.Abs(end - 3.0) > 1e-9 || over > 0.05) throw new InvalidOperationException("Three quick notches end at " + end + ", overshoot " + over);
                win.ScrollSpringForTest(new[] { -30, -30, -30 }, 0.016, 1.0 / 144.0, out end, out over, out at100);
                if (Math.Abs(end - 1.0) > 1e-9) throw new InvalidOperationException("Touchpad steps did not settle on a whole slot: " + end);
                win.ScrollSpringForTest(new[] { -30 }, 0.016, 1.0 / 144.0, out end, out over, out at100);
                if (Math.Abs(end) > 1e-9) throw new InvalidOperationException("A tiny touchpad step did not return to its slot: " + end);
                win.ScrollSpringForTest(new[] { 120, 120 }, 0.05, 1.0 / 90.0, out end, out over, out at100);
                if (Math.Abs(end + 2.0) > 1e-9 || over > 0.05) throw new InvalidOperationException("Scrolling the other way ends at " + end);
            }
            // The move handle is there on an unlocked dock and gone on a locked one.
            {
                bool wasLocked = profile.Locked;
                profile.Locked = false;
                win.ApplyProfileAndRebuild(false);
                if (!win.MoveGripShownForTest) throw new InvalidOperationException("Move handle missing on an unlocked dock.");
                bool wasVertical = profile.IsVertical;
                foreach (bool v in new[] { false, true })
                {
                    profile.IsVertical = v;
                    win.ApplyProfileAndRebuild(false);
                    if (!win.MoveGripOutsideCaseForTest) throw new InvalidOperationException("Move handle sits over the case and its icons.");
                }
                profile.IsVertical = wasVertical;
                profile.Locked = true;
                win.ApplyProfileAndRebuild(false);
                if (win.MoveGripShownForTest) throw new InvalidOperationException("Move handle shown on a locked dock.");
                profile.Locked = wasLocked;
                win.ApplyProfileAndRebuild(false);
            }
            // Shortcut names: always on puts one name under every icon and makes room for it; off and default add none.
            {
                double crossBefore = profile.IsVertical ? win.ActualWidth : win.ActualHeight;
                profile.NameLabels = "Always";
                win.RebuildVisuals();
                if (win.NameLabelCountForTest != profile.Items.Count) throw new InvalidOperationException("Names missing under icons.");
                profile.NameLabels = "Off";
                win.RebuildVisuals();
                if (win.NameLabelCountForTest != 0) throw new InvalidOperationException("Names shown while switched off.");
                profile.NameLabels = null;
                win.RebuildVisuals();
                if (win.NameLabelCountForTest != 0) throw new InvalidOperationException("Default mode put names under icons.");
            }
            // Dragging an icon off the dock removes it, but only while the dock is unlocked and only past the threshold.
            int beforeOff = profile.Items.Count;
            profile.Locked = true;
            win.DragIconOffForTest(profile.Items.Count - 1, 200);
            if (profile.Items.Count != beforeOff) throw new InvalidOperationException("A locked dock let an icon be dragged off.");
            profile.Locked = false;
            win.DragIconOffForTest(profile.Items.Count - 1, DockWindow.RemoveDragDistance / 2);
            if (profile.Items.Count != beforeOff) throw new InvalidOperationException("A short drag off the dock removed the icon.");
            win.DragIconOffForTest(profile.Items.Count - 1, 200);
            if (profile.Items.Count != beforeOff - 1) throw new InvalidOperationException("Dragging an icon off the dock did not remove it.");
            profile.Items.RemoveRange(placesFrom, profile.Items.Count - placesFrom);
            profile.Items.RemoveAll(i => string.Equals(i.Path, lnk, StringComparison.OrdinalIgnoreCase));
            win.ApplyProfileAndRebuild(false);

            // Night dim: hours, switch and opacity.
            if (!DockWindow.IsNightHour(new DateTime(2026, 1, 1, 23, 0, 0)) || !DockWindow.IsNightHour(new DateTime(2026, 1, 1, 6, 59, 0))
                || DockWindow.IsNightHour(new DateTime(2026, 1, 1, 7, 0, 0)) || DockWindow.IsNightHour(new DateTime(2026, 1, 1, 21, 59, 0)))
                throw new InvalidOperationException("Night hours are wrong.");
            win.BenchPointer(-1); // The runner may have left the pointer over the dock.
            win.UpdateNightDim(true);
            if (win.IsNightDimmed) throw new InvalidOperationException("Night dim ignores the switch.");
            profile.NightDim = true;
            win.ApplyProfileAndRebuild(false);
            double full = Math.Max(0.35, Math.Min(1.0, profile.OpacityPercent / 100.0));
            if (!win.IsNightDimmed || Math.Abs(win.Opacity - full * DockWindow.NightDimFactor) > 0.01)
                throw new InvalidOperationException("The dock did not dim at night.");
            win.BenchPointer(0.5);
            win.ApplyProfileAndRebuild(false);
            if (win.IsNightDimmed || Math.Abs(win.Opacity - full) > 0.01)
                throw new InvalidOperationException("Hover did not restore night brightness.");
            win.BenchPointer(-1);
            win.UpdateNightDim(false);
            profile.NightDim = false;
            win.ApplyProfileAndRebuild(false);
            if (win.IsNightDimmed || Math.Abs(win.Opacity - full) > 0.01) throw new InvalidOperationException("The dock stayed dim.");

            VerifyAutoHide(win, profile);

            // Alignment: centering and edge snaps put the visible case exactly where asked, on the dock's own screen.
            {
                bool wasLocked = profile.Locked;
                profile.Locked = false;
                Rect wa = win.WorkAreaDip();
                win.AlignTo("CenterScreen");
                Rect s = win.ShellRect();
                if (Math.Abs((s.Left + s.Width / 2) - (wa.Left + wa.Width / 2)) > 0.6 || Math.Abs((s.Top + s.Height / 2) - (wa.Top + wa.Height / 2)) > 0.6)
                    throw new InvalidOperationException("Center on screen is off.");
                win.AlignTo("Left");
                s = win.ShellRect();
                if (Math.Abs(s.Left - (wa.Left + DockWindow.EdgeGap)) > 0.6 || Math.Abs((s.Top + s.Height / 2) - (wa.Top + wa.Height / 2)) > 0.6)
                    throw new InvalidOperationException("Snap to left edge is off.");
                win.AlignTo("Bottom");
                s = win.ShellRect();
                if (Math.Abs(s.Bottom - (wa.Bottom - DockWindow.EdgeGap)) > 0.6 || Math.Abs((s.Left + s.Width / 2) - (wa.Left + wa.Width / 2)) > 0.6)
                    throw new InvalidOperationException("Snap to bottom edge is off.");
                double keepGap = s.Top - wa.Top;
                win.Left += 40;
                win.AlignTo("CenterEdge");
                s = win.ShellRect();
                if (Math.Abs((s.Left + s.Width / 2) - (wa.Left + wa.Width / 2)) > 0.6 || Math.Abs((s.Top - wa.Top) - keepGap) > 0.6)
                    throw new InvalidOperationException("Center on its edge moved away from the edge.");
                profile.Locked = true;
                double lockedLeft = win.Left;
                win.AlignTo("Right");
                if (win.Left != lockedLeft) throw new InvalidOperationException("A locked dock was moved by Align.");
                profile.Locked = wasLocked;
                win.CenterOnPrimaryScreen();
            }

            // Launch sound: a valid PCM WAV of the expected length that never clips.
            byte[] wav = DockSounds.BuildPop();
            int dataBytes = BitConverter.ToInt32(wav, 40);
            if (System.Text.Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || BitConverter.ToInt32(wav, 4) != wav.Length - 8
                || dataBytes != wav.Length - 44 || dataBytes != 44100 * 90 / 1000 * 2)
                throw new InvalidOperationException("The launch sound is not a valid WAV.");
            using (new System.Media.SoundPlayer(new MemoryStream(wav))) { }

            // Window preview: never lists Dock's own windows; opens and closes cleanly for a program that has windows.
            string self = System.Diagnostics.Process.GetCurrentProcess().ProcessName.ToLowerInvariant();
            // Another Dock copy (for example the installed one with its Studio open) may own windows; this one never may.
            bool listsOwnWindow = WindowPreview.FindWindows(self, 8).Any(h => WindowPreview.ProcessIdOf(h) == System.Diagnostics.Process.GetCurrentProcess().Id);
            if (listsOwnWindow || WindowPreview.FindWindows("", 4).Count != 0 || WindowPreview.FindWindows("explorer", 0).Count != 0)
                throw new InvalidOperationException("Window preview lists the wrong windows.");
            foreach (string candidate in new[] { "explorer", "chrome", "msedge", "code", "notepad" })
            {
                if (WindowPreview.FindWindows(candidate, 1).Count == 0) continue;
                var preview = new WindowPreview();
                if (!preview.OpenForTest(candidate, new Rect(200, 200, 80, 30)) || preview.ThumbnailCountForTest == 0)
                    throw new InvalidOperationException("The window preview did not open for " + candidate + ".");
                preview.Close();
                if (preview.IsOpen) throw new InvalidOperationException("The window preview did not close.");
                break;
            }

            // Folder contents: folders first, hidden entries left out, limit kept, files give nothing.
            string folder = Path.Combine(dir, "stack-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(Path.Combine(folder, "b-sub"));
            File.WriteAllText(Path.Combine(folder, "a.txt"), "x");
            File.WriteAllText(Path.Combine(folder, "c.txt"), "x");
            string hidden = Path.Combine(folder, "hidden.txt");
            File.WriteAllText(hidden, "x");
            File.SetAttributes(hidden, FileAttributes.Hidden);
            var listed = DockWindow.FolderContents(folder, 20).Select(Path.GetFileName).ToList();
            if (string.Join("|", listed) != "b-sub|a.txt|c.txt" || DockWindow.FolderContents(folder, 2).Count != 2
                || DockWindow.FolderContents(Path.Combine(folder, "a.txt"), 20).Count != 0 || DockWindow.FolderContents("", 20).Count != 0)
                throw new InvalidOperationException("Folder contents are listed wrong: " + string.Join("|", listed));
        }

        private static void VerifyAutoHide(DockWindow win, DockProfile profile)
        {
            double oldLeft = win.Left, oldTop = win.Top;
            bool oldVertical = profile.IsVertical;
            Rect wa;
            try
            {
                profile.IsVertical = true;
                win.ApplyProfileAndRebuild(false);
                win.UpdateLayout();
                // Floating in the middle: nothing to hide into.
                var area = SystemParameters.WorkArea;
                win.Left = area.Left + (area.Width - win.Width) / 2.0;
                win.Top = area.Top + (area.Height - win.Height) / 2.0;
                if (win.FindHideEdge(out wa) != DockWindow.HideEdge.None) throw new InvalidOperationException("A floating dock found an edge to hide in.");
                win.SetAutoHidden(true, false);
                if (win.IsAutoHidden) throw new InvalidOperationException("A floating dock hid.");

                // Against the right edge: slides right until a sliver is left, and comes back.
                win.FindHideEdge(out wa);
                win.Left = wa.Right - win.Width + 30 - 6;
                if (win.FindHideEdge(out wa) != DockWindow.HideEdge.Right) throw new InvalidOperationException("The right edge was not found.");
                double leftBefore = win.Left;
                win.SetAutoHidden(true, false);
                double shellLeft = win.Left + 30 + win.HideShiftForTest.X;
                if (!win.IsAutoHidden || Math.Abs(shellLeft - (wa.Right - 4)) > 0.5 || win.Left != leftBefore)
                    throw new InvalidOperationException("The dock did not slide into the right edge correctly.");
                win.SetAutoHidden(false, false);
                if (win.IsAutoHidden || win.HideShiftForTest.Length > 0.01) throw new InvalidOperationException("The dock did not come back.");

                // A horizontal dock at the bottom slides down.
                profile.IsVertical = false;
                win.ApplyProfileAndRebuild(false);
                win.UpdateLayout();
                win.Left = area.Left + (area.Width - win.Width) / 2.0;
                win.FindHideEdge(out wa);
                win.Top = wa.Bottom - win.Height + 30 - 6;
                if (win.FindHideEdge(out wa) != DockWindow.HideEdge.Bottom) throw new InvalidOperationException("The bottom edge was not found.");
                win.SetAutoHidden(true, false);
                if (win.HideShiftForTest.Y <= 0 || Math.Abs(win.Top + 30 + win.HideShiftForTest.Y - (wa.Bottom - 4)) > 0.5)
                    throw new InvalidOperationException("The dock did not slide into the bottom edge.");
                win.ApplyProfileAndRebuild(false);
                if (win.IsAutoHidden) throw new InvalidOperationException("A rebuild kept stale hide offsets.");
            }
            finally
            {
                win.SetAutoHidden(false, false);
                profile.IsVertical = oldVertical;
                win.Left = oldLeft;
                win.Top = oldTop;
                win.ApplyProfileAndRebuild(false);
            }
        }

        private static void VerifyCustomIcon(DockWindow win, DockProfile profile)
        {
            string dir = Path.GetDirectoryName(ConfigStore.ConfigPath);
            string wide = Path.Combine(dir, "wide.png");
            var bmp = new System.Windows.Media.Imaging.WriteableBitmap(300, 100, 96, 96, PixelFormats.Bgra32, null);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var s = File.Create(wide)) png.Save(s);
            string broken = Path.Combine(dir, "broken.png");
            File.WriteAllText(broken, "not a picture");

            if (!win.SetCustomIcon(0, wide)) throw new InvalidOperationException("A valid picture was rejected as an icon.");
            var icon = NativeIcons.GetItemIcon(profile.Items[0]);
            if (icon == null || icon.PixelWidth != 128 || icon.PixelHeight != 128)
                throw new InvalidOperationException("A wide picture was not fitted into a square icon.");
            if (ConfigStore.Load().Docks[0].Items[0].IconPath != wide) throw new InvalidOperationException("The custom icon was not saved.");
            if (win.SetCustomIcon(0, broken) || win.SetCustomIcon(0, Path.Combine(dir, "missing.png")) || profile.Items[0].IconPath != wide)
                throw new InvalidOperationException("An unreadable icon replaced the working one.");
            File.Delete(wide);
            if (NativeIcons.GetItemIcon(profile.Items[0]) == null) throw new InvalidOperationException("A deleted custom icon left the item without an icon.");
            win.SetCustomIcon(0, null);
            if (profile.Items[0].IconPath != null) throw new InvalidOperationException("The default icon was not restored.");
        }

        private void VerifyGameList(DockWindow win)
        {
            // Pure watcher rules: names normalize, a game already running at the first poll is ignored,
            // and only a newly started process is reported.
            if (GameWatch.NormalizeName("C:\\Games\\Elden Ring\\eldenring.EXE") != "eldenring" || GameWatch.NormalizeName("  ") != null
                || GameWatch.NormalizeName("\"x.exe\"") != "x" || GameWatch.NormalizeName(".exe") != null)
                throw new InvalidOperationException("Game name normalization failed.");
            var watch = new GameWatch();
            var pids = new Dictionary<string, int[]> { { "game", new[] { 10 } } };
            Func<string, int[]> lookup = n => pids.ContainsKey(n) ? pids[n] : new int[0];
            bool any;
            if (watch.Poll(new[] { "Game.exe" }, lookup, out any) != 0 || !any)
                throw new InvalidOperationException("A game running before Dock started must be ignored.");
            pids["game"] = new[] { 10, 11 };
            if (watch.Poll(new[] { "game" }, lookup, out any) != 11)
                throw new InvalidOperationException("A newly started game was not reported.");
            if (watch.Poll(new[] { "game" }, lookup, out any) != 0)
                throw new InvalidOperationException("A running game was reported twice.");
            pids.Clear();
            if (watch.Poll(new[] { "game" }, lookup, out any) != 0 || any)
                throw new InvalidOperationException("A closed game is still reported as running.");

            // Real process round trip in hide mode.
            var saved = Config.GameApps.ToList();
            string savedAction = Config.GameAction;
            SetGameApps(new[] { "ping" }, "Hide");
            var ping = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            try
            {
                UpdateGameMode();
                if (!HiddenForGame || win.IsVisible)
                    throw new InvalidOperationException("Dock did not hide when a listed game started.");
                if (_settingsWindow != null && _settingsWindow.GameListCountForTest != 1)
                    throw new InvalidOperationException("The studio game list did not show the game.");
            }
            finally
            {
                try { ping.Kill(); } catch (InvalidOperationException) { }
                ping.WaitForExit(5000);
                ping.Dispose();
            }
            UpdateGameMode();
            if (HiddenForGame || !win.IsVisible)
                throw new InvalidOperationException("Dock did not return after the game closed.");
            if (ConfigStore.Load().GameApps.SingleOrDefault() != "ping")
                throw new InvalidOperationException("The game list was not saved.");
            SetGameApps(saved, savedAction);
        }

        private static void VerifyLocalizationCatalogCompleteness()
        {
            string previous = Localization.Current;
            try
            {
                Localization.Use("tr");
                var keys = FrameStylePreset.All.SelectMany(f => new[] { f.Title, f.Subtitle, f.Badge })
                    .Concat(EffectPreset.All.SelectMany(e => new[] { e.DisplayName, e.Description }))
                    .Concat(ThemePalette.All.SelectMany(t => new[] { t.DisplayName, t.Tagline }))
                    .Concat(NeonPreset.All.Select(n => n.DisplayName))
                    .Concat(IconRimPreset.All.SelectMany(r => new[] { r.DisplayName, r.Description, r.Badge }));
                foreach (string key in keys.Where(k => k != null && k.Any(char.IsLetter)))
                    if (!Localization.HasTranslation(key))
                        throw new InvalidOperationException("Missing preset translation: " + key);
            }
            finally { Localization.Use(previous); }
        }

        internal void QuitCompletely() { ExitCore(true); }
        public void ExitApp() { ExitCore(false); }

        private void ExitCore(bool closeListener)
        {
            if (_exiting) return;
            SaveAll();
            if (SaveFailed) { OpenSettings(null); return; }
            Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
            _exiting = true;
            Application.Current.SessionEnding -= OnSessionEnding;
            if (closeListener) ToggleShortcut.StopListener();
            gameTimer.Stop();

            try { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            try { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged; } catch { }

            try
            {
                if (_settingsWindow != null) { _settingsWindow.Close(); _settingsWindow = null; }
            }
            catch { }

            foreach (var w in _windows.Values.ToList())
            {
                try { w.CleanupResources(); w.Close(); } catch { }
            }
            _windows.Clear();

            if (_trayIcon != null)
            {
                try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
                _trayIcon = null;
            }

            try { Application.Current.Shutdown(0); } catch { }
            Environment.Exit(0);
        }
    }

    internal static class CrashLog
    {
        private const long MaxBytes = 256 * 1024;
        private static int _reported;

        internal static string LogPath
        {
            get
            {
                string dir = string.IsNullOrEmpty(ConfigStore.OverridePath)
                    ? AppIdentity.DataDir
                    : Path.GetDirectoryName(ConfigStore.OverridePath);
                return Path.Combine(dir, "crash.log");
            }
        }

        internal static void Report(Exception ex, bool showMessage)
        {
            // Both the dispatcher and AppDomain handlers can fire for one failure; report it once.
            if (Interlocked.Exchange(ref _reported, 1) != 0) return;
            string path = LogPath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    File.Delete(path);
                var version = typeof(CrashLog).Assembly.GetName().Version;
                File.AppendAllText(path, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {5} {1} on {2}{3}{4}{3}{3}",
                    DateTime.Now, version, Environment.OSVersion, Environment.NewLine,
                    ex == null ? "Unknown error" : ex.ToString(), AppIdentity.Name));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (!showMessage) return;
            try
            {
                MessageBox.Show(Localization.Text("Docklet beklenmedik bir hatayla kapandı. Hata ayrıntıları şu dosyaya yazıldı:") + "\n" + path,
                    AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (InvalidOperationException) { }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            NativeIcons.EnablePerMonitorDpi();

            if (args == null) args = new string[0];
            // --checkupdate <dir>: asks GitHub three times the way a start does (new, again at once, later) using its
            // own saved answer in <dir>, and writes what each step saw. Touches no running Docklet.
            if (args.Length >= 2 && string.Equals(args[0], "--checkupdate", StringComparison.OrdinalIgnoreCase))
            {
                Updater.CacheDirForTest = Path.GetFullPath(args[1]);
                Directory.CreateDirectory(Updater.CacheDirForTest);
                var lines = new List<string>();
                try
                {
                    foreach (var f in Directory.GetFiles(Updater.CacheDirForTest, "Docklet-latest-release.json*")) File.Delete(f);
                    var a1 = Updater.LatestRelease(); lines.Add("first: " + Updater.LastAnswerSource + " " + a1.Version);
                    var a2 = Updater.LatestRelease(); lines.Add("again at once: " + Updater.LastAnswerSource + " " + a2.Version);
                    foreach (var f in Directory.GetFiles(Updater.CacheDirForTest, "*.etag")) File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddMinutes(-5));
                    var a3 = Updater.LatestRelease(); lines.Add("five minutes later: " + Updater.LastAnswerSource + " " + a3.Version);
                    lines.Add("newer than 0.2.10: " + Updater.IsNewer(a3.Version, new Version(0, 2, 10, 0)));
                }
                catch (Exception ex) { lines.Add("error: " + ex.Message); }
                File.WriteAllLines(Path.Combine(Updater.CacheDirForTest, "result.txt"), lines);
                return;
            }
            if (args.Length >= 2 && string.Equals(args[0], "--startupcheck", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllLines(Path.GetFullPath(args[1]), ConfigStore.StartupTaskSelfCheck());
                return;
            }
            int perfIndex = Array.FindIndex(args, a => string.Equals(a, "--perfbench", StringComparison.OrdinalIgnoreCase));
            bool perfBench = perfIndex >= 0 && perfIndex + 3 < args.Length;
            if (args.Length >= 3 && string.Equals(args[0], "--apply-update", StringComparison.OrdinalIgnoreCase))
            {
                int oldPid;
                int.TryParse(args[2], out oldPid);
                Updater.Apply(args[1], oldPid);
                return;
            }
            int shotIndex = Array.FindIndex(args, a => string.Equals(a, "--screenshots", StringComparison.OrdinalIgnoreCase));
            string shotDir = shotIndex >= 0 && shotIndex + 1 < args.Length ? Path.GetFullPath(args[shotIndex + 1]) : null;
            int benchIndex = Array.FindIndex(args, a => string.Equals(a, "--fpsbench", StringComparison.OrdinalIgnoreCase));
            string benchFile = benchIndex >= 0 && benchIndex + 1 < args.Length ? Path.GetFullPath(args[benchIndex + 1]) : null;
            int gifIndex = Array.FindIndex(args, a => string.Equals(a, "--gifframes", StringComparison.OrdinalIgnoreCase));
            string gifDir = gifIndex >= 0 && gifIndex + 1 < args.Length ? Path.GetFullPath(args[gifIndex + 1]) : null;
            int iconIndex = Array.FindIndex(args, a => string.Equals(a, "--iconcheck", StringComparison.OrdinalIgnoreCase));
            string iconFile = iconIndex >= 0 && iconIndex + 1 < args.Length ? Path.GetFullPath(args[iconIndex + 1]) : null;
            bool selfTest = perfBench || iconFile != null || shotDir != null || benchFile != null || gifDir != null || args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase));
            if (selfTest)
            {
                // Isolate selftest config so user's real %APPDATA%\Docklet\docks.json is NEVER touched!
                string testDir = Path.Combine(Path.GetTempPath(), "Dock-selftest-" + Guid.NewGuid().ToString("N"));
                ConfigStore.OverridePath = Path.Combine(testDir, "docks.json");
                if (perfBench)
                {
                    Directory.CreateDirectory(testDir);
                    File.Copy(args[perfIndex + 1], ConfigStore.OverridePath);
                }
                // Environment.Exit raises ProcessExit, so the isolated profile is removed on success and failure alike.
                AppDomain.CurrentDomain.ProcessExit += (s, e) =>
                {
                    try { if (Directory.Exists(testDir)) Directory.Delete(testDir, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                };
            }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => CrashLog.Report(e.ExceptionObject as Exception, !selfTest);

            string mutexName = selfTest ? "DockApp_Pro_SelfTest_Mutex" : "DockApp_Pro_SingleInstance_Mutex";
            bool createdNew;
            bool toggle = args.Any(a => string.Equals(a, "--toggle", StringComparison.OrdinalIgnoreCase));
            using (var exitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, mutexName + "_Exit"))
            using (var mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // --auto comes from the helper after a listed game exits; an already open Dock stays quiet.
                    bool auto = args.Any(a => string.Equals(a, "--auto", StringComparison.OrdinalIgnoreCase));
                    if (toggle) exitSignal.Set();
                    else if (!selfTest && !auto)
                    {
                        Localization.UseFromDisk();
                        MessageBox.Show(Localization.Text("Docklet zaten çalışıyor! Ayarları açmak için bir dock'a sağ tıkla veya sağ alttaki sistem tepsisi (saat yanı) simgesine çift tıkla."), AppIdentity.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    if (selfTest) Environment.ExitCode = 3;
                    return;
                }

                // A close request left over from a Dock that already ended must not close this new one.
                exitSignal.Reset();
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                // Log UI-thread crashes before WPF terminates the process; the exception stays unhandled.
                app.DispatcherUnhandledException += (s, e) => CrashLog.Report(e.Exception, !selfTest);
                var mgr = new DockManager();
                app.Startup += (s, e) =>
                {
                    string testLanguage = null;
                    if (selfTest)
                        testLanguage = args.Contains("--german") ? "de" : args.Contains("--spanish") ? "es" : args.Contains("--english") ? "en" : "tr";
                    mgr.Start(testLanguage, !selfTest);
                    if (!selfTest)
                    {
                        app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
                        {
                            var bg = new Thread(() =>
                            {
                                try
                                {
                                    ConfigStore.MigrateStartupEntries(); // sign-in entries of the builds called "Dock Studio"
                                    ToggleShortcut.EnsureListener();
                                }
                                catch { }
                            });
                            bg.IsBackground = true;
                            bg.SetApartmentState(ApartmentState.STA);
                            bg.Start();
                        }));
                        Updater.CheckSoon(mgr);
                    }
                    if (selfTest)
                    {
                        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                        timer.Tick += (ts, te) =>
                        {
                            timer.Stop();
                            try
                            {
                                if (perfBench) { mgr.RunPerfBench(args[perfIndex + 2], int.Parse(args[perfIndex + 3]), args.Contains("--hover")); return; }
                                if (benchFile != null) { mgr.RunFpsBench(benchFile); return; }
                                if (iconFile != null) mgr.RunIconCheck(iconFile);
                                else
                                if (gifDir != null) mgr.RenderGifFrames(gifDir);
                                else if (shotDir != null) mgr.RenderScreenshots(shotDir);
                                else mgr.RunAutomatedSmokeSuite();
                            }
                            catch (Exception ex)
                            {
                                File.WriteAllText(Path.Combine(Path.GetTempPath(), "dock_selftest_err.txt"), ex.ToString());
                                Environment.Exit(2);
                            }
                            mgr.ExitApp();
                        };
                        timer.Start();
                    }
                };
                var wait = ThreadPool.RegisterWaitForSingleObject(exitSignal,
                    (state, timedOut) => app.Dispatcher.BeginInvoke(new Action(mgr.ExitApp)), null, Timeout.Infinite, false);
                try { app.Run(); }
                finally { wait.Unregister(null); }
            }
        }
    }
}

