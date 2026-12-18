using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DockApp
{
    internal enum MissingChoice { Keep, Relink, Remove }

    internal sealed class MissingShortcutDialog : Window
    {
        internal MissingChoice Choice { get; private set; }
        internal readonly Button Relink, Remove, Keep;

        internal MissingShortcutDialog(Window owner, string name, string path)
        {
            Owner = owner;
            Title = Localization.Text("Kısayol hedefi bulunamadı");
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Width = 430;
            SizeToContent = SizeToContent.Height;
            Background = new SolidColorBrush(Color.FromRgb(26, 24, 35));
            var panel = new StackPanel { Margin = new Thickness(22) };
            Content = panel;
            panel.Children.Add(new TextBlock { Text = name, FontSize = 19, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = name });
            panel.Children.Add(new TextBlock { Text = path, ToolTip = path, TextWrapping = TextWrapping.Wrap,
                MaxHeight = 76, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brushes.Lavender,
                Margin = new Thickness(0, 7, 0, 14) });
            Relink = AddChoice(panel, "Yeni konum seç", MissingChoice.Relink, Color.FromRgb(207, 181, 255));
            Remove = AddChoice(panel, "Simgeyi Docklet’ten kaldır", MissingChoice.Remove, Color.FromRgb(255, 206, 204));
            Keep = AddChoice(panel, "Olduğu gibi bırak", MissingChoice.Keep, Color.FromRgb(225, 225, 235));
            Keep.IsCancel = true;
            Loaded += (s, e) => Keep.Focus();
            panel.Children.Add(new TextBlock { Text = Localization.Text("Simgeyi kaldırırsan dosyaların silinmez."),
                Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });
        }

        private Button AddChoice(Panel panel, string label, MissingChoice action, Color color)
        {
            var button = new Button { Content = Localization.Text(label), Background = new SolidColorBrush(color),
                Foreground = Brushes.Black, FontSize = 14, Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 5, 0, 0), BorderThickness = new Thickness(0) };
            button.Click += (s,e) => { Choice = action; Close(); };
            panel.Children.Add(button);
            return button;
        }
    }

    public partial class DockWindow
    {
        private static bool MissingPath(string path)
        {
            return Path.IsPathRooted(path) && !File.Exists(path) && !Directory.Exists(path);
        }

        internal static string MissingTarget(string path)
        {
            if (MissingPath(path)) return path;
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
            // Shell-only links need not have a filesystem target. Let Windows handle those.
            string target = RunningApps.ResolveLink(path);
            if (string.IsNullOrWhiteSpace(target)) return null;
            target = Environment.ExpandEnvironmentVariables(target);
            return MissingPath(target) ? target : null;
        }

        internal void RemoveShortcut(DockItem item)
        {
            if (item.Children != null) return;
            int index = Profile.Items.IndexOf(item);
            if (index >= 0) { RemoveItem(index); return; }
            var group = Profile.Items.FirstOrDefault(g => g.Children != null && g.Children.Contains(item));
            if (group == null) return;
            group.Children.Remove(item);
            if (group.Children.Count == 1) Profile.Items[Profile.Items.IndexOf(group)] = group.Children[0];
            else if (group.Children.Count == 0) Profile.Items.Remove(group);
            CommitGroup();
        }
    }
}
