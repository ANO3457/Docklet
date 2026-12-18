using System;
using System.Linq;
using System.Windows.Forms;

namespace DockApp
{
    public partial class DockManager
    {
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
                var popup = win.ShowGroup(group);
                if (!popup.IsOpen || !DockWindow.HasVisiblePixels(NativeIcons.GetItemIcon(group)))
                    throw new InvalidOperationException("Missing folder UI.");
                win.CloseGroup();
                var extract = win.BuildStudioMenuEntries(0).First(x => x.Text == Localization.Text("Klasörden çıkar"));
                extract.Children.Last().OnClick();
                if (p.Items[1] != old[2] || group.Children.Count != 2)
                    throw new InvalidOperationException("Extracting a group member failed.");
                win.RemoveItem(0);
                if (!p.Items.SequenceEqual(old)) throw new InvalidOperationException("Ungroup lost shortcuts.");
            }
            finally { win.CloseGroup(); p.Items = old; win.RebuildVisuals(); SaveAll(); }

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
