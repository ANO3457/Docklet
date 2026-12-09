using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DockApp
{
    /// <summary>
    /// Watches the user's game list. Only games that start while Dock is running trigger an action,
    /// so opening Dock on purpose during a game (for example with the hotkey) does not close it again.
    /// </summary>
    internal sealed class GameWatch
    {
        private HashSet<int> _known;

        internal static string NormalizeName(string exeOrName)
        {
            if (string.IsNullOrWhiteSpace(exeOrName)) return null;
            string name = Path.GetFileName(exeOrName.Trim().Trim('"'));
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
            name = name.Trim();
            return name.Length == 0 ? null : name.ToLowerInvariant();
        }

        /// <summary>Returns the id of a listed game that started since the previous poll, or 0.</summary>
        internal int Poll(IEnumerable<string> games, Func<string, int[]> pidsByName, out bool anyRunning)
        {
            var running = new HashSet<int>();
            foreach (string name in games.Select(NormalizeName).Where(n => n != null).Distinct())
                foreach (int pid in pidsByName(name))
                    running.Add(pid);
            anyRunning = running.Count > 0;

            bool first = _known == null;
            int started = first ? 0 : running.FirstOrDefault(pid => !_known.Contains(pid));
            _known = running;
            return started;
        }

        /// <summary>One process enumeration per poll, keyed by lower-case process name.</summary>
        internal static ILookup<string, int> Snapshot()
        {
            Process[] processes = Process.GetProcesses();
            try { return processes.ToLookup(p => p.ProcessName.ToLowerInvariant(), p => p.Id); }
            finally { foreach (var p in processes) p.Dispose(); }
        }
    }

    internal static class GamePicker
    {
        private static SolidColorBrush BrushOf(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        private sealed class Entry
        {
            public string Name { get; set; }
            public string Label { get; set; }
            public override string ToString() { return Label; }
        }

        /// <summary>Lets the user pick a running program with a window. Returns its process name or null.</summary>
        internal static string PickRunning(Window owner)
        {
            int own = Process.GetCurrentProcess().Id;
            var entries = new List<Entry>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == own || p.MainWindowHandle == IntPtr.Zero) continue;
                    string title = p.MainWindowTitle;
                    entries.Add(new Entry
                    {
                        Name = p.ProcessName,
                        Label = string.IsNullOrWhiteSpace(title) ? p.ProcessName + ".exe" : title + "   (" + p.ProcessName + ".exe)"
                    });
                }
                catch (InvalidOperationException) { } // The process exited while listing.
                catch (System.ComponentModel.Win32Exception) { } // Protected process.
                finally { p.Dispose(); }
            }
            entries = entries.GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderBy(e => e.Label, StringComparer.CurrentCultureIgnoreCase).ToList();

            var bgMain = BrushOf(20, 21, 24);
            var bgField = BrushOf(30, 32, 37);
            var bdSubtle = BrushOf(46, 50, 58);
            var fgMain = BrushOf(244, 244, 246);
            var fgSec = BrushOf(161, 161, 170);
            var accent = BrushOf(245, 158, 11);

            var dialog = new Window
            {
                Owner = (owner != null && owner.IsLoaded) ? owner : null,
                Title = Localization.Text("Çalışan oyunu seç"),
                Width = 480, Height = 460, MinWidth = 340, MinHeight = 300,
                ShowInTaskbar = false,
                WindowStartupLocation = owner != null && owner.IsLoaded ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.CanResizeWithGrip,
                Background = bgMain, Foreground = fgMain,
                FontFamily = new FontFamily("Segoe UI"), UseLayoutRounding = true
            };
            var icon = NativeIcons.LoadAppWindowIcon();
            if (icon != null) dialog.Icon = icon;

            var layout = new DockPanel { Margin = new Thickness(16) };
            var hint = new TextBlock
            {
                Text = Localization.Text("Oyunu açık tut ve listeden seç. Dock bu programın adını hatırlar."),
                Foreground = fgSec, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(hint, Dock.Top);
            layout.Children.Add(hint);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = new Button { Content = Localization.Text("Vazgeç"), MinWidth = 84, Padding = new Thickness(12, 6, 12, 6), IsCancel = true, Background = bgField, Foreground = fgMain, BorderBrush = bdSubtle, Cursor = Cursors.Hand };
            var add = new Button { Content = Localization.Text("Listeye ekle"), MinWidth = 104, Padding = new Thickness(14, 6, 14, 6), IsDefault = true, IsEnabled = false, Margin = new Thickness(8, 0, 0, 0), Background = accent, Foreground = BrushOf(17, 18, 21), FontWeight = FontWeights.SemiBold, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
            buttons.Children.Add(cancel);
            buttons.Children.Add(add);
            DockPanel.SetDock(buttons, Dock.Bottom);
            layout.Children.Add(buttons);

            var list = new ListBox { Background = bgField, Foreground = fgMain, BorderBrush = bdSubtle, Padding = new Thickness(4), ItemsSource = entries };
            list.SelectionChanged += (s, e) => add.IsEnabled = list.SelectedItem != null;
            list.MouseDoubleClick += (s, e) =>
            {
                if (ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) is ListBoxItem) dialog.DialogResult = true;
            };
            add.Click += (s, e) => dialog.DialogResult = true;
            layout.Children.Add(list);
            dialog.Content = layout;

            if (dialog.ShowDialog() != true) return null;
            var picked = list.SelectedItem as Entry;
            return picked == null ? null : picked.Name;
        }
    }
}
