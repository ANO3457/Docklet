using System;
using System.Linq;
using System.Windows.Forms;

namespace DockApp
{
    public partial class DockManager
    {
        private static void VerifyMissingDialog(DockWindow win)
        {
            string missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".exe");
            string shortcut = missing + ".lnk";
            foreach (string missingFile in new[] { missing, shortcut })
            {
                var icon = NativeIcons.GetItemIcon(new DockItem { Name = "Missing", Path = missingFile });
                if (icon == null || !DockWindow.HasVisiblePixels(icon))
                    throw new InvalidOperationException("A missing shortcut must have a visible icon.");
            }
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic link = shell.CreateShortcut(shortcut);
            try
            {
                link.TargetPath = missing;
                link.Save();
                if (DockWindow.MissingTarget(missing) != missing || DockWindow.MissingTarget(shortcut) != missing)
                    throw new InvalidOperationException("Missing shortcut detection failed.");
                foreach (var expected in new[] { MissingChoice.Keep, MissingChoice.Remove, MissingChoice.Relink })
                {
                    var dialog = new MissingShortcutDialog(win, "Test", missing);
                    dialog.Loaded += (s, e) =>
                    {
                        if (expected == MissingChoice.Keep && !dialog.Keep.IsCancel)
                            throw new InvalidOperationException("Escape should keep the icon.");
                        var button = expected == MissingChoice.Keep ? dialog.Keep :
                            expected == MissingChoice.Remove ? dialog.Remove : dialog.Relink;
                        button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    };
                    dialog.ShowDialog();
                    if (dialog.Choice != expected) throw new InvalidOperationException("Wrong shortcut action.");
                }
                var close = new MissingShortcutDialog(win, "Test", missing);
                close.Loaded += (s, e) => close.Close();
                close.ShowDialog();
                if (close.Choice != MissingChoice.Keep) throw new InvalidOperationException("Close should keep the icon.");
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
                System.IO.File.Delete(shortcut);
            }
        }

        private void VerifyGroupsAndLayouts(DockWindow win)
        {
            var p = win.Profile;
            var old = p.Items.ToList();
            try
            {
                if (old.Count < 3 || win.GroupItems(0, 0) || win.GroupItems(-1, 0) || !win.GroupItems(1, 0))
                    throw new InvalidOperationException("Group creation failed.");
                var group = p.Items[0];
                if (!win.GroupItems(1, 0) || win.GroupItems(0, 1) || !group.Children.SequenceEqual(old.Take(3)))
                    throw new InvalidOperationException("Group membership failed.");
                var saved = ConfigStore.Load().Docks.Single(d => d.Id == p.Id);
                if (!saved.Items[0].Children.Select(i => i.Path).SequenceEqual(old.Take(3).Select(i => i.Path)))
                    throw new InvalidOperationException("Folder did not survive reload.");
                var broken = new DockItem { Name = "Missing", Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "missing.exe") };
                group.Children.Add(broken);
                string replacement = System.IO.Path.GetTempFileName();
                try
                {
                    if (!win.ReplaceTarget(broken, replacement) || broken.Path != replacement)
                        throw new InvalidOperationException("A grouped shortcut could not be repaired.");
                    win.RemoveShortcut(broken);
                    if (!System.IO.File.Exists(replacement) || group.Children.Contains(broken) ||
                        ConfigStore.Load().Docks.Single(d => d.Id == p.Id).Shortcuts().Any(i => i.Path == replacement))
                        throw new InvalidOperationException("Removing the icon must preserve the file only.");
                }
                finally { group.Children.Remove(broken); System.IO.File.Delete(replacement); }
                var popup = win.ShowGroup(group);
                if (!popup.IsOpen || !DockWindow.HasVisiblePixels(NativeIcons.GetItemIcon(group)))
                    throw new InvalidOperationException("Missing folder UI.");
                var frame = (System.Windows.Controls.Border)popup.Child;
                frame.UpdateLayout();
                var panel = (System.Windows.Controls.StackPanel)frame.Child;
                var scroll = (System.Windows.Controls.ScrollViewer)panel.Children[1];
                var tiles = (System.Windows.Controls.Primitives.UniformGrid)scroll.Content;
                var firstTile = (System.Windows.Controls.Button)tiles.Children[0];
                var savedBrush = tiles.Background;
                var motion = new FolderMotion(frame, tiles, firstTile, old[0]);
                try
                {
                    motion.Move(new System.Windows.Point(35, 35), 2, false, false);
                    if (!motion.Visible || tiles.Background == savedBrush || firstTile.Opacity != 0 ||
                        !(tiles.Children[1].RenderTransform is System.Windows.Media.TranslateTransform))
                        throw new InvalidOperationException("The drag preview did not open a slot.");
                    motion.Move(new System.Windows.Point(-15, 20), -1, true, true);
                    if (!motion.Visible || !group.Children.SequenceEqual(old.Take(3)))
                        throw new InvalidOperationException("Preview changed membership before release.");
                }
                finally { motion.End(-1); }
                if (motion.Visible || tiles.Background != savedBrush || !popup.IsOpen)
                    throw new InvalidOperationException("Cancelled preview did not clean up.");
                int last = DockWindow.MemberAt(tiles, new System.Windows.Point(tiles.ActualWidth - 1, 1));
                if (last != 2 || DockWindow.MemberAt(tiles, new System.Windows.Point(-1, 1)) != -1 ||
                    win.DropMember(group, old[0], -1, true, false) || win.DropMember(group, old[0], 1, false, true) ||
                    win.DropMember(group, old[0], 0, false, false) || win.DropMember(group, old[0], 3, false, false))
                    throw new InvalidOperationException("Invalid folder drop was accepted or grid missed a tile.");
                if (!win.DropMember(group, old[0], last, false, false) || !popup.IsOpen ||
                    !group.Children.SequenceEqual(new[] { old[1], old[2], old[0] }))
                    throw new InvalidOperationException("Reordering closed the folder or changed the wrong items.");
                var restored = ConfigStore.Load().Docks.Single(d => d.Id == p.Id).Items[0];
                if (!restored.Children.Select(c => c.Path).SequenceEqual(group.Children.Select(c => c.Path)))
                    throw new InvalidOperationException("Folder order did not persist.");
                if (!win.DropMember(group, old[0], 0, false, false) ||
                    !win.DropMember(group, old[2], -1, true, true) || p.Items[1] != old[2] ||
                    group.Children.Count != 2 || !win.GroupItems(1, 0))
                    throw new InvalidOperationException("Ctrl extraction failed.");
                var extract = win.BuildStudioMenuEntries(0).First(x => x.Text == Localization.Text("Klasörden çıkar"));
                extract.Children.Last().OnClick();
                if (p.Items[1] != old[2] || group.Children.Count != 2)
                    throw new InvalidOperationException("Extracting a group member failed.");
                if (!win.DropMember(group, old[1], -1, true, true) || !p.Items.SequenceEqual(old))
                    throw new InvalidOperationException("Two-item folder did not dissolve safely.");
                if (!win.GroupItems(1, 0)) throw new InvalidOperationException("Could not regroup.");
                win.RemoveItem(0);
                if (!p.Items.SequenceEqual(old)) throw new InvalidOperationException("Ungroup lost shortcuts.");
            }
            finally { win.CloseGroup(); p.Items = old; win.RebuildVisuals(); SaveAll(); }

