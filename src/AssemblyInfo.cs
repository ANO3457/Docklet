using System;
using System.IO;
using System.Reflection;

// Single source for the release version. package.ps1 reads it from the built Docklet.exe.
[assembly: AssemblyProduct("Docklet")]
[assembly: AssemblyTitle("Docklet")]
[assembly: AssemblyVersion("0.2.12.0")]
[assembly: AssemblyFileVersion("0.2.12.0")]
[assembly: AssemblyInformationalVersion("0.2.12")]

namespace DockApp
{
    /// <summary>The app's name, file names and settings folder, shared by Docklet.exe and its hotkey helper.</summary>
    internal static class AppIdentity
    {
        internal const string Name = "Docklet";
        internal const string MainExe = "Docklet.exe";
        internal const string HotkeyExe = "DockletHotkey.exe";
        internal const string IconFile = "Docklet.ico";
        // Folder and file names of the builds called "Dock Studio".
        internal const string LegacyDataFolder = "Dock";
        internal const string LegacyMainExe = "Dock.exe";
        internal const string LegacyHotkeyExe = "DockHotkey.exe";

        private static readonly object Gate = new object();
        private static bool _migrated;

        /// <summary>%APPDATA%\Docklet. Settings of the older "Dock" folder are copied over the first time.</summary>
        internal static string DataDir
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string dir = Path.Combine(root, Name);
                lock (Gate)
                {
                    if (!_migrated)
                    {
                        _migrated = true;
                        MigrateLegacy(Path.Combine(root, LegacyDataFolder), dir);
                    }
                }
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>
        /// Copies the old settings folder to the new one when only the old one exists. The copy is built under a
        /// temporary name and renamed at the end, so a crash halfway never leaves a half-filled settings folder,
        /// and the old folder stays untouched as a fallback.
        /// </summary>
        internal static bool MigrateLegacy(string legacy, string dir)
        {
            if (Directory.Exists(dir) || !Directory.Exists(legacy)) return false;
            string temp = dir + ".moving-" + Guid.NewGuid().ToString("N");
            try
            {
                CopyTree(legacy, temp);
                Directory.Move(temp, dir);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        private static void CopyTree(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), false);
            foreach (string sub in Directory.GetDirectories(from))
                CopyTree(sub, Path.Combine(to, Path.GetFileName(sub)));
        }
    }
}
