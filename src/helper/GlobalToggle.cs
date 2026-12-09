using System;
using DockApp;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

sealed class GlobalToggle : NativeWindow
{
    const int Rebind = 0x8042;
    int registered, binding;
    readonly string config = Path.Combine(AppIdentity.DataDir, "toggle-key.txt");
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr handle, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr handle, int id);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    bool Bind(int value, bool save)
    {
        if (registered != 0 && value == binding) return true;
        int mods = value >> 8, key = value & 255;
        if (mods < 0 || mods > 7 || !(key >= 48 && key <= 57 || key >= 65 && key <= 90 || key >= 112 && key <= 135)) return false;
        int next = registered == 1 ? 2 : 1;
        if (!RegisterHotKey(Handle, next, (uint)mods | 0x4000u, (uint)key)) return false;
        try
        {
            if (save)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                File.WriteAllText(config + ".tmp", value.ToString());
                if (File.Exists(config)) File.Replace(config + ".tmp", config, null);
                else File.Move(config + ".tmp", config);
            }
        }
        catch { UnregisterHotKey(Handle, next); return false; }
        if (registered != 0) UnregisterHotKey(Handle, registered);
        registered = next;
        binding = value;
        return true;
    }

    [STAThread] static void Main()
    {
        bool first;
        using (var mutex = new Mutex(true, "DockGlobalShortcutListener_v1", out first))
        {
            if (!first) return;
            var host = new GlobalToggle();
            host.CreateHandle(new CreateParams { Caption = "Dock.GlobalShortcut.v1", Parent = new IntPtr(-3) });
            int key = (3 << 8) | 121;
            try
            {
                int saved;
                if (File.Exists(host.config) && int.TryParse(File.ReadAllText(host.config), out saved))
                {
                    int mods = saved >> 8, vk = saved & 255;
                    if (mods >= 0 && mods <= 7 && (vk >= 48 && vk <= 57 || vk >= 65 && vk <= 90 || vk >= 112 && vk <= 135))
                        key = saved;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Localization.UseFromDisk();
            if (!host.Bind(key, false))
                MessageBox.Show(Localization.Text("Docklet kısayolu başka bir uygulamada kullanımda. Docklet ayarlarından farklı bir tuş seçebilirsin."), AppIdentity.Name);
            Application.Run();
            host.DestroyHandle();
        }
    }

    // Keeps the wait registrations alive until the watched games exit.
    readonly System.Collections.Generic.List<RegisteredWaitHandle> waits = new System.Collections.Generic.List<RegisteredWaitHandle>();

    // Dock closed itself for a listed game; start it again once that game process exits.
    bool WatchGame(int pid)
    {
        // SYNCHRONIZE is enough to wait and is granted for most elevated games; Process.Handle would ask for full access.
        IntPtr handle = OpenProcess(0x00100000, false, pid);
        if (handle == IntPtr.Zero) return false;
        var exited = new ManualResetEvent(false) { SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(handle, true) };
        RegisteredWaitHandle wait = null;
        wait = ThreadPool.RegisterWaitForSingleObject(exited, (state, timedOut) =>
        {
            lock (waits) { waits.Remove(wait); }
            exited.Dispose();
            StartDock("--auto");
        }, null, Timeout.Infinite, true);
        lock (waits) { waits.Add(wait); }
        return true;
    }

    static void StartDock(string argument)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string executable = Path.Combine(dir, AppIdentity.MainExe);
        if (!File.Exists(executable)) return;
        try { using (Process.Start(new ProcessStartInfo(executable, argument) { WorkingDirectory = dir, UseShellExecute = false })) { } }
        catch (System.ComponentModel.Win32Exception) { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x8043) { Application.ExitThread(); return; }
        if (m.Msg == 0x8044) { m.Result = WatchGame(m.WParam.ToInt32()) ? new IntPtr(1) : IntPtr.Zero; return; }
        if (m.Msg == Rebind) { m.Result = Bind(m.WParam.ToInt32(), true) ? new IntPtr(1) : IntPtr.Zero; return; }
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == registered)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string executable = Path.Combine(dir, AppIdentity.MainExe);
            if (!File.Exists(executable)) { Application.ExitThread(); return; }
            // StartDock is not used here because a failed hotkey launch must be reported to the user.
            try
            {
                using (Process.Start(new ProcessStartInfo(executable, "--toggle") { WorkingDirectory = dir, UseShellExecute = false })) { }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                Localization.UseFromDisk();
                MessageBox.Show(Localization.Text("Docklet açılamadı. Docklet.exe ve DockletHotkey.exe dosyalarını aynı klasörden çalıştır."), AppIdentity.Name);
            }
            return;
        }
        base.WndProc(ref m);
    }
}
