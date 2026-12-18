using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace DockApp
{
    public partial class DockWindow
    {
        private Popup _groupPopup;

        internal bool GroupItems(int source, int target)
        {
            var items = Profile.Items;
            if (source < 0 || target < 0 || source >= items.Count || target >= items.Count ||
                source == target || items[source].Children != null) return false;
            var folder = items[target];
            if (folder.Children == null)
            {
                folder = new DockItem { Name = Localization.Text("Akıllı klasör"),
                    Path = "DockletGroup-" + Guid.NewGuid().ToString("N"),
                    Children = new List<DockItem> { folder } };
                items[target] = folder;
            }
            folder.Children.Add(items[source]);
            items.RemoveAt(source);
            CommitGroup();
            return true;
        }

        private void CommitGroup()
        {
            CloseGroup();
            _hoveredIndex = -1;
            HideTooltip();
            _manager.SaveAll();
            RebuildVisuals();
            _manager.NotifySettingsRefresh();
        }

        private void AddGroupMenu(List<StudioMenuEntry> menu, DockItem item)
        {
            bool extracting = item.Children != null;
            var choices = new List<StudioMenuEntry>();
            foreach (var child in item.Children ?? Profile.Items)
            {
                if (child == item) continue;
                var selected = child;
                choices.Add(new StudioMenuEntry { Text = child.Name, CloseOnClick = true, OnClick = () =>
                {
                    int at = Profile.Items.IndexOf(item);
                    if (at < 0) return;
                    if (!extracting) GroupItems(at, Profile.Items.IndexOf(selected));
                    else DropMember(item, selected, -1, true, true);
                }});
            }
            if (choices.Count > 0) menu.Add(new StudioMenuEntry {
                Text = Localization.Text(extracting ? "Klasörden çıkar" : "Birlikte grupla"), Children = choices });
        }

        // Both the context menu and pointer gestures use the same extraction rules.
        internal bool DropMember(DockItem group, DockItem member, int target, bool outside, bool control)
        {
            int at = Profile.Items.IndexOf(group);
            if (at < 0 || group.Children == null) return false;
            int from = group.Children.IndexOf(member);
            if (from < 0) return false;
            if (outside)
            {
                if (!control) return false;
                group.Children.RemoveAt(from);
                Profile.Items.Insert(at + 1, member);
                if (group.Children.Count == 1) Profile.Items[at] = group.Children[0];
                else if (group.Children.Count == 0) Profile.Items.Remove(group);
                CommitGroup();
                return true;
            }
            if (control || target < 0 || target >= group.Children.Count || target == from) return false;
            group.Children.RemoveAt(from);
            group.Children.Insert(target, member);
            _manager.SaveAll();
            _manager.NotifySettingsRefresh();
            return true;
        }

        internal static BitmapSource GroupIcon(DockItem folder)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(47, 59, 85)),
                    new Pen(new SolidColorBrush(Color.FromRgb(155, 184, 230)), 3), new Rect(3, 3, 122, 122), 27, 27);
                for (int i = 0; i < Math.Min(4, folder.Children.Count); i++)
                    dc.DrawImage(NativeIcons.GetItemIcon(folder.Children[i]), new Rect(12 + 54 * (i % 2), 12 + 54 * (i / 2), 50, 50));
            }
            var bmp = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            return bmp;
        }

        internal void CloseGroup()
        {
            if (_groupPopup != null) _groupPopup.IsOpen = false;
        }

        internal Popup ShowGroup(DockItem group)
        {
            CloseGroup();
            HideTooltip();
            var theme = ThemePalette.Get(Profile.Theme);
            var ink = new SolidColorBrush(theme.TextColor);
            var bg = theme.BgTop;
            bg.A = 249;
            var panel = new StackPanel();
            var title = new TextBox { Text = group.Name, Foreground = ink, CaretBrush = ink,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), MaxLength = 48,
                FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 3, 8, 12),
                ToolTip = Localization.Text("Klasör adını düzenle") };
            panel.Children.Add(title);
            var tiles = new UniformGrid { Columns = Math.Min(4, group.Children.Count) };
            var scroll = new ScrollViewer { Content = tiles, MaxHeight = 312,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            panel.Children.Add(scroll);
            var frame = new Border { Child = panel, CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(bg),
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(theme.AccentColor), Padding = new Thickness(10) };
            int index = Profile.Items.IndexOf(group);
            UIElement anchor = _shellContainer;
            if (index >= 0 && index < _slotVisuals.Count) anchor = _slotVisuals[index].SlotHost;
            var popup = new Popup { PlacementTarget = anchor, Child = frame, StaysOpen = false,
                AllowsTransparency = true, Placement = Profile.IsVertical ? PlacementMode.Right : PlacementMode.Top };
            _groupPopup = popup;
            bool reordered = false;
            popup.Closed += (s,e) =>
            {
                if (_groupPopup == popup) _groupPopup = null;
                if (reordered) RebuildVisuals();
                string name = title.Text.Trim();
                if (name.Length > 0 && group.Name != name && Profile.Items.Contains(group))
                {
                    group.Name = name;
                    _manager.SaveAll();
                    _manager.NotifySettingsRefresh();
                }
            };
            frame.PreviewKeyDown += (s,e) =>
            {
                if (e.Key == Key.Escape || (e.Key == Key.Enter && title.IsKeyboardFocused))
                {
                    if (e.Key == Key.Escape) title.Text = group.Name;
                    popup.IsOpen = false;
                    e.Handled = true;
                }
            };
            foreach (var member in group.Children)
            {
                var item = member;
                var stack = new StackPanel { Width = 78 };
                stack.Children.Add(new Image { Source = NativeIcons.GetItemIcon(item), Height = 40, Width = 40 });
                stack.Children.Add(new TextBlock { Text = item.Name, TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis, Foreground = ink, Margin = new Thickness(0, 5, 0, 0) });
                var button = new Button { Content = stack, ToolTip = item.Name, Height = 76,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand };
                button.Click += (s,e) => { popup.IsOpen = false; LaunchTarget(item); };
                tiles.Children.Add(button);
                BindMemberDrag(button, frame, scroll, tiles, group, item, () => reordered = true);
            }
            popup.IsOpen = true;
            if (tiles.Children.Count > 0) tiles.Children[0].Focus();
            if (SystemParameters.ClientAreaAnimation)
            {
                var shift = new TranslateTransform();
                frame.RenderTransform = shift;
                var duration = TimeSpan.FromMilliseconds(170);
                shift.BeginAnimation(Profile.IsVertical ? TranslateTransform.XProperty : TranslateTransform.YProperty,
                    new DoubleAnimation(Profile.IsVertical ? -12 : 12, 0, duration) { EasingFunction = new QuadraticEase() });
                frame.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration));
            }
            return popup;
        }
    }
}
