using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DockApp
{
    public partial class DockWindow
    {
        internal static int MemberAt(UniformGrid grid, Point position)
        {
            if (grid.Columns < 1 || grid.ActualWidth <= 0 || grid.ActualHeight <= 0 ||
                position.X < 0 || position.Y < 0 || position.X >= grid.ActualWidth || position.Y >= grid.ActualHeight) return -1;
            int rows = (grid.Children.Count + grid.Columns - 1) / grid.Columns;
            int slot = (int)(position.Y * rows / grid.ActualHeight) * grid.Columns
                + (int)(position.X * grid.Columns / grid.ActualWidth);
            return slot < grid.Children.Count ? slot : -1;
        }

        private void BindMemberDrag(Button button, Border frame, ScrollViewer scroll, UniformGrid grid,
            DockItem group, DockItem item, Action reordered)
        {
            Point start = new Point();
            bool down = false, dragging = false;
            Button highlight = null;
            long nextScroll = 0;
            Action reset = () =>
            {
                down = dragging = false;
                button.Opacity = 1;
                button.Cursor = Cursors.Hand;
                if (highlight != null) highlight.Background = Brushes.Transparent;
                highlight = null;
            };
            // ButtonBase captures the mouse on press. Keep ordinary clicks and keyboard activation intact.
            button.PreviewMouseLeftButtonDown += (s,e) =>
            {
                start = e.GetPosition(frame);
                down = true;
            };
            button.LostMouseCapture += (s,e) => reset();
            button.PreviewMouseMove += (s,e) =>
            {
                if (!down || !button.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
                var point = e.GetPosition(frame);
                if (!dragging && Math.Abs(point.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(point.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                dragging = true;
                button.Opacity = 0.48;
                bool outside = !new Rect(frame.RenderSize).Contains(point);
                bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                Point within = e.GetPosition(scroll);
                bool overGrid = within.X >= 0 && within.X < scroll.ViewportWidth && within.Y >= 0 && within.Y < scroll.ViewportHeight;
                int target = overGrid ? MemberAt(grid, e.GetPosition(grid)) : -1;
                if (overGrid && !ctrl && scroll.ScrollableHeight > 0 && DateTime.UtcNow.Ticks >= nextScroll)
                {
                    if (within.Y < 18) scroll.LineUp();
                    else if (within.Y > scroll.ViewportHeight - 18) scroll.LineDown();
                    nextScroll = DateTime.UtcNow.AddMilliseconds(60).Ticks;
                }
                if (highlight != null) highlight.Background = Brushes.Transparent;
                highlight = !ctrl && target >= 0 ? grid.Children[target] as Button : null;
                if (highlight != null) highlight.Background = frame.BorderBrush;
                button.Cursor = outside ? (ctrl ? Cursors.UpArrow : Cursors.No) : Cursors.SizeAll;
            };
            button.PreviewMouseLeftButtonUp += (s,e) =>
            {
                if (!dragging) return;
                e.Handled = true;
                bool outside = !new Rect(frame.RenderSize).Contains(e.GetPosition(frame));
                bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                Point within = e.GetPosition(scroll);
                bool overGrid = within.X >= 0 && within.X < scroll.ViewportWidth && within.Y >= 0 && within.Y < scroll.ViewportHeight;
                int target = overGrid ? MemberAt(grid, e.GetPosition(grid)) : -1;
                reset();
                button.ReleaseMouseCapture();
                if (!DropMember(group, item, target, outside, ctrl) || outside) return;
                reordered();
                grid.Children.Remove(button);
                grid.Children.Insert(target, button);
                button.Focus();
            };
        }
    }
}
