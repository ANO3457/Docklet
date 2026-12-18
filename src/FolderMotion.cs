using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace DockApp
{
    // Preview only. The order in the profile changes once, on a successful drop.
    internal sealed class FolderMotion
    {
        private readonly UniformGrid tiles;
        private readonly Button source;
        private readonly int origin;
        private readonly Popup ghost;
        private readonly TextBlock label;
        private readonly SolidColorBrush accent;
        private readonly Brush previous;
        private readonly Border card;
        private readonly string name;
        private int gap = -1;

        internal FolderMotion(Border frame, UniformGrid grid, Button button, DockItem item)
        {
            tiles = grid;
            source = button;
            origin = grid.Children.IndexOf(button);
            previous = grid.Background;
            accent = frame.BorderBrush as SolidColorBrush ?? Brushes.MediumPurple;
            var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var icon = ((StackPanel)button.Content).Children[0] as Image;
            body.Children.Add(new Image { Source = icon.Source, Width = 46, Height = 46 });
            name = item.Name;
            label = new TextBlock { Text = name, MaxWidth = 145, FontSize = 12, FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 0) };
            body.Children.Add(label);
            card = new Border { Child = body, CornerRadius = new CornerRadius(16), Margin = new Thickness(12),
                BorderBrush = accent, BorderThickness = new Thickness(1.5), Padding = new Thickness(10, 7, 10, 7),
                Background = new SolidColorBrush(Color.FromArgb(245, 29, 30, 43)), MinWidth = 80,
                Effect = new DropShadowEffect { Color = accent.Color, ShadowDepth = 2, BlurRadius = 13, Opacity = 0.48 } };
            ghost = new Popup { Child = card, PlacementTarget = frame, Placement = PlacementMode.Relative,
                AllowsTransparency = true, StaysOpen = true, IsHitTestVisible = false, Focusable = false };
            source.BeginAnimation(UIElement.OpacityProperty, null);
            source.Opacity = 0;
            ToolTipService.SetIsEnabled(source, false);
        }

        internal bool Visible { get { return ghost.IsOpen; } }

        private static DoubleAnimation Ease(double from, double to, int ms)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        }

        internal static void Land(FrameworkElement element)
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var scale = new ScaleTransform();
            element.RenderTransformOrigin = new Point(.5, .5);
            element.RenderTransform = scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(.78, 1, 185));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(.78, 1, 185));
            element.BeginAnimation(UIElement.OpacityProperty, Ease(.55, 1, 140));
        }

        internal void Move(Point point, int target, bool outside, bool control)
        {
            ghost.HorizontalOffset = point.X + 2;
            ghost.VerticalOffset = point.Y - 12;
            if (!ghost.IsOpen) { ghost.IsOpen = true; Land(card); }
            label.Text = outside ? Localization.Text(control ? "Dock’a taşı" : "Bırakmak için Ctrl")
                : name;
            card.BorderBrush = outside && !control ? Brushes.LightGray : accent;
            int next = outside || control || target < 0 ? origin : target;
            if (gap == next) return;
            gap = next;
            double w = tiles.ActualWidth / tiles.Columns;
            double h = tiles.ActualHeight / Math.Ceiling((double)tiles.Children.Count / tiles.Columns);
            var tint = accent.Color;
            tint.A = 50;
            var slot = new GeometryDrawing(new SolidColorBrush(tint), new Pen(accent, 1.5),
                new RectangleGeometry(new Rect(0, 0, 60, 60), 12, 12));
            tiles.Background = new DrawingBrush(slot) { ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect((next % tiles.Columns) * w + 5, (next / tiles.Columns) * h + 5,
                    Math.Max(1, w - 10), Math.Max(1, h - 10)), Stretch = Stretch.Fill };
            Shift(next, w, h, false);
        }

        private void Shift(int next, double width, double height, bool settling)
        {
            int cols = tiles.Columns;
            for (int i = 0; i < tiles.Children.Count; i++)
            {
                if (i == origin) continue;
                int dest = i;
                if (i > origin && i <= next) dest--;
                if (i < origin && i >= next) dest++;
                var tile = tiles.Children[i];
                double x = (dest % cols - i % cols) * width;
                double y = (dest / cols - i / cols) * height;
                var old = tile.RenderTransform as TranslateTransform;
                if (old == null && x == 0 && y == 0) continue;
                // After insertion the grid takes over the offset. Finish any remaining
                // travel from the current rendered position instead of snapping there.
                double left = (old == null ? 0 : old.X) - (settling ? x : 0);
                double top = (old == null ? 0 : old.Y) - (settling ? y : 0);
                var shift = new TranslateTransform(settling ? 0 : x, settling ? 0 : y);
                tile.RenderTransform = shift;
                if (!SystemParameters.ClientAreaAnimation) continue;
                shift.BeginAnimation(TranslateTransform.XProperty, Ease(left, shift.X, 155));
                shift.BeginAnimation(TranslateTransform.YProperty, Ease(top, shift.Y, 155));
            }
        }

        internal void End(int destination)
        {
            ghost.IsOpen = false;
            tiles.Background = previous;
            ToolTipService.SetIsEnabled(source, true);
            source.Opacity = 1;
            if (destination >= 0)
                Shift(destination, tiles.ActualWidth / tiles.Columns,
                    tiles.ActualHeight / Math.Ceiling((double)tiles.Children.Count / tiles.Columns), true);
            else
            {
                Shift(origin, 0, 0, false);
                Land(source);
            }
        }
    }
}
