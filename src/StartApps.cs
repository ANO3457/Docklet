using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using System.Windows.Data;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DockApp
{
    internal static class StartApps
    {
        internal const string Prefix = @"shell:AppsFolder\";

        private static SolidColorBrush BrushOf(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        internal static List<DockItem> Load()
        {
            var apps = new List<DockItem>();
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            dynamic folder = null;
            dynamic items = null;
            try
            {
                folder = shell.NameSpace("shell:AppsFolder");
                if (folder == null) throw new InvalidOperationException(Localization.Text("Windows uygulama listesi açılamadı."));
                items = folder.Items();
                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    dynamic entry = items.Item(i);
                    if (entry == null) continue;
                    try
                    {
                        string name = entry.Name;
                        string path = entry.Path;
                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
                        if (!File.Exists(path) && !path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                            path = Prefix + path;
                        apps.Add(new DockItem { Name = name, Path = path });
                    }
                    finally { Marshal.ReleaseComObject(entry); }
                }
            }
            finally
            {
                if (items != null) Marshal.ReleaseComObject(items);
                if (folder != null) Marshal.ReleaseComObject(folder);
                Marshal.ReleaseComObject(shell);
            }
            return apps.GroupBy(app => app.Path, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First()).OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        internal static DockItem Pick(Window owner, Func<List<DockItem>> load)
        {
            var bgMain = BrushOf(20, 21, 24);
            var bgField = BrushOf(30, 32, 37);
            var bdSubtle = BrushOf(46, 50, 58);
            var fgMain = BrushOf(244, 244, 246);
            var fgSec = BrushOf(161, 161, 170);
            var accent = BrushOf(245, 158, 11);
            var onAccent = BrushOf(17, 18, 21);

            var dialog = new Window
            {
                Owner = (owner != null && owner.IsLoaded) ? owner : null,
                Title = Localization.Text("Başlat Menüsünden Uygulama Ekle"),
                Width = 460,
                Height = 540,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.CanResizeWithGrip,
                MinWidth = 340,
                MinHeight = 380,
                Background = bgMain,
                Foreground = fgMain,
                FontFamily = new FontFamily("Segoe UI"),
                UseLayoutRounding = true
            };
            var winIco = NativeIcons.LoadAppWindowIcon();
            if (winIco != null) dialog.Icon = winIco;

            var layout = new DockPanel { Margin = new Thickness(16) };
            var label = new TextBlock
            {
                Text = Localization.Text("Uygulama ara"),
                Foreground = fgSec,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6)
            };
            DockPanel.SetDock(label, Dock.Top);
            layout.Children.Add(label);

            var search = new TextBox
            {
                Margin = new Thickness(0, 0, 0, 10),
                Padding = new Thickness(10, 7, 10, 7),
                Background = bgField,
                Foreground = fgMain,
                CaretBrush = accent,
                BorderBrush = bdSubtle,
                BorderThickness = new Thickness(1),
                FontSize = 13
            };
            DockPanel.SetDock(search, Dock.Top);
            layout.Children.Add(search);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = new Button
            {
                Content = Localization.Text("Vazgeç"),
                MinWidth = 84,
                Padding = new Thickness(12, 6, 12, 6),
                IsCancel = true,
                Background = bgField,
                Foreground = fgMain,
                BorderBrush = bdSubtle,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            var add = new Button
            {
                Content = Localization.Text("Dock'a ekle"),
                MinWidth = 104,
                Padding = new Thickness(14, 6, 14, 6),
                IsDefault = true,
                IsEnabled = false,
                Margin = new Thickness(8, 0, 0, 0),
                Background = accent,
                Foreground = onAccent,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(add);
            DockPanel.SetDock(buttons, Dock.Bottom);
            layout.Children.Add(buttons);

            var list = new ListBox
            {
                Background = bgField,
                Foreground = fgMain,
                BorderBrush = bdSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4)
            };

            var row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            var icon = new FrameworkElementFactory(typeof(Image));
            icon.SetValue(FrameworkElement.WidthProperty, 20.0);
            icon.SetValue(FrameworkElement.HeightProperty, 20.0);
            icon.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 3, 10, 3));
            icon.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, args) =>
            {
                var image = (Image)sender;
                var item = image.DataContext as DockItem;
                image.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (item != null && image.IsLoaded && image.DataContext == item)
                        image.Source = NativeIcons.GetCachedIcon(item.Path);
                }));
            }));
            row.AppendChild(icon);
            var name = new FrameworkElementFactory(typeof(TextBlock));
            name.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            name.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            row.AppendChild(name);
            list.ItemTemplate = new DataTemplate { VisualTree = row };
            List<DockItem> allApps = new List<DockItem>();
            Action refresh = () =>
            {
                string query = search.Text.Trim();
                list.ItemsSource = allApps.Where(item => item.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                if (list.Items.Count == 1) list.SelectedIndex = 0;
            };
            list.SelectionChanged += (s, e) => add.IsEnabled = list.SelectedItem != null;
            search.TextChanged += (s, e) => refresh();
            add.Click += (s, e) => dialog.DialogResult = true;
            list.MouseDoubleClick += (s, e) =>
            {
                if (ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) is ListBoxItem)
                    dialog.DialogResult = true;
            };
            layout.Children.Add(list);
            dialog.Content = layout;
            label.Text = Localization.Text("Uygulamalar yükleniyor…");
            dialog.Loaded += (s, e) =>
            {
                search.Focus();
                var worker = new Thread(() =>
                {
                    try
                    {
                        var result = load();
                        dialog.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (!dialog.IsVisible) return;
                            allApps = result;
                            label.Text = Localization.Text("Uygulama ara");
                            refresh();
                        }));
                    }
                    catch (Exception ex)
                    {
                        dialog.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (dialog.IsVisible) label.Text = Localization.Text("Uygulama listesi açılamadı.") + " " + ex.Message;
                        }));
                    }
                });
                worker.IsBackground = true;
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
            };
            if (dialog.ShowDialog() != true) return null;
            return list.SelectedItem as DockItem;
        }
    }
}
