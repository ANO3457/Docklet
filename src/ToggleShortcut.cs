using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace DockApp
{
    internal static class ToggleShortcut
    {
        private const string DefaultKeys = "Ctrl+Alt+F10";
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

        private static SolidColorBrush BrushOf(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        private static IntPtr Listener()
        {
            return FindWindowEx(new IntPtr(-3), IntPtr.Zero, null, "Dock.GlobalShortcut.v1");
        }
        internal static void StopListener()
        {
            IntPtr window = Listener();
            if (window == IntPtr.Zero) return;
            IntPtr result;
            SendMessageTimeout(window, 0x8043, IntPtr.Zero, IntPtr.Zero, 2, 1500, out result);
        }

        /// <summary>Asks the hotkey helper to start Dock again after the given process exits.</summary>
        internal static bool RelaunchAfter(int pid)
        {
            IntPtr window = Listener();
            if (window == IntPtr.Zero || pid <= 0) return false;
            IntPtr result;
            return SendMessageTimeout(window, 0x8044, new IntPtr(pid), IntPtr.Zero, 2, 1500, out result) != IntPtr.Zero
                && result != IntPtr.Zero;
        }

        internal static bool EnsureListener()
        {
            if (Listener() != IntPtr.Zero) return true;
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppIdentity.HotkeyExe);
            if (!File.Exists(path)) return false;
            try
            {
                using (var process = System.Diagnostics.Process.Start(path))
                    return process != null;
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        internal static string Read()
        {
            int code;
            try
            {
                var path = Path.Combine(ConfigStore.ConfigDir, "toggle-key.txt");
                if (!File.Exists(path) || !int.TryParse(File.ReadAllText(path), out code)) return DefaultKeys;
            }
            catch (IOException) { return DefaultKeys; }
            catch (UnauthorizedAccessException) { return DefaultKeys; }
            int vk = code & 255, mods = code >> 8;
            if (mods < 0 || mods > 7 || !(vk >= 48 && vk <= 57 || vk >= 65 && vk <= 90 || vk >= 112 && vk <= 135))
                return DefaultKeys;
            return ((mods & 2) != 0 ? "Ctrl+" : "") + ((mods & 1) != 0 ? "Alt+" : "") +
                ((mods & 4) != 0 ? "Shift+" : "") + (vk >= 112 ? "F" + (vk - 111) : ((char)vk).ToString());
        }

        internal static void Edit(Window owner)
        {
            var bgMain = BrushOf(20, 21, 24);
            var bgField = BrushOf(30, 32, 37);
            var bdSubtle = BrushOf(46, 50, 58);
            var fgMain = BrushOf(244, 244, 246);
            var fgSec = BrushOf(161, 161, 170);
            var accent = BrushOf(245, 158, 11);
            var onAccent = BrushOf(17, 18, 21);

            var current = Read();
            var dialog = new Window
            {
                Owner = (owner != null && owner.IsLoaded) ? owner : null,
                Title = Localization.Text("Docklet aç/kapat kısayolu"),
                SizeToContent = SizeToContent.WidthAndHeight,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Background = bgMain,
                Foreground = fgMain,
                FontFamily = new FontFamily("Segoe UI"),
                UseLayoutRounding = true
            };
            var winIco = NativeIcons.LoadAppWindowIcon();
            if (winIco != null) dialog.Icon = winIco;

            var panel = new StackPanel { Margin = new Thickness(18), Width = 380 };
            var prompt = new TextBlock
            {
                Text = Localization.Text("Yeni tuşa veya tuş birleşimine bas. Tek harf seçersen yazı yazarken de Dock tetiklenebilir."),
                TextWrapping = TextWrapping.Wrap,
                Foreground = fgSec,
                FontSize = 12
            };
            var capture = new TextBox
            {
                Text = current,
                IsReadOnly = true,
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 12, 0, 8),
                Background = bgField,
                Foreground = accent,
                BorderBrush = accent,
                BorderThickness = new Thickness(1.2),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, MinHeight = 20, Foreground = BrushOf(248, 113, 113), FontSize = 11.5 };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var reset = new Button
            {
                Content = Localization.Text("Varsayılan"),
                Padding = new Thickness(11, 5, 11, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Background = bgField,
                Foreground = fgSec,
                BorderBrush = bdSubtle,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            var cancel = new Button
            {
                Content = Localization.Text("Vazgeç"),
                IsCancel = true,
                Padding = new Thickness(11, 5, 11, 5),
                Background = bgField,
                Foreground = fgMain,
                BorderBrush = bdSubtle,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            var save = new Button
            {
                Content = Localization.Text("Kaydet"),
                IsEnabled = false,
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(8, 0, 0, 0),
                Background = accent,
                Foreground = onAccent,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            row.Children.Add(reset); row.Children.Add(cancel); row.Children.Add(save);
            panel.Children.Add(prompt); panel.Children.Add(capture); panel.Children.Add(hint); panel.Children.Add(row);
            dialog.Content = panel;
            uint vk = 0, mods = 0;
            capture.PreviewKeyDown += (s, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Tab || key == Key.Escape) return;
                e.Handled = true;
                if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift || key == Key.LeftAlt || key == Key.RightAlt) return;
                save.IsEnabled = false;
                var m = Keyboard.Modifiers;
                int v = KeyInterop.VirtualKeyFromKey(key);
                if ((m & ModifierKeys.Windows) != 0 || !((v >= 48 && v <= 57) || (v >= 65 && v <= 90) || (v >= 112 && v <= 135)))
                {
                    hint.Text = Localization.Text("Harf, rakam veya F tuşu seç. Ctrl, Alt ve Shift ekleyebilirsin.");
                    return;
                }
                mods = (uint)m;
                vk = (uint)v;
                capture.Text = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") +
                    ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "") + (v >= 112 ? "F" + (v - 111) : ((char)v).ToString());
                hint.Text = ""; save.IsEnabled = true;
            };
            reset.Click += (s, e) => { capture.Text = DefaultKeys; vk = 121; mods = 3; save.IsEnabled = true; hint.Text = ""; };
            save.Click += (s, e) =>
            {
                try
                {
                    IntPtr result;
                    var listener = Listener();
                    if (listener == IntPtr.Zero)
                    {
                        if (!EnsureListener())
                            throw new InvalidOperationException(Localization.Text("Kısayol yardımcısı açılamadı. DockletHotkey.exe dosyasının Docklet.exe ile aynı klasörde olduğunu kontrol et."));
                        throw new InvalidOperationException(Localization.Text("Kısayol yardımcısı başlatılıyor. Kaydet'e tekrar bas."));
                    }
                    if (SendMessageTimeout(listener, 0x8042, new IntPtr((mods << 8) | vk), IntPtr.Zero, 2, 1500, out result) == IntPtr.Zero || result == IntPtr.Zero)
                        throw new InvalidOperationException(Localization.Text("Kısayol kaydedilemedi. Başka bir tuş dene."));
                    dialog.DialogResult = true;
                }
                catch (Exception ex) { hint.Text = ex.Message; }
            };
            dialog.Loaded += (s, e) => capture.Focus();
            dialog.ShowDialog();
        }
    }
}