            VerifyMissingDialog(win);
            var shortcut = old[0];
            string originalName = shortcut.Name;
            string originalPath = shortcut.Path;
            try
            {
                if (!win.BuildStudioMenuEntries(0).Any(e => e.Text == Localization.Text("Simgeyi adlandır") &&
                    e.CloseOnClick && e.OnClick != null) || win.SetShortcutName(shortcut, null) ||
                    win.SetShortcutName(shortcut, "  ") || !win.SetShortcutName(shortcut, "  Özel ad  "))
                    throw new InvalidOperationException("Shortcut rename entry or input validation failed.");
                var renamed = ConfigStore.Load().Docks.Single(d => d.Id == p.Id).Items[0];
                if (renamed.Name != "Özel ad" || renamed.Path != originalPath)
                    throw new InvalidOperationException("Shortcut label did not persist safely.");
            }
            finally { win.SetShortcutName(shortcut, originalName); }
            var screens = Screen.AllScreens;
            string full = LayoutKey(screens);
            if (full != LayoutKey(screens.Reverse())) throw new InvalidOperationException("Screen order changed the layout.");
            string single = screens.Length > 1 ? LayoutKey(screens.Where(x => x.Primary)) : "test-only";
            // Move a real test window across attached screens and restore the saved desktop.
            if (screens.Length > 1)
            {
                double left = win.Left, top = win.Top;
                var layouts = p.Layouts;
                try
                {
                    p.Layouts = null;
                    var area = screens.First(x => !x.Primary).WorkingArea;
                    win.Left = area.Left + area.Width / 2 - win.Width / 2;
                    win.Top = area.Top + area.Height / 2 - win.Height / 2;
                    win.EnsureMinimumOnScreenVisibility();
                    SaveAll();
                    var bounds = win.WorkAreaDip();
                    var primary = screens.First(x => x.Primary).WorkingArea;
                    win.Left = primary.Left + 80;
                    win.Top = primary.Top + 80;
                    win.EnsureMinimumOnScreenVisibility();
                    DockPosition.Remember(p, single);
                    if (win.WorkAreaDip() == bounds) throw new InvalidOperationException("Monitor did not change.");
                    ApplyLayout(full);
                    if (win.WorkAreaDip() != bounds) throw new InvalidOperationException("Dock did not return to screen.");
                }
                finally
                {
                    p.Layouts = layouts;
                    win.Left = left;
                    win.Top = top;
                    win.EnsureMinimumOnScreenVisibility();
                    SaveAll();
                }
            }
            var sample = new DockProfile { Left = -870, Top = 98 };
            DockPosition.Remember(sample, full);
            sample.Left = 140;
            sample.Top = 250;
            DockPosition.Remember(sample, single);
            var json = new System.Web.Script.Serialization.JavaScriptSerializer();
            sample = json.Deserialize<DockProfile>(json.Serialize(sample));
            if (DockPosition.Restore(sample, "unknown") || !DockPosition.Restore(sample, full) ||
                sample.Left != -870 || sample.Top != 98 || !DockPosition.Restore(sample, single) ||
                sample.Left != 140 || sample.Top != 250)
                throw new InvalidOperationException("Display layout round trip failed.");
        }
    }
}
